using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Presents a validated byte range of a borrowed file handle through an independent read-only cursor.</summary>
/// <remarks>
///     The caller retains the handle and its source lease until all reads and stream disposal finish. This stream
///     neither opens a pathname nor closes the borrowed handle. Different instances can read overlapping ranges
///     concurrently because reads use explicit file offsets. Operations on one instance, including seeking and
///     disposal, must not overlap; await an asynchronous read before changing its cursor or releasing its source.
///     The range is fixed at construction, but its bytes are not a snapshot of concurrent external file changes.
/// </remarks>
public sealed class ReadOnlyFileRangeStream : Stream
{
    private readonly SafeFileHandle _handle;
    private readonly long _length;
    private readonly long _offset;
    private bool _disposed;
    private long _position;
    private Action? _releaseRead;

    /// <summary>Validates a nonnegative range against the existing handle without changing its file position.</summary>
    /// <param name="borrowedHandle">An open readable file handle that remains caller-owned.</param>
    /// <param name="offset">The nonnegative physical offset of the first range byte.</param>
    /// <param name="length">The nonnegative number of bytes accessible through this stream.</param>
    /// <exception cref="ArgumentNullException">The handle is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An offset or length is negative or exceeds the file.</exception>
    /// <exception cref="ArgumentException">The handle is invalid.</exception>
    /// <exception cref="ObjectDisposedException">The handle is closed.</exception>
    /// <exception cref="IOException">The operating system cannot obtain the file length.</exception>
    public ReadOnlyFileRangeStream(SafeFileHandle borrowedHandle, long offset, long length)
    {
        ArgumentNullException.ThrowIfNull(borrowedHandle);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ObjectDisposedException.ThrowIf(borrowedHandle.IsClosed, borrowedHandle);
        if (borrowedHandle.IsInvalid)
        {
            throw new ArgumentException("A range requires a valid file handle.", nameof(borrowedHandle));
        }

        var fileLength = RandomAccess.GetLength(borrowedHandle);
        if (offset > fileLength)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "The range begins beyond the file.");
        }

        if (length > fileLength - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "The range extends beyond the file.");
        }

        _handle = borrowedHandle;
        _offset = offset;
        _length = length;
    }

    /// <summary>Constructs a range that releases an owning source's read admission when this cursor closes.</summary>
    /// <param name="borrowedHandle">The handle retained by the source admission.</param>
    /// <param name="offset">The first source-relative byte.</param>
    /// <param name="length">The bounded byte count.</param>
    /// <param name="releaseRead">Release callback transferred only after successful construction.</param>
    internal ReadOnlyFileRangeStream(SafeFileHandle borrowedHandle, long offset, long length, Action releaseRead)
        : this(borrowedHandle, offset, length)
    {
        _releaseRead = releaseRead;
    }

    /// <summary>Gets whether this cursor remains available for reads; the caller still owns handle lifetime.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Gets whether this cursor remains available for bounded seeking.</summary>
    public override bool CanSeek => !_disposed;

    /// <summary>Gets false because this view never writes to its borrowed file.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the declared range length while this cursor is open.</summary>
    /// <exception cref="ObjectDisposedException">This cursor has been disposed.</exception>
    public override long Length
    {
        get
        {
            ThrowIfDisposed();
            return _length;
        }
    }

    /// <summary>Gets or sets the cursor relative to the range start, including its exact end.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The new position lies outside [0, Length].</exception>
    /// <exception cref="ObjectDisposedException">This cursor has been disposed.</exception>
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
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _length);
            _position = value;
        }
    }

    /// <summary>Reads into the requested array segment without consuming neighboring file bytes.</summary>
    /// <param name="buffer">Caller-owned destination.</param>
    /// <param name="offset">The first destination index.</param>
    /// <param name="count">The maximum requested bytes.</param>
    /// <returns>Bytes read, or zero for an empty destination or the declared range end.</returns>
    /// <exception cref="ArgumentException">The destination segment is invalid.</exception>
    /// <exception cref="EndOfStreamException">The underlying file ends before the declared range.</exception>
    /// <exception cref="ObjectDisposedException">This cursor or its borrowed handle has been disposed.</exception>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Reads from an explicit file offset and advances only this cursor by the bytes returned.</summary>
    /// <param name="buffer">Caller-owned destination; its length bounds the request.</param>
    /// <returns>Bytes read, or zero for an empty destination or the declared range end.</returns>
    /// <exception cref="EndOfStreamException">The underlying file ends before the declared range.</exception>
    /// <exception cref="ObjectDisposedException">This cursor or its borrowed handle has been disposed.</exception>
    /// <exception cref="IOException">The file read fails.</exception>
    public override int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();
        var count = (int)Math.Min(buffer.Length, _length - _position);
        if (count == 0)
        {
            return 0;
        }

        var read = RandomAccess.Read(_handle, buffer[..count], _offset + _position);
        if (read == 0)
        {
            throw new EndOfStreamException("The file ended before the declared byte range.");
        }

        _position += read;
        return read;
    }

    /// <summary>Reads one byte without allocating a payload-sized buffer.</summary>
    /// <returns>The byte, or -1 at the declared range end.</returns>
    /// <exception cref="EndOfStreamException">The underlying file is truncated.</exception>
    /// <exception cref="ObjectDisposedException">This cursor or its borrowed handle has been disposed.</exception>
    public override int ReadByte()
    {
        Span<byte> buffer = stackalloc byte[1];
        return Read(buffer) == 0 ? -1 : buffer[0];
    }

    /// <summary>Reads an array segment through the cancellable explicit-offset implementation.</summary>
    /// <param name="buffer">Caller-owned destination.</param>
    /// <param name="offset">The first destination index.</param>
    /// <param name="count">The maximum requested bytes.</param>
    /// <param name="cancellationToken">Cancels this read, without canceling sibling streams.</param>
    /// <returns>Bytes read, or zero for an empty destination or declared EOF.</returns>
    /// <exception cref="ArgumentException">The destination segment is invalid.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled this read.</exception>
    /// <exception cref="EndOfStreamException">The underlying file is truncated.</exception>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Reads at most the remaining range bytes with the caller's cancellation token.</summary>
    /// <param name="buffer">Caller-owned destination that remains valid until completion.</param>
    /// <param name="cancellationToken">Cancels the operating-system read.</param>
    /// <returns>Bytes read, or zero for an empty destination or declared EOF.</returns>
    /// <exception cref="OperationCanceledException">The caller canceled the read; its token is retained.</exception>
    /// <exception cref="EndOfStreamException">The underlying file ends before the declared range.</exception>
    /// <exception cref="ObjectDisposedException">This cursor or its borrowed handle has been disposed.</exception>
    /// <exception cref="IOException">The file read fails.</exception>
    /// <remarks>Successful reads advance the cursor; cancellation or failure leaves its logical position unchanged.</remarks>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfDisposed();
        var count = (int)Math.Min(buffer.Length, _length - _position);
        if (count == 0)
        {
            return 0;
        }

        var read = await RandomAccess.ReadAsync(_handle, buffer[..count], _offset + _position, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (read == 0)
        {
            throw new EndOfStreamException("The file ended before the declared byte range.");
        }

        _position += read;
        return read;
    }

    /// <summary>Moves only this cursor within the declared range, without changing the handle's file position.</summary>
    /// <param name="offset">A relative displacement from the selected origin.</param>
    /// <param name="origin">The range start, current cursor or range end.</param>
    /// <returns>The new position relative to the range start.</returns>
    /// <exception cref="ArgumentException">The origin is invalid.</exception>
    /// <exception cref="IOException">The result overflows or lies outside the declared range.</exception>
    /// <exception cref="ObjectDisposedException">This cursor has been disposed.</exception>
    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfDisposed();
        var start = origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => _position,
            SeekOrigin.End => _length,
            _ => throw new ArgumentException("Unknown seek origin.", nameof(origin))
        };
        long position;
        try
        {
            position = checked(start + offset);
        }
        catch (OverflowException exception)
        {
            throw new IOException("The seek extends beyond the declared byte range.", exception);
        }

        if (position < 0 || position > _length)
        {
            throw new IOException("The seek extends beyond the declared byte range.");
        }

        _position = position;
        return position;
    }

    /// <summary>Performs no write because the range has no output buffer.</summary>
    /// <exception cref="ObjectDisposedException">This cursor has been disposed.</exception>
    public override void Flush()
    {
        ThrowIfDisposed();
    }

    /// <summary>Rejects changing the underlying file through this read-only view.</summary>
    /// <param name="value">The unsupported requested length.</param>
    /// <exception cref="NotSupportedException">The range is read-only.</exception>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("The byte range is read-only.");
    }

    /// <summary>Rejects writing bytes through this read-only view.</summary>
    /// <param name="buffer">The unsupported source buffer.</param>
    /// <param name="offset">The unsupported source offset.</param>
    /// <param name="count">The unsupported byte count.</param>
    /// <exception cref="NotSupportedException">The range is read-only.</exception>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("The byte range is read-only.");
    }

    /// <summary>Closes this cursor and releases any source admission; directly borrowed handles remain caller-owned.</summary>
    /// <param name="disposing">Whether explicit managed disposal was requested.</param>
    /// <remarks>The caller must await any outstanding read before disposal and source-lease release.</remarks>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        try
        {
            base.Dispose(disposing);
        }
        finally
        {
            if (disposing)
            {
                Interlocked.Exchange(ref _releaseRead, null)?.Invoke();
            }
        }
    }

    /// <summary>Rejects operations after this local cursor is disposed without inspecting source ownership.</summary>
    /// <exception cref="ObjectDisposedException">This cursor has been disposed.</exception>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
