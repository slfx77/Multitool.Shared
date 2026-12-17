// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;

namespace Slfx77.Multitool.NativeRendering.Sample;

/// <summary>Owns one immutable native constant buffer after its cache reserves aligned allocation bytes.</summary>
/// <param name="color">Literal color selected by the sample shader.</param>
internal sealed class TriangleColorResource(uint color) : IDisposable
{
    private ID3D12Resource? _buffer;
    private bool _initializationAttempted;

    /// <summary>Gets the immutable source value for this exact allocation.</summary>
    internal uint Color { get; } = color;

    /// <summary>Gets the borrowed native buffer while its enclosing cache entry owns it.</summary>
    internal ID3D12Resource Buffer =>
        _buffer ?? throw new InvalidOperationException("The color buffer is not available.");

    /// <summary>Releases the buffer only after the caller proves all its GPU users have retired.</summary>
    /// <remarks>A failed native disposal leaves the handle available for another attempt.</remarks>
    public void Dispose()
    {
        _buffer?.Dispose();
        _buffer = null;
    }

    /// <summary>Creates and fills the buffer once, retaining any partial allocation for retryable cleanup.</summary>
    /// <param name="device">The existing borrowed device, used only inside the admitted frame callback.</param>
    internal void Initialize(ID3D12Device device)
    {
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Color initialization is one-shot.");
        }

        _initializationAttempted = true;
        _buffer = device.CreateCommittedResource<ID3D12Resource>(HeapProperties.UploadHeapProperties, HeapFlags.None,
            ResourceDescription.Buffer(256), ResourceStates.GenericRead);
        var data = _buffer.Map<uint>(0, 64);
        try
        {
            data.Clear();
            data[0] = Color;
        }
        finally
        {
            _buffer.Unmap(0);
        }
    }
}
