using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Builds independent ordinary-WAVE byte fixtures and owns one bounded test output directory.</summary>
internal sealed class WavePassthroughFixture : IDisposable
{
    /// <summary>Creates an isolated temporary directory containing only this test's generated outputs.</summary>
    internal WavePassthroughFixture()
    {
        DirectoryPath = Path.Combine(Path.GetTempPath(), "MultitoolWavePass-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
    }

    /// <summary>Gets the exact directory owned by this fixture.</summary>
    internal string DirectoryPath { get; }

    /// <summary>Gets the planned WAV path without creating a source or output file.</summary>
    internal string Destination => Path.Combine(DirectoryPath, "result.wav");

    /// <summary>Removes this fixture's generated output and any failed staging remnants.</summary>
    public void Dispose()
    {
        Directory.Delete(DirectoryPath, true);
    }

    /// <summary>Builds a RIFF header, supplied pre-data chunks, one data chunk and an uninterpreted suffix.</summary>
    /// <param name="beforeData">Complete caller-authored chunks before the first data chunk.</param>
    /// <param name="samples">The exact declared first-data bytes.</param>
    /// <param name="suffix">Original trailing bytes, deliberately not interpreted or automatically padded.</param>
    /// <returns>The independently constructed complete container bytes.</returns>
    internal static byte[] Wave(byte[] beforeData, byte[] samples, byte[]? suffix = null)
    {
        var tail = suffix ?? [];
        var result = new byte[checked(20 + beforeData.Length + samples.Length + tail.Length)];
        "RIFF"u8.CopyTo(result);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), checked((uint)(result.Length - 8)));
        "WAVE"u8.CopyTo(result.AsSpan(8));
        beforeData.CopyTo(result, 12);
        var offset = 12 + beforeData.Length;
        "data"u8.CopyTo(result.AsSpan(offset));
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset + 4), checked((uint)samples.Length));
        samples.CopyTo(result, offset + 8);
        tail.CopyTo(result, offset + 8 + samples.Length);
        return result;
    }

    /// <summary>Builds an ordinary 16-byte format declaration with optional unexamined extension bytes.</summary>
    /// <param name="tag">The caller's exact PCM, compressed or extensible format tag.</param>
    /// <param name="extraBytes">Number of independently patterned extension bytes.</param>
    /// <returns>A word-padded format chunk with mono 22050 Hz metadata and 16-bit sample declaration.</returns>
    internal static byte[] Format(ushort tag = 1, int extraBytes = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(extraBytes);
        var payload = Pattern(checked(16 + extraBytes));
        BinaryPrimitives.WriteUInt16LittleEndian(payload, tag);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(2), 1);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4), 22050);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(8), 44100);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(12), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(14), 16);
        return Chunk("fmt "u8, payload);
    }

    /// <summary>Builds one independent RIFF chunk with an explicit optional alignment byte.</summary>
    /// <param name="identifier">Exactly four raw chunk identifier bytes.</param>
    /// <param name="payload">The original chunk payload.</param>
    /// <param name="pad">Whether odd payloads receive the RIFF alignment byte.</param>
    /// <returns>The chunk header, unchanged payload and optional alignment byte.</returns>
    internal static byte[] Chunk(ReadOnlySpan<byte> identifier, ReadOnlySpan<byte> payload, bool pad = true)
    {
        if (identifier.Length != 4)
        {
            throw new ArgumentException("A fixture chunk identifier has four bytes.", nameof(identifier));
        }

        var padding = pad ? payload.Length & 1 : 0;
        var result = new byte[checked(8 + payload.Length + padding)];
        identifier.CopyTo(result);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), checked((uint)payload.Length));
        payload.CopyTo(result.AsSpan(8));
        if (padding != 0)
        {
            result[^1] = 0x5A;
        }

        return result;
    }

    /// <summary>Concatenates bounded authored test chunks without using a production parser or exporter.</summary>
    /// <param name="parts">The independent fixture pieces in their original order.</param>
    /// <returns>The complete copied fixture byte sequence.</returns>
    internal static byte[] Join(params byte[][] parts)
    {
        var result = new byte[parts.Sum(static part => part.Length)];
        var offset = 0;
        foreach (var part in parts)
        {
            part.CopyTo(result, offset);
            offset += part.Length;
        }

        return result;
    }

    /// <summary>Generates deterministic nonzero fixture bytes so lost or rewritten metadata is observable.</summary>
    /// <param name="length">The bounded fixture byte count.</param>
    /// <returns>Patterned original bytes.</returns>
    internal static byte[] Pattern(int length)
    {
        var result = new byte[length];
        for (var index = 0; index < length; index++)
        {
            result[index] = unchecked((byte)(index * 17 + 13));
        }

        return result;
    }

    /// <summary>Builds named malformed container fixtures from explicit independent byte declarations.</summary>
    /// <param name="kind">The header, metadata, range or alignment violation to exercise.</param>
    /// <returns>The exact malformed source bytes.</returns>
    internal static byte[] Invalid(string kind)
    {
        var wave = Wave(Format(), [1, 2, 3, 4]);
        switch (kind)
        {
            case "header": wave[0] = (byte)'X'; break;
            case "no-format": return Wave([], [1, 2]);
            case "short-format": return Wave(Chunk("fmt "u8, new byte[15]), [1, 2]);
            case "missing-format-padding":
                var format = Format(extraBytes: 1);
                return Wave(format[..^1], [1, 2]);
            case "incomplete-unknown":
                wave = Wave(Join(Chunk("JUNK"u8, [1, 2]), Format()), [1, 2]);
                BinaryPrimitives.WriteUInt32LittleEndian(wave.AsSpan(16), uint.MaxValue);
                break;
            case "empty-data": return Wave(Format(), []);
            case "zero-tag": BinaryPrimitives.WriteUInt16LittleEndian(wave.AsSpan(20), 0); break;
            case "zero-channels": BinaryPrimitives.WriteUInt16LittleEndian(wave.AsSpan(22), 0); break;
            case "negative-rate": BinaryPrimitives.WriteUInt32LittleEndian(wave.AsSpan(24), 0x80000000); break;
            case "zero-alignment": BinaryPrimitives.WriteUInt16LittleEndian(wave.AsSpan(32), 0); break;
            case "short-data": BinaryPrimitives.WriteUInt32LittleEndian(wave.AsSpan(40), 5); break;
            case "riff-before-data": BinaryPrimitives.WriteUInt32LittleEndian(wave.AsSpan(4), 35); break;
            case "riff-after-eof":
                BinaryPrimitives.WriteUInt32LittleEndian(wave.AsSpan(4), (uint)wave.Length - 7); break;
            default: throw new ArgumentException("Unknown malformed fixture.", nameof(kind));
        }

        return wave;
    }
}
