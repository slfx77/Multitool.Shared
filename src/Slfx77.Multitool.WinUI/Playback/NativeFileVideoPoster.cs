using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Captures one bounded offscreen frame through the installed Windows video decoder.</summary>
public static class NativeFileVideoPoster
{
    /// <summary>The Windows-selected-track, native-seek and opaque aspect-fitted RGBA capture recipe.</summary>
    /// <remarks>Include this identifier and requested cell size in persistent thumbnail identities.</remarks>
    public const string RecipeId =
        "windows-selected-video-duration-tenth-cap-one-second-native-seek-opaque-rgba-no-upscale-v1";

    /// <summary>The capture recipe and reported Windows build used to distinguish persistent native poster entries.</summary>
    /// <remarks>
    ///     Separately installed codec and graphics-driver updates are not fingerprinted; invalidate the cache
    ///     after such changes when they alter decoding. The caller adds source and requested-size identity.
    /// </remarks>
    public static string CacheIdentity { get; } = RecipeId + "|windows=" + Environment.OSVersion.Version;

    /// <summary>Returns an owned poster after draining capture work and disposing the player, source and graphics resources.</summary>
    /// <param name="borrowedImmutablePath">
    ///     An absolute local file path kept unchanged until completion and any marked native
    ///     retirement succeeds.
    /// </param>
    /// <param name="cellPixels">The positive width and height bound, at most <see cref="VideoPoster.MaximumDimension" />.</param>
    /// <param name="cancellationToken">Cancels opening, seeking and pixel copying before publication.</param>
    /// <returns>
    ///     Opaque straight-alpha RGBA pixels, or null when the resolved source has no video or reaches its end without a
    ///     frame.
    /// </returns>
    /// <exception cref="ArgumentException">The path is not absolute or the requested cell is outside the shared bounds.</exception>
    /// <exception cref="InvalidDataException">Native decoding fails or the video exceeds the shared source-pixel limit.</exception>
    /// <exception cref="TimeoutException">Opening, seeking or frame delivery does not finish within 20 seconds.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; its original token is preserved.</exception>
    /// <remarks>
    ///     Seeking uses <see cref="VideoPosterPosition" /> and native frame quantization. Unknown duration or an
    ///     unseekable source uses its first available frame. The default native video track and natural dimensions determine
    ///     presentation; output is fitted without enlargement. Native decoder allocations are outside the RGBA output bound.
    ///     No XAML surface, audible playback, file mutation or whole-video transcoding is used.
    ///     When an exception carries an IAsyncDisposable under WindowsFirstMediaInput.RetirementDataKey,
    ///     retain it before any borrowed file guard, prepared input or source lease. Explicitly await its
    ///     successful disposal before releasing those prerequisites or starting another decoder. The original
    ///     exception remains primary; CleanupFailureDataKey carries independent cleanup diagnostics.
    /// </remarks>
    public static async Task<DecodedImage?> ReadAsync(string borrowedImmutablePath, int cellPixels,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cellPixels, VideoPoster.MaximumDimension);
        var result = await NativeFileMediaOperation.ReadAsync(borrowedImmutablePath, cellPixels, cancellationToken)
            .ConfigureAwait(false);
        return result.Poster;
    }
}
