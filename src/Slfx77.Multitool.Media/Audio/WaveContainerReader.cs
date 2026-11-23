using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Inspects ordinary WAVE framing through the same admission parser used by exact pass-through exports.</summary>
/// <remarks>
///     Admits any positive format tag, channels, signed sample rate, block alignment and first-data size. The last
///     format declaration before first data applies. Format chunks need at least 16 bytes; ordinary RIFF padding
///     and complete boundaries are required before data. Average byte rate and bit width are preserved without
///     imposing PCM rules. Declared RIFF bounds must include first data and fit actual input. No suffix chunks are
///     interpreted, so malformed trailing chunks and absent post-data padding remain admitted. Inspection is not
///     codec detection or sample decoding. Callers must provide exclusive access to a stable source while reading.
/// </remarks>
public static class WaveContainerReader
{
    private const int StreamBufferBytes = 64 * 1024;

    /// <summary>Returns literal metadata without whole-payload buffering and retains caller ownership of the source.</summary>
    /// <param name="borrowedSource">Readable input at its RIFF header; this method never closes it.</param>
    /// <param name="expectedLength">Optional exact bytes from the current RIFF origin through EOF.</param>
    /// <param name="cancellationToken">Cancels headers, bounded draining, skips and the final validation boundary.</param>
    /// <returns>The final pre-data format fields, complete first-data extent and verified total byte length.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source cannot read.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Expected length is negative.</exception>
    /// <exception cref="InvalidWaveContainerException">Required ordinary-WAVE framing or declared bounds are invalid.</exception>
    /// <exception cref="EndOfStreamException">Actual EOF precedes the captured expected length.</exception>
    /// <exception cref="InvalidDataException">Input exceeds its expected length or returns invalid read counts.</exception>
    /// <exception cref="IOException">Input I/O, cursor restoration or verified seekable geometry fails or changes.</exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <remarks>
    ///     Seekable cursors are restored in finally on success or failure. Verified seekable inspection uses a
    ///     16-byte buffer and skips bodies only inside captured bounds, checking length stability and actual EOF.
    ///     When length is unsupported it drains instead, then restores the seekable cursor. Forward-only input
    ///     is consumed through EOF with one 64 KiB buffer and no Length or Position queries. No chunk limit is added.
    /// </remarks>
    public static Task<WaveContainerInfo> ReadAsync(Stream borrowedSource, long? expectedLength = null,
        CancellationToken cancellationToken = default)
    {
        return ReadWithPolicyAsync(borrowedSource, expectedLength, false, false, cancellationToken);
    }

    /// <summary>Inspects Xbox ADPCM with an explicit, optional short first-data compatibility policy.</summary>
    /// <param name="borrowedSource">Readable input at its RIFF header, borrowed and restored when seekable.</param>
    /// <param name="allowShortDataChunk">Allows only tag 0x0069 first data to end at actual EOF before its declaration.</param>
    /// <param name="expectedLength">Optional exact source bytes; mismatches remain errors in compatibility mode.</param>
    /// <param name="cancellationToken">Cancels the same bounded traversal and final verification as ordinary inspection.</param>
    /// <returns>Literal declarations beside verified available extents; no incomplete blocks are synthesized.</returns>
    /// <exception cref="NotSupportedException">The last format before first data is not Xbox ADPCM.</exception>
    /// <remarks>
    ///     All pre-data framing remains strict. Only a genuinely short data payload permits a RIFF endpoint
    ///     beyond EOF, and that endpoint must not exceed the declared data endpoint plus its ordinary word padding.
    ///     Complete data with an overlong RIFF declaration remains an error. Ordinary ReadAsync and exact copying
    ///     always retain their existing strict admission.
    /// </remarks>
    public static Task<WaveContainerInfo> ReadXboxAdpcmAsync(Stream borrowedSource, bool allowShortDataChunk = false,
        long? expectedLength = null, CancellationToken cancellationToken = default)
    {
        return ReadWithPolicyAsync(borrowedSource, expectedLength, true, allowShortDataChunk, cancellationToken);
    }

    /// <summary>Shares source borrowing and cursor restoration across strict and explicit Xbox inspection.</summary>
    private static async Task<WaveContainerInfo> ReadWithPolicyAsync(Stream borrowedSource, long? expectedLength,
        bool xboxAdpcmOnly, bool allowShortDataChunk, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(borrowedSource);
        if (!borrowedSource.CanRead)
        {
            throw new ArgumentException("WAVE input must be readable.", nameof(borrowedSource));
        }

        if (expectedLength is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedLength));
        }

        long? start = borrowedSource.CanSeek ? borrowedSource.Position : null;
        try
        {
            var bounds = CaptureBounds(borrowedSource, start);
            return await ReadContainerAsync(borrowedSource, null, expectedLength, bounds, cancellationToken,
                    xboxAdpcmOnly, allowShortDataChunk)
                .ConfigureAwait(false);
        }
        finally
        {
            if (start is { } origin)
            {
                borrowedSource.Position = origin;
            }
        }
    }

    /// <summary>Validates and copies every input byte through the ordinary-WAVE parser without seeking or closing inputs.</summary>
    /// <param name="source">The borrowed readable cursor positioned at its RIFF header.</param>
    /// <param name="output">The borrowed shared staging stream receiving exact bytes.</param>
    /// <param name="expectedLength">The optional captured total length.</param>
    /// <param name="token">Cancels source reads, staging writes and final validation.</param>
    /// <returns>Metadata only after every suffix byte and all framing and length checks finish.</returns>
    internal static Task<WaveContainerInfo> ReadAndCopyAsync(Stream source, Stream output, long? expectedLength,
        CancellationToken token)
    {
        return ReadContainerAsync(source, output, expectedLength, null, token);
    }

    /// <summary>Captures reliable seekable bounds or selects bounded draining when Length is unsupported.</summary>
    /// <param name="source">The exclusively borrowed input.</param>
    /// <param name="start">Its captured seekable origin, or null for forward-only input.</param>
    /// <returns>Absolute origin and EOF bounds, or null when inspection must read all bytes.</returns>
    /// <exception cref="IOException">The reported seekable geometry is impossible or cannot be read.</exception>
    private static (long Start, long Length)? CaptureBounds(Stream source, long? start)
    {
        if (start is not { } origin)
        {
            return null;
        }

        if (origin < 0)
        {
            throw new IOException("The WAVE source reports a negative cursor.");
        }

        long length;
        try
        {
            length = source.Length;
        }
        catch (NotSupportedException)
        {
            return null;
        }

        if (length < origin)
        {
            throw new IOException("The WAVE source cursor exceeds its reported length.");
        }

        return (origin, length);
    }

    /// <summary>Reads the single admission state machine and optionally copies its exact source bytes.</summary>
    /// <param name="source">The borrowed input at the original RIFF header.</param>
    /// <param name="output">The stage stream, or null for metadata-only inspection.</param>
    /// <param name="expectedLength">The optional caller-captured complete byte length.</param>
    /// <param name="bounds">Verified seekable bounds only for metadata inspection; copies always drain.</param>
    /// <param name="token">Cancels each header, payload fragment, skip and validation.</param>
    /// <param name="xboxAdpcmOnly">Requires tag 0x0069 and captures its small format extension when present.</param>
    /// <param name="allowShortDataChunk">Explicitly permits only an EOF-short Xbox first-data payload.</param>
    /// <returns>Literal format fields and verified first-data and complete-source extents.</returns>
    private static async Task<WaveContainerInfo> ReadContainerAsync(Stream source, Stream? output,
        long? expectedLength, (long Start, long Length)? bounds, CancellationToken token,
        bool xboxAdpcmOnly = false, bool allowShortDataChunk = false)
    {
        var buffer = new byte[bounds.HasValue ? 16 : StreamBufferBytes];
        var total = await ReadRequiredAsync(source, output, buffer.AsMemory(0, 12), 0, expectedLength, token)
            .ConfigureAwait(false);
        if (!buffer.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !buffer.AsSpan(8, 4).SequenceEqual("WAVE"u8))
        {
            throw new InvalidWaveContainerException("The input does not contain a RIFF/WAVE header.");
        }

        var riffEnd = (long)BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4, 4)) + 8;
        (ushort Tag, ushort Channels, int Rate, int ByteRate, ushort Align, ushort Bits) format = default;
        ushort? extraSize = null;
        ushort? samplesPerBlock = null;

        while (true)
        {
            total = await ReadRequiredAsync(source, output, buffer.AsMemory(0, 8), total, expectedLength, token)
                .ConfigureAwait(false);
            var isFormat = buffer.AsSpan(0, 4).SequenceEqual("fmt "u8);
            var isData = buffer.AsSpan(0, 4).SequenceEqual("data"u8);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4, 4));
            if (isData)
            {
                if (xboxAdpcmOnly && format.Tag != XboxImaAdpcm.FormatTag)
                {
                    throw new NotSupportedException("The WAVE source does not declare Xbox ADPCM.");
                }

                if (allowShortDataChunk && format.Tag == XboxImaAdpcm.FormatTag)
                {
                    var availableOffset = total;
                    total = await CompleteSourceAsync(source, output, buffer, total, expectedLength, bounds, token)
                        .ConfigureAwait(false);
                    var available = Math.Min(size, total - availableOffset);
                    ValidateFirstData(format.Tag > 0 && format.Channels > 0 && format.Rate > 0 && format.Align > 0,
                        (uint)available, availableOffset, riffEnd);
                    var shortData = available < size;
                    if (riffEnd > total && (!shortData || riffEnd > availableOffset + size + (size & 1)))
                    {
                        throw new InvalidWaveContainerException("The declared RIFF extent exceeds actual EOF.");
                    }

                    token.ThrowIfCancellationRequested();
                    return new WaveContainerInfo(format.Tag, format.Channels, format.Rate, format.ByteRate,
                        format.Align, format.Bits, (availableOffset, available, total), size, riffEnd,
                        extraSize, samplesPerBlock);
                }

                ValidateFirstData(format.Tag > 0 && format.Channels > 0 && format.Rate > 0 && format.Align > 0,
                    size, total, riffEnd);
                var dataOffset = total;
                total = await TransferRequiredAsync(source, output, buffer, (size, total), expectedLength, bounds,
                        token)
                    .ConfigureAwait(false);
                total = await CompleteSourceAsync(source, output, buffer, total, expectedLength, bounds, token)
                    .ConfigureAwait(false);
                if (riffEnd > total)
                {
                    throw new InvalidWaveContainerException("The declared RIFF extent exceeds actual EOF.");
                }

                token.ThrowIfCancellationRequested();
                return new WaveContainerInfo(format.Tag, format.Channels, format.Rate, format.ByteRate,
                    format.Align, format.Bits, (dataOffset, size, total), size, riffEnd, extraSize, samplesPerBlock);
            }

            if (isFormat)
            {
                if (size < 16)
                {
                    throw new InvalidWaveContainerException("A WAVE format chunk is shorter than its required fields.");
                }

                total = await ReadRequiredAsync(source, output, buffer.AsMemory(0, 16), total, expectedLength, token)
                    .ConfigureAwait(false);
                format = ReadFormat(buffer);
                extraSize = null;
                samplesPerBlock = null;
                var consumedFormatBytes = 16U;
                if (xboxAdpcmOnly && format.Tag == XboxImaAdpcm.FormatTag && size == 17)
                {
                    throw new InvalidWaveContainerException("The Xbox ADPCM format extension is truncated.");
                }

                if (xboxAdpcmOnly && format.Tag == XboxImaAdpcm.FormatTag && size >= 18)
                {
                    total = await ReadRequiredAsync(source, output, buffer.AsMemory(0, 2), total, expectedLength, token)
                        .ConfigureAwait(false);
                    extraSize = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                    consumedFormatBytes = 18;
                    if (extraSize.Value > size - 18)
                    {
                        throw new InvalidWaveContainerException("The Xbox ADPCM format extension is truncated.");
                    }

                    if (extraSize.Value >= 2)
                    {
                        total = await ReadRequiredAsync(source, output, buffer.AsMemory(0, 2), total, expectedLength,
                                token)
                            .ConfigureAwait(false);
                        samplesPerBlock = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                        consumedFormatBytes = 20;
                    }
                }

                total = await TransferRequiredAsync(source, output, buffer, (size - consumedFormatBytes, total),
                        expectedLength, bounds, token)
                    .ConfigureAwait(false);
            }
            else
            {
                total = await TransferRequiredAsync(source, output, buffer, (size, total), expectedLength, bounds,
                        token)
                    .ConfigureAwait(false);
            }

            if ((size & 1) != 0)
            {
                total = await TransferRequiredAsync(source, output, buffer, (1, total), expectedLength, bounds, token)
                    .ConfigureAwait(false);
            }
        }
    }

    /// <summary>Reads literal fixed format fields without enforcing codec-specific extension or packing rules.</summary>
    /// <param name="buffer">The just-read sixteen format bytes.</param>
    /// <returns>Raw format tag, channels, signed rates, alignment and bit-width fields.</returns>
    private static (ushort Tag, ushort Channels, int Rate, int ByteRate, ushort Align, ushort Bits)
        ReadFormat(ReadOnlySpan<byte> buffer)
    {
        return (BinaryPrimitives.ReadUInt16LittleEndian(buffer),
            BinaryPrimitives.ReadUInt16LittleEndian(buffer[2..]),
            BinaryPrimitives.ReadInt32LittleEndian(buffer[4..]),
            BinaryPrimitives.ReadInt32LittleEndian(buffer[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(buffer[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(buffer[14..]));
    }

    /// <summary>Applies ordinary first-data admission independently of sample encoding.</summary>
    /// <param name="validFormat">Whether the latest format fields satisfy the four positive-field requirements.</param>
    /// <param name="size">The original first-data size.</param>
    /// <param name="total">The first sample offset relative to the RIFF origin.</param>
    /// <param name="riffEnd">The original declared RIFF endpoint relative to that origin.</param>
    /// <exception cref="InvalidWaveContainerException">Format metadata, data size or declared RIFF extent is invalid.</exception>
    private static void ValidateFirstData(bool validFormat, uint size, long total, long riffEnd)
    {
        if (!validFormat || size == 0)
        {
            throw new InvalidWaveContainerException(
                "The first WAVE data chunk lacks valid format metadata or samples.");
        }

        if (riffEnd < checked(total + size))
        {
            throw new InvalidWaveContainerException("The declared RIFF extent ends before the first data payload.");
        }
    }

    /// <summary>Copies or drains one required range, or skips it only inside verified metadata-inspection bounds.</summary>
    /// <param name="source">The exclusively borrowed input.</param>
    /// <param name="output">The stage stream, or null to discard read bytes.</param>
    /// <param name="buffer">The existing fixed working buffer.</param>
    /// <param name="range">Required payload or padding size and previously consumed relative bytes.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="bounds">Verified inspection bounds, absent for copying or forward-only input.</param>
    /// <param name="token">Cancels each fragment and both sides of a skip.</param>
    /// <returns>The updated relative source byte count.</returns>
    private static async Task<long> TransferRequiredAsync(Stream source, Stream? output, byte[] buffer,
        (long Count, long Total) range, long? expectedLength, (long Start, long Length)? bounds,
        CancellationToken token)
    {
        var count = range.Count;
        var total = range.Total;
        if (count == 0)
        {
            return total;
        }

        if (bounds is { } known)
        {
            return SkipRequired(source, count, total, expectedLength, known, token);
        }

        while (count > 0)
        {
            var block = (int)Math.Min(buffer.Length, count);
            total = await ReadRequiredAsync(source, output, buffer.AsMemory(0, block), total, expectedLength, token)
                .ConfigureAwait(false);
            count -= block;
        }

        return total;
    }

    /// <summary>Checks current geometry and moves over a required range without reading its body.</summary>
    /// <param name="source">The seekable exclusively borrowed input.</param>
    /// <param name="count">The required range length.</param>
    /// <param name="total">Previously consumed relative bytes.</param>
    /// <param name="expectedLength">The optional captured length.</param>
    /// <param name="bounds">The original absolute origin and EOF geometry.</param>
    /// <param name="token">Cancels before or after positioning.</param>
    /// <returns>The verified updated relative position.</returns>
    private static long SkipRequired(Stream source, long count, long total, long? expectedLength,
        (long Start, long Length) bounds, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        CheckStableBounds(source, bounds, expectedLength);
        if (source.Position != checked(bounds.Start + total))
        {
            throw new IOException("The WAVE source cursor changed during inspection.");
        }

        var next = checked(total + count);
        var available = bounds.Length - bounds.Start;
        if (next > available)
        {
            CheckCapturedLength(available, expectedLength, true);
            throw new InvalidWaveContainerException("A required WAVE payload or pre-data padding byte is truncated.");
        }

        CheckCapturedLength(next, expectedLength, false);
        var target = checked(bounds.Start + next);
        source.Position = target;
        if (source.Position != target)
        {
            throw new IOException("The WAVE source did not reach the verified inspection position.");
        }

        token.ThrowIfCancellationRequested();
        CheckStableBounds(source, bounds, expectedLength);
        return next;
    }

    /// <summary>Fills a required header or payload block through fragmented reads and optional exact staging writes.</summary>
    /// <param name="source">The borrowed input.</param>
    /// <param name="output">The stage stream, or null for inspection.</param>
    /// <param name="buffer">The existing buffer slice that must be filled.</param>
    /// <param name="total">Previously consumed relative bytes.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="token">Cancels each read and write.</param>
    /// <returns>The updated consumed byte count.</returns>
    private static async Task<long> ReadRequiredAsync(Stream source, Stream? output, Memory<byte> buffer,
        long total, long? expectedLength, CancellationToken token)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            token.ThrowIfCancellationRequested();
            var read = await source.ReadAsync(buffer[offset..], token).ConfigureAwait(false);
            ValidateReadCount(read, buffer.Length - offset);
            if (read == 0)
            {
                CheckCapturedLength(total, expectedLength, true);
                throw new InvalidWaveContainerException(
                    "A required WAVE header, payload or pre-data padding byte is truncated.");
            }

            total = checked(total + read);
            CheckCapturedLength(total, expectedLength, false);
            if (output != null)
            {
                await output.WriteAsync(buffer.Slice(offset, read), token).ConfigureAwait(false);
            }

            offset += read;
        }

        return total;
    }

    /// <summary>Finishes the uninterpreted suffix using verified EOF geometry or bounded sequential draining.</summary>
    /// <param name="source">The input after its complete first-data range.</param>
    /// <param name="output">The exact stage destination, or null for inspection.</param>
    /// <param name="buffer">The existing bounded buffer.</param>
    /// <param name="total">Previously consumed bytes.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="bounds">Verified metadata-only geometry, absent for copying or forward-only streams.</param>
    /// <param name="token">Cancels suffix reads, positioning and EOF checks.</param>
    /// <returns>The actual verified input length from its RIFF origin.</returns>
    private static async Task<long> CompleteSourceAsync(Stream source, Stream? output, byte[] buffer, long total,
        long? expectedLength, (long Start, long Length)? bounds, CancellationToken token)
    {
        if (bounds is { } known)
        {
            token.ThrowIfCancellationRequested();
            CheckStableBounds(source, known, expectedLength);
            if (source.Position != checked(known.Start + total))
            {
                throw new IOException("The WAVE source cursor changed during inspection.");
            }

            var endpoint = known.Length - 1;
            source.Position = endpoint;
            if (source.Position != endpoint)
            {
                throw new IOException("The WAVE source did not reach its verified final byte.");
            }

            token.ThrowIfCancellationRequested();
            CheckStableBounds(source, known, expectedLength);
            total = await ReadRequiredAsync(source, null, buffer.AsMemory(0, 1),
                endpoint - known.Start, expectedLength, token).ConfigureAwait(false);
            if (source.Position != known.Length)
            {
                throw new IOException("The WAVE source did not reach its verified EOF after the final byte.");
            }

            token.ThrowIfCancellationRequested();
            CheckStableBounds(source, known, expectedLength);
            var read = await source.ReadAsync(buffer.AsMemory(0, 1), token).ConfigureAwait(false);
            ValidateReadCount(read, 1);
            if (read != 0)
            {
                CheckCapturedLength(checked(total + read), expectedLength, false);
                throw new IOException("The WAVE source EOF changed during inspection.");
            }

            token.ThrowIfCancellationRequested();
            CheckStableBounds(source, known, expectedLength);
            if (source.Position != known.Length)
            {
                throw new IOException("The WAVE source cursor changed at its verified EOF.");
            }

            CheckCapturedLength(total, expectedLength, true);
            return total;
        }

        while (true)
        {
            token.ThrowIfCancellationRequested();
            var read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
            ValidateReadCount(read, buffer.Length);
            if (read == 0)
            {
                CheckCapturedLength(total, expectedLength, true);
                return total;
            }

            total = checked(total + read);
            CheckCapturedLength(total, expectedLength, false);
            if (output != null)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Rejects changing seekable input while preserving expected-length mismatch classifications.</summary>
    /// <param name="source">The borrowed input with initially reliable geometry.</param>
    /// <param name="bounds">The original captured origin and EOF.</param>
    /// <param name="expectedLength">The optional caller-captured complete length.</param>
    /// <exception cref="IOException">The source length changed during inspection.</exception>
    private static void CheckStableBounds(Stream source, (long Start, long Length) bounds, long? expectedLength)
    {
        var length = source.Length;
        if (length == bounds.Length)
        {
            return;
        }

        CheckCapturedLength(Math.Max(0, length - bounds.Start), expectedLength, true);
        throw new IOException("The WAVE source length changed during inspection.");
    }

    /// <summary>Rejects invalid read counts without misclassifying a broken source cursor as malformed WAVE.</summary>
    /// <param name="read">The source's actual reported count.</param>
    /// <param name="requested">The caller's maximum requested byte count.</param>
    /// <exception cref="InvalidDataException">The count lies outside the requested range.</exception>
    private static void ValidateReadCount(int read, int requested)
    {
        if (read < 0 || read > requested)
        {
            throw new InvalidDataException("The source returned an invalid read count.");
        }
    }

    /// <summary>Separates captured source-length changes from malformed-container diagnostics.</summary>
    /// <param name="total">The actual consumed or verified source bytes.</param>
    /// <param name="expectedLength">The optional caller-captured total.</param>
    /// <param name="atEnd">Whether actual or verified EOF was observed.</param>
    /// <exception cref="InvalidDataException">The source exceeds its captured length.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its captured length.</exception>
    private static void CheckCapturedLength(long total, long? expectedLength, bool atEnd)
    {
        if (expectedLength is not { } expected)
        {
            return;
        }

        if (total > expected)
        {
            throw new InvalidDataException("WAVE input exceeds its captured length.");
        }

        if (atEnd && total < expected)
        {
            throw new EndOfStreamException("WAVE input ends before its captured length.");
        }
    }
}
