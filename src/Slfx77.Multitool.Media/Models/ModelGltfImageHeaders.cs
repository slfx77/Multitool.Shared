// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Admits encoded PNG and true-color TGA structure without allocating or decoding pixels.</summary>
internal static class ModelGltfImageHeaders
{
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <summary>Checks PNG chunk extents, CRCs, critical layout and a complete single-image container.</summary>
    /// <param name="bytes">The borrowed complete encoded PNG.</param>
    /// <param name="cancellationToken">Cancels chunk traversal and bounded CRC scans.</param>
    /// <returns>The checked dimensions, sample/index bit depth and stored PNG color type, without decoding pixels.</returns>
    /// <remarks>
    ///     IDAT compression is preserved byte-for-byte, not inflated during planning. Indexed and sixteen-bit
    ///     PNGs remain valid preservation inputs. APNG is rejected because one glTF image cannot retain its animation.
    /// </remarks>
    internal static (int Width, int Height, int BitDepth, int ColorType) Png(ReadOnlySpan<byte> bytes,
        CancellationToken cancellationToken)
    {
        if (!PngExporter.IsPng(bytes) || bytes.Length < 33 || Read(bytes, 8) != 13 ||
            !bytes.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            throw new InvalidDataException("PNG requires a complete IHDR header.");
        }

        var width = Read(bytes, 16);
        var height = Read(bytes, 20);
        if (width is 0 or > int.MaxValue || height is 0 or > int.MaxValue)
        {
            throw new InvalidDataException("PNG dimensions must be positive managed integers.");
        }

        var depth = bytes[24];
        var color = bytes[25];
        var validDepth = color switch
        {
            0 => depth is 1 or 2 or 4 or 8 or 16,
            2 or 4 or 6 => depth is 8 or 16,
            3 => depth is 1 or 2 or 4 or 8,
            _ => false
        };
        if (!validDepth || bytes[26] != 0 || bytes[27] != 0 || bytes[28] > 1)
        {
            throw new InvalidDataException("PNG sample or filtering metadata is invalid.");
        }

        var offset = 8;
        var palette = false;
        var imageData = false;
        var afterData = false;
        while (offset <= bytes.Length - 12)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = Read(bytes, offset);
            if (length > int.MaxValue || (long)length + 12 > bytes.Length - offset)
            {
                throw new InvalidDataException("PNG contains a truncated chunk.");
            }

            var tag = bytes.Slice(offset + 4, 4);
            if (Crc(bytes.Slice(offset + 4, (int)length + 4), cancellationToken) !=
                Read(bytes, offset + 8 + (int)length))
            {
                throw new InvalidDataException("PNG chunk CRC does not match its encoded bytes.");
            }

            if (tag.SequenceEqual("acTL"u8) || tag.SequenceEqual("fcTL"u8) || tag.SequenceEqual("fdAT"u8))
            {
                throw new NotSupportedException("Animated PNG requires a separate animation export.");
            }

            if (tag.SequenceEqual("IHDR"u8) && offset != 8)
            {
                throw new InvalidDataException("PNG repeats its IHDR chunk.");
            }

            if (tag.SequenceEqual("PLTE"u8))
            {
                if (palette || imageData || length is 0 or > 768 || length % 3 != 0)
                {
                    throw new InvalidDataException("PNG palette is invalid or out of order.");
                }

                palette = true;
            }
            else if (tag.SequenceEqual("IDAT"u8))
            {
                if (afterData || (color == 3 && !palette))
                {
                    throw new InvalidDataException("PNG image data is out of order or lacks a palette.");
                }

                imageData = true;
            }
            else if (imageData)
            {
                afterData = true;
            }

            if (tag.SequenceEqual("IEND"u8))
            {
                if (length != 0 || !imageData || offset + 12 != bytes.Length)
                {
                    throw new InvalidDataException("PNG image data or its final chunk is incomplete.");
                }

                return ((int)width, (int)height, depth, color);
            }

            if ((tag[0] & 0x20) == 0 && !tag.SequenceEqual("IHDR"u8) && !tag.SequenceEqual("PLTE"u8) &&
                !tag.SequenceEqual("IDAT"u8))
            {
                throw new NotSupportedException("PNG contains an unsupported critical chunk.");
            }

            offset += (int)length + 12;
        }

        throw new InvalidDataException("PNG has no complete final IEND chunk.");
    }

    /// <summary>Admits true-color TGA pixels and their exact raw/RLE packet extents without producing RGBA data.</summary>
    /// <param name="bytes">The borrowed encoded TGA including any trailing container footer.</param>
    /// <param name="cancellationToken">Cancels RLE packet traversal.</param>
    /// <returns>The checked level-zero width and height.</returns>
    internal static (int Width, int Height) Tga(ReadOnlySpan<byte> bytes, CancellationToken cancellationToken)
    {
        if (bytes.Length < 18)
        {
            throw new InvalidDataException("TGA header is truncated.");
        }

        if (bytes[1] != 0 || bytes[2] is not (2 or 10) || bytes[16] is not (24 or 32) || (bytes[17] & 0xC0) != 0)
        {
            throw new NotSupportedException(
                "TGA preparation supports noninterleaved, nonpalettized 24/32-bit true color.");
        }

        if ((bytes[17] & 15) != (bytes[16] == 32 ? 8 : 0))
        {
            throw new NotSupportedException("TGA alpha storage is not an explicit supported RGB/RGBA interpretation.");
        }

        var width = BinaryPrimitives.ReadUInt16LittleEndian(bytes[12..]);
        var height = BinaryPrimitives.ReadUInt16LittleEndian(bytes[14..]);
        if (width == 0 || height == 0)
        {
            throw new InvalidDataException("TGA dimensions must be positive.");
        }

        var remaining = (long)width * height;
        var offset = 18 + bytes[0];
        var pixelBytes = bytes[16] / 8;
        if (offset > bytes.Length)
        {
            throw new InvalidDataException("TGA image identifier is truncated.");
        }

        if (bytes[2] == 2)
        {
            if (remaining * pixelBytes > bytes.Length - offset)
            {
                throw new InvalidDataException("TGA pixels are truncated.");
            }
        }
        else
        {
            while (remaining > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (offset >= bytes.Length)
                {
                    throw new InvalidDataException("TGA RLE packet is truncated.");
                }

                var packet = bytes[offset++];
                var count = (packet & 127) + 1;
                var length = (packet < 128 ? count : 1) * pixelBytes;
                if (count > remaining || length > bytes.Length - offset)
                {
                    throw new InvalidDataException("TGA RLE packet exceeds its source or image extent.");
                }

                offset += length;
                remaining -= count;
            }
        }

        return (width, height);
    }

    /// <summary>Computes the standard reflected PNG CRC with constant auxiliary storage and bounded cancellation intervals.</summary>
    /// <param name="bytes">The borrowed chunk tag and contents.</param>
    /// <param name="cancellationToken">Cancels every bounded block of source bytes.</param>
    /// <returns>The PNG CRC used to check encoded integrity.</returns>
    private static uint Crc(ReadOnlySpan<byte> bytes, CancellationToken cancellationToken)
    {
        var crc = uint.MaxValue;
        for (var index = 0; index < bytes.Length; index++)
        {
            if ((index & 65535) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            crc = CrcTable[(crc ^ bytes[index]) & 255] ^ (crc >> 8);
        }

        return ~crc;
    }

    /// <summary>Builds the fixed PNG CRC polynomial table once without inspecting any source image.</summary>
    /// <returns>The 256 constant polynomial remainder values.</returns>
    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            var value = index;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value >> 1) ^ ((value & 1) == 0 ? 0u : 0xEDB88320u);
            }

            table[index] = value;
        }

        return table;
    }

    /// <summary>Reads a checked big-endian PNG field.</summary>
    /// <param name="bytes">The container span whose field extent has already been admitted.</param>
    /// <param name="offset">The field's original byte offset.</param>
    /// <returns>The unchanged unsigned field value.</returns>
    private static uint Read(ReadOnlySpan<byte> bytes, int offset)
    {
        return BinaryPrimitives.ReadUInt32BigEndian(bytes[offset..]);
    }
}
