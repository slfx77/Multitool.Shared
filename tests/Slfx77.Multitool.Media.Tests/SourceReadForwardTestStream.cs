namespace Slfx77.Multitool.Media.Tests;

/// <summary>Supplies short forward-only reads and rejects all attempts to inspect or change its position.</summary>
internal sealed class SourceReadForwardTestStream(
    byte[] payload,
    int maximumRead = int.MaxValue,
    Action? afterRead = null) : Stream
{
    /// <summary>Gets the number of delivered bytes without exposing a seekable cursor.</summary>
    public int BytesRead { get; private set; }

    /// <summary>Gets the largest buffer requested by the reader.</summary>
    public int MaximumRequest { get; private set; }

    /// <summary>Gets whether the borrower disposed its input.</summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    /// <summary>Reports readable capability until this fixture records disposal.</summary>
    public override bool CanRead => !IsDisposed;

    /// <inheritdoc />
    /// <summary>Reports no seeking so consumers must handle an unknown forward-only extent.</summary>
    public override bool CanSeek => false;

    /// <inheritdoc />
    /// <summary>Reports no write capability for the borrowed source payload.</summary>
    public override bool CanWrite => false;

    /// <inheritdoc />
    /// <summary>Rejects length queries so tests detect attempts to premeasure a forward-only source.</summary>
    /// <exception cref="NotSupportedException">Every length query is unsupported.</exception>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    /// <summary>Rejects both position queries and assignments without exposing the internal delivered-byte count.</summary>
    /// <exception cref="NotSupportedException">Both cursor operations are unsupported, including after disposal.</exception>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Copies at most the configured fragment and invokes the caller's cancellation or failure hook.</summary>
    /// <param name="buffer">The requested output span.</param>
    /// <returns>The delivered byte count, including zero at EOF.</returns>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        MaximumRequest = Math.Max(MaximumRequest, buffer.Length);
        var count = Math.Min(Math.Min(buffer.Length, maximumRead), payload.Length - BytesRead);
        payload.AsSpan(BytesRead, count).CopyTo(buffer);
        BytesRead += count;
        afterRead?.Invoke();
        return count;
    }

    /// <inheritdoc />
    /// <summary>Routes the requested array segment through the observed short-read path and its post-consumption hook.</summary>
    /// <param name="buffer">The caller-owned output array.</param>
    /// <param name="offset">The first output byte to fill.</param>
    /// <param name="count">The requested length before the fixture's fragment and remaining-payload limits.</param>
    /// <returns>The delivered byte count, including zero at EOF; hook failures propagate after the cursor advances.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc />
    /// <summary>Records disposal before delegating to Stream cleanup, without modifying the borrowed payload array.</summary>
    /// <param name="disposing">Passed to base cleanup; the observable disposed flag is set for either value.</param>
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }

    /// <inheritdoc />
    /// <summary>Rejects every seek without changing the delivered-byte cursor.</summary>
    /// <param name="offset">The unused requested displacement.</param>
    /// <param name="origin">The unused requested origin.</param>
    /// <exception cref="NotSupportedException">The fixture is forward-only.</exception>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    /// <summary>Rejects flushing to expose unexpected output operations on a borrowed input stream.</summary>
    /// <exception cref="NotSupportedException">The fixture has no flush operation.</exception>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    /// <summary>Rejects resizing without changing the borrowed payload or cursor.</summary>
    /// <param name="value">The unused requested length.</param>
    /// <exception cref="NotSupportedException">The forward-only source cannot be resized.</exception>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    /// <summary>Rejects every write without reading or retaining the supplied source array.</summary>
    /// <param name="buffer">The unused caller-owned source array.</param>
    /// <param name="offset">The unused source offset.</param>
    /// <param name="count">The unused source count.</param>
    /// <exception cref="NotSupportedException">The fixture only supplies reads.</exception>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
