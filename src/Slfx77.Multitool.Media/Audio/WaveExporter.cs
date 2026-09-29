using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Writes normalized PCM16 or exact finite source-PCM loops through one WAVE header implementation.</summary>
public static class WaveExporter
{
    /// <summary>RIFF/WAVE header, a standard 16-byte PCM format chunk and the data-chunk header.</summary>
    internal const int PcmHeaderLength = 44;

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
            throw new ArgumentException("WAVE output must be writable and seekable.", nameof(output));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(source.SampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(source.Channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(source.Channels, 32);
        var channels = source.Channels;
        var byteRate = checked((uint)source.SampleRate * (uint)channels * 2);
        var origin = output.Position;
        var header = new byte[PcmHeaderLength];
        WriteHeader(header, new PcmWaveFormat((ushort)channels, (uint)source.SampleRate,
            byteRate, (ushort)(channels * 2), 16), 0, 0);
        await output.WriteAsync(header, cancellationToken).ConfigureAwait(false);

        var samples = new float[4096 * channels];
        var pcm = new byte[samples.Length * 2];
        long totalSamples = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = await source.ReadAsync(samples, cancellationToken).ConfigureAwait(false);
            if (count < 0 || count > samples.Length || count % channels != 0)
                throw new InvalidDataException("The decoder returned an invalid PCM sample count.");

            if (count == 0) break;

            totalSamples += count;
            if (totalSamples * 2 > uint.MaxValue - 36)
                throw new InvalidDataException("PCM output exceeds the RIFF WAVE size limit.");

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

    /// <summary>Splices exact original PCM frames into an independently owned finite WAVE payload.</summary>
    /// <param name="plan">Prevalidated format, source extent and half-open loop bounds.</param>
    /// <param name="payload">Borrowed source payload, with offsets measured from its beginning.</param>
    /// <returns>The prefix and repeated loop, with the original integer-PCM format and a zero alignment byte when needed.</returns>
    /// <exception cref="ArgumentNullException">The plan is null.</exception>
    /// <exception cref="EndOfStreamException">The captured data extent exceeds the supplied payload.</exception>
    /// <exception cref="OverflowException">The result or source range exceeds managed array addressing.</exception>
    /// <remarks>
    ///     This convenience API necessarily owns the complete result. Use <see cref="WriteLoopAsync" />
    ///     for bounded streaming. Loop metadata and the original post-loop tail are not copied into the finite output.
    /// </remarks>
    public static byte[] RenderLoop(PcmWaveLoopPlan plan, ReadOnlySpan<byte> payload)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (checked(plan.SourceDataOffset + plan.SourceDataLength) > payload.Length)
            throw new EndOfStreamException("The captured WAVE data extent exceeds its source.");
        var data = payload.Slice(checked((int)plan.SourceDataOffset), checked((int)plan.SourceDataLength));
        var loopStart = checked((int)plan.LoopStartByteOffset);
        var loopEnd = checked((int)plan.LoopEndByteOffset);
        var output = new byte[checked((int)plan.FileByteLength)];
        WriteHeader(output, plan.Format, checked((uint)plan.AudioByteLength), checked((uint)(plan.FileByteLength - 8)));
        data[..loopEnd].CopyTo(output.AsSpan(PcmHeaderLength));
        var position = PcmHeaderLength + loopEnd;
        for (var index = 0; index < plan.Repeats; index++)
        {
            data[loopStart..loopEnd].CopyTo(output.AsSpan(position));
            position += loopEnd - loopStart;
        }

        return output;
    }

    /// <summary>Writes the same finite PCM loop with one bounded buffer, preserving source sample bits and format fields.</summary>
    /// <param name="plan">Checked source-relative ranges, frame layout and finite repeat count.</param>
    /// <param name="borrowedSeekablePayload">
    ///     Readable, seekable input retained by the caller; plan offsets begin at its
    ///     incoming position.
    /// </param>
    /// <param name="borrowedOutput">A distinct writable destination, appended sequentially without seeking.</param>
    /// <param name="cancellationToken">Cancels admission and every bounded read/write boundary.</param>
    /// <returns>Completion after writing all data/padding and restoring the input's original position.</returns>
    /// <exception cref="ArgumentNullException">The plan or either stream is null.</exception>
    /// <exception cref="ArgumentException">Stream capabilities are insufficient, or both references name the same stream.</exception>
    /// <exception cref="EndOfStreamException">
    ///     The source is shorter than its captured extent or becomes truncated during
    ///     reading.
    /// </exception>
    /// <exception cref="OverflowException">An absolute stream offset exceeds Int64.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was observed.</exception>
    /// <remarks>
    ///     Neither stream is flushed or disposed. Reads use at most 64 KiB. A failure after output begins
    ///     leaves a partial destination for its existing staged-file owner to discard; this method does not publish files.
    /// </remarks>
    public static async Task WriteLoopAsync(PcmWaveLoopPlan plan, Stream borrowedSeekablePayload,
        Stream borrowedOutput, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(borrowedSeekablePayload);
        ArgumentNullException.ThrowIfNull(borrowedOutput);
        cancellationToken.ThrowIfCancellationRequested();
        if (!borrowedSeekablePayload.CanRead || !borrowedSeekablePayload.CanSeek)
            throw new ArgumentException("Loop input must be readable and seekable.", nameof(borrowedSeekablePayload));
        if (!borrowedOutput.CanWrite || ReferenceEquals(borrowedSeekablePayload, borrowedOutput))
            throw new ArgumentException("Loop output must be a distinct writable stream.", nameof(borrowedOutput));
        var incomingPosition = borrowedSeekablePayload.Position;
        try
        {
            var dataStart = checked(incomingPosition + plan.SourceDataOffset);
            if (incomingPosition < 0 || checked(dataStart + plan.SourceDataLength) > borrowedSeekablePayload.Length)
                throw new EndOfStreamException("The captured WAVE data extent exceeds its source.");
            cancellationToken.ThrowIfCancellationRequested();
            var buffer = new byte[64 * 1024];
            WriteHeader(buffer, plan.Format, checked((uint)plan.AudioByteLength),
                checked((uint)(plan.FileByteLength - 8)));
            await borrowedOutput.WriteAsync(buffer.AsMemory(0, PcmHeaderLength), cancellationToken)
                .ConfigureAwait(false);
            await CopyRangeAsync(borrowedSeekablePayload, borrowedOutput, dataStart, plan.LoopEndByteOffset,
                buffer, cancellationToken).ConfigureAwait(false);
            for (var index = 0; index < plan.Repeats; index++)
                await CopyRangeAsync(borrowedSeekablePayload, borrowedOutput,
                    checked(dataStart + plan.LoopStartByteOffset),
                    plan.LoopEndByteOffset - plan.LoopStartByteOffset, buffer, cancellationToken).ConfigureAwait(false);
            if ((plan.AudioByteLength & 1) != 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                buffer[0] = 0;
                await borrowedOutput.WriteAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            borrowedSeekablePayload.Position = incomingPosition;
        }
    }

    /// <summary>Copies one exact range with backpressure, rejecting premature EOF instead of adding silence.</summary>
    /// <param name="source">Borrowed seekable input.</param>
    /// <param name="output">Borrowed sequential destination.</param>
    /// <param name="offset">The absolute source offset to seek before copying.</param>
    /// <param name="length">The exact number of source bytes to copy.</param>
    /// <param name="buffer">The bounded buffer reused by every range.</param>
    /// <param name="cancellationToken">Cancellation observed before the seek and every read/write.</param>
    /// <returns>Completion after copying the entire captured range.</returns>
    private static async Task CopyRangeAsync(Stream source, Stream output, long offset, long length,
        byte[] buffer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        source.Position = offset;
        while (length > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = await source.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, length)),
                cancellationToken).ConfigureAwait(false);
            if (read == 0) throw new EndOfStreamException("The WAVE source ended before the captured loop range.");
            cancellationToken.ThrowIfCancellationRequested();
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            length -= read;
        }
    }

    /// <summary>Writes all standard PCM header fields for both normalized conversion and exact source-frame splicing.</summary>
    /// <param name="output">At least 44 writable bytes.</param>
    /// <param name="format">Literal validated or adapter-retained PCM format fields.</param>
    /// <param name="audioLength">Unsigned data length, or zero while a normalized stream's length is unknown.</param>
    /// <param name="riffLength">Unsigned RIFF payload length, or zero pending the normalized stream's final patch.</param>
    private static void WriteHeader(Span<byte> output, PcmWaveFormat format, uint audioLength, uint riffLength)
    {
        "RIFF"u8.CopyTo(output);
        BinaryPrimitives.WriteUInt32LittleEndian(output[4..], riffLength);
        "WAVEfmt "u8.CopyTo(output[8..]);
        BinaryPrimitives.WriteUInt32LittleEndian(output[16..], 16);
        BinaryPrimitives.WriteUInt16LittleEndian(output[20..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(output[22..], format.Channels);
        BinaryPrimitives.WriteUInt32LittleEndian(output[24..], format.SampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(output[28..], format.ByteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(output[32..], format.BlockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(output[34..], format.BitsPerSample);
        "data"u8.CopyTo(output[36..]);
        BinaryPrimitives.WriteUInt32LittleEndian(output[40..], audioLength);
    }

    /// <summary>Clips finite normalized samples to little-endian PCM16, replacing nonfinite samples with silence.</summary>
    /// <param name="samples">Borrowed normalized interleaved samples.</param>
    /// <param name="pcm">Destination with at least two bytes per selected sample.</param>
    /// <param name="count">The number of validated samples to convert.</param>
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
