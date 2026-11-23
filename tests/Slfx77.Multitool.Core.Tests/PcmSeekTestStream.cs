namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes a seekable byte oracle with observable cursor changes and explicitly suspended reads or retirement.</summary>
internal sealed class PcmSeekTestStream : MemoryStream
{
    private int _readCalls;

    /// <summary>Wraps the test's independent encoded samples without copying or changing their initial position.</summary>
    /// <param name="bytes">The complete small container, including any prefix and following chunks.</param>
    public PcmSeekTestStream(byte[] bytes) : base(bytes, false)
    {
    }

    /// <summary>Limits each read independently of the PCM source's requested buffer size.</summary>
    public int MaximumReadBytes { get; init; } = int.MaxValue;

    /// <summary>Optionally suspends the numbered read before it consumes any input.</summary>
    public int? BlockOnRead { get; init; }

    /// <summary>Whether asynchronous disposal waits for explicit test release.</summary>
    public bool BlockDisposal { get; init; }

    /// <summary>Counts explicit positioning operations, excluding ordinary read advancement.</summary>
    public int PositionWrites { get; private set; }

    /// <summary>Counts asynchronous stream retirement calls.</summary>
    public int DisposalCalls { get; private set; }

    /// <summary>Signals that the selected read reached its suspension point.</summary>
    public TaskCompletionSource ReadBlocked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Releases the selected read when cancellation is not being tested.</summary>
    public TaskCompletionSource AllowRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Signals that source retirement entered the underlying stream.</summary>
    public TaskCompletionSource DisposalStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Releases deliberately suspended retirement.</summary>
    public TaskCompletionSource AllowDisposal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Retains MemoryStream positioning while observing changes made by the PCM source.</summary>
    public override long Position
    {
        get => base.Position;
        set
        {
            PositionWrites++;
            base.Position = value;
        }
    }

    /// <summary>Reads a bounded prefix, optionally waiting for release or the caller's cancellation.</summary>
    /// <param name="buffer">Caller-owned destination bytes.</param>
    /// <param name="cancellationToken">Cancels the suspended read and the underlying memory read.</param>
    /// <returns>The consumed byte count, or zero at EOF.</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (++_readCalls == BlockOnRead)
        {
            ReadBlocked.TrySetResult();
            await AllowRead.Task.WaitAsync(cancellationToken);
        }

        return await base.ReadAsync(buffer[..Math.Min(buffer.Length, MaximumReadBytes)], cancellationToken);
    }

    /// <summary>Observes retirement and optionally holds it so queued source access can be checked.</summary>
    public override async ValueTask DisposeAsync()
    {
        DisposalCalls++;
        DisposalStarted.TrySetResult();
        if (BlockDisposal)
        {
            await AllowDisposal.Task;
        }

        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
