using System.Buffers;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Observes borrowed pixel access independently of dimension and budget validation.</summary>
internal sealed class RgbaMipChainTestMemory : MemoryManager<byte>
{
    private readonly byte[] _pixels;

    /// <summary>Retains a test-owned array whose lifetime is observed separately from mip generation.</summary>
    /// <param name="pixels">The exact backing bytes.</param>
    public RgbaMipChainTestMemory(byte[] pixels)
    {
        _pixels = pixels;
    }

    /// <summary>Gets the number of requests for actual pixel memory.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Gets whether the source owner has been disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gets or sets an action invoked only when pixel memory is requested.</summary>
    public Action? WhenRead { get; set; }

    /// <summary>Records access and exposes the retained bytes until the test disposes their owner.</summary>
    /// <returns>The exact backing array span.</returns>
    public override Span<byte> GetSpan()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ReadCount++;
        WhenRead?.Invoke();
        return _pixels;
    }

    /// <summary>Rejects pinning because these tests need only managed pixel reads.</summary>
    /// <param name="elementIndex">The unused requested element.</param>
    /// <returns>No handle is returned.</returns>
    /// <exception cref="NotSupportedException">This test source does not provide native pins.</exception>
    public override MemoryHandle Pin(int elementIndex = 0)
    {
        throw new NotSupportedException();
    }

    /// <summary>Completes the required memory-owner contract; this source never creates pins.</summary>
    public override void Unpin()
    {
        // Pin always rejects requests, so there is no native handle to release.
    }

    /// <summary>Records that the owner was released without clearing the caller's backing array.</summary>
    /// <param name="disposing">Whether disposal was explicitly requested.</param>
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
    }
}
