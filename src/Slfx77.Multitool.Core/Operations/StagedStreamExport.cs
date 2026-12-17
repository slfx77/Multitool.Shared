using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Stages copied or generated stream content and publishes only its complete validated payload.</summary>
/// <remarks>
///     Callers own source lifetime and destination path policy. A sibling temporary keeps incomplete output
///     away from the destination; this does not prevent concurrent directory replacement or provide durable filesystem
///     transactions.
/// </remarks>
public static class StagedStreamExport
{
    private const int BufferSize = 65536;

    /// <summary>Identifies the exact failed owning-copy input that must retire before its caller's source lease.</summary>
    public const string InputRetirementDataKey = "StagedStreamExport.InputRetirement";

    /// <summary>Identifies an independent input-close failure while preserving the original export failure.</summary>
    public const string InputCleanupFailureDataKey = "StagedStreamExport.InputCleanupFailure";

    /// <summary>Identifies unfinished output-stream-before-temporary cleanup for explicit caller retirement.</summary>
    public const string OutputRetirementDataKey = "StagedStreamExport.OutputRetirement";

    /// <summary>Identifies an independent output-close failure while preserving the original operation failure.</summary>
    public const string OutputCleanupFailureDataKey = "StagedStreamExport.OutputCleanupFailure";

    private static readonly IReadOnlyList<IReadOnlyList<string>> InputRetirementStages =
        [[OutputRetirementDataKey], [InputRetirementDataKey]];

    private static readonly IReadOnlyList<IReadOnlyList<string>> OutputRetirementStages = [[OutputRetirementDataKey]];

    /// <summary>Finds already failed output and input cleanup without releasing either or replaying the export.</summary>
    /// <param name="failure">The completed export failure or aggregate containing its original marked failures.</param>
    /// <returns>A cached output-before-input owner, or null when no cleanup retirement was declared.</returns>
    /// <remarks>
    ///     Retain this owner before the original source lease and retry explicitly after the operation drains.
    ///     Lookup uses only this exporter's asynchronous output and input markers; it discovers no unrelated media owners.
    /// </remarks>
    public static IAsyncDisposable? GetInputRetirement(Exception failure)
    {
        return MediaInputRetirement.GetRetirement(failure, "StagedStreamExport.ProjectedInputRetirement",
            InputRetirementStages, [], static resource => resource as IAsyncDisposable
                                                          ?? throw new InvalidOperationException(
                                                              "An export input retirement marker must support asynchronous disposal."));
    }

    /// <summary>Finds failed staging cleanup without releasing resources or replaying the producer.</summary>
    /// <param name="failure">The fully published staging failure or aggregate containing its marked originals.</param>
    /// <returns>A cached stream-before-exact-temporary owner, or null when no output retirement was declared.</returns>
    /// <remarks>
    ///     Retain the result before source leases and directory cleanup, then retry only after users drain.
    ///     Lookup observes only declared asynchronous output ownership and never infers ownership from a path.
    /// </remarks>
    public static IAsyncDisposable? GetOutputRetirement(Exception failure)
    {
        return MediaInputRetirement.GetRetirement(failure, "StagedStreamExport.ProjectedOutputRetirement",
            OutputRetirementStages, [], static resource => resource as IAsyncDisposable
                                                           ?? throw new InvalidOperationException(
                                                               "An export output retirement marker must support asynchronous disposal."));
    }

    /// <summary>Owns an input cursor and closes it before publishing its complete, length-checked payload.</summary>
    /// <param name="ownedSource">The exact readable input, transferred at entry and never reopened or rewound.</param>
    /// <param name="destination">The caller's planned output file.</param>
    /// <param name="expectedLength">The exact nonnegative number of bytes required before EOF.</param>
    /// <param name="computeSha256">Whether to return a lowercase SHA-256 digest.</param>
    /// <param name="progress">Optional cumulative observations after successful temporary writes.</param>
    /// <param name="validateBeforePublish">Final path validation, invoked only after successful input retirement.</param>
    /// <param name="cancellationToken">Cancels copying and publication; input cleanup is still awaited.</param>
    /// <returns>The committed byte count and optional digest, after the exact input has closed.</returns>
    /// <exception cref="ArgumentException">A declaration or input capability is invalid; a nonnull input is still retired.</exception>
    /// <exception cref="EndOfStreamException">The input ends before the expected length.</exception>
    /// <exception cref="InvalidDataException">The input exceeds its expected length or returns an invalid read count.</exception>
    /// <exception cref="IOException">Reading, input retirement, staging or publication fails.</exception>
    /// <exception cref="OperationCanceledException">The original operation or input retirement is canceled.</exception>
    /// <remarks>
    ///     Uses the borrowed export's same bounded copier, hash and staging implementation. A failed close
    ///     prevents publication and is attempted only once, leaving its existing MediaInputOwner reachable under
    ///     InputRetirementDataKey for explicit retry. An independent close failure is attached to the original read,
    ///     cancellation or staging failure under InputCleanupFailureDataKey. The caller's source object and lease are
    ///     never owned. Existing destinations are never replaced. Transfer includes preflight failure and cancellation;
    ///     callers must not dispose the cursor again.
    /// </remarks>
    public static async Task<StagedStreamExportResult> WriteOwnedAsync(Stream ownedSource, string destination,
        long expectedLength, bool computeSha256 = false, Action<long>? progress = null,
        Action? validateBeforePublish = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ownedSource);
        var owner = new MediaInputOwner(ownedSource);
        var closeAttempted = false;
        var closed = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await WriteCoreAsync(ownedSource, destination, expectedLength, false, computeSha256,
                null, progress, validateBeforePublish, cancellationToken, async () =>
                {
                    closeAttempted = true;
                    await owner.DisposeAsync().ConfigureAwait(false);
                    closed = true;
                }).ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            if (!closeAttempted)
            {
                try
                {
                    await owner.DisposeAsync().ConfigureAwait(false);
                    closed = true;
                }
                catch (Exception cleanupFailure)
                {
                    failure.Data[InputCleanupFailureDataKey] = cleanupFailure;
                }
            }

            if (!closed)
            {
                failure.Data[InputRetirementDataKey] = owner;
            }

            throw;
        }
    }

    /// <summary>
    ///     Stages, length-checks and optionally hashes an exact payload before publishing it with explicit overwrite
    ///     policy.
    /// </summary>
    /// <param name="borrowedSource">A readable stream positioned at the payload; it is never disposed or rewound here.</param>
    /// <param name="destination">The caller's planned output file; its parent is created if necessary.</param>
    /// <param name="expectedLength">The exact nonnegative number of bytes required before EOF.</param>
    /// <param name="overwrite">Whether a complete staged file may replace an existing destination.</param>
    /// <param name="computeSha256">Whether to return a lowercase SHA-256 digest.</param>
    /// <param name="progress">Optional synchronous cumulative byte observations after successful temporary writes.</param>
    /// <param name="validateBeforePublish">
    ///     Optional final path or policy validation after flushing and closing the temporary
    ///     file.
    /// </param>
    /// <param name="cancellationToken">Cancels reads, writes, flushing and the final prepublication boundary.</param>
    /// <returns>The committed byte count and optional hash; no cancellation check occurs after publication.</returns>
    /// <exception cref="ArgumentException">The destination is empty or the stream is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The expected length is negative.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its expected length.</exception>
    /// <exception cref="InvalidDataException">The source exceeds its expected length or returns an invalid read count.</exception>
    /// <exception cref="IOException">Reading, writing, publication or temporary cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <exception cref="AggregateException">Both the operation and removal of its owned temporary file fail.</exception>
    /// <remarks>
    ///     Callback failures prevent publication. Source and callback exceptions are retained; a cleanup failure is combined
    ///     with the original exception. Successfully moved temporaries need no subsequent deletion.
    /// </remarks>
    public static async Task<StagedStreamExportResult> WriteAsync(Stream borrowedSource, string destination,
        long expectedLength, bool overwrite = false, bool computeSha256 = false, Action<long>? progress = null,
        Action? validateBeforePublish = null, CancellationToken cancellationToken = default)
    {
        return await WriteCoreAsync(borrowedSource, destination, expectedLength, overwrite, computeSha256,
            null, progress, validateBeforePublish, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Verifies an exact payload's SHA-256 digest before publishing any destination file.</summary>
    /// <param name="borrowedSource">A readable stream positioned at the payload; it is never disposed or rewound here.</param>
    /// <param name="destination">The caller's planned output file; its parent is created after argument validation.</param>
    /// <param name="expectedLength">The exact nonnegative number of bytes required before EOF.</param>
    /// <param name="expectedSha256">Exactly 64 ASCII hexadecimal digits, compared without regard to letter case.</param>
    /// <param name="overwrite">Whether a fully verified staged file may replace an existing destination.</param>
    /// <param name="progress">Optional synchronous cumulative byte observations after temporary writes.</param>
    /// <param name="validateBeforePublish">Optional final policy check, invoked only after length and digest verification.</param>
    /// <param name="cancellationToken">Cancels copying, flushing and the final prepublication boundary.</param>
    /// <returns>The committed byte count and verified lowercase SHA-256 digest.</returns>
    /// <exception cref="ArgumentException">An argument is invalid, including a malformed expected digest.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its expected length.</exception>
    /// <exception cref="InvalidDataException">The length, read count or SHA-256 digest does not match the expected payload.</exception>
    /// <exception cref="IOException">Reading, writing, publication or temporary cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <exception cref="AggregateException">Both the operation and removal of its owned temporary file fail.</exception>
    /// <remarks>
    ///     Malformed digests are rejected before reading or filesystem changes. Digest mismatch prevents the final
    ///     policy callback and leaves existing output intact. Copying and publication share the ordinary export
    ///     implementation.
    /// </remarks>
    public static async Task<StagedStreamExportResult> WriteVerifiedAsync(Stream borrowedSource, string destination,
        long expectedLength, string expectedSha256, bool overwrite = false, Action<long>? progress = null,
        Action? validateBeforePublish = null, CancellationToken cancellationToken = default)
    {
        ValidateExpectedSha256(expectedSha256);
        return await WriteCoreAsync(borrowedSource, destination, expectedLength, overwrite, true,
            expectedSha256, progress, validateBeforePublish, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Generates content directly into a temporary file and publishes it only after generation succeeds.</summary>
    /// <param name="destination">The caller's planned output file; its parent is created after argument validation.</param>
    /// <param name="write">
    ///     Writes the complete payload to the borrowed output stream. The callback must finish all work
    ///     before returning and must not close or retain the stream.
    /// </param>
    /// <param name="overwrite">Whether complete generated content may replace an existing destination.</param>
    /// <param name="validateBeforePublish">
    ///     Optional final path or policy validation after flushing and closing the temporary
    ///     file.
    /// </param>
    /// <param name="cancellationToken">Cancels generation, flushing and the final prepublication boundary.</param>
    /// <returns>The committed file length and a null SHA-256 digest; no cancellation check occurs after publication.</returns>
    /// <exception cref="ArgumentException">The destination is empty.</exception>
    /// <exception cref="ArgumentNullException">The generation callback is null.</exception>
    /// <exception cref="IOException">Writing, publication or temporary cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <exception cref="AggregateException">Both the operation and removal of its owned temporary file fail.</exception>
    /// <remarks>
    ///     No payload copy or whole-content buffer is created here. The callback controls its own allocation and
    ///     cancellation behavior. Callback failures prevent publication and are retained; a cleanup failure is combined with
    ///     the original exception. The output is writable and seekable, allowing formats that finalize headers after writing.
    /// </remarks>
    public static async Task<StagedStreamExportResult> WriteGeneratedAsync(string destination,
        Func<Stream, CancellationToken, Task> write, bool overwrite = false,
        Action? validateBeforePublish = null, CancellationToken cancellationToken = default)
    {
        return await WriteGeneratedAsync(destination, write, StagedStreamPublicationPolicy.PreserveDestinationMetadata,
            overwrite, validateBeforePublish, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Generates staged content with an explicit destination-installation policy.</summary>
    /// <param name="destination">The caller's planned final file; its parent is created after argument validation.</param>
    /// <param name="write">Produces complete content into the borrowed output and finishes all work before returning.</param>
    /// <param name="publicationPolicy">
    ///     Preserves existing destination metadata or installs the temporary with ordinary move
    ///     semantics.
    /// </param>
    /// <param name="overwrite">Whether the caller permits replacing an existing destination.</param>
    /// <param name="validateBeforePublish">Optional final validation after temporary output has flushed and closed.</param>
    /// <param name="cancellationToken">Cancels generation, flushing and the last prepublication boundary.</param>
    /// <returns>The installed byte count and a null digest, with no postpublication cancellation check.</returns>
    /// <exception cref="ArgumentException">The destination is empty.</exception>
    /// <exception cref="ArgumentNullException">The generation callback is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The publication policy is undefined; no filesystem or producer work has
    ///     started.
    /// </exception>
    /// <exception cref="IOException">Generation, publication or temporary cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled before publication.</exception>
    /// <exception cref="AggregateException">Generation or publication and temporary deletion both fail.</exception>
    /// <remarks>
    ///     The existing overload retains its metadata-preserving default. Move always uses File.Move with the caller's
    ///     overwrite value. A producer that owns an input must close it before returning when source-close-before-publication
    ///     is required; this exporter never acquires or releases that source. Callback failures remain authoritative and
    ///     an independent temporary-deletion failure is retained alongside them by the same staging implementation.
    /// </remarks>
    public static Task<StagedStreamExportResult> WriteGeneratedAsync(string destination,
        Func<Stream, CancellationToken, Task> write, StagedStreamPublicationPolicy publicationPolicy,
        bool overwrite = false, Action? validateBeforePublish = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(destination);
        ArgumentNullException.ThrowIfNull(write);
        if (!Enum.IsDefined(publicationPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(publicationPolicy));
        }

        return StageAsync(destination, overwrite, publicationPolicy, false, null, async (output, _, token) =>
        {
            await write(output, token).ConfigureAwait(false);
            return output.Length;
        }, validateBeforePublish, cancellationToken);
    }

    /// <summary>Validates digest syntax before an owning caller creates temporary storage.</summary>
    /// <param name="expectedSha256">Exactly 64 ASCII hexadecimal digits.</param>
    /// <exception cref="ArgumentNullException">The expected digest is null.</exception>
    /// <exception cref="ArgumentException">The expected digest is not a complete hexadecimal SHA-256 value.</exception>
    internal static void ValidateExpectedSha256(string expectedSha256)
    {
        ArgumentNullException.ThrowIfNull(expectedSha256);
        if (expectedSha256.Length != 64 || !expectedSha256.All(char.IsAsciiHexDigit))
        {
            throw new ArgumentException("A SHA-256 digest requires exactly 64 ASCII hexadecimal digits.",
                nameof(expectedSha256));
        }
    }

    /// <summary>Copies through one bounded buffer and publishes only after all requested checks succeed.</summary>
    /// <param name="borrowedSource">Caller-owned input positioned at its payload.</param>
    /// <param name="destination">The planned output path.</param>
    /// <param name="expectedLength">Exact required length before EOF.</param>
    /// <param name="overwrite">Whether verified output may replace an existing file.</param>
    /// <param name="computeSha256">Whether the caller requests a returned digest.</param>
    /// <param name="expectedSha256">Optional already syntax-validated digest checked before publication.</param>
    /// <param name="progress">Optional cumulative progress observer.</param>
    /// <param name="validateBeforePublish">Optional final policy check after content validation.</param>
    /// <param name="cancellationToken">Cancellation observed before publication only.</param>
    /// <param name="retireBeforePublish">Optional owning-input cleanup, awaited after staging closes and before publication.</param>
    /// <returns>The committed payload's byte count and optional digest.</returns>
    private static async Task<StagedStreamExportResult> WriteCoreAsync(Stream borrowedSource, string destination,
        long expectedLength, bool overwrite, bool computeSha256, string? expectedSha256, Action<long>? progress,
        Action? validateBeforePublish, CancellationToken cancellationToken, Func<ValueTask>? retireBeforePublish = null)
    {
        ArgumentNullException.ThrowIfNull(borrowedSource);
        ArgumentException.ThrowIfNullOrEmpty(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedLength);
        if (!borrowedSource.CanRead)
        {
            throw new ArgumentException("The source must be readable.", nameof(borrowedSource));
        }

        return await StageAsync(destination, overwrite, StagedStreamPublicationPolicy.PreserveDestinationMetadata,
            computeSha256, expectedSha256,
            (output, hash, token) => CopyAsync(borrowedSource, output, expectedLength, hash, progress, token),
            validateBeforePublish, cancellationToken, retireBeforePublish).ConfigureAwait(false);
    }

    /// <summary>Creates and publishes one temporary, retiring failed output before deleting its exact file.</summary>
    /// <param name="destination">The validated destination path, resolved before creating its parent directory.</param>
    /// <param name="overwrite">Whether complete content may replace an existing file.</param>
    /// <param name="publicationPolicy">
    ///     The validated per-operation installation semantics; existing callers preserve
    ///     destination metadata.
    /// </param>
    /// <param name="computeSha256">Whether to provide the producer a digest accumulator and return its final value.</param>
    /// <param name="expectedSha256">Optional syntax-validated digest checked after closing the temporary file.</param>
    /// <param name="write">Produces the payload without closing the borrowed stream and returns its completed length.</param>
    /// <param name="validateBeforePublish">Optional final policy check after content validation and stream closure.</param>
    /// <param name="cancellationToken">Cancellation observed before publication only.</param>
    /// <param name="retireBeforePublish">Optional owning-input cleanup, awaited before path validation and installation.</param>
    /// <param name="storage">Optional internal operation-local output fault seam; null uses the actual filesystem.</param>
    /// <returns>The committed payload length and optional digest.</returns>
    /// <remarks>
    ///     Producer, validation and filesystem failures retain their original exception. A secondary output-close
    ///     failure is attached as a diagnostic; failed close retains stream-before-temporary ownership without retry.
    ///     Independent temporary-deletion failure retains the existing two-cause aggregate and final raw owner.
    ///     Nested output owners retire first. Publication is the final cancellation boundary.
    /// </remarks>
    internal static async Task<StagedStreamExportResult> StageAsync(string destination, bool overwrite,
        StagedStreamPublicationPolicy publicationPolicy, bool computeSha256, string? expectedSha256,
        Func<Stream, IncrementalHash?, CancellationToken, Task<long>> write,
        Action? validateBeforePublish, CancellationToken cancellationToken, Func<ValueTask>? retireBeforePublish = null,
        IStagedExportOutputStorage? storage = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var target = Path.GetFullPath(destination);
        var directory = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, ".multitool-export-" + Guid.NewGuid().ToString("N") + ".tmp");
        var ownsTemporary = false;
        var outputCloseAttempted = false;
        var outputClosed = false;
        MediaInputOwner? outputOwner = null;
        StagedExportTemporaryFile? temporaryOwner = null;
        Exception? failure = null;
        StagedStreamExportResult? result = null;
        try
        {
            using var hash = computeSha256 ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
            var output = storage is null
                ? new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 1, FileOptions.Asynchronous | FileOptions.SequentialScan)
                : storage.OpenNew(temporary);
            ownsTemporary = true;
            temporaryOwner = new StagedExportTemporaryFile(temporary, storage is null ? File.Delete : storage.Delete);
            outputOwner = new MediaInputOwner(output);
            var written = await write(output, hash, cancellationToken).ConfigureAwait(false);
            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
            outputCloseAttempted = true;
            await outputOwner.DisposeAsync().ConfigureAwait(false);
            outputClosed = true;

            result = new StagedStreamExportResult(written,
                hash is null ? null : Convert.ToHexStringLower(hash.GetHashAndReset()));
            cancellationToken.ThrowIfCancellationRequested();
            if (expectedSha256 is not null &&
                !string.Equals(result.Sha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The source SHA-256 digest does not match its expected hash.");
            }

            if (retireBeforePublish is not null)
            {
                await retireBeforePublish().ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }

            validateBeforePublish?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            if (publicationPolicy == StagedStreamPublicationPolicy.PreserveDestinationMetadata && overwrite &&
                File.Exists(target))
            {
                // Existing callers keep replacement metadata and compatible delete-sharing behavior.
                File.Replace(temporary, target, null);
            }
            else
            {
                File.Move(temporary, target, overwrite);
            }

            ownsTemporary = false;
        }
        catch (Exception error)
        {
            failure = error;
        }

        if (outputOwner is not null && !outputCloseAttempted)
        {
            try
            {
                await outputOwner.DisposeAsync().ConfigureAwait(false);
                outputClosed = true;
            }
            catch (Exception cleanupFailure)
            {
                if (failure is null)
                {
                    failure = cleanupFailure;
                }
                else
                {
                    failure.Data[OutputCleanupFailureDataKey] =
                        failure.Data[OutputCleanupFailureDataKey] is Exception prior
                            ? new AggregateException("Output close failed at multiple staging levels.", prior,
                                cleanupFailure)
                            : cleanupFailure;
                }
            }
        }

        if (ownsTemporary)
        {
            if (outputOwner is not null && !outputClosed)
            {
                // Do not delete an output whose exact cursor still needs to close, even on delete-sharing filesystems.
                RetainOutputFailure(failure!, new MediaInputOwner(outputOwner, temporaryOwner!));
            }
            else
            {
                try
                {
                    await temporaryOwner!.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanupFailure)
                {
                    if (failure is null)
                    {
                        failure = cleanupFailure;
                        RetainOutputFailure(failure, temporaryOwner!);
                    }
                    else
                    {
                        RetainOutputFailure(failure, temporaryOwner!);
                        var outputRetirement = failure.Data[OutputRetirementDataKey];
                        failure = new AggregateException(
                            "Stream export and temporary cleanup both failed.", failure, cleanupFailure);
                        failure.Data[OutputRetirementDataKey] = outputRetirement;
                    }
                }
            }
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return result!;
    }

    /// <summary>Appends exact outer output prerequisites after any already declared nested output owner.</summary>
    /// <param name="failure">The original failure still receiving its complete retirement markers.</param>
    /// <param name="owner">Only this stage's unfinished stream and exact temporary, in their existing order.</param>
    /// <remarks>Raw markers are composed directly; cached projection is valid only after all outer stages settle.</remarks>
    private static void RetainOutputFailure(Exception failure, IAsyncDisposable owner)
    {
        var prior = MediaInputRetirement.CreateRetirement(failure, OutputRetirementStages, [],
            static resource => resource as IAsyncDisposable
                               ?? throw new InvalidOperationException(
                                   "An export output retirement marker must support asynchronous disposal."));
        failure.Data[OutputRetirementDataKey] = prior is null ? owner : new MediaInputOwner(prior, owner);
    }

    /// <summary>Copies an exact payload through one 64 KiB buffer without closing either borrowed stream.</summary>
    /// <param name="borrowedSource">Readable input positioned at the payload.</param>
    /// <param name="output">Writable temporary file owned by the staging operation.</param>
    /// <param name="expectedLength">Exact required number of bytes before EOF.</param>
    /// <param name="hash">Optional accumulator updated after each successful write.</param>
    /// <param name="progress">Optional cumulative byte observer, invoked after writing and hashing.</param>
    /// <param name="cancellationToken">Cancels input reads and output writes.</param>
    /// <returns>The copied length, which must equal the expected length.</returns>
    /// <exception cref="EndOfStreamException">The source ends before its expected length.</exception>
    /// <exception cref="InvalidDataException">The source exceeds its expected length or returns an invalid read count.</exception>
    private static async Task<long> CopyAsync(Stream borrowedSource, Stream output, long expectedLength,
        IncrementalHash? hash, Action<long>? progress, CancellationToken cancellationToken)
    {
        var buffer = new byte[BufferSize];
        long written = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = await borrowedSource.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (count < 0 || count > buffer.Length)
            {
                throw new InvalidDataException("The source returned an invalid byte count.");
            }

            if (count == 0)
            {
                break;
            }

            if (count > expectedLength - written)
            {
                throw new InvalidDataException("The source exceeded its expected length.");
            }

            await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            written += count;
            hash?.AppendData(buffer, 0, count);
            progress?.Invoke(written);
        }

        if (written != expectedLength)
        {
            throw new EndOfStreamException("The source ended before its expected length.");
        }

        return written;
    }
}
