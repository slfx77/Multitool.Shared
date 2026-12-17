// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Provides an independent bounded cursor over an existing readable, seekable stream without owning it.</summary>
/// <remarks>
///     The caller retains and serializes all access to the underlying stream, including other range cursors,
///     until reads and disposal finish. Each read restores the underlying position before returning. This adapter
///     does not create a byte snapshot, synchronize external access, reopen a path or dispose the borrowed source.
/// </remarks>
public sealed class BorrowedReadOnlyRangeStream : Stream
{
    private readonly long _length;
    private readonly CancellationToken _lifetime;
    private readonly long _offset;
    private readonly Stream _source;
    private bool _disposed;
    private long _position;

    /// <summary>Validates and borrows a fixed range without changing its source's position.</summary>
    /// <param name="borrowedSource">The readable, seekable source retained and serialized by the caller.</param>
    /// <param name="offset">The first source-relative byte.</param>
    /// <param name="length">The number of accessible bytes.</param>
    /// <param name="cancellationToken">The borrowed source lifetime, checked on every read and seek.</param>
    /// <exception cref="ArgumentException">The source cannot read or seek.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is negative or extends beyond the source.</exception>
    public BorrowedReadOnlyRangeStream(Stream borrowedSource, long offset, long length,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(borrowedSource);
        cancellationToken.ThrowIfCancellationRequested();
        if (!borrowedSource.CanRead || !borrowedSource.CanSeek)
        {
            throw new ArgumentException("A borrowed range requires a readable, seekable source.",
                nameof(borrowedSource));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var sourceLength = borrowedSource.Length;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, sourceLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, sourceLength - offset);
        _source = borrowedSource;
        _offset = offset;
        _length = length;
        _lifetime = cancellationToken;
    }

    /// <summary>Whether this cursor is open and its borrowed source still supports reads.</summary>
    public override bool CanRead => !_disposed && _source.CanRead;

    /// <summary>Whether this cursor is open and its borrowed source still supports seeking.</summary>
    public override bool CanSeek => !_disposed && _source.CanSeek;

    /// <summary>False because this adapter cannot modify its source.</summary>
    public override bool CanWrite => false;

    /// <summary>The fixed range length while this cursor is open.</summary>
    public override long Length
    {
        get
        {
            ThrowIfUnavailable();
            return _length;
        }
    }

    /// <summary>The independent position inside the range, including its exact end.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The requested position is outside the range.</exception>
    public override long Position
    {
        get
        {
            ThrowIfUnavailable();
            return _position;
        }
        set
        {
            ThrowIfUnavailable();
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _length);
            _position = value;
        }
    }

    /// <summary>Reads a caller-owned array segment without exposing neighboring source bytes.</summary>
    /// <param name="buffer">The destination array.</param>
    /// <param name="offset">Its first destination index.</param>
    /// <param name="count">The maximum requested count.</param>
    /// <returns>The number of bytes read.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Reads directly into the destination and restores the borrowed source position even after failure.</summary>
    /// <param name="buffer">The destination whose length bounds this read.</param>
    /// <returns>The bytes read, or zero for an empty destination or the declared range end.</returns>
    /// <exception cref="EndOfStreamException">The underlying source ended inside the retained range.</exception>
    /// <exception cref="AggregateException">Reading and restoring the source position both failed.</exception>
    public override int Read(Span<byte> buffer)
    {
        ThrowIfUnavailable();
        var count = (int)Math.Min(buffer.Length, _length - _position);
        if (count == 0)
        {
            return 0;
        }

        var previous = _source.Position;
        var read = 0;
        Exception? failure = null;
        try
        {
            _source.Position = _offset + _position;
            read = _source.Read(buffer[..count]);
            if (read == 0)
            {
                throw new EndOfStreamException("The borrowed source ended inside its retained range.");
            }

            _lifetime.ThrowIfCancellationRequested();
        }
        catch (Exception error)
        {
            failure = error;
        }

        return FinishRead(previous, read, failure);
    }

    /// <summary>Reads one byte through the same bounded, source-preserving path.</summary>
    /// <returns>The byte value or -1 at the declared range end.</returns>
    public override int ReadByte()
    {
        Span<byte> value = stackalloc byte[1];
        return Read(value) == 0 ? -1 : value[0];
    }

    /// <summary>Reads a caller-owned array segment asynchronously using the same bounded cursor.</summary>
    /// <param name="buffer">The destination array.</param>
    /// <param name="offset">Its first destination index.</param>
    /// <param name="count">The maximum requested count.</param>
    /// <param name="cancellationToken">Cancels this read.</param>
    /// <returns>The completed read count after restoring the source position.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Forwards bounded asynchronous reads while retaining the borrowed source until restoration completes.</summary>
    /// <param name="buffer">The caller-owned destination.</param>
    /// <param name="cancellationToken">Cancels this read.</param>
    /// <returns>The read count; failures do not advance this cursor and preserve restoration errors.</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ThrowIfUnavailable();
        cancellationToken.ThrowIfCancellationRequested();
        var count = (int)Math.Min(buffer.Length, _length - _position);
        if (count == 0)
        {
            return 0;
        }

        using var linked = _lifetime.CanBeCanceled && cancellationToken.CanBeCanceled && _lifetime != cancellationToken
            ? CancellationTokenSource.CreateLinkedTokenSource(_lifetime, cancellationToken)
            : null;
        var token = linked?.Token ?? (_lifetime.CanBeCanceled ? _lifetime : cancellationToken);
        var previous = _source.Position;
        var read = 0;
        Exception? failure = null;
        try
        {
            _source.Position = _offset + _position;
            read = await _source.ReadAsync(buffer[..count], token).ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException("The borrowed source ended inside its retained range.");
            }

            token.ThrowIfCancellationRequested();
        }
        catch (Exception error)
        {
            failure = error;
        }

        return FinishRead(previous, read, failure);
    }

    /// <summary>Restores the borrowed position before advancing this cursor or rethrowing original failures.</summary>
    /// <param name="previous">The source position before the read.</param>
    /// <param name="count">The observed read count.</param>
    /// <param name="failure">Any original read failure.</param>
    /// <returns>The read count after successful restoration.</returns>
    private int FinishRead(long previous, int count, Exception? failure)
    {
        try
        {
            if (_source is BorrowedReadOnlyRangeStream range)
            {
                // Restoring another borrowed cursor is cleanup, even when its lifetime just ended.
                // Keep disposal failures observable; ordinary public seeks still check cancellation.
                ObjectDisposedException.ThrowIf(range._disposed, range);
                range._position = previous;
            }
            else
            {
                _source.Position = previous;
            }
        }
        catch (Exception restoreFailure)
        {
            failure = failure is null ? restoreFailure : new AggregateException(failure, restoreFailure);
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        _position += count;
        return count;
    }

    /// <summary>Moves only this independent cursor within its declared range.</summary>
    /// <param name="offset">The displacement from the requested origin.</param>
    /// <param name="origin">The reference position.</param>
    /// <returns>The new range-relative position.</returns>
    /// <exception cref="IOException">The displacement overflows or escapes the range.</exception>
    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfUnavailable();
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
        catch (OverflowException failure)
        {
            throw new IOException("The seek escapes the borrowed range.", failure);
        }

        if (position < 0 || position > _length)
        {
            throw new IOException("The seek escapes the borrowed range.");
        }

        _position = position;
        return position;
    }

    /// <summary>Checks cursor lifetime; this read-only adapter has no output buffer to flush.</summary>
    public override void Flush()
    {
        ThrowIfUnavailable();
    }

    /// <summary>Rejects changing the borrowed range length.</summary>
    /// <param name="value">The unsupported requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("The borrowed range is read-only.");
    }

    /// <summary>Rejects writes without modifying the original source.</summary>
    /// <param name="buffer">The unsupported bytes.</param>
    /// <param name="offset">The unsupported source index.</param>
    /// <param name="count">The unsupported count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("The borrowed range is read-only.");
    }

    /// <summary>Closes this cursor without disposing its source or changing the source position.</summary>
    /// <param name="disposing">Whether explicit managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }

    /// <summary>Rejects reads and cursor operations after disposal or source-lifetime cancellation.</summary>
    private void ThrowIfUnavailable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _lifetime.ThrowIfCancellationRequested();
    }
}
