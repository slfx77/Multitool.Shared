using System.Security.Cryptography;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Hashes exact input bytes with optional bounded snapshot copying.</summary>
public static class VideoPosterContentHash
{
    /// <summary>The temporary snapshot limit on every platform, separate from the persistent application cache budget.</summary>
    public const long MaximumSnapshotBytes = 512L * 1024 * 1024;

    /// <summary>The largest requested input read and temporary managed copy buffer.</summary>
    public const int BufferBytes = 64 * 1024;

    /// <summary>Hashes a complete file and optionally copies those same bytes to a private snapshot.</summary>
    /// <param name="input">
    ///     Borrowed readable stream. Seekable input is read from zero; nonseekable input is consumed from its
    ///     current position and requires a snapshot. Without a snapshot, the owner must prevent mutation through decoding.
    /// </param>
    /// <param name="snapshot">An empty, caller-owned writable seekable stream, or null to reuse protected input.</param>
    /// <param name="cancellationToken">Cancels before and after every bounded read/write.</param>
    /// <returns>The 32-byte content digest; seekable input and an optional snapshot are rewound on success.</returns>
    /// <exception cref="NotSupportedException">The optional snapshot would exceed its admitted disk bound.</exception>
    /// <exception cref="IOException">Input is truncated or changes length while hashing.</exception>
    /// <remarks>
    ///     A snapshot describes exactly the captured bytes, not an atomic observation of concurrent external writes.
    ///     Unknown-length input reads at most the snapshot limit plus one byte, rejecting rather than writing the excess byte.
    ///     Neither borrowed stream is disposed, and positions are not restored on failure.
    /// </remarks>
    public static ValueTask<byte[]> ReadAsync(Stream input, Stream? snapshot,
        CancellationToken cancellationToken = default)
    {
        return ReadAsync(input, snapshot, MaximumSnapshotBytes, cancellationToken);
    }

    /// <summary>Uses the production copy loop with a smaller snapshot bound for focused resource-limit tests.</summary>
    /// <param name="input">Borrowed source, with the same positioning contract as the public method.</param>
    /// <param name="snapshot">Optional borrowed empty snapshot.</param>
    /// <param name="maximumSnapshotBytes">Positive bound no larger than the fixed public 512 MiB policy.</param>
    /// <param name="cancellationToken">Cancellation checked around every bounded read, write and flush.</param>
    /// <returns>The exact captured digest after successful rewind.</returns>
    internal static async ValueTask<byte[]> ReadAsync(Stream input, Stream? snapshot, long maximumSnapshotBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSnapshotBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumSnapshotBytes, MaximumSnapshotBytes);
        if (!input.CanRead || (!input.CanSeek && snapshot is null))
        {
            throw new ArgumentException(
                "Poster hashing requires readable input and a snapshot for nonseekable streams.", nameof(input));
        }

        if (snapshot is not null && (!snapshot.CanWrite || !snapshot.CanSeek || snapshot.Length != 0))
        {
            throw new ArgumentException("A poster snapshot must be empty, writable and seekable.", nameof(snapshot));
        }

        cancellationToken.ThrowIfCancellationRequested();
        long? length = input.CanSeek ? input.Length : null;
        if (length < 0)
        {
            throw new IOException("The source reported a negative length while hashing poster content.");
        }

        if (snapshot is not null && length > maximumSnapshotBytes)
        {
            throw new NotSupportedException("The source exceeds the 512 MiB portable poster snapshot profile.");
        }

        if (input.CanSeek)
        {
            input.Position = 0;
        }

        if (snapshot is not null)
        {
            snapshot.Position = 0;
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferBytes];
        long total = 0;
        while (length is null || total < length.Value)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = length is { } knownLength ? knownLength - total : maximumSnapshotBytes - total;
            var requested = (int)Math.Min(buffer.Length, length is null ? remaining + 1 : remaining);
            var count = await input.ReadAsync(buffer.AsMemory(0, requested), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (count < 0 || count > requested)
            {
                throw new InvalidDataException(
                    "The source returned an invalid byte count while hashing poster content.");
            }

            if (count == 0)
            {
                if (length is not null)
                {
                    throw new EndOfStreamException("The source ended while hashing poster content.");
                }

                break;
            }

            if (snapshot is not null && count > maximumSnapshotBytes - total)
            {
                throw new NotSupportedException("The source exceeds the 512 MiB portable poster snapshot profile.");
            }

            hash.AppendData(buffer, 0, count);
            if (snapshot is not null)
            {
                await snapshot.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            total += count;
        }

        if (length is not null && input.Length != length.Value)
        {
            throw new IOException("The source length changed while hashing poster content.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (snapshot is not null)
        {
            await snapshot.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (input.CanSeek)
        {
            input.Position = 0;
        }

        if (snapshot is not null)
        {
            snapshot.Position = 0;
        }

        return hash.GetHashAndReset();
    }
}
