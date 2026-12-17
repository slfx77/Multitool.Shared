using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using ShaderResourceViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Retains opaque samples and a linear-filtered resolved mip chain for thin-surface transmission.</summary>
/// <remarks>
///     Like Bethesda's opaque water snapshot, this owner unbinds color targets before copying.
///     Both live rendering and capture use this path. Resizing and disposal require GPU retirement;
///     descriptors live in the renderer's existing heap, so sampling never changes descriptor heaps.
/// </remarks>
/// <param name="device">Borrowed device retained by the enclosing renderer.</param>
/// <param name="sampleCount">One or four samples, matching the containing scene targets.</param>
internal sealed class SceneOpaqueSnapshot(Direct3D12Device device, uint sampleCount = 1) : IDisposable
{
    private readonly (ID3D12Resource Source, ID3D12Resource? Samples, ShaderPassBindings Bindings)?[] _boundSources =
        new (ID3D12Resource, ID3D12Resource?, ShaderPassBindings)?[2];

    private readonly uint _sampleCount =
        sampleCount is 1 or 4 ? sampleCount : throw new ArgumentOutOfRangeException(nameof(sampleCount));

    private ulong _allocation;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the color mip resource in _resources immediately after creation. Replacement drains GPU work first; Dispose drains the retained collection after caller-proven retirement and preserves failed releases for retry.")]
    private ID3D12Resource? _color;

    private uint _height;
    private ushort _mips;
    private int _nextSource;
    private ShaderPassPlan? _passes;
    private ShaderPassBindings? _preparedBindings;
    private ID3D12Resource? _preparedSamplesSource;
    private ID3D12Resource? _preparedSource;
    private RetiredResourceDisposal _resources = new();

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the multisample resource in _resources before creating its view. Replacement drains GPU work first; Dispose drains the retained collection after caller-proven retirement and preserves failed releases for retry.")]
    private ID3D12Resource? _samples;

    private ShaderPassResourceBinding? _samplesBinding;
    private ShaderPassResourceBinding? _snapshotBinding;
    private bool _stopping;
    private uint _targetIncrement;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the render-target descriptor heap in _resources before writing views. Dispose drains that collection only after caller-proven retirement, retaining failed releases and this field for retry.")]
    private ID3D12DescriptorHeap? _targets;

    private uint _width;

    /// <summary>Releases resources only after the enclosing renderer has retired every GPU use.</summary>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
        _color = null;
        _samples = null;
        _targets = null;
        _allocation = 0;
        _preparedSource = null;
        _preparedSamplesSource = null;
        _preparedBindings = null;
        _snapshotBinding = null;
        _samplesBinding = null;
        _passes = null;
        Array.Clear(_boundSources);
    }

    /// <summary>Admits both aligned snapshots before replacing already-retired resources.</summary>
    /// <param name="width">Positive physical width, at most the D3D12 texture limit.</param>
    /// <param name="height">Positive physical height, at most the D3D12 texture limit.</param>
    /// <param name="maximumBytes">Independent aligned snapshot allocation allowance.</param>
    /// <param name="textures">Initialized owner of the reserved snapshot descriptors.</param>
    /// <param name="source">Borrowed single-sample scene target for the next recording.</param>
    /// <param name="samplesSource">Matching original multisample scene color, or null for a single-sample scene.</param>
    /// <exception cref="ArgumentOutOfRangeException">Dimensions or the allocation exceed their limits.</exception>
    internal void Prepare(uint width, uint height, ulong maximumBytes, SceneTextureResources textures,
        ID3D12Resource source, ID3D12Resource? samplesSource)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 16384u);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, 16384u);
        ValidateSamplesSource(samplesSource, width, height);
        device.VerifyResourceUpdateAccess();
        if (_color is not null && width == _width && height == _height)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, _allocation);
            PrepareSource(source, samplesSource);
            return;
        }

        var mips = checked((ushort)(1 + BitOperations.Log2(Math.Max(width, height))));
        var description = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, width, height,
            1, mips, 1, 0, ResourceFlags.AllowRenderTarget);
        var allocation = device.Device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (allocation == 0 || allocation == ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected the opaque scene snapshot.");
        }

        if (allocation > maximumBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBytes),
                "The opaque scene snapshot exceeds its allocation budget.");
        }

        var samplesDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, width, height,
            1, 1, _sampleCount, 0, ResourceFlags.AllowRenderTarget);
        if (_sampleCount > 1)
        {
            var sampleBytes = device.Device.GetResourceAllocationInfo(0, samplesDescription).SizeInBytes;
            if (sampleBytes == 0 || sampleBytes == ulong.MaxValue)
            {
                throw new InvalidOperationException("The adapter rejected the multisample opaque snapshot.");
            }

            if (sampleBytes > maximumBytes - allocation)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumBytes),
                    "The opaque scene samples and mip chain exceed their combined allocation budget.");
            }

            allocation += sampleBytes;
        }

        device.PrepareResourceUpdates();
        _resources.Dispose();
        _resources = new RetiredResourceDisposal();
        _color = null;
        _samples = null;
        _targets = null;
        Array.Clear(_boundSources);
        _preparedSource = null;
        _preparedSamplesSource = null;
        _preparedBindings = null;
        _color = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, ResourceStates.PixelShaderResource);
        _resources.Add(_color, "opaque scene mip resource");
        if (_sampleCount > 1)
        {
            _samples = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, samplesDescription, ResourceStates.PixelShaderResource);
            _resources.Add(_samples, "opaque scene individual samples");
            device.Device.CreateShaderResourceView(_samples, new ShaderResourceViewDescription
            {
                Format = Format.B8G8R8A8_UNorm_SRgb,
                ViewDimension = ShaderResourceViewDimension.Texture2DMultisampled,
                Shader4ComponentMapping = 5768
            }, textures.GetOpaqueCpuDescriptor(SceneTextureResources.OpaqueSamplesDescriptor));
        }

        _targets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
            { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = mips });
        _resources.Add(_targets, "opaque scene mip targets");
        _targetIncrement = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        WriteView(textures, 0, 0, mips);
        for (uint mip = 0; mip < mips; mip++)
        {
            WriteView(textures, checked((int)mip + 1), mip, 1);
            device.Device.CreateRenderTargetView(_color, new RenderTargetViewDescription
                {
                    Format = Format.B8G8R8A8_UNorm_SRgb,
                    ViewDimension = RenderTargetViewDimension.Texture2D,
                    Texture2D = new Texture2DRenderTargetView { MipSlice = mip }
                },
                new CpuDescriptorHandle(_targets.GetCPUDescriptorHandleForHeapStart(), checked((int)mip),
                    _targetIncrement));
        }

        _width = width;
        _height = height;
        _mips = mips;
        _allocation = allocation;
        _passes = CreatePassPlan(mips, _sampleCount > 1);
        _snapshotBinding = new ShaderPassResourceBinding(_color);
        _samplesBinding = _samples is null ? null : new ShaderPassResourceBinding(_samples);
        PrepareSource(source, samplesSource);
    }

    /// <summary>Restores retained snapshot views when the scene replaces its shader-visible texture heap.</summary>
    /// <param name="textures">The replacement initialized texture graph.</param>
    /// <remarks>Resource bindings and render-target views are unchanged; old GPU use must already be retired.</remarks>
    internal void RebindDescriptors(SceneTextureResources textures)
    {
        device.VerifyResourceUpdateAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_color is null)
        {
            return;
        }

        WriteView(textures, 0, 0, _mips);
        for (uint mip = 0; mip < _mips; mip++)
        {
            WriteView(textures, checked((int)mip + 1), mip, 1);
        }

        if (_samples is not null)
        {
            device.Device.CreateShaderResourceView(_samples, new ShaderResourceViewDescription
            {
                Format = Format.B8G8R8A8_UNorm_SRgb,
                ViewDimension = ShaderResourceViewDimension.Texture2DMultisampled,
                Shader4ComponentMapping = 5768
            }, textures.GetOpaqueCpuDescriptor(SceneTextureResources.OpaqueSamplesDescriptor));
        }
    }

    /// <summary>Checks sample-copy compatibility before allocation or command recording.</summary>
    /// <param name="source">Borrowed original scene color, absent only in single-sample mode.</param>
    /// <param name="width">Admitted physical snapshot width.</param>
    /// <param name="height">Admitted physical snapshot height.</param>
    /// <exception cref="ArgumentException">The source cannot supply an exact full-subresource sample copy.</exception>
    private void ValidateSamplesSource(ID3D12Resource? source, uint width, uint height)
    {
        if (_sampleCount == 1)
        {
            if (source is not null)
            {
                throw new ArgumentException("Single-sample snapshots do not accept a multisample source.",
                    nameof(source));
            }

            return;
        }

        ArgumentNullException.ThrowIfNull(source);
        ObjectDisposedException.ThrowIf(source.NativePointer == 0, source);
        var description = source.Description;
        if (description.Dimension != ResourceDimension.Texture2D || description.Format != Format.B8G8R8A8_Typeless ||
            description.Width != width || description.Height != height || description.MipLevels != 1 ||
            description.DepthOrArraySize != 1 || description.SampleDescription.Count != _sampleCount ||
            description.SampleDescription.Quality != 0)
        {
            throw new ArgumentException(
                "The opaque sample copy requires a matching BGRA scene texture and sample layout.", nameof(source));
        }
    }

    /// <summary>Compiles the copy and dependent mip chain once per snapshot allocation.</summary>
    /// <param name="mips">Complete admitted snapshot level count.</param>
    /// <param name="includeSamples">Includes a second copy retaining the original multisample color.</param>
    /// <returns>An immutable pass order with exact source and mip baseline states.</returns>
    private static ShaderPassPlan CreatePassPlan(ushort mips, bool includeSamples)
    {
        var resources = new ShaderPassResource[mips + 1 + (includeSamples ? 2 : 0)];
        resources[0] = new ShaderPassResource(0, 0, ResourceStates.RenderTarget);
        for (var mip = 0; mip < mips; mip++)
        {
            resources[mip + 1] = new ShaderPassResource(1, checked((uint)mip), ResourceStates.PixelShaderResource);
        }

        var passes = new ShaderPassDefinition[mips];
        if (includeSamples)
        {
            resources[mips + 1] = new ShaderPassResource(2, 0, ResourceStates.RenderTarget);
            resources[mips + 2] = new ShaderPassResource(3, 0, ResourceStates.PixelShaderResource);
            passes[0] = new ShaderPassDefinition("opaque-copy", [
                new ShaderPassUse(0, ResourceStates.CopySource), new ShaderPassUse(1, ResourceStates.CopyDest),
                new ShaderPassUse(mips + 1, ResourceStates.CopySource),
                new ShaderPassUse(mips + 2, ResourceStates.CopyDest)
            ], []);
        }
        else
        {
            passes[0] = new ShaderPassDefinition("opaque-copy",
                [new ShaderPassUse(0, ResourceStates.CopySource), new ShaderPassUse(1, ResourceStates.CopyDest)], []);
        }

        for (var mip = 1; mip < mips; mip++)
        {
            passes[mip] = new ShaderPassDefinition($"opaque-mip-{mip}",
            [
                new ShaderPassUse(mip, ResourceStates.PixelShaderResource),
                new ShaderPassUse(mip + 1, ResourceStates.RenderTarget)
            ], [passes[mip - 1].Name]);
        }

        return new ShaderPassPlan(resources, passes);
    }

    /// <summary>Validates a target before frame recording and reuses at most two borrowed swap-chain binding sets.</summary>
    /// <param name="source">Next exact single-sample target, retained by the enclosing surface.</param>
    /// <param name="samplesSource">Original color samples retained by the enclosing renderer, or null.</param>
    private void PrepareSource(ID3D12Resource source, ID3D12Resource? samplesSource)
    {
        foreach (var entry in _boundSources)
        {
            if (entry is { } known && ReferenceEquals(known.Source, source) &&
                ReferenceEquals(known.Samples, samplesSource))
            {
                _preparedSource = source;
                _preparedSamplesSource = samplesSource;
                _preparedBindings = known.Bindings;
                return;
            }
        }

        var bindings = _sampleCount > 1
            ? _passes!.Bind([
                new ShaderPassResourceBinding(source), _snapshotBinding!, new ShaderPassResourceBinding(samplesSource!),
                _samplesBinding!
            ])
            : _passes!.Bind([new ShaderPassResourceBinding(source), _snapshotBinding!]);
        _boundSources[_nextSource] = (source, samplesSource, bindings);
        _nextSource = (_nextSource + 1) % _boundSources.Length;
        _preparedSource = source;
        _preparedSamplesSource = samplesSource;
        _preparedBindings = bindings;
    }

    /// <summary>Writes one bounded sRGB view, preserving linear filtering of the encoded scene color.</summary>
    /// <param name="textures">Existing shader-visible descriptor owner.</param>
    /// <param name="slot">Reserved full-chain or individual-level descriptor index.</param>
    /// <param name="firstMip">First visible resource level.</param>
    /// <param name="count">Number of visible consecutive levels.</param>
    private void WriteView(SceneTextureResources textures, int slot, uint firstMip, uint count)
    {
        device.Device.CreateShaderResourceView(_color, new ShaderResourceViewDescription
        {
            Format = Format.B8G8R8A8_UNorm_SRgb,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = 5768,
            Texture2D = new Texture2DShaderResourceView { MostDetailedMip = firstMip, MipLevels = count }
        }, textures.GetOpaqueCpuDescriptor(slot));
    }

    /// <summary>Snapshots opaque draws and generates all roughness levels in the same native recording.</summary>
    /// <param name="commands">Recorder belonging to the borrowed device.</param>
    /// <param name="source">Single-sample BGRA scene target, currently in RenderTarget state.</param>
    /// <param name="textures">Existing descriptors, already bound on this recorder.</param>
    /// <param name="pipeline">Shared fullscreen filter pipeline and root signature.</param>
    /// <typeparam name="TContext">Caller-owned scene state required for complete binding restoration.</typeparam>
    /// <param name="context">Stable caller context passed to binding restoration.</param>
    /// <param name="restoreBindings">Re-establishes caller state before subsequent draws.</param>
    /// <param name="cancellationToken">Checked before/between passes and after restoration.</param>
    /// <remarks>
    ///     On success each mip returns to PixelShaderResource and the source returns to RenderTarget. Failed recordings fault
    ///     the enclosing renderer and are never replayed with guessed resource states.
    /// </remarks>
    internal void Record<TContext>(ID3D12GraphicsCommandList commands, ID3D12Resource source,
        SceneTextureResources textures, ScenePipelineResources pipeline, TContext context,
        Action<ID3D12GraphicsCommandList, TContext> restoreBindings, CancellationToken cancellationToken)
    {
        device.VerifyRecording(commands);
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_color is null || _mips == 0 || _preparedBindings is null || !ReferenceEquals(source, _preparedSource))
        {
            throw new InvalidOperationException("The opaque snapshot has no matching prepared source.");
        }

        _preparedBindings.Record(commands, (Snapshot: this, Source: source, Textures: textures, Pipeline: pipeline,
                Context: context, Restore: restoreBindings),
            static (recorder, pass, state) =>
                state.Snapshot.RecordPass(recorder, pass, state.Source, state.Textures, state.Pipeline),
            static (recorder, state) => state.Restore(recorder, state.Context), cancellationToken);
    }

    /// <summary>Records a prepared copy or one mip draw after the shared executor has established its declared states.</summary>
    /// <param name="commands">Borrowed current recorder with outputs unbound.</param>
    /// <param name="pass">Zero for the copy; otherwise the destination mip index.</param>
    /// <param name="source">Prepared scene color target.</param>
    /// <param name="textures">Retained descriptor heaps and snapshot views.</param>
    /// <param name="pipeline">Prepared downsample PSO and root layout.</param>
    private void RecordPass(ID3D12GraphicsCommandList commands, int pass, ID3D12Resource source,
        SceneTextureResources textures, ScenePipelineResources pipeline)
    {
        if (pass == 0)
        {
            commands.CopyTextureRegion(new TextureCopyLocation(_color!), 0, 0, 0, new TextureCopyLocation(source));
            if (_samples is not null)
            {
                commands.CopyResource(_samples, _preparedSamplesSource!);
            }

            return;
        }

        textures.Bind(commands);
        commands.SetGraphicsRootSignature(pipeline.RootSignature);
        commands.SetPipelineState(pipeline.DownsamplePipeline);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        var width = Math.Max(_width >> pass, 1);
        var height = Math.Max(_height >> pass, 1);
        commands.OMSetRenderTargets(new CpuDescriptorHandle(_targets!.GetCPUDescriptorHandleForHeapStart(), pass,
            _targetIncrement));
        commands.RSSetViewport(new Viewport(0, 0, width, height, 0, 1));
        commands.RSSetScissorRect(checked((int)width), checked((int)height));
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.OpaqueTextureRootParameter,
            textures.GetOpaqueGpuDescriptor(pass));
        commands.DrawInstanced(3, 1, 0, 0);
    }
}
