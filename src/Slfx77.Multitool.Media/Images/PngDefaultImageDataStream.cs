// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Reads the consecutive IDAT payloads of an admitted immutable PNG without copying or indexing payloads.</summary>
/// <remarks>Animation fdAT payloads never replace the original default image. The caller owns full PNG admission.</remarks>
internal sealed class PngDefaultImageDataStream : Stream
{
    private readonly int _dataEnd;
    private readonly byte[] _png;
    private readonly CancellationToken _token;
    private int _chunk;
    private bool _disposed;
    private int _within;

    /// <summary>Checks chunk framing and CRCs, retaining only the first IDAT offset and zlib envelope facts.</summary>
    /// <param name="png">Borrowed immutable PNG bytes whose Gray16 IHDR has already been checked.</param>
    /// <param name="token">Cancels chunk validation and compressed reads.</param>
    internal PngDefaultImageDataStream(byte[] png, CancellationToken token)
    {
        _png = png;
        _token = token;
        var offset = 8;
        var firstData = -1;
        var dataEnd = -1;
        var ended = false;
        var transparency = false;
        long compressedBytes = 0;
        uint header = 0, trailer = 0;
        var headerBytes = 0;
        while (offset <= png.Length - 12)
        {
            token.ThrowIfCancellationRequested();
            var lengthValue = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset, 4));
            if (lengthValue > int.MaxValue || lengthValue > png.Length - offset - 12)
            {
                throw Invalid("PNG chunk exceeds the encoded input.");
            }

            var length = (int)lengthValue;
            var type = png.AsSpan(offset + 4, 4);
            foreach (var character in type)
            {
                if (character is not (>= (byte)'A' and <= (byte)'Z') and not (>= (byte)'a' and <= (byte)'z'))
                {
                    throw Invalid("PNG chunk type is invalid.");
                }
            }

            if ((type[2] & 32) != 0)
            {
                throw Invalid("PNG chunk reserved bit is invalid.");
            }

            var crc = PngAnimationDecoder.UpdateCrc(uint.MaxValue, type);
            for (var checkedBytes = 0; checkedBytes < length;)
            {
                token.ThrowIfCancellationRequested();
                var count = Math.Min(65536, length - checkedBytes);
                crc = PngAnimationDecoder.UpdateCrc(crc, png.AsSpan(offset + 8 + checkedBytes, count));
                checkedBytes += count;
            }

            if (~crc != BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length, 4)))
            {
                throw Invalid("PNG chunk CRC does not match its payload.");
            }

            var next = checked(offset + length + 12);
            if (type.SequenceEqual("IHDR"u8))
            {
                if (offset != 8 || length != 13)
                {
                    throw Invalid("PNG has an unexpected IHDR chunk.");
                }
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                if (dataEnd >= 0 && dataEnd != offset)
                {
                    throw Invalid("PNG IDAT chunks are not consecutive.");
                }

                if (firstData < 0)
                {
                    firstData = offset;
                }

                var data = png.AsSpan(offset + 8, length);
                for (var index = 0; index < data.Length && headerBytes < 2; index++, headerBytes++)
                {
                    header = (header << 8) | data[index];
                }

                for (var index = Math.Max(0, length - 4); index < length; index++)
                {
                    trailer = (trailer << 8) | data[index];
                }

                compressedBytes += length;
                dataEnd = next;
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                if (transparency || firstData >= 0 || length != 2)
                {
                    throw Invalid("Gray16 PNG transparency must be one original sample before IDAT.");
                }

                transparency = true;
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                if (length != 0 || firstData < 0 || next != png.Length)
                {
                    throw Invalid("PNG has no final empty IEND after its default image.");
                }

                ended = true;
                break;
            }
            else if ((type[0] & 32) == 0)
            {
                throw Invalid("Gray16 PNG contains an unsupported critical chunk.");
            }

            offset = next;
        }

        if (!ended || compressedBytes < 6 || ((header >> 8) & 15) != 8 || header >> 12 > 7 ||
            header % 31 != 0 || (header & 32) != 0)
        {
            throw Invalid("PNG default image has no complete supported zlib envelope.");
        }

        _chunk = firstData;
        _dataEnd = dataEnd;
        ExpectedAdler32 = trailer;
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Gets the original IDAT zlib trailer without reading animation-frame compressed bytes.</summary>
    internal uint ExpectedAdler32 { get; }

    /// <summary>Whether compressed reads remain available.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>The forward-only inflater input never exposes seeking.</summary>
    public override bool CanSeek => false;

    /// <summary>The borrowed PNG is immutable.</summary>
    public override bool CanWrite => false;

    /// <summary>Random-access length is not exposed by this forward-only view.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Random-access position is not exposed by this forward-only view.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Copies at most 64 KiB from one IDAT payload, advancing over empty chunk envelopes without allocation.</summary>
    /// <param name="buffer">The caller's inflater buffer.</param>
    /// <returns>Compressed bytes copied, or zero at the end of the original default image.</returns>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _token.ThrowIfCancellationRequested();
        if (buffer.IsEmpty)
        {
            return 0;
        }

        while (_chunk < _dataEnd)
        {
            _token.ThrowIfCancellationRequested();
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(_png.AsSpan(_chunk, 4));
            if (_within == length)
            {
                _chunk += length + 12;
                _within = 0;
                continue;
            }

            var count = Math.Min(Math.Min(buffer.Length, 65536), length - _within);
            _png.AsSpan(_chunk + 8 + _within, count).CopyTo(buffer);
            _within += count;
            _token.ThrowIfCancellationRequested();
            return count;
        }

        return 0;
    }

    /// <summary>Uses the same bounded read while preserving array argument validation.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Retires the borrowed view without modifying the caller's PNG.</summary>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }

    /// <summary>This read-only view buffers no output.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects seeking in the forward-only compressed view.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects mutation of borrowed input.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects mutation of borrowed input.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Preserves the current image-format failure family for malformed pixel input.</summary>
    private static InvalidDataException Invalid(string message)
    {
        return new(message);
    }
}
