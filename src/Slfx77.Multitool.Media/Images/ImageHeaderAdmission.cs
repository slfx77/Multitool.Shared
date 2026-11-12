// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Supplies bounded neutral image admission facts before sample decoding or embedded-image retention.</summary>
/// <remarks>
///     Managed paths inspect signatures, headers and PNG framing without decoding pixels. Remaining raster
///     metadata uses the existing forced native identifier. Its workspace is additional to admitted scene
///     payload; source, cancellation and restoration failures never select a fallback codec.
/// </remarks>
internal static partial class ImageHeaderAdmission
{
    private static readonly uint[] CrcTable = CreateCrcTable();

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
                ~Crc(Crc(uint.MaxValue, header[12..16]), header[16..29]))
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
        if (ReadAtMost(source, header[..18], token) != 18 || !header[..2].SequenceEqual("BM"u8))
        {
            return null;
        }

        var size = BinaryPrimitives.ReadUInt32LittleEndian(header[14..]);
        if (size is not (40 or 52 or 56 or 108 or 124))
        {
            return null;
        }

        var remaining = (int)size - 4;
        if (ReadAtMost(source, header.Slice(18, remaining), token) != remaining)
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
        var count = ReadAtMost(source, header, token);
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
            if (format == "JPEG") return header;

            source.Position = origin;
            var png = ReadPng(source, false, token, allowAncillary: true)
                      ?? throw new InvalidDataException("The embedded PNG has malformed chunk framing or metadata.");
            if (png.LegacyFrameMetadataCount > 1) return png;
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
        var read = ReadAtMost(source, signature, token);
        source.Position = origin;
        if (read == 8 && signature.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return ReadPng(source, requireCompleteStaticPng, token);
        }

        if (requireCompleteStaticPng)
        {
            return null;
        }

        if (read >= 4 && signature[..4].SequenceEqual("qoif"u8)) return ReadQoi(source, token);
        if (read >= 2 && signature[0] == 0xff && signature[1] == 0xd8) return ReadJpeg(source, token);
        return null;
    }

    /// <summary>Reads the exact fourteen-byte QOI header, without requiring pixels or the trailing marker.</summary>
    private static ImageHeaderFacts? ReadQoi(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[14];
        if (ReadAtMost(source, header, token) != header.Length || header[12] is not (3 or 4) || header[13] > 1)
            return null;
        var width = BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(header[8..]);
        return width is > 0 and <= int.MaxValue && height is > 0 and <= int.MaxValue
            ? new ImageHeaderFacts((int)width, (int)height, "QOI", 0, true)
            : null;
    }

    /// <summary>Inspects clean ordinary PNG chunks with bounded CRC scratch and no pixel inflation.</summary>
    /// <param name="source">Borrowed PNG positioned at its signature.</param>
    /// <param name="requireComplete">Requires certified eight-bit static framing and every declared CRC for native decoding.</param>
    /// <param name="token">Cancels bounded chunk reads before native admission.</param>
    /// <param name="allowAncillary">Scans optional metadata and APNG controls for embedded-image admission.</param>
    /// <returns>Header facts, or null when framing is malformed or requires a different caller-specific path.</returns>
    private static ImageHeaderFacts? ReadPng(Stream source, bool requireComplete, CancellationToken token,
        bool allowAncillary = false)
    {
        source.Position += 8;
        Span<byte> header = stackalloc byte[8];
        Span<byte> payload = stackalloc byte[13];
        Span<byte> crcBytes = stackalloc byte[4];
        Span<byte> scratch = stackalloc byte[4096];
        Span<byte> animation = stackalloc byte[26];
        var width = 0;
        var height = 0;
        var indexed = false;
        var paletteAllowed = false;
        var palette = false;
        var first = true;
        var data = false;
        var ended = false;
        var metadata = 0;
        uint declaredFrames = 0;
        uint controls = 0;
        ulong nextSequence = 0;
        var rootControlled = false;
        var controlUsesIdat = false;
        var controlHasData = false;
        while (source.Position < source.Length)
        {
            if (ReadAtMost(source, header, token) != header.Length) return null;
            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = header[4..];
            // Retain the prior allocation-group behavior for unusually large chunk declarations.
            if (length > 128 * 1024 * 1024) return null;
            if ((long)length + 4 > source.Length - source.Position) return null;
            var critical = type.SequenceEqual("IHDR"u8) || type.SequenceEqual("IDAT"u8) || type.SequenceEqual("PLTE"u8);
            if (!(critical || type.SequenceEqual("IEND"u8) || type.SequenceEqual("pHYs"u8) ||
                  type.SequenceEqual("gAMA"u8) || type.SequenceEqual("sRGB"u8) ||
                  allowAncillary && (type[0] & 32) != 0)) return null;
            if (requireComplete && data && !type.SequenceEqual("IDAT"u8) && !type.SequenceEqual("IEND"u8))
            {
                return null;
            }

            if (first && !type.SequenceEqual("IHDR"u8)) return null;
            first = false;
            var crc = Crc(0xffffffff, type);
            if (type.SequenceEqual("IHDR"u8))
            {
                if (width != 0 || length != 13 || ReadAtMost(source, payload, token) != 13) return null;
                var w = BinaryPrimitives.ReadUInt32BigEndian(payload);
                var h = BinaryPrimitives.ReadUInt32BigEndian(payload[4..]);
                var depth = payload[8];
                if (requireComplete && depth != 8)
                {
                    return null;
                }

                var validDepth = payload[9] switch
                {
                    0 => depth is 1 or 2 or 4 or 8 or 16,
                    2 or 4 or 6 => depth is 8 or 16,
                    3 => depth is 1 or 2 or 4 or 8,
                    _ => false
                };
                if (w is 0 or > int.MaxValue || h is 0 or > int.MaxValue || !validDepth ||
                    payload[10] != 0 || payload[11] != 0 || payload[12] > 1) return null;
                width = (int)w;
                height = (int)h;
                indexed = payload[9] == 3;
                paletteAllowed = payload[9] is 2 or 3 or 6;
                crc = Crc(crc, payload);
            }
            else if (type.SequenceEqual("IDAT"u8) || type.SequenceEqual("PLTE"u8))
            {
                if (type.SequenceEqual("PLTE"u8) && (length is 0 or > 768 || length % 3 != 0)) return null;
                if (requireComplete && type.SequenceEqual("PLTE"u8) && (palette || !paletteAllowed))
                {
                    return null;
                }

                if (requireComplete && type.SequenceEqual("IDAT"u8) && indexed && !palette)
                {
                    return null;
                }

                if (type.SequenceEqual("PLTE"u8)) palette = true;
                else
                {
                    if (allowAncillary && controls > 0 && !controlUsesIdat) return null;
                    data = true;
                    if (rootControlled && length > 0) controlHasData = true;
                }

                long remaining = length;
                while (remaining > 0)
                {
                    var count = (int)Math.Min(scratch.Length, remaining);
                    if (ReadAtMost(source, scratch[..count], token) != count) return null;
                    crc = Crc(crc, scratch[..count]);
                    remaining -= count;
                }
            }
            else if (allowAncillary && !type.SequenceEqual("IEND"u8) && !type.SequenceEqual("pHYs"u8) &&
                     !type.SequenceEqual("gAMA"u8) && !type.SequenceEqual("sRGB"u8))
            {
                var prefixLength = type.SequenceEqual("fcTL"u8) ? 26 : type.SequenceEqual("acTL"u8) ? 8 :
                    type.SequenceEqual("fdAT"u8) ? 4 : 0;
                if (length < prefixLength || ReadAtMost(source, animation[..prefixLength], token) != prefixLength)
                    return null;
                if (type.SequenceEqual("acTL"u8))
                {
                    if (length != 8 || declaredFrames != 0 || data) return null;
                    declaredFrames = BinaryPrimitives.ReadUInt32BigEndian(animation);
                    if (declaredFrames == 0) return null;
                }
                else if (type.SequenceEqual("fcTL"u8))
                {
                    if (length != 26 || declaredFrames == 0 || controls >= declaredFrames ||
                        controls > 0 && !controlHasData ||
                        BinaryPrimitives.ReadUInt32BigEndian(animation) != nextSequence++) return null;
                    var frameWidth = BinaryPrimitives.ReadUInt32BigEndian(animation[4..]);
                    var frameHeight = BinaryPrimitives.ReadUInt32BigEndian(animation[8..]);
                    var x = BinaryPrimitives.ReadUInt32BigEndian(animation[12..]);
                    var y = BinaryPrimitives.ReadUInt32BigEndian(animation[16..]);
                    if (frameWidth == 0 || frameHeight == 0 || (long)x + frameWidth > width ||
                        (long)y + frameHeight > height || animation[24] > 2 || animation[25] > 1) return null;
                    controls++;
                    controlUsesIdat = !data;
                    if (controlUsesIdat)
                    {
                        if (controls != 1 || x != 0 || y != 0 || frameWidth != width || frameHeight != height)
                            return null;
                        rootControlled = true;
                    }

                    controlHasData = false;
                }
                else if (type.SequenceEqual("fdAT"u8))
                {
                    if (declaredFrames == 0 || !data || controls == 0 || controlUsesIdat ||
                        BinaryPrimitives.ReadUInt32BigEndian(animation) != nextSequence++) return null;
                    if (length > 4) controlHasData = true;
                }

                // Retain all optional metadata bytes in the original PNG. Native identification validates its
                // remaining metadata; this walk needs only fixed APNG headers, critical CRCs and exact extents.
                source.Position += length - prefixLength;
                token.ThrowIfCancellationRequested();
            }
            else
            {
                var expected = type.SequenceEqual("pHYs"u8) ? 9u :
                    type.SequenceEqual("gAMA"u8) ? 4u :
                    type.SequenceEqual("sRGB"u8) ? 1u : 0u;
                if (length != expected || ReadAtMost(source, payload[..(int)length], token) != length) return null;
                // Ancillary metadata is deliberately not decoded here. Recognize only ordinary values;
                // malformed and more specialized values retain the original metadata parser and failures.
                if ((type.SequenceEqual("pHYs"u8) && payload[8] > 1) ||
                    (type.SequenceEqual("gAMA"u8) && BinaryPrimitives.ReadUInt32BigEndian(payload) == 0) ||
                    (type.SequenceEqual("sRGB"u8) && payload[0] > 3)) return null;
                if (requireComplete)
                {
                    if (palette && (type.SequenceEqual("gAMA"u8) || type.SequenceEqual("sRGB"u8)))
                    {
                        return null;
                    }

                    var flag = 0;
                    if (type.SequenceEqual("pHYs"u8))
                    {
                        flag = 1;
                    }
                    else if (type.SequenceEqual("gAMA"u8))
                    {
                        flag = 2;
                    }
                    else if (type.SequenceEqual("sRGB"u8))
                    {
                        flag = 4;
                    }

                    if ((metadata & flag) != 0)
                    {
                        return null;
                    }

                    metadata |= flag;
                    crc = Crc(crc, payload[..(int)length]);
                }
            }

            if (ReadAtMost(source, crcBytes, token) != 4) return null;
            // Default identification ignores ancillary/IEND CRCs. Optional full-image replacement certifies them too.
            if ((critical || requireComplete) && BinaryPrimitives.ReadUInt32BigEndian(crcBytes) != ~crc)
            {
                return null;
            }

            if (type.SequenceEqual("IEND"u8))
            {
                ended = true;
                break;
            }
        }

        token.ThrowIfCancellationRequested();
        // Static identification historically accepts EOF after a valid IHDR. Animation requires a complete
        // frame-control/data sequence, including its excluded default image, without decoding any frame.
        if (declaredFrames > 0 && (!ended || !data || controls != declaredFrames || !controlHasData)) return null;
        var frameCount = declaredFrames == 0 ? 0 : rootControlled && controls == 1 ? 1 : 2;
        return width > 0 && (!indexed || palette) && (!requireComplete || (data && ended))
            ? new ImageHeaderFacts(width, height, "PNG", frameCount, true)
            : null;
    }

    /// <summary>Reads recognized JPEG markers up to SOS, keeping APP14-before-SOF color classification.</summary>
    private static ImageHeaderFacts? ReadJpeg(Stream source, CancellationToken token)
    {
        source.Position += 2;
        Span<byte> prefix = stackalloc byte[4];
        Span<byte> payload = stackalloc byte[32];
        var width = 0;
        var height = 0;
        var components = 0;
        while (source.Position < source.Length)
        {
            if (ReadAtMost(source, prefix, token) != 4 || prefix[0] != 0xff || prefix[1] == 0xff) return null;
            var length = BinaryPrimitives.ReadUInt16BigEndian(prefix[2..]);
            if (length < 2 || length - 2 > source.Length - source.Position) return null;
            var end = source.Position + length - 2;
            if (prefix[1] == 0xda)
                return width > 0 ? new ImageHeaderFacts(width, height, "JPEG", 0, components is 1 or 3) : null;
            if (prefix[1] is 0xc0 or 0xc1 or 0xc2)
            {
                if (width != 0 || length < 8 || length > payload.Length + 2 ||
                    ReadAtMost(source, payload[..(length - 2)], token) != length - 2) return null;
                components = payload[5];
                if (payload[0] != 8 || components is not (1 or 3 or 4) || length != 8 + components * 3) return null;
                height = BinaryPrimitives.ReadUInt16BigEndian(payload[1..]);
                width = BinaryPrimitives.ReadUInt16BigEndian(payload[3..]);
                if (width == 0 || height == 0) return null;
                for (var index = 0; index < components; index++)
                {
                    var sample = payload[7 + index * 3];
                    if (sample >> 4 is < 1 or > 4 || (sample & 15) is < 1 or > 4 ||
                        payload[8 + index * 3] > 3) return null;
                    for (var previous = 0; previous < index; previous++)
                        if (payload[6 + previous * 3] == payload[6 + index * 3])
                            return null;
                }
            }
            else if (prefix[1] == 0xe0)
            {
                if (length != 16 || ReadAtMost(source, payload[..14], token) != 14 ||
                    !payload[..5].SequenceEqual(new byte[] { 74, 70, 73, 70, 0 }) || payload[7] > 2 ||
                    payload[12] != 0 || payload[13] != 0) return null;
            }
            else if (prefix[1] == 0xee)
            {
                if (length != 14 || ReadAtMost(source, payload[..12], token) != 12 ||
                    !payload[..5].SequenceEqual("Adobe"u8) || payload[11] > 2) return null;
            }
            else if (prefix[1] == 0xdb)
            {
                while (source.Position < end)
                {
                    if (ReadAtMost(source, payload[..1], token) != 1) return null;
                    var precision = payload[0] >> 4;
                    if ((payload[0] & 15) > 3 || precision > 1) return null;
                    var bytes = 64 << precision;
                    if (bytes > end - source.Position) return null;
                    // Identify needs the complete table, but does not reject zero quantization entries.
                    while (bytes > 0)
                    {
                        var count = Math.Min(bytes, payload.Length);
                        if (ReadAtMost(source, payload[..count], token) != count) return null;
                        bytes -= count;
                    }
                }
            }
            else if (prefix[1] is 0xc4 or 0xdd)
            {
                // Pinned identify-only parsing skips Huffman and restart payloads without pixel validation.
            }
            else return null;

            source.Position = end;
            token.ThrowIfCancellationRequested();
        }

        return null;
    }

    /// <summary>Reads bounded metadata, preserving caller failures and checking cancellation on each physical read.</summary>
    private static int ReadAtMost(Stream source, Span<byte> destination, CancellationToken token)
    {
        var read = 0;
        while (read < destination.Length)
        {
            token.ThrowIfCancellationRequested();
            var count = source.Read(destination[read..]);
            token.ThrowIfCancellationRequested();
            if (count == 0) break;
            read += count;
        }

        return read;
    }

    /// <summary>Updates the PNG reflected CRC with constant storage over one bounded header segment.</summary>
    private static uint Crc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes) crc = (crc >> 8) ^ CrcTable[(crc ^ value) & 255];
        return crc;
    }

    /// <summary>Builds the fixed one-KiB PNG checksum table once, independently of source dimensions.</summary>
    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            var crc = index;
            for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
            table[index] = crc;
        }

        return table;
    }
}