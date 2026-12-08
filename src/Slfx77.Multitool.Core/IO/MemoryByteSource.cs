// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.IO;

/// <summary>Bytes already in RAM, such as a decoded archive entry or a recovered file.</summary>
/// <remarks>
///     The source keeps a reference to the given memory and never copies it, so the caller must not change those
///     bytes while the source is in use. Reads complete synchronously and may run at the same time. Disposal only
///     rejects later reads; the memory is released when the last reference to it goes.
/// </remarks>
public sealed class MemoryByteSource : IByteSource
{
    private readonly ReadOnlyMemory<byte> _bytes;
    private int _disposed;

    /// <summary>Wraps bytes in RAM without copying them.</summary>
    /// <param name="bytes">The complete bytes; their length is the source length.</param>
    /// <param name="sourceCancellation">Canceled when the owner of the bytes retires them; none by default.</param>
    public MemoryByteSource(ReadOnlyMemory<byte> bytes, CancellationToken sourceCancellation = default)
    {
        _bytes = bytes;
        Length = bytes.Length;
        SourceCancellation = sourceCancellation;
    }

    /// <summary>The number of bytes given, kept after disposal.</summary>
    public long Length { get; }

    /// <summary>Always <see cref="ByteSourceAccess.RandomAccess" />.</summary>
    public ByteSourceAccess Access => ByteSourceAccess.RandomAccess;

    /// <summary>The token given at construction; never canceled when none was given.</summary>
    public CancellationToken SourceCancellation { get; }

    /// <summary>Copies up to destination.Length bytes starting at offset; short only at Length.</summary>
    /// <param name="offset">The first byte to copy, from zero through <see cref="Length" />.</param>
    /// <param name="destination">The caller's buffer; its length bounds the read.</param>
    /// <param name="cancellationToken">Cancels this read without retiring the source.</param>
    /// <returns>The completed count, or a canceled result when the call or the source was canceled.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative or greater than <see cref="Length" />.</exception>
    /// <exception cref="ObjectDisposedException">The source was disposed.</exception>
    public ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, Length);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<int>(cancellationToken);
        }

        if (SourceCancellation.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<int>(SourceCancellation);
        }

        var count = (int)Math.Min(destination.Length, Length - offset);
        _bytes.Span.Slice((int)offset, count).CopyTo(destination.Span);
        return ValueTask.FromResult(count);
    }

    /// <summary>Rejects later reads. Repeated calls do nothing.</summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync()
    {
        Volatile.Write(ref _disposed, 1);
        return ValueTask.CompletedTask;
    }
}
