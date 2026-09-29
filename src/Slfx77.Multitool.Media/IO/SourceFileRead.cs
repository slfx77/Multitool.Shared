using System.Text;

namespace Slfx77.Multitool.Media.IO;

/// <summary>Reads decoder inputs once, optionally recording the exact raw bytes before interpretation.</summary>
public static class SourceFileRead
{
    private const int ReadChunkBytes = 64 * 1024;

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
            throw new ArgumentException("Bounded source reads require readable, seekable input.", nameof(input));
        var end = input.Length;
        var start = input.Position;
        if (start < 0 || end < start) throw new IOException("The source cursor is outside its declared extent.");
        var length = end - start;
        if (length > maximumBytes) throw new NotSupportedException("The encoded source exceeds the input byte budget.");
        var bytes = GC.AllocateUninitializedArray<byte>((int)length);
        for (var offset = 0; offset < bytes.Length;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            fingerprint?.ThrowIfCancellationRequested();
            var read = input.Read(bytes.AsSpan(offset, Math.Min(ReadChunkBytes, bytes.Length - offset)));
            if (read == 0) throw new EndOfStreamException("The encoded source was truncated while reading.");
            offset += read;
        }

        cancellationToken.ThrowIfCancellationRequested();
        fingerprint?.ThrowIfCancellationRequested();
        if (input.ReadByte() != -1 || input.Length != end)
            throw new IOException("The encoded source changed length while reading.");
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
        if (fingerprint is null) return File.ReadAllBytes(path);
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
    /// <remarks>File access failures propagate. The fingerprint includes the BOM and undecodable raw bytes.</remarks>
    public static string ReadAllText(string path, SourceReadFingerprint? fingerprint = null)
    {
        if (fingerprint is null) return File.ReadAllText(path);
        var bytes = ReadAllBytes(path, fingerprint);
        fingerprint.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(bytes, false);
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        var text = reader.ReadToEnd();
        fingerprint.ThrowIfCancellationRequested();
        return text;
    }
}
