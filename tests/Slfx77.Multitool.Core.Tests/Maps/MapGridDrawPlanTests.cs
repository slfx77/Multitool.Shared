// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Checks the grid draw plan: unit lines all or nothing (none below four DIPs a cell or over 401 lines an axis, never
///     a clamped block), lines and labels clipped to a grid's cell bounds in its own numbers, labels on visible cells
///     thinned by a power-of-two stride so the budget covers the whole view, and both decisions independent of the pan.
///     Every expected number is worked out by hand from the stated rules; each case has a control a plausible wrong rule
///     would fail.
/// </summary>
public sealed class MapGridDrawPlanTests
{
    /// <summary>The fitted 1995 Daggerfall demo world map: 1,491.5 x 844 DIPs at 1.341 DIPs a map pixel.</summary>
    private const double FitWidth = 1491.5;

    /// <summary>The fitted view height in DIPs.</summary>
    private const double FitHeight = 844;

    /// <summary>The retail world's 1,000 x 500 map pixels.</summary>
    private static readonly MapGridCellRange RetailWorld = new(0, 0, 1000, 500);

    /// <summary>The 1996 demos' 28 x 25 world.</summary>
    private static readonly MapGridCellRange DemoWorld = new(0, 0, 28, 25);

    /// <summary>The unbounded and the retail-bounded unit grid of the world map.</summary>
    private static readonly MapGridCellRange?[] WorldBounds = [null, RetailWorld];

    /// <summary>Arena's first labeled row from west to east: its columns run east to west.</summary>
    private static readonly int[] ArenaColumnsWestToEast = [3, 2, 1, 0];

    /// <summary>A north-up Gamebryo grid's displayed rows from the top of the view down.</summary>
    private static readonly int[] GamebryoRowsTopDown = [1, 0, -1, -2];

    /// <summary>The padded line counts a 397.5-cell span takes as it pans across one cell.</summary>
    private static readonly long[] CapBoundaryLineCounts = [401, 402];

    /// <summary>
    ///     An unbounded north-up Gamebryo grid (4,096-unit cells, inverted rows) at 81.92 DIPs a cell keeps today's
    ///     lines, the padded visible range (columns -5 to 10, rows -10 to 0) all drawn, and labels the 13 x 8 cells the
    ///     1,000 x 600 view shows, columns -4 to 8 and rows 8 down to 1 in the source's own numbers, in row order.
    /// </summary>
    /// <remarks>
    ///     Control: today's walk visited the padded range, 15 x 10 = 150 cells; each of the 46 the plan leaves out
    ///     (column -5 or 9, row 9 or 0) lies wholly off screen, so its label drew nothing visible.
    /// </remarks>
    [Fact]
    public void UnboundedGridAtHighZoomKeepsTodaysLinesAndLabels()
    {
        var grid = new MapGrid(default, 4096, 4096, true, .01);
        var (layout, labels) = Plan(grid, 10_000, -20_000, .02, 1000, 600);

        Assert.Equal(MapGridLineState.Drawn, layout.Lines);
        Assert.Equal((-5L, 10L, -10L, 0L), Lines(layout));
        Assert.Equal(1, layout.LabelStride);
        Assert.Equal(79.92, layout.LabelWidth, 9);
        Assert.Equal(104, labels.Count);
        Assert.Equal(new MapGridCell(-4, 8), labels[0].Cell);
        Assert.Equal(new MapGridCell(8, 1), labels[^1].Cell);
        // Column -4 starts at map x -16,384: (-16,384 + 50 - 10,000) x 0.02 + 500 = -26.68.
        Assert.Equal(-26.68, labels[0].Anchor.X, 9);
        Assert.Equal(-36.28, labels[0].Anchor.Y, 9);
        var planned = labels.Select(static label => label.Cell).ToHashSet();
        var dropped = 0;
        for (var line = -10; line < 0; line++)
        {
            for (var column = -5; column < 10; column++)
            {
                var cell = new MapGridCell(column, -line - 1);
                if (planned.Contains(cell))
                {
                    continue;
                }

                dropped++;
                var bounds = grid.GetCellBounds(cell);
                var left = (bounds.X - 10_000) * .02 + 500;
                var right = (bounds.Right - 10_000) * .02 + 500;
                var top = (bounds.Y + 20_000) * .02 + 300;
                var bottom = (bounds.Bottom + 20_000) * .02 + 300;
                Assert.True(right <= 0 || left >= 1000 || bottom <= 0 || top >= 600, cell.ToString());
            }
        }

        Assert.Equal(46, dropped);
    }

    /// <summary>
    ///     The 1995 demo world map at fit (1.341 DIPs a map pixel, center (499.5, 250)) draws no grid line and no label,
    ///     bounded to the 1,000 x 500 world or not: the lines would touch every device pixel and read as a tint. From
    ///     4 DIPs a map pixel every line of the view is drawn (at 4: columns 312 to 687, rows 143 to 357); over 1 to 6 in
    ///     0.05 steps a drawn range always spans the whole visible area, clipped only by the bounds.
    /// </summary>
    /// <remarks>
    ///     Control: today's clamp kept 401 lines around the view center at fit, columns 299 to 699 and rows 50 to 450,
    ///     the pale 536-DIP square; that range fails the same coverage check.
    /// </remarks>
    [Fact]
    public void OverviewDrawsNoClampedSquare()
    {
        foreach (var bounds in WorldBounds)
        {
            var grid = new MapGrid(default, 1, 1, cellBounds: bounds);
            var (fit, fitLabels) = Plan(grid, 499.5, 250, 1.341, FitWidth, FitHeight);
            Assert.Equal(MapGridLineState.Unresolved, fit.Lines);
            Assert.Equal(0, fit.LabelStride);
            Assert.Empty(fitLabels);
            var (zoomed, _) = Plan(grid, 499.5, 250, 4, FitWidth, FitHeight);
            Assert.Equal(MapGridLineState.Drawn, zoomed.Lines);
            Assert.Equal((312L, 687L, 143L, 357L), Lines(zoomed));
            for (var step = 0; step <= 100; step++)
            {
                var scale = 1 + step * .05;
                var view = new MapViewportState(new MapPoint(499.5, 250), scale, FitWidth, FitHeight);
                var layout = MapGridDrawPlan.Build(grid, view, new List<MapGridLabel>());
                Assert.Equal(scale >= MapGridDrawPlan.MinimumLineSpacing, layout.Lines == MapGridLineState.Drawn);
                Assert.True(layout.Lines != MapGridLineState.Drawn || CoversView(grid, view, Lines(layout)),
                    scale.ToString(CultureInfo.InvariantCulture));
            }
        }

        var fitView = new MapViewportState(new MapPoint(499.5, 250), 1.341, FitWidth, FitHeight);
        Assert.False(CoversView(new MapGrid(default, 1, 1), fitView, (299, 699, 50, 450)));
    }

    /// <summary>
    ///     A view that needs more than 401 lines along an axis draws none: the unit grid at 4.5 DIPs a cell in a 2,400-DIP
    ///     wide view needs columns -268 to 268, 537 lines, and the plan reports that whole range as over the cap.
    /// </summary>
    /// <remarks>Control: the same view 1,600 DIPs wide needs columns -179 to 179, 359 lines, and draws them all.</remarks>
    [Fact]
    public void OverLineCapDrawsNothing()
    {
        var grid = new MapGrid(default, 1, 1);
        var (wide, _) = Plan(grid, 0, 0, 4.5, 2400, 600);
        Assert.Equal(MapGridLineState.OverLineCap, wide.Lines);
        Assert.Equal((-268L, 268L, -68L, 68L), Lines(wide));
        var (narrow, _) = Plan(grid, 0, 0, 4.5, 1600, 600);
        Assert.Equal(MapGridLineState.Drawn, narrow.Lines);
        Assert.Equal((-179L, 179L, -68L, 68L), Lines(narrow));
    }

    /// <summary>
    ///     The line cap depends on the zoom, not the pan: a 1,920-DIP view spanning 397.5 unit cells could need
    ///     ceil(397.5) + 4 = 402 lines, so it draws none at any of 20 pans across one cell; at 396.5 cells it could need
    ///     401 and draws them all at every pan.
    /// </summary>
    /// <remarks>
    ///     Control: the padded range the plan reports at 397.5 cells holds 401 lines at some of those pans and 402 at
    ///     others, so a cap on the current range would switch the whole grid on and off while the view pans.
    /// </remarks>
    [Fact]
    public void LineCapDoesNotDependOnPan()
    {
        var grid = new MapGrid(default, 1, 1);
        var capped = 1920 / 397.5;
        var drawn = 1920 / 396.5;
        var counts = new HashSet<long>();
        for (var step = 0; step < 20; step++)
        {
            var x = step * .05;
            var (over, _) = Plan(grid, x, 0, capped, 1920, 600);
            Assert.Equal(MapGridLineState.OverLineCap, over.Lines);
            counts.Add(over.LastColumnLine - over.FirstColumnLine + 1);
            var (under, _) = Plan(grid, x, 0, drawn, 1920, 600);
            Assert.Equal(MapGridLineState.Drawn, under.Lines);
            Assert.True(under.LastColumnLine - under.FirstColumnLine + 1 <= MapGridDrawPlan.MaximumLinesPerAxis);
        }

        Assert.Equal(CapBoundaryLineCounts, counts.Order());
    }

    /// <summary>
    ///     The label stride depends on the zoom, not the pan: a 945 x 945 view of 30-DIP unit cells spans 31.5 cells
    ///     each way, so it could show ceil(31.5) + 1 = 33 x 33 = 1,089 cells, over the budget, and labels every second
    ///     number at each of 16 pans across one cell.
    /// </summary>
    /// <remarks>
    ///     Control: centered on (0, 0) the view shows 32 x 32 = 1,024 cells, within the budget, and centered on
    ///     (0.5, 0.5) it shows 33 x 33 = 1,089, so a stride chosen from the current cells would drop three quarters of the
    ///     labels and bring them back while the view pans.
    /// </remarks>
    [Fact]
    public void LabelStrideDoesNotDependOnPan()
    {
        var grid = new MapGrid(default, 1, 1);
        for (var column = 0; column < 4; column++)
        {
            for (var row = 0; row < 4; row++)
            {
                var (layout, labels) = Plan(grid, column * .25, row * .25, 30, 945, 945);
                Assert.Equal(2, layout.LabelStride);
                Assert.All(labels, static label => Assert.True(label.Cell.Column % 2 == 0 && label.Cell.Row % 2 == 0));
            }
        }

        Assert.Equal(1024L, VisibleCells(grid, new MapViewportState(new MapPoint(0, 0), 30, 945, 945)));
        Assert.Equal(1089L, VisibleCells(grid, new MapViewportState(new MapPoint(.5, .5), 30, 945, 945)));
    }

    /// <summary>
    ///     The 1996 demo world at fit (30.384 DIPs a map pixel, center (13.5, 12.5)) bounded to its 28 x 25 cells draws
    ///     lines from column 0 to 28 and row 0 to 25 only, and all 700 labels, (0, 0) to (27, 24), none in the margins;
    ///     (0, 0) is anchored 1/81.92 of a pixel inside its corner, at (335.937, 42.571) DIPs.
    /// </summary>
    /// <remarks>
    ///     Control: the same view unbounded lines the margins (columns -13 to 40, rows -3 to 28) and has
    ///     51 x 29 = 1,479 visible cells, so it labels every second number, 390 labels from row -2 down to row 26, the
    ///     bottom of the view; today's walk spent its 1,024 visits in row order over the padded range and stopped at
    ///     (3, 16), as the picture of November 30 shows.
    /// </remarks>
    [Fact]
    public void BoundedSmallWorldDrawsOnlyItsCells()
    {
        var bounded = new MapGrid(default, 1, 1, cellBounds: DemoWorld);
        var (layout, labels) = Plan(bounded, 13.5, 12.5, 30.384, FitWidth, FitHeight);

        Assert.Equal(MapGridLineState.Drawn, layout.Lines);
        Assert.Equal((0L, 28L, 0L, 25L), Lines(layout));
        Assert.Equal(1, layout.LabelStride);
        Assert.Equal(700, labels.Count);
        var cells = labels.Select(static label => label.Cell).ToHashSet();
        Assert.Equal(700, cells.Count);
        Assert.Contains(new MapGridCell(0, 0), cells);
        Assert.Contains(new MapGridCell(27, 24), cells);
        Assert.Contains(new MapGridCell(0, 24), cells);
        Assert.All(cells, static cell => Assert.True(DemoWorld.Contains(cell), cell.ToString()));
        Assert.Equal(new MapGridCell(0, 0), labels[0].Cell);
        Assert.Equal(335.9368984375, labels[0].Anchor.X, 1e-9);
        Assert.Equal(42.5708984375, labels[0].Anchor.Y, 1e-9);
        Assert.Equal(29.642203125, layout.LabelWidth, 9);

        var (open, openLabels) = Plan(new MapGrid(default, 1, 1), 13.5, 12.5, 30.384, FitWidth, FitHeight);
        Assert.Equal((-13L, 40L, -3L, 28L), Lines(open));
        Assert.Equal(2, open.LabelStride);
        Assert.Equal(390, openLabels.Count);
        Assert.Contains(openLabels, static label => label.Cell == new MapGridCell(-12, 26));
        Assert.Contains(openLabels, static label => label.Cell == new MapGridCell(38, -2));
        Assert.Equal(new MapGridCell(3, 16), LastCellOfTodaysWalk(-13, 40, -3, 28));
    }

    /// <summary>
    ///     Bounds are in the grid's own numbers on inverted and offset frames. (a) Arena's level of 4 x 4 voxels, origin
    ///     on its east edge at x = 512 with columns running west: column lines -4 to 0 (map x 0 to 512) and its 16
    ///     labels, column 0 easternmost. (b) A north-up Gamebryo grid bounded to columns -3 to 2 and rows -2 to 1: row
    ///     lines -2 to 2 (map y -8,192 to 8,192), displayed rows 1 at the top down to -2. (c) A grid whose origin is
    ///     (-1,000, -500): lines and anchors follow the origin.
    /// </summary>
    /// <remarks>
    ///     Control: the same bounds on an upright grid with Arena's origin start at line 0, map x 512, east of the level;
    ///     reading the bounds as line indices instead of numbers would do the same on the inverted grid.
    /// </remarks>
    [Fact]
    public void NegativeAndInvertedFramesBoundTheirOwnNumbers()
    {
        var level = new MapGridCellRange(0, 0, 4, 4);
        var arena = new MapGrid(new MapPoint(512, 0), 128, 128, invertColumns: true, cellBounds: level);
        var (arenaLayout, arenaLabels) = Plan(arena, 256, 256, 1, 1000, 1000);
        Assert.Equal(MapGridLineState.Drawn, arenaLayout.Lines);
        Assert.Equal((-4L, 0L, 0L, 4L), Lines(arenaLayout));
        Assert.Equal(16, arenaLabels.Count);
        var westToEast = arenaLabels.Where(static label => label.Cell.Row == 0).ToList();
        Assert.Equal(ArenaColumnsWestToEast, westToEast.Select(static label => label.Cell.Column));
        // Column 0 is index -1, map x 384: (384 + 1.5625 - 256) x 1 + 500.
        Assert.Equal(629.5625, westToEast[^1].Anchor.X, 9);
        var upright = new MapGrid(new MapPoint(512, 0), 128, 128, cellBounds: level);
        Assert.Equal(0L, Plan(upright, 256, 256, 1, 1000, 1000).Layout.FirstColumnLine);

        var gamebryo = new MapGrid(default, 4096, 4096, true, .01, cellBounds: new MapGridCellRange(-3, -2, 6, 4));
        var (gamebryoLayout, gamebryoLabels) = Plan(gamebryo, 0, 0, .02, 1000, 1000);
        Assert.Equal((-3L, 3L, -2L, 2L), Lines(gamebryoLayout));
        Assert.Equal(24, gamebryoLabels.Count);
        Assert.Equal(GamebryoRowsTopDown, gamebryoLabels.Select(static label => label.Cell.Row).Distinct());
        Assert.Equal(new MapGridCell(-3, 1), gamebryoLabels[0].Cell);

        var shifted = new MapGrid(new MapPoint(-1000, -500), 100, 100);
        var (shiftedLayout, shiftedLabels) = Plan(shifted, 0, 0, 1, 400, 400);
        Assert.Equal((7L, 13L, 2L, 8L), Lines(shiftedLayout));
        Assert.Equal(16, shiftedLabels.Count);
        Assert.Equal(new MapGridCell(8, 3), shiftedLabels[0].Cell);
        // Column 8 starts at map x -1,000 + 800 = -200, the view's left edge; the inset is 100 x 50 / 4,096.
        Assert.Equal(1.220703125, shiftedLabels[0].Anchor.X, 9);
        Assert.Equal(1.220703125, shiftedLabels[0].Anchor.Y, 9);
    }

    /// <summary>
    ///     When the visible cells outnumber the budget the labels thin evenly instead of stopping partway down: the unit
    ///     grid at 25 DIPs a cell in a 1,600 x 900 view shows 65 x 37 = 2,405 cells, so every second number is labeled,
    ///     33 x 19 = 627 labels from column -32 to 32 and row -18 to 18, the first and last visible ones. With inverted
    ///     rows the stride aligns on the displayed numbers: 594 labels, rows -18 to 16, all even.
    /// </summary>
    /// <remarks>
    ///     Control: a quarter of the view (800 x 450) shows 33 x 19 = 627 cells, within the budget, and labels all of
    ///     them at stride 1, odd numbers included.
    /// </remarks>
    [Fact]
    public void LabelBudgetCoversTheWholeView()
    {
        var grid = new MapGrid(default, 1, 1);
        var (layout, labels) = Plan(grid, .3, .7, 25, 1600, 900);
        Assert.Equal(2, layout.LabelStride);
        Assert.Equal(627, labels.Count);
        Assert.All(labels, static label => Assert.True(label.Cell.Column % 2 == 0 && label.Cell.Row % 2 == 0));
        Assert.Equal((-32, 32, -18, 18), Extent(labels));

        var inverted = new MapGrid(default, 1, 1, true);
        var (invertedLayout, invertedLabels) = Plan(inverted, .3, .7, 25, 1600, 900);
        Assert.Equal(2, invertedLayout.LabelStride);
        Assert.Equal(594, invertedLabels.Count);
        Assert.All(invertedLabels,
            static label => Assert.True(label.Cell.Column % 2 == 0 && label.Cell.Row % 2 == 0));
        Assert.Equal((-32, 32, -18, 16), Extent(invertedLabels));

        var (quarter, quarterLabels) = Plan(grid, .3, .7, 25, 800, 450);
        Assert.Equal(1, quarter.LabelStride);
        Assert.Equal(627, quarterLabels.Count);
        Assert.Contains(quarterLabels, static label => label.Cell == new MapGridCell(-15, -9));
    }

    /// <summary>
    ///     The label thresholds are unchanged: none at exactly the grid's label scale (strict), all at the next
    ///     representable scale; none on 23.9-DIP cells, all on 24-DIP cells; none with an infinite label scale.
    /// </summary>
    /// <remarks>
    ///     Control: each refused case has a neighbor that labels every visible cell, so the gate is what refuses.
    /// </remarks>
    [Fact]
    public void LabelThresholdsAreUnchanged()
    {
        var gated = new MapGrid(default, 1, 1, labelMinimumScale: 30);
        Assert.Empty(Plan(gated, 0, 0, 30, 300, 300).Labels);
        Assert.Equal(100, Plan(gated, 0, 0, Math.BitIncrement(30.0), 300, 300).Labels.Count);
        var plain = new MapGrid(default, 1, 1);
        var (small, smallLabels) = Plan(plain, 0, 0, 23.9, 300, 300);
        Assert.Equal(MapGridLineState.Drawn, small.Lines);
        Assert.Equal(0, small.LabelStride);
        Assert.Empty(smallLabels);
        Assert.Equal(196, Plan(plain, 0, 0, 24, 300, 300).Labels.Count);
        var never = new MapGrid(default, 1, 1, labelMinimumScale: double.PositiveInfinity);
        Assert.Empty(Plan(never, 0, 0, 100, 300, 300).Labels);
        Assert.Equal(16, Plan(plain, 0, 0, 100, 300, 300).Labels.Count);
    }

    /// <summary>
    ///     A view whose padded line indices do not fit a 32-bit cell number (map x 10^12) plans nothing, a view wholly
    ///     outside a grid's bounds plans nothing, the caller's existing labels are kept, and null arguments are refused.
    /// </summary>
    /// <remarks>Control: map x 10^9 still fits and draws every line and label, numbered from 999,999,995.</remarks>
    [Fact]
    public void UnrepresentableIndicesDrawNothing()
    {
        var grid = new MapGrid(default, 1, 1);
        var (far, farLabels) = Plan(grid, 1e12, 0, 30, 300, 300);
        Assert.Equal(new MapGridLayout(MapGridLineState.Unrepresentable, 0, 0, 0, 0, 0, 0, 0), far);
        Assert.Empty(farLabels);
        var (near, nearLabels) = Plan(grid, 1e9, 0, 30, 300, 300);
        Assert.Equal(MapGridLineState.Drawn, near.Lines);
        Assert.Equal(999_999_994L, near.FirstColumnLine);
        Assert.Equal(100, nearLabels.Count);
        Assert.Equal(new MapGridCell(999_999_995, -5), nearLabels[0].Cell);

        var bounded = new MapGrid(default, 1, 1, cellBounds: DemoWorld);
        var (outside, outsideLabels) = Plan(bounded, 100, 100, 30, 300, 300);
        Assert.Equal(new MapGridLayout(MapGridLineState.OutsideBounds, 0, 0, 0, 0, 0, 0, 0), outside);
        Assert.Empty(outsideLabels);

        var view = new MapViewportState(new MapPoint(0, 0), 30, 300, 300);
        var kept = new MapGridLabel(new MapGridCell(99, 99), new MapPoint(1, 2));
        var existing = new List<MapGridLabel> { kept };
        MapGridDrawPlan.Build(grid, view, existing);
        Assert.Equal(101, existing.Count);
        Assert.Equal(kept, existing[0]);
        Assert.Throws<ArgumentNullException>(() => MapGridDrawPlan.Build(null!, view, existing));
        Assert.Throws<ArgumentNullException>(() => MapGridDrawPlan.Build(grid, null!, existing));
        Assert.Throws<ArgumentNullException>(() => MapGridDrawPlan.Build(grid, view, null!));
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

    /// <summary>The planned line range as one value.</summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The first and last column and row lines.</returns>
    private static (long FirstColumn, long LastColumn, long FirstRow, long LastRow) Lines(MapGridLayout layout)
    {
        return (layout.FirstColumnLine, layout.LastColumnLine, layout.FirstRowLine, layout.LastRowLine);
    }

    /// <summary>The smallest and largest labeled column and row.</summary>
    /// <param name="labels">The labels.</param>
    /// <returns>The extent.</returns>
    private static (int FirstColumn, int LastColumn, int FirstRow, int LastRow) Extent(List<MapGridLabel> labels)
    {
        return (labels.Min(static label => label.Cell.Column), labels.Max(static label => label.Cell.Column),
            labels.Min(static label => label.Cell.Row), labels.Max(static label => label.Cell.Row));
    }

    /// <summary>Counts the cells of an unbounded upright grid that intersect the viewport, from its edges alone.</summary>
    /// <param name="grid">The grid.</param>
    /// <param name="view">The viewport.</param>
    /// <returns>The visible columns times the visible rows.</returns>
    private static long VisibleCells(MapGrid grid, MapViewportState view)
    {
        var topLeft = view.ToMap(new MapPoint(0, 0));
        var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
        var columns = (long)Math.Ceiling((bottomRight.X - grid.Origin.X) / grid.CellWidth) -
                      (long)Math.Floor((topLeft.X - grid.Origin.X) / grid.CellWidth);
        var rows = (long)Math.Ceiling((bottomRight.Y - grid.Origin.Y) / grid.CellHeight) -
                   (long)Math.Floor((topLeft.Y - grid.Origin.Y) / grid.CellHeight);
        return columns * rows;
    }

    /// <summary>
    ///     Tests whether an upright grid's line range spans the whole visible area, clipped only by the grid's bounds.
    /// </summary>
    /// <param name="grid">The grid.</param>
    /// <param name="view">The viewport.</param>
    /// <param name="lines">The first and last column and row lines.</param>
    /// <returns>True when every visible cell edge lies inside the range.</returns>
    private static bool CoversView(MapGrid grid, MapViewportState view,
        (long FirstColumn, long LastColumn, long FirstRow, long LastRow) lines)
    {
        var topLeft = view.ToMap(new MapPoint(0, 0));
        var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
        var left = (long)Math.Floor((topLeft.X - grid.Origin.X) / grid.CellWidth);
        var right = (long)Math.Ceiling((bottomRight.X - grid.Origin.X) / grid.CellWidth);
        var top = (long)Math.Floor((topLeft.Y - grid.Origin.Y) / grid.CellHeight);
        var bottom = (long)Math.Ceiling((bottomRight.Y - grid.Origin.Y) / grid.CellHeight);
        if (grid.CellBounds is { } bounds)
        {
            left = Math.Max(left, bounds.FirstColumn);
            right = Math.Min(right, bounds.LastColumn + 1L);
            top = Math.Max(top, bounds.FirstRow);
            bottom = Math.Min(bottom, bounds.LastRow + 1L);
        }

        return lines.FirstColumn <= left && lines.LastColumn >= right && lines.FirstRow <= top &&
               lines.LastRow >= bottom;
    }

    /// <summary>
    ///     The last cell today's label walk visited: the padded range in row order, cells first to last - 1 on each axis,
    ///     stopping after <see cref="MapGridDrawPlan.MaximumLabels" /> visits whether or not a label was drawn.
    /// </summary>
    /// <param name="firstColumn">The first padded column line.</param>
    /// <param name="lastColumn">The last padded column line.</param>
    /// <param name="firstRow">The first padded row line.</param>
    /// <param name="lastRow">The last padded row line.</param>
    /// <returns>The last visited cell of an upright grid.</returns>
    private static MapGridCell LastCellOfTodaysWalk(int firstColumn, int lastColumn, int firstRow, int lastRow)
    {
        var examined = 0;
        var last = default(MapGridCell);
        for (var row = firstRow; row < lastRow; row++)
        {
            for (var column = firstColumn; column < lastColumn && examined < MapGridDrawPlan.MaximumLabels; column++)
            {
                last = new MapGridCell(column, row);
                examined++;
            }
        }

        return last;
    }
}
