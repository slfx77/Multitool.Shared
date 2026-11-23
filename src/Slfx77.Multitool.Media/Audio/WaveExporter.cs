using System.Buffers.Binary;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Writes normalized or exact PCM16 and finite source-PCM loops through one WAVE header implementation.</summary>
public static class WaveExporter
{
    /// <summary>RIFF/WAVE header, a standard 16-byte PCM format chunk and the data-chunk header.</summary>
    internal const int PcmHeaderLength = 44;

    /// <summary>Writes interleaved PCM16 WAVE and patches its lengths after streaming completes.</summary>
    /// <param name="source">The normalized PCM source, retained by the caller.</param>
    /// <param name="output">A writable, seekable stream retained by the caller.</param>
    /// <param name="cancellationToken">Cancels conversion between blocks.</param>
    /// <returns>The number of audio frames written.</returns>
    public static Task<long> ExportAsync(IAudioSource source, Stream output,
        CancellationToken cancellationToken = default)
    {
        return ExportAsync(source, output, Pcm16Quantization.RoundedAsymmetric, cancellationToken);
    }

    /// <summary>Writes interleaved PCM16 WAVE with an explicit conversion policy and patches its final lengths.</summary>
    /// <param name="source">The normalized PCM source, retained by the caller.</param>
    /// <param name="output">A writable, seekable stream retained by the caller.</param>
    /// <param name="quantization">The sample scaling, clipping and rounding policy.</param>
    /// <param name="cancellationToken">Cancels conversion between blocks and asynchronous writes.</param>
    /// <returns>The number of audio frames written.</returns>
    public static Task<long> ExportAsync(IAudioSource source, Stream output, Pcm16Quantization quantization,
        CancellationToken cancellationToken = default)
    {
        return ExportPcm16Async(source, output, quantization, null, cancellationToken);
    }

    /// <summary>Writes exactly a known number of PCM16 frames without seeking or querying the output position or length.</summary>
    /// <param name="source">The normalized PCM source, retained by the caller and read only through the requested extent.</param>
    /// <param name="output">A borrowed writable stream, including a forward-only destination.</param>
    /// <param name="sampleFrames">Nonnegative exact frame count whose complete payload fits the RIFF length field.</param>
    /// <param name="quantization">The sample scaling, clipping and rounding policy.</param>
    /// <param name="cancellationToken">Cancels conversion between blocks and asynchronous writes.</param>
    /// <returns>The requested frame count after its entire payload has been written.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The format, frame count or conversion policy is invalid.</exception>
    /// <exception cref="EndOfStreamException">The source ends before supplying the requested complete frames.</exception>
    /// <remarks>
    ///     Validates the declared RIFF extent before any output or source read. Reads request at most 4096 frames,
    ///     including an exactly bounded final block. Neither participant is flushed or disposed; failures retain
    ///     partial output for the caller's existing publication owner to discard.
    /// </remarks>
    public static Task<long> WritePcm16Async(IAudioSource source, Stream output, long sampleFrames,
        Pcm16Quantization quantization, CancellationToken cancellationToken = default)
    {
        return ExportPcm16Async(source, output, quantization, sampleFrames, cancellationToken);
    }

    /// <summary>Streams both length-patched and predeclared PCM16 output through the same header and conversion loop.</summary>
    /// <param name="source">The borrowed normalized source.</param>
    /// <param name="output">The borrowed output, seekable only when no exact extent is supplied.</param>
    /// <param name="quantization">The explicit conversion policy.</param>
    /// <param name="sampleFrames">The exact frame extent, or null to stream through EOF and patch the header.</param>
    /// <param name="cancellationToken">Cancellation forwarded to every read and write.</param>
    /// <returns>The number of complete frames written.</returns>
    private static async Task<long> ExportPcm16Async(IAudioSource source, Stream output,
        Pcm16Quantization quantization, long? sampleFrames, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite || (sampleFrames == null && !output.CanSeek))
        {
            throw new ArgumentException(sampleFrames == null
                ? "WAVE output must be writable and seekable."
                : "WAVE output must be writable.", nameof(output));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(source.SampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(source.Channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(source.Channels, 32);
        if (quantization is not (Pcm16Quantization.RoundedAsymmetric or Pcm16Quantization.Truncate32767))
        {
            throw new ArgumentOutOfRangeException(nameof(quantization));
        }

        var channels = source.Channels;
        var byteRate = checked((uint)source.SampleRate * (uint)channels * 2);
        long? expectedSamples = null;
        if (sampleFrames is { } frames)
        {
            if (frames < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleFrames));
            }

            if (frames > (uint.MaxValue - 36L) / (channels * 2))
            {
                throw new ArgumentOutOfRangeException(nameof(sampleFrames),
                    "PCM payload exceeds the WAV RIFF size limit.");
            }

            expectedSamples = frames * channels;
        }

        var origin = sampleFrames == null ? output.Position : 0;
        var header = new byte[PcmHeaderLength];
        var declaredBytes = checked((uint)(expectedSamples.GetValueOrDefault() * 2));
        WriteHeader(header, new PcmWaveFormat((ushort)channels, (uint)source.SampleRate,
            byteRate, (ushort)(channels * 2), 16), declaredBytes, sampleFrames == null ? 0 : declaredBytes + 36);
        await output.WriteAsync(header, cancellationToken).ConfigureAwait(false);

        var samples = new float[4096 * channels];
        var pcm = new byte[samples.Length * 2];
        long totalSamples = 0;
        while (expectedSamples == null || totalSamples < expectedSamples.Value)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var requested = expectedSamples is { } total
                ? (int)Math.Min(samples.Length, total - totalSamples)
                : samples.Length;
            var count = await source.ReadAsync(samples.AsMemory(0, requested), cancellationToken).ConfigureAwait(false);
            if (count < 0 || count > requested || count % channels != 0)
            {
                throw new InvalidDataException("The decoder returned an invalid PCM sample count.");
            }

            if (count == 0)
            {
                if (expectedSamples != null)
                {
                    throw new EndOfStreamException("The source ended before supplying the declared PCM frame count.");
                }

                break;
            }

            totalSamples += count;
            if (totalSamples * 2 > uint.MaxValue - 36)
            {
                throw new InvalidDataException("PCM output exceeds the RIFF WAVE size limit.");
            }

            ConvertSamples(samples, pcm, count, quantization);
            await output.WriteAsync(pcm.AsMemory(0, count * 2), cancellationToken).ConfigureAwait(false);
        }

        if (sampleFrames != null)
        {
            return totalSamples / channels;
        }

        var end = output.Position;
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), checked((uint)(totalSamples * 2 + 36)));
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), checked((uint)(totalSamples * 2)));
        output.Position = origin;
        await output.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        output.Position = end;
        return totalSamples / channels;
    }


    /// <summary>Writes a known-length PCM16 header for a caller that supplies the following sample frames.</summary>
    /// <param name="destination">Borrowed writable stream, appended at its current position and left open.</param>
    /// <param name="sampleRate">Positive samples per second.</param>
    /// <param name="channels">Positive channel count whose two-byte frame alignment fits UInt16.</param>
    /// <param name="sampleFrames">Nonnegative frame count whose payload and header fit the RIFF UInt32 length.</param>
    /// <exception cref="ArgumentNullException">The destination is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A format field or the RIFF payload cannot be represented.</exception>
    /// <exception cref="ArgumentException">The destination is not writable.</exception>
    /// <exception cref="IOException">The destination rejects a write or flush.</exception>
    /// <remarks>
    ///     Writes exactly 44 bytes without reading, seeking, or querying stream length. Flushes on writer disposal,
    ///     retaining the original streaming-header contract. This synchronous method does not own cancellation.
    /// </remarks>
    public static void WritePcm16Header(Stream destination, int sampleRate, int channels, long sampleFrames)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        ArgumentOutOfRangeException.ThrowIfNegative(sampleFrames);
        var blockAlign = (long)channels * sizeof(short);
        if (blockAlign > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "PCM format exceeds WAV header field limits.");
        }

        var byteRate = sampleRate * blockAlign;
        if (byteRate > uint.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "PCM format exceeds WAV header field limits.");
        }

        if (sampleFrames > (uint.MaxValue - 36L) / blockAlign)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleFrames), "PCM payload exceeds the WAV RIFF size limit.");
        }

        var dataBytes = checked((uint)(sampleFrames * blockAlign));
        var format = new PcmWaveFormat((ushort)channels, (uint)sampleRate, (uint)byteRate, (ushort)blockAlign, 16);
        using var writer = new BinaryWriter(destination, Encoding.UTF8, true);
        Span<byte> header = stackalloc byte[PcmHeaderLength];
        WriteHeader(header, format, dataBytes, checked(36 + dataBytes));
        writer.Write(header);
    }

    /// <summary>Writes exact interleaved PCM16 samples and an optional RIFF sampler loop to a borrowed destination.</summary>
    /// <param name="destination">Borrowed writable stream, appended at its current position and left open.</param>
    /// <param name="sampleRate">Positive samples per second.</param>
    /// <param name="channels">Positive channel count; complete frames and literal WAV field limits are required.</param>
    /// <param name="samples">Borrowed signed sample words, kept unchanged and emitted in little-endian order.</param>
    /// <param name="loop">Optional inclusive forward-loop bounds and literal repeat count.</param>
    /// <exception cref="ArgumentNullException">The destination is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A positive format field or WAV field width is invalid.</exception>
    /// <exception cref="ArgumentException">Samples, loop bounds, or destination writability are invalid.</exception>
    /// <exception cref="IOException">The destination rejects a write or flush.</exception>
    /// <remarks>
    ///     Validates before writing, preserves exact integer samples, and leaves partial output on an I/O failure.
    ///     Reads neither Position nor Length and does not seek or close the stream. Flushes on writer disposal.
    ///     Each payload write is at most 64 KiB; little-endian hosts borrow the sample bytes directly, while other
    ///     hosts use one bounded endian-conversion buffer. The existing Array.MaxLength byte-payload limit is
    ///     retained even though no whole payload copy is allocated. Cancellation remains the caller's responsibility.
    /// </remarks>
    public static void WritePcm16(Stream destination, int sampleRate, int channels, ReadOnlySpan<short> samples,
        Pcm16WaveLoop? loop = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        var layout = ValidatePcm16Layout(sampleRate, channels, samples, loop);
        using var writer = new BinaryWriter(destination, Encoding.UTF8, true);
        WritePcm16Content(writer, layout.Format, layout.DataBytes, layout.RiffBytes, samples, loop);
    }

    /// <summary>Writes an exact PCM16 file after validating its complete format, sample extent and optional loop.</summary>
    /// <param name="outputPath">Destination path, overwritten after successful preflight; missing parents are created.</param>
    /// <param name="sampleRate">Positive samples per second.</param>
    /// <param name="channels">Positive channel count; complete frames and literal WAV field limits are required.</param>
    /// <param name="samples">Borrowed signed sample array, left unchanged.</param>
    /// <param name="loop">Optional inclusive forward-loop bounds and literal repeat count.</param>
    /// <exception cref="ArgumentNullException">Samples are null, or the destination path is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A positive format field or WAV field width is invalid.</exception>
    /// <exception cref="ArgumentException">The path, sample frame count, payload size or loop bounds are invalid.</exception>
    /// <exception cref="IOException">Creating, writing, flushing or closing the owned destination fails.</exception>
    /// <exception cref="UnauthorizedAccessException">The destination cannot be accessed.</exception>
    /// <remarks>
    ///     Owns and closes only the destination. Retains direct overwrite and partial-output failure behavior;
    ///     callers needing transactional publication keep their existing staged-file owner. Payload writes use
    ///     the same bounded exact-integer implementation as the borrowed-stream overload, without a second full copy.
    ///     This synchronous API adds neither cancellation nor a new sample-count admission policy.
    /// </remarks>
    public static void WritePcm16(string outputPath, int sampleRate, int channels, short[] samples,
        Pcm16WaveLoop? loop = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        ArgumentNullException.ThrowIfNull(samples);
        var layout = ValidatePcm16Layout(sampleRate, channels, samples, loop);
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(outputPath);
        using var writer = new BinaryWriter(stream);
        WritePcm16Content(writer, layout.Format, layout.DataBytes, layout.RiffBytes, samples, loop);
    }

    /// <summary>Streams exact interleaved PCM16 blocks and patches the WAVE lengths after enumeration completes.</summary>
    /// <param name="destination">Borrowed writable, seekable stream, written at its current position and left open.</param>
    /// <param name="sampleRate">Positive samples per second.</param>
    /// <param name="channels">Positive channel count whose frame alignment and byte rate fit the PCM format fields.</param>
    /// <param name="blocks">Borrowed complete-frame blocks, consumed synchronously before requesting the next block.</param>
    /// <param name="cancellationToken">Cancels admission, enumeration boundaries, and bounded payload writes.</param>
    /// <returns>The number of complete PCM frames written.</returns>
    /// <exception cref="ArgumentNullException">The destination or block sequence is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A positive format field or PCM field width is invalid.</exception>
    /// <exception cref="ArgumentException">The destination is not writable and seekable.</exception>
    /// <exception cref="InvalidDataException">A block contains partial frames, or the total payload exceeds the RIFF limit.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before enumeration or a bounded write.</exception>
    /// <exception cref="IOException">The destination rejects a position query, seek, write, or flush.</exception>
    /// <remarks>
    ///     Validates admission before obtaining the enumerator or writing. Retains exact signed sample bits without
    ///     collecting the sequence; a producer may reuse its block storage after the next enumeration request.
    ///     Disposes the enumerator on every exit and flushes the borrowed output on writer disposal. Successful
    ///     completion restores the output position to the payload end after patching the header at its original
    ///     position. A failure leaves partial output for the caller's existing staged-file owner to discard.
    ///     Cleanup attempts both participants and preserves the first failure if a later disposal or flush also fails.
    /// </remarks>
    public static long WritePcm16Blocks(Stream destination, int sampleRate, int channels,
        IEnumerable<ReadOnlyMemory<short>> blocks, CancellationToken cancellationToken = default)
    {
        return WritePcm16BlocksCore(destination, sampleRate, channels, blocks, null, null, cancellationToken);
    }

    /// <summary>Streams an exact declared PCM16 frame count with optional literal sampler-loop metadata.</summary>
    /// <param name="destination">Borrowed writable, seekable output, appended at its current position and left open.</param>
    /// <param name="sampleRate">Positive samples per second whose byte rate fits the PCM format fields.</param>
    /// <param name="channels">Positive channel count whose PCM16 alignment fits the WAV field.</param>
    /// <param name="sampleFrames">Exact nonnegative frame count, including all audio before and after the loop.</param>
    /// <param name="blocks">One-pass complete-frame blocks, consumed synchronously before requesting the next.</param>
    /// <param name="loop">Optional inclusive forward-loop bounds and literal repeat count; samples are not repeated.</param>
    /// <param name="cancellationToken">Cancels admission, enumeration, bounded writes and finalization.</param>
    /// <returns>The declared frame count after the producer ends at exactly that extent.</returns>
    /// <exception cref="ArgumentNullException">The destination or block sequence is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The declared extent or PCM format cannot fit RIFF/WAVE.</exception>
    /// <exception cref="ArgumentException">Loop bounds or destination capabilities are invalid.</exception>
    /// <exception cref="InvalidDataException">A block is incomplete or the producer differs from its declared frame count.</exception>
    /// <exception cref="OperationCanceledException">The original request is canceled.</exception>
    /// <exception cref="IOException">The destination rejects a position query, seek, write, or flush.</exception>
    /// <remarks>
    ///     Declared loop/format/RIFF validation precedes enumeration and output. Actual block validity and total
    ///     count are checked during one pass: an excess block is rejected before writing it; premature EOF leaves
    ///     partial output. No sample collection, counting pass or loop expansion occurs. The sampler chunk is
    ///     appended only after exact EOF, then RIFF/data lengths are patched and output position returns to the end.
    ///     Cleanup and borrowed ownership match the unknown-length overload; the caller owns failed publication.
    /// </remarks>
    public static long WritePcm16Blocks(Stream destination, int sampleRate, int channels, long sampleFrames,
        IEnumerable<ReadOnlyMemory<short>> blocks, Pcm16WaveLoop? loop,
        CancellationToken cancellationToken = default)
    {
        return WritePcm16BlocksCore(destination, sampleRate, channels, blocks, sampleFrames, loop, cancellationToken);
    }

    /// <summary>Consumes both block APIs through one exact-sample loop and preserves their original cleanup policy.</summary>
    private static long WritePcm16BlocksCore(Stream destination, int sampleRate, int channels,
        IEnumerable<ReadOnlyMemory<short>> blocks, long? sampleFrames, Pcm16WaveLoop? loop,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        if (!destination.CanWrite || !destination.CanSeek)
        {
            throw new ArgumentException("WAVE output must be writable and seekable.", nameof(destination));
        }

        if (sampleFrames is { } frames)
        {
            if (frames < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleFrames));
            }

            ValidatePcm16Loop(loop, frames);
        }

        var format = ValidatePcm16Layout(sampleRate, channels, ReadOnlySpan<short>.Empty, null).Format;
        var samplerBytes = loop is null ? 0 : 68;
        long? expectedBytes = null;
        if (sampleFrames is { } declaredFrames)
        {
            if (declaredFrames > (uint.MaxValue - 36L - samplerBytes) / format.BlockAlign)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleFrames),
                    "PCM payload exceeds the WAV RIFF size limit.");
            }

            expectedBytes = declaredFrames * format.BlockAlign;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var origin = destination.Position;
        IEnumerator<ReadOnlyMemory<short>>? enumerator = null;
        BinaryWriter? writer = null;
        Exception? failure = null;
        long writtenFrames = 0;
        try
        {
            enumerator = blocks.GetEnumerator();
            writer = new BinaryWriter(destination, Encoding.UTF8, true);
            Span<byte> header = stackalloc byte[PcmHeaderLength];
            WriteHeader(header, format, 0, 0);
            cancellationToken.ThrowIfCancellationRequested();
            writer.Write(header);

            long dataBytes = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var hasBlock = enumerator.MoveNext();
                cancellationToken.ThrowIfCancellationRequested();
                if (!hasBlock)
                {
                    break;
                }

                var block = enumerator.Current;
                if (block.Length % channels != 0)
                {
                    throw new InvalidDataException("The PCM16 producer returned a block containing partial frames.");
                }

                var blockBytes = (long)block.Length * sizeof(short);
                if (blockBytes > uint.MaxValue - 36L - samplerBytes - dataBytes)
                {
                    throw new InvalidDataException("PCM16 output exceeds the RIFF WAVE size limit.");
                }

                if (expectedBytes is { } totalBytes && blockBytes > totalBytes - dataBytes)
                {
                    throw new InvalidDataException("The PCM16 producer exceeded the declared frame count.");
                }

                cancellationToken.ThrowIfCancellationRequested();
                WritePcm16Samples(writer, block.Span, cancellationToken);
                dataBytes += blockBytes;
            }

            if (expectedBytes is { } exactBytes && dataBytes != exactBytes)
            {
                throw new InvalidDataException("The PCM16 producer ended before supplying the declared frame count.");
            }

            if (loop is { } sampleLoop)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WritePcm16Sampler(writer, format.SampleRate, sampleLoop);
                cancellationToken.ThrowIfCancellationRequested();
            }

            var end = destination.Position;
            WriteHeader(header, format, checked((uint)dataBytes), checked((uint)(36 + dataBytes + samplerBytes)));
            cancellationToken.ThrowIfCancellationRequested();
            destination.Position = origin;
            writer.Write(header);
            destination.Position = end;
            writtenFrames = dataBytes / format.BlockAlign;
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            try
            {
                enumerator?.Dispose();
            }
            catch (Exception exception)
            {
                failure ??= exception;
            }

            try
            {
                writer?.Dispose();
            }
            catch (Exception exception)
            {
                failure ??= exception;
            }
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return writtenFrames;
    }

    /// <summary>Validates exact-sample layout without touching a destination or allocating sample storage.</summary>
    /// <param name="sampleRate">Already validated positive rate.</param>
    /// <param name="channels">Already validated positive channel count.</param>
    /// <param name="samples">Borrowed signed words whose extent is validated without reading their values.</param>
    /// <param name="loop">Optional inclusive loop descriptor.</param>
    /// <returns>Literal PCM fields and complete data/RIFF lengths.</returns>
    /// <exception cref="ArgumentException">Samples do not form frames, loop bounds are invalid, or the byte limit is exceeded.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Block alignment or byte rate cannot be represented.</exception>
    private static (PcmWaveFormat Format, uint DataBytes, uint RiffBytes) ValidatePcm16Layout(
        int sampleRate, int channels, ReadOnlySpan<short> samples, Pcm16WaveLoop? loop)
    {
        if (samples.Length % channels != 0)
        {
            throw new ArgumentException(
                $"Sample count {samples.Length} does not contain whole {channels}-channel PCM frames.",
                nameof(samples));
        }

        var sampleFrameCount = (long)samples.Length / channels;
        ValidatePcm16Loop(loop, sampleFrameCount);

        var blockAlign = (long)channels * sizeof(short);
        if (blockAlign > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(channels),
                $"PCM16 channel count {channels} produces block alignment {blockAlign}, " +
                "which exceeds the WAV 16-bit field.");
        }

        var byteRate = sampleRate * blockAlign;
        if (byteRate > uint.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate),
                $"Sample rate {sampleRate} with block alignment {blockAlign} produces byte rate {byteRate}, " +
                "which exceeds the WAV 32-bit field.");
        }

        var dataSize = (long)samples.Length * sizeof(short);
        if (dataSize > Array.MaxLength)
        {
            throw new ArgumentException(
                $"PCM16 payload requires {dataSize} bytes, exceeding the runtime byte-array limit.", nameof(samples));
        }

        var format = new PcmWaveFormat((ushort)channels, (uint)sampleRate, (uint)byteRate, (ushort)blockAlign, 16);
        return (format, (uint)dataSize, checked((uint)(36 + dataSize + (loop is null ? 0 : 68))));
    }

    /// <summary>Checks the same literal inclusive loop bounds for array and declared-count block output.</summary>
    private static void ValidatePcm16Loop(Pcm16WaveLoop? loop, long sampleFrameCount)
    {
        if (loop is { } sampleLoop)
        {
            if (sampleLoop.StartSampleFrame > sampleLoop.EndSampleFrameInclusive)
            {
                throw new ArgumentException("WAV sample loop start exceeds its inclusive end.", nameof(loop));
            }

            if (sampleLoop.EndSampleFrameInclusive >= sampleFrameCount)
            {
                throw new ArgumentException(
                    $"WAV sample loop end {sampleLoop.EndSampleFrameInclusive} is outside " +
                    $"the {sampleFrameCount}-frame PCM payload.", nameof(loop));
            }
        }
    }

    /// <summary>Emits a validated header, exact sample words and optional sampler chunk through the shared header writer.</summary>
    /// <param name="writer">Borrowed writer whose caller controls flushing and stream ownership.</param>
    /// <param name="format">Validated literal PCM16 fields.</param>
    /// <param name="dataBytes">Exact byte count of all sample words.</param>
    /// <param name="riffBytes">RIFF length including any sampler chunk.</param>
    /// <param name="samples">Borrowed interleaved sample words.</param>
    /// <param name="loop">Optional validated inclusive loop descriptor.</param>
    private static void WritePcm16Content(BinaryWriter writer, PcmWaveFormat format, uint dataBytes, uint riffBytes,
        ReadOnlySpan<short> samples, Pcm16WaveLoop? loop)
    {
        Span<byte> header = stackalloc byte[PcmHeaderLength];
        WriteHeader(header, format, dataBytes, riffBytes);
        writer.Write(header);
        WritePcm16Samples(writer, samples);
        if (loop is not { } wavLoop)
        {
            return;
        }

        WritePcm16Sampler(writer, format.SampleRate, wavLoop);
    }

    /// <summary>Serializes the existing literal sampler chunk after exact PCM data, without generating loop samples.</summary>
    private static void WritePcm16Sampler(BinaryWriter writer, uint sampleRate, Pcm16WaveLoop wavLoop)
    {
        writer.Write("smpl"u8);
        writer.Write(60u);
        writer.Write(0u); // manufacturer
        writer.Write(0u); // product
        writer.Write(checked((uint)Math.Floor(1_000_000_000d / sampleRate + 0.5d)));
        writer.Write(60u); // MIDI unity note
        writer.Write(0u); // MIDI pitch fraction
        writer.Write(0u); // SMPTE format
        writer.Write(0u); // SMPTE offset
        writer.Write(1u); // sample-loop count
        writer.Write(0u); // sampler-data byte count
        writer.Write(0u); // cue-point ID
        writer.Write(0u); // forward loop
        writer.Write(wavLoop.StartSampleFrame);
        writer.Write(wavLoop.EndSampleFrameInclusive);
        writer.Write(0u); // fractional loop offset
        writer.Write(wavLoop.PlayCount);
    }

    /// <summary>Writes borrowed signed words in bounded little-endian blocks without materializing the full byte payload.</summary>
    /// <param name="writer">Borrowed output writer.</param>
    /// <param name="samples">Borrowed interleaved sample words, never modified.</param>
    /// <param name="cancellationToken">Optional cancellation observed at each bounded payload write.</param>
    private static void WritePcm16Samples(BinaryWriter writer, ReadOnlySpan<short> samples,
        CancellationToken cancellationToken = default)
    {
        const int maximumWriteBytes = 64 * 1024;
        if (BitConverter.IsLittleEndian)
        {
            while (!samples.IsEmpty)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(samples.Length, maximumWriteBytes / sizeof(short));
                writer.Write(MemoryMarshal.AsBytes(samples[..count]));
                cancellationToken.ThrowIfCancellationRequested();
                samples = samples[count..];
            }

            return;
        }

        var buffer = new byte[Math.Min(samples.Length, maximumWriteBytes / sizeof(short)) * sizeof(short)];
        while (!samples.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(samples.Length, buffer.Length / sizeof(short));
            for (var index = 0; index < count; index++)
            {
                BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(index * sizeof(short)), samples[index]);
            }

            cancellationToken.ThrowIfCancellationRequested();
            writer.Write(buffer.AsSpan(0, count * sizeof(short)));
            cancellationToken.ThrowIfCancellationRequested();
            samples = samples[count..];
        }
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
        {
            throw new EndOfStreamException("The captured WAVE data extent exceeds its source.");
        }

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
        {
            throw new ArgumentException("Loop input must be readable and seekable.", nameof(borrowedSeekablePayload));
        }

        if (!borrowedOutput.CanWrite || ReferenceEquals(borrowedSeekablePayload, borrowedOutput))
        {
            throw new ArgumentException("Loop output must be a distinct writable stream.", nameof(borrowedOutput));
        }

        var incomingPosition = borrowedSeekablePayload.Position;
        try
        {
            var dataStart = checked(incomingPosition + plan.SourceDataOffset);
            if (incomingPosition < 0 || checked(dataStart + plan.SourceDataLength) > borrowedSeekablePayload.Length)
            {
                throw new EndOfStreamException("The captured WAVE data extent exceeds its source.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            var buffer = new byte[64 * 1024];
            WriteHeader(buffer, plan.Format, checked((uint)plan.AudioByteLength),
                checked((uint)(plan.FileByteLength - 8)));
            await borrowedOutput.WriteAsync(buffer.AsMemory(0, PcmHeaderLength), cancellationToken)
                .ConfigureAwait(false);
            await CopyRangeAsync(borrowedSeekablePayload, borrowedOutput, dataStart, plan.LoopEndByteOffset,
                buffer, cancellationToken).ConfigureAwait(false);
            for (var index = 0; index < plan.Repeats; index++)
            {
                await CopyRangeAsync(borrowedSeekablePayload, borrowedOutput,
                    checked(dataStart + plan.LoopStartByteOffset),
                    plan.LoopEndByteOffset - plan.LoopStartByteOffset, buffer, cancellationToken).ConfigureAwait(false);
            }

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
            if (read == 0)
            {
                throw new EndOfStreamException("The WAVE source ended before the captured loop range.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            length -= read;
        }
    }

    /// <summary>Writes all standard PCM header fields for both normalized conversion and exact source-frame splicing.</summary>
    /// <param name="output">At least 44 writable bytes.</param>
    /// <param name="format">Literal validated or adapter-retained PCM format fields.</param>
    /// <param name="audioLength">Unsigned data length, or zero while a streamed payload's length is unknown.</param>
    /// <param name="riffLength">Unsigned RIFF payload length, or zero pending a streamed payload's final patch.</param>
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

    /// <summary>Converts normalized samples to little-endian PCM16 using the caller's explicit compatibility policy.</summary>
    /// <param name="samples">Borrowed normalized interleaved samples.</param>
    /// <param name="pcm">Destination with at least two bytes per selected sample.</param>
    /// <param name="count">The number of validated samples to convert.</param>
    /// <param name="quantization">The validated sample conversion policy.</param>
    private static void ConvertSamples(float[] samples, byte[] pcm, int count, Pcm16Quantization quantization)
    {
        for (var index = 0; index < count; index++)
        {
            short value;
            if (quantization == Pcm16Quantization.Truncate32767)
            {
                value = (short)Math.Clamp(samples[index] * 32767f, short.MinValue, short.MaxValue);
            }
            else
            {
                var sample = float.IsFinite(samples[index]) ? Math.Clamp(samples[index], -1f, 1f) : 0f;
                value = (short)MathF.Round(sample * (sample < 0f ? 32768f : 32767f));
            }

            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(index * 2), value);
        }
    }
}
