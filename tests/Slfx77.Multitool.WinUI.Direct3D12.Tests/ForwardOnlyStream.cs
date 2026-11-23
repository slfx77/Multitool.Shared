namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Owns an in-memory transport while forbidding position-dependent access and limiting each read to three bytes.</summary>
internal sealed class ForwardOnlyStream : Stream
{
    private readonly MemoryStream buffer;

    /// <summary>Creates an empty forward-only output with an independently owned backing stream.</summary>
    internal ForwardOnlyStream() : this(new MemoryStream())
    {
    }

    /// <summary>Wraps fixture bytes without copying them; disposing the transport closes its backing stream.</summary>
    /// <param name="bytes">The caller's fixture buffer, which remains accessible after disposal.</param>
    internal ForwardOnlyStream(byte[] bytes) : this(new MemoryStream(bytes))
    {
    }

    /// <summary>Takes ownership of a backing stream whose position and capacity remain private to the transport.</summary>
    /// <param name="buffer">The backing stream to close when this wrapper is disposed.</param>
    internal ForwardOnlyStream(MemoryStream buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        this.buffer = buffer;
    }

    /// <summary>Reports whether the backing stream remains open for reads.</summary>
    public override bool CanRead => buffer.CanRead;

    /// <summary>Reports that all position-dependent operations are unavailable.</summary>
    public override bool CanSeek => false;

    /// <summary>Reports whether the backing stream remains open for writes.</summary>
    public override bool CanWrite => buffer.CanWrite;

    /// <summary>Rejects length queries, as a nonseekable transport would.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Rejects both reading and setting the stream position.</summary>
    public override long Position
    {
        /// <summary>Rejects position queries.</summary>
        get => throw new NotSupportedException();
        /// <summary>Rejects position changes.</summary>
        set => throw new NotSupportedException();
    }

    /// <summary>Copies all accumulated bytes for fixture assertions without exposing a seekable transport to production code.</summary>
    /// <returns>An independent snapshot of the backing bytes, including after disposal.</returns>
    internal byte[] ToArray()
    {
        return buffer.ToArray();
    }

    /// <summary>Flushes the backing stream without querying its position or length.</summary>
    public override void Flush()
    {
        buffer.Flush();
    }

    /// <summary>Returns at most three bytes to exercise complete-read handling without an artificial end of stream.</summary>
    /// <param name="destination">The destination array.</param>
    /// <param name="offset">Its first writable index.</param>
    /// <param name="count">The requested maximum bytes.</param>
    /// <returns>The actual short read, or zero at the end of the stream.</returns>
    public override int Read(byte[] destination, int offset, int count)
    {
        return buffer.Read(destination, offset, Math.Min(count, 3));
    }

    /// <summary>Returns a bounded short span read under the same forward-only behavior.</summary>
    /// <param name="destination">The writable destination.</param>
    /// <returns>The actual bytes copied, or zero at the end of the stream.</returns>
    public override int Read(Span<byte> destination)
    {
        return buffer.Read(destination[..Math.Min(destination.Length, 3)]);
    }

    /// <summary>Appends or replaces bytes at the backing stream's internal position without exposing position access.</summary>
    /// <param name="source">The source array.</param>
    /// <param name="offset">Its first readable index.</param>
    /// <param name="count">The number of bytes to write.</param>
    public override void Write(byte[] source, int offset, int count)
    {
        buffer.Write(source, offset, count);
    }

    /// <summary>Writes the supplied bytes using the backing stream's ordinary capacity handling.</summary>
    /// <param name="source">The bytes to write.</param>
    public override void Write(ReadOnlySpan<byte> source)
    {
        buffer.Write(source);
    }

    /// <summary>Writes one byte without querying the wrapper's unsupported length.</summary>
    /// <param name="value">The byte to write.</param>
    public override void WriteByte(byte value)
    {
        buffer.WriteByte(value);
    }

    /// <summary>Rejects seeking without modifying the backing stream.</summary>
    /// <param name="offset">The unsupported requested offset.</param>
    /// <param name="origin">The unsupported origin.</param>
    /// <returns>No result; seeking always throws.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects resizing because a forward-only transport cannot reposition its endpoint.</summary>
    /// <param name="value">The unsupported requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Closes the owned backing stream when the caller disposes the transport.</summary>
    /// <param name="disposing">Whether managed resources should be released.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            buffer.Dispose();
        }

        base.Dispose(disposing);
    }
}
