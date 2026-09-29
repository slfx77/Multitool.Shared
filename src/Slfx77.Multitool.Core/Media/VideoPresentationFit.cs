namespace Slfx77.Multitool.Core.Media;

/// <summary>
///     Whole-pixel fit arithmetic for presenting a decoded video canvas without resampling, the same rules the image
///     preview applies to a still: the scale is chosen in device pixels, lowered to a byte budget and converted back
///     to device-independent pixels for the presenter box.
/// </summary>
public static class VideoPresentationFit
{
    /// <summary>Finds the largest whole scale at which the stored canvas fits the viewport, measured in device pixels.</summary>
    /// <param name="storedWidth">The positive stored canvas width in pixels.</param>
    /// <param name="storedHeight">The positive stored canvas height in pixels.</param>
    /// <param name="viewportWidthDips">
    ///     The viewport width in device-independent pixels; an undefined, negative or sub-pixel
    ///     size fits nothing.
    /// </param>
    /// <param name="viewportHeightDips">
    ///     The viewport height in device-independent pixels; an undefined, negative or sub-pixel
    ///     size fits nothing.
    /// </param>
    /// <param name="rasterizationScale">Positive finite device pixels per device-independent pixel.</param>
    /// <returns>
    ///     The floor of the tighter axis ratio, or zero when the canvas overflows the viewport even one-to-one or the
    ///     viewport is under one device pixel on either axis.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A canvas dimension is not positive or the rasterization scale is not
    ///     positive and finite.
    /// </exception>
    public static int ComputeIntegerScale(int storedWidth, int storedHeight, double viewportWidthDips,
        double viewportHeightDips, double rasterizationScale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedHeight);
        ValidateRasterizationScale(rasterizationScale);

        // Device pixels, not DIPs: on a 150% display a viewport of 300 DIPs holds 450 real pixels, and scaling to
        // the DIP count would leave the movie soft at a third of the sizes.
        var viewportWidth = viewportWidthDips * rasterizationScale;
        var viewportHeight = viewportHeightDips * rasterizationScale;
        if (!IsUsable(viewportWidth) || !IsUsable(viewportHeight))
        {
            return 0;
        }

        // Zero means the canvas does not fit even at 1:1; the caller shrinks it smoothly instead of clamping up to
        // one and letting it overflow the pane.
        var ratio = Math.Min(viewportWidth / storedWidth, viewportHeight / storedHeight);
        if (ratio < 1)
        {
            return 0;
        }

        return ratio >= int.MaxValue ? int.MaxValue : (int)ratio;
    }

    /// <summary>Lowers a whole scale until the enlarged frame fits a byte budget, never below one-to-one.</summary>
    /// <param name="storedWidth">The positive stored canvas width in pixels.</param>
    /// <param name="storedHeight">The positive stored canvas height in pixels.</param>
    /// <param name="scale">The positive whole scale to start from.</param>
    /// <param name="maximumScaledFrameBytes">The positive ceiling on one enlarged four-channel frame.</param>
    /// <returns>The largest scale no greater than the start whose enlarged frame fits, or one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is not positive.</exception>
    public static int ClampToBudget(int storedWidth, int storedHeight, int scale, long maximumScaledFrameBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumScaledFrameBytes);

        // 128-bit arithmetic so an absurd scale compares as over budget instead of wrapping negative.
        var frameBytes = (Int128)storedWidth * storedHeight * NearestNeighborUpscaler.BytesPerPixel;
        while (scale > 1 && frameBytes * scale * scale > maximumScaledFrameBytes)
        {
            scale--;
        }

        return scale;
    }

    /// <summary>
    ///     The bytes one native video sample reserves: the decoded stored frame plus the enlarged copy handed to the
    ///     player. At scale one this is the stored frame twice, the reservation the bridge has always made.
    /// </summary>
    /// <param name="storedWidth">The positive stored canvas width in pixels.</param>
    /// <param name="storedHeight">The positive stored canvas height in pixels.</param>
    /// <param name="scale">The positive whole scale the bridge applies.</param>
    /// <returns>Width times height times four times one plus scale squared.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is not positive.</exception>
    /// <exception cref="OverflowException">The reservation would not fit a 64-bit byte count.</exception>
    public static long SampleBytes(int storedWidth, int storedHeight, int scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        return checked((long)storedWidth * storedHeight * NearestNeighborUpscaler.BytesPerPixel *
                       (1 + (long)scale * scale));
    }

    /// <summary>
    ///     The presenter box that shows the enlarged canvas at exactly scale device pixels per stored pixel, whatever the
    ///     display scaling.
    /// </summary>
    /// <param name="storedWidth">The positive stored canvas width in pixels.</param>
    /// <param name="storedHeight">The positive stored canvas height in pixels.</param>
    /// <param name="scale">The positive whole scale the bridge applies.</param>
    /// <param name="rasterizationScale">Positive finite device pixels per device-independent pixel.</param>
    /// <returns>Scale times the stored size, divided by the rasterization scale, in device-independent pixels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A canvas dimension or the scale is not positive, or the rasterization
    ///     scale is not positive and finite.
    /// </exception>
    public static (double Width, double Height) PresenterSizeDips(int storedWidth, int storedHeight, int scale,
        double rasterizationScale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        ValidateRasterizationScale(rasterizationScale);
        return ((double)scale * storedWidth / rasterizationScale, (double)scale * storedHeight / rasterizationScale);
    }

    /// <summary>Rejects a rasterization scale that is not a positive finite number.</summary>
    /// <param name="rasterizationScale">Device pixels per device-independent pixel.</param>
    /// <exception cref="ArgumentOutOfRangeException">The scale is zero, negative, infinite or undefined.</exception>
    internal static void ValidateRasterizationScale(double rasterizationScale)
    {
        if (!double.IsFinite(rasterizationScale) || rasterizationScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rasterizationScale), rasterizationScale,
                "The rasterization scale must be positive and finite.");
        }
    }

    /// <summary>Whether a viewport extent in device pixels is a finite size of at least one pixel.</summary>
    /// <param name="devicePixels">One viewport axis in device pixels.</param>
    private static bool IsUsable(double devicePixels)
    {
        return double.IsFinite(devicePixels) && devicePixels >= 1;
    }
}
