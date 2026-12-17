// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>The one rule that decides how a map view resamples a placed raster or a raster tile on screen.</summary>
/// <remarks>
///     <para>
///         The shrink factor is the raster's denser axis over the device: the larger of its pixels per map unit along X
///         and along Y, divided by the device pixels per map unit (the view scale in DIPs per map unit times the drawing
///         session's DPI over 96). Enlarged or drawn 1:1 (a factor of at most 1 + 1e-9: rounding can leave an intended
///         1:1 a step above 1), a raster keeps hard-edged texels with
///         <see cref="MapRasterInterpolation.NearestNeighbor" />, the faithful default, or takes
///         <see cref="MapRasterInterpolation.Linear" /> when the view's Filtering is on. Shrunk by more than that and at
///         most <see cref="FarShrinkThreshold" />, every raster takes <see cref="NearShrink" /> whatever the Filtering
///         setting, because point sampling then drops texels irregularly (moire) and one bilinear tap leaves a one-texel
///         dither almost as far from its true average. Shrunk further, a placed raster or the one tile of a single-tile
///         level takes <see cref="FarShrink" />, the rule Bethesda Multitool's World tab uses for its one zoomed-out
///         raster; a tile of a level of several tiles is shrunk that far only as a transient stand-in after a zoom-out
///         and takes <see cref="MapRasterInterpolation.HighQualityCubic" />, the World tab's rule for its per-cell
///         stand-ins. The threshold, 2.2, is the World tab's.
///     </para>
///     <para>
///         The two shrink modes are measured on Direct2D, not assumed: the ControlGallery world viewer probe draws a
///         one-texel 0/255 checkerboard (an ordered 50% dither, the worst case for aliasing) shrunk 1.4x, 1.9x, 3x and
///         6x at 16 sub-pixel destination offsets with Linear, MultiSampleLinear, Anisotropic and HighQualityCubic, and
///         compares every output pixel with the box average of its own footprint. A mode passes a factor when no pixel
///         is more than 24 of 255 off. <see cref="NearShrink" /> is the first mode in that order (cheapest first) that
///         passes at 1.4x and 1.9x, or the nearest when none does, and <see cref="FarShrink" /> the first of
///         Anisotropic and HighQualityCubic that passes at 3x and 6x; the probe fails its own check while either
///         constant differs from its measurement, and while no mode passes beyond the near-shrink deviation the owner
///         accepted. Measured on an NVIDIA GeForce RTX 4080
///         (October 15, 2026): no mode passes 1.4x (MultiSampleLinear and HighQualityCubic 28.92 off, Anisotropic
///         44.08, Linear 104.08); at 1.9x HighQualityCubic and Anisotropic are 0.85 off, MultiSampleLinear 29.85 and
///         Linear 127.15. <see cref="NearShrink" /> is therefore HighQualityCubic, 4.92 over the bound at 1.4x and well
///         within it at 1.9x; the owner accepted that deviation on October 16, 2026. Models of the filters had predicted
///         MultiSampleLinear (four averaged bilinear taps, at
///         most 12 off at 1.4x and 0.2 at 1.9x); Direct2D's MultiSampleLinear is not that filter. At 3x and 6x
///         Anisotropic is 14.67 and 0.50 off (HighQualityCubic the same), as predicted.
///     </para>
/// </remarks>
public static class MapRasterSampling
{
    /// <summary>The largest shrink factor drawn with <see cref="NearShrink" />; beyond it the far-shrink modes apply.</summary>
    public const double FarShrinkThreshold = 2.2;

    /// <summary>
    ///     The mode every raster takes when shrunk by more than 1 + 1e-9 and at most <see cref="FarShrinkThreshold" />,
    ///     whatever the Filtering setting: the first of Linear, MultiSampleLinear, Anisotropic and HighQualityCubic
    ///     that the probe's numeric check passes at 1.4x and 1.9x, or the nearest when none does. None does at 1.4x,
    ///     so it is HighQualityCubic, the nearest (28.92 of 255 off at 1.4x, against a bound of 24).
    /// </summary>
    public const MapRasterInterpolation NearShrink = MapRasterInterpolation.HighQualityCubic;

    /// <summary>
    ///     The mode a placed raster or a single-tile level takes when shrunk beyond <see cref="FarShrinkThreshold" />:
    ///     the first of Anisotropic and HighQualityCubic that the probe's numeric check passes at 3x and 6x.
    /// </summary>
    public const MapRasterInterpolation FarShrink = MapRasterInterpolation.Anisotropic;

    /// <summary>
    ///     How far above 1 a shrink factor may lie and still count as 1:1. The map's 100% button multiplies the scale by
    ///     its inverse, which lands on the double just below 1 for roughly one fitted scale in seven or eight, so its
    ///     exact 1:1 draw would otherwise read as a shrink of 1 + 2^-52 and be smoothed. Drawn within this margin of 1:1,
    ///     a raster's extent differs from its 1:1 extent by less than 0.00001 of a device pixel at 8,192 pixels, and by
    ///     less than 0.07 at 67,108,864, the longest side the 256 MiB byte budget admits (one row).
    /// </summary>
    private const double OneToOneTolerance = 1e-9;

    /// <summary>Chooses how one raster draw is resampled.</summary>
    /// <param name="rasterPixelsPerMapUnitX">The raster's positive finite pixels per map unit along X.</param>
    /// <param name="rasterPixelsPerMapUnitY">The raster's positive finite pixels per map unit along Y.</param>
    /// <param name="devicePixelsPerMapUnit">
    ///     The positive finite device pixels per map unit: the view scale times the drawing session's DPI over 96.
    /// </param>
    /// <param name="filtering">Whether the view's Filtering is on; it governs enlargement only.</param>
    /// <param name="kind">What the draw is, which decides the mode beyond <see cref="FarShrinkThreshold" />.</param>
    /// <returns>The interpolation mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A density is not positive and finite, or the kind is undefined.</exception>
    public static MapRasterInterpolation Choose(double rasterPixelsPerMapUnitX, double rasterPixelsPerMapUnitY,
        double devicePixelsPerMapUnit, bool filtering, MapRasterDrawKind kind)
    {
        Density(rasterPixelsPerMapUnitX, nameof(rasterPixelsPerMapUnitX));
        Density(rasterPixelsPerMapUnitY, nameof(rasterPixelsPerMapUnitY));
        Density(devicePixelsPerMapUnit, nameof(devicePixelsPerMapUnit));
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        var shrink = Math.Max(rasterPixelsPerMapUnitX, rasterPixelsPerMapUnitY) / devicePixelsPerMapUnit;
        if (shrink <= 1 + OneToOneTolerance)
        {
            return filtering ? MapRasterInterpolation.Linear : MapRasterInterpolation.NearestNeighbor;
        }

        if (shrink <= FarShrinkThreshold)
        {
            return NearShrink;
        }

        return kind == MapRasterDrawKind.Tile ? MapRasterInterpolation.HighQualityCubic : FarShrink;
    }

    /// <summary>Rejects a density that is not positive and finite.</summary>
    /// <param name="value">The density.</param>
    /// <param name="parameter">The public argument name.</param>
    private static void Density(double value, string parameter)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }
}
