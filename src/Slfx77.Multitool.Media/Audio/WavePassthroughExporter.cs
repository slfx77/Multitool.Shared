using System.Buffers.Binary;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Validates ordinary WAVE framing while streaming the exact original bytes into a staged export.</summary>
/// <remarks>
///     This is container pass-through, not PCM decoding. Any positive format tag is admitted, including compressed
///     and extensible formats. The last format chunk before the first data chunk supplies the metadata. Parsing stops
///     at that first data payload; all remaining bytes are copied unchanged, even if they are malformed trailing chunks
///     or omit data padding. The source is consumed once from its current cursor through EOF without seeking.
/// </remarks>
public static class WavePassthroughExporter
{
    private const int BufferBytes = 64 * 1024;

    /// <summary>Publishes a complete admitted WAVE container with bounded memory and explicit overwrite policy.</summary>
    /// <param name="borrowedSource">The readable source positioned at its RIFF header; it remains caller-owned.</param>
    /// <param name="destination">The planned output path whose parent may be created by shared staging.</param>
    /// <param name="expectedLength">Optional exact bytes from the current cursor through EOF, independent of RIFF size.</param>
    /// <param name="overwrite">Whether a complete validated export may replace an existing destination.</param>
    /// <param name="validateBeforePublish">Optional policy or input-close callback after validated EOF and staging close.</param>
    /// <param name="cancellationToken">Cancels source reads, staging writes, validation and prepublication work.</param>
    /// <returns>The committed byte count with no invented content hash.</returns>
    /// <exception cref="ArgumentException">The source cannot read or the destination is empty.</exception>
    /// <exception cref="ArgumentNullException">The source or destination is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The captured length is negative.</exception>
    /// <exception cref="InvalidWaveContainerException">Required WAVE framing or declared container bounds are invalid.</exception>
    /// <exception cref="EndOfStreamException">Actual EOF precedes the captured expected length.</exception>
    /// <exception cref="InvalidDataException">Actual input exceeds the captured length or returns an invalid read count.</exception>
    /// <exception cref="IOException">Source I/O, staging, callback, publication or cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels before publication.</exception>
    /// <exception cref="AggregateException">An operation failure and temporary cleanup failure both occur.</exception>
    /// <remarks>
    ///     Uses one 64 KiB buffer; never queries source Length or Position and never closes the borrowed source.
    ///     The final callback runs only after every suffix byte and all length/container checks finish. It may close
    ///     a caller-owned cursor before replacing the same file. Source stability and ownership remain the caller's
    ///     responsibility. Successful publication has no subsequent cancellation check.
    /// </remarks>
    public static Task<StagedStreamExportResult> WriteAsync(Stream borrowedSource, string destination,
        long? expectedLength = null, bool overwrite = false, Action? validateBeforePublish = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(borrowedSource);
        ArgumentNullException.ThrowIfNull(destination);
        if (!borrowedSource.CanRead)
            throw new ArgumentException("WAVE input must be readable.", nameof(borrowedSource));
        if (expectedLength is < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedLength));

        return StagedStreamExport.WriteGeneratedAsync(destination,
            (output, token) => CopyValidatedAsync(borrowedSource, output, expectedLength, token),
            overwrite, validateBeforePublish, cancellationToken);
    }

    /// <summary>Copies required headers and payload once, admitting the legacy ordinary-WAVE container subset.</summary>
    /// <param name="source">The borrowed forward-only or seekable input.</param>
    /// <param name="output">The shared stage stream, borrowed until this producer completes.</param>
    /// <param name="expectedLength">The optional captured total byte count.</param>
    /// <param name="token">The shared stage operation's cancellation token.</param>
    /// <returns>Completion only after actual EOF and all framing and captured-length checks.</returns>
    private static async Task CopyValidatedAsync(Stream source, Stream output, long? expectedLength,
        CancellationToken token)
    {
        var buffer = new byte[BufferBytes];
        var total = await ReadAndWriteAsync(source, output, buffer.AsMemory(0, 12), 0, expectedLength, token)
            .ConfigureAwait(false);
        if (!buffer.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !buffer.AsSpan(8, 4).SequenceEqual("WAVE"u8))
            throw new InvalidWaveContainerException("The input does not contain a RIFF/WAVE header.");
        var riffEnd = (long)BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4, 4)) + 8;
        var haveFormat = false;
        var validFormat = false;

        while (true)
        {
            total = await ReadAndWriteAsync(source, output, buffer.AsMemory(0, 8), total, expectedLength, token)
                .ConfigureAwait(false);
            var isFormat = buffer.AsSpan(0, 4).SequenceEqual("fmt "u8);
            var isData = buffer.AsSpan(0, 4).SequenceEqual("data"u8);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4, 4));
            if (isData)
            {
                if (!haveFormat || !validFormat || size == 0)
                    throw new InvalidWaveContainerException("The first WAVE data chunk lacks valid format metadata or samples.");
                if (riffEnd < checked(total + size))
                    throw new InvalidWaveContainerException("The declared RIFF extent ends before the first data payload.");
                total = await CopyRequiredAsync(source, output, buffer, size, total, expectedLength, token)
                    .ConfigureAwait(false);
                total = await CopySuffixAsync(source, output, buffer, total, expectedLength, token)
                    .ConfigureAwait(false);
                if (riffEnd > total)
                    throw new InvalidWaveContainerException("The declared RIFF extent exceeds actual EOF.");
                return;
            }

            if (isFormat)
            {
                if (size < 16)
                    throw new InvalidWaveContainerException("A WAVE format chunk is shorter than its required fields.");
                total = await ReadAndWriteAsync(source, output, buffer.AsMemory(0, 16), total, expectedLength, token)
                    .ConfigureAwait(false);
                haveFormat = true;
                validFormat = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(0, 2)) > 0
                              && BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(2, 2)) > 0
                              && BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(4, 4)) > 0
                              && BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(12, 2)) > 0;
                total = await CopyRequiredAsync(source, output, buffer, size - 16, total, expectedLength, token)
                    .ConfigureAwait(false);
            }
            else
            {
                total = await CopyRequiredAsync(source, output, buffer, size, total, expectedLength, token)
                    .ConfigureAwait(false);
            }

            if ((size & 1) != 0)
                total = await ReadAndWriteAsync(source, output, buffer.AsMemory(0, 1), total, expectedLength, token)
                    .ConfigureAwait(false);
        }
    }

    /// <summary>Copies one required range through the same fixed working buffer without accumulating its bytes.</summary>
    /// <param name="source">The borrowed input at the start of this range.</param>
    /// <param name="output">The shared stage receiving exact source bytes.</param>
    /// <param name="buffer">The existing 64 KiB working buffer.</param>
    /// <param name="count">The complete required payload length.</param>
    /// <param name="total">Bytes already consumed from the RIFF header origin.</param>
    /// <param name="expectedLength">The optional captured total length.</param>
    /// <param name="token">Cancels every bounded read and write.</param>
    /// <returns>The updated number of consumed source bytes.</returns>
    private static async Task<long> CopyRequiredAsync(Stream source, Stream output, byte[] buffer, long count,
        long total, long? expectedLength, CancellationToken token)
    {
        while (count > 0)
        {
            var block = (int)Math.Min(buffer.Length, count);
            total = await ReadAndWriteAsync(source, output, buffer.AsMemory(0, block), total, expectedLength, token)
                .ConfigureAwait(false);
            count -= block;
        }

        return total;
    }

    /// <summary>Fills a required header or payload block with fragmented reads while copying each fragment unchanged.</summary>
    /// <param name="source">The borrowed input.</param>
    /// <param name="output">The shared stage.</param>
    /// <param name="buffer">A slice of the existing working buffer whose length must be completely read.</param>
    /// <param name="total">Previously consumed bytes.</param>
    /// <param name="expectedLength">The optional captured total length.</param>
    /// <param name="token">Cancels each read and write.</param>
    /// <returns>The updated number of consumed bytes.</returns>
    private static async Task<long> ReadAndWriteAsync(Stream source, Stream output, Memory<byte> buffer,
        long total, long? expectedLength, CancellationToken token)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            token.ThrowIfCancellationRequested();
            var read = await source.ReadAsync(buffer[offset..], token).ConfigureAwait(false);
            if (read < 0 || read > buffer.Length - offset)
                throw new InvalidDataException("The source returned an invalid read count.");
            if (read == 0)
            {
                CheckCapturedLength(total, expectedLength, true);
                throw new InvalidWaveContainerException("A required WAVE header, payload or pre-data padding byte is truncated.");
            }

            total = checked(total + read);
            CheckCapturedLength(total, expectedLength, false);
            await output.WriteAsync(buffer.Slice(offset, read), token).ConfigureAwait(false);
            offset += read;
        }

        return total;
    }

    /// <summary>Copies the uninterpreted suffix through actual EOF, preserving malformed trailing chunk bytes.</summary>
    /// <param name="source">The borrowed input immediately after its complete first data payload.</param>
    /// <param name="output">The shared stage.</param>
    /// <param name="buffer">The existing 64 KiB buffer.</param>
    /// <param name="total">Bytes already consumed.</param>
    /// <param name="expectedLength">The optional captured total length.</param>
    /// <param name="token">Cancels bounded reads and writes.</param>
    /// <returns>The verified actual total byte count.</returns>
    private static async Task<long> CopySuffixAsync(Stream source, Stream output, byte[] buffer,
        long total, long? expectedLength, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
            if (read < 0 || read > buffer.Length)
                throw new InvalidDataException("The source returned an invalid read count.");
            if (read == 0)
            {
                CheckCapturedLength(total, expectedLength, true);
                return total;
            }

            total = checked(total + read);
            CheckCapturedLength(total, expectedLength, false);
            await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
        }
    }

    /// <summary>Separates captured source-length changes from malformed-container diagnostics.</summary>
    /// <param name="total">The actual consumed source bytes.</param>
    /// <param name="expectedLength">The optional caller-captured total.</param>
    /// <param name="atEnd">Whether an actual EOF was observed.</param>
    /// <exception cref="InvalidDataException">The source has grown beyond its captured length.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its captured length.</exception>
    private static void CheckCapturedLength(long total, long? expectedLength, bool atEnd)
    {
        if (expectedLength is not { } expected) return;
        if (total > expected)
            throw new InvalidDataException("WAVE input exceeds its captured length.");
        if (atEnd && total < expected)
            throw new EndOfStreamException("WAVE input ends before its captured length.");
    }
}
