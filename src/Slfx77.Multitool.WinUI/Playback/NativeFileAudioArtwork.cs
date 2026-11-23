using Windows.Storage;
using Windows.Storage.FileProperties;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Video;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Reads installed Windows artwork thumbnails without opening a player or decoding audio samples.</summary>
/// <remarks>
///     Use through the existing bounded thumbnail scheduler. Shell icons are not artwork.
///     The native thumbnail provider's internal allocations are outside the managed encoded/pixel limits.
///     No companion-file search, network lookup, FFmpeg process or audible playback is performed here.
/// </remarks>
public static class NativeFileAudioArtwork
{
    /// <summary>The image-only Windows artwork and aspect-preserving fitting recipe.</summary>
    public const string RecipeId = "windows-audio-art-single-item-rgba-fit-v1";

    private const ulong MaximumEncodedBytes = 8UL * 1024 * 1024;
    private const int MaximumPixels = VideoPoster.MaximumDimension * VideoPoster.MaximumDimension;

    private static readonly VideoPosterCachePolicy CachePolicy;

    /// <summary>Initializes the persistent identity before the policy that consumes it, independent of member ordering.</summary>
    static NativeFileAudioArtwork()
    {
        CacheIdentity = RecipeId + "|windows=" + Environment.OSVersion.Version;
        CachePolicy = new VideoPosterCachePolicy("shared-native-audio-art-v1",
            CacheIdentity, "image-only;native-extraction;rgba8;aspect-fit;no-playback", RecipeId);
    }

    /// <summary>The recipe and reported Windows version used for persistent decoder identity.</summary>
    /// <remarks>Installed thumbnail-handler changes are not fingerprinted; clear the application cache after such changes.</remarks>
    public static string CacheIdentity { get; }

    /// <summary>Reads optional artwork through the existing occurrence/content-keyed persistent thumbnail cache.</summary>
    /// <param name="input">Caller-retained immutable prepared file and its original source occurrence.</param>
    /// <param name="cellPixels">Positive output width/height ceiling, at most 2048 pixels.</param>
    /// <param name="cache">Optional application cache; absent occurrence identity disables persistent caching.</param>
    /// <param name="cancellationToken">Cancels hashing, native extraction and pixel processing.</param>
    /// <returns>Independent bounded pixels, or null when Windows supplies no artwork.</returns>
    /// <remarks>
    ///     Does not take ownership of the prepared file or source lease. Retain both until this task completes.
    ///     The shared cache retains its configured per-application budget; no second cache or file snapshot is created.
    /// </remarks>
    public static ValueTask<DecodedImage?> ReadCachedAsync(MediaDecoderInput input, int cellPixels,
        ApplicationThumbnailCache? cache = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (cache is null || input.AssetReference is not { } reference)
        {
            return new ValueTask<DecodedImage?>(ReadAsync(input.PreparedPath, cellPixels, cancellationToken));
        }

        return CachedVideoPoster.ReadPreparedFileAsync(input.PreparedPath, reference, input.OriginalFileName,
            cellPixels, CachePolicy, cache, static (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.CompletedTask;
            }, (_, pixels, token) => new ValueTask<DecodedImage?>(ReadAsync(input.PreparedPath, pixels, token)),
            cancellationToken);
    }

    /// <summary>Retrieves an image-only Windows thumbnail and returns fitted first-frame RGBA pixels.</summary>
    /// <param name="borrowedImmutablePath">Absolute local file path retained unchanged until completion.</param>
    /// <param name="cellPixels">Positive output width/height ceiling, at most 2048 pixels.</param>
    /// <param name="cancellationToken">Cancels before native work, during decoding and before publication.</param>
    /// <returns>Independent pixels, or null for absent artwork or a generic Windows icon.</returns>
    /// <exception cref="ArgumentException">The path or pixel ceiling is invalid.</exception>
    /// <exception cref="IOException">Input access, image contents or native encoded size is invalid.</exception>
    /// <exception cref="NotSupportedException">Native image dimensions exceed 2048 per edge or four million pixels.</exception>
    /// <exception cref="TimeoutException">Windows canceled the thumbnail request after its twenty-second deadline.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the original token is retained.</exception>
    /// <remarks>
    ///     SingleItem preserves the artwork aspect ratio. Native extraction is allowed because cached-only
    ///     requests can miss embedded art in newly prepared files. ResizeThumbnail requests the actual cell size
    ///     without display-DPI multiplication. Admission still
    ///     checks the returned encoded size and dimensions because native requested sizes are not allocation limits.
    ///     Cancellation requests native cancellation and awaits its completion before disposing input guards.
    /// </remarks>
    public static async Task<DecodedImage?> ReadAsync(string borrowedImmutablePath, int cellPixels,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(borrowedImmutablePath);
        if (!Path.IsPathFullyQualified(borrowedImmutablePath))
        {
            throw new ArgumentException("Audio artwork requires an absolute prepared file path.",
                nameof(borrowedImmutablePath));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cellPixels, VideoPoster.MaximumDimension);
        cancellationToken.ThrowIfCancellationRequested();
        using var guard = new FileStream(borrowedImmutablePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(borrowedImmutablePath).AsTask(deadline.Token)
                .ConfigureAwait(false);
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, (uint)cellPixels,
                ThumbnailOptions.ResizeThumbnail).AsTask(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            if (thumbnail is null || thumbnail.Type != ThumbnailType.Image || thumbnail.Size == 0)
            {
                return null;
            }

            if (thumbnail.Size > MaximumEncodedBytes)
            {
                throw new InvalidDataException("The Windows audio artwork exceeds the encoded thumbnail limit.");
            }

            using var imageStream = thumbnail.AsStreamForRead();
            DecodedImage decoded;
            try
            {
                decoded = ImageThumbnailDecoder.Decode(imageStream, MaximumPixels, VideoPoster.MaximumDimension,
                    deadline.Token);
            }
            catch (InvalidDataException error)
            {
                throw new InvalidDataException("Windows returned malformed or unsupported audio artwork.", error);
            }

            var fitted = ImageThumbnailFitter.Fit(decoded, cellPixels, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            return fitted;
        }
        catch (OperationCanceledException error) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("Audio artwork preparation was canceled.", error, cancellationToken);
        }
        catch (OperationCanceledException error) when (deadline.IsCancellationRequested)
        {
            throw new TimeoutException("Windows did not complete audio artwork preparation within twenty seconds.",
                error);
        }
    }
}
