using System.Buffers;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exposes non-array GLB memory and invalidates its bytes when its owner is released.</summary>
/// <param name="bytes">The fixture's private backing storage, cleared on disposal.</param>
internal sealed class GlbImportTestMemory(byte[] bytes) : MemoryManager<byte>
{
    /// <summary>Whether the caller has released this memory owner.</summary>
    internal bool IsDisposed { get; private set; }

    /// <summary>Returns the exact caller-owned bytes until disposal.</summary>
    /// <returns>The complete borrowed byte range.</returns>
    /// <exception cref="ObjectDisposedException">The owner has been released.</exception>
    public override Span<byte> GetSpan()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return bytes;
    }

    /// <summary>Rejects native pins; the importer must support ordinary managed memory access.</summary>
    /// <param name="elementIndex">Unused requested byte offset.</param>
    /// <returns>No handle is produced.</returns>
    /// <exception cref="NotSupportedException">This test owner does not support pinning.</exception>
    public override MemoryHandle Pin(int elementIndex = 0)
    {
        throw new NotSupportedException();
    }

    /// <summary>Completes the memory-owner contract without native resources.</summary>
    public override void Unpin()
    {
        // Pin never produces a handle.
    }

    /// <summary>Destroys the original payload so retained source dependencies cannot satisfy assertions.</summary>
    /// <param name="disposing">Whether the caller explicitly released the owner.</param>
    protected override void Dispose(bool disposing)
    {
        bytes.AsSpan().Clear();
        IsDisposed = true;
    }
}
