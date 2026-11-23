// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Reads ordinary JPEG dimensions and stored sample layout without decoding raster samples.</summary>
internal static class JpegHeaderReader
{
    /// <summary>Reads recognized JPEG markers up to SOS, keeping APP14-before-SOF color classification.</summary>
    internal static ImageHeaderFacts? ReadJpeg(Stream source, CancellationToken token)
    {
        source.Position += 2;
        Span<byte> prefix = stackalloc byte[4];
        Span<byte> payload = stackalloc byte[32];
        var width = 0;
        var height = 0;
        var components = 0;
        while (source.Position < source.Length)
        {
            if (ImageHeaderStream.ReadAtMost(source, prefix, token) != 4 || prefix[0] != 0xff || prefix[1] == 0xff)
            {
                return null;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(prefix[2..]);
            if (length < 2 || length - 2 > source.Length - source.Position)
            {
                return null;
            }

            var end = source.Position + length - 2;
            if (prefix[1] == 0xda)
            {
                return width > 0 ? new ImageHeaderFacts(width, height, "JPEG", 0, components is 1 or 3) : null;
            }

            if (prefix[1] is 0xc0 or 0xc1 or 0xc2)
            {
                if (width != 0 || length < 8 || length > payload.Length + 2 ||
                    ImageHeaderStream.ReadAtMost(source, payload[..(length - 2)], token) != length - 2)
                {
                    return null;
                }

                components = payload[5];
                if (payload[0] != 8 || components is not (1 or 3 or 4) || length != 8 + components * 3)
                {
                    return null;
                }

                height = BinaryPrimitives.ReadUInt16BigEndian(payload[1..]);
                width = BinaryPrimitives.ReadUInt16BigEndian(payload[3..]);
                if (width == 0 || height == 0)
                {
                    return null;
                }

                for (var index = 0; index < components; index++)
                {
                    var sample = payload[7 + index * 3];
                    if (sample >> 4 is < 1 or > 4 || (sample & 15) is < 1 or > 4 ||
                        payload[8 + index * 3] > 3)
                    {
                        return null;
                    }

                    for (var previous = 0; previous < index; previous++)
                    {
                        if (payload[6 + previous * 3] == payload[6 + index * 3])
                        {
                            return null;
                        }
                    }
                }
            }
            else if (prefix[1] == 0xe0)
            {
                if (length != 16 || ImageHeaderStream.ReadAtMost(source, payload[..14], token) != 14 ||
                    !payload[..5].SequenceEqual(new byte[] { 74, 70, 73, 70, 0 }) || payload[7] > 2 ||
                    payload[12] != 0 || payload[13] != 0)
                {
                    return null;
                }
            }
            else if (prefix[1] == 0xee)
            {
                if (length != 14 || ImageHeaderStream.ReadAtMost(source, payload[..12], token) != 12 ||
                    !payload[..5].SequenceEqual("Adobe"u8) || payload[11] > 2)
                {
                    return null;
                }
            }
            else if (prefix[1] == 0xdb)
            {
                while (source.Position < end)
                {
                    if (ImageHeaderStream.ReadAtMost(source, payload[..1], token) != 1)
                    {
                        return null;
                    }

                    var precision = payload[0] >> 4;
                    if ((payload[0] & 15) > 3 || precision > 1)
                    {
                        return null;
                    }

                    var bytes = 64 << precision;
                    if (bytes > end - source.Position)
                    {
                        return null;
                    }

                    // Identify needs the complete table, but does not reject zero quantization entries.
                    while (bytes > 0)
                    {
                        var count = Math.Min(bytes, payload.Length);
                        if (ImageHeaderStream.ReadAtMost(source, payload[..count], token) != count)
                        {
                            return null;
                        }

                        bytes -= count;
                    }
                }
            }
            else if (prefix[1] is 0xc4 or 0xdd)
            {
                // Pinned identify-only parsing skips Huffman and restart payloads without pixel validation.
            }
            else
            {
                return null;
            }

            source.Position = end;
            token.ThrowIfCancellationRequested();
        }

        return null;
    }

    /// <summary>Retains ordinary JPEG header admission and reads the source SOF depth independently of native pixels.</summary>
    internal static ImageHeaderInfo ReadJpegSourceHeader(Stream source, CancellationToken token)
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
            ImageHeaderStream.ReadHeaderBytes(source, header[..1], token);
            if (header[0] != 0xff)
            {
                throw new InvalidDataException("The JPEG marker prefix is invalid.");
            }

            do
            {
                ImageHeaderStream.ReadHeaderBytes(source, header[1..], token);
            } while (header[1] == 0xff);

            var marker = header[1];
            if (marker is 0xd9 or 0xda)
            {
                break;
            }

            if (marker is 0x01 or >= 0xd0 and <= 0xd8)
            {
                continue;
            }

            ImageHeaderStream.ReadHeaderBytes(source, header, token);
            var length = BinaryPrimitives.ReadUInt16BigEndian(header);
            if (length < 2)
            {
                throw new InvalidDataException("The JPEG marker extent is invalid.");
            }

            if (marker is 0xc0 or 0xc1 or 0xc2)
            {
                if (length < 8)
                {
                    throw new InvalidDataException("The JPEG frame header is truncated.");
                }

                ImageHeaderStream.ReadHeaderBytes(source, frame, token);
                var components = frame[5];
                if (frame[0] is not (8 or 12) || components is not (1 or 3 or 4) || length != 8 + 3 * components)
                {
                    throw new NotSupportedException("The JPEG source sample layout is unsupported.");
                }

                return new ImageHeaderInfo("JPEG", facts.Value.Width, facts.Value.Height, frame[0] * components,
                    ImageHeaderTransparency.Unspecified);
            }

            ImageHeaderStream.SkipHeaderBytes(source, length - 2, token);
        }

        throw new InvalidDataException("The JPEG source has no supported frame header.");
    }
}
