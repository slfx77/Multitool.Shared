// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Pins the one raster sampling rule: hard texels when enlarged, a measured smoothing mode when shrunk.</summary>
/// <remarks>
///     Each case passes the shrink factor as the raster density over a device density of one. The two earlier rules are
///     written out here as near misses: the checkbox alone (the renderer before this rule) and design v2's rule (Linear up
///     to 2.2x, HighQualityCubic beyond for everything); each is asserted to differ where the rule changed.
/// </remarks>
public sealed class MapRasterSamplingTests
{
    private static readonly MapRasterDrawKind[] Kinds =
        [MapRasterDrawKind.Placed, MapRasterDrawKind.SingleTile, MapRasterDrawKind.Tile];

    /// <summary>
    ///     Enlarged or 1:1, every kind keeps hard-edged texels, or takes Linear with Filtering on. 1 + 2^-52 is 1:1 too:
    ///     the factor the 100% button leaves when its scale lands one step below 1.
    /// </summary>
    /// <param name="shrink">The shrink factor.</param>
    [Theory]
    [InlineData(.5)]
    [InlineData(1.0)]
    [InlineData(1.0000000000000002)]
    public void EnlargedOrOneToOneKeepsHardTexelsUnlessFiltering(double shrink)
    {
        foreach (var kind in Kinds)
        {
            Assert.Equal(MapRasterInterpolation.NearestNeighbor, Choose(shrink, false, kind));
            Assert.Equal(MapRasterInterpolation.Linear, Choose(shrink, true, kind));
        }
    }

    /// <summary>
    ///     Shrunk by more than 1 + 1e-9 and at most 2.2, every kind takes the near-shrink mode whatever the checkbox; 1.001
    ///     is the near miss that keeps the 1:1 margin tight.
    /// </summary>
    /// <param name="shrink">The shrink factor.</param>
    [Theory]
    [InlineData(1.001)]
    [InlineData(1.4)]
    [InlineData(2.2)]
    public void ShrunkUpToTheThresholdTakesTheNearShrinkMode(double shrink)
    {
        foreach (var kind in Kinds)
        {
            Assert.Equal(MapRasterSampling.NearShrink, Choose(shrink, false, kind));
            Assert.Equal(MapRasterSampling.NearShrink, Choose(shrink, true, kind));
        }
    }

    /// <summary>Beyond 2.2, a placed raster or a single-tile level takes Anisotropic and a tile HighQualityCubic.</summary>
    [Fact]
    public void BeyondTheThresholdWholeRastersTakeAnisotropicAndTilesHighQualityCubic()
    {
        foreach (var filtering in new[] { false, true })
        {
            Assert.Equal(MapRasterInterpolation.Anisotropic, Choose(2.201, filtering, MapRasterDrawKind.Placed));
            Assert.Equal(MapRasterInterpolation.Anisotropic, Choose(2.201, filtering, MapRasterDrawKind.SingleTile));
            Assert.Equal(MapRasterInterpolation.HighQualityCubic, Choose(2.201, filtering, MapRasterDrawKind.Tile));
        }
    }

    /// <summary>
    ///     An anisotropic raster (2 and 0.5 pixels per map unit over one device pixel) is shrunk 2x along its denser axis
    ///     and takes the near-shrink mode, on either axis; judged by its sparser axis it would be enlarged. A raster of 2.5
    ///     and 0.5 pixels per map unit is shrunk 2.5x and takes the far-shrink mode, where the mean of the axes (1.5) or
    ///     their root mean square (1.80) would give the near-shrink mode.
    /// </summary>
    [Fact]
    public void AnAnisotropicRasterIsJudgedByItsDenserAxis()
    {
        Assert.Equal(MapRasterSampling.NearShrink,
            MapRasterSampling.Choose(2, .5, 1, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterSampling.NearShrink,
            MapRasterSampling.Choose(.5, 2, 1, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterInterpolation.NearestNeighbor,
            MapRasterSampling.Choose(.5, .5, 1, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterSampling.FarShrink,
            MapRasterSampling.Choose(2.5, .5, 1, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterSampling.FarShrink,
            MapRasterSampling.Choose(.5, 2.5, 1, false, MapRasterDrawKind.Placed));
    }

    /// <summary>The device density decides: 1.5 raster pixels per unit at 1.5 device pixels per unit is drawn 1:1.</summary>
    [Fact]
    public void TheDeviceDensityDecides()
    {
        Assert.Equal(MapRasterInterpolation.NearestNeighbor,
            MapRasterSampling.Choose(1.5, 1.5, 1.5, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterSampling.NearShrink,
            MapRasterSampling.Choose(1.5, 1.5, 1, false, MapRasterDrawKind.Placed));
    }

    /// <summary>
    ///     The 100% button's path: a 256 x 256 raster at one pixel a map unit, fitted into a 416 x 412 viewport (1.4484375
    ///     DIPs a unit) and zoomed by the inverse of that scale about the viewport center, lands one step below 1, where a
    ///     factor of at most exactly 1 would read a shrink and smooth the 1:1 draw. It is drawn 1:1.
    /// </summary>
    [Fact]
    public void TheActualSizeButtonsScaleIsDrawnOneToOne()
    {
        var fitted = MapViewportState.Fit(new MapRectangle(0, 0, 256, 256), 416, 412);
        var actual = fitted.ZoomAt(new MapPoint(208, 206), 1 / fitted.Scale);
        Assert.True(actual.Scale < 1, $"The 100% button's scale is {actual.Scale:R}, not one step below 1.");
        Assert.True(1 / actual.Scale > 1, "The factor is not above 1, so the case cannot tell the margin from none.");
        Assert.Equal(MapRasterInterpolation.NearestNeighbor,
            MapRasterSampling.Choose(1, 1, actual.Scale, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterInterpolation.Linear,
            MapRasterSampling.Choose(1, 1, actual.Scale, true, MapRasterDrawKind.Placed));
    }

    /// <summary>NaN, infinite, zero or negative densities and an undefined kind are refused.</summary>
    /// <param name="density">The invalid density.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    public void InvalidDensitiesAreRefused(double density)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterSampling.Choose(density, 1, 1, false, MapRasterDrawKind.Placed));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterSampling.Choose(1, density, 1, false, MapRasterDrawKind.Placed));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterSampling.Choose(1, 1, density, false, MapRasterDrawKind.Placed));
    }

    /// <summary>An undefined kind is refused.</summary>
    [Fact]
    public void AnUndefinedKindIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterSampling.Choose(1, 1, 1, false, (MapRasterDrawKind)3));
    }

    /// <summary>
    ///     The constants are the modes and threshold the probe's numeric check measured: HighQualityCubic up to 2.2x (the
    ///     nearest: no mode passes 1.4x) and Anisotropic beyond. When the probe selects another mode, the constant and
    ///     this pin change together; the probe fails its near-shrink-mode-is-pinned or far-shrink-mode-is-pinned check
    ///     until they do.
    /// </summary>
    [Fact]
    public void TheShrinkModesAreTheMeasuredOnes()
    {
        Assert.Equal(MapRasterInterpolation.HighQualityCubic, MapRasterSampling.NearShrink);
        Assert.Equal(MapRasterInterpolation.Anisotropic, MapRasterSampling.FarShrink);
        Assert.Equal(2.2, MapRasterSampling.FarShrinkThreshold);
    }

    /// <summary>
    ///     Near misses: the checkbox alone returns NearestNeighbor at 1.5x with Filtering off, and design v2's rule returns
    ///     Linear at 1.5x and HighQualityCubic for a placed raster at 3x; each differs from the rule.
    /// </summary>
    [Fact]
    public void TheEarlierRulesDifferWhereTheRuleChanged()
    {
        Assert.Equal(MapRasterInterpolation.NearestNeighbor, CheckboxAlone(false));
        Assert.NotEqual(CheckboxAlone(false), Choose(1.5, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterInterpolation.Linear, DesignV2(1.5, false));
        Assert.NotEqual(DesignV2(1.5, false), Choose(1.5, false, MapRasterDrawKind.Placed));
        Assert.Equal(MapRasterInterpolation.HighQualityCubic, DesignV2(3, false));
        Assert.NotEqual(DesignV2(3, false), Choose(3, false, MapRasterDrawKind.Placed));
    }

    /// <summary>Chooses for a raster whose density on both axes is the shrink factor, over one device pixel per unit.</summary>
    /// <param name="shrink">The shrink factor.</param>
    /// <param name="filtering">Whether Filtering is on.</param>
    /// <param name="kind">The draw kind.</param>
    /// <returns>The mode.</returns>
    private static MapRasterInterpolation Choose(double shrink, bool filtering, MapRasterDrawKind kind)
    {
        return MapRasterSampling.Choose(shrink, shrink, 1, filtering, kind);
    }

    /// <summary>The renderer's rule before this one: the checkbox alone, whatever the scale.</summary>
    /// <param name="filtering">Whether Filtering is on.</param>
    /// <returns>The mode.</returns>
    private static MapRasterInterpolation CheckboxAlone(bool filtering)
    {
        return filtering ? MapRasterInterpolation.Linear : MapRasterInterpolation.NearestNeighbor;
    }

    /// <summary>Design v2's rule: Linear up to 2.2x, HighQualityCubic beyond for every kind.</summary>
    /// <param name="shrink">The shrink factor.</param>
    /// <param name="filtering">Whether Filtering is on.</param>
    /// <returns>The mode.</returns>
    private static MapRasterInterpolation DesignV2(double shrink, bool filtering)
    {
        if (shrink <= 1)
        {
            return CheckboxAlone(filtering);
        }

        return shrink <= 2.2 ? MapRasterInterpolation.Linear : MapRasterInterpolation.HighQualityCubic;
    }
}
