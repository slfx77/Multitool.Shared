using System.Buffers;
using System.Text;

namespace Slfx77.Multitool.Media.IO;

/// <summary>Reads decoder inputs once, optionally recording the exact raw bytes before interpretation.</summary>
public static class SourceFileRead
{
    private const int ReadChunkBytes = 64 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>Decodes bounded UTF-8 text and hashes its original bytes without retaining a complete encoded copy.</summary>
    /// <param name="input">
    ///     Readable borrowed input, consumed from its current position through EOF and left open on every
    ///     outcome.
    /// </param>
    /// <param name="maximumBytes">Maximum encoded byte count, including a UTF-8 BOM; zero permits only empty remaining input.</param>
    /// <param name="cancellationToken">Cancels around bounded reads, extent verification and result publication.</param>
    /// <returns>Owned text, the consumed encoded byte count and the lowercase SHA-256 of those exact bytes.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentException">The input is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The byte budget is negative or exceeds the managed array limit.</exception>
    /// <exception cref="NotSupportedException">The remaining encoded input exceeds the byte budget.</exception>
    /// <exception cref="DecoderFallbackException">The input contains invalid UTF-8; no other encoding is inferred.</exception>
    /// <exception cref="IOException">Reading fails, or a seekable input changes its declared extent.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled.</exception>
    /// <remarks>
    ///     A leading UTF-8 BOM remains U+FEFF in the text, matching strict UTF-8 byte decoding, and participates
    ///     in the digest. Read requests are at most 64 KiB. Seekable inputs are checked before decoding and again
    ///     at EOF; forward-only overflow consumes at most one excess byte. The complete decoded string and decoder
    ///     buffers remain necessary. The caller serializes access; this does not freeze same-length mutations.
    /// </remarks>
    public static SourceTextReadResult ReadToEndUtf8(Stream input, int maximumBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBytes, Array.MaxLength);
        cancellationToken.ThrowIfCancellationRequested();
        if (!input.CanRead)
        {
            throw new ArgumentException("The source must be readable.", nameof(input));
        }

        long? end = null;
        long? length = null;
        if (input.CanSeek)
        {
            end = input.Length;
            var start = input.Position;
            if (start < 0 || end.Value < start)
            {
                throw new IOException("The source cursor is outside its declared extent.");
            }

            length = end.Value - start;
            if (length > maximumBytes)
            {
                throw new NotSupportedException("The encoded source exceeds the input byte budget.");
            }
        }

        using var stream = new SourceTextReadStream(input, null, length, maximumBytes, cancellationToken);
        using var reader = new StreamReader(stream, StrictUtf8, false, ReadChunkBytes);
        var text = reader.ReadToEnd();
        cancellationToken.ThrowIfCancellationRequested();
        if (end is { } capturedEnd)
        {
            var extra = input.ReadByte();
            cancellationToken.ThrowIfCancellationRequested();
            if (extra != -1 || input.Length != capturedEnd)
            {
                throw new IOException("The encoded source changed length while reading.");
            }
        }

        Span<byte> digest = stackalloc byte[32];
        stream.CompleteHash(digest);
        var result = new SourceTextReadResult(text, checked((int)stream.BytesRead), Convert.ToHexStringLower(digest));
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Reads a borrowed input to EOF within a retained-byte budget, including forward-only archive entries.</summary>
    /// <param name="input">Readable input consumed from its current position and left open on every outcome.</param>
    /// <param name="maximumBytes">Maximum result size; zero permits only an empty remaining input.</param>
    /// <param name="cancellationToken">Cancels between bounded reads and copies, and before returning the result.</param>
    /// <returns>One independently owned contiguous encoded payload.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentException">The input is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is outside the managed array range.</exception>
    /// <exception cref="NotSupportedException">The remaining payload exceeds the budget.</exception>
    /// <exception cref="IOException">Reading fails, or a seekable input changes its declared extent.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled.</exception>
    /// <remarks>
    ///     Seekable inputs use one payload allocation. Forward-only inputs retain at most the budget in
    ///     chunks, then allocate the result; peak payload storage is at most twice the budget plus chunk
    ///     metadata. Read requests are at most 64 KiB. An oversized forward-only input consumes at most
    ///     one byte beyond the budget. The caller serializes access and owns the stream lifetime.
    /// </remarks>
    public static byte[] ReadToEndBytes(Stream input, int maximumBytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBytes, Array.MaxLength);
        cancellationToken.ThrowIfCancellationRequested();
        if (!input.CanRead)
        {
            throw new ArgumentException("The source must be readable.", nameof(input));
        }

        return input.CanSeek
            ? ReadBoundedBytes(input, maximumBytes, null, cancellationToken)
            : ReadForwardBytes(input, maximumBytes, cancellationToken);
    }

    /// <summary>Copies one complete remaining input into borrowed output with bounded scratch memory.</summary>
    /// <param name="input">Readable input consumed from its current position and left open on every outcome.</param>
    /// <param name="output">Writable output advanced by accepted bytes and left open without flushing or rewinding.</param>
    /// <param name="maximumBytes">Inclusive encoded-input limit no greater than Array.MaxLength; zero admits empty input.</param>
    /// <param name="cancellationToken">Cancels between at most 64 KiB reads and writes and before successful return.</param>
    /// <returns>The exact count copied after verifying the original seekable extent or forward-only EOF.</returns>
    /// <exception cref="ArgumentNullException">Either borrowed stream is null.</exception>
    /// <exception cref="ArgumentException">Input is unreadable or output is unwritable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The input budget is outside the managed array range.</exception>
    /// <exception cref="NotSupportedException">The remaining encoded input exceeds the byte budget.</exception>
    /// <exception cref="IOException">Input or output fails, or a seekable input is truncated or changes extent.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled.</exception>
    /// <remarks>
    ///     Seekable input retains the existing captured remaining-length precheck, exact read and one-byte EOF
    ///     probe followed by its final Length check. Forward-only overflow consumes at most one excess byte;
    ///     that byte is never written. Working memory is one pooled 64 KiB buffer, returned before completion.
    ///     Partial output remains when copying, extent verification or cancellation fails. The caller serializes
    ///     both streams and provides distinct nonoverlapping input and output storage; no snapshot or rollback is
    ///     created here. Same-length external mutations are not detected.
    /// </remarks>
    public static int CopyToEnd(Stream input, Stream output, int maximumBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBytes, Array.MaxLength);
        cancellationToken.ThrowIfCancellationRequested();
        if (!input.CanRead)
        {
            throw new ArgumentException("The source must be readable.", nameof(input));
        }

        if (!output.CanWrite)
        {
            throw new ArgumentException("The destination must be writable.", nameof(output));
        }

        long? capturedEnd = null;
        var limit = maximumBytes;
        if (input.CanSeek)
        {
            capturedEnd = input.Length;
            var start = input.Position;
            if (start < 0 || capturedEnd.Value < start)
            {
                throw new IOException("The source cursor is outside its declared extent.");
            }

            var remaining = capturedEnd.Value - start;
            if (remaining > maximumBytes)
            {
                throw new NotSupportedException("The encoded source exceeds the input byte budget.");
            }

            limit = (int)remaining;
        }

        var buffer = ArrayPool<byte>.Shared.Rent(ReadChunkBytes);
        try
        {
            var copied = 0;
            while (copied < limit)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var requested = Math.Min(ReadChunkBytes, limit - copied);
                var read = input.Read(buffer.AsSpan(0, requested));
                if ((uint)read > (uint)requested)
                {
                    throw new IOException("The source cursor returned an invalid read count.");
                }

                if (read == 0)
                {
                    if (capturedEnd is not null)
                    {
                        throw new EndOfStreamException("The encoded source was truncated while reading.");
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    return copied;
                }

                cancellationToken.ThrowIfCancellationRequested();
                output.Write(buffer.AsSpan(0, read));
                cancellationToken.ThrowIfCancellationRequested();
                copied += read;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var extra = input.ReadByte();
            if (capturedEnd is { } end)
            {
                if (extra != -1 || input.Length != end)
                {
                    throw new IOException("The encoded source changed length while reading.");
                }
            }
            else
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (extra != -1)
                {
                    throw new NotSupportedException("The encoded source exceeds the input byte budget.");
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            return copied;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, true);
        }
    }

    /// <summary>Retains bounded chunks without seeking or repeatedly growing and copying a contiguous buffer.</summary>
    /// <param name="input">Borrowed forward-only input, already validated as readable.</param>
    /// <param name="maximumBytes">Validated result budget no greater than the managed array limit.</param>
    /// <param name="cancellationToken">Cancellation checked around reads, allocations and each chunk copy.</param>
    /// <returns>The exact bytes before EOF, independently owned by the caller.</returns>
    /// <exception cref="NotSupportedException">A byte exists beyond the permitted payload.</exception>
    private static byte[] ReadForwardBytes(Stream input, int maximumBytes, CancellationToken cancellationToken)
    {
        List<byte[]> chunks = [];
        var total = 0;
        var atEnd = false;
        while (total < maximumBytes && !atEnd)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var chunk = GC.AllocateUninitializedArray<byte>(Math.Min(ReadChunkBytes, maximumBytes - total));
            var filled = 0;
            while (filled < chunk.Length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var read = input.Read(chunk.AsSpan(filled));
                cancellationToken.ThrowIfCancellationRequested();
                if (read == 0)
                {
                    atEnd = true;
                    break;
                }

                filled += read;
            }

            if (filled != 0)
            {
                chunks.Add(chunk);
            }

            total += filled;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!atEnd)
        {
            var extra = input.ReadByte();
            cancellationToken.ThrowIfCancellationRequested();
            if (extra != -1)
            {
                throw new NotSupportedException("The encoded source exceeds the input byte budget.");
            }
        }

        var bytes = GC.AllocateUninitializedArray<byte>(total);
        var offset = 0;
        foreach (var chunk in chunks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(chunk.Length, total - offset);
            chunk.AsSpan(0, count).CopyTo(bytes.AsSpan(offset));
            offset += count;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return bytes;
    }

    /// <summary>Reads a file within an explicit input budget, checking cancellation between bounded reads.</summary>
    /// <param name="path">The exact source file, opened once for reading.</param>
    /// <param name="maximumBytes">Maximum retained encoded input size; zero permits only an empty file.</param>
    /// <param name="fingerprint">Optional transcript recording the same complete bytes returned to the decoder.</param>
    /// <param name="cancellationToken">Cancels before allocation, between reads and around fingerprint recording.</param>
    /// <returns>One owned contiguous input buffer; it does not include parser or decoded-output allocations.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The input budget is negative or exceeds the runtime array limit.</exception>
    /// <exception cref="NotSupportedException">The file exceeds the explicit budget.</exception>
    /// <exception cref="IOException">The file cannot be read or changes length during the read.</exception>
    /// <exception cref="OperationCanceledException">The caller or fingerprint lifetime is canceled.</exception>
    /// <remarks>
    ///     The existing fingerprint framing is preserved. This does not promise a filesystem snapshot;
    ///     same-length external changes may still be observed on platforms that permit concurrent writers.
    /// </remarks>
    public static byte[] ReadAllBytes(string path, int maximumBytes, SourceReadFingerprint? fingerprint = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBytes, Array.MaxLength);
        cancellationToken.ThrowIfCancellationRequested();
        fingerprint?.ThrowIfCancellationRequested();
        var fullPath = Path.GetFullPath(path);
        using var input = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            1, FileOptions.SequentialScan);
        return ReadRemainingBytes(input, fullPath, maximumBytes, fingerprint, cancellationToken);
    }

    /// <summary>Reads a borrowed source's complete remaining extent with an optional exact-byte fingerprint.</summary>
    /// <param name="input">Readable seekable input, consumed from its current position and left open.</param>
    /// <param name="identity">The original ordinal source identity recorded without path interpretation.</param>
    /// <param name="maximumBytes">Maximum retained byte count, checked before allocating or reading the payload.</param>
    /// <param name="fingerprint">Optional exact-byte transcript and independent cancellation lifetime.</param>
    /// <param name="cancellationToken">Cancels before allocation, between at most 64 KiB reads and around recording.</param>
    /// <returns>Owned remaining bytes matching the recorded fingerprint; no partial entry is recorded on read failure.</returns>
    /// <exception cref="ArgumentNullException">The input or identity is null.</exception>
    /// <exception cref="ArgumentException">The input cannot read and seek.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The byte budget is outside the managed array range.</exception>
    /// <exception cref="NotSupportedException">The remaining extent exceeds the byte budget.</exception>
    /// <exception cref="IOException">The source changes length, is truncated or cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The operation or fingerprint lifetime is canceled.</exception>
    /// <remarks>
    ///     Use when ownership requires the complete encoded result, such as exact PNG passthrough.
    ///     This preserves the ordinary byte-record transcript schema, unlike decoder read observation.
    ///     Access is serialized by the caller; the borrowed stream is not a filesystem snapshot.
    /// </remarks>
    public static byte[] ReadRemainingBytes(Stream input, string identity, int maximumBytes,
        SourceReadFingerprint? fingerprint = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var bytes = ReadBoundedBytes(input, maximumBytes, fingerprint, cancellationToken);
        fingerprint?.Record(identity, bytes);
        cancellationToken.ThrowIfCancellationRequested();
        fingerprint?.ThrowIfCancellationRequested();
        return bytes;
    }

    /// <summary>Reads the known remaining extent once without retaining partially read content on failure.</summary>
    /// <param name="input">Borrowed readable seekable input, consumed from its current position to EOF and left open.</param>
    /// <param name="maximumBytes">The allocation ceiling, checked before allocating or reading payload bytes.</param>
    /// <param name="fingerprint">Optional cancellation owner; this helper never records a partial transcript entry.</param>
    /// <param name="cancellationToken">Operation cancellation checked between at most 64 KiB read requests.</param>
    /// <returns>The complete remaining bytes after verifying the original extent and EOF.</returns>
    /// <exception cref="IOException">The input is truncated or grows while being read.</exception>
    internal static byte[] ReadBoundedBytes(Stream input, int maximumBytes, SourceReadFingerprint? fingerprint,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBytes, Array.MaxLength);
        cancellationToken.ThrowIfCancellationRequested();
        fingerprint?.ThrowIfCancellationRequested();
        if (!input.CanRead || !input.CanSeek)
        {
            throw new ArgumentException("Bounded source reads require readable, seekable input.", nameof(input));
        }

        var end = input.Length;
        var start = input.Position;
        if (start < 0 || end < start)
        {
            throw new IOException("The source cursor is outside its declared extent.");
        }

        var length = end - start;
        if (length > maximumBytes)
        {
            throw new NotSupportedException("The encoded source exceeds the input byte budget.");
        }

        var bytes = GC.AllocateUninitializedArray<byte>((int)length);
        for (var offset = 0; offset < bytes.Length;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            fingerprint?.ThrowIfCancellationRequested();
            var read = input.Read(bytes.AsSpan(offset, Math.Min(ReadChunkBytes, bytes.Length - offset)));
            if (read == 0)
            {
                throw new EndOfStreamException("The encoded source was truncated while reading.");
            }

            offset += read;
        }

        cancellationToken.ThrowIfCancellationRequested();
        fingerprint?.ThrowIfCancellationRequested();
        if (input.ReadByte() != -1 || input.Length != end)
        {
            throw new IOException("The encoded source changed length while reading.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        fingerprint?.ThrowIfCancellationRequested();
        return bytes;
    }

    /// <summary>Reads a complete file and optionally records its full path and the returned bytes.</summary>
    /// <param name="path">The source file to read using the normal <see cref="File.ReadAllBytes(string)" /> behavior.</param>
    /// <param name="fingerprint">The optional owning read transcript; null uses the normal file operation directly.</param>
    /// <returns>The independently owned raw file bytes supplied to the fingerprint, without a second file read.</returns>
    /// <exception cref="OperationCanceledException">The fingerprint token is canceled before or after IO or during hashing.</exception>
    /// <remarks>File access failures propagate. Synchronous file IO is checked for cancellation around the read.</remarks>
    public static byte[] ReadAllBytes(string path, SourceReadFingerprint? fingerprint = null)
    {
        if (fingerprint is null)
        {
            return File.ReadAllBytes(path);
        }

        fingerprint.ThrowIfCancellationRequested();
        var fullPath = Path.GetFullPath(path);
        var bytes = File.ReadAllBytes(fullPath);
        fingerprint.ThrowIfCancellationRequested();
        fingerprint.Record(fullPath, bytes);
        fingerprint.ThrowIfCancellationRequested();
        return bytes;
    }

    /// <summary>Reads text with the normal UTF-8 default and BOM detection, optionally fingerprinting the raw file bytes.</summary>
    /// <param name="path">The source text file.</param>
    /// <param name="fingerprint">
    ///     The optional read transcript; null delegates directly to
    ///     <see cref="File.ReadAllText(string)" />.
    /// </param>
    /// <returns>The decoded text, preserving the file reader's encoding detection and replacement behavior.</returns>
    /// <exception cref="OperationCanceledException">The fingerprint token is canceled around IO, hashing, or text decoding.</exception>
    /// <remarks>
    ///     File access failures propagate. The fingerprint includes the BOM and undecodable raw bytes.
    ///     Tracked reads hash bounded raw chunks while decoding, without retaining a complete encoded payload.
    ///     Positive file extents preserve the previous byte reader's captured length and truncation checks;
    ///     zero-length handles read through EOF. This does not freeze same-length external mutations.
    /// </remarks>
    public static string ReadAllText(string path, SourceReadFingerprint? fingerprint = null)
    {
        if (fingerprint is null)
        {
            return File.ReadAllText(path);
        }

        fingerprint.ThrowIfCancellationRequested();
        var fullPath = Path.GetFullPath(path);
        using var input = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            1, FileOptions.SequentialScan);
        var length = input.CanSeek ? input.Length : 0;
        if (length > Array.MaxLength)
        {
            throw new IOException("The encoded text file exceeds the supported byte length.");
        }

        return ReadText(input, fullPath, fingerprint, length == 0 ? null : length);
    }

    /// <summary>Decodes a borrowed complete text input while retaining its ordinary exact-byte fingerprint.</summary>
    /// <param name="input">
    ///     Readable input consumed from its current position to the requested boundary and left open on every
    ///     outcome.
    /// </param>
    /// <param name="identity">The original ordinal identity, already normalized by the owning file or source adapter.</param>
    /// <param name="fingerprint">Borrowed transcript whose cancellation applies between every raw read.</param>
    /// <param name="length">
    ///     Optional captured positive file extent; null reads through EOF, including zero-length file
    ///     handles.
    /// </param>
    /// <returns>Owned text with the existing UTF-8 default, BOM detection and replacement behavior.</returns>
    /// <exception cref="ArgumentNullException">An input, identity or transcript is null.</exception>
    /// <exception cref="ArgumentException">The input is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A supplied captured extent is not positive.</exception>
    /// <exception cref="EndOfStreamException">The input ends before the captured extent.</exception>
    /// <exception cref="OperationCanceledException">The transcript lifetime is canceled.</exception>
    /// <remarks>
    ///     Read failures publish no partial entry. The decoder retains its text result and fixed-size buffers,
    ///     while raw payload hashing retains no complete copy. Access and transcript publication are serialized by the caller.
    /// </remarks>
    internal static string ReadText(Stream input, string identity, SourceReadFingerprint fingerprint,
        long? length = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(fingerprint);
        fingerprint.ThrowIfCancellationRequested();
        if (length is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        if (!input.CanRead)
        {
            throw new ArgumentException("The source must be readable.", nameof(input));
        }

        using var stream = new SourceTextReadStream(input, fingerprint, length);
        using var reader = new StreamReader(stream, Encoding.UTF8, true, ReadChunkBytes);
        var text = reader.ReadToEnd();
        fingerprint.ThrowIfCancellationRequested();
        Span<byte> digest = stackalloc byte[32];
        stream.CompleteHash(digest);
        fingerprint.RecordDigest(identity, stream.BytesRead, digest);
        fingerprint.ThrowIfCancellationRequested();
        return text;
    }
}
