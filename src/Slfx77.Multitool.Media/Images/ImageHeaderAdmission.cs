// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Supplies bounded neutral image admission facts before sample decoding or embedded-image retention.</summary>
/// <remarks>
///     Managed paths inspect signatures, headers and PNG framing without decoding pixels. Remaining raster
///     metadata uses the existing forced native identifier. Its workspace is additional to admitted scene
///     payload; source, cancellation and restoration failures never select a fallback codec.
/// </remarks>
internal static class ImageHeaderAdmission
{
    /// <summary>Reads neutral first-frame facts for sample decoding without invoking the compatibility identifier.</summary>
    /// <param name="source">Borrowed relative input; the outer operation restores its original cursor.</param>
    /// <param name="token">Cancels every header read and result publication.</param>
    /// <param name="forcedFormat">An optional exact caller-selected raster format.</param>
    /// <returns>The admitted first canvas; no complete-animation census is implied.</returns>
    internal static ImageHeaderFacts ReadFrame(Stream source, string? forcedFormat, CancellationToken token)
    {
        var origin = source.Position;
        var name = DetectFrameFormat(source, token);
        if (forcedFormat is not null && name != forcedFormat)
        {
            throw new InvalidDataException("The image does not match the explicitly selected " + forcedFormat +
                                           " format.");
        }

        source.Position = origin;
        if (name == "PNG")
        {
            Span<byte> header = stackalloc byte[33];
            source.ReadExactly(header);
            token.ThrowIfCancellationRequested();
            if (BinaryPrimitives.ReadUInt32BigEndian(header[8..]) != 13 ||
                !header[12..16].SequenceEqual("IHDR"u8) ||
                BinaryPrimitives.ReadUInt32BigEndian(header[29..]) !=
                ~PngHeaderReader.Crc(PngHeaderReader.Crc(uint.MaxValue, header[12..16]), header[16..29]))
            {
                throw new InvalidDataException("PNG has an invalid image header.");
            }

            var width = BinaryPrimitives.ReadUInt32BigEndian(header[16..]);
            var height = BinaryPrimitives.ReadUInt32BigEndian(header[20..]);
            var validDepth = header[25] switch
            {
                0 => header[24] is 1 or 2 or 4 or 8 or 16,
                2 or 4 or 6 => header[24] is 8 or 16,
                3 => header[24] is 1 or 2 or 4 or 8,
                _ => false
            };
            if (width is 0 or > int.MaxValue || height is 0 or > int.MaxValue || !validDepth ||
                header[26] != 0 || header[27] != 0 || header[28] > 1)
            {
                throw new InvalidDataException("PNG has invalid dimensions or sample layout.");
            }

            return new ImageHeaderFacts((int)width, (int)height, name, 0, true);
        }

        if (name == "BMP")
        {
            var bitmap = TryReadBitmapFrame(source, token);
            if (bitmap is { } bitmapFacts)
            {
                return bitmapFacts;
            }

            source.Position = origin;
        }

        var independent = TryRead(source, token);
        if (independent is { } facts)
        {
            return facts;
        }

        source.Position = origin;
        if (name == "GIF")
        {
            Span<byte> header = stackalloc byte[13];
            source.ReadExactly(header);
            token.ThrowIfCancellationRequested();
            return new ImageHeaderFacts(BinaryPrimitives.ReadUInt16LittleEndian(header[6..]),
                BinaryPrimitives.ReadUInt16LittleEndian(header[8..]), name, 0, true);
        }

        if (name == "QOI")
        {
            Span<byte> header = stackalloc byte[14];
            source.ReadExactly(header);
            token.ThrowIfCancellationRequested();
            if (header[12] is not (3 or 4) || header[13] > 1)
            {
                throw new InvalidDataException("QOI has an invalid sample layout.");
            }

            // Keep the existing dimension admission's signed overflow refusal without decoding any pixels.
            return new ImageHeaderFacts(unchecked((int)BinaryPrimitives.ReadUInt32BigEndian(header[4..])),
                unchecked((int)BinaryPrimitives.ReadUInt32BigEndian(header[8..])), name, 0, true);
        }

        return NativeImageFrames.Identify(source, name, token);
    }

    /// <summary>Reads ordinary uncompressed Windows BMP dimensions without validating or copying the encoded tail.</summary>
    /// <param name="source">Borrowed input positioned at the bitmap file header.</param>
    /// <param name="token">Cancels each bounded header read before facts are returned.</param>
    /// <returns>Header-only facts, or null when native identification must handle another DIB layout.</returns>
    private static ImageHeaderFacts? TryReadBitmapFrame(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[138];
        if (ImageHeaderStream.ReadAtMost(source, header[..18], token) != 18 || !header[..2].SequenceEqual("BM"u8))
        {
            return null;
        }

        var size = BinaryPrimitives.ReadUInt32LittleEndian(header[14..]);
        if (size is not (40 or 52 or 56 or 108 or 124))
        {
            return null;
        }

        var remaining = (int)size - 4;
        if (ImageHeaderStream.ReadAtMost(source, header.Slice(18, remaining), token) != remaining)
        {
            return null;
        }

        var width = BinaryPrimitives.ReadInt32LittleEndian(header[18..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(header[22..]);
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(header[28..]);
        if (width <= 0 || height is 0 or int.MinValue ||
            BinaryPrimitives.ReadUInt16LittleEndian(header[26..]) != 1 ||
            bits is not (1 or 4 or 8 or 16 or 24 or 32) ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[30..]) != 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[10..]) < 14 + size)
        {
            return null;
        }

        // Inspection reports declared dimensions only. The file-size field does not describe a borrowed
        // source's enclosing extent; raster completeness and metadata still belong to actual decoding.
        return new ImageHeaderFacts(width, Math.Abs(height), "BMP", 0, true);
    }

    /// <summary>Recognizes the existing ordinary raster set from fixed signatures, without native delegate discovery.</summary>
    /// <param name="source">The borrowed stream at its first image byte.</param>
    /// <param name="token">Cancels bounded signature reads.</param>
    /// <param name="allowBigTiff">Enables BigTIFF for complete normalization without changing indexed-frame admission.</param>
    /// <returns>A neutral format name accepted by the in-process raster decoder.</returns>
    /// <exception cref="InvalidDataException">No supported ordinary image signature is present.</exception>
    internal static string DetectFrameFormat(Stream source, CancellationToken token, bool allowBigTiff = false)
    {
        var origin = source.Position;
        Span<byte> header = stackalloc byte[18];
        var count = ImageHeaderStream.ReadAtMost(source, header, token);
        source.Position = origin;
        return DetectFrameFormat(header[..count], allowBigTiff)
               ?? throw new InvalidDataException("The input is not a recognized ordinary raster image.");
    }

    /// <summary>Recognizes ordinary raster signatures without requiring dimension metadata or a source stream.</summary>
    /// <param name="header">Available leading bytes; only the existing fixed signatures are inspected.</param>
    /// <param name="allowBigTiff">Whether the caller already supports BigTIFF metadata.</param>
    /// <returns>The neutral recognized format, or null when more bytes or a different decoder are required.</returns>
    internal static string? DetectFrameFormat(ReadOnlySpan<byte> header, bool allowBigTiff)
    {
        if (header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return "PNG";
        }

        if (header.Length >= 6 && (header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8)))
        {
            return "GIF";
        }

        if (header.Length >= 2 && header[0] == 0xff && header[1] == 0xd8)
        {
            return "JPEG";
        }

        if (header.Length >= 2 && header[..2].SequenceEqual("BM"u8))
        {
            return "BMP";
        }

        if (header.Length >= 4 && (header[..4].SequenceEqual(new byte[] { 73, 73, 42, 0 }) ||
                                   header[..4].SequenceEqual(new byte[] { 77, 77, 0, 42 })))
        {
            return "TIFF";
        }

        // Full normalization already decodes BigTIFF with the native TIFF codec. The directory widths,
        // offsets and complete frame set remain that codec's responsibility; indexed admission stays unchanged.
        if (allowBigTiff && header.Length >= 4 && (header[..4].SequenceEqual(new byte[] { 73, 73, 43, 0 }) ||
                                                   header[..4].SequenceEqual(new byte[] { 77, 77, 0, 43 })))
        {
            return "TIFF";
        }

        if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
        {
            return "WEBP";
        }

        if (header.Length >= 4 && header[..4].SequenceEqual("qoif"u8))
        {
            return "QOI";
        }

        if (header.Length >= 3 && header[0] == 'P' && header[1] is >= (byte)'1' and <= (byte)'7' &&
            header[2] is 9 or 10 or 13 or 32)
        {
            return "PBM";
        }

        if (header.Length >= 18 && header[1] <= 1 && header[2] is 1 or 2 or 3 or 9 or 10 or 11 &&
            header[16] is 8 or 16 or 24 or 32)
        {
            return "TGA";
        }

        return null;
    }

    /// <summary>Admits embedded PNG/JPEG headers and counts PNG images without decoding raster samples.</summary>
    /// <param name="source">Borrowed readable, seekable input at its first image byte; its cursor is restored.</param>
    /// <param name="token">Cancels bounded source reads, native identification and publication.</param>
    /// <param name="admit">Charges dimensions and scene ownership before native PNG metadata identification.</param>
    /// <returns>Dimensions and a PNG image count capped at two for the caller's animated-image refusal.</returns>
    /// <remarks>
    ///     Ordinary JPEG dimensions are managed. Uncommon JPEG headers retain the existing forced first-frame
    ///     native Ping before dimensions are known. Neither path adds a raster decode or claims a total bound
    ///     on native metadata/workspace. PNG retains the established critical-only CRC policy.
    /// </remarks>
    internal static ImageHeaderFacts Read(Stream source, CancellationToken token,
        Action<ImageHeaderFacts>? admit = null)
    {
        var origin = source.Position;
        try
        {
            var independent = TryRead(source, token);
            if (independent is { Format: "PNG" or "JPEG" } facts)
            {
                admit?.Invoke(facts);
                token.ThrowIfCancellationRequested();
                return facts;
            }

            source.Position = origin;
            var format = DetectFrameFormat(source, token);
            if (format is not ("PNG" or "JPEG"))
            {
                throw new InvalidDataException("Embedded images require PNG or JPEG admission.");
            }

            var header = ReadFrame(source, format, token);
            admit?.Invoke(header);
            token.ThrowIfCancellationRequested();
            if (format == "JPEG")
            {
                return header;
            }

            source.Position = origin;
            var png = PngHeaderReader.ReadPng(source, false, token, true)
                      ?? throw new InvalidDataException("The embedded PNG has malformed chunk framing or metadata.");
            if (png.LegacyFrameMetadataCount > 1)
            {
                return png;
            }

            source.Position = origin;
            var identified = NativeImageFrames.Identify(source, "PNG", token);
            if (identified.Width != png.Width || identified.Height != png.Height)
            {
                throw new InvalidDataException("PNG metadata identification changed its admitted dimensions.");
            }

            token.ThrowIfCancellationRequested();
            return png;
        }
        finally
        {
            source.Position = origin;
        }
    }

    /// <summary>Recognizes independently supported headers; null leaves metadata validation to the caller.</summary>
    /// <param name="source">Borrowed input at its first image byte; the enclosing caller owns cursor restoration.</param>
    /// <param name="token">Cancels every bounded physical read and result publication.</param>
    /// <returns>Independent facts, or null for a layout requiring compatibility identification.</returns>
    internal static ImageHeaderFacts? TryRead(Stream source, CancellationToken token)
    {
        return TryRead(source, false, token);
    }

    /// <summary>Optionally certifies complete static PNG structure for callers replacing a full-image decode.</summary>
    /// <param name="source">Borrowed input at its first image byte; the enclosing caller owns cursor restoration.</param>
    /// <param name="requireCompleteStaticPng">
    ///     Admits only complete eight-bit static PNGs with checked chunk CRCs and ordinary metadata before pixel data;
    ///     other layouts retain the complete-image compatibility decoder.
    /// </param>
    /// <param name="token">Cancels every bounded physical read and result publication.</param>
    /// <returns>Independent facts, or null for a layout requiring compatibility identification.</returns>
    internal static ImageHeaderFacts? TryRead(Stream source, bool requireCompleteStaticPng, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var origin = source.Position;
        Span<byte> signature = stackalloc byte[8];
        var read = ImageHeaderStream.ReadAtMost(source, signature, token);
        source.Position = origin;
        if (read == 8 && signature.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return PngHeaderReader.ReadPng(source, requireCompleteStaticPng, token);
        }

        if (requireCompleteStaticPng)
        {
            return null;
        }

        if (read >= 4 && signature[..4].SequenceEqual("qoif"u8))
        {
            return ReadQoi(source, token);
        }

        if (read >= 2 && signature[0] == 0xff && signature[1] == 0xd8)
        {
            return JpegHeaderReader.ReadJpeg(source, token);
        }

        return null;
    }

    /// <summary>Reads the exact fourteen-byte QOI header, without requiring pixels or the trailing marker.</summary>
    internal static ImageHeaderFacts? ReadQoi(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[14];
        if (ImageHeaderStream.ReadAtMost(source, header, token) != header.Length || header[12] is not (3 or 4) || header[13] > 1)
        {
            return null;
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(header[8..]);
        return width is > 0 and <= int.MaxValue && height is > 0 and <= int.MaxValue
            ? new ImageHeaderFacts((int)width, (int)height, "QOI", 0, true)
            : null;
    }

    /// <summary>Identifies the first image's stored layout; the enclosing operation owns cursor restoration.</summary>
    /// <param name="source">Borrowed relative readable, seekable image at position zero.</param>
    /// <param name="token">Cancels every physical read and metadata publication.</param>
    /// <returns>Source metadata without a pixel allocation or later-frame census.</returns>
    internal static ImageHeaderInfo ReadSourceHeader(Stream source, CancellationToken token)
    {
        return ImageSourceHeaderReader.ReadSourceHeader(source, token);
    }
}
