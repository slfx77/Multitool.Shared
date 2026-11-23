// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Decodes palettized PNGs to their raw indices: every filter, narrow depths, repeated colors and refusals.</summary>
public sealed class ScenePaletteIndexImageTests
{
    /// <summary>Each of the five row filters decodes the exact grid.</summary>
    /// <param name="filter">The filter type every row uses.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EveryFilterDecodesTheExactGrid(int filter)
    {
        const int width = 7;
        const int height = 5;
        var indices = new byte[width * height];
        for (var index = 0; index < indices.Length; index++)
        {
            indices[index] = (byte)(index * 37 % 200);
        }

        var image = ScenePaletteIndexImage.Decode(Png(width, height, 8, indices, (byte)filter, 200));
        Assert.Equal(width, image.Width);
        Assert.Equal(height, image.Height);
        Assert.Equal(indices, image.Indices.ToArray());
    }

    /// <summary>
    ///     Two palette entries of one color keep their own indices; any decode through RGBA (the near miss) would map
    ///     both to the same color and lose which index each texel held.
    /// </summary>
    [Fact]
    public void RepeatedColorsKeepTheirIndices()
    {
        var png = ScenePaletteIndexImage.EncodePng(2, 1, [3, 7],
            Enumerable.Range(0, 8).Select(static _ => new ScenePaletteEntry(9, 9, 9, 255)).ToArray());
        var image = ScenePaletteIndexImage.Decode(png);
        Assert.Equal(new byte[] { 3, 7 }, image.Indices.ToArray());
        Assert.Equal(image.Palette[3], image.Palette[7]);
    }

    /// <summary>A four-bit image is widened to one index per texel, most significant bits first.</summary>
    [Fact]
    public void FourBitIndicesAreWidened()
    {
        byte[] packed = [0x12, 0x30];
        var image = ScenePaletteIndexImage.Decode(Png(3, 1, 4, packed, 0, 16));
        Assert.Equal(new byte[] { 1, 2, 3 }, image.Indices.ToArray());
    }

    /// <summary>Adam7 interlacing is refused; the same image non-interlaced decodes.</summary>
    [Fact]
    public void InterlacingIsRefused()
    {
        byte[] indices = [0, 1, 2, 3];
        Assert.Throws<InvalidDataException>(() =>
            ScenePaletteIndexImage.Decode(Png(2, 2, 8, indices, 0, 4, interlaced: true)));
        Assert.Equal(indices, ScenePaletteIndexImage.Decode(Png(2, 2, 8, indices, 0, 4)).Indices.ToArray());
    }

    /// <summary>A changed byte inside a chunk fails its CRC.</summary>
    [Fact]
    public void CrcIsChecked()
    {
        var png = Png(2, 2, 8, [0, 1, 2, 3], 0, 4);
        png[^20] ^= 0x40;
        Assert.Throws<InvalidDataException>(() => ScenePaletteIndexImage.Decode(png));
    }

    /// <summary>Writes a palettized PNG with one filter on every row (encoded here, independently of the decoder).</summary>
    private static byte[] Png(int width, int height, int depth, byte[] rows, byte filter, int paletteSize,
        bool interlaced = false)
    {
        var stride = (width * depth + 7) / 8;
        var raw = new byte[(stride + 1) * height];
        var previous = new byte[stride];
        var bpp = Math.Max(1, depth / 8);
        for (var y = 0; y < height; y++)
        {
            var current = depth == 8
                ? rows.AsSpan(y * width, width).ToArray()
                : rows.AsSpan(y * stride, stride).ToArray();
            raw[y * (stride + 1)] = filter;
            for (var i = 0; i < stride; i++)
            {
                int left = i >= bpp ? current[i - bpp] : 0;
                int up = previous[i];
                int upLeft = i >= bpp ? previous[i - bpp] : 0;
                var predictor = filter switch
                {
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => 0
                };
                raw[y * (stride + 1) + 1 + i] = (byte)(current[i] - predictor);
            }

            previous = current;
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, true))
        {
            zlib.Write(raw);
        }

        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = (byte)depth;
        header[9] = 3;
        header[12] = interlaced ? (byte)1 : (byte)0;
        Chunk(output, "IHDR", header);
        Chunk(output, "PLTE", new byte[paletteSize * 3]);
        Chunk(output, "IDAT", compressed.ToArray());
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>The Paeth predictor.</summary>
    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
        {
            return a;
        }

        return pb <= pc ? b : c;
    }

    /// <summary>Writes one chunk with its CRC-32.</summary>
    private static void Chunk(Stream output, string type, byte[] data)
    {
        var body = new byte[4 + data.Length];
        for (var i = 0; i < 4; i++)
        {
            body[i] = (byte)type[i];
        }

        data.CopyTo(body, 4);
        var word = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(word, (uint)data.Length);
        output.Write(word);
        output.Write(body);
        var crc = 0xFFFFFFFFu;
        foreach (var value in body)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian(word, crc ^ 0xFFFFFFFFu);
        output.Write(word);
    }
}
