// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Maps;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Pins how a placed raster lands on whole device pixels and keeps its image mapping through a viewport clip.</summary>
/// <remarks>
///     Expected device edges are worked by hand from the DIP edges times the device scale. Every rule a plausible
///     alternative could replace has a case that alternative fails: rounding the origin and the size separately opens a
///     gap between neighbors, deriving the source from the unsnapped rectangle shifts the image under its snapped
///     destination, and the tie case pins half up against half to even (the width changes while panning), half down and
///     away from zero (the edges land elsewhere).
/// </remarks>
public sealed class MapRasterPlacementTests
{
    /// <summary>At 1.25 and 1.5 device pixels a DIP, each edge lands on the nearest whole device pixel.</summary>
    /// <param name="scale">Device pixels per DIP.</param>
    /// <param name="left">The expected left device edge, rounded from 12.625 or 15.15.</param>
    /// <param name="top">The expected top device edge, rounded from 4.125 or 4.95.</param>
    /// <param name="right">The expected right device edge, rounded from 62.875 or 75.45.</param>
    /// <param name="bottom">The expected bottom device edge, rounded from 25.0625 or 30.075.</param>
    [Theory]
    [InlineData(1.25, 13.0, 4.0, 63.0, 25.0)]
    [InlineData(1.5, 15.0, 5.0, 75.0, 30.0)]
    public void EdgesRoundToWholeDevicePixels(double scale, double left, double top, double right, double bottom)
    {
        var placement = Snap(10.1, 3.3, 50.3, 20.05, scale, 64, 32);
        Assert.Equal(left, placement.DeviceLeft);
        Assert.Equal(top, placement.DeviceTop);
        Assert.Equal(right, placement.DeviceRight);
        Assert.Equal(bottom, placement.DeviceBottom);
        Assert.Equal(left / scale, placement.DestinationX, 12);
        Assert.Equal(top / scale, placement.DestinationY, 12);
        Assert.Equal((right - left) / scale, placement.DestinationWidth, 12);
        Assert.Equal((bottom - top) / scale, placement.DestinationHeight, 12);
        Assert.Equal(0, placement.SourceLeft);
        Assert.Equal(0, placement.SourceTop);
        Assert.Equal(64, placement.SourceRight);
        Assert.Equal(32, placement.SourceBottom);
        foreach (var (snapped, exact) in new[]
                 {
                     (placement.DeviceLeft, 10.1 * scale), (placement.DeviceTop, 3.3 * scale),
                     (placement.DeviceRight, 50.3 * scale), (placement.DeviceBottom, 20.05 * scale)
                 })
        {
            Assert.True(Math.Abs(snapped - exact) <= .5,
                $"An edge moved by {Math.Abs(snapped - exact)} device pixels.");
        }
    }

    /// <summary>Two rasters sharing a map edge get the same snapped edge: no gap and no overlap.</summary>
    /// <param name="scale">Device pixels per DIP.</param>
    /// <param name="shared">The expected shared device edge, rounded from 62.8 or 75.36.</param>
    [Theory]
    [InlineData(1.25, 63.0)]
    [InlineData(1.5, 75.0)]
    public void NeighborsShareTheirSnappedEdge(double scale, double shared)
    {
        var west = Snap(9.92, 0, 50.24, 10, scale, 8, 8);
        var east = Snap(50.24, 0, 90.56, 10, scale, 8, 8);
        Assert.Equal(shared, west.DeviceRight);
        Assert.Equal(shared, east.DeviceLeft);
    }

    /// <summary>
    ///     Near miss: rounding the origin and the size separately puts the western raster's right edge at 62 (12.4 rounds
    ///     to 12, 50.4 to 50) while the eastern raster starts at 63, a one-pixel gap at 1.25 device pixels a DIP.
    /// </summary>
    [Fact]
    public void RoundingOriginAndSizeSeparatelyOpensAGap()
    {
        const double scale = 1.25;
        var westOrigin = Math.Floor(9.92 * scale + .5);
        var westSize = Math.Floor((50.24 - 9.92) * scale + .5);
        var eastOrigin = Math.Floor(50.24 * scale + .5);
        Assert.Equal(1, eastOrigin - (westOrigin + westSize));
        var west = Snap(9.92, 0, 50.24, 10, scale, 8, 8);
        var east = Snap(50.24, 0, 90.56, 10, scale, 8, 8);
        Assert.Equal(0, east.DeviceLeft - west.DeviceRight);
    }

    /// <summary>
    ///     From an edge on a whole device pixel, a pan of 0.3 device pixels leaves the destination where it was and a pan
    ///     of 0.6 moves it by exactly one pixel, width unchanged: the picture moves by whole device pixels.
    /// </summary>
    [Fact]
    public void PansMoveThePictureByWholeDevicePixels()
    {
        const double scale = 1.25;
        var still = Snap(8, 2, 48, 10, scale, 4, 4);
        var small = Snap(8 + .3 / scale, 2, 48 + .3 / scale, 10, scale, 4, 4);
        var large = Snap(8 + .6 / scale, 2, 48 + .6 / scale, 10, scale, 4, 4);
        Assert.Equal(10, still.DeviceLeft);
        Assert.Equal(60, still.DeviceRight);
        Assert.Equal(still, small);
        Assert.Equal(11, large.DeviceLeft);
        Assert.Equal(61, large.DeviceRight);
    }

    /// <summary>
    ///     Ties round half up, which keeps a raster's width while it pans by whole device pixels: at one device pixel a
    ///     DIP, edges at 10.5 and 21.5 snap to 11 and 22, each step moves both by one (width 11 throughout), and -2.5
    ///     snaps to -2. Ties are reached in use: at 1:1 a viewport of odd width puts the center on a half pixel. Near
    ///     misses: <see cref="Math.Round(double)" /> rounds half to even, 10.5 and 21.5 to 10 and 22 (width 12) and one
    ///     pixel later 11.5 and 22.5 to 12 and 22 (width 10), so the picture would breathe while panning; rounding away
    ///     from zero sends -2.5 to -3, and half down 10.5 to 10.
    /// </summary>
    [Fact]
    public void TiesRoundHalfUpSoAPanKeepsTheWidth()
    {
        for (var step = 0; step < 4; step++)
        {
            var placement = Snap(10.5 + step, 0, 21.5 + step, 4, 1, 11, 4);
            Assert.Equal(11 + step, placement.DeviceLeft);
            Assert.Equal(22 + step, placement.DeviceRight);
        }

        Assert.Equal(-2, Snap(-2.5, 0, 8.5, 4, 1, 11, 4).DeviceLeft);
        Assert.Equal(12, Math.Round(21.5) - Math.Round(10.5));
        Assert.Equal(10, Math.Round(22.5) - Math.Round(11.5));
        Assert.Equal(-3, Math.Round(-2.5, MidpointRounding.AwayFromZero));
        Assert.Equal(10, Math.Ceiling(10.5 - .5));
    }

    /// <summary>
    ///     A raster reaching past the viewport is clipped in device pixels, and its source rectangle maps the clipped
    ///     destination by the snapped rectangle's own linear mapping (two image pixels per device pixel here).
    /// </summary>
    [Fact]
    public void ClippingKeepsTheSnappedMapping()
    {
        const double scale = 1.25;
        var whole = Snap(-40, 8, 80, 48, scale, 300, 100);
        var clipped = whole.Clip(64, 40) ?? throw new InvalidOperationException("The visible part was refused.");
        Assert.Equal((-50d, 10d, 100d, 60d),
            (whole.DeviceLeft, whole.DeviceTop, whole.DeviceRight, whole.DeviceBottom));
        Assert.Equal((0d, 10d, 80d, 50d),
            (clipped.DeviceLeft, clipped.DeviceTop, clipped.DeviceRight, clipped.DeviceBottom));
        Assert.Equal((100d, 0d, 260d, 80d),
            (clipped.SourceLeft, clipped.SourceTop, clipped.SourceRight, clipped.SourceBottom));
        Assert.Equal(0, clipped.DestinationX, 12);
        Assert.Equal(8, clipped.DestinationY, 12);
        Assert.Equal(64, clipped.DestinationWidth, 12);
        Assert.Equal(32, clipped.DestinationHeight, 12);
        Assert.Equal(300 / (whole.DeviceRight - whole.DeviceLeft),
            clipped.SourceWidth / (clipped.DeviceRight - clipped.DeviceLeft), 12);
    }

    /// <summary>
    ///     Near miss: deriving the clipped source from the unsnapped rectangle (left edge -50.375 device pixels) starts the
    ///     image at 100.499 instead of 100, shifting it under the snapped destination.
    /// </summary>
    [Fact]
    public void TheSourceFollowsTheSnappedRectangleNotTheExactOne()
    {
        const double scale = 1.25;
        var clipped = Snap(-40.3, 8, 80, 48, scale, 300, 100).Clip(64, 40) ??
                      throw new InvalidOperationException("The visible part was refused.");
        var exactLeft = -40.3 * scale;
        var exactRight = 80 * scale;
        var unsnapped = (0 - exactLeft) * 300 / (exactRight - exactLeft);
        Assert.Equal(100, clipped.SourceLeft, 12);
        Assert.True(Math.Abs(unsnapped - clipped.SourceLeft) > .4, $"The unsnapped source starts at {unsnapped}.");
    }

    /// <summary>
    ///     A raster narrower than half a device pixel snaps to nothing, and a raster outside the viewport clips to
    ///     nothing.
    /// </summary>
    [Fact]
    public void EmptyPlacementsAreNull()
    {
        Assert.Null(MapRasterPlacement.Snap(10.1, 0, 10.3, 10, 1.25, 1, 1));
        Assert.Null(Snap(100, 0, 140, 10, 1.25, 4, 4).Clip(64, 40));
        Assert.Null(Snap(-40, 0, -10, 10, 1.25, 4, 4).Clip(64, 40));
    }

    /// <summary>Non-finite edges, nonpositive scales and sizes, and empty viewports are refused.</summary>
    [Fact]
    public void InvalidInputsAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MapRasterPlacement.Snap(double.NaN, 0, 1, 1, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterPlacement.Snap(0, 0, double.PositiveInfinity, 1, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapRasterPlacement.Snap(0, 0, 1, 1, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapRasterPlacement.Snap(0, 0, 1, 1, double.NaN, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapRasterPlacement.Snap(0, 0, 1, 1, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapRasterPlacement.Snap(0, 0, 1, 1, 1, 1, -1));
        var placement = Snap(0, 0, 8, 8, 1, 8, 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => placement.Clip(0, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => placement.Clip(8, double.NaN));
    }

    /// <summary>Snaps a rectangle that must not be empty.</summary>
    /// <param name="left">The left edge in DIPs.</param>
    /// <param name="top">The top edge in DIPs.</param>
    /// <param name="right">The right edge in DIPs.</param>
    /// <param name="bottom">The bottom edge in DIPs.</param>
    /// <param name="scale">Device pixels per DIP.</param>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image height.</param>
    /// <returns>The placement.</returns>
    private static MapRasterPlacement Snap(double left, double top, double right, double bottom, double scale,
        int width, int height)
    {
        return MapRasterPlacement.Snap(left, top, right, bottom, scale, width, height) ??
               throw new InvalidOperationException("The placement snapped to no device pixel.");
    }
}
