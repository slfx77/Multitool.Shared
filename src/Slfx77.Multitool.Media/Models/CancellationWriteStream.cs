namespace Slfx77.Multitool.Media.Models;

/// <summary>Checks cancellation at serializer stream operations while preserving explicit destination ownership.</summary>
internal sealed class CancellationWriteStream : Stream
{
    private readonly CancellationToken _cancellationToken;
    private readonly Stream _destination;
    private readonly bool _leaveOpen;

    /// <summary>Wraps the destination without taking ownership unless requested.</summary>
    internal CancellationWriteStream(Stream destination, bool leaveOpen, CancellationToken cancellationToken)
    {
        _destination = destination;
        _leaveOpen = leaveOpen;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Always returns false because this serializer adapter does not expose reads.</summary>
    public override bool CanRead => false;

    /// <summary>Reports whether the destination supports seeking.</summary>
    public override bool CanSeek => _destination.CanSeek;

    /// <summary>Reports whether the destination currently supports writing.</summary>
    public override bool CanWrite => _destination.CanWrite;

    /// <summary>Returns the destination length, propagating unsupported or disposed stream failures.</summary>
    public override long Length => _destination.Length;

    /// <summary>Gets or sets the destination position directly, preserving its range, disposal, and seek-support validation.</summary>
    /// <remarks>
    ///     Position access does not check cancellation; serializer read/write operations retain their own cancellation
    ///     checks.
    /// </remarks>
    public override long Position
    {
        get => _destination.Position;
        set => _destination.Position = value;
    }

    /// <summary>Flushes after checking cancellation.</summary>
    public override void Flush()
    {
        _cancellationToken.ThrowIfCancellationRequested();
        _destination.Flush();
    }

    /// <summary>Rejects reads because this adapter only supports GLB output.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Forwards serializer seeks after checking cancellation.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _destination.Seek(offset, origin);
    }

    /// <summary>Forwards length changes after checking cancellation.</summary>
    public override void SetLength(long value)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        _destination.SetLength(value);
    }

    /// <summary>Forwards an array write after checking cancellation.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        _destination.Write(buffer, offset, count);
    }

    /// <summary>Forwards a span write after checking cancellation.</summary>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        _destination.Write(buffer);
    }

    /// <summary>Disposes the destination only when this operation was given ownership.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_leaveOpen)
        {
            _destination.Dispose();
        }

        base.Dispose(disposing);
    }
}
