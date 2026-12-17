// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Reads first-directory TIFF and BigTIFF source layout using fixed-size metadata scratch.</summary>
internal static class TiffHeaderReader
{
    /// <summary>Reads the first TIFF directory with fixed scratch, retaining authored sample widths without raster reads.</summary>
    internal static ImageHeaderInfo ReadTiffSourceHeader(Stream source, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[16];
        ImageHeaderStream.ReadHeaderBytes(source, header[..8], token);
        var little = header[0] == (byte)'I';
        var version = HeaderUnsigned(header[2..], 2, little);
        var big = version == 43;
        var offsetBytes = big ? 8 : 4;
        var entryBytes = big ? 20 : 12;
        ulong directory;
        if (big)
        {
            if (HeaderUnsigned(header[4..], 2, little) != 8 || HeaderUnsigned(header[6..], 2, little) != 0)
            {
                throw new InvalidDataException("The BigTIFF directory header is invalid.");
            }

            ImageHeaderStream.ReadHeaderBytes(source, header[8..], token);
            directory = HeaderUnsigned(header[8..], 8, little);
        }
        else
        {
            directory = HeaderUnsigned(header[4..], 4, little);
        }

        if (directory == 0 || directory > (ulong)source.Length)
        {
            throw new InvalidDataException("The TIFF has no readable first directory.");
        }

        source.Position = (long)directory;
        ImageHeaderStream.ReadHeaderBytes(source, header[..(big ? 8 : 2)], token);
        var count = HeaderUnsigned(header, big ? 8 : 2, little);
        if (count > (ulong)((source.Length - source.Position) / entryBytes))
        {
            throw new InvalidDataException("The TIFF first directory is truncated.");
        }

        var width = 0;
        var height = 0;
        var bits = 0;
        var hasBits = false;
        Span<byte> entry = stackalloc byte[20];
        Span<byte> value = stackalloc byte[8];
        for (ulong index = 0; index < count; index++)
        {
            ImageHeaderStream.ReadHeaderBytes(source, entry[..entryBytes], token);
            var tag = HeaderUnsigned(entry, 2, little);
            if (tag is not (256 or 257 or 258))
            {
                continue;
            }

            var type = HeaderUnsigned(entry[2..], 2, little);
            var valueBytes = type switch { 3 => 2, 4 => 4, 16 => 8, _ => 0 };
            var values = HeaderUnsigned(entry[4..], big ? 8 : 4, little);
            if (valueBytes == 0 || values == 0 || (tag != 258 && values != 1) || (tag == 258 && type != 3))
            {
                throw new NotSupportedException("The TIFF source-layout field type is unsupported.");
            }

            var next = source.Position;
            var inlineOffset = big ? 12 : 8;
            var inline = values <= (ulong)(offsetBytes / valueBytes);
            if (!inline)
            {
                var offset = HeaderUnsigned(entry[inlineOffset..], offsetBytes, little);
                if (offset > (ulong)source.Length || values > ((ulong)source.Length - offset) / (uint)valueBytes)
                {
                    throw new InvalidDataException("The TIFF source-layout values exceed their source.");
                }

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
                if (inline)
                {
                    number = HeaderUnsigned(entry[(inlineOffset + (int)sample * valueBytes)..], valueBytes, little);
                }
                else
                {
                    ImageHeaderStream.ReadHeaderBytes(source, value[..valueBytes], token);
                    number = HeaderUnsigned(value, valueBytes, little);
                }

                if (tag == 258)
                {
                    total += (int)Math.Min(number, 32UL);
                }
                else
                {
                    if (number == 0 || number > int.MaxValue)
                    {
                        throw new InvalidDataException("The TIFF source-layout value is invalid.");
                    }

                    total = (int)number;
                }
            }

            source.Position = next;
            if (tag == 256)
            {
                width = total;
            }
            else if (tag == 257)
            {
                height = total;
            }
            else
            {
                bits = total;
                hasBits = true;
            }
        }

        if (width <= 0 || height <= 0 || !hasBits)
        {
            throw new InvalidDataException("The TIFF first directory lacks valid dimensions or sample depth.");
        }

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
}
