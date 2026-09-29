namespace Slfx77.Multitool.Core.Media;

/// <summary>Chooses how a decoded video is presented from the host's viewport, display scaling and filtering preference.</summary>
public static class VideoPresentationPlanner
{
    /// <summary>
    ///     Plans a presentation. Filtering on, an anamorphic source (its display aspect differs from its stored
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
    public static VideoPresentationPlan Plan(DecodedVideoFormat format, double viewportWidthDips,
        double viewportHeightDips,
        double rasterizationScale, bool filteringEnabled, VideoPresentationOptions options)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        VideoPresentationFit.ValidateRasterizationScale(rasterizationScale);

        var width = format.StoredWidth;
        var height = format.StoredHeight;
        var anamorphic = (long)format.DisplayWidth * height != (long)format.DisplayHeight * width;
        var scale = filteringEnabled || anamorphic
            ? 0
            : VideoPresentationFit.ComputeIntegerScale(width, height, viewportWidthDips, viewportHeightDips,
                rasterizationScale);
        if (scale < 1)
        {
            return new VideoPresentationPlan(1, false, null, null, BufferedBytes(options, width, height, 1));
        }

        scale = VideoPresentationFit.ClampToBudget(width, height, scale, options.MaximumScaledFrameBytes);
        var (presenterWidth, presenterHeight) =
            VideoPresentationFit.PresenterSizeDips(width, height, scale, rasterizationScale);
        return new VideoPresentationPlan(scale, true, presenterWidth, presenterHeight,
            BufferedBytes(options, width, height, scale));
    }

    /// <summary>The retained-byte budget: the sample count times one sample's stored-plus-scaled bytes, with no slack.</summary>
    /// <param name="options">Validated host preferences.</param>
    /// <param name="width">The positive stored canvas width in pixels.</param>
    /// <param name="height">The positive stored canvas height in pixels.</param>
    /// <param name="scale">The positive whole scale the bridge applies.</param>
    private static long BufferedBytes(VideoPresentationOptions options, int width, int height, int scale)
    {
        return checked(options.MaximumBufferedSamples * VideoPresentationFit.SampleBytes(width, height, scale));
    }
}
