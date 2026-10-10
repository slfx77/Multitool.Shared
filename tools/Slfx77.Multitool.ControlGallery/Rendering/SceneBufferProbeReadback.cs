using System.Reflection;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Owns one real GPU copy destination; its containing probe retains it before initialization.</summary>
/// <param name="device">Borrowed initialized device retained through all readback cleanup.</param>
/// <param name="byteLength">Positive admitted logical byte count.</param>
internal sealed class SceneBufferProbeReadback(Direct3D12Device device, int byteLength) : IDisposable
{
    private ID3D12Resource? _resource;

    /// <summary>Allocates a READBACK heap resource in COPY_DEST state before any recording or Map.</summary>
    internal void Initialize() => _resource = device.Device.CreateCommittedResource<ID3D12Resource>(
        new HeapProperties(HeapType.Readback), HeapFlags.None,
        ResourceDescription.Buffer(checked((ulong)byteLength)), ResourceStates.CopyDest);

    /// <summary>Records the actual copy of one packed range; the caller submits through the production device owner.</summary>
    /// <param name="commands">Borrowed active production recorder.</param>
    /// <param name="source">Borrowed frozen scene upload page in GENERIC_READ, including COPY_SOURCE.</param>
    /// <param name="sourceOffset">The range's byte offset in the page.</param>
    internal void Record(ID3D12GraphicsCommandList commands, ID3D12Resource source, int sourceOffset) =>
        commands.CopyBufferRegion(_resource!, 0, source, checked((ulong)sourceOffset), checked((ulong)byteLength));

    /// <summary>Maps only after callback-free production fence proof, then copies into owned managed evidence.</summary>
    /// <returns>Actual GPU-written bytes; Map itself is never treated as synchronization.</returns>
    internal byte[] Read()
    {
        device.PrepareResourceUpdates();
        var bytes = _resource!.Map<byte>(0, byteLength);
        try { return bytes.ToArray(); }
        finally { _resource.Unmap(0, new Vortice.Direct3D12.Range(0, 0)); }
    }

    /// <summary>Releases only after the containing probe proves native users retired; failed release remains reachable.</summary>
    public void Dispose()
    {
        _resource?.Dispose();
        _resource = null;
    }

    /// <summary>Reads an explicitly inventoried private ownership field, failing closed on a changed source layout.</summary>
    /// <typeparam name="T">Exact expected runtime field type.</typeparam>
    /// <param name="owner">Frozen production owner whose field is borrowed for inspection only.</param>
    /// <param name="name">Exact documented private field name; no field mutation is allowed.</param>
    /// <returns>The borrowed value, never transferred or disposed by this accessor.</returns>
    internal static T Field<T>(object owner, string name) =>
        owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(owner) is T value
            ? value : throw new InvalidOperationException("Frozen dev inspection field is unavailable: " + name);

    /// <summary>Borrows the actual native scene resource for CopyBufferRegion without reading mapped upload memory.</summary>
    /// <param name="buffer">Exact upload owner retained by the graph.</param>
    /// <returns>Borrowed COM resource; graph ownership remains unchanged.</returns>
    internal static ID3D12Resource Resource(SceneUploadBuffer buffer) => buffer.Resource;
}
