// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Counts physical reads from a tiny encoded image followed by a large unallocated zero tail.</summary>
internal sealed class ImageFrameReadCountStream : Stream
{
    private readonly byte[] _image;
    private bool _disposed;

    /// <summary>Borrows test fixture bytes and exposes additional zero bytes without allocating the tail.</summary>
    internal ImageFrameReadCountStream(byte[] image, int tailLength)
    {
        _image = image;
        Length = image.Length + (long)tailLength;
    }

    /// <summary>Gets actual bytes returned, including repeated reads and synthetic tail bytes.</summary>
    internal long BytesRead { get; private set; }

    /// <summary>Gets whether the fixture remains open for reads.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Gets whether the fixture remains open for seeks.</summary>
    public override bool CanSeek => !_disposed;

    /// <summary>The fixture never accepts writes.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the encoded prefix plus virtual trailing extent.</summary>
    public override long Length { get; }

    /// <summary>Gets or sets the observed source cursor.</summary>
    public override long Position { get; set; }

    /// <summary>Returns only the requested encoded or zero-filled fragment and records its physical size.</summary>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var count = (int)Math.Min(buffer.Length, Math.Max(0, Length - Position));
        buffer[..count].Clear();
        if (Position < _image.Length)
        {
            var prefix = (int)Math.Min(count, _image.Length - Position);
            _image.AsSpan((int)Position, prefix).CopyTo(buffer);
        }

        Position += count;
        BytesRead += count;
        return count;
    }

    /// <summary>Routes array reads through the same exact physical-read counter.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Exposes asynchronous reads so accidental ImageSharp staging is measured rather than hidden.</summary>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Supports decoder repositioning through ordinary seek origins.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        return Position = checked(offset + (origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => Position,
            SeekOrigin.End => Length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        }));
    }

    /// <summary>No output is buffered.</summary>
    public override void Flush()
    {
    }

    /// <summary>Rejects encoded source resizing.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects encoded source mutation.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Retires the fixture and leaves caller-owned encoded bytes unchanged.</summary>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }
}
