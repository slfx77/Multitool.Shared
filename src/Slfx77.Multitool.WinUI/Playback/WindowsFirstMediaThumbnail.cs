using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.Media.Video;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Inspects media and produces video posters or audio artwork using Windows before optional decoded providers.</summary>
/// <remarks>
///     The caller schedules this operation through its bounded thumbnail workers. No interactive player,
///     XAML surface, audible playback or transcoded file is created. Unknown dependency identity disables only caching.
/// </remarks>
public static class WindowsFirstMediaThumbnail
{
    private static readonly VideoPosterCachePolicy NativePolicy = new("shared-native-video-v1",
        NativeFileVideoPoster.CacheIdentity, "rgba8;square-pixels;no-tile-playback", NativeFileVideoPoster.RecipeId);

    /// <summary>Transfers prepared input ownership through native admission, optional fallback and ordered retirement.</summary>
    /// <param name="input">Immutable prepared content with its original basename and optional source occurrence.</param>
    /// <param name="inputOwner">Transferred on entry, including argument errors, cancellation and unsupported input.</param>
    /// <param name="fallback">Ordered FFmpeg/application providers, consulted only when Windows explicitly declines.</param>
    /// <param name="cellPixels">Positive square pixel ceiling, no greater than the shared poster limit.</param>
    /// <param name="cache">Optional per-application persistent storage; occurrence identity is also required.</param>
    /// <param name="cancellationToken">Cancels preparation, hashing and decoding before managed output publication.</param>
    /// <returns>Metadata and independent pixels after decoder work and prepared input have drained.</returns>
    /// <remarks>
    ///     Access errors, malformed native input and timeouts do not select another provider. A late native
    ///     unsupported-codec error during capture does. Cleanup failures retain the retryable owner using the existing
    ///     WindowsFirstMediaInput retirement keys. Only cleanup-safe poster failures retain admitted metadata as a
    ///     successful browse result; failed decoder retirement blocks fallback and result normalization.
    /// </remarks>
    public static async Task<MediaThumbnailResult> ReadAsync(MediaDecoderInput input, IAsyncDisposable inputOwner,
        DecodedMediaProviderChain fallback, int cellPixels, ApplicationThumbnailCache? cache = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputOwner);
        var retained = inputOwner;
        try
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(fallback);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(cellPixels, VideoPoster.MaximumDimension);
            cancellationToken.ThrowIfCancellationRequested();
            // Hold the exact bytes through both decoder admission and cache lookup. Release this guard before
            // the transferred prepared-file owner, which may delete its temporary file on retirement.
            var guard = new FileStream(input.PreparedPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                4096, FileOptions.Asynchronous);
            retained = new MediaInputOwner(guard, retained);
            MediaThumbnailResult result;
            try
            {
                result = await ReadNativeAsync(input, cellPixels, cache, cancellationToken).ConfigureAwait(false);
            }
            catch (NativeMediaUnsupportedException failure) when (!WindowsFirstMediaInput.HasPendingRetirement(failure))
            {
                var owner = retained;
                retained = null;
                var decoder = await fallback.OpenAsync(input, owner, cancellationToken).ConfigureAwait(false);
                retained = decoder;
                var session = new DecodedMediaSession(decoder,
                    new DecodedMediaSessionLimits { MaximumRetainedVideoSamples = 1, MaximumRetainedAudioSamples = 1 });
                retained = session;
                result = await ReadDecodedAsync(input, session, cellPixels, cache, cancellationToken)
                    .ConfigureAwait(false);
            }

            await retained.DisposeAsync().ConfigureAwait(false);
            retained = null;
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }
        catch (Exception failure)
        {
            if (retained is not null)
            {
                await WindowsFirstMediaInput.RetireAfterFailureAsync(retained, failure).ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>Preserves Windows admission and cached native capture without discovering optional tools.</summary>
    private static async Task<MediaThumbnailResult> ReadNativeAsync(MediaDecoderInput input, int cellPixels,
        ApplicationThumbnailCache? cache, CancellationToken cancellationToken)
    {
        var metadata = await NativeFileMediaProbe.ReadAsync(input.PreparedPath, cancellationToken)
            .ConfigureAwait(false);
        if (metadata.VideoTrackCount == 0)
        {
            return await ReadAudioArtworkAsync(input, metadata, null, cellPixels, cache, cancellationToken)
                .ConfigureAwait(false);
        }

        try
        {
            var poster = await ReadCachedAsync(input, cellPixels, cache, NativePolicy,
                (pixels, token) =>
                    new ValueTask<DecodedImage?>(NativeFileVideoPoster.ReadAsync(input.PreparedPath, pixels, token)),
                cancellationToken).ConfigureAwait(false);
            return new MediaThumbnailResult(metadata, poster);
        }
        catch (Exception failure) when (failure is not NativeMediaUnsupportedException && IsPosterFailure(failure))
        {
            return new MediaThumbnailResult(metadata, null, failure);
        }
    }

    /// <summary>Uses the admitted fallback session exclusively for thumbnail work and preserves unsupported catalog entries.</summary>
    private static async Task<MediaThumbnailResult> ReadDecodedAsync(MediaDecoderInput input,
        DecodedMediaSession session,
        int cellPixels, ApplicationThumbnailCache? cache, CancellationToken cancellationToken)
    {
        var description = session.Description;
        var video = description.Tracks.FirstOrDefault(track => track.Id == session.Selection.VideoTrackId);
        // Display geometry can be a reduced aspect rectangle (for example 4:3), not a pixel resolution.
        // Browse the actual decoded canvas; the poster reader applies the display aspect independently.
        var metadata = new MediaFileMetadata(description.Duration,
            description.Tracks.Count(track => track.Kind == DecodedMediaKind.Audio),
            description.Tracks.Count(track => track.Kind == DecodedMediaKind.Video),
            video?.Video?.StoredWidth, video?.Video?.StoredHeight);
        if (video is null)
        {
            return await ReadAudioArtworkAsync(input, metadata, description, cellPixels, cache, cancellationToken)
                .ConfigureAwait(false);
        }

        try
        {
            VideoPosterCachePolicy? policy = null;
            if (cache is not null && input.AssetReference is not null)
            {
                try
                {
                    var identity = await session.GetVideoAnalysisIdentityAsync(cancellationToken).ConfigureAwait(false);
                    if (identity is not null)
                    {
                        policy = DecodedVideoPosterCachePolicy.Create(identity, description, video);
                    }
                }
                catch (Exception failure) when (!WindowsFirstMediaInput.HasPendingRetirement(failure) &&
                                                failure is ArgumentException or IOException or InvalidDataException
                                                    or NotSupportedException or
                                                    TimeoutException or COMException)
                {
                    // Optional identity failure cannot turn supported media into a missing poster.
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            var poster = await ReadCachedAsync(input, cellPixels, cache, policy,
                (pixels, token) => DecodedMediaVideoPoster.ReadAsync(session, pixels, pixels, token),
                cancellationToken).ConfigureAwait(false);
            return new MediaThumbnailResult(metadata, poster, DecodedDescription: description);
        }
        catch (Exception failure) when (IsPosterFailure(failure))
        {
            return new MediaThumbnailResult(metadata, null, failure, description);
        }
    }

    /// <summary>Preserves admitted audio metadata even when optional Windows artwork cannot be read.</summary>
    /// <param name="input">Retained original prepared media bytes.</param>
    /// <param name="metadata">Already admitted tracks and timing.</param>
    /// <param name="description">Optional fallback decoder catalog, including unsupported tracks.</param>
    /// <param name="cellPixels">The bounded requested tile size.</param>
    /// <param name="cache">The existing application cache.</param>
    /// <param name="cancellationToken">Cancels native artwork and prevents stale publication.</param>
    /// <returns>Metadata with optional artwork or a separate artwork failure; never a new playback session.</returns>
    private static async Task<MediaThumbnailResult> ReadAudioArtworkAsync(MediaDecoderInput input,
        MediaFileMetadata metadata, DecodedMediaDescription? description, int cellPixels,
        ApplicationThumbnailCache? cache, CancellationToken cancellationToken)
    {
        if (metadata.AudioTrackCount == 0 || metadata.VideoTrackCount != 0)
        {
            return new MediaThumbnailResult(metadata, null, DecodedDescription: description);
        }

        try
        {
            var artwork = await NativeFileAudioArtwork.ReadCachedAsync(input, cellPixels, cache, cancellationToken)
                .ConfigureAwait(false);
            return new MediaThumbnailResult(metadata, artwork, DecodedDescription: description);
        }
        catch (Exception failure) when (!WindowsFirstMediaInput.HasPendingRetirement(failure) &&
                                        (IsPosterFailure(failure) ||
                                         failure is IOException or UnauthorizedAccessException))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new MediaThumbnailResult(metadata, null, failure, description);
        }
    }

    /// <summary>Shares existing occurrence/content hashing and the application's bounded storage for admitted recipes.</summary>
    private static ValueTask<DecodedImage?> ReadCachedAsync(MediaDecoderInput input, int cellPixels,
        ApplicationThumbnailCache? cache, VideoPosterCachePolicy? policy,
        Func<int, CancellationToken, ValueTask<DecodedImage?>> decode, CancellationToken cancellationToken)
    {
        if (cache is null || policy is null || input.AssetReference is not { } reference)
        {
            return decode(cellPixels, cancellationToken);
        }

        return CachedVideoPoster.ReadPreparedFileAsync(input.PreparedPath, reference, input.OriginalFileName,
            cellPixels, policy, cache, static (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.CompletedTask;
            }, (_, pixels, token) => decode(pixels, token), cancellationToken);
    }

    /// <summary>
    ///     Classifies ordinary capture failures while preserving cancellation, unexpected errors and failed cleanup
    ///     ownership as thrown failures.
    /// </summary>
    private static bool IsPosterFailure(Exception failure)
    {
        return !WindowsFirstMediaInput.HasPendingRetirement(failure) &&
               failure is InvalidDataException or NotSupportedException or TimeoutException or COMException;
    }
}
