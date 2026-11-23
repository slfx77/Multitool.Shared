namespace Slfx77.Multitool.Media.Tests;

/// <summary>Suspends real PCM input reads and observes retirement before dependent lease release.</summary>
internal sealed class PcmDecodedDrainTestStream : MemoryStream
{
    private readonly List<string> _events;

    /// <summary>Wraps fixed sample bytes and records asynchronous retirement in the caller's ordered event list.</summary>
    /// <param name="bytes">Small independent PCM sample bytes.</param>
    /// <param name="events">Events shared with dependent test owners.</param>
    public PcmDecodedDrainTestStream(byte[] bytes, List<string> events) : base(bytes, false)
    {
        _events = events;
    }

    /// <summary>Whether reading waits for explicit release or cancellation.</summary>
    public bool BlockRead { get; init; }

    /// <summary>An optional failure before the stream proves it has retired.</summary>
    public Exception? DisposalFailure { get; init; }

    /// <summary>The number of actual asynchronous retirement attempts.</summary>
    public int DisposeAttempts { get; private set; }

    /// <summary>Signals entry to the deliberately suspended read.</summary>
    public TaskCompletionSource ReadBlocked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Releases reading during test cleanup even if an assertion fails.</summary>
    public TaskCompletionSource AllowRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Holds the PCM read until released or canceled, then delegates to the real memory stream.</summary>
    /// <param name="buffer">Destination supplied by the bounded PCM source.</param>
    /// <param name="cancellationToken">Cancels the suspended or underlying read.</param>
    /// <returns>The actual consumed byte count.</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (BlockRead)
        {
            ReadBlocked.TrySetResult();
            await AllowRead.Task.WaitAsync(cancellationToken);
        }

        return await base.ReadAsync(buffer, cancellationToken);
    }

    /// <summary>Records retirement and optionally fails while retaining the input resource.</summary>
    public override async ValueTask DisposeAsync()
    {
        DisposeAttempts++;
        _events.Add("source");
        if (DisposalFailure is { } failure)
        {
            throw failure;
        }

        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
