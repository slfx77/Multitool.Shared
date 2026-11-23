using System.Buffers.Binary;
using System.IO.Compression;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Builds exact PNG byte sequences so admission cases state their own framing and checksums.</summary>
/// <remarks>
///     Chunk CRCs are computed here independently of the implementation's table, so a corrupted
///     admission table cannot make an invalid fixture look valid.
/// </remarks>
internal static class ScenePngBuilder
{
    internal static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Returns the PNG CRC-32 of a chunk's type and payload, derived without a cached table.</summary>
    /// <param name="bytes">Chunk type followed by its payload.</param>
    /// <returns>The big-endian checksum value stored after the payload.</returns>
    internal static uint Crc(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>Appends one complete length/type/payload/CRC chunk.</summary>
    /// <param name="output">Destination byte list.</param>
    /// <param name="name">Four-character chunk type.</param>
    /// <param name="payload">Exact chunk payload.</param>
    internal static void Chunk(List<byte> output, string name, ReadOnlySpan<byte> payload)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)payload.Length);
        output.AddRange(length);
        var typed = new byte[4 + payload.Length];
        for (var index = 0; index < 4; index++)
        {
            typed[index] = (byte)name[index];
        }

        payload.CopyTo(typed.AsSpan(4));
        output.AddRange(typed);
        Span<byte> checksum = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(checksum, Crc(typed));
        output.AddRange(checksum);
    }

    /// <summary>Compresses filtered scanlines exactly as a PNG IDAT payload.</summary>
    /// <param name="filtered">Complete filtered scanline bytes.</param>
    /// <returns>The zlib stream stored in IDAT.</returns>
    internal static byte[] Deflate(ReadOnlySpan<byte> filtered)
    {
        using var buffer = new MemoryStream();
        using (var compressor = new ZLibStream(buffer, CompressionLevel.Optimal, true))
        {
            compressor.Write(filtered);
        }

        return buffer.ToArray();
    }

    /// <summary>Builds one complete non-interlaced PNG whose scanlines all use filter type zero.</summary>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <param name="color">PNG color type.</param>
    /// <param name="depth">Bit depth per channel.</param>
    /// <param name="palette">Optional PLTE payload for color type three.</param>
    /// <returns>The encoded PNG bytes.</returns>
    internal static byte[] Image(int width, int height, int color = 6, int depth = 8, byte[]? palette = null)
    {
        var channels = color switch
        {
            0 or 3 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new ArgumentOutOfRangeException(nameof(color))
        };
        var rowBytes = (width * channels * depth + 7) / 8;
        var filtered = new byte[height * (rowBytes + 1)];
        var output = new List<byte>(Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = (byte)depth;
        header[9] = (byte)color;
        Chunk(output, "IHDR", header);
        if (palette is not null)
        {
            Chunk(output, "PLTE", palette);
        }

        Chunk(output, "IDAT", Deflate(filtered));
        Chunk(output, "IEND", []);
        return [.. output];
    }
}
