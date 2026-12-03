// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Checks the grid draw plan's two limits where its pan-independent bounds meet rounding and cell bounds: a frame
///     whose edges round one cell wider than the bound neither draws more than 401 lines on an axis nor drops its labels,
///     a bounded axis takes the label stride its own numbers need, and a bounded world keeps one line cap at one zoom
///     wherever it is panned. Every expected number is worked out in double arithmetic from the stated rules; each case
///     has a control a plausible wrong rule would fail.
/// </summary>
public sealed class MapGridDrawPlanLimitTests
{
    /// <summary>A cell side that no binary fraction holds exactly, so the view's two edges round separately.</summary>
    private const double Cell = .7;

    /// <summary>The retail Daggerfall world's 1,000 x 500 map pixels.</summary>
    private static readonly MapGridCellRange RetailWorld = new(0, 0, 1000, 500);

    /// <summary>
    ///     A 1,920-DIP view of 0.7-unit cells at 1,920 / (397 x 0.7) DIPs a unit spans 396.99999999999994 cells, a bound
    ///     of ceil(s) + 4 = 401 lines. Centered at x = -183.04999999999998 both edges round onto grid lines and the padded
    ///     range holds column lines -462 to -61, 402 lines, so the plan draws none.
    /// </summary>
    /// <remarks>
    ///     Control: centered at x = -183.05 the range holds lines -462 to -62, 401, and the plan draws them all; a cap on
    ///     the bound alone would also draw the 402 lines of the first pan.
    /// </remarks>
    [Fact]
    public void RoundingNeverExceedsTheLineCap()
    {
        var grid = new MapGrid(default, Cell, Cell);
        const double scale = 1920 / (397 * Cell);
        var (over, _) = Plan(grid, -183.04999999999998, 0, scale, 1920, 600);
        Assert.Equal(MapGridLineState.OverLineCap, over.Lines);
        Assert.Equal((-462L, -61L), (over.FirstColumnLine, over.LastColumnLine));

        var (drawn, _) = Plan(grid, -183.05, 0, scale, 1920, 600);
        Assert.Equal(MapGridLineState.Drawn, drawn.Lines);
        Assert.Equal((-462L, -62L), (drawn.FirstColumnLine, drawn.LastColumnLine));
    }

    /// <summary>
    ///     An 868 x 868 view of 0.7-unit cells at 40 DIPs a unit spans 31 cells each way, a bound of 32 x 32 = 1,024
    ///     visible cells. Centered at (-346.15, 0.35) its left edge falls at cell -510.00000000000006 and it shows
    ///     33 x 32 = 1,056, so the plan labels every second number, 16 x 16 = 256 labels from (-510, -16) to (-480, 14).
    /// </summary>
    /// <remarks>
    ///     Control: centered at x = -346.1 the view shows 32 x 32 cells and the plan labels all 1,024 at stride 1; a
    ///     stride from the bound alone would choose 1 at the first pan too and then drop every label as over the budget.
    /// </remarks>
    [Fact]
    public void RoundingNeverEmptiesTheLabels()
    {
        var grid = new MapGrid(default, Cell, Cell);
        var (thinned, thinnedLabels) = Plan(grid, -346.15, .35, 40, 868, 868);
        Assert.Equal(2, thinned.LabelStride);
        Assert.Equal(256, thinnedLabels.Count);
        Assert.Equal(new MapGridCell(-510, -16), thinnedLabels[0].Cell);
        Assert.Equal(new MapGridCell(-480, 14), thinnedLabels[^1].Cell);

        var (full, fullLabels) = Plan(grid, -346.1, .35, 40, 868, 868);
        Assert.Equal(1, full.LabelStride);
        Assert.Equal(1024, fullLabels.Count);
    }

    /// <summary>
    ///     A grid bounded to columns 1 to 65 and rows 1 to 63, seen whole at 24 DIPs a cell in a 1,680 x 1,680 view: at
    ///     stride 2 its bounds hold 32 even columns and 31 even rows, 992 labels, within the budget, so the plan labels
    ///     every second number at each of 64 pans across one cell; centered at (33, 32), 992 labels from (2, 2) to
    ///     (64, 62).
    /// </summary>
    /// <remarks>
    ///     Control: unbounded, the same view could show 71 x 71 cells and takes stride 4. Counting ceil(65 / 2) x
    ///     ceil(63 / 2) = 33 x 32 = 1,056 aligned cells, more than the bounds hold, would take stride 4 here as well.
    /// </remarks>
    [Fact]
    public void BoundedAxisStrideCountsItsOwnNumbers()
    {
        var bounded = new MapGrid(default, 1, 1, cellBounds: new MapGridCellRange(1, 1, 65, 63));
        for (var column = 0; column < 8; column++)
        {
            for (var row = 0; row < 8; row++)
            {
                var (layout, labels) = Plan(bounded, 33 + column * .125, 32 + row * .125, 24, 1680, 1680);
                Assert.Equal(2, layout.LabelStride);
                Assert.True(labels.Count <= MapGridDrawPlan.MaximumLabels);
            }
        }

        var (centered, centeredLabels) = Plan(bounded, 33, 32, 24, 1680, 1680);
        Assert.Equal(2, centered.LabelStride);
        Assert.Equal(992, centeredLabels.Count);
        Assert.Equal(new MapGridCell(2, 2), centeredLabels[0].Cell);
        Assert.Equal(new MapGridCell(64, 62), centeredLabels[^1].Cell);

        Assert.Equal(4, Plan(new MapGrid(default, 1, 1), 33, 32, 24, 1680, 1680).Layout.LabelStride);
    }

    /// <summary>
    ///     A bounded world has one line cap at one zoom wherever it is panned: the retail world at 4.5 DIPs a cell in a
    ///     2,400 x 600 view needs column lines 232 to 768, 537, at its middle (x = 500), so the plan draws none there, and
    ///     none near its west edge (x = 100) either, where the bounds clip the range to lines 0 to 368.
    /// </summary>
    /// <remarks>
    ///     Control: those 369 lines are under the cap, so a cap on the current range would draw them near the edge and
    ///     drop the whole grid while the view pans east.
    /// </remarks>
    [Fact]
    public void BoundedWorldKeepsOneLineCapAcrossPans()
    {
        var grid = new MapGrid(default, 1, 1, cellBounds: RetailWorld);
        var (middle, _) = Plan(grid, 500, 250, 4.5, 2400, 600);
        Assert.Equal(MapGridLineState.OverLineCap, middle.Lines);
        Assert.Equal((232L, 768L), (middle.FirstColumnLine, middle.LastColumnLine));

        var (west, _) = Plan(grid, 100, 250, 4.5, 2400, 600);
        Assert.Equal(MapGridLineState.OverLineCap, west.Lines);
        Assert.Equal((0L, 368L), (west.FirstColumnLine, west.LastColumnLine));
        Assert.True(west.LastColumnLine - west.FirstColumnLine + 1 <= MapGridDrawPlan.MaximumLinesPerAxis);
    }

    /// <summary>Plans one frame of a grid.</summary>
    /// <param name="grid">The grid.</param>
    /// <param name="x">The view center's map X.</param>
    /// <param name="y">The view center's map Y.</param>
    /// <param name="scale">DIPs per map unit.</param>
    /// <param name="width">The view width in DIPs.</param>
    /// <param name="height">The view height in DIPs.</param>
    /// <returns>The layout and the planned labels.</returns>
    private static (MapGridLayout Layout, List<MapGridLabel> Labels) Plan(MapGrid grid, double x, double y,
        double scale, double width, double height)
    {
        var labels = new List<MapGridLabel>();
        var layout = MapGridDrawPlan.Build(grid, new MapViewportState(new MapPoint(x, y), scale, width, height),
            labels);
        return (layout, labels);
    }
}
