namespace Slfx77.Multitool.Core.Tests;

/// <summary>Retains small output bytes while rejecting destination-position and length dependencies.</summary>
internal sealed class WaveLoopOutputTestStream : MemoryStream
{
    /// <summary>Optionally fails a numbered write after earlier output has succeeded.</summary>
    public int? FailOnWrite { get; init; }
    /// <summary>Counts asynchronous write attempts.</summary>
    public int WriteCalls { get; private set; }
    /// <summary>The exporter must not require readable output.</summary>
    public override bool CanRead => false;
    /// <summary>The exporter must emit a finished header without seeking.</summary>
    public override bool CanSeek => false;
    /// <summary>Rejects querying the size of a sequential destination.</summary>
    public override long Length => throw new NotSupportedException();
    /// <summary>Rejects both querying and changing the destination cursor.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Observes each write and optionally fails it without disposing caller-owned output.</summary>
    /// <param name="buffer">The next sequential output bytes.</param>
    /// <param name="cancellationToken">Cancellation forwarded by the exporter.</param>
    /// <returns>Completion after appending the supplied bytes.</returns>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        WriteCalls++;
        if (WriteCalls == FailOnWrite) throw new IOException("Synthetic PCM write failure.");
        return base.WriteAsync(buffer, cancellationToken);
    }

    /// <summary>Rejects flushing a destination whose lifetime belongs to its caller.</summary>
    public override void Flush() => throw new NotSupportedException();
    /// <summary>Rejects seeking even if a caller ignores the advertised capability.</summary>
    /// <param name="offset">Unused displacement.</param>
    /// <param name="loc">Unused origin.</param>
    /// <returns>No value because the fixture is sequential.</returns>
    public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
}
