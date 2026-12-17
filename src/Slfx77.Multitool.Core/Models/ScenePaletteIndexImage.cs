// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Models;

/// <summary>The raw palette indices of a non-interlaced palettized PNG, decoded without expanding to color.</summary>
/// <remarks>
///     Any decode through RGBA loses an index whenever two palette entries share a color, so palette light programs
///     read their texels from this decoder. It accepts color type 3 at bit depths 1, 2, 4 and 8 (narrow depths widened
///     to one byte per index, most significant bits first) with the five standard filters; Adam7 interlacing, other
///     color types, a missing palette and an index past the palette are refused. Ancillary chunks other than tRNS are
///     ignored; every chunk's CRC is checked.
/// </remarks>
public sealed class ScenePaletteIndexImage
{
    /// <summary>The largest decoded index count.</summary>
    public const long MaximumPixels = 64L * 1024 * 1024;

    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = BuildCrcTable();
    private readonly byte[] _indices;

    /// <summary>Retains a decoded image.</summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="indices">The row-major indices.</param>
    /// <param name="palette">The PLTE entries with tRNS alpha.</param>
    /// <param name="pngSha256">The SHA-256 of the PNG bytes.</param>
    private ScenePaletteIndexImage(int width, int height, byte[] indices, ScenePaletteEntry[] palette,
        string pngSha256)
    {
        Width = width;
        Height = height;
        _indices = indices;
        Palette = Array.AsReadOnly(palette);
        PngSha256 = pngSha256;
    }

    /// <summary>The width in texels.</summary>
    public int Width { get; }

    /// <summary>The height in texels.</summary>
    public int Height { get; }

    /// <summary>The row-major indices, top row first.</summary>
    public ReadOnlySpan<byte> Indices => _indices;

    /// <summary>The PLTE entries with tRNS alpha (255 where tRNS is absent or shorter).</summary>
    public IReadOnlyList<ScenePaletteEntry> Palette { get; }

    /// <summary>The lowercase hexadecimal SHA-256 of the PNG bytes.</summary>
    public string PngSha256 { get; }

    /// <summary>Reads one index.</summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row, top first.</param>
    /// <returns>The index.</returns>
    public int IndexAt(int x, int y)
    {
        return _indices[y * Width + x];
    }

    /// <summary>Decodes a palettized PNG to its raw indices.</summary>
    /// <param name="png">The complete PNG bytes.</param>
    /// <returns>The decoded image.</returns>
    /// <exception cref="InvalidDataException">The bytes are not an admitted palettized PNG.</exception>
    public static ScenePaletteIndexImage Decode(ReadOnlySpan<byte> png)
    {
        if (png.Length < Signature.Length || !png[..Signature.Length].SequenceEqual(Signature))
        {
            throw new InvalidDataException("The image is not a PNG.");
        }

        var position = Signature.Length;
        int width = 0, height = 0, depth = 0;
        var header = false;
        ScenePaletteEntry[]? palette = null;
        byte[]? alpha = null;
        using var compressed = new MemoryStream();
        var ended = false;
        while (!ended)
        {
            if (png.Length - position < 12)
            {
                throw new InvalidDataException("A PNG chunk is truncated.");
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(png[position..]);
            if (length > int.MaxValue || length > (uint)(png.Length - position - 12))
            {
                throw new InvalidDataException("A PNG chunk is truncated.");
            }

            var type = png.Slice(position + 4, 4);
            var data = png.Slice(position + 8, (int)length);
            var crc = BinaryPrimitives.ReadUInt32BigEndian(png[(position + 8 + (int)length)..]);
            if (Crc(png.Slice(position + 4, 4 + (int)length)) != crc)
            {
                throw new InvalidDataException("A PNG chunk's CRC does not match.");
            }

            position += 12 + (int)length;
            if (type.SequenceEqual("IHDR"u8))
            {
                if (header || data.Length != 13)
                {
                    throw new InvalidDataException("The PNG header is malformed.");
                }

                header = true;
                width = checked((int)BinaryPrimitives.ReadUInt32BigEndian(data));
                height = checked((int)BinaryPrimitives.ReadUInt32BigEndian(data[4..]));
                depth = data[8];
                if (width < 1 || height < 1 || (long)width * height > MaximumPixels)
                {
                    throw new InvalidDataException("The PNG's size is outside the admitted range.");
                }

                if (data[9] != 3)
                {
                    throw new InvalidDataException("A palette index image must be palettized (color type 3).");
                }

                if (depth is not (1 or 2 or 4 or 8))
                {
                    throw new InvalidDataException("The palette bit depth is invalid.");
                }

                if (data[10] != 0 || data[11] != 0)
                {
                    throw new InvalidDataException("The PNG compression or filter method is invalid.");
                }

                if (data[12] != 0)
                {
                    throw new InvalidDataException("Adam7-interlaced palette images are refused.");
                }
            }
            else if (!header)
            {
                throw new InvalidDataException("The PNG header must come first.");
            }
            else if (type.SequenceEqual("PLTE"u8))
            {
                if (palette is not null || data.Length == 0 || data.Length % 3 != 0 || data.Length > 768)
                {
                    throw new InvalidDataException("The PNG palette is malformed.");
                }

                palette = new ScenePaletteEntry[data.Length / 3];
                for (var index = 0; index < palette.Length; index++)
                {
                    palette[index] =
                        new ScenePaletteEntry(data[index * 3], data[index * 3 + 1], data[index * 3 + 2], 255);
                }
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                alpha = data.ToArray();
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                compressed.Write(data);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                ended = true;
            }
        }

        if (palette is null)
        {
            throw new InvalidDataException("A palettized PNG needs a palette.");
        }

        if (alpha is not null)
        {
            if (alpha.Length > palette.Length)
            {
                throw new InvalidDataException("The PNG tRNS is longer than its palette.");
            }

            for (var index = 0; index < alpha.Length; index++)
            {
                palette[index] = palette[index] with { A = alpha[index] };
            }
        }

        var stride = (width * depth + 7) / 8;
        var raw = new byte[checked((long)(stride + 1) * height)];
        compressed.Position = 0;
        using (var inflater = new ZLibStream(compressed, CompressionMode.Decompress))
        {
            var read = 0;
            while (read < raw.Length)
            {
                var count = inflater.Read(raw, read, raw.Length - read);
                if (count == 0)
                {
                    throw new InvalidDataException("The PNG image data is truncated.");
                }

                read += count;
            }

            if (inflater.ReadByte() >= 0)
            {
                throw new InvalidDataException("The PNG image data is longer than its size.");
            }
        }

        var indices = new byte[(long)width * height];
        var previous = new byte[stride];
        var current = new byte[stride];
        var bytesPerPixel = Math.Max(1, depth / 8);
        for (var y = 0; y < height; y++)
        {
            var row = raw.AsSpan(y * (stride + 1), stride + 1);
            Unfilter(row[0], row[1..], current, previous, bytesPerPixel);
            for (var x = 0; x < width; x++)
            {
                var bit = x * depth;
                var value = depth == 8
                    ? current[x]
                    : (current[bit >> 3] >> (8 - depth - (bit & 7))) & ((1 << depth) - 1);
                if (value >= palette.Length)
                {
                    throw new InvalidDataException("A PNG index is outside its palette.");
                }

                indices[(long)y * width + x] = (byte)value;
            }

            (previous, current) = (current, previous);
        }

        return new ScenePaletteIndexImage(width, height, indices, palette,
            Convert.ToHexStringLower(SHA256.HashData(png)));
    }

    /// <summary>Encodes an 8-bit palettized PNG (filter 0 on every row) whose indices are kept exactly.</summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="indices">The row-major indices.</param>
    /// <param name="palette">One to 256 entries; alpha below 255 writes tRNS.</param>
    /// <returns>The PNG bytes.</returns>
    /// <exception cref="ArgumentException">The sizes do not agree or an index is outside the palette.</exception>
    public static byte[] EncodePng(int width, int height, ReadOnlySpan<byte> indices,
        IReadOnlyList<ScenePaletteEntry> palette)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(palette);
        if (indices.Length != (long)width * height)
        {
            throw new ArgumentException("The index count is wrong.", nameof(indices));
        }

        if (palette.Count is < 1 or > 256)
        {
            throw new ArgumentException("A palette has 1 to 256 entries.", nameof(palette));
        }

        foreach (var index in indices)
        {
            if (index >= palette.Count)
            {
                throw new ArgumentException("An index is outside the palette.", nameof(indices));
            }
        }

        using var output = new MemoryStream();
        output.Write(Signature);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header[4..], (uint)height);
        header[8] = 8;
        header[9] = 3;
        WriteChunk(output, "IHDR"u8, header);
        var plte = new byte[palette.Count * 3];
        var transparent = -1;
        for (var index = 0; index < palette.Count; index++)
        {
            plte[index * 3] = palette[index].R;
            plte[index * 3 + 1] = palette[index].G;
            plte[index * 3 + 2] = palette[index].B;
            if (palette[index].A != 255)
            {
                transparent = index;
            }
        }

        WriteChunk(output, "PLTE"u8, plte);
        if (transparent >= 0)
        {
            var trns = new byte[transparent + 1];
            for (var index = 0; index < trns.Length; index++)
            {
                trns[index] = palette[index].A;
            }

            WriteChunk(output, "tRNS"u8, trns);
        }

        using var compressed = new MemoryStream();
        using (var deflater = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            for (var y = 0; y < height; y++)
            {
                deflater.WriteByte(0);
                deflater.Write(indices.Slice(y * width, width));
            }
        }

        WriteChunk(output, "IDAT"u8, compressed.ToArray());
        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    /// <summary>Reverses one row's filter in place into the current row.</summary>
    /// <param name="filter">The filter type.</param>
    /// <param name="row">The filtered bytes.</param>
    /// <param name="current">The unfiltered destination.</param>
    /// <param name="previous">The previous unfiltered row (zero above the first).</param>
    /// <param name="bpp">Bytes per complete pixel, at least one.</param>
    /// <exception cref="InvalidDataException">The filter type is unknown.</exception>
    private static void Unfilter(byte filter, ReadOnlySpan<byte> row, Span<byte> current, ReadOnlySpan<byte> previous,
        int bpp)
    {
        for (var i = 0; i < row.Length; i++)
        {
            int left = i >= bpp ? current[i - bpp] : 0;
            int up = previous[i];
            int upLeft = i >= bpp ? previous[i - bpp] : 0;
            current[i] = filter switch
            {
                0 => row[i],
                1 => (byte)(row[i] + left),
                2 => (byte)(row[i] + up),
                3 => (byte)(row[i] + ((left + up) >> 1)),
                4 => (byte)(row[i] + Paeth(left, up, upLeft)),
                _ => throw new InvalidDataException("A PNG row filter is unknown.")
            };
        }
    }

    /// <summary>The Paeth predictor.</summary>
    /// <param name="a">Left.</param>
    /// <param name="b">Up.</param>
    /// <param name="c">Upper left.</param>
    /// <returns>The prediction.</returns>
    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
        {
            return a;
        }

        return pb <= pc ? b : c;
    }

    /// <summary>Writes one chunk with its CRC.</summary>
    /// <param name="output">The stream.</param>
    /// <param name="type">The four-byte type.</param>
    /// <param name="data">The data.</param>
    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(word, (uint)data.Length);
        output.Write(word);
        var body = new byte[4 + data.Length];
        type.CopyTo(body);
        data.CopyTo(body.AsSpan(4));
        output.Write(body);
        BinaryPrimitives.WriteUInt32BigEndian(word, Crc(body));
        output.Write(word);
    }

    /// <summary>The PNG CRC-32 (ISO 3309, reflected 0xEDB88320).</summary>
    /// <param name="bytes">The chunk type and data.</param>
    /// <returns>The CRC.</returns>
    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in bytes)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>Builds the CRC table.</summary>
    /// <returns>The table.</returns>
    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (var n = 0u; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}
