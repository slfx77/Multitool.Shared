using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Shares protected input, bounded content hashing and persistent poster storage across format adapters.</summary>
public static class CachedVideoPoster
{
    /// <summary>Reuses a caller's immutable prepared file for validation, hashing and cached poster decoding.</summary>
    /// <param name="immutablePath">Fully qualified prepared file retained unchanged by the caller through completion.</param>
    /// <param name="reference">Original source occurrence; temporary file names never replace this identity.</param>
    /// <param name="originalFileName">Original interpretation basename.</param>
    /// <param name="cellPixels">Positive square pixel ceiling, at most the shared fitting limit.</param>
    /// <param name="policy">Immutable decoder and pixel recipes.</param>
    /// <param name="cache">The application's optional persistent storage owner.</param>
    /// <param name="validate">
    ///     Borrows the stream at zero before cache lookup; native readers may also open the same path
    ///     read-only.
    /// </param>
    /// <param name="decode">Borrows the rewound stream and returns independent bounded RGBA pixels.</param>
    /// <param name="cancellationToken">Cancels hashing, validation, decoding and cache access.</param>
    /// <returns>Owned pixels, or null when the admitted input has no poster.</returns>
    /// <exception cref="ArgumentException">The path, basename, occurrence or pixel limit is invalid.</exception>
    /// <exception cref="IOException">Prepared input access or callback processing fails.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <remarks>
    ///     No second snapshot is created. The caller owns the file and source lease and guarantees immutable bytes
    ///     on every platform. A FileShare.Read handle additionally prevents ordinary writes and deletion on Windows.
    ///     Callbacks must finish native requests and release their handles before returning, without disposing the borrowed
    ///     stream.
    ///     Hashing uses bounded buffers; source size and native decoder resource admission remain caller responsibilities.
    /// </remarks>
    public static async ValueTask<DecodedImage?> ReadPreparedFileAsync(string immutablePath, AssetReference reference,
        string originalFileName, int cellPixels, VideoPosterCachePolicy policy, ApplicationThumbnailCache cache,
        Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(immutablePath);
        if (!Path.IsPathFullyQualified(immutablePath))
        {
            throw new ArgumentException("A prepared media file requires a fully qualified path.",
                nameof(immutablePath));
        }

        ValidateArguments(reference, originalFileName, cellPixels, policy, cache, validate, decode);
        cancellationToken.ThrowIfCancellationRequested();
        await using var input = new FileStream(immutablePath, FileMode.Open, FileAccess.Read, FileShare.Read,
            VideoPosterContentHash.BufferBytes, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await ReadProtectedAsync(input, null, reference, originalFileName, cellPixels, policy, cache,
            validate, decode, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Validates exact captured bytes, then reuses or decodes an owned poster under a complete pixel identity.</summary>
    /// <param name="source">The caller-leased folder source whose Windows stream prevents ordinary concurrent writes.</param>
    /// <param name="reference">The exact source and relative loose-file occurrence.</param>
    /// <param name="originalFileName">Original basename used by format interpretation and cache identity.</param>
    /// <param name="cellPixels">Positive square poster bound, at most the shared fitting limit.</param>
    /// <param name="policy">Immutable recipe and options also captured by the decoder callback.</param>
    /// <param name="cache">The application's optional shared cache owner.</param>
    /// <param name="validate">Checks the protected input from position zero before any cache lookup; borrows the stream.</param>
    /// <param name="decode">
    ///     Returns owned RGBA within the requested bound, reading borrowed protected input from position
    ///     zero.
    /// </param>
    /// <param name="cancellationToken">Cancels source copying, cache admission, validation and decoding.</param>
    /// <returns>Newly owned pixels, or null when the admitted decoder emits no poster.</returns>
    /// <exception cref="ArgumentException">Arguments or the source occurrence are invalid.</exception>
    /// <exception cref="IOException">Input or temporary snapshot access fails.</exception>
    /// <exception cref="InvalidDataException">The decoder returns pixels outside the requested bounds.</exception>
    /// <exception cref="NotSupportedException">The portable snapshot or format adapter declines the input.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was observed before returning pixels.</exception>
    /// <remarks>
    ///     Call on a worker with a source lease. Callbacks must observe cancellation and cannot mutate or dispose the stream
    ///     or
    ///     wait for UI dispatch. Their own processing and allocations remain explicit adapter responsibilities.
    ///     Windows retains one FileShare.Read stream through hashing and decoding. Other platforms decode a private,
    ///     unlinked snapshot limited to 512 MiB of temporary disk. Its digest describes precisely the captured bytes;
    ///     capture does not claim an atomic observation of a concurrently modified source. Cache failures remain optional.
    /// </remarks>
    public static ValueTask<DecodedImage?> ReadAsync(FolderAssetSource source, AssetReference reference,
        string originalFileName, int cellPixels, VideoPosterCachePolicy policy, ApplicationThumbnailCache cache,
        Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode,
        CancellationToken cancellationToken = default)
    {
        return ReadCoreAsync(source, reference, originalFileName, cellPixels, policy, cache, validate, decode,
            !OperatingSystem.IsWindows(), cancellationToken);
    }

    /// <summary>Captures an arbitrary source occurrence before validation, persistent lookup or decoding on every platform.</summary>
    /// <param name="source">Caller-leased source; opening returns a readable stream owned by this operation.</param>
    /// <param name="reference">Complete source, original virtual path and optional exact occurrence identity.</param>
    /// <param name="originalFileName">Original basename required by the format adapter.</param>
    /// <param name="cellPixels">Positive square poster bound, at most the shared fitting limit.</param>
    /// <param name="policy">Immutable decoder and pixel recipes captured by the callbacks.</param>
    /// <param name="cache">The application's optional storage owner.</param>
    /// <param name="validate">Borrows the completed seekable snapshot at zero before every cache lookup.</param>
    /// <param name="decode">Borrows that same snapshot at zero and returns independent bounded RGBA pixels.</param>
    /// <param name="cancellationToken">Cancels opening, copying, validation, storage and decoding.</param>
    /// <returns>Owned cached or decoded pixels, or null when the decoder emits no poster.</returns>
    /// <exception cref="ArgumentException">Arguments or input capabilities are invalid.</exception>
    /// <exception cref="IOException">Input, private snapshot or cleanup fails.</exception>
    /// <exception cref="InvalidDataException">The decoder returns pixels outside the requested bounds.</exception>
    /// <exception cref="NotSupportedException">Captured input exceeds 512 MiB or the format adapter declines it.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <remarks>
    ///     The caller retains its source lease until this operation and its stream cleanup complete. Readable
    ///     nonseekable inputs are consumed from their opening position. Hashing, validation and decoding use identical
    ///     captured bytes; capture is not an atomic observation of a concurrently changing source. Callbacks must not
    ///     mutate or dispose the borrowed snapshot and retain responsibility for their own costs and cancellation.
    ///     The private file is unlinked on Unix; Windows denies sharing and deletes it when the handle closes.
    ///     Managed copying uses 64 KiB plus fixed stream buffers; the 512 MiB temporary disk cap is separate from the cache.
    ///     Cleanup failures are attached to an existing primary failure rather than replacing its cancellation identity.
    /// </remarks>
    public static ValueTask<DecodedImage?> ReadAsync(IAssetSource source, AssetReference reference,
        string originalFileName, int cellPixels, VideoPosterCachePolicy policy, ApplicationThumbnailCache cache,
        Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode,
        CancellationToken cancellationToken = default)
    {
        return ReadCoreAsync(source, reference, originalFileName, cellPixels, policy, cache, validate, decode,
            true, cancellationToken);
    }

    /// <summary>Validates shared arguments and retains both input owners until all borrowed callback work completes.</summary>
    /// <param name="source">Caller-leased source.</param>
    /// <param name="reference">Exact source occurrence.</param>
    /// <param name="originalFileName">Original interpretation basename.</param>
    /// <param name="cellPixels">Pixel ceiling.</param>
    /// <param name="policy">Immutable pixel identity.</param>
    /// <param name="cache">Optional disk cache owner.</param>
    /// <param name="validate">Borrowing format gate.</param>
    /// <param name="decode">Borrowing decoder.</param>
    /// <param name="snapshotInput">Whether to protect input with a private bounded copy.</param>
    /// <param name="cancellationToken">Request lifetime.</param>
    /// <returns>Owned pixels after input cleanup completes.</returns>
    /// <remarks>
    ///     Cleanup finishes before a captured processing failure is rethrown with its original stack.
    ///     A secondary cleanup failure remains attached to that primary exception, including when cancellation arrives during
    ///     disposal.
    /// </remarks>
    private static async ValueTask<DecodedImage?> ReadCoreAsync(IAssetSource source, AssetReference reference,
        string originalFileName, int cellPixels, VideoPosterCachePolicy policy, ApplicationThumbnailCache cache,
        Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode, bool snapshotInput,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateArguments(reference, originalFileName, cellPixels, policy, cache, validate, decode);
        cancellationToken.ThrowIfCancellationRequested();
        if (!StringComparer.Ordinal.Equals(reference.SourceId, source.Id))
        {
            throw new ArgumentException("The poster reference belongs to another source.", nameof(reference));
        }

        DecodedImage? result = null;
        Stream? input = null;
        FileStream? snapshot = null;
        string? directory = null;
        ExceptionDispatchInfo? failure = null;
        try
        {
            input = await source.OpenReadAsync(reference, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (snapshotInput)
            {
                (snapshot, directory) = CreateSnapshot();
            }

            result = await ReadProtectedAsync(input, snapshot, reference, originalFileName, cellPixels, policy,
                cache, validate, decode, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failure = ExceptionDispatchInfo.Capture(exception);
        }

        try
        {
            await DisposeInputsAsync(input, snapshot, directory).ConfigureAwait(false);
        }
        catch (Exception cleanupFailure)
        {
            if (failure is not null)
            {
                failure.SourceException.Data["CachedVideoPoster.CleanupFailure"] = cleanupFailure;
            }
            else if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException("Poster input cleanup was canceled.", cleanupFailure,
                    cancellationToken);
            }
            else
            {
                throw;
            }
        }

        failure?.Throw();
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Applies the same occurrence, name, pixel and callback admission to every input ownership path.</summary>
    /// <param name="reference">Exact original occurrence.</param>
    /// <param name="originalFileName">Interpretation basename.</param>
    /// <param name="cellPixels">Requested pixel ceiling.</param>
    /// <param name="policy">Immutable cache recipe.</param>
    /// <param name="cache">Optional storage owner.</param>
    /// <param name="validate">Borrowing validator.</param>
    /// <param name="decode">Borrowing pixel decoder.</param>
    /// <exception cref="ArgumentException">A required value or bound is invalid.</exception>
    private static void ValidateArguments(AssetReference reference, string originalFileName, int cellPixels,
        VideoPosterCachePolicy policy, ApplicationThumbnailCache cache,
        Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(validate);
        ArgumentNullException.ThrowIfNull(decode);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        if (originalFileName.Contains('/') || originalFileName.Contains('\\'))
        {
            throw new ArgumentException("A poster source name must be its original basename.",
                nameof(originalFileName));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cellPixels, VideoPoster.MaximumDimension);
    }

    /// <summary>Uses the same captured bytes for validation, complete identity and decoder input.</summary>
    /// <param name="input">Owned outer source stream.</param>
    /// <param name="snapshot">Optional owned outer private copy.</param>
    /// <param name="reference">Exact file occurrence.</param>
    /// <param name="originalFileName">Original interpretation name.</param>
    /// <param name="cellPixels">Positive pixel bound.</param>
    /// <param name="policy">Captured immutable pixel policy.</param>
    /// <param name="cache">Optional storage owner.</param>
    /// <param name="validate">Borrowing format validator.</param>
    /// <param name="decode">Borrowing format decoder returning owned pixels.</param>
    /// <param name="cancellationToken">Request lifetime.</param>
    /// <returns>An owned cache hit or decoder result; null represents an absent poster.</returns>
    private static async ValueTask<DecodedImage?> ReadProtectedAsync(Stream input, Stream? snapshot,
        AssetReference reference, string originalFileName, int cellPixels, VideoPosterCachePolicy policy,
        ApplicationThumbnailCache cache, Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode, CancellationToken cancellationToken)
    {
        var digest = await VideoPosterContentHash.ReadAsync(input, snapshot, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var protectedInput = snapshot ?? input;
        await validate(protectedInput, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        protectedInput.Position = 0;
        var key = VideoPosterCacheIdentity.Create(reference, originalFileName, digest, cellPixels, cellPixels,
            policy, cancellationToken);
        var storage = cache.TryOpen(cancellationToken);
        var hit = storage?.TryRead(key, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (hit is not null && hit.Width <= cellPixels && hit.Height <= cellPixels)
        {
            return hit;
        }

        var image = await decode(protectedInput, cellPixels, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (image is not null)
        {
            if (image.Width > cellPixels || image.Height > cellPixels)
            {
                throw new InvalidDataException("The poster decoder exceeded its requested pixel bounds.");
            }

            storage?.TryStore(key, image, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return image;
    }

    /// <summary>Creates an exclusively owned snapshot, immediately unlinking its user-only file on Unix.</summary>
    /// <returns>A read/write stream and its private directory, both retained through callback completion.</returns>
    /// <exception cref="IOException">Temporary storage cannot be created or unlinked.</exception>
    private static (FileStream Stream, string Directory) CreateSnapshot()
    {
        var directory = Directory.CreateTempSubdirectory("multitool-video-poster-").FullName;
        var path = Path.Combine(directory, "snapshot.bin");
        FileStream? stream = null;
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Share = FileShare.None,
                BufferSize = VideoPosterContentHash.BufferBytes,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.DeleteOnClose
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            stream = new FileStream(path, options);
            if (!OperatingSystem.IsWindows())
            {
                File.Delete(path);
            }

            return (stream, directory);
        }
        catch (Exception failure)
        {
            try
            {
                stream?.Dispose();
            }
            catch (Exception cleanupFailure)
            {
                failure.Data["CachedVideoPoster.HandleCleanupFailure"] = cleanupFailure;
            }

            try
            {
                if (stream is not null)
                {
                    File.Delete(path);
                }
            }
            catch (Exception cleanupFailure)
            {
                failure.Data["CachedVideoPoster.FileCleanupFailure"] = cleanupFailure;
            }

            try
            {
                Directory.Delete(directory, false);
            }
            catch (Exception cleanupFailure)
            {
                failure.Data["CachedVideoPoster.DirectoryCleanupFailure"] = cleanupFailure;
            }

            throw;
        }
    }

    /// <summary>Attempts every owned stream and exact-path cleanup without disposing the caller's source lease.</summary>
    /// <param name="input">The stream returned by the source, when opening succeeded.</param>
    /// <param name="snapshot">The private snapshot stream, when creation succeeded.</param>
    /// <param name="directory">The exclusively created snapshot directory, deleted only when empty.</param>
    /// <returns>Completion of all release attempts; the first cleanup failure is rethrown afterward.</returns>
    private static async Task DisposeInputsAsync(Stream? input, FileStream? snapshot, string? directory)
    {
        Exception? failure = null;
        try
        {
            if (snapshot is not null)
            {
                await snapshot.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        try
        {
            if (input is not null)
            {
                await input.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            failure ??= exception;
        }

        try
        {
            if (snapshot is not null)
            {
                File.Delete(snapshot.Name);
            }
        }
        catch (Exception exception)
        {
            failure ??= exception;
        }

        try
        {
            if (directory is not null)
            {
                Directory.Delete(directory, false);
            }
        }
        catch (Exception exception)
        {
            failure ??= exception;
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
