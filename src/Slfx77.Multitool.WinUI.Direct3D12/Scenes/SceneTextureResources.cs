using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns exact-index scene textures, retained uploads, paired sRGB/linear views and explicit single-mip samplers.</summary>
/// <remarks>Register this owner before Initialize. RecordUploads runs once on the caller's current shared BeginFrame;
/// Bind and draws follow it, and CompleteUploads follows a successful Present. Any recording or Present failure
/// requires retiring this owner; partially transitioned textures are never retried. Upload staging remains allocated
/// until disposal, which requires the containing session's GPU retirement proof. This owner creates no queue or submission.</remarks>
/// <param name="device">Borrowed shared device whose lifetime encloses all resources.</param>
/// <param name="pixels">Privately prepared RGBA8 pixels and exact selected pose/image identity.</param>
internal sealed unsafe class SceneTextureResources(Direct3D12Device device, SceneTexturePixels pixels) : IDisposable
{
    /// <summary>Conservative D3D12 shader-visible CBV/SRV/UAV descriptor cap, including the private fallback.</summary>
    private const int MaximumTextureDescriptors = 1_000_000;
    /// <summary>D3D12 shader-visible sampler cap, including the private default sampler.</summary>
    private const int MaximumSamplerDescriptors = 2048;
    /// <summary>D3D12's explicit default RGBA component mapping: 0, 1, 2, 3 plus the always-set mapping bit.</summary>
    private const uint DefaultShaderComponentMapping = 5768;

    private readonly RetiredResourceDisposal _resources = new();
    private readonly Dictionary<int, int> _imageDescriptors = [];
    private readonly Dictionary<int, int> _samplerDescriptors = [];
    private SceneTextureResource[] _textures = [];
    private ID3D12DescriptorHeap[] _heaps = [];
    private ID3D12DescriptorHeap? _textureHeap;
    private ID3D12DescriptorHeap? _samplerHeap;
    private uint _textureIncrement;
    private uint _samplerIncrement;
    private bool _initializationAttempted;
    private bool _initialized;
    private bool _stopping;
    private bool _recordingAttempted;
    private bool _recorded;
    private bool _uploadsComplete;

    /// <summary>Gets the admitted adapter-aligned default-texture and retained-upload allocation bytes, including white fallback.</summary>
    /// <remarks>Descriptor/driver overhead, CPU pixels, managed plans and other scene resources are separate budgets.</remarks>
    internal ulong AllocationBytes { get; private set; }

    /// <summary>Preflights every native allocation and descriptor count before creating the texture graph.</summary>
    /// <param name="maximumAllocationBytes">Maximum combined aligned default/upload resource bytes; staging remains retained through disposal.</param>
    /// <param name="cancellationToken">Cancellation checked during source preflight, allocation and row copies.</param>
    /// <exception cref="ArgumentOutOfRangeException">The complete allocation graph exceeds the supplied budget.</exception>
    /// <exception cref="InvalidOperationException">Initialization was attempted, a descriptor cap is exceeded, or a native footprint is invalid.</exception>
    /// <exception cref="OverflowException">A native or mapped byte domain is exceeded.</exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled; all partial native resources remain owned.</exception>
    internal void Initialize(ulong maximumAllocationBytes, CancellationToken cancellationToken)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted) throw new InvalidOperationException("Scene texture graph initialization is one-shot.");
        _initializationAttempted = true;
        cancellationToken.ThrowIfCancellationRequested();
        device.PrepareResourceUpdates();
        var samplers = ReferencedSamplers(cancellationToken);
        var textureCount = checked(pixels.Images.Count + 1);
        var textureDescriptorCount = checked(textureCount * 2);
        var samplerCount = checked(samplers.Count + 1);
        if (textureDescriptorCount > MaximumTextureDescriptors || samplerCount > MaximumSamplerDescriptors)
            throw new InvalidOperationException("The scene exceeds the shader-visible texture or sampler descriptor cap.");
        var allocations = new List<SceneTextureAllocation>(textureCount) { Preflight(-1, 1, 1) };
        ulong total = allocations[0].AllocationBytes;
        foreach (var entry in pixels.Images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var allocation = Preflight(entry.Key, entry.Value.Width, entry.Value.Height);
            allocations.Add(allocation);
            total = checked(total + allocation.AllocationBytes);
        }
        if (total > maximumAllocationBytes)
            throw new ArgumentOutOfRangeException(nameof(maximumAllocationBytes), "The complete texture/upload graph exceeds its aligned resource budget.");
        cancellationToken.ThrowIfCancellationRequested();
        AllocationBytes = total;
        InitializeHeaps(textureDescriptorCount, samplerCount);
        _textures = new SceneTextureResource[textureCount];
        for (var index = 0; index < allocations.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var allocation = allocations[index];
            var upload = new SceneUploadBuffer(device);
            _resources.Add(upload, "retained texture staging");
            var texture = new SceneTextureResource(device, allocation, upload);
            _resources.Add(texture, "scene default texture");
            _textures[index] = texture;
            texture.Initialize();
            upload.Initialize(allocation.UploadBytes);
            WriteRows(allocation, upload, cancellationToken);
            var firstDescriptor = checked(index * 2);
            CreateTextureViews(texture.Resource, firstDescriptor);
            _imageDescriptors.Add(allocation.ImageIndex, firstDescriptor);
        }
        var defaultSampler = CreateSampler(new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat));
        device.Device.CreateSampler(ref defaultSampler,
            _samplerHeap!.GetCPUDescriptorHandleForHeapStart());
        var samplerIndex = 1;
        foreach (var sourceIndex in samplers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceSampler = CreateSampler(pixels.Pose.Document.Samplers[sourceIndex]);
            device.Device.CreateSampler(ref sourceSampler,
                new CpuDescriptorHandle(_samplerHeap.GetCPUDescriptorHandleForHeapStart(), samplerIndex, _samplerIncrement));
            _samplerDescriptors.Add(sourceIndex, samplerIndex++);
        }
        cancellationToken.ThrowIfCancellationRequested();
        _initialized = true;
    }

    /// <summary>Records the complete initial upload exactly once; completed later frames require no upload commands.</summary>
    /// <param name="commands">The exact current shared BeginFrame recorder.</param>
    /// <exception cref="InvalidOperationException">Recording is foreign, previously failed, or awaits successful Present acknowledgement.</exception>
    /// <remarks>The attempted flag precedes all native calls. On any failure the caller must retire this graph, never retry it.</remarks>
    internal void RecordUploads(ID3D12GraphicsCommandList commands)
    {
        VerifyReady();
        device.VerifyRecording(commands);
        if (_uploadsComplete) return;
        if (_recordingAttempted) throw new InvalidOperationException("A texture upload recording cannot be retried before successful presentation.");
        _recordingAttempted = true;
        foreach (var texture in _textures) texture.RecordUpload(commands);
        _recorded = true;
    }

    /// <summary>Marks successful submission/presentation; the caller invokes this only after the shared Present returns successfully.</summary>
    /// <exception cref="InvalidOperationException">The initial complete recording has not succeeded.</exception>
    /// <remarks>This is not a GPU retirement proof. Upload staging remains owned until final retirement and disposal.</remarks>
    internal void CompleteUploads()
    {
        VerifyReady();
        if (!_recorded) throw new InvalidOperationException("Texture uploads have no complete recording to acknowledge.");
        _uploadsComplete = true;
    }

    /// <summary>Binds the two shader-visible descriptor heaps after uploads were recorded on the current initial frame.</summary>
    /// <param name="commands">The exact current shared BeginFrame recorder.</param>
    /// <exception cref="InvalidOperationException">The recorder is foreign or initial upload recording is incomplete.</exception>
    internal void Bind(ID3D12GraphicsCommandList commands)
    {
        VerifyReady();
        device.VerifyRecording(commands);
        if (!_recorded) throw new InvalidOperationException("Scene texture uploads must be recorded before binding for draws.");
        commands.SetDescriptorHeaps(_heaps);
    }

    /// <summary>Resolves exact source image/sampler identities, or the private white/default pair for an absent binding.</summary>
    /// <param name="binding">An exact selected source binding; no label/content aliases or unselected resources are admitted.</param>
    /// <param name="linear">Whether the role samples original UNORM data rather than sRGB base color.</param>
    /// <returns>Named borrowed texture and sampler handles valid until the retired owner is disposed.</returns>
    /// <exception cref="ArgumentException">The binding names an unprepared image or sampler.</exception>
    internal (GpuDescriptorHandle Texture, GpuDescriptorHandle Sampler) GetBinding(SceneTextureBinding? binding, bool linear = false)
    {
        VerifyReady();
        var texture = 0;
        var sampler = 0;
        if (binding is { } source && (source.ImageIndex < 0 || source.SamplerIndex < 0 ||
            !_imageDescriptors.TryGetValue(source.ImageIndex, out texture) ||
            !_samplerDescriptors.TryGetValue(source.SamplerIndex, out sampler)))
            throw new ArgumentException("The texture binding is outside the prepared selected source domain.", nameof(binding));
        var descriptor = checked(texture + (linear ? 1 : 0));
        return (new GpuDescriptorHandle(_textureHeap!.GetGPUDescriptorHandleForHeapStart(), descriptor, _textureIncrement),
            new GpuDescriptorHandle(_samplerHeap!.GetGPUDescriptorHandleForHeapStart(), sampler, _samplerIncrement));
    }

    /// <summary>Collects original sampler indices used by selected materials, preserving independent equal-valued sampler identities.</summary>
    /// <param name="cancellationToken">Cancellation observed per selected draw.</param>
    /// <returns>A sorted fixed source-index domain without a synthetic Core sampler.</returns>
    private SortedSet<int> ReferencedSamplers(CancellationToken cancellationToken)
    {
        var result = new SortedSet<int>();
        foreach (var instance in pixels.Pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = pixels.Pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is not { } materialIndex) continue;
            var material = pixels.Pose.Document.Materials[materialIndex];
            AddSampler(material.Texture, result);
            AddSampler(material.NormalTexture, result);
            AddSampler(material.OcclusionTexture, result);
            AddSampler(material.MetallicRoughnessTexture, result);
            AddSampler(material.SpecularTexture, result);
            AddSampler(material.EmissiveTexture, result);
        }
        return result;
    }

    /// <summary>Retains one original map sampler only when its exact image was included in pixel preparation.</summary>
    /// <param name="binding">An optional base-color, normal or occlusion map.</param>
    /// <param name="samplers">The selected source-index set, preserving equal-valued sampler identities.</param>
    private void AddSampler(SceneTextureBinding? binding, SortedSet<int> samplers)
    {
        if (binding is not { } source) return;
        if (!pixels.Images.ContainsKey(source.ImageIndex))
            throw new InvalidOperationException("Selected material pixels are missing from the exact prepared image set.");
        samplers.Add(source.SamplerIndex);
    }

    /// <summary>Creates color and data interpretations of one shared resource without copying or re-encoding its pixels.</summary>
    /// <param name="resource">The initialized typeless RGBA8 source, retained through GPU retirement.</param>
    /// <param name="firstDescriptor">The admitted sRGB slot; its following slot is linear UNORM.</param>
    private void CreateTextureViews(ID3D12Resource resource, int firstDescriptor)
    {
        for (var view = 0; view < 2; view++)
        {
            device.Device.CreateShaderResourceView(resource, new ShaderResourceViewDescription
            {
                Format = view == 0 ? Format.R8G8B8A8_UNorm_SRgb : Format.R8G8B8A8_UNorm,
                ViewDimension = ShaderResourceViewDimension.Texture2D,
                Shader4ComponentMapping = DefaultShaderComponentMapping,
                Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0, ResourceMinLODClamp = 0 }
            }, new CpuDescriptorHandle(_textureHeap!.GetCPUDescriptorHandleForHeapStart(),
                checked(firstDescriptor + view), _textureIncrement));
        }
    }

    /// <summary>Queries the real single-subresource footprint and both aligned resource allocations without allocating either resource.</summary>
    /// <param name="imageIndex">The exact source identity or private fallback sentinel.</param>
    /// <param name="width">Positive admitted RGBA8 width.</param>
    /// <param name="height">Positive admitted RGBA8 height.</param>
    /// <returns>The checked original-size description, row layout and complete allocation cost.</returns>
    /// <exception cref="InvalidOperationException">The adapter's layout or allocation is incompatible with the admitted image.</exception>
    /// <exception cref="OverflowException">Mapped footprint or row arithmetic exceeds the managed domain.</exception>
    private SceneTextureAllocation Preflight(int imageIndex, int width, int height)
    {
        var description = ResourceDescription.Texture2D(Format.R8G8B8A8_Typeless, checked((uint)width), checked((uint)height), 1, 1);
        PlacedSubresourceFootPrint footprint = default;
        uint rows = 0;
        ulong rowBytes = 0;
        device.Device.GetCopyableFootprints(description, 0, 1, 0, &footprint, &rows, &rowBytes, out var totalBytes);
        var expectedRowBytes = checked(width * 4);
        var lastByte = checked(footprint.Offset + (rows == 0 ? 0 : (ulong)(rows - 1) * footprint.Footprint.RowPitch) + rowBytes);
        if (rows != (uint)height || rowBytes != (ulong)expectedRowBytes || footprint.Footprint.Width != (uint)width ||
            footprint.Footprint.Height != (uint)height || footprint.Footprint.Depth != 1 ||
            footprint.Footprint.RowPitch < rowBytes || footprint.Footprint.Format != description.Format ||
            totalBytes == 0 || totalBytes == ulong.MaxValue || lastByte > totalBytes)
            throw new InvalidOperationException("The native texture footprint differs from its admitted RGBA8 source.");
        var uploadBytes = checked((int)totalBytes);
        var allocation = device.Device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (allocation == 0 || allocation == ulong.MaxValue)
            throw new InvalidOperationException("The adapter rejected the scene texture allocation.");
        allocation = checked(allocation + SceneUploadBuffer.GetAllocationSize(device, uploadBytes));
        return new SceneTextureAllocation(imageIndex, description, footprint, rows, expectedRowBytes, uploadBytes, allocation);
    }

    /// <summary>Creates both descriptor owners before populating any individual view or sampler.</summary>
    /// <param name="textureCount">Already admitted paired view count, including both white fallback views.</param>
    /// <param name="samplerCount">Already admitted sampler count including default.</param>
    private void InitializeHeaps(int textureCount, int samplerCount)
    {
        _resources.Add(ReleaseTextureHeap, "scene shader-visible texture views");
        _resources.Add(ReleaseSamplerHeap, "scene shader-visible samplers");
        _textureHeap = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
        { Type = DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, DescriptorCount = checked((uint)textureCount), Flags = DescriptorHeapFlags.ShaderVisible });
        _samplerHeap = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
        { Type = DescriptorHeapType.Sampler, DescriptorCount = checked((uint)samplerCount), Flags = DescriptorHeapFlags.ShaderVisible });
        _heaps = [_textureHeap, _samplerHeap];
        _textureIncrement = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
        _samplerIncrement = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.Sampler);
    }

    /// <summary>Releases the retained texture heap after GPU retirement, clearing its identity only after successful release.</summary>
    private void ReleaseTextureHeap()
    {
        _textureHeap?.Dispose();
        _textureHeap = null;
    }

    /// <summary>Releases the retained sampler heap after GPU retirement, clearing its identity only after successful release.</summary>
    private void ReleaseSamplerHeap()
    {
        _samplerHeap?.Dispose();
        _samplerHeap = null;
    }

    /// <summary>Copies only real source row bytes into actual padded native row placements, without a full-image staging duplicate.</summary>
    /// <param name="allocation">Preflighted source identity and native layout.</param>
    /// <param name="upload">The already mapped retained upload owner.</param>
    /// <param name="cancellationToken">Cancellation observed for every source row.</param>
    private void WriteRows(SceneTextureAllocation allocation, SceneUploadBuffer upload, CancellationToken cancellationToken)
    {
        ReadOnlySpan<byte> data = allocation.ImageIndex < 0 ? [255, 255, 255, 255] : pixels.Images[allocation.ImageIndex].Pixels.Span;
        for (uint row = 0; row < allocation.RowCount; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceOffset = checked((int)row * allocation.RowBytes);
            var destinationOffset = checked((int)(allocation.Footprint.Offset + (ulong)row * allocation.Footprint.Footprint.RowPitch));
            upload.Write<byte>(data.Slice(sourceOffset, allocation.RowBytes), destinationOffset);
        }
    }

    /// <summary>Maps the explicit limited native profile: Automatic uses linear, min/mag remain independent, and no mip level is synthesized.</summary>
    /// <param name="source">The exact original sampler values.</param>
    /// <returns>A color sampler restricted to the one retained source mip.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A source enum is outside the validated contract.</exception>
    private static SamplerDescription CreateSampler(SceneSampler source)
    {
        var minLinear = IsLinear(source.MinFilter);
        var magLinear = IsLinear(source.MagFilter);
        var filter = (minLinear, magLinear) switch
        {
            (false, false) => Filter.MinMagMipPoint,
            (false, true) => Filter.MinPointMagLinearMipPoint,
            (true, false) => Filter.MinLinearMagMipPoint,
            (true, true) => Filter.MinMagLinearMipPoint,
        };
        return new SamplerDescription
        {
            Filter = filter, AddressU = AddressMode(source.WrapU), AddressV = AddressMode(source.WrapV),
            AddressW = TextureAddressMode.Clamp, MipLODBias = 0, MaxAnisotropy = 1,
            ComparisonFunction = ComparisonFunction.Never, MinLOD = 0, MaxLOD = 0
        };
    }

    /// <summary>Resolves only the current documented native Automatic/linear/nearest filtering profile.</summary>
    /// <param name="filter">Original source minification or magnification filter.</param>
    /// <returns>Whether that independent axis of filtering uses linear interpolation.</returns>
    private static bool IsLinear(SceneTextureFilter filter) => filter switch
    {
        SceneTextureFilter.Automatic or SceneTextureFilter.Linear => true,
        SceneTextureFilter.Nearest => false,
        _ => throw new ArgumentOutOfRangeException(nameof(filter)),
    };

    /// <summary>Preserves each authored texture-coordinate wrap axis independently.</summary>
    /// <param name="wrap">The original U or V wrapping mode.</param>
    /// <returns>The corresponding native addressing mode.</returns>
    private static TextureAddressMode AddressMode(SceneTextureWrap wrap) => wrap switch
    {
        SceneTextureWrap.Repeat => TextureAddressMode.Wrap,
        SceneTextureWrap.ClampToEdge => TextureAddressMode.Clamp,
        SceneTextureWrap.MirroredRepeat => TextureAddressMode.Mirror,
        _ => throw new ArgumentOutOfRangeException(nameof(wrap)),
    };

    /// <summary>Rejects use before complete initialization or after retirement, on the exact device owner thread.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The complete texture graph is not initialized.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized) throw new InvalidOperationException("The scene texture graph is not initialized.");
    }

    /// <summary>Releases textures, retained uploads and descriptors only after the containing session proves GPU retirement.</summary>
    /// <exception cref="AggregateException">A release failed; its owner stays retained for retry.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
        _textures = [];
        _heaps = [];
        _imageDescriptors.Clear();
        _samplerDescriptors.Clear();
        AllocationBytes = 0;
    }
}
