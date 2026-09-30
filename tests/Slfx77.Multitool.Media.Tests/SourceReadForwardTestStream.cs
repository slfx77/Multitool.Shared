namespace Slfx77.Multitool.Media.Tests;

/// <summary>Supplies short forward-only reads and rejects all attempts to inspect or change its position.</summary>
internal sealed class SourceReadForwardTestStream(byte[] payload, int maximumRead = int.MaxValue,
    Action? afterRead = null) : Stream
{
    private int _offset;

    /// <summary>Gets the number of delivered bytes without exposing a seekable cursor.</summary>
    public int BytesRead => _offset;

    /// <summary>Gets the largest buffer requested by the reader.</summary>
    public int MaximumRequest { get; private set; }

    /// <summary>Gets whether the borrower disposed its input.</summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => !IsDisposed;
    /// <inheritdoc />
    public override bool CanSeek => false;
    /// <inheritdoc />
    public override bool CanWrite => false;
    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();
    /// <inheritdoc />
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
        var count = Math.Min(Math.Min(buffer.Length, maximumRead), payload.Length - _offset);
        payload.AsSpan(_offset, count).CopyTo(buffer);
        _offset += count;
        afterRead?.Invoke();
        return count;
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    /// <inheritdoc />
    public override void Flush() => throw new NotSupportedException();
    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();
    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
