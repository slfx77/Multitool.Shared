using System.Buffers.Binary;
using System.IO.Compression;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Authors independent sixteen-bit PNG and DDS containers without using production image encoders.</summary>
internal static class Rgba16DdsFixture
{
    /// <summary>Writes exact source samples with filter-zero rows and optional original-domain transparency.</summary>
    /// <param name="width">The source width.</param>
    /// <param name="height">The source height.</param>
    /// <param name="color">PNG color type zero, two, four or six.</param>
    /// <param name="depth">Eight or sixteen stored bits per channel.</param>
    /// <param name="samples">Interleaved original integer samples.</param>
    /// <param name="transparent">Optional grayscale or RGB transparent marker samples.</param>
    /// <returns>A PNG containing the exact big-endian source samples and independently calculated CRCs.</returns>
    internal static byte[] Png(int width, int height, int color, int depth, ushort[] samples,
        ushort[]? transparent = null)
    {
        var channels = color switch
        {
            0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new ArgumentOutOfRangeException(nameof(color))
        };
        var channelBytes = depth / 8;
        var rowBytes = width * channels * channelBytes + 1;
        var filtered = new byte[height * rowBytes];
        for (var index = 0; index < samples.Length; index++)
        {
            var offset = index / (width * channels) * rowBytes + 1 + index % (width * channels) * channelBytes;
            if (depth == 16)
            {
                BinaryPrimitives.WriteUInt16BigEndian(filtered.AsSpan(offset, 2), samples[index]);
            }
            else
            {
                filtered[offset] = checked((byte)samples[index]);
            }
        }

        using var output = new MemoryStream();
        output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = (byte)depth;
        header[9] = (byte)color;
        Chunk(output, "IHDR"u8, header);
        if (transparent is not null)
        {
            var marker = new byte[transparent.Length * 2];
            for (var index = 0; index < transparent.Length; index++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(marker.AsSpan(index * 2, 2), transparent[index]);
            }

            Chunk(output, "tRNS"u8, marker);
        }

        using var compressed = new MemoryStream();
        using (var compressor = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            compressor.Write(filtered);
        }

        Chunk(output, "IDAT"u8, compressed.ToArray());
        Chunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    /// <summary>Writes an independent canonical two-dimensional DX10 UNORM DDS with the supplied authored levels.</summary>
    /// <param name="width">Base width.</param>
    /// <param name="height">Base height.</param>
    /// <param name="levels">Exact RGBA ushort values for each authored level, without generating missing tails.</param>
    /// <returns>DXGI format eleven, straight-alpha storage with tight eight-byte pixels.</returns>
    internal static byte[] Dds(int width, int height, params ushort[][] levels)
    {
        var output = new byte[148 + levels.Sum(static level => level.Length * 2)];
        Put(output, 0, 0x20534444);
        Put(output, 4, 124);
        Put(output, 8, levels.Length > 1 ? 0x2100fu : 0x100fu);
        Put(output, 12, (uint)height);
        Put(output, 16, (uint)width);
        Put(output, 20, (uint)width * 8);
        Put(output, 28, (uint)levels.Length);
        Put(output, 76, 32);
        Put(output, 80, 4);
        Put(output, 84, 0x30315844);
        Put(output, 108, levels.Length > 1 ? 0x401008u : 0x1000u);
        Put(output, 128, 11);
        Put(output, 132, 3);
        Put(output, 140, 1);
        Put(output, 144, 1);
        var offset = 148;
        foreach (var level in levels)
        {
            LittleEndian(level).CopyTo(output, offset);
            offset += level.Length * 2;
        }

        return output;
    }

    /// <summary>Writes explicit little-endian integer channel bytes independently of machine byte order.</summary>
    /// <param name="samples">Source channels in storage order.</param>
    /// <returns>The exact unsigned sixteen-bit representation.</returns>
    internal static byte[] LittleEndian(ushort[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (var index = 0; index < samples.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(index * 2, 2), samples[index]);
        }

        return bytes;
    }

    /// <summary>Replaces a fixture field to construct malformed or unsupported DDS layouts.</summary>
    /// <param name="bytes">Mutable fixture bytes.</param>
    /// <param name="offset">The header field offset.</param>
    /// <param name="value">The exact little-endian field value.</param>
    internal static void Put(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset, 4), value);
    }

    /// <summary>Writes one PNG chunk with a locally calculated CRC rather than using the production encoder.</summary>
    /// <param name="output">Fixture stream.</param>
    /// <param name="type">The four ASCII type bytes.</param>
    /// <param name="payload">Exact chunk payload.</param>
    private static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
    {
        Span<byte> field = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(field, payload.Length);
        output.Write(field);
        output.Write(type);
        output.Write(payload);
        var crc = uint.MaxValue;
        foreach (var value in type)
        {
            crc = AddCrc(crc, value);
        }

        foreach (var value in payload)
        {
            crc = AddCrc(crc, value);
        }

        BinaryPrimitives.WriteUInt32BigEndian(field, crc ^ uint.MaxValue);
        output.Write(field);
    }

    /// <summary>Calculates eight CRC polynomial steps for one fixture byte.</summary>
    /// <param name="crc">The running inverted CRC state.</param>
    /// <param name="value">The next source byte.</param>
    /// <returns>The updated checksum state.</returns>
    private static uint AddCrc(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++)
        {
            crc = (crc & 1) != 0 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
        }

        return crc;
    }
}
