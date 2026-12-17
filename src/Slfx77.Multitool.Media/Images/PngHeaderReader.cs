// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Admits PNG framing, dimensions and source layout with bounded CRC and metadata scratch.</summary>
internal static class PngHeaderReader
{
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <summary>Inspects clean ordinary PNG chunks with bounded CRC scratch and no pixel inflation.</summary>
    /// <param name="source">Borrowed PNG positioned at its signature.</param>
    /// <param name="requireComplete">Requires certified eight-bit static framing and every declared CRC for native decoding.</param>
    /// <param name="token">Cancels bounded chunk reads before native admission.</param>
    /// <param name="allowAncillary">Scans optional metadata and APNG controls for embedded-image admission.</param>
    /// <returns>Header facts, or null when framing is malformed or requires a different caller-specific path.</returns>
    internal static ImageHeaderFacts? ReadPng(Stream source, bool requireComplete, CancellationToken token,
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
            if (ImageHeaderStream.ReadAtMost(source, header, token) != header.Length)
            {
                return null;
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = header[4..];
            // Retain the prior allocation-group behavior for unusually large chunk declarations.
            if (length > 128 * 1024 * 1024)
            {
                return null;
            }

            if ((long)length + 4 > source.Length - source.Position)
            {
                return null;
            }

            var critical = type.SequenceEqual("IHDR"u8) || type.SequenceEqual("IDAT"u8) || type.SequenceEqual("PLTE"u8);
            if (!(critical || type.SequenceEqual("IEND"u8) || type.SequenceEqual("pHYs"u8) ||
                  type.SequenceEqual("gAMA"u8) || type.SequenceEqual("sRGB"u8) ||
                  (allowAncillary && (type[0] & 32) != 0)))
            {
                return null;
            }

            if (requireComplete && data && !type.SequenceEqual("IDAT"u8) && !type.SequenceEqual("IEND"u8))
            {
                return null;
            }

            if (first && !type.SequenceEqual("IHDR"u8))
            {
                return null;
            }

            first = false;
            var crc = Crc(0xffffffff, type);
            if (type.SequenceEqual("IHDR"u8))
            {
                if (width != 0 || length != 13 || ImageHeaderStream.ReadAtMost(source, payload, token) != 13)
                {
                    return null;
                }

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
                    payload[10] != 0 || payload[11] != 0 || payload[12] > 1)
                {
                    return null;
                }

                width = (int)w;
                height = (int)h;
                indexed = payload[9] == 3;
                paletteAllowed = payload[9] is 2 or 3 or 6;
                crc = Crc(crc, payload);
            }
            else if (type.SequenceEqual("IDAT"u8) || type.SequenceEqual("PLTE"u8))
            {
                if (type.SequenceEqual("PLTE"u8) && (length is 0 or > 768 || length % 3 != 0))
                {
                    return null;
                }

                if (requireComplete && type.SequenceEqual("PLTE"u8) && (palette || !paletteAllowed))
                {
                    return null;
                }

                if (requireComplete && type.SequenceEqual("IDAT"u8) && indexed && !palette)
                {
                    return null;
                }

                if (type.SequenceEqual("PLTE"u8))
                {
                    palette = true;
                }
                else
                {
                    if (allowAncillary && controls > 0 && !controlUsesIdat)
                    {
                        return null;
                    }

                    data = true;
                    if (rootControlled && length > 0)
                    {
                        controlHasData = true;
                    }
                }

                long remaining = length;
                while (remaining > 0)
                {
                    var count = (int)Math.Min(scratch.Length, remaining);
                    if (ImageHeaderStream.ReadAtMost(source, scratch[..count], token) != count)
                    {
                        return null;
                    }

                    crc = Crc(crc, scratch[..count]);
                    remaining -= count;
                }
            }
            else if (allowAncillary && !type.SequenceEqual("IEND"u8) && !type.SequenceEqual("pHYs"u8) &&
                     !type.SequenceEqual("gAMA"u8) && !type.SequenceEqual("sRGB"u8))
            {
                var prefixLength = 0;
                if (type.SequenceEqual("fcTL"u8))
                {
                    prefixLength = 26;
                }
                else if (type.SequenceEqual("acTL"u8))
                {
                    prefixLength = 8;
                }
                else if (type.SequenceEqual("fdAT"u8))
                {
                    prefixLength = 4;
                }
                if (length < prefixLength || ImageHeaderStream.ReadAtMost(source, animation[..prefixLength], token) != prefixLength)
                {
                    return null;
                }

                if (type.SequenceEqual("acTL"u8))
                {
                    if (length != 8 || declaredFrames != 0 || data)
                    {
                        return null;
                    }

                    declaredFrames = BinaryPrimitives.ReadUInt32BigEndian(animation);
                    if (declaredFrames == 0)
                    {
                        return null;
                    }
                }
                else if (type.SequenceEqual("fcTL"u8))
                {
                    if (length != 26 || declaredFrames == 0 || controls >= declaredFrames ||
                        (controls > 0 && !controlHasData) ||
                        BinaryPrimitives.ReadUInt32BigEndian(animation) != nextSequence++)
                    {
                        return null;
                    }

                    var frameWidth = BinaryPrimitives.ReadUInt32BigEndian(animation[4..]);
                    var frameHeight = BinaryPrimitives.ReadUInt32BigEndian(animation[8..]);
                    var x = BinaryPrimitives.ReadUInt32BigEndian(animation[12..]);
                    var y = BinaryPrimitives.ReadUInt32BigEndian(animation[16..]);
                    if (frameWidth == 0 || frameHeight == 0 || (long)x + frameWidth > width ||
                        (long)y + frameHeight > height || animation[24] > 2 || animation[25] > 1)
                    {
                        return null;
                    }

                    controls++;
                    controlUsesIdat = !data;
                    if (controlUsesIdat)
                    {
                        if (controls != 1 || x != 0 || y != 0 || frameWidth != width || frameHeight != height)
                        {
                            return null;
                        }

                        rootControlled = true;
                    }

                    controlHasData = false;
                }
                else if (type.SequenceEqual("fdAT"u8))
                {
                    if (declaredFrames == 0 || !data || controls == 0 || controlUsesIdat ||
                        BinaryPrimitives.ReadUInt32BigEndian(animation) != nextSequence++)
                    {
                        return null;
                    }

                    if (length > 4)
                    {
                        controlHasData = true;
                    }
                }

                // Retain all optional metadata bytes in the original PNG. Native identification validates its
                // remaining metadata; this walk needs only fixed APNG headers, critical CRCs and exact extents.
                source.Position += length - prefixLength;
                token.ThrowIfCancellationRequested();
            }
            else
            {
                var expected = 0u;
                if (type.SequenceEqual("pHYs"u8))
                {
                    expected = 9u;
                }
                else if (type.SequenceEqual("gAMA"u8))
                {
                    expected = 4u;
                }
                else if (type.SequenceEqual("sRGB"u8))
                {
                    expected = 1u;
                }
                if (length != expected || ImageHeaderStream.ReadAtMost(source, payload[..(int)length], token) != length)
                {
                    return null;
                }

                // Ancillary metadata is deliberately not decoded here. Recognize only ordinary values;
                // malformed and more specialized values retain the original metadata parser and failures.
                if ((type.SequenceEqual("pHYs"u8) && payload[8] > 1) ||
                    (type.SequenceEqual("gAMA"u8) && BinaryPrimitives.ReadUInt32BigEndian(payload) == 0) ||
                    (type.SequenceEqual("sRGB"u8) && payload[0] > 3))
                {
                    return null;
                }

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

            if (ImageHeaderStream.ReadAtMost(source, crcBytes, token) != 4)
            {
                return null;
            }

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
        if (declaredFrames > 0 && (!ended || !data || controls != declaredFrames || !controlHasData))
        {
            return null;
        }

        var frameCount = 0;
        if (declaredFrames != 0)
        {
            frameCount = rootControlled && controls == 1 ? 1 : 2;
        }

        return width > 0 && (!indexed || palette) && (!requireComplete || (data && ended))
            ? new ImageHeaderFacts(width, height, "PNG", frameCount, true)
            : null;
    }

    /// <summary>Updates the PNG reflected CRC with constant storage over one bounded header segment.</summary>
    internal static uint Crc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            crc = (crc >> 8) ^ CrcTable[(crc ^ value) & 255];
        }

        return crc;
    }

    /// <summary>Builds the fixed one-KiB PNG checksum table once, independently of source dimensions.</summary>
    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            var crc = index;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
            }

            table[index] = crc;
        }

        return table;
    }

    /// <summary>Retains PNG channel depth and pre-raster color-key/palette declarations, including unused keys.</summary>
    internal static ImageHeaderInfo ReadPngSourceHeader(Stream source, CancellationToken token)
    {
        var facts = ImageHeaderAdmission.ReadFrame(source, "PNG", token);
        source.Position = 24;
        Span<byte> layout = stackalloc byte[2];
        ImageHeaderStream.ReadHeaderBytes(source, layout, token);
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
            ImageHeaderStream.ReadHeaderBytes(source, header, token);
            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = header[4..];
            // Pixels and later animation controls are irrelevant to this header contract. An IDAT header
            // may be the last available bytes in a caller's bounded metadata prefix.
            if (type.SequenceEqual("IDAT"u8) || type.SequenceEqual("IEND"u8))
            {
                break;
            }

            if ((long)length + 4 > source.Length - source.Position)
            {
                throw new InvalidDataException("The PNG metadata chunk is truncated.");
            }

            if (type.SequenceEqual("PLTE"u8))
            {
                if (length is 0 or > 768 || length % 3 != 0)
                {
                    throw new InvalidDataException("The PNG palette declaration is invalid.");
                }

                var colors = metadata[..(int)length];
                ImageHeaderStream.ReadHeaderBytes(source, colors, token);
                ImageHeaderStream.ReadHeaderBytes(source, checksum, token);
                if (BinaryPrimitives.ReadUInt32BigEndian(checksum) != ~Crc(Crc(uint.MaxValue, type), colors))
                {
                    throw new InvalidDataException("The PNG palette checksum is invalid.");
                }

                paletteEntries = (int)length / 3;
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                if (color is 4 or 6)
                {
                    // Match samples-only decoding: inline alpha remains authoritative over a redundant
                    // legacy tRNS declaration. This header probe never qualifies metadata for republishing.
                    if (ignoredInlineTransparency || length > 256)
                    {
                        throw new InvalidDataException("The PNG transparency declaration is invalid.");
                    }

                    var ignored = metadata[..(int)length];
                    ImageHeaderStream.ReadHeaderBytes(source, ignored, token);
                    ImageHeaderStream.ReadHeaderBytes(source, checksum, token);
                    if (BinaryPrimitives.ReadUInt32BigEndian(checksum) != ~Crc(Crc(uint.MaxValue, type), ignored))
                    {
                        throw new InvalidDataException("The PNG transparency checksum is invalid.");
                    }

                    ignoredInlineTransparency = true;
                    continue;
                }

                if ((color == 0 && length != 2) || (color == 2 && length != 6) ||
                    (color == 3 && (length > 256 || length > paletteEntries)))
                {
                    throw new InvalidDataException("The PNG transparency declaration is invalid.");
                }

                var alpha = metadata[..(int)length];
                ImageHeaderStream.ReadHeaderBytes(source, alpha, token);
                ImageHeaderStream.ReadHeaderBytes(source, checksum, token);
                // The established PNG reader checks critical chunks only. tRNS is ancillary.
                if (color is 0 or 2)
                {
                    transparency = ImageHeaderTransparency.ColorKey;
                }
                else
                {
                    foreach (var value in alpha)
                    {
                        if (value is > 0 and < 255)
                        {
                            transparency = ImageHeaderTransparency.AlphaChannel;
                            break;
                        }

                        if (value == 0)
                        {
                            transparency = ImageHeaderTransparency.ColorKey;
                        }
                    }
                }
            }
            else
            {
                if ((type[0] & 32) == 0)
                {
                    throw new InvalidDataException("The PNG contains an unexpected critical header chunk.");
                }

                // Unrelated optional profiles/text are not retained or decoded by this source-layout probe.
                ImageHeaderStream.SkipHeaderBytes(source, (long)length + 4, token);
            }
        }

        return new ImageHeaderInfo("PNG", facts.Width, facts.Height, depth * channels, transparency);
    }
}
