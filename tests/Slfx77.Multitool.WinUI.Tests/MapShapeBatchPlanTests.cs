// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.WinUI.Maps;
using Xunit;
using Kind = Slfx77.Multitool.WinUI.Maps.MapShapeBatchPlan.RunKind;
using Role = Slfx77.Multitool.WinUI.Maps.MapShapeBatchPlan.ShapeRole;
using Style = Slfx77.Multitool.WinUI.Maps.MapShapeBatchPlan.ShapeStyle;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins how a layer's shapes split into runs: contiguous and in paint order, merged only where one stroke of one
///     opaque color covers the same pixels, one draw each for translucent strokes, and the per-frame path for the rest.
/// </summary>
/// <remarks>
///     Expected colors are worked by hand from single-precision products rounded to nearest with ties to even, as the
///     map has always converted colors: the thin-wall blue (0.45, 0.8, 1) is 114.75, 204 and 255, so (115, 204, 255);
///     the amber's blue 0.3 times 255 is 76.5 in single precision and rounds to 76 (away from zero would give 77); the
///     thin-wall white's alpha 0.9 times 255 is 229.5 in single precision and rounds to 230. Every rule a plausible
///     alternative could replace has a case that alternative fails: grouping by style reorders paint, merging by color
///     alone merges two widths, merging translucent strokes blends their overlaps once, reading alpha from the float
///     instead of the drawn byte splits strokes that draw identically, and letting an invisible shape split a run costs
///     a draw.
/// </remarks>
public sealed class MapShapeBatchPlanTests
{
    private const uint Blue = 0xFF73CCFF;
    private const uint Amber = 0xFFFFBF4C;
    private const uint TranslucentWhite = 0xE6FFFFFF;

    /// <summary>Three shapes painted in stored order.</summary>
    private static readonly int[] StoredOrder = [0, 1, 2];

    /// <summary>The same three grouped by style, the near miss that reorders paint.</summary>
    private static readonly int[] StyleGroupedOrder = [0, 2, 1];

    /// <summary>Colors pack as the bytes the map draws, ties to even.</summary>
    [Fact]
    public void ColorsPackAsTheMapDrawsThem()
    {
        Assert.Equal(0xFFFFFFFFu, MapShapeBatchPlan.ToArgb(Vector4.One));
        Assert.Equal(0u, MapShapeBatchPlan.ToArgb(Vector4.Zero));
        Assert.Equal(Blue, MapShapeBatchPlan.ToArgb(new Vector4(.45f, .8f, 1, 1)));
        Assert.Equal(Amber, MapShapeBatchPlan.ToArgb(new Vector4(1, .75f, .3f, 1)));
        Assert.Equal(TranslucentWhite, MapShapeBatchPlan.ToArgb(new Vector4(1, 1, 1, .9f)));
    }

    /// <summary>Consecutive opaque stroke-only paths of one color and width make one merged run.</summary>
    [Fact]
    public void ConsecutiveOpaqueStrokesOfOneStyleMerge()
    {
        var plan = MapShapeBatchPlan.Create([Path(Blue), Path(Blue), Path(Blue)]);
        Assert.Equal(new[] { (Kind.Merged, 0, 3) }, Runs(plan));
        Assert.All(plan.Roles, role => Assert.Equal(Role.Merged, role));
    }

    /// <summary>A new stroke color or width starts a new run, even when the color alone matches.</summary>
    [Fact]
    public void AColorOrWidthChangeStartsANewRun()
    {
        var plan = MapShapeBatchPlan.Create([Path(Blue), Path(Blue), Path(Amber), Path(Amber, 2.5f)]);
        Assert.Equal(new[] { (Kind.Merged, 0, 2), (Kind.Merged, 2, 1), (Kind.Merged, 3, 1) }, Runs(plan));
    }

    /// <summary>
    ///     Near miss: shapes of one style separated by another style never merge. Grouping by style would paint the third
    ///     shape before the second, under it instead of over it.
    /// </summary>
    [Fact]
    public void ShapesOfOneStyleApartNeverMerge()
    {
        Style[] styles = [Path(Blue), Path(Amber), Path(Blue)];
        var plan = MapShapeBatchPlan.Create(styles);
        Assert.Equal(new[] { (Kind.Merged, 0, 1), (Kind.Merged, 1, 1), (Kind.Merged, 2, 1) }, Runs(plan));
        Assert.Equal(StoredOrder, PaintOrder(plan));
        var groupedByStyle = Enumerable.Range(0, styles.Length).GroupBy(index => styles[index].StrokeArgb)
            .SelectMany(group => group).ToArray();
        Assert.Equal(StyleGroupedOrder, groupedByStyle);
    }

    /// <summary>Translucent strokes keep one draw each, so their overlaps still blend twice.</summary>
    [Fact]
    public void TranslucentStrokesKeepADrawEach()
    {
        var plan = MapShapeBatchPlan.Create([Path(TranslucentWhite), Path(TranslucentWhite)]);
        Assert.Equal(new[] { (Kind.Separate, 0, 2) }, Runs(plan));
        Assert.All(plan.Roles, role => Assert.Equal(Role.Separate, role));
    }

    /// <summary>
    ///     Near miss: opacity is the drawn alpha byte, not the float. Alpha 0.999 draws as 255 and merges with an opaque
    ///     stroke of the same color; 0.997 draws as 254 and stays separate between two opaque runs.
    /// </summary>
    [Fact]
    public void OpacityIsTheDrawnAlphaByte()
    {
        var nearlyOpaque = MapShapeBatchPlan.ToArgb(new Vector4(.45f, .8f, 1, .999f));
        var justTranslucent = MapShapeBatchPlan.ToArgb(new Vector4(.45f, .8f, 1, .997f));
        Assert.Equal(Blue, nearlyOpaque);
        Assert.Equal(0xFE73CCFFu, justTranslucent);
        Assert.Equal(new[] { (Kind.Merged, 0, 2) }, Runs(MapShapeBatchPlan.Create([Path(Blue), Path(nearlyOpaque)])));
        Assert.Equal(new[] { (Kind.Merged, 0, 1), (Kind.Separate, 1, 1), (Kind.Merged, 2, 1) },
            Runs(MapShapeBatchPlan.Create([Path(Blue), Path(justTranslucent), Path(Blue)])));
    }

    /// <summary>
    ///     A shape that paints nothing (no width, or a stroke whose alpha byte is zero, with no visible fill) joins the
    ///     run around it; a leading one joins the first run, and a layer of nothing else is one per-frame run.
    /// </summary>
    [Fact]
    public void ShapesThatPaintNothingNeverSplitARun()
    {
        var invisible = MapShapeBatchPlan.ToArgb(new Vector4(.45f, .8f, 1, .001f));
        Assert.Equal(0u, invisible >> 24);
        var plan = MapShapeBatchPlan.Create([Path(Blue), Path(Blue, 0), Path(invisible), Path(Blue)]);
        Assert.Equal(new[] { (Kind.Merged, 0, 4) }, Runs(plan));
        Assert.Equal(new[] { Role.Merged, Role.Hidden, Role.Hidden, Role.Merged }, plan.Roles);
        Assert.Equal(new[] { (Kind.Merged, 0, 2) }, Runs(MapShapeBatchPlan.Create([Path(Amber, 0), Path(Blue)])));
        Assert.Equal(new[] { (Kind.PerFrame, 0, 2) },
            Runs(MapShapeBatchPlan.Create([Path(Amber, 0), Path(invisible)])));
    }

    /// <summary>
    ///     Visible fills, rectangles and ellipses keep the per-frame path and share one run however they differ; a fill
    ///     whose alpha byte is zero paints nothing, so its opaque stroke still merges.
    /// </summary>
    [Fact]
    public void FillsRectanglesAndEllipsesKeepThePerFramePath()
    {
        var plan = MapShapeBatchPlan.Create([
            Path(Blue, fill: 0x80FF0000), new Style(false, Amber, 2, null, 4), new Style(false, Blue, 1, Blue, 0),
            Path(Blue, fill: 0x00FF0000), Path(Blue)
        ]);
        Assert.Equal(new[] { (Kind.PerFrame, 0, 3), (Kind.Merged, 3, 2) }, Runs(plan));
        Assert.Equal(new[] { Role.PerFrame, Role.PerFrame, Role.PerFrame, Role.Merged, Role.Merged }, plan.Roles);
    }

    /// <summary>
    ///     A merged run holds at most 16,384 segments; the next shape starts a new run. A single shape beyond the limit
    ///     keeps the per-frame path, and one at the limit merges.
    /// </summary>
    [Fact]
    public void MergedRunsStopAtTheSegmentLimit()
    {
        Assert.Equal(16_384, MapShapeBatchPlan.MaximumMergedSegments);
        var plan = MapShapeBatchPlan.Create([
            Path(Blue, segments: 10_000), Path(Blue, segments: 6_384),
            Path(Blue, segments: 1)
        ]);
        Assert.Equal(new[] { (Kind.Merged, 0, 2), (Kind.Merged, 2, 1) }, Runs(plan));
        Assert.Equal(Role.Merged, MapShapeBatchPlan.Classify(Path(Blue, segments: 16_384)));
        Assert.Equal(Role.PerFrame, MapShapeBatchPlan.Classify(Path(Blue, segments: 16_385)));
        Assert.Equal(Role.PerFrame, MapShapeBatchPlan.Classify(Path(TranslucentWhite, segments: 16_385)));
    }

    /// <summary>
    ///     Over a long mixed layer, each style repeated three times in a row, the runs tile every shape in order and no run
    ///     mixes what it may not: a merged run's drawn shapes share one opaque color and width within the segment limit,
    ///     and no cached run holds a per-frame shape. The layer exercises multi-shape merges, separate runs, per-frame
    ///     runs, invisible shapes and a merge split by the segment limit (three 7,000-segment shapes in a row).
    /// </summary>
    [Fact]
    public void RunsTileTheLayerInPaintOrder()
    {
        Style[] palette =
        [
            Path(Blue), Path(Blue), Path(Amber), Path(TranslucentWhite), Path(Blue, 0), Path(Blue, 3),
            Path(Blue, fill: 0xFF102030), new(false, Amber, 2, null, 4), Path(Amber, segments: 7_000)
        ];
        var styles = Enumerable.Range(0, 600).Select(index => palette[index / 3 * 7 % 11 % palette.Length]).ToArray();
        var plan = MapShapeBatchPlan.Create(styles);
        Assert.Equal(Enumerable.Range(0, styles.Length), PaintOrder(plan));
        var next = 0;
        (uint StrokeArgb, float StrokeWidth)? previousMerge = null;
        var splitBySegments = false;
        var multiShapeMerge = false;
        foreach (var run in plan.Runs)
        {
            Assert.Equal(next, run.Start);
            Assert.True(run.Count >= 1);
            next = run.End;
            var drawn = Enumerable.Range(run.Start, run.Count).Where(index => plan.Roles[index] != Role.Hidden)
                .ToArray();
            if (run.Kind == Kind.PerFrame)
            {
                Assert.All(drawn, index => Assert.Equal(Role.PerFrame, plan.Roles[index]));
                previousMerge = null;
                continue;
            }

            var role = run.Kind == Kind.Merged ? Role.Merged : Role.Separate;
            Assert.All(drawn, index => Assert.Equal(role, plan.Roles[index]));
            if (run.Kind != Kind.Merged)
            {
                previousMerge = null;
                continue;
            }

            var key = Assert.Single(drawn.Select(index => (styles[index].StrokeArgb, styles[index].StrokeWidth))
                .Distinct());
            Assert.Equal(0xFFu, key.StrokeArgb >> 24);
            Assert.True(drawn.Sum(index => styles[index].Segments) <= MapShapeBatchPlan.MaximumMergedSegments);
            splitBySegments |= previousMerge is { } previous && previous.Equals(key);
            multiShapeMerge |= drawn.Length > 1;
            previousMerge = key;
        }

        Assert.Equal(styles.Length, next);
        Assert.True(splitBySegments, "No merge was split by the segment limit.");
        Assert.True(multiShapeMerge, "No run merged two drawn shapes.");
        Assert.Contains(plan.Runs, run => run.Kind == Kind.Separate);
        Assert.Contains(plan.Runs, run => run.Kind == Kind.PerFrame);
        Assert.Contains(plan.Roles, role => role == Role.Hidden);
    }

    /// <summary>An empty layer has no runs.</summary>
    [Fact]
    public void AnEmptyLayerHasNoRuns()
    {
        var plan = MapShapeBatchPlan.Create([]);
        Assert.Empty(plan.Runs);
        Assert.Empty(plan.Roles);
    }

    /// <summary>
    ///     A realized outline stays within 32,768 device pixels of its origin, stroke reach included, where single
    ///     precision keeps 1/512 of a pixel: the Arena lists at 1080p fit (half of 12,800 units at 0.0759375 pixels a
    ///     unit, 486 pixels) fit, and the same list at the world map's largest scale, 50, does not.
    /// </summary>
    [Fact]
    public void RealizedOutlinesStayWhereSinglePrecisionIsExact()
    {
        Assert.True(MapShapeBatchPlan.FitsRealization(16_379, 0, 2, 1));
        Assert.False(MapShapeBatchPlan.FitsRealization(16_379.5, 0, 2, 1));
        Assert.False(MapShapeBatchPlan.FitsRealization(0, 16_379.5, 2, 1));
        Assert.True(MapShapeBatchPlan.FitsRealization(6_400, 6_400, .0759375, 2));
        Assert.False(MapShapeBatchPlan.FitsRealization(6_400, 6_400, 50, 2));
        Assert.False(MapShapeBatchPlan.FitsRealization(double.NaN, 0, 1, 1));
        Assert.False(MapShapeBatchPlan.FitsRealization(1, 1, double.PositiveInfinity, 1));
    }

    /// <summary>A stroke-only path style.</summary>
    /// <param name="stroke">The stroke's packed bytes.</param>
    /// <param name="width">The stroke width in DIPs.</param>
    /// <param name="segments">The segments.</param>
    /// <param name="fill">The fill's packed bytes, or null.</param>
    /// <returns>The style.</returns>
    private static Style Path(uint stroke, float width = 2, int segments = 3, uint? fill = null)
    {
        return new Style(true, stroke, width, fill, segments);
    }

    /// <summary>Lists a plan's runs as plain tuples.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>Each run's kind, start and count.</returns>
    private static (Kind Kind, int Start, int Count)[] Runs(MapShapeBatchPlan plan)
    {
        return plan.Runs.Select(run => (run.Kind, run.Start, run.Count)).ToArray();
    }

    /// <summary>Lists the shapes in the order drawing the runs in order paints them.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The shape indices.</returns>
    private static int[] PaintOrder(MapShapeBatchPlan plan)
    {
        return plan.Runs.SelectMany(run => Enumerable.Range(run.Start, run.Count)).ToArray();
    }
}
