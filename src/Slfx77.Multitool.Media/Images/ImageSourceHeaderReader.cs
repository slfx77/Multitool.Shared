// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Reads first-image source layout declarations without sample decoding or later-frame census.</summary>
internal static class ImageSourceHeaderReader
{
    /// <summary>Identifies the first image's stored layout; the enclosing operation owns cursor restoration.</summary>
    /// <param name="source">Borrowed relative readable, seekable image at position zero.</param>
    /// <param name="token">Cancels every physical read and metadata publication.</param>
    /// <returns>Source metadata without a pixel allocation or later-frame census.</returns>
    internal static ImageHeaderInfo ReadSourceHeader(Stream source, CancellationToken token)
    {
        var format = ImageHeaderAdmission.DetectFrameFormat(source, token, true);
        return format switch
        {
            "PNG" => PngHeaderReader.ReadPngSourceHeader(source, token),
            "BMP" => ReadBitmapSourceHeader(source, token),
            "TGA" => ReadTargaSourceHeader(source, token),
            "QOI" => ReadQoiSourceHeader(source, token),
            "JPEG" => JpegHeaderReader.ReadJpegSourceHeader(source, token),
            "GIF" => ReadGifSourceHeader(source, token),
            "WEBP" => ReadWebpSourceHeader(source, token),
            "PBM" => ReadPortableSourceHeader(source, token),
            "TIFF" => TiffHeaderReader.ReadTiffSourceHeader(source, token),
            _ => throw new NotSupportedException("Source layout metadata is unavailable for " + format + ".")
        };
    }

    /// <summary>Reads supported BMP DIB declarations without treating the enclosing tail as the BMP file size.</summary>
    private static ImageHeaderInfo ReadBitmapSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[138];
        ImageHeaderStream.ReadHeaderBytes(source, header[..18], token);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(header[14..]);
        if (size is not (12 or 16 or 40 or 52 or 56 or 64 or 108 or 124))
        {
            throw new NotSupportedException("The BMP DIB metadata layout is unsupported.");
        }

        ImageHeaderStream.ReadHeaderBytes(source, header.Slice(18, (int)size - 4), token);
        var core = size == 12;
        var width = core
            ? BinaryPrimitives.ReadUInt16LittleEndian(header[18..])
            : BinaryPrimitives.ReadInt32LittleEndian(header[18..]);
        var height = core
            ? BinaryPrimitives.ReadUInt16LittleEndian(header[20..])
            : BinaryPrimitives.ReadInt32LittleEndian(header[22..]);
        var planes = BinaryPrimitives.ReadUInt16LittleEndian(header[(core ? 22 : 26)..]);
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(header[(core ? 24 : 28)..]);
        var pixels = BinaryPrimitives.ReadUInt32LittleEndian(header[10..]);
        if (width <= 0 || height is 0 or int.MinValue || planes != 1 ||
            bits is not (1 or 2 or 4 or 8 or 16 or 24 or 32) ||
            pixels < 14 + size || pixels > source.Length)
        {
            throw new InvalidDataException("The BMP dimensions, depth or pixel offset are invalid.");
        }

        // Identification reports the source bpp. Generic alpha metadata was not supplied for BMP;
        // masks and palette opacity remain pixel-decoder concerns, not an invented declared-alpha fact.
        return new ImageHeaderInfo("BMP", width, Math.Abs(height), bits, ImageHeaderTransparency.Unspecified);
    }

    /// <summary>Reads TGA's stored pixel depth and explicit alpha-bit declaration, independently of sample values.</summary>
    private static ImageHeaderInfo ReadTargaSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[18];
        ImageHeaderStream.ReadHeaderBytes(source, header, token);
        var width = BinaryPrimitives.ReadUInt16LittleEndian(header[12..]);
        var height = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
        var alpha = header[17] & 15;
        if (width == 0 || height == 0 || alpha is not (0 or 1 or 8))
        {
            throw new InvalidDataException("The TGA dimensions or declared alpha depth are invalid.");
        }

        return new ImageHeaderInfo("TGA", width, height, header[16],
            alpha == 0 ? ImageHeaderTransparency.None : ImageHeaderTransparency.AlphaChannel);
    }

    /// <summary>Reads QOI's fixed source channel count without loading its raster.</summary>
    private static ImageHeaderInfo ReadQoiSourceHeader(Stream source, CancellationToken token)
    {
        var facts = ImageHeaderAdmission.ReadQoi(source, token) ?? throw new InvalidDataException("The QOI source header is invalid.");
        source.Position = 12;
        Span<byte> channel = stackalloc byte[1];
        ImageHeaderStream.ReadHeaderBytes(source, channel, token);
        return new ImageHeaderInfo("QOI", facts.Width, facts.Height, channel[0] * 8,
            ImageHeaderTransparency.Unspecified);
    }

    /// <summary>Preserves GIF identification's logical-screen palette-index depth, not expanded RGB storage.</summary>
    private static ImageHeaderInfo ReadGifSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[13];
        ImageHeaderStream.ReadHeaderBytes(source, header, token);
        var width = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
        var height = BinaryPrimitives.ReadUInt16LittleEndian(header[8..]);
        if (width == 0 || height == 0)
        {
            throw new InvalidDataException("The GIF logical canvas is invalid.");
        }

        return new ImageHeaderInfo("GIF", width, height, (header[10] & 7) + 1, ImageHeaderTransparency.Unspecified);
    }

    /// <summary>
    ///     Reads PBM-family numeric headers with constant scratch and the existing identifier's component-depth
    ///     convention.
    /// </summary>
    private static ImageHeaderInfo ReadPortableSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> magic = stackalloc byte[2];
        ImageHeaderStream.ReadHeaderBytes(source, magic, token);
        if (magic[1] is < (byte)'1' or > (byte)'6')
        {
            throw new NotSupportedException("The portable bitmap source metadata layout is unsupported.");
        }

        var width = ReadPortableNumber(source, token);
        var height = ReadPortableNumber(source, token);
        var maximum = magic[1] is (byte)'1' or (byte)'4' ? 1 : ReadPortableNumber(source, token);
        if (width <= 0 || height <= 0 || maximum is <= 0 or > 65535)
        {
            throw new InvalidDataException("The portable bitmap dimensions or sample range are invalid.");
        }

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
            ImageHeaderStream.ReadHeaderBytes(source, value, token);
            if (value[0] == '#')
            {
                do
                {
                    ImageHeaderStream.ReadHeaderBytes(source, value, token);
                } while (value[0] is not (10 or 13));
            }
            else if (value[0] is not (9 or 10 or 11 or 12 or 13 or 32))
            {
                break;
            }
        }

        var number = 0;
        while (value[0] is >= (byte)'0' and <= (byte)'9')
        {
            if (number > (int.MaxValue - (value[0] - '0')) / 10)
            {
                throw new InvalidDataException("The portable bitmap header number overflows.");
            }

            number = number * 10 + value[0] - '0';
            if (source.Position == source.Length)
            {
                return number;
            }

            ImageHeaderStream.ReadHeaderBytes(source, value, token);
        }

        if (value[0] is not (9 or 10 or 11 or 12 or 13 or 32))
        {
            throw new InvalidDataException("The portable bitmap header token is invalid.");
        }

        return number;
    }

    /// <summary>Reads WebP source headers without decoding VP8 payloads or traversing animation frames.</summary>
    private static ImageHeaderInfo ReadWebpSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[12];
        Span<byte> data = stackalloc byte[10];
        ImageHeaderStream.ReadHeaderBytes(source, header, token);
        var declared = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        if (declared < 4)
        {
            throw new InvalidDataException("The WebP RIFF header is invalid.");
        }

        var end = (long)declared + 8;
        var canvasWidth = 0;
        var canvasHeight = 0;
        var alpha = false;
        while (source.Position < end)
        {
            ImageHeaderStream.ReadHeaderBytes(source, header[..8], token);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
            var type = header[..4];
            var payload = source.Position;
            var padded = (long)length + (length & 1);
            if (padded > end - payload)
            {
                throw new InvalidDataException("The WebP chunk exceeds its RIFF container.");
            }

            if (type.SequenceEqual("VP8X"u8))
            {
                if (length != 10)
                {
                    throw new InvalidDataException("The WebP extended header is invalid.");
                }

                ImageHeaderStream.ReadHeaderBytes(source, data, token);
                if ((data[0] & 0xc0) != 0)
                {
                    throw new InvalidDataException("The WebP extended header has reserved flags.");
                }

                canvasWidth = 1 + data[4] + (data[5] << 8) + (data[6] << 16);
                canvasHeight = 1 + data[7] + (data[8] << 8) + (data[9] << 16);
                alpha = (data[0] & 16) != 0;
            }
            else if (type.SequenceEqual("ANIM"u8))
            {
                if (length != 6 || canvasWidth == 0 || canvasHeight == 0)
                {
                    throw new InvalidDataException("The WebP animation header is invalid.");
                }

                ImageHeaderStream.ReadHeaderBytes(source, data[..6], token);
                // The existing animation identifier receives no per-frame bpp. Preserve that unspecified
                // value rather than substituting an inferred 32-bit working pixel representation.
                return new ImageHeaderInfo("WEBP", canvasWidth, canvasHeight, 0, ImageHeaderTransparency.Unspecified);
            }
            else if (type.SequenceEqual("VP8 "u8))
            {
                if (length < 10)
                {
                    throw new InvalidDataException("The VP8 source header is truncated.");
                }

                ImageHeaderStream.ReadHeaderBytes(source, data, token);
                var frameTag = data[0] | (data[1] << 8) | (data[2] << 16);
                if ((frameTag & 1) != 0 || ((frameTag >> 1) & 7) > 3 || (frameTag & 16) == 0 ||
                    (uint)(frameTag >> 5) > length - 10)
                {
                    throw new InvalidDataException("The VP8 key-frame declaration is invalid.");
                }

                if (!data[3..6].SequenceEqual(new byte[] { 0x9d, 0x01, 0x2a }))
                {
                    throw new InvalidDataException("The VP8 key-frame signature is invalid.");
                }

                var width = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]) & 0x3fff;
                var height = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]) & 0x3fff;
                if (width == 0 || height == 0)
                {
                    throw new InvalidDataException("The VP8 dimensions are invalid.");
                }

                return new ImageHeaderInfo("WEBP", width, height, alpha ? 32 : 24, ImageHeaderTransparency.Unspecified);
            }
            else if (type.SequenceEqual("VP8L"u8))
            {
                if (length < 5)
                {
                    throw new InvalidDataException("The lossless WebP source header is truncated.");
                }

                ImageHeaderStream.ReadHeaderBytes(source, data[..5], token);
                if (data[0] != 0x2f || (data[4] & 0xe0) != 0)
                {
                    throw new InvalidDataException("The lossless WebP source header is invalid.");
                }

                var packed = BinaryPrimitives.ReadUInt32LittleEndian(data[1..]);
                var width = (int)(packed & 0x3fff) + 1;
                var height = (int)((packed >> 14) & 0x3fff) + 1;
                // VP8L identification always reports 32, even when its alpha-use hint is clear.
                return new ImageHeaderInfo("WEBP", width, height, 32, ImageHeaderTransparency.Unspecified);
            }
            else
            {
                ImageHeaderStream.SkipHeaderBytes(source, padded, token);
            }
        }

        throw new InvalidDataException("The WebP contains no recognized first-image header.");
    }
}
