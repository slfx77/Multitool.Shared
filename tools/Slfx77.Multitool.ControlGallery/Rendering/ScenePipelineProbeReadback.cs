using Slfx77.Multitool.WinUI.Direct3D12;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Owns a real padded render-target readback, registered before any allocation or native Map.</summary>
/// <param name="device">Borrowed graphics owner retained through all native users and cleanup.</param>
internal sealed class ScenePipelineProbeReadback(Direct3D12Device device) : IDisposable
{
    private ID3D12Resource? _resource;
    private PlacedSubresourceFootPrint _footprint;
    private int _byteLength;

    /// <summary>Gets the actual native copy row pitch, including padding.</summary>
    internal uint RowPitch => _footprint.Footprint.RowPitch;
    /// <summary>Gets the actual native subresource offset.</summary>
    internal ulong Offset => _footprint.Offset;
    /// <summary>Gets the admitted exact physical width.</summary>
    internal uint Width => _footprint.Footprint.Width;
    /// <summary>Gets the admitted exact physical height.</summary>
    internal uint Height => _footprint.Footprint.Height;

    /// <summary>Queries and validates the actual footprint, then allocates its already-owned READBACK destination.</summary>
    /// <param name="source">Borrowed current or just-presented swap buffer, retained by its surface.</param>
    internal unsafe void Initialize(ID3D12Resource source)
    {
        device.VerifyAccess();
        var description = source.Description;
        if (description.Format != Format.B8G8R8A8_UNorm || description.DepthOrArraySize != 1 || description.MipLevels != 1)
            throw new InvalidOperationException("Unexpected native scene target description.");
        PlacedSubresourceFootPrint footprint = default;
        uint rows = 0;
        ulong rowBytes = 0;
        device.Device.GetCopyableFootprints(description, 0, 1, 0, &footprint, &rows, &rowBytes, out var total);
        if (rowBytes != description.Width * 4 || rows != description.Height ||
            footprint.Footprint.RowPitch < rowBytes || footprint.Footprint.RowPitch % 256 != 0 ||
            footprint.Offset % 512 != 0 || total > 64 * 1024 * 1024 || total == 0 ||
            footprint.Offset + (rows - 1UL) * footprint.Footprint.RowPitch + rowBytes > total)
            throw new InvalidOperationException("Unexpected or unbounded native target footprint.");
        _footprint = footprint;
        _byteLength = checked((int)total);
        _resource = device.Device.CreateCommittedResource<ID3D12Resource>(new HeapProperties(HeapType.Readback),
            HeapFlags.None, ResourceDescription.Buffer(total), ResourceStates.CopyDest);
    }

    /// <summary>Copies actual target bytes and restores the original state before production Present.</summary>
    /// <param name="commands">The exact active production command recorder.</param>
    /// <param name="source">Borrowed initialized target used when preflighting this readback.</param>
    /// <param name="state">Actual tracked source state, RenderTarget or Present for the distinct probe paths.</param>
    internal void Record(ID3D12GraphicsCommandList commands, ID3D12Resource source, ResourceStates state)
    {
        device.VerifyRecording(commands);
        commands.ResourceBarrierTransition(source, state, ResourceStates.CopySource);
        commands.CopyTextureRegion(new TextureCopyLocation(_resource!, _footprint), 0, 0, 0,
            new TextureCopyLocation(source, 0));
        commands.ResourceBarrierTransition(source, ResourceStates.CopySource, state);
    }

    /// <summary>Waits for an actual fresh submitted fence before Map; a Map call never substitutes for GPU proof.</summary>
    /// <returns>Owned raw pitched BGRA bytes copied from the real READBACK heap.</returns>
    internal byte[] Read()
    {
        var previous = device.LastSignaledFence;
        device.PrepareResourceUpdates();
        if (device.LastSignaledFence <= previous || device.LastCompletedFence < device.LastSignaledFence ||
            device.LastCompletedFence == ulong.MaxValue || device.Device.DeviceRemovedReason.Failure)
            throw new InvalidOperationException("The target copy lacks a fresh healthy completed GPU fence.");
        var mapped = _resource!.Map<byte>(0, _byteLength);
        try { return mapped.ToArray(); }
        finally { _resource.Unmap(0, new Vortice.Direct3D12.Range(0, 0)); }
    }

    /// <summary>Releases only after the containing probe proves retirement; a failed release retains its owner.</summary>
    public void Dispose()
    {
        _resource?.Dispose();
        _resource = null;
    }
}
