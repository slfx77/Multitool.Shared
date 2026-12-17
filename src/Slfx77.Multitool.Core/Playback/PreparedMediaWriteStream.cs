using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.Core.Playback;

/// <summary>Exposes a sequential, length-bounded producer view without transferring ownership of its output file.</summary>
internal sealed class PreparedMediaWriteStream : Stream
{
    private readonly CancellationToken _cancellationToken;
    private readonly long _expectedLength;
    private readonly Stream _output;
    private readonly object _sync = new();
    private bool _active;
    private bool _closed;
    private TaskCompletionSource? _drained;
    private ExceptionDispatchInfo? _failure;
    private long _written;

    /// <summary>Retains the owning preparation's writable file and exact encoded-length contract.</summary>
    /// <param name="output">The underlying file, which this view never disposes.</param>
    /// <param name="expectedLength">The validated nonnegative final length.</param>
    /// <param name="cancellationToken">Cancellation applied even when the producer omits its own write token.</param>
    internal PreparedMediaWriteStream(Stream output, long expectedLength, CancellationToken cancellationToken)
    {
        _output = output;
        _expectedLength = expectedLength;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Gets false because the producer receives no read access.</summary>
    public override bool CanRead => false;

    /// <summary>Gets false because producers must emit a known header and sequential payload.</summary>
    public override bool CanSeek => false;

    /// <summary>Gets whether new writes remain admitted.</summary>
    public override bool CanWrite
    {
        get
        {
            lock (_sync)
            {
                return !_closed && _failure is null;
            }
        }
    }

    /// <summary>Gets the number of bytes in successfully completed writes.</summary>
    public override long Length
    {
        get
        {
            lock (_sync)
            {
                return _written;
            }
        }
    }

    /// <summary>Gets the completed sequential position; assigning a position is unsupported.</summary>
    public override long Position
    {
        get => Length;
        set => throw new NotSupportedException();
    }

    /// <summary>Flushes completed writes without closing the owned file.</summary>
    public override void Flush()
    {
        Perform(default, true);
    }

    /// <summary>Flushes with both producer and preparation cancellation.</summary>
    /// <param name="cancellationToken">An optional additional caller cancellation token.</param>
    /// <returns>Completion of the underlying flush.</returns>
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        return PerformAsync(default, true, cancellationToken).AsTask();
    }

    /// <summary>Rejects reading from the write-only producer view.</summary>
    /// <param name="buffer">The unused destination array.</param>
    /// <param name="offset">The unused destination offset.</param>
    /// <param name="count">The unused requested count.</param>
    /// <returns>No bytes are returned.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects repositioning, which would invalidate the sequential payload bound.</summary>
    /// <param name="offset">The unused requested offset.</param>
    /// <param name="origin">The unused seek origin.</param>
    /// <returns>No position is returned.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects direct length changes so disk growth occurs only through admitted writes.</summary>
    /// <param name="value">The unused requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Writes an exact array slice after checking the complete write against the remaining allowance.</summary>
    /// <param name="buffer">The borrowed source array.</param>
    /// <param name="offset">The first source byte.</param>
    /// <param name="count">The requested byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    /// <summary>Writes borrowed bytes without permitting even a partial excess write.</summary>
    /// <param name="buffer">The complete next sequential block.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        Perform(buffer, false);
    }

    /// <summary>Writes an array slice asynchronously within the exact remaining allowance.</summary>
    /// <param name="buffer">The borrowed source array.</param>
    /// <param name="offset">The first source byte.</param>
    /// <param name="count">The requested byte count.</param>
    /// <param name="cancellationToken">An optional additional caller cancellation token.</param>
    /// <returns>Completion of this sequential write.</returns>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Writes borrowed memory asynchronously with preparation cancellation and exact-length enforcement.</summary>
    /// <param name="buffer">The next sequential block, borrowed until the returned task completes.</param>
    /// <param name="cancellationToken">An optional additional caller cancellation token.</param>
    /// <returns>Completion after the admitted write finishes.</returns>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return PerformAsync(buffer, false, cancellationToken);
    }

    /// <summary>Retires the borrowed view without disposing the file owned by preparation.</summary>
    /// <param name="disposing">Whether disposal was explicitly requested.</param>
    protected override void Dispose(bool disposing)
    {
        lock (_sync)
        {
            _closed = true;
        }

        base.Dispose(disposing);
    }

    /// <summary>Stops new operations and drains any admitted operation before the owner closes the file.</summary>
    /// <returns>Completion when no producer operation can still access the underlying file.</returns>
    internal Task SealAsync()
    {
        lock (_sync)
        {
            _closed = true;
            if (!_active)
            {
                return Task.CompletedTask;
            }

            _drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _drained.Task;
        }
    }

    /// <summary>Rejects swallowed I/O failures and incomplete output after all writes have been drained.</summary>
    /// <exception cref="EndOfStreamException">The producer supplied fewer bytes than promised.</exception>
    internal void ValidateCompletion()
    {
        lock (_sync)
        {
            _failure?.Throw();
            if (_written != _expectedLength)
            {
                throw new EndOfStreamException("The producer ended before its expected encoded length.");
            }
        }
    }

    /// <summary>Admits one sequential operation without reserving excess disk growth or accepting overlapping producer calls.</summary>
    /// <param name="count">The full write size, or zero for a flush.</param>
    /// <exception cref="InvalidDataException">The write would exceed the expected payload.</exception>
    /// <exception cref="InvalidOperationException">Another producer operation is still active.</exception>
    private void BeginOperation(int count)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
            _cancellationToken.ThrowIfCancellationRequested();
            _failure?.Throw();
            if (_active)
            {
                throw new InvalidOperationException("Prepared media producers must await each output operation.");
            }

            if (count > _expectedLength - _written)
            {
                throw new InvalidDataException("The producer exceeded its expected encoded length.");
            }

            _active = true;
        }
    }

    /// <summary>Records completed bytes or a terminal output failure and releases a waiting preparation owner.</summary>
    /// <param name="count">The number of bytes to count only if the operation succeeded.</param>
    /// <param name="failure">A retained I/O or cancellation failure, or null for success.</param>
    private void EndOperation(int count, Exception? failure)
    {
        lock (_sync)
        {
            if (failure is null)
            {
                _written += count;
            }
            else
            {
                _failure = ExceptionDispatchInfo.Capture(failure);
            }

            _active = false;
            _drained?.TrySetResult();
        }
    }

    /// <summary>Runs one synchronous output operation while retaining failures even if the producer catches them.</summary>
    /// <param name="buffer">The borrowed write payload, unused for a flush.</param>
    /// <param name="flush">Whether to flush rather than write.</param>
    private void Perform(ReadOnlySpan<byte> buffer, bool flush)
    {
        BeginOperation(buffer.Length);
        Exception? failure = null;
        try
        {
            if (flush)
            {
                _output.Flush();
            }
            else
            {
                _output.Write(buffer);
            }
        }
        catch (Exception error)
        {
            failure = error;
            throw;
        }
        finally
        {
            EndOperation(buffer.Length, failure);
        }
    }

    /// <summary>Runs one asynchronous operation with linked cancellation only when the caller supplies a distinct token.</summary>
    /// <param name="buffer">The borrowed write payload, unused for a flush.</param>
    /// <param name="flush">Whether to flush rather than write.</param>
    /// <param name="cancellationToken">An optional caller token in addition to preparation cancellation.</param>
    /// <returns>Completion after accounting and draining state have been updated.</returns>
    private async ValueTask PerformAsync(ReadOnlyMemory<byte> buffer, bool flush, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BeginOperation(buffer.Length);
        Exception? failure = null;
        try
        {
            using var linked = cancellationToken.CanBeCanceled && cancellationToken != _cancellationToken
                ? CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken, cancellationToken)
                : null;
            var token = linked?.Token ?? _cancellationToken;
            if (flush)
            {
                await _output.FlushAsync(token).ConfigureAwait(false);
            }
            else
            {
                await _output.WriteAsync(buffer, token).ConfigureAwait(false);
            }
        }
        catch (Exception error)
        {
            failure = error;
            throw;
        }
        finally
        {
            EndOperation(buffer.Length, failure);
        }
    }
}
