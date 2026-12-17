namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Provides real seekable bytes with controlled read, restore and pending-I/O failures.</summary>
internal sealed class BorrowedRangeTestStream : MemoryStream
{
    /// <summary>Creates the bounded original source used by ownership and cancellation checks.</summary>
    internal BorrowedRangeTestStream() : base(new byte[8])
    {
    }

    /// <summary>The exact optional read failure.</summary>
    internal Exception? ReadFailure { get; set; }

    /// <summary>The original position whose restoration should fail.</summary>
    internal long? FailingPosition { get; set; }

    /// <summary>The stable restoration failure retained for identity assertions.</summary>
    internal IOException RestoreFailure { get; } = new("restore failed");

    /// <summary>Whether asynchronous reads wait until their token is canceled.</summary>
    internal bool DelayReads { get; init; }

    /// <summary>Optional action performed after actual bytes are read, before the borrowed cursor can publish them.</summary>
    internal Action? AfterRead { get; init; }

    /// <summary>Signals actual entry into the asynchronous read.</summary>
    internal TaskCompletionSource ReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Moves the real parent cursor unless the requested restoration is configured to fail.</summary>
    public override long Position
    {
        get => base.Position;
        set
        {
            if (value == FailingPosition)
            {
                throw RestoreFailure;
            }

            base.Position = value;
        }
    }

    /// <summary>Reads real bytes or throws the configured original failure.</summary>
    public override int Read(Span<byte> buffer)
    {
        if (ReadFailure is not null)
        {
            throw ReadFailure;
        }

        var read = base.Read(buffer);
        AfterRead?.Invoke();
        return read;
    }

    /// <summary>Exposes a genuinely pending read whose cancellation can be observed independently of its caller.</summary>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ReadStarted.TrySetResult();
        if (DelayReads)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        return Read(buffer.Span);
    }
}
