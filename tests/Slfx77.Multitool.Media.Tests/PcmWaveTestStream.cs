namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exposes sparse metadata segments and rejects reads from unallocated sample bodies.</summary>
internal sealed class PcmWaveTestStream : Stream
{
    private readonly (long Offset, byte[] Bytes)[] _segments;
    private bool _disposed;
    private long _position;

    /// <summary>Provides one small physical container as a single readable segment.</summary>
    public PcmWaveTestStream(byte[] bytes) : this(bytes.Length, (0, bytes))
    {
    }

    /// <summary>Represents a large stream using only explicitly supplied small metadata segments.</summary>
    public PcmWaveTestStream(long length, params (long Offset, byte[] Bytes)[] segments)
    {
        Length = length;
        _segments = segments;
    }

    /// <summary>Optionally models an input that lacks required random access.</summary>
    public bool SupportsSeek { get; init; } = true;

    /// <summary>Optionally models an input that cannot be read.</summary>
    public bool SupportsRead { get; init; } = true;

    /// <summary>Limits each actual read independently of the caller's requested header size.</summary>
    public int MaximumReadBytes { get; init; } = int.MaxValue;

    /// <summary>Optionally simulates premature EOF despite a larger declared stream length.</summary>
    public long? EarlyEofPosition { get; init; }

    /// <summary>Supplies deliberate cancellation during a read or positioning operation.</summary>
    public CancellationTokenSource? Cancellation { get; init; }

    /// <summary>Identifies a read that consumes bytes then reports cancellation.</summary>
    public int? CancelOnRead { get; init; }

    /// <summary>Identifies an absolute positioning operation that requests cancellation.</summary>
    public long? CancelOnPosition { get; init; }

    /// <summary>The number of asynchronous read attempts.</summary>
    public int ReadCalls { get; private set; }

    /// <summary>The metadata bytes actually consumed.</summary>
    public long BytesRead { get; private set; }

    /// <summary>The largest caller-requested read.</summary>
    public int MaximumRequestedBytes { get; private set; }

    /// <summary>The number of actual stream disposals.</summary>
    public int DisposeCalls { get; private set; }

    /// <summary>Reading is available until disposal when the test permits it.</summary>
    public override bool CanRead => SupportsRead && !_disposed;

    /// <summary>Seeking is available until disposal when the test permits it.</summary>
    public override bool CanSeek => SupportsSeek && !_disposed;

    /// <summary>This fixture never accepts writes.</summary>
    public override bool CanWrite => false;

    /// <summary>The virtual length, independent of allocated segment sizes.</summary>
    public override long Length { get; }

    /// <summary>The observed absolute cursor, including nonzero embedded-container offsets.</summary>
    public override long Position
    {
        get => _position;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
            if (value == CancelOnPosition)
            {
                Cancellation?.Cancel();
            }
        }
    }

    /// <summary>Reads only an explicitly allocated metadata segment and can force short reads or cancellation.</summary>
    /// <param name="buffer">The caller's fixed-size header buffer.</param>
    /// <param name="cancellationToken">The exact token forwarded by the container reader.</param>
    /// <returns>The available prefix length, or zero at a deliberate EOF boundary.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        ReadCalls++;
        MaximumRequestedBytes = Math.Max(MaximumRequestedBytes, buffer.Length);
        var end = Math.Min(Length, EarlyEofPosition ?? Length);
        if (_position >= end)
        {
            return ValueTask.FromResult(0);
        }

        foreach (var segment in _segments)
        {
            if (_position < segment.Offset || _position - segment.Offset >= segment.Bytes.Length)
            {
                continue;
            }

            var index = (int)(_position - segment.Offset);
            var count = (int)Math.Min(end - _position,
                Math.Min(segment.Bytes.Length - index, Math.Min(buffer.Length, MaximumReadBytes)));
            segment.Bytes.AsMemory(index, count).CopyTo(buffer);
            _position += count;
            BytesRead += count;
            if (ReadCalls == CancelOnRead)
            {
                Cancellation?.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
            }

            return ValueTask.FromResult(count);
        }

        throw new InvalidOperationException(
            "The metadata reader attempted to read a sparse sample or unknown-chunk body.");
    }

    /// <summary>Rejects accidental synchronous reading or buffering.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Implements explicit seek semantics through the same observed cursor.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(_position + offset),
            SeekOrigin.End => checked(Length + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        return Position;
    }

    /// <summary>Rejects length mutation.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects payload mutation.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects unrelated output flushing.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Observes one underlying disposal despite repeated decoder retirement calls.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            DisposeCalls++;
            _disposed = true;
        }

        base.Dispose(disposing);
    }
}
