using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Copies one borrowed presentation frame into an independently owned, bounded RGBA poster.</summary>
/// <remarks>
///     The caller owns the decoder and must keep it alive without concurrent reads or seeks until this operation
///     completes.
///     For the first-frame recipe, supply a newly opened source positioned before its first presentation frame.
///     The default recipe seeks only when the source supports seeking and reports a positive duration.
///     Neither recipe disposes the source, including after cancellation or failure.
/// </remarks>
public static class VideoPoster
{
    /// <summary>Identifies the first-frame, nearest-sampled, aspect-fitted recipe without enlargement.</summary>
    /// <remarks>Include this version and requested dimensions in persistent thumbnail identities.</remarks>
    public const string RecipeId = "first-presentation-rgba8-nearest-no-upscale-v1";

    /// <summary>Identifies the duration-tenth poster position capped at one second, with the first-frame fallback.</summary>
    /// <remarks>
    ///     Includes the existing nearest-sampled, aspect-fitted pixel recipe without enlargement.
    ///     Include this version and requested dimensions in persistent thumbnail identities.
    /// </remarks>
    public const string DefaultRecipeId = "duration-tenth-capped-one-second-rgba8-nearest-no-upscale-v1";

    /// <summary>The largest admitted width or height of a requested poster, limiting its RGBA buffer to 16 MiB.</summary>
    public const int MaximumDimension = 2048;

    /// <summary>The largest admitted decoded frame, equivalent to 64 MiB of tightly packed RGBA pixels.</summary>
    /// <remarks>
    ///     Decoders must enforce source allocation limits before allocating their frames.
    ///     Checking a returned frame here cannot retroactively bound decoder allocations.
    /// </remarks>
    public const int MaximumSourcePixels = 16 * 1024 * 1024;

    /// <summary>Seeks to the default poster position when supported, then copies one next presentation frame.</summary>
    /// <param name="source">The caller-owned decoder, unadvanced when seeking is unavailable or duration is unknown or zero.</param>
    /// <param name="maximumWidth">The positive width bound, at most <see cref="MaximumDimension" />.</param>
    /// <param name="maximumHeight">The positive height bound, at most <see cref="MaximumDimension" />.</param>
    /// <param name="cancellationToken">Cancels positioning, reading and copying cooperatively with the decoder.</param>
    /// <returns>An independently owned RGBA poster, or null at end of stream after positioning.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A requested dimension is outside the admitted range or duration is
    ///     negative.
    /// </exception>
    /// <exception cref="NotSupportedException">The decoder rejects seeking despite reporting it as supported.</exception>
    /// <exception cref="InvalidDataException">The returned frame has no image or exceeds the admitted RGBA bounds.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before completion.</exception>
    /// <remarks>
    ///     A seekable source with positive duration is asked to seek to one tenth of its duration,
    ///     rounded down to a whole tick and capped at one second. A seek rounded to zero is still performed.
    ///     Other sources use the first-frame branch without seeking. Seek failures propagate without a fallback read.
    ///     The decoder determines the next presentation frame at that position and must enforce its allocation limits.
    ///     The source is never disposed; a failed or canceled operation may have changed its position.
    /// </remarks>
    public static async ValueTask<DecodedImage?> ReadDefaultAsync(IVideoSource source, int maximumWidth,
        int maximumHeight, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWidth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumWidth, MaximumDimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumHeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumHeight, MaximumDimension);
        cancellationToken.ThrowIfCancellationRequested();
        var duration = source.Duration;
        var canSeek = source.CanSeek;
        var position = VideoPosterPosition.GetDefaultPosition(duration, canSeek);
        if (canSeek && duration > TimeSpan.Zero)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await source.SeekAsync(position, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return await ReadFirstAsync(source, maximumWidth, maximumHeight, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads exactly one next presentation frame and copies or fits it before its borrowed pixels can be reused.</summary>
    /// <param name="source">The caller-owned decoder, unadvanced when using the first-frame recipe.</param>
    /// <param name="maximumWidth">The positive width bound, at most <see cref="MaximumDimension" />.</param>
    /// <param name="maximumHeight">The positive height bound, at most <see cref="MaximumDimension" />.</param>
    /// <param name="cancellationToken">Cancels the decoder read and is observed again before and during pixel copying.</param>
    /// <returns>A new owned RGBA image within both requested bounds, or null at end of stream.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A requested dimension is outside the admitted range.</exception>
    /// <exception cref="InvalidDataException">The returned frame has no image or exceeds the admitted RGBA bounds.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before completion.</exception>
    /// <remarks>
    ///     The read advances the source even if subsequent validation or copying fails.
    ///     Cancellation during a read remains cooperative with the supplied decoder.
    /// </remarks>
    public static async ValueTask<DecodedImage?> ReadFirstAsync(IVideoSource source, int maximumWidth,
        int maximumHeight, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWidth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumWidth, MaximumDimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumHeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumHeight, MaximumDimension);
        cancellationToken.ThrowIfCancellationRequested();
        var frame = await source.ReadAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (frame is null)
        {
            return null;
        }

        var image = frame.Image;
        if (image is null || image.Width <= 0 || image.Height <= 0 ||
            (long)image.Width * image.Height > MaximumSourcePixels ||
            (long)image.Width * image.Height * 4 != image.Pixels.Length)
        {
            throw new InvalidDataException("Video poster frame exceeds the admitted RGBA bounds.");
        }

        return VideoPosterPixels.Fit(image, maximumWidth, maximumHeight, cancellationToken);
    }
}
