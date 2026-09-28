using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Retains the opaque scene and a linear-filtered mip chain for thin-surface transmission.</summary>
/// <remarks>Like Bethesda's opaque water snapshot, this owner unbinds color targets before copying.
/// Both live rendering and capture use this path. Resizing and disposal require GPU retirement;
/// descriptors live in the renderer's existing heap, so sampling never changes descriptor heaps.</remarks>
/// <param name="device">Borrowed device retained by the enclosing renderer.</param>
internal sealed class SceneOpaqueSnapshot(Direct3D12Device device) : IDisposable
{
    private RetiredResourceDisposal _resources = new();
    private ID3D12Resource? _color;
    private ID3D12DescriptorHeap? _targets;
    private uint _targetIncrement;
    private uint _width;
    private uint _height;
    private ushort _mips;
    private ulong _allocation;
    private bool _stopping;

    /// <summary>Admits the entire aligned chain before replacing already-retired resources.</summary>
    /// <param name="width">Positive physical width, at most the D3D12 texture limit.</param>
    /// <param name="height">Positive physical height, at most the D3D12 texture limit.</param>
    /// <param name="maximumBytes">Independent aligned snapshot allocation allowance.</param>
    /// <param name="textures">Initialized owner of the reserved snapshot descriptors.</param>
    /// <exception cref="ArgumentOutOfRangeException">Dimensions or the allocation exceed their limits.</exception>
    internal void Prepare(uint width, uint height, ulong maximumBytes, SceneTextureResources textures)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 16384u);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, 16384u);
        device.PrepareResourceUpdates();
        if (_color is not null && width == _width && height == _height)
        {
            if (_allocation > maximumBytes) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            return;
        }
        var mips = checked((ushort)(1 + System.Numerics.BitOperations.Log2(Math.Max(width, height))));
        var description = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, width, height,
            1, mips, 1, 0, ResourceFlags.AllowRenderTarget);
        var allocation = device.Device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (allocation == 0 || allocation == ulong.MaxValue)
            throw new InvalidOperationException("The adapter rejected the opaque scene snapshot.");
        if (allocation > maximumBytes)
            throw new ArgumentOutOfRangeException(nameof(maximumBytes), "The opaque scene snapshot exceeds its allocation budget.");
        _resources.Dispose();
        _resources = new RetiredResourceDisposal();
        _color = null;
        _targets = null;
        _color = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, ResourceStates.PixelShaderResource);
        _resources.Add(_color, "opaque scene mip resource");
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
            }, new CpuDescriptorHandle(_targets.GetCPUDescriptorHandleForHeapStart(), checked((int)mip), _targetIncrement));
        }
        _width = width;
        _height = height;
        _mips = mips;
        _allocation = allocation;
    }

    /// <summary>Writes one bounded sRGB view, preserving linear filtering of the encoded scene color.</summary>
    /// <param name="textures">Existing shader-visible descriptor owner.</param>
    /// <param name="slot">Reserved full-chain or individual-level descriptor index.</param>
    /// <param name="firstMip">First visible resource level.</param>
    /// <param name="count">Number of visible consecutive levels.</param>
    private void WriteView(SceneTextureResources textures, int slot, uint firstMip, uint count)
        => device.Device.CreateShaderResourceView(_color, new ShaderResourceViewDescription
        {
            Format = Format.B8G8R8A8_UNorm_SRgb,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = 5768,
            Texture2D = new Texture2DShaderResourceView { MostDetailedMip = firstMip, MipLevels = count }
        }, textures.GetOpaqueCpuDescriptor(slot));

    /// <summary>Snapshots opaque draws and generates all roughness levels in the same native recording.</summary>
    /// <param name="commands">Recorder belonging to the borrowed device.</param>
    /// <param name="source">Single-sample BGRA scene target, currently in RenderTarget state.</param>
    /// <param name="textures">Existing descriptors, already bound on this recorder.</param>
    /// <param name="pipeline">Shared fullscreen filter pipeline and root signature.</param>
    /// <remarks>The caller restores its viewport and color/depth targets afterward. Each completed
    /// mip returns to PixelShaderResource; the source returns to RenderTarget. Failed recordings fault
    /// the enclosing renderer and are never replayed with guessed resource states.</remarks>
    internal void Record(ID3D12GraphicsCommandList commands, ID3D12Resource source,
        SceneTextureResources textures, ScenePipelineResources pipeline)
    {
        device.VerifyRecording(commands);
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_color is null || _mips == 0) throw new InvalidOperationException("The opaque snapshot is not prepared.");
        commands.UnsetRenderTargets();
        commands.ResourceBarrierTransition(source, ResourceStates.RenderTarget, ResourceStates.CopySource);
        commands.ResourceBarrierTransition(_color, ResourceStates.PixelShaderResource, ResourceStates.CopyDest, 0);
        commands.CopyTextureRegion(new TextureCopyLocation(_color, 0), 0, 0, 0, new TextureCopyLocation(source, 0));
        commands.ResourceBarrierTransition(source, ResourceStates.CopySource, ResourceStates.RenderTarget);
        commands.ResourceBarrierTransition(_color, ResourceStates.CopyDest, ResourceStates.PixelShaderResource, 0);
        commands.SetPipelineState(pipeline.DownsamplePipeline);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        for (uint mip = 1; mip < _mips; mip++)
        {
            var width = Math.Max(_width >> checked((int)mip), 1);
            var height = Math.Max(_height >> checked((int)mip), 1);
            commands.ResourceBarrierTransition(_color, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget, mip);
            commands.OMSetRenderTargets(new CpuDescriptorHandle(_targets!.GetCPUDescriptorHandleForHeapStart(), checked((int)mip), _targetIncrement));
            commands.RSSetViewport(new Viewport(0, 0, width, height, 0, 1));
            commands.RSSetScissorRect(checked((int)width), checked((int)height));
            commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.OpaqueTextureRootParameter,
                textures.GetOpaqueGpuDescriptor(checked((int)mip)));
            commands.DrawInstanced(3, 1, 0, 0);
            commands.UnsetRenderTargets();
            commands.ResourceBarrierTransition(_color, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource, mip);
        }
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.OpaqueTextureRootParameter, textures.GetOpaqueGpuDescriptor(0));
    }

    /// <summary>Releases resources only after the enclosing renderer has retired every GPU use.</summary>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
        _color = null;
        _targets = null;
        _allocation = 0;
    }
}
