namespace Slfx77.Multitool.Core.Tests;

/// <summary>Observes actual flushed report chunks and injected storage failures without changing stream ownership.</summary>
internal sealed class ModelReportTestStream : MemoryStream
{
    /// <summary>The greatest individual flushed byte count.</summary>
    internal int MaximumWriteBytes { get; private set; }

    /// <summary>The number of completed output writes.</summary>
    internal int WriteCount { get; private set; }

    /// <summary>Whether subsequent output writes fail with the fixture storage error.</summary>
    internal bool FailWrites { get; set; }

    /// <summary>Records a synchronous output chunk before storing its bytes.</summary>
    /// <param name="buffer">The source byte array.</param>
    /// <param name="offset">The first byte to copy.</param>
    /// <param name="count">The number of source bytes.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        Record(count);
        base.Write(buffer, offset, count);
    }

    /// <summary>Records a synchronous span without retaining the caller's buffer.</summary>
    /// <param name="buffer">The source bytes.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        Record(buffer.Length);
        base.Write(buffer);
    }

    /// <summary>Records the JSON writer's asynchronous flush without borrowing its memory beyond completion.</summary>
    /// <param name="buffer">The source bytes.</param>
    /// <param name="cancellationToken">Cancellation of this actual stream write.</param>
    /// <returns>Immediate completion or the configured storage failure.</returns>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Record(buffer.Length);
        base.Write(buffer.Span);
        return ValueTask.CompletedTask;
    }

    /// <summary>Fails before mutation or records one completed fixture write.</summary>
    private void Record(int count)
    {
        if (FailWrites)
        {
            throw new IOException("The report destination failed.");
        }

        MaximumWriteBytes = Math.Max(MaximumWriteBytes, count);
        WriteCount++;
    }
}
