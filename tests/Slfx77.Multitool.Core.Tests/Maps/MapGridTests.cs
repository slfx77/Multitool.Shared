// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Checks grid cell lookup and bounds, including the inverted-row convention of north-up Gamebryo maps, and the
///     optional cell bounds of a finite world.
/// </summary>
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

    /// <summary>
    ///     Inverted columns number cells toward map -X, as Arena's MIF columns run east to west on a north-up, east-right
    ///     map: with the origin on the east edge of a four-voxel level (x = 512), map x 400 lies in game column 0 and
    ///     x 10 in column 3.
    /// </summary>
    /// <remarks>Control: upright columns put map x 400 in column -1.</remarks>
    [Fact]
    public void InvertedColumnsNumberTowardNegativeX()
    {
        var grid = new MapGrid(new MapPoint(512, 0), 128, 128, invertColumns: true);
        Assert.True(grid.InvertColumns);
        Assert.False(grid.InvertRows);
        Assert.True(grid.TryGetCell(new MapPoint(400, 10), out var east));
        Assert.Equal(new MapGridCell(0, 0), east);
        Assert.Equal(new MapRectangle(384, 0, 128, 128), grid.GetCellBounds(east));
        Assert.True(grid.TryGetCell(new MapPoint(10, 300), out var west));
        Assert.Equal(new MapGridCell(3, 2), west);
        Assert.Equal(new MapRectangle(0, 256, 128, 128), grid.GetCellBounds(west));
        // A shared edge belongs to the higher-numbered column, as for rows.
        Assert.True(grid.TryGetCell(new MapPoint(384, 0), out var edge));
        Assert.Equal(new MapGridCell(1, 0), edge);
        var upright = new MapGrid(new MapPoint(512, 0), 128, 128);
        Assert.False(upright.InvertColumns);
        Assert.True(upright.TryGetCell(new MapPoint(400, 10), out var uprightCell));
        Assert.Equal(new MapGridCell(-1, 0), uprightCell);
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
        Assert.Equal(default, overflow);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGrid(default, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGrid(default, 1, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGrid(default, 1, 1, labelMinimumScale: -1));
        Assert.True(double.IsPositiveInfinity(
            new MapGrid(default, 1, 1, labelMinimumScale: double.PositiveInfinity).LabelMinimumScale));
    }

    /// <summary>
    ///     Cell bounds are optional and in the grid's own numbers: an unbounded grid contains every cell; the bounds
    ///     (0, 0, 28, 25) of a 28 x 25 world (the 1996 Daggerfall demos') contain (0, 0) and (27, 24) but not column -1,
    ///     column 28 or row 25; a negative range ends where its counts say; empty and unrepresentable ranges, and the
    ///     uninitialized default as a grid's bounds, are refused.
    /// </summary>
    /// <remarks>
    ///     Control: the cell lookup and cell rectangles ignore the bounds, so a point over the stored overlay column at
    ///     x = -1 still lies in cell (-1, 5) at (-1, 5, 1, 1); a bounded lookup would change chunk layouts and inspection.
    ///     The largest representable range ends at column <see cref="int.MaxValue" />; one more column overflows.
    /// </remarks>
    [Fact]
    public void CellBoundsAreOptionalAndInTheGridsOwnNumbers()
    {
        var unbounded = new MapGrid(default, 1, 1);
        Assert.Null(unbounded.CellBounds);
        Assert.True(unbounded.Contains(new MapGridCell(-1, 5)));
        var world = new MapGridCellRange(0, 0, 28, 25);
        var grid = new MapGrid(default, 1, 1, cellBounds: world);
        Assert.Equal(world, grid.CellBounds);
        Assert.Equal((27, 24), (world.LastColumn, world.LastRow));
        Assert.True(grid.Contains(new MapGridCell(0, 0)));
        Assert.True(grid.Contains(new MapGridCell(27, 24)));
        Assert.False(grid.Contains(new MapGridCell(-1, 5)));
        Assert.False(grid.Contains(new MapGridCell(28, 0)));
        Assert.False(grid.Contains(new MapGridCell(0, 25)));
        Assert.True(grid.TryGetCell(new MapPoint(-0.5, 5.5), out var overlay));
        Assert.Equal(new MapGridCell(-1, 5), overlay);
        Assert.Equal(new MapRectangle(-1, 5, 1, 1), grid.GetCellBounds(overlay));
        var negative = new MapGridCellRange(-3, -2, 6, 4);
        Assert.Equal((2, 1), (negative.LastColumn, negative.LastRow));
        Assert.True(negative.Contains(new MapGridCell(-3, -2)));
        Assert.False(negative.Contains(new MapGridCell(3, 0)));
        Assert.Equal(int.MaxValue, new MapGridCellRange(int.MaxValue, 0, 1, 1).LastColumn);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGridCellRange(0, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGridCellRange(0, 0, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGridCellRange(2, 0, int.MaxValue, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapGridCellRange(0, 2, 1, int.MaxValue));
        Assert.False(default(MapGridCellRange).Contains(default));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapGrid(default, 1, 1, cellBounds: default(MapGridCellRange)));
    }
}
