using System.Runtime.ExceptionServices;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Copies a borrowed stream through one 64 KiB buffer and publishes only its complete validated payload.</summary>
/// <remarks>Callers own source lifetime and destination path policy. A sibling temporary keeps incomplete output
/// away from the destination; this does not prevent concurrent directory replacement or provide durable filesystem transactions.</remarks>
public static class StagedStreamExport
{
    private const int BufferSize = 65536;

    /// <summary>Stages, length-checks and optionally hashes an exact payload before publishing it with explicit overwrite policy.</summary>
    /// <param name="borrowedSource">A readable stream positioned at the payload; it is never disposed or rewound here.</param>
    /// <param name="destination">The caller's planned output file; its parent is created if necessary.</param>
    /// <param name="expectedLength">The exact nonnegative number of bytes required before EOF.</param>
    /// <param name="overwrite">Whether a complete staged file may replace an existing destination.</param>
    /// <param name="computeSha256">Whether to return a lowercase SHA-256 digest.</param>
    /// <param name="progress">Optional synchronous cumulative byte observations after successful temporary writes.</param>
    /// <param name="validateBeforePublish">Optional final path or policy validation after flushing and closing the temporary file.</param>
    /// <param name="cancellationToken">Cancels reads, writes, flushing and the final prepublication boundary.</param>
    /// <returns>The committed byte count and optional hash; no cancellation check occurs after publication.</returns>
    /// <exception cref="ArgumentException">The destination is empty or the stream is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The expected length is negative.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its expected length.</exception>
    /// <exception cref="InvalidDataException">The source exceeds its expected length or returns an invalid read count.</exception>
    /// <exception cref="IOException">Reading, writing, publication or temporary cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <exception cref="AggregateException">Both the operation and removal of its owned temporary file fail.</exception>
    /// <remarks>Callback failures prevent publication. Source and callback exceptions are retained; a cleanup failure is combined
    /// with the original exception. Successfully moved temporaries need no subsequent deletion.</remarks>
    public static async Task<StagedStreamExportResult> WriteAsync(Stream borrowedSource, string destination,
        long expectedLength, bool overwrite = false, bool computeSha256 = false, Action<long>? progress = null,
        Action? validateBeforePublish = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(borrowedSource);
        ArgumentException.ThrowIfNullOrEmpty(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedLength);
        if (!borrowedSource.CanRead) throw new ArgumentException("The source must be readable.", nameof(borrowedSource));
        cancellationToken.ThrowIfCancellationRequested();
        var target = Path.GetFullPath(destination);
        var directory = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, ".multitool-export-" + Guid.NewGuid().ToString("N") + ".tmp");
        var ownsTemporary = false;
        Exception? failure = null;
        StagedStreamExportResult? result = null;
        try
        {
            using var hash = computeSha256 ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
            long written = 0;
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                ownsTemporary = true;
                var buffer = new byte[BufferSize];
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = await borrowedSource.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                    if (count < 0 || count > buffer.Length)
                        throw new InvalidDataException("The source returned an invalid byte count.");
                    if (count == 0) break;
                    if (count > expectedLength - written)
                        throw new InvalidDataException("The source exceeded its expected length.");
                    await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                    written += count;
                    hash?.AppendData(buffer, 0, count);
                    progress?.Invoke(written);
                }
                if (written != expectedLength)
                    throw new EndOfStreamException("The source ended before its expected length.");
                await output.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            result = new StagedStreamExportResult(written,
                hash is null ? null : Convert.ToHexStringLower(hash.GetHashAndReset()));
            cancellationToken.ThrowIfCancellationRequested();
            validateBeforePublish?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            // Replacement preserves existing destination metadata and permits readers that share delete access.
            if (overwrite && File.Exists(target)) File.Replace(temporary, target, destinationBackupFileName: null);
            else File.Move(temporary, target, overwrite);
            ownsTemporary = false;
        }
        catch (Exception error) { failure = error; }

        if (ownsTemporary)
        {
            try { File.Delete(temporary); }
            catch (Exception cleanupFailure)
            {
                failure = failure is null ? cleanupFailure : new AggregateException(
                    "Stream export and temporary cleanup both failed.", failure, cleanupFailure);
            }
        }
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        return result!;
    }
}
