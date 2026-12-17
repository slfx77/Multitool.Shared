namespace Slfx77.Multitool.Media.Tests;

/// <summary>Captures written bytes while rejecting all random-access assumptions in a known-length export.</summary>
internal sealed class WaveQuantizationTestStream : Stream
{
    private readonly MemoryStream _storage = new();

    /// <summary>Gets false because the fixture exposes only sequential writes.</summary>
    public override bool CanRead => false;

    /// <summary>Gets false to model a forward-only output.</summary>
    public override bool CanSeek => false;

    /// <summary>Gets whether the owned capture stream remains writable.</summary>
    public override bool CanWrite => _storage.CanWrite;

    /// <summary>Rejects querying output length.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Rejects querying or setting a stream position.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Rejects seeking even if a caller neglects the capability flag.</summary>
    /// <param name="offset">The unsupported requested offset.</param>
    /// <param name="origin">The unsupported requested origin.</param>
    /// <returns>Never returns a position.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects resizing through this sequential output.</summary>
    /// <param name="value">The unsupported requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects reads from the write-only fixture.</summary>
    /// <param name="buffer">The unsupported destination.</param>
    /// <param name="offset">The unsupported buffer offset.</param>
    /// <param name="count">The unsupported requested count.</param>
    /// <returns>Never returns a read count.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Writes directly to storage without exposing its random-access capabilities.</summary>
    /// <param name="buffer">The bytes to write.</param>
    /// <param name="offset">The first selected byte.</param>
    /// <param name="count">The number of selected bytes.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        _storage.Write(buffer, offset, count);
    }

    /// <summary>Writes a borrowed span directly to the capture stream.</summary>
    /// <param name="buffer">The bytes to write.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _storage.Write(buffer);
    }

    /// <summary>Forwards asynchronous writes and cancellation to the independent capture stream.</summary>
    /// <param name="buffer">The bytes to write.</param>
    /// <param name="cancellationToken">Cancellation for this write.</param>
    /// <returns>Completion of the captured write.</returns>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return _storage.WriteAsync(buffer, cancellationToken);
    }

    /// <summary>Flushes the independent capture stream.</summary>
    public override void Flush()
    {
        _storage.Flush();
    }

    /// <summary>Returns the captured fixture bytes without querying this stream's unsupported length or position.</summary>
    /// <returns>A copy of all bytes written.</returns>
    internal byte[] ToArray()
    {
        return _storage.ToArray();
    }

    /// <summary>Releases the owned capture stream.</summary>
    /// <param name="disposing">Whether managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _storage.Dispose();
        }

        base.Dispose(disposing);
    }
}
