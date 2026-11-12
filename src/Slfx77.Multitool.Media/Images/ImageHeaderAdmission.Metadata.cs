// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Reads source layout declarations at the existing image admission boundary, without sample decoding.</summary>
internal static partial class ImageHeaderAdmission
{
    /// <summary>Identifies the first image's stored layout; the enclosing operation owns cursor restoration.</summary>
    /// <param name="source">Borrowed relative readable, seekable image at position zero.</param>
    /// <param name="token">Cancels every physical read and metadata publication.</param>
    /// <returns>Source metadata without a pixel allocation or later-frame census.</returns>
    internal static ImageHeaderInfo ReadSourceHeader(Stream source, CancellationToken token)
    {
        var format = DetectFrameFormat(source, token, allowBigTiff: true);
        return format switch
        {
            "PNG" => ReadPngSourceHeader(source, token),
            "BMP" => ReadBitmapSourceHeader(source, token),
            "TGA" => ReadTargaSourceHeader(source, token),
            "QOI" => ReadQoiSourceHeader(source, token),
            "JPEG" => ReadJpegSourceHeader(source, token),
            "GIF" => ReadGifSourceHeader(source, token),
            "WEBP" => ReadWebpSourceHeader(source, token),
            "PBM" => ReadPortableSourceHeader(source, token),
            "TIFF" => ReadTiffSourceHeader(source, token),
            _ => throw new NotSupportedException("Source layout metadata is unavailable for " + format + ".")
        };
    }

    /// <summary>Retains PNG channel depth and pre-raster color-key/palette declarations, including unused keys.</summary>
    private static ImageHeaderInfo ReadPngSourceHeader(Stream source, CancellationToken token)
    {
        var facts = ReadFrame(source, "PNG", token);
        source.Position = 24;
        Span<byte> layout = stackalloc byte[2];
        ReadHeaderBytes(source, layout, token);
        var depth = layout[0];
        var color = layout[1];
        var channels = color switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };
        var transparency = color is 4 or 6 ? ImageHeaderTransparency.AlphaChannel : ImageHeaderTransparency.None;
        source.Position = 33;
        Span<byte> header = stackalloc byte[8];
        Span<byte> metadata = stackalloc byte[768];
        Span<byte> checksum = stackalloc byte[4];
        var paletteEntries = 0;
        var ignoredInlineTransparency = false;
        while (source.Position < source.Length)
        {
            ReadHeaderBytes(source, header, token);
            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = header[4..];
            // Pixels and later animation controls are irrelevant to this header contract. An IDAT header
            // may be the last available bytes in a caller's bounded metadata prefix.
            if (type.SequenceEqual("IDAT"u8) || type.SequenceEqual("IEND"u8)) break;
            if ((long)length + 4 > source.Length - source.Position)
                throw new InvalidDataException("The PNG metadata chunk is truncated.");
            if (type.SequenceEqual("PLTE"u8))
            {
                if (length is 0 or > 768 || length % 3 != 0)
                    throw new InvalidDataException("The PNG palette declaration is invalid.");
                var colors = metadata[..(int)length];
                ReadHeaderBytes(source, colors, token);
                ReadHeaderBytes(source, checksum, token);
                if (BinaryPrimitives.ReadUInt32BigEndian(checksum) != ~Crc(Crc(uint.MaxValue, type), colors))
                    throw new InvalidDataException("The PNG palette checksum is invalid.");
                paletteEntries = (int)length / 3;
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                if (color is 4 or 6)
                {
                    // Match samples-only decoding: inline alpha remains authoritative over a redundant
                    // legacy tRNS declaration. This header probe never qualifies metadata for republishing.
                    if (ignoredInlineTransparency || length > 256)
                        throw new InvalidDataException("The PNG transparency declaration is invalid.");
                    var ignored = metadata[..(int)length];
                    ReadHeaderBytes(source, ignored, token);
                    ReadHeaderBytes(source, checksum, token);
                    if (BinaryPrimitives.ReadUInt32BigEndian(checksum) != ~Crc(Crc(uint.MaxValue, type), ignored))
                        throw new InvalidDataException("The PNG transparency checksum is invalid.");
                    ignoredInlineTransparency = true;
                    continue;
                }
                if ((color == 0 && length != 2) || (color == 2 && length != 6) ||
                    (color == 3 && (length > 256 || length > paletteEntries)))
                    throw new InvalidDataException("The PNG transparency declaration is invalid.");
                var alpha = metadata[..(int)length];
                ReadHeaderBytes(source, alpha, token);
                ReadHeaderBytes(source, checksum, token);
                // The established PNG reader checks critical chunks only. tRNS is ancillary.
                if (color is 0 or 2) transparency = ImageHeaderTransparency.ColorKey;
                else
                {
                    foreach (var value in alpha)
                    {
                        if (value is > 0 and < 255) { transparency = ImageHeaderTransparency.AlphaChannel; break; }
                        if (value == 0) transparency = ImageHeaderTransparency.ColorKey;
                    }
                }
            }
            else
            {
                if ((type[0] & 32) == 0)
                    throw new InvalidDataException("The PNG contains an unexpected critical header chunk.");
                // Unrelated optional profiles/text are not retained or decoded by this source-layout probe.
                SkipHeaderBytes(source, (long)length + 4, token);
            }
        }
        return new ImageHeaderInfo("PNG", facts.Width, facts.Height, depth * channels, transparency);
    }

    /// <summary>Reads supported BMP DIB declarations without treating the enclosing tail as the BMP file size.</summary>
    private static ImageHeaderInfo ReadBitmapSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[138];
        ReadHeaderBytes(source, header[..18], token);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(header[14..]);
        if (size is not (12 or 16 or 40 or 52 or 56 or 64 or 108 or 124))
            throw new NotSupportedException("The BMP DIB metadata layout is unsupported.");
        ReadHeaderBytes(source, header.Slice(18, (int)size - 4), token);
        var core = size == 12;
        var width = core ? BinaryPrimitives.ReadUInt16LittleEndian(header[18..]) : BinaryPrimitives.ReadInt32LittleEndian(header[18..]);
        var height = core ? BinaryPrimitives.ReadUInt16LittleEndian(header[20..]) : BinaryPrimitives.ReadInt32LittleEndian(header[22..]);
        var planes = BinaryPrimitives.ReadUInt16LittleEndian(header[(core ? 22 : 26)..]);
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(header[(core ? 24 : 28)..]);
        var pixels = BinaryPrimitives.ReadUInt32LittleEndian(header[10..]);
        if (width <= 0 || height is 0 or int.MinValue || planes != 1 || bits is not (1 or 2 or 4 or 8 or 16 or 24 or 32) ||
            pixels < 14 + size || pixels > source.Length)
            throw new InvalidDataException("The BMP dimensions, depth or pixel offset are invalid.");
        // Identification reports the source bpp. Generic alpha metadata was not supplied for BMP;
        // masks and palette opacity remain pixel-decoder concerns, not an invented declared-alpha fact.
        return new ImageHeaderInfo("BMP", width, Math.Abs(height), bits, ImageHeaderTransparency.Unspecified);
    }

    /// <summary>Reads TGA's stored pixel depth and explicit alpha-bit declaration, independently of sample values.</summary>
    private static ImageHeaderInfo ReadTargaSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[18];
        ReadHeaderBytes(source, header, token);
        var width = BinaryPrimitives.ReadUInt16LittleEndian(header[12..]);
        var height = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
        var alpha = header[17] & 15;
        if (width == 0 || height == 0 || alpha is not (0 or 1 or 8))
            throw new InvalidDataException("The TGA dimensions or declared alpha depth are invalid.");
        return new ImageHeaderInfo("TGA", width, height, header[16],
            alpha == 0 ? ImageHeaderTransparency.None : ImageHeaderTransparency.AlphaChannel);
    }

    /// <summary>Reads QOI's fixed source channel count without loading its raster.</summary>
    private static ImageHeaderInfo ReadQoiSourceHeader(Stream source, CancellationToken token)
    {
        var facts = ReadQoi(source, token) ?? throw new InvalidDataException("The QOI source header is invalid.");
        source.Position = 12;
        Span<byte> channel = stackalloc byte[1];
        ReadHeaderBytes(source, channel, token);
        return new ImageHeaderInfo("QOI", facts.Width, facts.Height, channel[0] * 8, ImageHeaderTransparency.Unspecified);
    }

    /// <summary>Retains ordinary JPEG header admission and reads the source SOF depth independently of native pixels.</summary>
    private static ImageHeaderInfo ReadJpegSourceHeader(Stream source, CancellationToken token)
    {
        var facts = ReadJpeg(source, token);
        if (facts is null)
        {
            source.Position = 0;
            facts = NativeImageFrames.Identify(source, "JPEG", token);
        }
        source.Position = 2;
        Span<byte> header = stackalloc byte[2];
        Span<byte> frame = stackalloc byte[6];
        while (source.Position < source.Length)
        {
            ReadHeaderBytes(source, header[..1], token);
            if (header[0] != 0xff) throw new InvalidDataException("The JPEG marker prefix is invalid.");
            do { ReadHeaderBytes(source, header[1..], token); } while (header[1] == 0xff);
            var marker = header[1];
            if (marker is 0xd9 or 0xda) break;
            if (marker is 0x01 or >= 0xd0 and <= 0xd8) continue;
            ReadHeaderBytes(source, header, token);
            var length = BinaryPrimitives.ReadUInt16BigEndian(header);
            if (length < 2) throw new InvalidDataException("The JPEG marker extent is invalid.");
            if (marker is 0xc0 or 0xc1 or 0xc2)
            {
                if (length < 8) throw new InvalidDataException("The JPEG frame header is truncated.");
                ReadHeaderBytes(source, frame, token);
                var components = frame[5];
                if (frame[0] is not (8 or 12) || components is not (1 or 3 or 4) || length != 8 + 3 * components)
                    throw new NotSupportedException("The JPEG source sample layout is unsupported.");
                return new ImageHeaderInfo("JPEG", facts.Value.Width, facts.Value.Height, frame[0] * components,
                    ImageHeaderTransparency.Unspecified);
            }
            SkipHeaderBytes(source, length - 2, token);
        }
        throw new InvalidDataException("The JPEG source has no supported frame header.");
    }

    /// <summary>Reads the first TIFF directory with fixed scratch, retaining authored sample widths without raster reads.</summary>
    private static ImageHeaderInfo ReadTiffSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[16];
        ReadHeaderBytes(source, header[..8], token);
        var little = header[0] == (byte)'I';
        var version = HeaderUnsigned(header[2..], 2, little);
        var big = version == 43;
        var offsetBytes = big ? 8 : 4;
        var entryBytes = big ? 20 : 12;
        ulong directory;
        if (big)
        {
            if (HeaderUnsigned(header[4..], 2, little) != 8 || HeaderUnsigned(header[6..], 2, little) != 0)
                throw new InvalidDataException("The BigTIFF directory header is invalid.");
            ReadHeaderBytes(source, header[8..], token);
            directory = HeaderUnsigned(header[8..], 8, little);
        }
        else directory = HeaderUnsigned(header[4..], 4, little);
        if (directory == 0 || directory > (ulong)source.Length)
            throw new InvalidDataException("The TIFF has no readable first directory.");
        source.Position = (long)directory;
        ReadHeaderBytes(source, header[..(big ? 8 : 2)], token);
        var count = HeaderUnsigned(header, big ? 8 : 2, little);
        if (count > (ulong)((source.Length - source.Position) / entryBytes))
            throw new InvalidDataException("The TIFF first directory is truncated.");
        var width = 0;
        var height = 0;
        var bits = 0;
        var hasBits = false;
        Span<byte> entry = stackalloc byte[20];
        Span<byte> value = stackalloc byte[8];
        for (ulong index = 0; index < count; index++)
        {
            ReadHeaderBytes(source, entry[..entryBytes], token);
            var tag = HeaderUnsigned(entry, 2, little);
            if (tag is not (256 or 257 or 258)) continue;
            var type = HeaderUnsigned(entry[2..], 2, little);
            var valueBytes = type switch { 3 => 2, 4 => 4, 16 => 8, _ => 0 };
            var values = HeaderUnsigned(entry[4..], big ? 8 : 4, little);
            if (valueBytes == 0 || values == 0 || (tag != 258 && values != 1) || (tag == 258 && type != 3))
                throw new NotSupportedException("The TIFF source-layout field type is unsupported.");
            var next = source.Position;
            var inlineOffset = big ? 12 : 8;
            var inline = values <= (ulong)(offsetBytes / valueBytes);
            if (!inline)
            {
                var offset = HeaderUnsigned(entry[inlineOffset..], offsetBytes, little);
                if (offset > (ulong)source.Length || values > ((ulong)source.Length - offset) / (uint)valueBytes)
                    throw new InvalidDataException("The TIFF source-layout values exceed their source.");
                source.Position = (long)offset;
            }
            var total = 0;
            // The established TIFF identifier models at most four samples: other nonempty arrays
            // use their first entry. Preserve that reported fact without expanding source metadata.
            var reportedValues = tag == 258 && values > 4 ? 1UL : values;
            for (ulong sample = 0; sample < reportedValues; sample++)
            {
                token.ThrowIfCancellationRequested();
                ulong number;
                if (inline) number = HeaderUnsigned(entry[(inlineOffset + (int)sample * valueBytes)..], valueBytes, little);
                else
                {
                    ReadHeaderBytes(source, value[..valueBytes], token);
                    number = HeaderUnsigned(value, valueBytes, little);
                }
                if (tag == 258) total += (int)Math.Min(number, 32UL);
                else
                {
                    if (number == 0 || number > int.MaxValue)
                        throw new InvalidDataException("The TIFF source-layout value is invalid.");
                    total = (int)number;
                }
            }
            source.Position = next;
            if (tag == 256) width = total;
            else if (tag == 257) height = total;
            else { bits = total; hasBits = true; }
        }
        if (width <= 0 || height <= 0 || !hasBits)
            throw new InvalidDataException("The TIFF first directory lacks valid dimensions or sample depth.");
        return new ImageHeaderInfo("TIFF", width, height, bits, ImageHeaderTransparency.Unspecified);
    }

    /// <summary>Reads a fixed-width unsigned metadata value in the source's byte order.</summary>
    private static ulong HeaderUnsigned(ReadOnlySpan<byte> bytes, int length, bool little)
    {
        return length switch
        {
            2 => little ? BinaryPrimitives.ReadUInt16LittleEndian(bytes) : BinaryPrimitives.ReadUInt16BigEndian(bytes),
            4 => little ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : BinaryPrimitives.ReadUInt32BigEndian(bytes),
            8 => little ? BinaryPrimitives.ReadUInt64LittleEndian(bytes) : BinaryPrimitives.ReadUInt64BigEndian(bytes),
            _ => throw new ArgumentOutOfRangeException(nameof(length))
        };
    }

    /// <summary>Preserves GIF identification's logical-screen palette-index depth, not expanded RGB storage.</summary>
    private static ImageHeaderInfo ReadGifSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[13];
        ReadHeaderBytes(source, header, token);
        var width = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
        var height = BinaryPrimitives.ReadUInt16LittleEndian(header[8..]);
        if (width == 0 || height == 0) throw new InvalidDataException("The GIF logical canvas is invalid.");
        return new ImageHeaderInfo("GIF", width, height, (header[10] & 7) + 1, ImageHeaderTransparency.Unspecified);
    }

    /// <summary>Reads PBM-family numeric headers with constant scratch and the existing identifier's component-depth convention.</summary>
    private static ImageHeaderInfo ReadPortableSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> magic = stackalloc byte[2];
        ReadHeaderBytes(source, magic, token);
        if (magic[1] is < (byte)'1' or > (byte)'6')
            throw new NotSupportedException("The portable bitmap source metadata layout is unsupported.");
        var width = ReadPortableNumber(source, token);
        var height = ReadPortableNumber(source, token);
        var maximum = magic[1] is (byte)'1' or (byte)'4' ? 1 : ReadPortableNumber(source, token);
        if (width <= 0 || height <= 0 || maximum is <= 0 or > 65535)
            throw new InvalidDataException("The portable bitmap dimensions or sample range are invalid.");
        // Identification historically reports component depth, including 8 for 1-bit PBM and 8/16
        // for RGB PPM; multiplying this by three would silently change existing browser metadata.
        return new ImageHeaderInfo("PBM", width, height, maximum > 255 ? 16 : 8, ImageHeaderTransparency.Unspecified);
    }

    /// <summary>Reads one positive decimal token, skipping format-defined whitespace and comments without retaining text.</summary>
    private static int ReadPortableNumber(Stream source, CancellationToken token)
    {
        Span<byte> value = stackalloc byte[1];
        while (true)
        {
            ReadHeaderBytes(source, value, token);
            if (value[0] == '#')
            {
                do { ReadHeaderBytes(source, value, token); } while (value[0] is not (10 or 13));
            }
            else if (value[0] is not (9 or 10 or 11 or 12 or 13 or 32)) break;
        }
        var number = 0;
        while (value[0] is >= (byte)'0' and <= (byte)'9')
        {
            if (number > (int.MaxValue - (value[0] - '0')) / 10)
                throw new InvalidDataException("The portable bitmap header number overflows.");
            number = number * 10 + value[0] - '0';
            if (source.Position == source.Length) return number;
            ReadHeaderBytes(source, value, token);
        }
        if (value[0] is not (9 or 10 or 11 or 12 or 13 or 32))
            throw new InvalidDataException("The portable bitmap header token is invalid.");
        return number;
    }

    /// <summary>Reads WebP source headers without decoding VP8 payloads or traversing animation frames.</summary>
    private static ImageHeaderInfo ReadWebpSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[12];
        Span<byte> data = stackalloc byte[10];
        ReadHeaderBytes(source, header, token);
        var declared = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        if (declared < 4) throw new InvalidDataException("The WebP RIFF header is invalid.");
        var end = (long)declared + 8;
        var canvasWidth = 0;
        var canvasHeight = 0;
        var alpha = false;
        while (source.Position < end)
        {
            ReadHeaderBytes(source, header[..8], token);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
            var type = header[..4];
            var payload = source.Position;
            var padded = (long)length + (length & 1);
            if (padded > end - payload) throw new InvalidDataException("The WebP chunk exceeds its RIFF container.");
            if (type.SequenceEqual("VP8X"u8))
            {
                if (length != 10) throw new InvalidDataException("The WebP extended header is invalid.");
                ReadHeaderBytes(source, data, token);
                if ((data[0] & 0xc0) != 0)
                    throw new InvalidDataException("The WebP extended header has reserved flags.");
                canvasWidth = 1 + data[4] + (data[5] << 8) + (data[6] << 16);
                canvasHeight = 1 + data[7] + (data[8] << 8) + (data[9] << 16);
                alpha = (data[0] & 16) != 0;
            }
            else if (type.SequenceEqual("ANIM"u8))
            {
                if (length != 6 || canvasWidth == 0 || canvasHeight == 0)
                    throw new InvalidDataException("The WebP animation header is invalid.");
                ReadHeaderBytes(source, data[..6], token);
                // The existing animation identifier receives no per-frame bpp. Preserve that unspecified
                // value rather than substituting an inferred 32-bit working pixel representation.
                return new ImageHeaderInfo("WEBP", canvasWidth, canvasHeight, 0, ImageHeaderTransparency.Unspecified);
            }
            else if (type.SequenceEqual("VP8 "u8))
            {
                if (length < 10) throw new InvalidDataException("The VP8 source header is truncated.");
                ReadHeaderBytes(source, data, token);
                var frameTag = data[0] | (data[1] << 8) | (data[2] << 16);
                if ((frameTag & 1) != 0 || ((frameTag >> 1) & 7) > 3 || (frameTag & 16) == 0 ||
                    (uint)(frameTag >> 5) > length - 10)
                    throw new InvalidDataException("The VP8 key-frame declaration is invalid.");
                if (!data[3..6].SequenceEqual(new byte[] { 0x9d, 0x01, 0x2a }))
                    throw new InvalidDataException("The VP8 key-frame signature is invalid.");
                var width = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]) & 0x3fff;
                var height = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]) & 0x3fff;
                if (width == 0 || height == 0) throw new InvalidDataException("The VP8 dimensions are invalid.");
                return new ImageHeaderInfo("WEBP", width, height, alpha ? 32 : 24, ImageHeaderTransparency.Unspecified);
            }
            else if (type.SequenceEqual("VP8L"u8))
            {
                if (length < 5) throw new InvalidDataException("The lossless WebP source header is truncated.");
                ReadHeaderBytes(source, data[..5], token);
                if (data[0] != 0x2f || (data[4] & 0xe0) != 0)
                    throw new InvalidDataException("The lossless WebP source header is invalid.");
                var packed = BinaryPrimitives.ReadUInt32LittleEndian(data[1..]);
                var width = (int)(packed & 0x3fff) + 1;
                var height = (int)((packed >> 14) & 0x3fff) + 1;
                // VP8L identification always reports 32, even when its alpha-use hint is clear.
                return new ImageHeaderInfo("WEBP", width, height, 32, ImageHeaderTransparency.Unspecified);
            }
            else SkipHeaderBytes(source, padded, token);
        }
        throw new InvalidDataException("The WebP contains no recognized first-image header.");
    }

    /// <summary>Reads one exact bounded header field with physical-read cancellation.</summary>
    private static void ReadHeaderBytes(Stream source, Span<byte> bytes, CancellationToken token)
    {
        if (ReadAtMost(source, bytes, token) != bytes.Length)
            throw new EndOfStreamException("The image source header is truncated.");
    }

    /// <summary>Skips an existing metadata extent without copying it, never seeking beyond borrowed input.</summary>
    private static void SkipHeaderBytes(Stream source, long count, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count < 0 || count > source.Length - source.Position)
            throw new EndOfStreamException("The image metadata extent is truncated.");
        source.Position += count;
        token.ThrowIfCancellationRequested();
    }
}
