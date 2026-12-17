namespace Slfx77.Multitool.Core.Tests;

/// <summary>Returns bounded short reads and records buffering, failures and stream retirement.</summary>
/// <param name="bytes">The exact source payload retained by the fixture.</param>
/// <param name="maximumRead">The largest successful read, independently of the consumer's requested buffer.</param>
/// <param name="failAfterBytes">Optional boundary after which a read throws an I/O failure.</param>
/// <param name="readGate">Optional owned gate that pauses reads for source-replacement verification.</param>
internal sealed class OriginalExportTestStream(
    byte[] bytes,
    int maximumRead = int.MaxValue,
    int? failAfterBytes = null,
    Task? readGate = null) : Stream
{
    private int _position;

    /// <summary>Signals that the consumer has started an actual asynchronous read.</summary>
    internal TaskCompletionSource ReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The largest buffer requested by the consumer.</summary>
    internal int MaximumRequested { get; private set; }

    /// <summary>The number of asynchronous read calls.</summary>
    internal int ReadCalls { get; private set; }

    /// <summary>The number of explicit retirement calls.</summary>
    internal int Disposals { get; private set; }

    /// <summary>The number of input-close attempts, including failures that await an explicit retry.</summary>
    internal int DisposalAttempts { get; private set; }

    /// <summary>An optional exact read failure at the configured byte boundary.</summary>
    internal Exception? ReadFailure { get; set; }

    /// <summary>An optional close callback that can observe publication or hold retirement before it completes.</summary>
    internal Func<ValueTask>? BeforeDisposeAsync { get; set; }

    /// <summary>The exact injected close error while failed attempts remain.</summary>
    internal Exception? DisposalFailure { get; set; }

    /// <summary>The bounded number of explicit close attempts that fail before the original input can retire.</summary>
    internal int DisposalFailuresRemaining { get; set; }

    /// <summary>Whether read access remains available before retirement.</summary>
    public override bool CanRead => Disposals == 0;

    /// <summary>The fixture never provides seeking to its consumer.</summary>
    public override bool CanSeek => false;

    /// <summary>The fixture never accepts writes.</summary>
    public override bool CanWrite => false;

    /// <summary>The known source byte length.</summary>
    public override long Length => bytes.Length;

    /// <summary>The observable cursor; callers cannot reposition this nonseekable input.</summary>
    public override long Position
    {
        get => _position;
        set => throw new NotSupportedException();
    }

    /// <summary>Reads after an optional fixture gate, retaining cancellation and buffer-size observations.</summary>
    /// <param name="buffer">The caller-owned destination whose requested length is measured.</param>
    /// <param name="cancellationToken">Cancels waiting for the fixture gate or reading its next block.</param>
    /// <returns>The actual short-read count, or zero at EOF.</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ReadCalls++;
        MaximumRequested = Math.Max(MaximumRequested, buffer.Length);
        ReadStarted.TrySetResult();
        if (readGate is not null)
        {
            await readGate.WaitAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return ReadCore(buffer.Span);
    }

    /// <summary>Supports ordinary Stream reads using the same fixture payload and short-read policy.</summary>
    /// <param name="buffer">The destination array.</param>
    /// <param name="offset">The first destination byte.</param>
    /// <param name="count">The requested maximum byte count.</param>
    /// <returns>The actual short-read count.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return ReadCore(buffer.AsSpan(offset, count));
    }

    /// <summary>Copies one bounded segment or raises the requested synthetic source failure.</summary>
    /// <param name="buffer">The caller-owned destination span.</param>
    /// <returns>The number of original bytes copied.</returns>
    private int ReadCore(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(Disposals > 0, this);
        if (failAfterBytes is { } boundary && _position >= boundary)
        {
            throw ReadFailure ?? new IOException("Synthetic source failure.");
        }

        var count = Math.Min(buffer.Length, Math.Min(maximumRead, bytes.Length - _position));
        bytes.AsSpan(_position, count).CopyTo(buffer);
        _position += count;
        return count;
    }

    /// <summary>Counts every explicit stream disposal without disposing the source owner.</summary>
    /// <param name="disposing">Whether this is explicit managed retirement.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Disposals++;
        }

        base.Dispose(disposing);
    }

    /// <summary>Allows a failed input close to remain pending while preserving successful legacy disposal counts.</summary>
    /// <returns>The actual close attempt; a failed attempt does not mark the cursor disposed.</returns>
    public override async ValueTask DisposeAsync()
    {
        DisposalAttempts++;
        if (BeforeDisposeAsync is { } beforeDispose)
        {
            await beforeDispose();
        }

        if (DisposalFailuresRemaining > 0)
        {
            DisposalFailuresRemaining--;
            throw DisposalFailure ?? new IOException("Synthetic input close failure.");
        }

        await base.DisposeAsync();
    }

    /// <summary>Rejects flushing because the fixture is a read-only source.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects seeking so export cannot depend on a rewindable source.</summary>
    /// <param name="offset">Unused requested displacement.</param>
    /// <param name="origin">Unused origin of the requested displacement.</param>
    /// <returns>No position; this fixture always throws.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects changing the source length.</summary>
    /// <param name="value">Unused proposed source length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writes to original source bytes.</summary>
    /// <param name="buffer">Unused input array.</param>
    /// <param name="offset">Unused input offset.</param>
    /// <param name="count">Unused byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
