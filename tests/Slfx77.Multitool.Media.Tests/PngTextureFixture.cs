// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Wraps independently authored PNG samples in literal APNG controls without invoking an image encoder.</summary>
internal static class PngTextureFixture
{
    /// <summary>Authors full-canvas default and animation images from exact filter-zero samples.</summary>
    /// <param name="width">The full canvas width.</param>
    /// <param name="height">The full canvas height.</param>
    /// <param name="color">The PNG color type.</param>
    /// <param name="depth">Eight or sixteen bits per sample.</param>
    /// <param name="samples">Exact row-major source samples, reused independently in every physical frame.</param>
    /// <param name="animateRoot">Whether the default image participates in animation.</param>
    /// <param name="animationFrames">The exact acTL frame count, excluding an unanimated default image.</param>
    /// <param name="transparent">Optional original-domain transparent grayscale or RGB samples.</param>
    /// <param name="adam7">Uses independently arranged Adam7 passes for a two-by-two canvas.</param>
    /// <param name="corruptPhysicalFrame">Optional zero-based image whose compressed bytes are deliberately invalid.</param>
    /// <param name="idatPayloadBytes">Maximum literal IDAT payload length, for valid fragmentation cases.</param>
    /// <returns>A complete literal PNG/APNG container.</returns>
    internal static byte[] Create(int width, int height, int color, int depth, ushort[] samples,
        bool animateRoot = true, int animationFrames = 1, ushort[]? transparent = null, bool adam7 = false,
        int corruptPhysicalFrame = -1, int idatPayloadBytes = int.MaxValue)
    {
        var ordinary = Rgba16DdsFixture.Png(width, height, color, depth, samples, transparent);
        var chunks = Chunks(ordinary).ToArray();
        var header = chunks[0].Data.ToArray();
        var compressed = chunks.Single(chunk => chunk.Type == "IDAT").Data;
        if (adam7)
        {
            if (width != 2 || height != 2)
            {
                throw new ArgumentException("The Adam7 fixture is exactly two by two.");
            }

            header[12] = 1;
            var channels = color switch { 0 => 1, 2 => 3, 4 => 2, _ => 4 };
            using var filtered = new MemoryStream();
            // The only nonempty passes of a 2x2 canvas are (0,0), (1,0), and the full second row.
            foreach (var pixels in new[] { new[] { 0 }, new[] { 1 }, new[] { 2, 3 } })
            {
                filtered.WriteByte(0);
                foreach (var pixel in pixels)
                {
                    for (var channel = 0; channel < channels; channel++)
                    {
                        var value = samples[pixel * channels + channel];
                        if (depth == 16)
                        {
                            filtered.WriteByte((byte)(value >> 8));
                        }

                        filtered.WriteByte((byte)value);
                    }
                }
            }

            using var packed = new MemoryStream();
            using (var zlib = new ZLibStream(packed, CompressionLevel.SmallestSize, true))
            {
                zlib.Write(filtered.ToArray());
            }

            compressed = packed.ToArray();
        }

        using var output = new MemoryStream();
        output.Write(ordinary.AsSpan(0, 8));
        WriteChunk(output, "IHDR", header);
        foreach (var chunk in chunks.Where(chunk => chunk.Type == "tRNS"))
        {
            WriteChunk(output, chunk.Type, chunk.Data);
        }

        var declaration = new byte[8];
        BinaryPrimitives.WriteInt32BigEndian(declaration, animationFrames);
        WriteChunk(output, "acTL", declaration);
        uint sequence = 0;
        if (animateRoot)
        {
            WriteChunk(output, "fcTL", Control(sequence++, width, height));
        }

        if (corruptPhysicalFrame == 0)
        {
            WriteChunk(output, "IDAT", [1, 2, 3]);
        }
        else
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idatPayloadBytes);
            for (var offset = 0;
                 offset < compressed.Length;
                 offset += Math.Min(idatPayloadBytes, compressed.Length - offset))
            {
                WriteChunk(output, "IDAT",
                    compressed.AsSpan(offset, Math.Min(idatPayloadBytes, compressed.Length - offset)).ToArray());
            }
        }

        var physicalFrames = animationFrames + (animateRoot ? 0 : 1);
        for (var physical = 1; physical < physicalFrames; physical++)
        {
            WriteChunk(output, "fcTL", Control(sequence++, width, height));
            var data = new byte[4 + (corruptPhysicalFrame == physical ? 3 : compressed.Length)];
            BinaryPrimitives.WriteUInt32BigEndian(data, sequence++);
            (corruptPhysicalFrame == physical ? new byte[] { 1, 2, 3 } : compressed).CopyTo(data, 4);
            WriteChunk(output, "fdAT", data);
        }

        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Alters only one authored CRC; payload and all other fields stay intact.</summary>
    /// <param name="png">The owned fixture to change.</param>
    /// <param name="type">The exact four-character chunk type.</param>
    internal static void CorruptCrc(byte[] png, string type)
    {
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            if (Encoding.ASCII.GetString(png, offset + 4, 4) == type)
            {
                png[offset + 8 + length] ^= 1;
                return;
            }

            offset += length + 12;
        }

        throw new ArgumentException("Fixture has no requested chunk.", nameof(type));
    }

    /// <summary>Returns literal authored chunk payloads for fixture composition only.</summary>
    /// <param name="png">The independent complete static fixture.</param>
    /// <returns>The exact ordered chunk payloads.</returns>
    private static IEnumerable<(string Type, byte[] Data)> Chunks(byte[] png)
    {
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            yield return (Encoding.ASCII.GetString(png, offset + 4, 4), png.AsSpan(offset + 8, length).ToArray());
            offset += length + 12;
        }
    }

    /// <summary>Creates an independent full-canvas SOURCE frame, including literal delay/disposal fields.</summary>
    /// <param name="sequence">The required APNG sequence number.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="height">The frame height.</param>
    /// <returns>The exact fcTL payload.</returns>
    private static byte[] Control(uint sequence, int width, int height)
    {
        var bytes = new byte[26];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, sequence);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(4), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(8), height);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(22), 60);
        return bytes;
    }

    /// <summary>Serializes literal fields with an independent bitwise PNG CRC.</summary>
    /// <param name="output">The fixture output.</param>
    /// <param name="type">The exact four-character chunk name.</param>
    /// <param name="data">The literal payload.</param>
    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> field = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(field, data.Length);
        output.Write(field);
        var name = Encoding.ASCII.GetBytes(type);
        output.Write(name);
        output.Write(data);
        var crc = uint.MaxValue;
        foreach (var value in name.Concat(data))
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320U);
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian(field, ~crc);
        output.Write(field);
    }
}
