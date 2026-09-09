using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Exports any normalized audio source to PCM16 WAVE with bounded memory.</summary>
public static class WaveExporter
{
    /// <summary>Writes interleaved PCM16 WAVE and patches its lengths after streaming completes.</summary>
    /// <param name="source">The normalized PCM source, retained by the caller.</param>
    /// <param name="output">A writable, seekable stream retained by the caller.</param>
    /// <param name="cancellationToken">Cancels conversion between blocks.</param>
    /// <returns>The number of audio frames written.</returns>
    public static async Task<long> ExportAsync(IAudioSource source, Stream output,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite || !output.CanSeek)
        {
            throw new ArgumentException("WAVE output must be writable and seekable.", nameof(output));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(source.SampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(source.Channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(source.Channels, 32);
        var channels = source.Channels;
        var byteRate = checked((uint)source.SampleRate * (uint)channels * 2);
        var origin = output.Position;
        var header = new byte[44];
        "RIFF"u8.CopyTo(header);
        "WAVEfmt "u8.CopyTo(header.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(22), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(24), (uint)source.SampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(28), byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(32), (ushort)(channels * 2));
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(34), 16);
        "data"u8.CopyTo(header.AsSpan(36));
        await output.WriteAsync(header, cancellationToken).ConfigureAwait(false);

        var samples = new float[4096 * channels];
        var pcm = new byte[samples.Length * 2];
        long totalSamples = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = await source.ReadAsync(samples, cancellationToken).ConfigureAwait(false);
            if (count < 0 || count > samples.Length || count % channels != 0)
            {
                throw new InvalidDataException("The decoder returned an invalid PCM sample count.");
            }

            if (count == 0)
            {
                break;
            }

            totalSamples += count;
            if (totalSamples * 2 > uint.MaxValue - 36)
            {
                throw new InvalidDataException("PCM output exceeds the RIFF WAVE size limit.");
            }

            ConvertSamples(samples, pcm, count);
            await output.WriteAsync(pcm.AsMemory(0, count * 2), cancellationToken).ConfigureAwait(false);
        }

        var end = output.Position;
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), checked((uint)(totalSamples * 2 + 36)));
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), checked((uint)(totalSamples * 2)));
        output.Position = origin;
        await output.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        output.Position = end;
        return totalSamples / channels;
    }

    /// <summary>Clips finite normalized samples to little-endian PCM16, replacing nonfinite samples with silence.</summary>
    private static void ConvertSamples(float[] samples, byte[] pcm, int count)
    {
        for (var index = 0; index < count; index++)
        {
            var sample = float.IsFinite(samples[index]) ? Math.Clamp(samples[index], -1f, 1f) : 0f;
            var value = (short)MathF.Round(sample * (sample < 0f ? 32768f : 32767f));
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(index * 2), value);
        }
    }
}
