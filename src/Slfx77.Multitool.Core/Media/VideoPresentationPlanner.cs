namespace Slfx77.Multitool.Core.Media;

/// <summary>Host preferences for presenting one decoded video session natively.</summary>
/// <param name="MaximumBufferedSamples">Positive number of decoded video samples the native bridge may hold ahead of the clock.</param>
/// <param name="MaximumScaledFrameBytes">Positive ceiling on one enlarged frame; the whole scale is lowered until the frame fits.</param>
/// <param name="Loop">Whether the player restarts the movie when it ends.</param>
public sealed record VideoPresentationOptions(
    int MaximumBufferedSamples = 2,
    long MaximumScaledFrameBytes = VideoPresentationOptions.DefaultMaximumScaledFrameBytes,
    bool Loop = false)
{
    /// <summary>The default ceiling on one enlarged frame: 16 MiB, at which a 640x480 canvas fits at 3x but not at 4x.</summary>
    public const long DefaultMaximumScaledFrameBytes = 16L * 1024 * 1024;

    /// <summary>Rejects options that could never admit a sample or never fit a frame.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The sample count or the frame ceiling is not positive.</exception>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumBufferedSamples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumScaledFrameBytes);
    }
}

/// <summary>
///     One presentation decision for a decoded video: the whole scale the bridge applies to each frame, whether the
///     result is pixel-perfect, the presenter box in device-independent pixels when one is needed, and the bytes the
///     bridge may retain.
/// </summary>
/// <param name="Scale">The positive whole enlargement the bridge applies to each decoded frame.</param>
/// <param name="PixelPerfect">True when every stored pixel covers exactly Scale by Scale device pixels.</param>
/// <param name="PresenterWidthDips">The presenter box width, or null when the presenter fills its host and the compositor resamples.</param>
/// <param name="PresenterHeightDips">The presenter box height, or null when the presenter fills its host and the compositor resamples.</param>
/// <param name="MaximumBufferedBytes">The bytes the bridge may retain: the sample count times the stored-plus-scaled sample size, with no slack.</param>
public sealed record VideoPresentationPlan(int Scale, bool PixelPerfect, double? PresenterWidthDips, double? PresenterHeightDips, long MaximumBufferedBytes);

/// <summary>Chooses how a decoded video is presented from the host's viewport, display scaling and filtering preference.</summary>
public static class VideoPresentationPlanner
{
    /// <summary>
    ///     Plans a presentation. Filtering on, an anamorphic source (its display geometry differs from its stored
    ///     canvas, so the compositor must resample one axis regardless) and a canvas that overflows the viewport
    ///     even one-to-one all present the stored frame at scale one and let the compositor fit it smoothly.
    ///     Otherwise the largest whole scale that fits, lowered to the frame budget, is presented pixel-perfect in a
    ///     box of exactly that many device pixels per stored pixel.
    /// </summary>
    /// <param name="format">The selected video track's geometry.</param>
    /// <param name="viewportWidthDips">The available presenter width in device-independent pixels.</param>
    /// <param name="viewportHeightDips">The available presenter height in device-independent pixels.</param>
    /// <param name="rasterizationScale">Positive finite device pixels per device-independent pixel.</param>
    /// <param name="filteringEnabled">True to let the compositor resample smoothly instead of fitting whole pixels.</param>
    /// <param name="options">Host preferences; validated here.</param>
    /// <returns>The plan, whose budget is the sample count times the sample bytes at the chosen scale.</returns>
    /// <exception cref="ArgumentNullException">The format or the options are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The options, the canvas or the rasterization scale are invalid.</exception>
    public static VideoPresentationPlan Plan(DecodedVideoFormat format, double viewportWidthDips, double viewportHeightDips,
        double rasterizationScale, bool filteringEnabled, VideoPresentationOptions options)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        VideoPresentationFit.ValidateRasterizationScale(rasterizationScale);

        var width = format.StoredWidth;
        var height = format.StoredHeight;
        var anamorphic = format.DisplayWidth != width || format.DisplayHeight != height;
        var scale = filteringEnabled || anamorphic
            ? 0
            : VideoPresentationFit.ComputeIntegerScale(width, height, viewportWidthDips, viewportHeightDips, rasterizationScale);
        if (scale < 1)
        {
            return new VideoPresentationPlan(1, false, null, null, BufferedBytes(options, width, height, 1));
        }

        scale = VideoPresentationFit.ClampToBudget(width, height, scale, options.MaximumScaledFrameBytes);
        var (presenterWidth, presenterHeight) = VideoPresentationFit.PresenterSizeDips(width, height, scale, rasterizationScale);
        return new VideoPresentationPlan(scale, true, presenterWidth, presenterHeight, BufferedBytes(options, width, height, scale));
    }

    /// <summary>The retained-byte budget: the sample count times one sample's stored-plus-scaled bytes, with no slack.</summary>
    /// <param name="options">Validated host preferences.</param>
    /// <param name="width">The positive stored canvas width in pixels.</param>
    /// <param name="height">The positive stored canvas height in pixels.</param>
    /// <param name="scale">The positive whole scale the bridge applies.</param>
    private static long BufferedBytes(VideoPresentationOptions options, int width, int height, int scale) =>
        checked(options.MaximumBufferedSamples * VideoPresentationFit.SampleBytes(width, height, scale));
}
