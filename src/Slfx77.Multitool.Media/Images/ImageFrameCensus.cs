// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Counts bounded container frame headers without decompressing or retaining encoded payloads.</summary>
/// <remarks>
///     This census supplies explicit prefix limits independently of any codec. GIF/WebP selected prefixes
///     carry bounded encoded extents; TIFF retains its masked next-directory pointer. Pixel decoding and
///     compositing belong to the native raster boundary or the existing in-process PNG compositor.
/// </remarks>
internal sealed class ImageFrameCensus
{
    private readonly Stream _input;
    private readonly long _origin;
    private readonly ImageFramePolicy? _policy;
    private readonly int? _requestedCount;
    private readonly CancellationToken _token;
    private int _count;
    private string? _diagnostic;
    private int _height;
    private ImageFrameInspectionStatus _status;
    private int _width;

    /// <summary>Captures a borrowed cursor and bounded metadata-only scan configuration.</summary>
    private ImageFrameCensus(Stream input, ImageFramePolicy? policy, int? requestedCount, CancellationToken token)
    {
        _input = input;
        _policy = policy;
        _requestedCount = requestedCount;
        _token = token;
        _origin = input.Position;
    }

    /// <summary>Gets the discovered prefix and its explicit completeness state.</summary>
    internal ImageFrameInspection Inspection => new(_width, _height, _count, _status, _diagnostic);

    /// <summary>Gets the decoder-specific iteration limit for the structurally admitted prefix.</summary>
    internal uint DecoderFrameLimit { get; private set; }

    /// <summary>Gets the forced raster format established by the container signature.</summary>
    internal string? FormatName { get; private set; }

    /// <summary>Gets the selected GIF/WebP encoded prefix extent, excluding any synthetic GIF trailer.</summary>
    internal long? EncodedPrefixLength { get; private set; }

    /// <summary>Gets the relative next-IFD field to mask for a selected TIFF prefix, otherwise null.</summary>
    internal long? TiffNextPointerOffset { get; private set; }

    /// <summary>Inspects supported headers up to the policy boundary or requested decoded prefix.</summary>
    /// <param name="input">Readable, seekable source positioned at the encoded image.</param>
    /// <param name="policy">Per-frame and aggregate decoded-pixel limits.</param>
    /// <param name="requestedCount">An explicit selected prefix length, or null for frame discovery.</param>
    /// <param name="token">Cancels every physical metadata read and seek.</param>
    /// <returns>The independent census and decoder-specific bounded prefix description.</returns>
    internal static ImageFrameCensus Read(Stream input, ImageFramePolicy policy, int? requestedCount,
        CancellationToken token)
    {
        var scan = new ImageFrameCensus(input, policy, requestedCount, token);
        Span<byte> header = stackalloc byte[12];
        token.ThrowIfCancellationRequested();
        var read = input.ReadAtLeast(header, header.Length, false);
        token.ThrowIfCancellationRequested();
        input.Position = scan._origin;
        if (read >= 6 && (header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8)))
        {
            scan.FormatName = "GIF";
            scan.ReadGif();
        }
        else if (read >= 8 && header[0] == 137 && header[1..8].SequenceEqual("PNG\r\n\x1a\n"u8))
        {
            scan.FormatName = "PNG";
            scan.ReadPng();
        }
        else if (read >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
        {
            scan.FormatName = "WEBP";
            scan.ReadWebp();
        }
        else if (read >= 4 && (header[..2].SequenceEqual("II"u8) || header[..2].SequenceEqual("MM"u8)))
        {
            scan.FormatName = "TIFF";
            scan.ReadTiff();
        }
        else
        {
            var info = ImageHeaderAdmission.ReadFrame(input, null, token);
            scan.FormatName = info.Format;
            if (info.Format is not ("JPEG" or "BMP" or "PBM" or "QOI" or "TGA"))
            {
                scan.Unsupported("This image format has no bounded frame-layout adapter.");
            }
            else
            {
                _ = scan.AddFrame(info.Width, info.Height, 1);
            }
        }

        token.ThrowIfCancellationRequested();
        return scan;
    }

    /// <summary>Validates all GIF framing without imposing indexed-selection canvas or storage policy.</summary>
    /// <param name="input">Borrowed seekable GIF at its first byte; the scan advances its cursor.</param>
    /// <param name="token">Cancels each metadata read and payload skip.</param>
    /// <remarks>
    ///     The complete alpha decoder retains its existing pixel admission. This scan only rejects malformed
    ///     frame dimensions, markers and truncated sub-block extents before a native codec can repair them.
    ///     LZW, disposal and clipping remain owned by that complete decoder. No pixel buffers are allocated.
    /// </remarks>
    internal static void ValidateCompleteGif(Stream input, CancellationToken token)
    {
        var scan = new ImageFrameCensus(input, null, null, token);
        scan.ReadGif();
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Admits one uniform canvas before pixel allocation, reserving scratch and returned pixels.</summary>
    private bool AddFrame(int width, int height, uint decoderLimit, long? nextIfd = null)
    {
        var policy = _policy ?? throw new InvalidOperationException("Frame admission requires an indexed policy.");
        if (_count == 0)
        {
            _width = width;
            _height = height;
        }

        if (width != _width || height != _height ||
            !ImageFramePolicy.FitsDimensions(width, height, policy.MaximumPixels, policy.MaximumEdge))
        {
            return Unsupported("Frame dimensions are nonuniform, invalid or exceed the image policy.");
        }

        var frameBytes = (long)width * height * 4;
        if (_count >= policy.MaximumFrames)
        {
            return Limit(ImageFrameInspectionStatus.FrameLimit,
                "Additional image frames exceed the frame-count limit.");
        }

        if ((long)_count + 3 > policy.MaximumDecodedBytes / frameBytes)
        {
            return Limit(ImageFrameInspectionStatus.MemoryLimit,
                "Additional image frames exceed the decoded-pixel storage budget.");
        }

        _count++;
        DecoderFrameLimit = decoderLimit;
        TiffNextPointerOffset = nextIfd;
        return _requestedCount != _count;
    }

    /// <summary>Records a supported-container limit without discarding the admitted earlier prefix.</summary>
    private bool Limit(ImageFrameInspectionStatus status, string diagnostic)
    {
        _status = status;
        _diagnostic = diagnostic;
        return false;
    }

    /// <summary>Records an unsupported layout without pretending that an earlier prefix is the total.</summary>
    private bool Unsupported(string diagnostic)
    {
        return Limit(ImageFrameInspectionStatus.UnsupportedLayout, diagnostic);
    }

    /// <summary>Scans GIF descriptors and complete selected sub-block extents; the native decoder owns LZW and disposal.</summary>
    private void ReadGif()
    {
        Span<byte> header = stackalloc byte[13];
        Read(header);
        var width = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
        var height = BinaryPrimitives.ReadUInt16LittleEndian(header[8..]);
        if ((header[10] & 128) != 0)
        {
            Skip(3L << ((header[10] & 7) + 1));
        }

        Span<byte> descriptor = stackalloc byte[9];
        while (true)
        {
            var marker = ReadByte();
            if (marker == 0x3b)
            {
                return;
            }

            if (marker == 0x21)
            {
                _ = ReadByte();
                SkipGifBlocks();
                continue;
            }

            if (marker != 0x2c)
            {
                throw new InvalidDataException("Invalid GIF frame marker.");
            }

            Read(descriptor);
            var left = BinaryPrimitives.ReadUInt16LittleEndian(descriptor);
            var top = BinaryPrimitives.ReadUInt16LittleEndian(descriptor[2..]);
            var frameWidth = BinaryPrimitives.ReadUInt16LittleEndian(descriptor[4..]);
            var frameHeight = BinaryPrimitives.ReadUInt16LittleEndian(descriptor[6..]);
            if (frameWidth == 0 || frameHeight == 0)
            {
                throw new InvalidDataException("Invalid GIF frame dimensions.");
            }

            if (_policy is not null && ((long)left + frameWidth > width || (long)top + frameHeight > height))
            {
                Unsupported("GIF frame rectangles outside the logical canvas are not admitted for indexed inspection.");
                return;
            }

            var continueScan = _policy is null || AddFrame(width, height, checked((uint)_count + 1));
            if (!continueScan && _requestedCount != _count)
            {
                return;
            }

            if ((descriptor[8] & 128) != 0)
            {
                Skip(3L << ((descriptor[8] & 7) + 1));
            }

            _ = ReadByte();
            SkipGifBlocks();
            EncodedPrefixLength = _input.Position - _origin;
            if (!continueScan)
            {
                return;
            }
        }
    }

    /// <summary>Skips GIF payload sub-blocks through their explicit zero terminator.</summary>
    private void SkipGifBlocks()
    {
        int length;
        while ((length = ReadByte()) != 0)
        {
            Skip(length);
        }
    }

    /// <summary>Counts PNG root and animation frames from bounded chunk headers and validates declared canvas rectangles.</summary>
    private void ReadPng()
    {
        Skip(8);
        Span<byte> header = stackalloc byte[8];
        Span<byte> payload = stackalloc byte[26];
        var width = 0;
        var height = 0;
        var pendingFrame = false;
        var root = false;
        uint frameControls = 0;
        while (true)
        {
            Read(header);
            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            var end = CheckedEnd((long)length + 4);
            var type = header[4..];
            if (type.SequenceEqual("IHDR"u8))
            {
                if (length != 13 || width != 0)
                {
                    throw new InvalidDataException("Invalid PNG image header.");
                }

                Read(payload[..13]);
                width = checked((int)BinaryPrimitives.ReadUInt32BigEndian(payload));
                height = checked((int)BinaryPrimitives.ReadUInt32BigEndian(payload[4..]));
            }
            else if (type.SequenceEqual("fcTL"u8))
            {
                if (length != 26)
                {
                    throw new InvalidDataException("Invalid PNG frame-control header.");
                }

                frameControls = checked(frameControls + 1);
                Read(payload);
                var frameWidth = BinaryPrimitives.ReadUInt32BigEndian(payload[4..]);
                var frameHeight = BinaryPrimitives.ReadUInt32BigEndian(payload[8..]);
                var x = BinaryPrimitives.ReadUInt32BigEndian(payload[12..]);
                var y = BinaryPrimitives.ReadUInt32BigEndian(payload[16..]);
                if (frameWidth == 0 || frameHeight == 0 || (long)x + frameWidth > width ||
                    (long)y + frameHeight > height)
                {
                    Unsupported("PNG frame geometry lies outside its declared canvas.");
                    return;
                }

                pendingFrame = true;
            }
            else if (type.SequenceEqual("IDAT"u8) && !root)
            {
                root = true;
                pendingFrame = false;
                if (!AddFrame(width, height, 1))
                {
                    return;
                }
            }
            else if (type.SequenceEqual("fdAT"u8) && pendingFrame)
            {
                if (!root || length < 4)
                {
                    throw new InvalidDataException("PNG frame data precedes its image data.");
                }

                pendingFrame = false;
                // Pinned PNG decode checks >= MaxFrames before reading fdAT, after incrementing fcTL.
                if (!AddFrame(width, height, checked(frameControls + 1)))
                {
                    return;
                }
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                if (!root || length != 0)
                {
                    throw new InvalidDataException("PNG has no complete image-data layout.");
                }

                Seek(end);
                return;
            }

            Seek(end);
        }
    }

    /// <summary>Counts WebP frames within the retained indexed-animation layout boundary.</summary>
    private void ReadWebp()
    {
        Span<byte> header = stackalloc byte[12];
        Read(header);
        var containerEnd = checked(_origin + 8 + BinaryPrimitives.ReadUInt32LittleEndian(header[4..]));
        if (containerEnd > _input.Length || containerEnd < _input.Position)
        {
            throw new InvalidDataException("Invalid WebP RIFF length.");
        }

        var width = 0;
        var height = 0;
        var animation = false;
        uint iterations = 0;
        Span<byte> chunk = stackalloc byte[8];
        Span<byte> frame = stackalloc byte[16];
        while (_input.Position < containerEnd)
        {
            Read(chunk);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            var end = CheckedEnd((long)length + (length & 1));
            if (end > containerEnd)
            {
                throw new InvalidDataException("WebP chunk exceeds RIFF bounds.");
            }

            var type = chunk[..4];
            if (type.SequenceEqual("VP8X"u8))
            {
                if (length != 10)
                {
                    throw new InvalidDataException("Invalid WebP extended header.");
                }

                Read(frame[..10]);
                width = ReadUInt24(frame[4..]) + 1;
                height = ReadUInt24(frame[7..]) + 1;
            }
            else if (type.SequenceEqual("ANIM"u8))
            {
                if (length != 6 || animation)
                {
                    throw new InvalidDataException("Invalid WebP animation header.");
                }

                animation = true;
            }
            else if (animation)
            {
                iterations = checked(iterations + 1);
                if (type.SequenceEqual("ANMF"u8))
                {
                    if (length < 16)
                    {
                        throw new InvalidDataException("Invalid WebP animation frame.");
                    }

                    Read(frame);
                    var x = 2L * ReadUInt24(frame);
                    var y = 2L * ReadUInt24(frame[3..]);
                    var frameWidth = ReadUInt24(frame[6..]) + 1;
                    var frameHeight = ReadUInt24(frame[9..]) + 1;
                    if (x + frameWidth > width || y + frameHeight > height)
                    {
                        Unsupported("WebP frame geometry lies outside its declared canvas.");
                        return;
                    }

                    var dimensions = ReadWebpPixelHeader(end - (length & 1));
                    if (dimensions.Width != frameWidth || dimensions.Height != frameHeight)
                    {
                        Unsupported("WebP compressed-frame dimensions differ from its animation rectangle.");
                        return;
                    }

                    EncodedPrefixLength = end - _origin;
                    if (!AddFrame(width, height, iterations))
                    {
                        return;
                    }
                }
                else if (type.SequenceEqual("EXIF"u8) || type.SequenceEqual("XMP "u8))
                {
                    // Preserve the qualified indexed-frame boundary for inter-frame metadata.
                    // Supporting this additional layout requires separate prefix/replay validation.
                    Unsupported(
                        "WebP inter-frame metadata is outside the supported indexed layout; only the preceding frame prefix is admitted.");
                    return;
                }
                else
                {
                    Unsupported(
                        "This WebP animation contains chunks unsupported by bounded decoder iteration mapping.");
                    return;
                }
            }
            else if (type.SequenceEqual("VP8 "u8) || type.SequenceEqual("VP8L"u8))
            {
                // Inspect only this static payload's fixed dimensions, not arbitrary following chunks.
                Seek(_input.Position - 8);
                var dimensions = ReadWebpPixelHeader(containerEnd);
                EncodedPrefixLength = end - _origin;
                _ = AddFrame(dimensions.Width, dimensions.Height, 1);
                return;
            }

            Seek(end);
        }

        if (_count == 0)
        {
            throw new InvalidDataException("WebP contains no supported image frame.");
        }
    }

    /// <summary>Bounds WebP scratch-image geometry using its compressed payload's fixed VP8 or VP8L header.</summary>
    private (int Width, int Height) ReadWebpPixelHeader(long parentEnd)
    {
        Span<byte> chunk = stackalloc byte[8];
        Span<byte> dimensions = stackalloc byte[10];
        Read(chunk);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
        var end = CheckedEnd((long)length + (length & 1));
        if (end > parentEnd)
        {
            throw new InvalidDataException("WebP image payload exceeds its frame.");
        }

        if (chunk[..4].SequenceEqual("ALPH"u8))
        {
            Seek(end);
            Read(chunk);
            length = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            end = CheckedEnd((long)length + (length & 1));
            if (end > parentEnd)
            {
                throw new InvalidDataException("WebP image payload exceeds its frame.");
            }
        }

        if (chunk[..4].SequenceEqual("VP8 "u8) && length >= 10)
        {
            Read(dimensions);
            if (dimensions[3] != 0x9d || dimensions[4] != 1 || dimensions[5] != 0x2a)
            {
                throw new InvalidDataException("Invalid WebP VP8 key-frame header.");
            }

            return (BinaryPrimitives.ReadUInt16LittleEndian(dimensions[6..]) & 0x3fff,
                BinaryPrimitives.ReadUInt16LittleEndian(dimensions[8..]) & 0x3fff);
        }

        if (chunk[..4].SequenceEqual("VP8L"u8) && length >= 5)
        {
            Read(dimensions[..5]);
            if (dimensions[0] != 0x2f)
            {
                throw new InvalidDataException("Invalid WebP lossless header.");
            }

            var bits = BinaryPrimitives.ReadUInt32LittleEndian(dimensions[1..]);
            return ((int)(bits & 0x3fff) + 1, (int)((bits >> 14) & 0x3fff) + 1);
        }

        throw new InvalidDataException("Unsupported WebP pixel payload.");
    }

    /// <summary>Preflights classic TIFF scalar page geometry and records the exact prefix termination field.</summary>
    private void ReadTiff()
    {
        Span<byte> header = stackalloc byte[8];
        Read(header);
        var littleEndian = header[0] == (byte)'I';
        if (UInt16(header[2..], littleEndian) != 42)
        {
            Unsupported("Only classic TIFF directories are admitted for indexed inspection; BigTIFF is not supported.");
            return;
        }

        var offset = UInt32(header[4..], littleEndian);
        HashSet<uint> visited = [];
        Span<byte> countBytes = stackalloc byte[2];
        Span<byte> entry = stackalloc byte[12];
        Span<byte> nextBytes = stackalloc byte[4];
        while (offset != 0)
        {
            if (!visited.Add(offset))
            {
                throw new InvalidDataException("TIFF directory chain contains a cycle.");
            }

            Seek(checked(_origin + offset));
            Read(countBytes);
            var entries = UInt16(countBytes, littleEndian);
            var nextPosition = CheckedEnd(entries * 12L);
            var width = 0;
            var height = 0;
            var hasWidth = false;
            var hasHeight = false;
            for (var i = 0; i < entries; i++)
            {
                Read(entry);
                var tag = UInt16(entry, littleEndian);
                if (tag is not (256 or 257))
                {
                    continue;
                }

                if (tag == 256 ? hasWidth : hasHeight)
                {
                    throw new InvalidDataException("TIFF contains duplicate dimension tags.");
                }

                if (tag == 256)
                {
                    hasWidth = true;
                }
                else
                {
                    hasHeight = true;
                }

                var type = UInt16(entry[2..], littleEndian);
                if (UInt32(entry[4..], littleEndian) != 1 || type is not (3 or 4))
                {
                    Unsupported("TIFF dimensions must be single inline SHORT or LONG values.");
                    return;
                }

                var value = type == 3 ? UInt16(entry[8..], littleEndian) : UInt32(entry[8..], littleEndian);
                if (value > int.MaxValue)
                {
                    Unsupported("TIFF dimensions exceed managed image limits.");
                    return;
                }

                if (tag == 256)
                {
                    width = (int)value;
                }
                else
                {
                    height = (int)value;
                }
            }

            Read(nextBytes);
            var next = UInt32(nextBytes, littleEndian);
            if (!AddFrame(width, height, checked((uint)_count + 1), nextPosition - _origin))
            {
                return;
            }

            offset = next;
        }

        if (_count == 0)
        {
            throw new InvalidDataException("TIFF contains no image directory.");
        }
    }

    /// <summary>Reads one unsigned 24-bit little-endian WebP scalar.</summary>
    private static int ReadUInt24(ReadOnlySpan<byte> bytes)
    {
        return bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
    }

    /// <summary>Reads a TIFF scalar using the container's declared byte order.</summary>
    private static ushort UInt16(ReadOnlySpan<byte> bytes, bool littleEndian)
    {
        return littleEndian
            ? BinaryPrimitives.ReadUInt16LittleEndian(bytes)
            : BinaryPrimitives.ReadUInt16BigEndian(bytes);
    }

    /// <summary>Reads a TIFF offset or LONG value using the container's declared byte order.</summary>
    private static uint UInt32(ReadOnlySpan<byte> bytes, bool littleEndian)
    {
        return littleEndian
            ? BinaryPrimitives.ReadUInt32LittleEndian(bytes)
            : BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }

    /// <summary>Reads fixed metadata with cancellation before and after the borrowed stream call.</summary>
    private void Read(Span<byte> bytes)
    {
        _token.ThrowIfCancellationRequested();
        _input.ReadExactly(bytes);
        _token.ThrowIfCancellationRequested();
    }

    /// <summary>Reads one required marker or size byte.</summary>
    private int ReadByte()
    {
        _token.ThrowIfCancellationRequested();
        var value = _input.ReadByte();
        _token.ThrowIfCancellationRequested();
        if (value < 0)
        {
            throw new EndOfStreamException("Image frame metadata is truncated.");
        }

        return value;
    }

    /// <summary>Computes a physical payload end without accepting truncated lengths or overflow.</summary>
    private long CheckedEnd(long length)
    {
        var end = checked(_input.Position + length);
        if (end > _input.Length)
        {
            throw new EndOfStreamException("Image frame metadata exceeds its source.");
        }

        return end;
    }

    /// <summary>Skips an encoded payload without materializing its bytes.</summary>
    private void Skip(long length)
    {
        Seek(CheckedEnd(length));
    }

    /// <summary>Positions the borrowed source inside its existing byte range.</summary>
    private void Seek(long position)
    {
        _token.ThrowIfCancellationRequested();
        if (position < _origin || position > _input.Length)
        {
            throw new EndOfStreamException("Invalid image frame offset.");
        }

        _input.Position = position;
        _token.ThrowIfCancellationRequested();
    }
}
