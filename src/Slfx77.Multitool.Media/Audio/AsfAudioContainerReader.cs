using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Inspects ordinary ASF audio admission through bounded metadata reads without decoding or transcoding.</summary>
/// <remarks>
///     Requires a complete header object graph, file properties, a valid audio stream declaration and its matching
///     data object. Header and subobject sizes retain their signed-int upper bound; data objects may be larger.
///     Audio WAVEFORMATEX fields need only positive tag, channels, unsigned sample rate and block alignment, plus
///     a nonzero masked stream number. File identity and packet count follow the last file-properties object.
///     Timing retains the last positive finite play-duration-minus-preroll value, including one preceding later
///     nonpositive timing. Data payload and suffix contents are opaque. Admission does not establish codec support.
///     Callers must provide stable, exclusive access during inspection. No additional object-count limit is imposed.
/// </remarks>
public static class AsfAudioContainerReader
{
    private const int HeaderBytes = 30;
    private const int ObjectHeaderBytes = 24;
    private const int FilePropertiesBytes = 104;
    private const int StreamPropertiesBytes = 78;
    private const int DataHeaderBytes = 50;
    private const int DrainBufferBytes = 64 * 1024;

    private static readonly byte[] HeaderGuid =
        [0x30, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11, 0xA6, 0xD9, 0x00, 0xAA, 0x00, 0x62, 0xCE, 0x6C];

    private static readonly byte[] DataGuid =
        [0x36, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11, 0xA6, 0xD9, 0x00, 0xAA, 0x00, 0x62, 0xCE, 0x6C];

    private static readonly byte[] FilePropertiesGuid =
        [0xA1, 0xDC, 0xAB, 0x8C, 0x47, 0xA9, 0xCF, 0x11, 0x8E, 0xE4, 0x00, 0xC0, 0x0C, 0x20, 0x53, 0x65];

    private static readonly byte[] StreamPropertiesGuid =
        [0x91, 0x07, 0xDC, 0xB7, 0xB7, 0xA9, 0xCF, 0x11, 0x8E, 0xE6, 0x00, 0xC0, 0x0C, 0x20, 0x53, 0x65];

    private static readonly byte[] AudioMediaGuid =
        [0x40, 0x9E, 0x69, 0xF8, 0x4D, 0x5B, 0xCF, 0x11, 0xA8, 0xFD, 0x00, 0x80, 0x5F, 0x5C, 0x44, 0x2B];

    /// <summary>Inspects an ASF header at the current cursor while preserving borrowed source ownership.</summary>
    /// <param name="borrowedSource">Readable source at its ASF header; it is never closed here.</param>
    /// <param name="expectedLength">Optional captured bytes from the current ASF origin through EOF.</param>
    /// <param name="cancellationToken">Cancels headers, bounded draining, skips and final EOF admission.</param>
    /// <returns>
    ///     Immutable duration, total extent and first audio format, or null for an ordinary malformed or non-audio
    ///     container.
    /// </returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentException">The input is unreadable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Expected length is negative.</exception>
    /// <exception cref="EndOfStreamException">Actual EOF precedes captured expected length.</exception>
    /// <exception cref="InvalidDataException">The input exceeds captured length or reports invalid read counts.</exception>
    /// <exception cref="IOException">External input I/O, cursor restoration or stable-geometry checks fail.</exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <remarks>
    ///     Seekable input is restored in finally after success or failure. Verified seekable bodies are skipped with
    ///     a 104-byte header buffer, bounds and length checks, plus proof of the actual last byte and EOF. Seekable
    ///     input without Length support is drained and restored. Forward-only input uses a 64 KiB buffer, consumes
    ///     every byte on successful admission and never queries Length or Position. Invalid input may stop early.
    /// </remarks>
    public static async Task<AsfAudioContainerInfo?> ReadAsync(Stream borrowedSource, long? expectedLength = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(borrowedSource);
        if (!borrowedSource.CanRead)
        {
            throw new ArgumentException("ASF input must be readable.", nameof(borrowedSource));
        }

        if (expectedLength is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedLength));
        }

        long? start = borrowedSource.CanSeek ? borrowedSource.Position : null;
        try
        {
            return await ReadContainerAsync(borrowedSource, expectedLength, CaptureBounds(borrowedSource, start),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (start is { } origin)
            {
                borrowedSource.Position = origin;
            }
        }
    }

    /// <summary>Captures reliable seekable origin and EOF bounds, or selects draining when Length is unsupported.</summary>
    /// <param name="source">The exclusively borrowed input.</param>
    /// <param name="start">The captured seekable origin, or null for forward-only input.</param>
    /// <returns>Verified absolute geometry, or null when all bodies must be read.</returns>
    private static (long Start, long Length)? CaptureBounds(Stream source, long? start)
    {
        if (start is not { } origin)
        {
            return null;
        }

        if (origin < 0)
        {
            throw new IOException("The ASF source reports a negative cursor.");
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
            throw new IOException("The ASF source cursor exceeds its reported length.");
        }

        return (origin, length);
    }

    /// <summary>Admits the bounded header graph and matching data extent before verifying every remaining source byte.</summary>
    /// <param name="source">The borrowed input at the original ASF header.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="bounds">Verified seekable geometry, or null for bounded sequential reads.</param>
    /// <param name="token">Cancels reads, skips and final admission.</param>
    /// <returns>Admitted metadata, or null for ordinary invalid ASF framing or audio declarations.</returns>
    private static async Task<AsfAudioContainerInfo?> ReadContainerAsync(Stream source, long? expectedLength,
        (long Start, long Length)? bounds, CancellationToken token)
    {
        var buffer = new byte[bounds.HasValue ? FilePropertiesBytes : DrainBufferBytes];
        if (await ReadRequiredAsync(source, buffer.AsMemory(0, HeaderBytes), 0, expectedLength, token)
                .ConfigureAwait(false) is not { } total)
        {
            return null;
        }

        if (!buffer.AsSpan(0, 16).SequenceEqual(HeaderGuid) || buffer[28] != 1 || buffer[29] != 2)
        {
            return null;
        }

        var headerSize64 = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(16, 8));
        if (headerSize64 < HeaderBytes || headerSize64 > int.MaxValue)
        {
            return null;
        }

        var headerSize = (int)headerSize64;
        if (bounds is { } available && headerSize > available.Length - available.Start)
        {
            return null;
        }

        var objectCount = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(24, 4));
        if (objectCount == 0 || objectCount > (headerSize - HeaderBytes) / ObjectHeaderBytes)
        {
            return null;
        }

        var fileId = new byte[16];
        var header = await ReadHeaderObjectsAsync(source, buffer, fileId, (headerSize, objectCount),
            expectedLength, bounds, token).ConfigureAwait(false);
        if (header is not { } properties)
        {
            return null;
        }

        total = properties.Total;
        if (await ReadRequiredAsync(source, buffer.AsMemory(0, DataHeaderBytes), total, expectedLength, token)
                .ConfigureAwait(false) is not { } dataTotal)
        {
            return null;
        }

        if (!buffer.AsSpan(0, 16).SequenceEqual(DataGuid) || !buffer.AsSpan(24, 16).SequenceEqual(fileId)
                                                          || buffer[48] != 1 || buffer[49] != 1)
        {
            return null;
        }

        var dataSize = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(16, 8));
        var packetCount = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(40, 8));
        if (dataSize < DataHeaderBytes || dataSize > long.MaxValue || properties.PacketCount == 0
            || packetCount != properties.PacketCount)
        {
            return null;
        }

        if (await MoveRequiredAsync(source, buffer, ((long)dataSize - DataHeaderBytes, dataTotal), expectedLength,
                bounds, token).ConfigureAwait(false) is not { } payloadEnd)
        {
            return null;
        }

        if (await CompleteSourceAsync(source, buffer, payloadEnd, expectedLength, bounds, token)
                .ConfigureAwait(false) is not { } actualLength)
        {
            return null;
        }

        token.ThrowIfCancellationRequested();
        return new AsfAudioContainerInfo(properties.Duration, actualLength, properties.FirstAudioStream);
    }

    /// <summary>Reads exactly the declared subobjects while retaining the latest file identity and positive timing.</summary>
    /// <param name="source">The borrowed source after the initial thirty-byte header.</param>
    /// <param name="buffer">The fixed working buffer.</param>
    /// <param name="fileId">The fixed sixteen-byte destination for the last file identity.</param>
    /// <param name="header">The original bounded header size and object count.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="bounds">Verified seekable geometry when available.</param>
    /// <param name="token">Cancels headers and body traversal.</param>
    /// <returns>Exact header endpoint, latest packet count, retained positive duration and first audio format, or null.</returns>
    private static async Task<(long Total, ulong PacketCount, double? Duration, AsfAudioStreamFormat FirstAudioStream)?>
        ReadHeaderObjectsAsync(Stream source,
            byte[] buffer, byte[] fileId, (int Size, uint Count) header, long? expectedLength,
            (long Start, long Length)? bounds, CancellationToken token)
    {
        long total = HeaderBytes;
        ulong packets = 0;
        double? duration = null;
        var hasFile = false;
        AsfAudioStreamFormat? firstAudioStream = null;
        for (var index = 0U; index < header.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var offset = total;
            if (offset > header.Size - ObjectHeaderBytes)
            {
                return null;
            }

            if (await ReadRequiredAsync(source, buffer.AsMemory(0, ObjectHeaderBytes), total, expectedLength, token)
                    .ConfigureAwait(false) is not { } headerEnd)
            {
                return null;
            }

            total = headerEnd;
            var size64 = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(16, 8));
            if (size64 < ObjectHeaderBytes || size64 > int.MaxValue || size64 > (ulong)(header.Size - offset))
            {
                return null;
            }

            var size = (int)size64;
            var isFile = buffer.AsSpan(0, 16).SequenceEqual(FilePropertiesGuid);
            var isStream = buffer.AsSpan(0, 16).SequenceEqual(StreamPropertiesGuid);
            if (isFile)
            {
                if (size < FilePropertiesBytes)
                {
                    return null;
                }

                if (await ReadRequiredAsync(source, buffer.AsMemory(ObjectHeaderBytes,
                            FilePropertiesBytes - ObjectHeaderBytes), total, expectedLength, token)
                        .ConfigureAwait(false) is not { } fieldsEnd)
                {
                    return null;
                }

                total = fieldsEnd;
                buffer.AsSpan(24, 16).CopyTo(fileId);
                packets = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(56, 8));
                duration = ReadPositiveDuration(buffer, duration);
                hasFile = true;
            }
            else if (isStream)
            {
                var stream = await ReadStreamObjectAsync(source, buffer, (offset, size, total), expectedLength,
                    bounds, token).ConfigureAwait(false);
                if (stream is not { } fields)
                {
                    return null;
                }

                total = fields.Total;
                firstAudioStream ??= fields.Audio;
            }

            if (await MoveRequiredAsync(source, buffer, (offset + size - total, total), expectedLength, bounds, token)
                    .ConfigureAwait(false) is not { } objectEnd)
            {
                return null;
            }

            total = objectEnd;
        }

        return total == header.Size && hasFile && firstAudioStream.HasValue
            ? (total, packets, duration, firstAudioStream.Value)
            : null;
    }

    /// <summary>Bounds-checks stream properties and validates only the legacy positive audio fields.</summary>
    /// <param name="source">The borrowed source after this object's twenty-four-byte header.</param>
    /// <param name="buffer">The existing fixed working buffer.</param>
    /// <param name="objectRange">The object's relative origin, size and current consumed position.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="bounds">Verified seekable geometry when available.</param>
    /// <param name="token">Cancels fixed-field reads.</param>
    /// <returns>The updated cursor and literal audio fields (null for a non-audio stream), or null for an invalid object.</returns>
    private static async Task<(long Total, AsfAudioStreamFormat? Audio)?> ReadStreamObjectAsync(Stream source,
        byte[] buffer,
        (long Offset, int Size, long Total) objectRange, long? expectedLength,
        (long Start, long Length)? bounds, CancellationToken token)
    {
        if (objectRange.Size < StreamPropertiesBytes)
        {
            return null;
        }

        if (await ReadRequiredAsync(source, buffer.AsMemory(ObjectHeaderBytes,
                    StreamPropertiesBytes - ObjectHeaderBytes), objectRange.Total, expectedLength, token)
                .ConfigureAwait(false) is not { } total)
        {
            return null;
        }

        var typeBytes = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(64, 4));
        var errorBytes = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(68, 4));
        if ((long)StreamPropertiesBytes + typeBytes + errorBytes > objectRange.Size)
        {
            return null;
        }

        var isAudio = buffer.AsSpan(24, 16).SequenceEqual(AudioMediaGuid);
        AsfAudioStreamFormat? audio = null;
        if (isAudio)
        {
            if (typeBytes < 16)
            {
                return null;
            }

            if (await ReadRequiredAsync(source, buffer.AsMemory(StreamPropertiesBytes, 16), total, expectedLength,
                        token)
                    .ConfigureAwait(false) is not { } waveEnd)
            {
                return null;
            }

            total = waveEnd;
            if (!HasPositiveAudioFields(buffer))
            {
                return null;
            }

            audio = new AsfAudioStreamFormat(
                BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(72)),
                BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(78)),
                BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(80)),
                BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(82)),
                BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(86)),
                BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(90)),
                BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(92)));
        }

        if (bounds is { } known)
        {
            CheckStableBounds(source, known, expectedLength);
        }

        return (total, audio);
    }

    /// <summary>Checks the original audio-admission fields without inferring a codec or PCM frame shape.</summary>
    /// <param name="buffer">The stream-properties prefix including sixteen WAVEFORMATEX bytes.</param>
    /// <returns>Whether tag, channels, unsigned sample rate, alignment and masked stream number are positive.</returns>
    private static bool HasPositiveAudioFields(ReadOnlySpan<byte> buffer)
    {
        return BinaryPrimitives.ReadUInt16LittleEndian(buffer[78..]) > 0
               && BinaryPrimitives.ReadUInt16LittleEndian(buffer[80..]) > 0
               && BinaryPrimitives.ReadUInt32LittleEndian(buffer[82..]) > 0
               && BinaryPrimitives.ReadUInt16LittleEndian(buffer[90..]) > 0
               && (BinaryPrimitives.ReadUInt16LittleEndian(buffer[72..]) & 0x7F) > 0;
    }

    /// <summary>Updates timing only when the current file-properties duration minus preroll is positive and finite.</summary>
    /// <param name="buffer">The fixed file-properties prefix.</param>
    /// <param name="previous">A preceding positive duration, retained for later unknown or nonpositive declarations.</param>
    /// <returns>The current positive duration or the previous known duration.</returns>
    private static double? ReadPositiveDuration(ReadOnlySpan<byte> buffer, double? previous)
    {
        var play = BinaryPrimitives.ReadUInt64LittleEndian(buffer[64..]);
        var preroll = BinaryPrimitives.ReadUInt64LittleEndian(buffer[80..]);
        var seconds = play / 10_000_000d - preroll / 1_000d;
        return seconds > 0 && double.IsFinite(seconds) ? seconds : previous;
    }

    /// <summary>Fills one fixed header using fragmented reads, returning null for ordinary premature EOF.</summary>
    /// <param name="source">The borrowed input.</param>
    /// <param name="buffer">The working slice that must be filled.</param>
    /// <param name="total">Previously consumed relative bytes.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="token">Cancels every read, including a source that requests cancellation while reporting EOF.</param>
    /// <returns>The updated relative byte count, or null for a truncated required region.</returns>
    private static async Task<long?> ReadRequiredAsync(Stream source, Memory<byte> buffer, long total,
        long? expectedLength, CancellationToken token)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            token.ThrowIfCancellationRequested();
            var read = await source.ReadAsync(buffer[offset..], token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            ValidateReadCount(read, buffer.Length - offset);
            if (read == 0)
            {
                CheckCapturedLength(total, expectedLength, true);
                return null;
            }

            total = checked(total + read);
            CheckCapturedLength(total, expectedLength, false);
            offset += read;
        }

        return total;
    }

    /// <summary>Skips only inside stable verified bounds, or drains the required range through the fixed buffer.</summary>
    /// <param name="source">The exclusively borrowed input.</param>
    /// <param name="buffer">The existing bounded working buffer.</param>
    /// <param name="range">Required bytes and the current relative position.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="bounds">Verified seekable geometry, absent when all bytes must be read.</param>
    /// <param name="token">Cancels each fragment and both sides of a skip.</param>
    /// <returns>The updated position, or null when the required object body is truncated.</returns>
    private static async Task<long?> MoveRequiredAsync(Stream source, byte[] buffer, (long Count, long Total) range,
        long? expectedLength, (long Start, long Length)? bounds, CancellationToken token)
    {
        var total = range.Total;
        var count = range.Count;
        token.ThrowIfCancellationRequested();
        if (count == 0)
        {
            return total;
        }

        if (bounds is { } known)
        {
            CheckStableBounds(source, known, expectedLength);
            CheckPosition(source, known.Start + total);
            var available = known.Length - known.Start;
            if (count > available - total)
            {
                CheckCapturedLength(available, expectedLength, true);
                return null;
            }

            var next = checked(total + count);
            CheckCapturedLength(next, expectedLength, false);
            source.Position = checked(known.Start + next);
            CheckPosition(source, known.Start + next);
            token.ThrowIfCancellationRequested();
            CheckStableBounds(source, known, expectedLength);
            return next;
        }

        while (count > 0)
        {
            var block = (int)Math.Min(buffer.Length, count);
            if (await ReadRequiredAsync(source, buffer.AsMemory(0, block), total, expectedLength, token)
                    .ConfigureAwait(false) is not { } updated)
            {
                return null;
            }

            total = updated;
            count -= block;
        }

        return total;
    }

    /// <summary>Verifies the actual final byte and EOF for seekable input, or drains every opaque suffix byte.</summary>
    /// <param name="source">The input after the complete declared data object.</param>
    /// <param name="buffer">The existing bounded buffer.</param>
    /// <param name="total">Previously consumed relative bytes.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="bounds">Verified seekable geometry when available.</param>
    /// <param name="token">Cancels positioning, endpoint reading, draining and EOF checks.</param>
    /// <returns>The verified actual origin-to-EOF length, or null when the reported last byte does not exist.</returns>
    private static async Task<long?> CompleteSourceAsync(Stream source, byte[] buffer, long total,
        long? expectedLength, (long Start, long Length)? bounds, CancellationToken token)
    {
        if (bounds is { } known)
        {
            token.ThrowIfCancellationRequested();
            CheckStableBounds(source, known, expectedLength);
            CheckPosition(source, known.Start + total);
            var endpoint = known.Length - 1;
            source.Position = endpoint;
            CheckPosition(source, endpoint);
            token.ThrowIfCancellationRequested();
            CheckStableBounds(source, known, expectedLength);
            if (await ReadRequiredAsync(source, buffer.AsMemory(0, 1), endpoint - known.Start, expectedLength, token)
                    .ConfigureAwait(false) is not { } actualEnd)
            {
                return null;
            }

            CheckPosition(source, known.Length);
            CheckStableBounds(source, known, expectedLength);
            var read = await source.ReadAsync(buffer.AsMemory(0, 1), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            ValidateReadCount(read, 1);
            if (read != 0)
            {
                CheckCapturedLength(checked(actualEnd + read), expectedLength, false);
                throw new IOException("The ASF source EOF changed during inspection.");
            }

            CheckStableBounds(source, known, expectedLength);
            CheckPosition(source, known.Length);
            CheckCapturedLength(actualEnd, expectedLength, true);
            return actualEnd;
        }

        while (true)
        {
            token.ThrowIfCancellationRequested();
            var read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            ValidateReadCount(read, buffer.Length);
            if (read == 0)
            {
                CheckCapturedLength(total, expectedLength, true);
                return total;
            }

            total = checked(total + read);
            CheckCapturedLength(total, expectedLength, false);
        }
    }

    /// <summary>Rejects changing seekable geometry without relabeling captured-length failures as malformed ASF.</summary>
    /// <param name="source">The input with previously reliable geometry.</param>
    /// <param name="bounds">The original origin and EOF.</param>
    /// <param name="expectedLength">The optional caller-captured length.</param>
    private static void CheckStableBounds(Stream source, (long Start, long Length) bounds, long? expectedLength)
    {
        var length = source.Length;
        if (length == bounds.Length)
        {
            return;
        }

        CheckCapturedLength(Math.Max(0, length - bounds.Start), expectedLength, true);
        throw new IOException("The ASF source length changed during inspection.");
    }

    /// <summary>Checks that reads or positioning did not move the source away from its verified cursor.</summary>
    /// <param name="source">The borrowed seekable input.</param>
    /// <param name="expected">The exact expected absolute position.</param>
    private static void CheckPosition(Stream source, long expected)
    {
        if (source.Position != expected)
        {
            throw new IOException("The ASF source cursor changed during inspection.");
        }
    }

    /// <summary>Preserves broken source read-count errors as transport failures.</summary>
    /// <param name="read">The reported actual read count.</param>
    /// <param name="requested">The maximum requested count.</param>
    private static void ValidateReadCount(int read, int requested)
    {
        if (read < 0 || read > requested)
        {
            throw new InvalidDataException("The source returned an invalid read count.");
        }
    }

    /// <summary>Distinguishes captured input shrinkage and growth from ordinary invalid container framing.</summary>
    /// <param name="total">Actual consumed or verified relative bytes.</param>
    /// <param name="expectedLength">The optional captured complete length.</param>
    /// <param name="atEnd">Whether actual or verified EOF was observed.</param>
    private static void CheckCapturedLength(long total, long? expectedLength, bool atEnd)
    {
        if (expectedLength is not { } expected)
        {
            return;
        }

        if (total > expected)
        {
            throw new InvalidDataException("ASF input exceeds its captured length.");
        }

        if (atEnd && total < expected)
        {
            throw new EndOfStreamException("ASF input ends before its captured length.");
        }
    }
}
