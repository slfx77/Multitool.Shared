// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>
///     Where one raster lands on screen: each edge of its whole screen rectangle snapped to a whole device pixel, then
///     clipped to the viewport, with the part of the image the clipped destination shows.
/// </summary>
/// <remarks>
///     Each edge is rounded to the nearest device pixel, half up, from its own exact position. Two rasters that share a
///     map edge therefore share a device edge, with no gap and no overlap; an edge moves by at most half a device pixel;
///     and a pan moves the picture by whole device pixels, so a resampling pattern stays attached to the image instead
///     of crawling with every sub-pixel step. Rounding the origin and the size separately instead opens one-pixel gaps
///     between neighbors. The snapped rectangle maps the whole image linearly, and a clip keeps that mapping: the source
///     rectangle is the part of the image under the clipped destination. Coordinates are plain values, DIPs on screen and
///     pixels in the image, so the portable WinUI tests link this file.
/// </remarks>
internal readonly record struct MapRasterPlacement
{
    /// <summary>Gets the device pixels per DIP the edges were snapped at.</summary>
    internal double DevicePixelsPerDip { get; private init; }

    /// <summary>Gets the destination's left edge in device pixels, a whole number.</summary>
    internal double DeviceLeft { get; private init; }

    /// <summary>Gets the destination's top edge in device pixels, a whole number.</summary>
    internal double DeviceTop { get; private init; }

    /// <summary>Gets the destination's right edge in device pixels, a whole number.</summary>
    internal double DeviceRight { get; private init; }

    /// <summary>Gets the destination's bottom edge in device pixels, a whole number.</summary>
    internal double DeviceBottom { get; private init; }

    /// <summary>Gets the left edge of the image part shown, in image pixels.</summary>
    internal double SourceLeft { get; private init; }

    /// <summary>Gets the top edge of the image part shown, in image pixels.</summary>
    internal double SourceTop { get; private init; }

    /// <summary>Gets the right edge of the image part shown, in image pixels.</summary>
    internal double SourceRight { get; private init; }

    /// <summary>Gets the bottom edge of the image part shown, in image pixels.</summary>
    internal double SourceBottom { get; private init; }

    /// <summary>Gets the destination's left edge in DIPs.</summary>
    internal double DestinationX => DeviceLeft / DevicePixelsPerDip;

    /// <summary>Gets the destination's top edge in DIPs.</summary>
    internal double DestinationY => DeviceTop / DevicePixelsPerDip;

    /// <summary>Gets the destination's width in DIPs.</summary>
    internal double DestinationWidth => (DeviceRight - DeviceLeft) / DevicePixelsPerDip;

    /// <summary>Gets the destination's height in DIPs.</summary>
    internal double DestinationHeight => (DeviceBottom - DeviceTop) / DevicePixelsPerDip;

    /// <summary>Gets the width of the image part shown, in image pixels.</summary>
    internal double SourceWidth => SourceRight - SourceLeft;

    /// <summary>Gets the height of the image part shown, in image pixels.</summary>
    internal double SourceHeight => SourceBottom - SourceTop;

    /// <summary>Snaps a raster's whole screen rectangle to whole device pixels, edge by edge.</summary>
    /// <param name="left">The raster's left edge on screen in DIPs, finite.</param>
    /// <param name="top">The raster's top edge on screen in DIPs, finite.</param>
    /// <param name="right">The raster's right edge on screen in DIPs, finite.</param>
    /// <param name="bottom">The raster's bottom edge on screen in DIPs, finite.</param>
    /// <param name="devicePixelsPerDip">The drawing session's positive finite device pixels per DIP (its DPI over 96).</param>
    /// <param name="imageWidth">The positive image width in pixels.</param>
    /// <param name="imageHeight">The positive image height in pixels.</param>
    /// <returns>The whole image over the snapped rectangle, or null when the rectangle snaps to no device pixel.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An edge is not finite, or a scale or size is not positive.</exception>
    internal static MapRasterPlacement? Snap(double left, double top, double right, double bottom,
        double devicePixelsPerDip, int imageWidth, int imageHeight)
    {
        Finite(left, nameof(left));
        Finite(top, nameof(top));
        Finite(right, nameof(right));
        Finite(bottom, nameof(bottom));
        Positive(devicePixelsPerDip, nameof(devicePixelsPerDip));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageHeight);
        var deviceLeft = SnapEdge(left, devicePixelsPerDip);
        var deviceTop = SnapEdge(top, devicePixelsPerDip);
        var deviceRight = SnapEdge(right, devicePixelsPerDip);
        var deviceBottom = SnapEdge(bottom, devicePixelsPerDip);
        if (deviceRight <= deviceLeft || deviceBottom <= deviceTop)
        {
            return null;
        }

        return new MapRasterPlacement
        {
            DevicePixelsPerDip = devicePixelsPerDip, DeviceLeft = deviceLeft, DeviceTop = deviceTop,
            DeviceRight = deviceRight, DeviceBottom = deviceBottom, SourceRight = imageWidth,
            SourceBottom = imageHeight
        };
    }

    /// <summary>Clips the placement to the viewport, keeping the snapped rectangle's mapping of the image.</summary>
    /// <param name="viewportWidth">The positive finite viewport width in DIPs.</param>
    /// <param name="viewportHeight">The positive finite viewport height in DIPs.</param>
    /// <returns>
    ///     The visible part, whose far viewport edges are the device pixels the viewport touches, or null when no device
    ///     pixel of the placement is visible.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">A viewport dimension is not positive and finite.</exception>
    internal MapRasterPlacement? Clip(double viewportWidth, double viewportHeight)
    {
        Positive(viewportWidth, nameof(viewportWidth));
        Positive(viewportHeight, nameof(viewportHeight));
        var left = Math.Max(DeviceLeft, 0);
        var top = Math.Max(DeviceTop, 0);
        var right = Math.Min(DeviceRight, Math.Ceiling(viewportWidth * DevicePixelsPerDip));
        var bottom = Math.Min(DeviceBottom, Math.Ceiling(viewportHeight * DevicePixelsPerDip));
        if (right <= left || bottom <= top)
        {
            return null;
        }

        var sourcePerDeviceX = (SourceRight - SourceLeft) / (DeviceRight - DeviceLeft);
        var sourcePerDeviceY = (SourceBottom - SourceTop) / (DeviceBottom - DeviceTop);
        return new MapRasterPlacement
        {
            DevicePixelsPerDip = DevicePixelsPerDip, DeviceLeft = left, DeviceTop = top, DeviceRight = right,
            DeviceBottom = bottom, SourceLeft = SourceLeft + (left - DeviceLeft) * sourcePerDeviceX,
            SourceTop = SourceTop + (top - DeviceTop) * sourcePerDeviceY,
            SourceRight = SourceLeft + (right - DeviceLeft) * sourcePerDeviceX,
            SourceBottom = SourceTop + (bottom - DeviceTop) * sourcePerDeviceY
        };
    }

    /// <summary>Rounds one edge to the nearest whole device pixel, half up.</summary>
    /// <param name="dips">The edge in DIPs.</param>
    /// <param name="devicePixelsPerDip">The device pixels per DIP.</param>
    /// <returns>The snapped edge in device pixels.</returns>
    /// <remarks>
    ///     Half up rather than half to even or away from zero: it commutes with whole-pixel shifts, so a pan by whole
    ///     device pixels moves every snapped edge by exactly that much.
    /// </remarks>
    private static double SnapEdge(double dips, double devicePixelsPerDip)
    {
        return Math.Floor(dips * devicePixelsPerDip + .5);
    }

    /// <summary>Rejects a coordinate that is not finite.</summary>
    /// <param name="value">The coordinate.</param>
    /// <param name="parameter">The argument name.</param>
    private static void Finite(double value, string parameter)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Rejects a scale or size that is not positive and finite.</summary>
    /// <param name="value">The value.</param>
    /// <param name="parameter">The argument name.</param>
    private static void Positive(double value, string parameter)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }
}
