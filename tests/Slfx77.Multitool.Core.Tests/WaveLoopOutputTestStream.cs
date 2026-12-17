namespace Slfx77.Multitool.Core.Tests;

/// <summary>Retains small output bytes while rejecting destination-position and length dependencies.</summary>
internal sealed class WaveLoopOutputTestStream : Stream
{
    private readonly MemoryStream _buffer = new();

    /// <summary>Optionally fails a numbered write after earlier output has succeeded.</summary>
    public int? FailOnWrite { get; init; }

    /// <summary>Counts asynchronous write attempts.</summary>
    public int WriteCalls { get; private set; }

    /// <summary>The exporter must not require readable output.</summary>
    public override bool CanRead => false;

    /// <summary>The exporter must emit a finished header without seeking.</summary>
    public override bool CanSeek => false;

    /// <summary>Reports the wrapped buffer's lifetime without exposing its random-access capabilities.</summary>
    public override bool CanWrite => _buffer.CanWrite;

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
        ObserveWrite();
        return _buffer.WriteAsync(buffer, cancellationToken);
    }

    /// <summary>Returns independently owned captured bytes without exposing a seekable destination to the exporter.</summary>
    /// <returns>The complete bytes appended before completion or failure.</returns>
    public byte[] ToArray()
    {
        return _buffer.ToArray();
    }

    /// <summary>Supports ordinary sequential writes through the same observed failure boundary.</summary>
    /// <param name="buffer">The bytes to append.</param>
    /// <param name="offset">The first source byte.</param>
    /// <param name="count">The byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        ObserveWrite();
        _buffer.Write(buffer, offset, count);
    }

    /// <summary>Counts a write and throws the requested deterministic destination failure.</summary>
    private void ObserveWrite()
    {
        WriteCalls++;
        if (WriteCalls == FailOnWrite)
        {
            throw new IOException("Synthetic PCM write failure.");
        }
    }

    /// <summary>Releases the captured buffer only when the test owner explicitly disposes this stream.</summary>
    /// <param name="disposing">Whether managed resources are being released.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _buffer.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Rejects reads from the sequential output.</summary>
    /// <param name="buffer">Unused destination.</param>
    /// <param name="offset">Unused destination offset.</param>
    /// <param name="count">Unused requested count.</param>
    /// <returns>No bytes because reading is unsupported.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects changing a sequential destination's extent.</summary>
    /// <param name="value">Unused requested extent.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects flushing a destination whose lifetime belongs to its caller.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects seeking even if a caller ignores the advertised capability.</summary>
    /// <param name="offset">Unused displacement.</param>
    /// <param name="loc">Unused origin.</param>
    /// <returns>No value because the fixture is sequential.</returns>
    public override long Seek(long offset, SeekOrigin loc)
    {
        throw new NotSupportedException();
    }
}
