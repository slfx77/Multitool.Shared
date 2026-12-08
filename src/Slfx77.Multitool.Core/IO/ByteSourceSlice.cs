// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.IO;

/// <summary>A window [start, start + length) over another byte source, such as a memory-dump region or a carved file.</summary>
/// <remarks>
///     Offsets are relative to the window: offset zero reads the inner source at <see cref="Start" />. A viewer that
///     should show the inner offsets sets its shown offset base to <see cref="Start" />. The slice copies nothing and
///     disposes the inner source only when told to own it. Slices may nest.
/// </remarks>
public sealed class ByteSourceSlice : IByteSource
{
    private readonly IByteSource _inner;
    private int _disposed;

    /// <summary>Validates a window that lies wholly inside the inner source.</summary>
    /// <param name="inner">The source the window reads.</param>
    /// <param name="start">The inner offset of the window's first byte.</param>
    /// <param name="length">The window's length.</param>
    /// <param name="ownsInner">Whether disposing the slice disposes <paramref name="inner" />.</param>
    /// <exception cref="ArgumentNullException">The inner source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The window is negative or reaches past the inner source.</exception>
    public ByteSourceSlice(IByteSource inner, long start, long length, bool ownsInner = false)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, inner.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, inner.Length - start);
        _inner = inner;
        Start = start;
        Length = length;
        OwnsInner = ownsInner;
    }

    /// <summary>The inner offset of the window's first byte.</summary>
    public long Start { get; }

    /// <summary>The window's length.</summary>
    public long Length { get; }

    /// <summary>Whether disposing the slice disposes the inner source.</summary>
    public bool OwnsInner { get; }

    /// <summary>The inner source's access.</summary>
    public ByteSourceAccess Access => _inner.Access;

    /// <summary>The inner source's retirement token.</summary>
    public CancellationToken SourceCancellation => _inner.SourceCancellation;

    /// <summary>Copies up to destination.Length bytes starting at offset; short only at Length.</summary>
    /// <param name="offset">The first byte to copy, relative to the window, from zero through <see cref="Length" />.</param>
    /// <param name="destination">The caller's buffer; its length bounds the read.</param>
    /// <param name="cancellationToken">Cancels this read without retiring the source.</param>
    /// <returns>The inner source's read of the same bytes, cut at the window's end.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative or greater than <see cref="Length" />.</exception>
    /// <exception cref="ObjectDisposedException">The slice was disposed.</exception>
    public ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, Length);
        var count = (int)Math.Min(destination.Length, Length - offset);
        return _inner.ReadAsync(Start + offset, destination[..count], cancellationToken);
    }

    /// <summary>Rejects later reads and disposes the inner source once when the slice owns it.</summary>
    /// <returns>The inner source's disposal when owned, otherwise a completed task. Repeated calls do nothing.</returns>
    public ValueTask DisposeAsync()
    {
        return Interlocked.Exchange(ref _disposed, 1) == 0 && OwnsInner
            ? _inner.DisposeAsync()
            : ValueTask.CompletedTask;
    }
}
