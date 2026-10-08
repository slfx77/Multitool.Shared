// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks grid cell lookup and bounds, including the inverted-row convention of north-up Gamebryo maps.</summary>
public sealed class MapGridTests
{
    /// <summary>
    ///     A north-up map (map Y = -world Y) with inverted rows reproduces the source's cell numbers, gx = floor(X / 4096)
    ///     and gy = floor(Y / 4096), and their canvas rectangles.
    /// </summary>
    /// <remarks>Control: upright rows would place world Y = 5000 in row -2 rather than row 1.</remarks>
    [Fact]
    public void InvertedRowsReproduceGamebryoCellNumbers()
    {
        var grid = new MapGrid(default, 4096, 4096, true, .05);
        Assert.True(grid.TryGetCell(new MapPoint(100, -5000), out var cell));
        Assert.Equal(new MapGridCell(0, 1), cell);
        Assert.Equal(new MapRectangle(0, -8192, 4096, 4096), grid.GetCellBounds(cell));
        Assert.True(grid.TryGetCell(new MapPoint(-1, 1), out var southWest));
        Assert.Equal(new MapGridCell(-1, -1), southWest);
        Assert.Equal(new MapRectangle(-4096, 0, 4096, 4096), grid.GetCellBounds(southWest));
        // A shared corner belongs to the higher-numbered column and row.
        Assert.True(grid.TryGetCell(new MapPoint(4096, -4096), out var corner));
        Assert.Equal(new MapGridCell(1, 1), corner);
        var upright = new MapGrid(default, 4096, 4096);
        Assert.True(upright.TryGetCell(new MapPoint(100, -5000), out var uprightCell));
        Assert.Equal(new MapGridCell(0, -2), uprightCell);
    }

    /// <summary>Upright grids use the origin and cell size directly; unrepresentable cells and invalid sizes are refused.</summary>
    [Fact]
    public void UprightRowsAndInvalidInputs()
    {
        var grid = new MapGrid(new MapPoint(10, 20), 2, 3);
        Assert.True(grid.TryGetCell(new MapPoint(11, 26), out var cell));
        Assert.Equal(new MapGridCell(0, 2), cell);
        Assert.Equal(new MapRectangle(10, 26, 2, 3), grid.GetCellBounds(cell));
        Assert.False(grid.TryGetCell(new MapPoint(double.NaN, 0), out _));
        Assert.False(grid.TryGetCell(new MapPoint(1e300, 0), out var overflow));
        Assert.Equal(default(MapGridCell), overflow);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGrid(default, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGrid(default, 1, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGrid(default, 1, 1, labelMinimumScale: -1));
        Assert.True(double.IsPositiveInfinity(
            new MapGrid(default, 1, 1, labelMinimumScale: double.PositiveInfinity).LabelMinimumScale));
    }
}
