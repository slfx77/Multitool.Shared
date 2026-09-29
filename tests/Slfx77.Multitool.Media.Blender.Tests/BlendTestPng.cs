using System.Buffers.Binary;
using System.Text;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Builds a complete one-pixel RGBA PNG with a stored deflate block, so fixtures need no image library.</summary>
internal static class BlendTestPng
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>Gets the eight-byte PNG signature.</summary>
    internal static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];

    /// <summary>Encodes one straight-alpha pixel deterministically.</summary>
    /// <param name="red">The red sample.</param>
    /// <param name="green">The green sample.</param>
    /// <param name="blue">The blue sample.</param>
    /// <param name="alpha">The alpha sample.</param>
    /// <returns>A valid PNG whose bytes depend only on the four samples.</returns>
    internal static byte[] Create(byte red, byte green, byte blue, byte alpha = 255)
    {
        byte[] scanline = [0, red, green, blue, alpha];
        var zlib = new List<byte> { 0x78, 0x01, 0x01, 5, 0, 0xFA, 0xFF };
        zlib.AddRange(scanline);
        zlib.AddRange(BigEndian(Adler32(scanline)));
        byte[] header = [0, 0, 0, 1, 0, 0, 0, 1, 8, 6, 0, 0, 0];
        var png = new List<byte>(Signature.ToArray());
        AppendChunk(png, "IHDR", header);
        AppendChunk(png, "IDAT", zlib.ToArray());
        AppendChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void AppendChunk(List<byte> png, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        png.AddRange(BigEndian((uint)data.Length));
        png.AddRange(typeBytes);
        png.AddRange(data);
        png.AddRange(BigEndian(Crc32([.. typeBytes, .. data])));
    }

    private static byte[] BigEndian(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return bytes;
    }

    private static uint Adler32(ReadOnlySpan<byte> data)
    {
        uint a = 1, b = 0;
        foreach (var value in data)
        {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }

        return (b << 16) | a;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data) crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }

        return table;
    }
}
