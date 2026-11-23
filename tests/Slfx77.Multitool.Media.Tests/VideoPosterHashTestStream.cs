namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exposes deterministic short reads, optional seek metadata and observable ownership without large payloads.</summary>
internal sealed class VideoPosterHashTestStream : Stream
{
    private readonly byte[] _bytes;
    private readonly int _maximumRead;
    private readonly bool _seekable;
    private long _position;

    /// <summary>Borrows a small mutable byte fixture and optionally reports a separate seekable length.</summary>
    /// <param name="bytes">Actual returned bytes, which tests may mutate independently.</param>
    /// <param name="seekable">Whether length and position are available.</param>
    /// <param name="maximumRead">Largest returned nonempty read.</param>
    /// <param name="reportedLength">Optional declared length for truncation and limit tests.</param>
    internal VideoPosterHashTestStream(byte[] bytes, bool seekable = true, int maximumRead = int.MaxValue,
        long? reportedLength = null)
    {
        _bytes = bytes;
        _seekable = seekable;
        _maximumRead = maximumRead;
        ReportedLength = reportedLength ?? bytes.Length;
    }

    /// <summary>Gets or sets metadata used only by seekable fixtures.</summary>
    internal long ReportedLength { get; set; }

    /// <summary>Gets the count of actual stream read calls, including EOF reads.</summary>
    internal int ReadCalls { get; private set; }

    /// <summary>Gets the largest requested read buffer.</summary>
    internal int LargestRequest { get; private set; }

    /// <summary>Gets the actual number of returned bytes.</summary>
    internal int BytesRead { get; private set; }

    /// <summary>Gets whether the operation closed this owned stream.</summary>
    internal bool Disposed { get; private set; }

    /// <summary>Gets or sets a callback invoked after a successful nonempty read.</summary>
    internal Action? AfterRead { get; set; }

    /// <summary>Gets or sets a secondary cleanup failure without preventing observable closure.</summary>
    internal Exception? DisposalFailure { get; set; }

    /// <summary>Gets or sets a callback invoked once after closure and before any configured cleanup failure.</summary>
    internal Action? AfterDispose { get; set; }

    /// <summary>Reports the test stream's remaining read lifetime.</summary>
    public override bool CanRead => !Disposed;

    /// <summary>Reports the configured seek capability.</summary>
    public override bool CanSeek => !Disposed && _seekable;

    /// <summary>Disallows writes through the borrowed fixture stream.</summary>
    public override bool CanWrite => false;

    /// <summary>Provides declared length only for seekable inputs.</summary>
    public override long Length => _seekable ? ReportedLength : throw new NotSupportedException();

    /// <summary>Exposes position only for seekable inputs; negative assignment is refused.</summary>
    public override long Position
    {
        get => _seekable ? _position : throw new NotSupportedException();
        set
        {
            if (!_seekable)
            {
                throw new NotSupportedException();
            }

            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    /// <summary>Copies at most one configured short block and records the real request size.</summary>
    /// <param name="buffer">Caller-owned destination.</param>
    /// <returns>The actual count, including zero at EOF.</returns>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        ReadCalls++;
        LargestRequest = Math.Max(LargestRequest, buffer.Length);
        var count = (int)Math.Min(Math.Min(buffer.Length, _maximumRead), Math.Max(0, _bytes.Length - _position));
        _bytes.AsSpan((int)Math.Min(_position, _bytes.Length), count).CopyTo(buffer);
        _position += count;
        BytesRead += count;
        if (count > 0)
        {
            AfterRead?.Invoke();
        }

        return count;
    }

    /// <summary>Preserves the standard array-overload slice while using the same observable reader.</summary>
    /// <param name="buffer">Destination array.</param>
    /// <param name="offset">First destination byte.</param>
    /// <param name="count">Requested count.</param>
    /// <returns>The actual returned byte count.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Checks the exact request token before reading and permits a callback to cancel immediately afterward.</summary>
    /// <param name="buffer">Destination memory.</param>
    /// <param name="cancellationToken">Read cancellation.</param>
    /// <returns>A synchronously completed actual short read.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Moves the independent test cursor using the declared seekable extent.</summary>
    /// <param name="offset">Signed displacement.</param>
    /// <param name="origin">Reference position.</param>
    /// <returns>The new cursor.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = checked(offset + origin switch
        {
            SeekOrigin.Begin => 0, SeekOrigin.Current => Position, SeekOrigin.End => Length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        });
        return Position;
    }

    /// <summary>Requires no flushing because the fixture has no writable state.</summary>
    public override void Flush()
    {
    }

    /// <summary>Rejects resizing the borrowed fixture.</summary>
    /// <param name="value">Ignored length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writing the borrowed fixture.</summary>
    /// <param name="buffer">Ignored bytes.</param>
    /// <param name="offset">Ignored offset.</param>
    /// <param name="count">Ignored count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Records exact owner closure and optionally exposes a secondary cleanup failure.</summary>
    /// <param name="disposing">Whether managed resources are being released.</param>
    protected override void Dispose(bool disposing)
    {
        var first = !Disposed;
        Disposed = true;
        base.Dispose(disposing);
        if (first)
        {
            AfterDispose?.Invoke();
            if (DisposalFailure is { } failure)
            {
                throw failure;
            }
        }
    }
}
