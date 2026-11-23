using System.Buffers.Binary;
using System.Text;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Authors small RIFF fixtures independently of the production metadata parser or exporter.</summary>
internal static class PcmWaveFixture
{
    /// <summary>Writes the four-byte container kind, declared extent and WAVE form without allocating its body.</summary>
    public static byte[] Header(uint bodyBytes)
    {
        var bytes = new byte[12];
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), bodyBytes);
        "WAVE"u8.CopyTo(bytes.AsSpan(8));
        return bytes;
    }

    /// <summary>Writes one chunk header with an independently declared body length.</summary>
    public static byte[] ChunkHeader(string kind, uint length)
    {
        var bytes = new byte[8];
        Encoding.ASCII.GetBytes(kind).CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), length);
        return bytes;
    }

    /// <summary>Creates standard tightly packed WAVE format fields, with optional zero extension bytes.</summary>
    public static byte[] Format(ushort tag = 1, ushort bits = 16, ushort channels = 1, uint rate = 8000,
        int length = 16)
    {
        var bytes = new byte[length];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, tag);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), channels);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), rate);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), rate * channels * (uint)(bits / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(12), (ushort)(channels * (bits / 8)));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(14), bits);
        return bytes;
    }

    /// <summary>Builds one small chunk, adding a nonzero alignment pad to verify that padding is not sample data.</summary>
    public static byte[] Chunk(string kind, byte[] payload)
    {
        var bytes = new byte[8 + payload.Length + (payload.Length & 1)];
        ChunkHeader(kind, (uint)payload.Length).CopyTo(bytes, 0);
        payload.CopyTo(bytes, 8);
        if ((payload.Length & 1) != 0)
        {
            bytes[^1] = 0xA5;
        }

        return bytes;
    }

    /// <summary>Combines small independently authored chunks under one exact RIFF extent.</summary>
    public static byte[] Container(params byte[][] chunks)
    {
        var length = chunks.Sum(chunk => chunk.Length);
        var bytes = new byte[12 + length];
        Header((uint)(4 + length)).CopyTo(bytes, 0);
        var offset = 12;
        foreach (var chunk in chunks)
        {
            chunk.CopyTo(bytes, offset);
            offset += chunk.Length;
        }

        return bytes;
    }

    /// <summary>Creates a minimal four-byte frame-count fact chunk, optionally followed by ignored metadata.</summary>
    public static byte[] Fact(uint frames, int extraBytes = 0)
    {
        var bytes = new byte[4 + extraBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, frames);
        return Chunk("fact", bytes);
    }
}
