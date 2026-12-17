namespace Slfx77.Multitool.Core.Tests;

/// <summary>Provides observable forward-only bytes, short reads and cancellation without source-sized allocation.</summary>
internal sealed class PcmTestStream : Stream
{
    private readonly long _length;
    private readonly ReadOnlyMemory<byte> _pattern;
    private bool _disposed;

    /// <summary>Repeats a small independent byte pattern up to the requested virtual length.</summary>
    public PcmTestStream(ReadOnlyMemory<byte> pattern, long? length = null)
    {
        _pattern = pattern;
        _length = length ?? pattern.Length;
    }

    /// <summary>Limits actual progress independently of the reader's requested buffer.</summary>
    public int MaximumReadBytes { get; init; } = int.MaxValue;

    /// <summary>Optionally holds a read until cancellation, after prior reads have already consumed bytes.</summary>
    public int? BlockOnRead { get; init; }

    /// <summary>Signals entry to the deliberately suspended read.</summary>
    public TaskCompletionSource ReadBlocked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The observed input consumption, including incomplete reads before cancellation.</summary>
    public long BytesRead { get; private set; }

    /// <summary>The number of underlying async read calls.</summary>
    public int ReadCalls { get; private set; }

    /// <summary>The largest requested encoded buffer.</summary>
    public int MaximumRequestedBytes { get; private set; }

    /// <summary>The number of distinct disposal operations.</summary>
    public int DisposeCalls { get; private set; }

    /// <summary>The number of asynchronous retirement attempts, including failures before actual release.</summary>
    public int DisposeAttempts { get; private set; }

    /// <summary>An optional retained-resource failure thrown before the fixture releases its bytes.</summary>
    public Exception? DisposalFailure { get; init; }

    /// <summary>Whether asynchronous retirement awaits explicit test release.</summary>
    public bool BlockDisposal { get; init; }

    /// <summary>Signals that asynchronous retirement started.</summary>
    public TaskCompletionSource DisposalStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Lets the test complete a deliberately suspended retirement.</summary>
    public TaskCompletionSource AllowDisposal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Reads are available until disposal.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>This fixture never supports seeking.</summary>
    public override bool CanSeek => false;

    /// <summary>This fixture never supports writing.</summary>
    public override bool CanWrite => false;

    /// <summary>Accessing a container length is forbidden on this forward-only fixture.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Accessing or changing an absolute position is forbidden.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Fills a short prefix from the repeating byte oracle, optionally awaiting cancellation.</summary>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        ReadCalls++;
        MaximumRequestedBytes = Math.Max(MaximumRequestedBytes, buffer.Length);
        if (ReadCalls == BlockOnRead)
        {
            ReadBlocked.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        var count = (int)Math.Min(_length - BytesRead, Math.Min(MaximumReadBytes, buffer.Length));
        for (var index = 0; index < count; index++)
        {
            buffer.Span[index] = _pattern.Span[(int)((BytesRead + index) % _pattern.Length)];
        }

        BytesRead += count;
        return count;
    }

    /// <summary>Rejects accidental synchronous buffering paths.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects seeking to rediscover an input's size.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects mutation of the source length.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writes to the input.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects unrelated output flushing.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Observes asynchronous retirement separately from successful release and can retain a deliberate failure.</summary>
    public override async ValueTask DisposeAsync()
    {
        DisposeAttempts++;
        DisposalStarted.TrySetResult();
        if (BlockDisposal)
        {
            await AllowDisposal.Task;
        }

        if (DisposalFailure is { } failure)
        {
            throw failure;
        }

        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>Observes one disposal even if an owner invokes cleanup repeatedly.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            DisposeCalls++;
        }

        base.Dispose(disposing);
    }
}
