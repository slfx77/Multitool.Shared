using System.Runtime.Versioning;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Shares protected input, bounded content hashing and persistent poster storage across format adapters.</summary>
public static class CachedVideoPoster
{
    /// <summary>Validates exact captured bytes, then reuses or decodes an owned poster under a complete pixel identity.</summary>
    /// <param name="source">The caller-leased folder source; archive streaming requires its own ownership adapter.</param>
    /// <param name="reference">The exact source and relative loose-file occurrence.</param>
    /// <param name="originalFileName">Original basename used by format interpretation and cache identity.</param>
    /// <param name="cellPixels">Positive square poster bound, at most the shared fitting limit.</param>
    /// <param name="policy">Immutable recipe and options also captured by the decoder callback.</param>
    /// <param name="cache">The application's optional shared cache owner.</param>
    /// <param name="validate">Checks the protected input from position zero before any cache lookup; borrows the stream.</param>
    /// <param name="decode">Returns owned RGBA within the requested bound, reading borrowed protected input from position zero.</param>
    /// <param name="cancellationToken">Cancels source copying, cache admission, validation and decoding.</param>
    /// <returns>Newly owned pixels, or null when the admitted decoder emits no poster.</returns>
    /// <exception cref="ArgumentException">Arguments or the source occurrence are invalid.</exception>
    /// <exception cref="IOException">Input or temporary snapshot access fails.</exception>
    /// <exception cref="InvalidDataException">The decoder returns pixels outside the requested bounds.</exception>
    /// <exception cref="NotSupportedException">The portable snapshot or format adapter declines the input.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was observed before returning pixels.</exception>
    /// <remarks>
    /// Call on a worker with a source lease. Callbacks must observe cancellation and cannot mutate or dispose the stream or
    /// wait for UI dispatch. Their own processing and allocations remain explicit adapter responsibilities.
    /// Windows retains one FileShare.Read stream through hashing and decoding. Other platforms decode a private,
    /// unlinked snapshot limited to 512 MiB of temporary disk. Its digest describes precisely the captured bytes;
    /// capture does not claim an atomic observation of a concurrently modified source. Cache failures remain optional.
    /// </remarks>
    public static async ValueTask<DecodedImage?> ReadAsync(FolderAssetSource source, AssetReference reference,
        string originalFileName, int cellPixels, VideoPosterCachePolicy policy, ApplicationThumbnailCache cache,
        Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(validate);
        ArgumentNullException.ThrowIfNull(decode);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        if (originalFileName.Contains('/') || originalFileName.Contains('\\'))
            throw new ArgumentException("A poster source name must be its original basename.", nameof(originalFileName));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cellPixels, VideoPoster.MaximumDimension);
        cancellationToken.ThrowIfCancellationRequested();
        DecodedImage? result;
        await using (var input = await source.OpenReadAsync(reference, cancellationToken).ConfigureAwait(false))
        {
            if (OperatingSystem.IsWindows())
                result = await ReadProtectedAsync(input, null, reference, originalFileName, cellPixels, policy,
                    cache, validate, decode, cancellationToken).ConfigureAwait(false);
            else
            {
                await using var snapshot = CreateSnapshot();
                result = await ReadProtectedAsync(input, snapshot, reference, originalFileName, cellPixels, policy,
                    cache, validate, decode, cancellationToken).ConfigureAwait(false);
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Uses the same captured bytes for validation, complete identity and decoder input.</summary>
    /// <param name="input">Owned outer source stream.</param><param name="snapshot">Optional owned outer private copy.</param>
    /// <param name="reference">Exact file occurrence.</param><param name="originalFileName">Original interpretation name.</param>
    /// <param name="cellPixels">Positive pixel bound.</param><param name="policy">Captured immutable pixel policy.</param>
    /// <param name="cache">Optional storage owner.</param><param name="validate">Borrowing format validator.</param>
    /// <param name="decode">Borrowing format decoder returning owned pixels.</param><param name="cancellationToken">Request lifetime.</param>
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
        if (hit is not null && hit.Width <= cellPixels && hit.Height <= cellPixels) return hit;
        var image = await decode(protectedInput, cellPixels, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (image is not null)
        {
            if (image.Width > cellPixels || image.Height > cellPixels)
                throw new InvalidDataException("The poster decoder exceeded its requested pixel bounds.");
            storage?.TryStore(key, image, cancellationToken);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return image;
    }

    /// <summary>Creates a private unlinked non-Windows file released when the outer owner disposes its stream.</summary>
    /// <returns>A read/write snapshot stream whose copying is separately capped by the content hasher.</returns>
    /// <exception cref="IOException">Temporary storage cannot be created or unlinked.</exception>
    [UnsupportedOSPlatform("windows")]
    private static FileStream CreateSnapshot()
    {
        var path = Path.Combine(Path.GetTempPath(), "multitool-video-poster-" + Guid.NewGuid().ToString("N") + ".tmp");
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            BufferSize = VideoPosterContentHash.BufferBytes,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.DeleteOnClose,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
        };
        var stream = new FileStream(path, options);
        try
        {
            File.Delete(path);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }
}
