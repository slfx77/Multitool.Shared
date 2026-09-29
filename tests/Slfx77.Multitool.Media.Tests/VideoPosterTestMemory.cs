using System.Buffers;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Separates declared frame-buffer length from pixel access for admission and deterministic cancellation tests.</summary>
internal sealed class VideoPosterTestMemory : MemoryManager<byte>
{
    private readonly int _length;
    private readonly Action? _onAccess;
    private readonly byte[]? _pixels;
    private bool _disposed;

    /// <summary>Creates declared image memory without allocating or accessing its advertised pixel extent.</summary>
    /// <param name="length">The byte length exposed to image dimension validation.</param>
    /// <param name="pixels">Optional real pixels; omitted when admission must reject the frame before access.</param>
    /// <param name="onAccess">An optional action invoked when copying first requests a pixel span.</param>
    public VideoPosterTestMemory(int length, byte[]? pixels = null, Action? onAccess = null)
    {
        _length = length;
        _pixels = pixels;
        _onAccess = onAccess;
    }

    /// <summary>Gets declared memory without calling GetSpan or allocating the advertised buffer.</summary>
    public ReadOnlyMemory<byte> Pixels => CreateMemory(_length);

    /// <summary>Gets the number of attempts to access actual pixel memory.</summary>
    public int AccessCount { get; private set; }

    /// <summary>Records pixel access and optionally cancels copying before returning the real test buffer.</summary>
    /// <returns>The backing pixels when this fixture permits access.</returns>
    /// <exception cref="InvalidOperationException">The test supplied no backing pixels because admission should have failed.</exception>
    public override Span<byte> GetSpan()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        AccessCount++;
        _onAccess?.Invoke();
        return _pixels ??
               throw new InvalidOperationException("An unbacked frame must be rejected before pixel access.");
    }

    /// <summary>Rejects pinning, which the managed poster operation does not require.</summary>
    /// <param name="elementIndex">The requested pin offset.</param>
    /// <returns>No handle because this fixture does not support pinning.</returns>
    /// <exception cref="NotSupportedException">Pinning was requested.</exception>
    public override MemoryHandle Pin(int elementIndex = 0)
    {
        throw new NotSupportedException();
    }

    /// <summary>Completes the unused pinning contract without native resources.</summary>
    public override void Unpin()
    {
    }

    /// <summary>Prevents later access to the caller-retired synthetic memory.</summary>
    /// <param name="disposing">Whether disposal was explicitly requested.</param>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
    }
}
