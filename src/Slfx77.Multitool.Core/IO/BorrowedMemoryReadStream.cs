// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.IO;

/// <summary>Provides an independent bounded cursor over borrowed memory without copying its payload.</summary>
/// <remarks>
///     The caller keeps the memory and any memory manager alive and unchanged while reads are active.
///     Disposal drops this cursor's borrowed reference without disposing its memory owner. Different cursors
///     have independent positions; operations on the same cursor, including disposal, must not overlap.
/// </remarks>
public sealed class BorrowedMemoryReadStream : Stream
{
    private bool _disposed;
    private ReadOnlyMemory<byte> _memory;
    private int _position;

    /// <summary>Borrows exactly the supplied memory, including a slice or memory-manager-backed range.</summary>
    /// <param name="memory">The caller-owned range exposed through this cursor.</param>
    public BorrowedMemoryReadStream(ReadOnlyMemory<byte> memory)
    {
        _memory = memory;
    }

    /// <summary>Whether the cursor remains available for reading.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Whether the cursor remains available for bounded seeking.</summary>
    public override bool CanSeek => !_disposed;

    /// <summary>False because borrowed memory cannot be modified through this cursor.</summary>
    public override bool CanWrite => false;

    /// <summary>The borrowed range's byte length while the cursor is open.</summary>
    public override long Length
    {
        get
        {
            ThrowIfDisposed();
            return _memory.Length;
        }
    }

    /// <summary>The cursor's offset within the borrowed range, including its exact end.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The requested position is outside the range.</exception>
    public override long Position
    {
        get
        {
            ThrowIfDisposed();
            return _position;
        }
        set
        {
            ThrowIfDisposed();
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _memory.Length);
            _position = (int)value;
        }
    }

    /// <summary>Reads only the bytes available within this cursor's bounded memory.</summary>
    /// <param name="buffer">The caller-owned destination array.</param>
    /// <param name="offset">The first destination index.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <returns>The bytes copied, or zero at the range end.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Copies into the caller's destination and advances only this independent cursor.</summary>
    /// <param name="buffer">The destination whose length bounds the read.</param>
    /// <returns>The bytes copied, or zero for an empty destination or the range end.</returns>
    public override int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();
        var count = Math.Min(buffer.Length, _memory.Length - _position);
        _memory.Span.Slice(_position, count).CopyTo(buffer);
        _position += count;
        return count;
    }

    /// <summary>Reads one byte without allocating a buffer.</summary>
    /// <returns>The byte value, or -1 at the range end.</returns>
    public override int ReadByte()
    {
        ThrowIfDisposed();
        return _position == _memory.Length ? -1 : _memory.Span[_position++];
    }

    /// <summary>Reads an array segment through the cancellable memory implementation.</summary>
    /// <param name="buffer">The caller-owned destination array.</param>
    /// <param name="offset">The first destination index.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <param name="cancellationToken">Cancels this read before changing its position.</param>
    /// <returns>The completed read or cancellation task.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Reads directly into borrowed destination memory without queuing work or allocating a payload copy.</summary>
    /// <param name="buffer">The destination whose length bounds the read.</param>
    /// <param name="cancellationToken">Cancels this read before changing its position.</param>
    /// <returns>The completed read or cancellation result.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return cancellationToken.IsCancellationRequested
            ? ValueTask.FromCanceled<int>(cancellationToken)
            : ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Moves only this cursor within its declared range.</summary>
    /// <param name="offset">The displacement from the selected origin.</param>
    /// <param name="origin">The beginning, current position or end of the range.</param>
    /// <returns>The new position relative to the range start.</returns>
    /// <exception cref="ArgumentException">The seek origin is unknown.</exception>
    /// <exception cref="IOException">The requested position overflows or lies outside the range.</exception>
    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfDisposed();
        var start = origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => _position,
            SeekOrigin.End => _memory.Length,
            _ => throw new ArgumentException("Unknown seek origin.", nameof(origin))
        };
        long position;
        try
        {
            position = checked(start + offset);
        }
        catch (OverflowException exception)
        {
            throw new IOException("The seek extends beyond the borrowed byte range.", exception);
        }

        if (position < 0 || position > _memory.Length)
        {
            throw new IOException("The seek extends beyond the borrowed byte range.");
        }

        _position = (int)position;
        return position;
    }

    /// <summary>Checks cursor lifetime; borrowed memory has no output buffer to flush.</summary>
    public override void Flush()
    {
        ThrowIfDisposed();
    }

    /// <summary>Rejects changing the borrowed range's extent.</summary>
    /// <param name="value">The unsupported requested length.</param>
    /// <exception cref="NotSupportedException">The range is read-only.</exception>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("The borrowed byte range is read-only.");
    }

    /// <summary>Rejects writing through the borrowed read-only cursor.</summary>
    /// <param name="buffer">The unsupported source array.</param>
    /// <param name="offset">The unsupported source index.</param>
    /// <param name="count">The unsupported byte count.</param>
    /// <exception cref="NotSupportedException">The range is read-only.</exception>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("The borrowed byte range is read-only.");
    }

    /// <summary>Releases this cursor's memory reference without disposing or changing caller-owned bytes.</summary>
    /// <param name="disposing">Whether explicit managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        _memory = default;
        base.Dispose(disposing);
    }

    /// <summary>Rejects operations after this independent cursor has closed.</summary>
    /// <exception cref="ObjectDisposedException">The cursor is disposed.</exception>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
