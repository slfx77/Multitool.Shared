// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks tiled-raster level geometry, viewport tile ranges and the default level choice.</summary>
public sealed class MapTileLevelTests
{
    /// <summary>Tiles cover the declared range only, and a viewport maps to the clamped range of touching tiles.</summary>
    [Fact]
    public void TileGeometryAndRangeMatchTheDeclaredGrid()
    {
        var level = new MapTileLevel(default, 4096, 4096, 33, 33, -2, -3, 4, 5);
        Assert.Equal(new MapRectangle(-8192, 4096, 4096, 4096), level.GetTileBounds(-2, 1));
        Assert.True(level.Contains(1, -3));
        Assert.False(level.Contains(2, 0));
        Assert.False(level.Contains(-3, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => level.GetTileBounds(2, 0));
        Assert.Equal(33 / 4096.0, level.PixelsPerMapUnit);
        Assert.True(level.TryGetTileRange(new MapRectangle(-10000, -100, 5000, 200), out var first, out var last));
        Assert.Equal(new MapGridCell(-2, -1), first);
        Assert.Equal(new MapGridCell(-2, 0), last);
        Assert.False(level.TryGetTileRange(new MapRectangle(1e6, 0, 10, 10), out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => level.TryGetTileRange(default, out _, out _));
    }

    /// <summary>The default choice is the coarsest level that still covers the requested density, else the densest.</summary>
    /// <remarks>Control: choosing the densest level at or below the request would return index 1 for 50 pixels per cell.</remarks>
    [Fact]
    public void SelectCoveringLevelPicksTheCoarsestSufficientLevel()
    {
        MapTileLevel[] levels = [Level(132), Level(33), Level(528), Level(66), Level(66)];
        Assert.Equal(3, MapTileLevel.SelectCoveringLevel(levels, 50 / 4096.0));
        Assert.Equal(2, MapTileLevel.SelectCoveringLevel(levels, 1000 / 4096.0));
        Assert.Equal(1, MapTileLevel.SelectCoveringLevel(levels, 0));
        Assert.Equal(0, MapTileLevel.SelectCoveringLevel(levels, 132 / 4096.0));
        Assert.Throws<ArgumentException>(() => MapTileLevel.SelectCoveringLevel([], 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileLevel.SelectCoveringLevel(levels, double.NaN));
    }

    /// <summary>One tile may not exceed the raster byte limit, and ranges may not overflow 32-bit tile numbers.</summary>
    [Fact]
    public void LevelRejectsOversizeTilesAndOverflow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapTileLevel(default, 1, 1, 8193, 8192, 0, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapTileLevel(default, 1, 1, int.MaxValue, int.MaxValue, 0, 0, 1, 1));
        Assert.Equal(8192, new MapTileLevel(default, 1, 1, 8192, 8192, 0, 0, 1, 1).PixelWidth);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapTileLevel(default, 1, 1, 1, 1, int.MaxValue, 0, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapTileLevel(default, 0, 1, 1, 1, 0, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapTileLevel(default, 1, 1, 1, 1, 0, 0, 0, 1));
    }

    /// <summary>Creates a one-cell-per-tile level with a pixel size.</summary>
    /// <param name="pixels">The tile edge in pixels.</param>
    /// <returns>A level.</returns>
    private static MapTileLevel Level(int pixels)
    {
        return new MapTileLevel(default, 4096, 4096, pixels, pixels, 0, 0, 16, 16);
    }
}
