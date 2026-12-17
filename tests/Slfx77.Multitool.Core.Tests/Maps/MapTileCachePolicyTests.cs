// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Pins the tile cache's byte cap, constant while zooming, and when a view drops its margin or goes coarser, the same
///     at every pan position.
/// </summary>
/// <remarks>
///     Expected values are worked by hand with 512-pixel tiles of 1 MiB. At 2x shrink a tile covers 256 device pixels and
///     a
///     viewport of L tiles overlaps at most ceil(L) + 1: 1920 x 1080 needs 9 x 6 = 54 visible and 11 x 8 = 88 with the
///     margin, so 1.5 x 88 = 132 MiB; 3840 x 2160 needs 16 x 10 and 18 x 12 = 216, 324 MiB clamped to 256; 640 x 480
///     needs 6 x 5 = 30 with the margin, 45 MiB; 200 x 200 needs 4 x 4 = 16, 24 MiB raised to 32. Four near misses are
///     asserted to differ: design v2's per-level cap (1.5 x the tiles the selected level needs at its own shrink, 63 MiB
///     after a zoom-out to 1x), which evicts the stand-ins of that zoom-out; the world-viewer plan's cap (max(256
///     tiles, 3 x visible-plus-margin) clamped to 384 MiB), 264 MiB at 1080p; the draft's choice from the viewport's own
///     tile count, which switches levels while panning at 5120 x 2880; and the draft's cap sum, which overflowed for an
///     extreme maximum. The pan sweep's counts were cross-checked with an independent model of the range rule.
/// </remarks>
public sealed class MapTileCachePolicyTests
{
    /// <summary>One mebibyte, a 512 x 512 RGBA tile.</summary>
    private const long Mebibyte = 1L << 20;

    /// <summary>The index of the finest level, 1 pixel a unit in 512-unit tiles, 32 across.</summary>
    private const int Finest = 0;

    /// <summary>The index of the 64 pixels a voxel level, 0.5 pixels a unit in 1,024-unit tiles, 16 across.</summary>
    private const int Level64 = 1;

    /// <summary>The most tiles a view plans for one layer in a frame, the streamer's default.</summary>
    private const int MaximumPlannedTiles = 4096;

    /// <summary>The 128 x 128 Arena ladder: six levels of 512-pixel tiles, then one 256- and one 128-pixel tile.</summary>
    private static readonly MapTileLevel[] Ladder =
    [
        Level(512, 512), Level(1024, 512), Level(2048, 512), Level(4096, 512), Level(8192, 512),
        Level(16_384, 512), Level(16_384, 256), Level(16_384, 128)
    ];

    /// <summary>The pan sweep's sub-tile offsets on each axis, in tiles: 16 positions in all.</summary>
    private static readonly double[] PanOffsets = [1 / 16d, 5 / 16d, 9 / 16d, 13 / 16d];

    /// <summary>The visible tile counts the viewport's own range takes over the pan sweep at 5120 x 2880.</summary>
    private static readonly long[] SweepCounts = [240, 252, 260, 273];

    /// <summary>The cap depends on the viewport and the largest tile only, so it is the same at every zoom.</summary>
    /// <param name="width">The viewport width in device pixels.</param>
    /// <param name="height">The viewport height in device pixels.</param>
    /// <param name="mebibytes">The expected cap in MiB.</param>
    [Theory]
    [InlineData(1920, 1080, 132L)]
    [InlineData(3840, 2160, 256L)]
    [InlineData(640, 480, 45L)]
    [InlineData(200, 200, 32L)]
    public void TheCapFollowsTheViewportNotTheZoom(int width, int height, long mebibytes)
    {
        Assert.Equal(mebibytes * Mebibyte, MapTileCachePolicy.GetCapBytes(width, height, Ladder));
        foreach (var level in Ladder)
        {
            Assert.True(MapTileCachePolicy.GetCapBytes(width, height, [level]) <= mebibytes * Mebibyte);
        }

        Assert.Equal(mebibytes * Mebibyte, MapTileCachePolicy.GetCapBytes(width, height, [Ladder[0]]));
    }

    /// <summary>The worst-case tile counts behind the caps, and the 4K cap's clamp from 324 MiB.</summary>
    [Fact]
    public void TheCapCountsTheWorstAlignmentWithTheMargin()
    {
        Assert.Equal(9, MapTileCachePolicy.GetMaximumTilesAcross(1920, 512, 0));
        Assert.Equal(6, MapTileCachePolicy.GetMaximumTilesAcross(1080, 512, 0));
        Assert.Equal(11, MapTileCachePolicy.GetMaximumTilesAcross(1920, 512, 1));
        Assert.Equal(8, MapTileCachePolicy.GetMaximumTilesAcross(1080, 512, 1));
        Assert.Equal(88 * Mebibyte, MapTileCachePolicy.GetPlannedBytes(1920, 1080, 512, 512));
        Assert.Equal(216 * Mebibyte, MapTileCachePolicy.GetPlannedBytes(3840, 2160, 512, 512));
        Assert.Equal(324 * Mebibyte, MapTileCachePolicy.GetPlannedBytes(3840, 2160, 512, 512) * 3 / 2);
        Assert.Equal(MapTileCachePolicy.MaximumCapBytes, MapTileCachePolicy.GetCapBytes(3840, 2160, Ladder));
        Assert.Equal(16 * Mebibyte, MapTileCachePolicy.GetPlannedBytes(200, 200, 512, 512));
    }

    /// <summary>
    ///     A zoom-out at 1080p keeps the previous level's 54 on-screen tiles as stand-ins beside the new level's 20
    ///     visible ones (5 x 4 at 1x): 74 MiB and the 1 MiB pin fit the 132 MiB cap with nothing evicted. Near miss:
    ///     design v2's per-level cap at 1x, 1.5 x (7 x 6) = 63 MiB, cannot hold them and evicts stand-ins.
    /// </summary>
    [Fact]
    public void AZoomOutKeepsItsStandInsWithinTheCap()
    {
        var cap = MapTileCachePolicy.GetCapBytes(1920, 1080, Ladder);
        var standIns = MapTileCachePolicy.GetMaximumTilesAcross(1920, 512, 0) *
                       MapTileCachePolicy.GetMaximumTilesAcross(1080, 512, 0);
        var newTiles = OneToOneTilesAcross(1920) * OneToOneTilesAcross(1080);
        Assert.Equal(54, standIns);
        Assert.Equal(20, newTiles);
        Assert.True((standIns + newTiles + 1) * Mebibyte <= cap);
        var versionTwo = (OneToOneTilesAcross(1920) + 2) * (OneToOneTilesAcross(1080) + 2) * Mebibyte * 3 / 2;
        Assert.Equal(63 * Mebibyte, versionTwo);
        Assert.True((standIns + newTiles) * Mebibyte > versionTwo);
        Assert.NotEqual(versionTwo, cap);
    }

    /// <summary>Near miss: the plan's max(256 tiles, 3 x 88) clamped to 384 MiB gives 264 MiB at 1080p, not 132.</summary>
    [Fact]
    public void ThePlansTileCountCapDiffers()
    {
        var withMargin = MapTileCachePolicy.GetMaximumTilesAcross(1920, 512, 1) *
                         MapTileCachePolicy.GetMaximumTilesAcross(1080, 512, 1);
        var plan = Math.Min(Math.Max(256, 3 * withMargin) * Mebibyte, 384 * Mebibyte);
        Assert.Equal(264 * Mebibyte, plan);
        Assert.NotEqual(plan, MapTileCachePolicy.GetCapBytes(1920, 1080, Ladder));
    }

    /// <summary>
    ///     At 4480 x 2520 and 2x shrink, 209 visible tiles fit the 256 MiB cap but 273 with the margin do not: the margin is
    ///     dropped. The counts come from the planner over a worst-aligned area of the finest level.
    /// </summary>
    [Fact]
    public void TheMarginDropsWhenVisiblePlusMarginExceedTheBudget()
    {
        var area = new MapRectangle(5504, 5580.8, 8960, 5040);
        var visible = MapTileStreamPlanner.CountTiles(Ladder[0], area, 0) * Mebibyte;
        var all = MapTileStreamPlanner.CountTiles(Ladder[0], area, 1) * Mebibyte;
        var cap = MapTileCachePolicy.GetCapBytes(4480, 2520, Ladder);
        Assert.Equal(209 * Mebibyte, visible);
        Assert.Equal(273 * Mebibyte, all);
        Assert.Equal(MapTileCachePolicy.MaximumCapBytes, cap);
        Assert.False(MapTileCachePolicy.FitsWithMargin(visible, all - visible, cap));
        Assert.True(MapTileCachePolicy.FitsVisible(visible, cap));
        Assert.True(MapTileCachePolicy.FitsWithMargin(visible, 0, cap));
    }

    /// <summary>
    ///     At 7680 x 4320 and 2x shrink the visible tiles alone (31 x 18 = 558 MiB) exceed the 256 MiB cap, so the next
    ///     coarser level is drawn, at 1x: 16 x 10 = 160 visible and 18 x 12 = 216 with the margin, which fit.
    /// </summary>
    [Fact]
    public void TheNextCoarserLevelWhenTheVisibleTilesAloneExceedTheBudget()
    {
        var cap = MapTileCachePolicy.GetCapBytes(7680, 4320, Ladder);
        var visible = MapTileCachePolicy.GetMaximumTilesAcross(7680, 512, 0) *
                      MapTileCachePolicy.GetMaximumTilesAcross(4320, 512, 0) * Mebibyte;
        Assert.Equal(MapTileCachePolicy.MaximumCapBytes, cap);
        Assert.Equal(558 * Mebibyte, visible);
        Assert.False(MapTileCachePolicy.FitsVisible(visible, cap));
        var coarserVisible = OneToOneTilesAcross(7680) * OneToOneTilesAcross(4320) * Mebibyte;
        var coarserAll = (OneToOneTilesAcross(7680) + 2) * (OneToOneTilesAcross(4320) + 2) * Mebibyte;
        Assert.Equal(160 * Mebibyte, coarserVisible);
        Assert.Equal(216 * Mebibyte, coarserAll);
        Assert.True(MapTileCachePolicy.FitsWithMargin(coarserVisible, coarserAll - coarserVisible, cap));
    }

    /// <summary>
    ///     The worst-alignment count is the design's figure wherever the area lies: 54 visible and 88 with the margin for
    ///     1920 x 1080 at 2x shrink and 160 and 216 for 3840 x 2160, over a tile-aligned area as over a worst-aligned one,
    ///     though the aligned area's own range holds only 40 and 70 at 1080p. The ring never adds tiles the level lacks
    ///     (the pinned level stays one tile, the 2 x 2 level four), and an extent a rounding error above 8 tiles counts as
    ///     8 tiles, 9 x 2 = 18 over a one-tile height. Near miss: without the range rule's tolerance that extent counts 10
    ///     columns, 20 tiles.
    /// </summary>
    [Fact]
    public void TheWorstAlignmentCountKeepsTheDesignFiguresAtEveryPosition()
    {
        var fullHdAligned = new MapRectangle(2048, 2048, 3840, 2160);
        var fullHdWorst = new MapRectangle(5504, 5580.8, 3840, 2160);
        var ultraHdAligned = new MapRectangle(2048, 2048, 7680, 4320);
        Assert.Equal(54, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], fullHdAligned, 0));
        Assert.Equal(88, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], fullHdAligned, 1));
        Assert.Equal(54, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], fullHdWorst, 0));
        Assert.Equal(88, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], fullHdWorst, 1));
        Assert.Equal(160, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], ultraHdAligned, 0));
        Assert.Equal(216, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], ultraHdAligned, 1));
        Assert.Equal(54, MapTileStreamPlanner.CountTiles(Ladder[Finest], fullHdWorst, 0));
        Assert.Equal(88, MapTileStreamPlanner.CountTiles(Ladder[Finest], fullHdWorst, 1));
        Assert.Equal(40, MapTileStreamPlanner.CountTiles(Ladder[Finest], fullHdAligned, 0));
        Assert.Equal(70, MapTileStreamPlanner.CountTiles(Ladder[Finest], fullHdAligned, 1));
        Assert.Equal(1, MapTileCachePolicy.GetMaximumTileCount(Ladder[5], fullHdAligned, 1));
        Assert.Equal(4, MapTileCachePolicy.GetMaximumTileCount(Ladder[4], fullHdAligned, 1));

        var hairWide = new MapRectangle(2048, 2048, 4096 * (1 + 1e-13), 512);
        var exact = new MapRectangle(2048, 2048, 4096, 512);
        Assert.Equal(18, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], hairWide, 0));
        Assert.Equal(18, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], exact, 0));
        Assert.Equal(20, ((long)Math.Ceiling(hairWide.Width / 512) + 1) * 2);
    }

    /// <summary>
    ///     At 5120 x 2880 and 1.99x shrink of the finest level the viewport's own range holds 240, 252, 260 or 273 visible
    ///     tiles of 1 MiB at 16 sub-tile offsets, around a 255 MiB budget (the 256 MiB cap less the pin). Counted at the
    ///     worst alignment it needs 21 x 13 = 273 at every offset, so every offset draws the 64 level with its margin
    ///     (11 x 7 = 77 visible, 13 x 9 = 117 with the ring). Near miss: deciding from the viewport's own count keeps the
    ///     finest level without its margin at 240 and 252 and goes coarser at 260 and 273, so the level switches while the
    ///     view pans.
    /// </summary>
    [Fact]
    public void TheChoiceIsTheSameAtEveryPanOffset()
    {
        var budget = MapTileCachePolicy.GetCapBytes(5120, 2880, Ladder) - Mebibyte;
        Assert.Equal(255 * Mebibyte, budget);
        var expected = new MapTileCachePolicy.LevelChoice(Level64, 1, true);
        var counts = new HashSet<long>();
        var nearMiss = new HashSet<MapTileCachePolicy.LevelChoice>();
        foreach (var offsetX in PanOffsets)
        {
            foreach (var offsetY in PanOffsets)
            {
                var area = new MapRectangle(2560 + 512 * offsetX, 2560 + 512 * offsetY, 5120 * 1.99, 2880 * 1.99);
                counts.Add(MapTileStreamPlanner.CountTiles(Ladder[Finest], area, 0));
                Assert.Equal(273, MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], area, 0));
                Assert.Equal(expected,
                    MapTileCachePolicy.ChooseLevel(Ladder, Finest, area, 1, budget, MaximumPlannedTiles));
                nearMiss.Add(ViewportCountChoice(area, budget));
            }
        }

        Assert.Equal(SweepCounts, counts.Order());
        Assert.Equal(2, nearMiss.Count);
        Assert.Contains(new MapTileCachePolicy.LevelChoice(Finest, 0, true), nearMiss);
        Assert.Contains(expected, nearMiss);
    }

    /// <summary>
    ///     The choice keeps the design's rows: 1920 x 1080 and 3840 x 2160 at 2x shrink keep the margin (88 and 216 tiles
    ///     of 1 MiB fit 131 and 255 MiB), 4480 x 2520 drops it (209 fit, 273 do not), and 7680 x 4320 draws the next coarser
    ///     level (558 visible do not fit; that level's 160 and its ring do).
    /// </summary>
    /// <param name="width">The viewport width in device pixels.</param>
    /// <param name="height">The viewport height in device pixels.</param>
    /// <param name="level">The expected level.</param>
    /// <param name="margin">The expected margin.</param>
    [Theory]
    [InlineData(1920, 1080, Finest, 1)]
    [InlineData(3840, 2160, Finest, 1)]
    [InlineData(4480, 2520, Finest, 0)]
    [InlineData(7680, 4320, Level64, 1)]
    public void TheChoiceKeepsTheDesignRows(int width, int height, int level, int margin)
    {
        var budget = MapTileCachePolicy.GetCapBytes(width, height, Ladder) - Mebibyte;
        var area = new MapRectangle(2048, 2048, 2.0 * width, 2.0 * height);
        Assert.Equal(new MapTileCachePolicy.LevelChoice(level, margin, true),
            MapTileCachePolicy.ChooseLevel(Ladder, Finest, area, 1, budget, MaximumPlannedTiles));
    }

    /// <summary>
    ///     When no level fits, the coarsest is drawn without a margin, its tiles planned only within the tile bound: one
    ///     level over 7680 x 4320 at 2x shrink needs 558 tiles of 1 MiB. The tile bound alone also moves to a coarser level.
    /// </summary>
    [Fact]
    public void WithoutAFittingLevelTheCoarsestIsDrawnWithoutAMargin()
    {
        var area = new MapRectangle(2048, 2048, 15_360, 8640);
        MapTileLevel[] single = [Ladder[Finest]];
        Assert.Equal(new MapTileCachePolicy.LevelChoice(0, 0, true),
            MapTileCachePolicy.ChooseLevel(single, 0, area, 1, 255 * Mebibyte, MaximumPlannedTiles));
        Assert.Equal(new MapTileCachePolicy.LevelChoice(0, 0, false),
            MapTileCachePolicy.ChooseLevel(single, 0, area, 1, 255 * Mebibyte, 500));
        Assert.Equal(new MapTileCachePolicy.LevelChoice(Level64, 1, true),
            MapTileCachePolicy.ChooseLevel(Ladder, Finest, area, 1, long.MaxValue, 500));
    }

    /// <summary>
    ///     The cap saturates instead of overflowing: a 750,000,000-pixel square viewport plans 9.0e18 bytes of 512-pixel
    ///     tiles, below <see cref="long.MaxValue" />, and one and a half times that is above it. Near miss: the draft's sum,
    ///     planned + (planned + 1) / 2, does not fit a long, so it wrapped negative and the clamp returned the minimum.
    /// </summary>
    [Fact]
    public void TheCapSaturatesInsteadOfOverflowing()
    {
        var planned = MapTileCachePolicy.GetPlannedBytes(750_000_000, 750_000_000, 512, 512);
        Assert.Equal(9_000_021_504_012_845_056, planned);
        Assert.True(planned > long.MaxValue - (planned + 1) / 2);
        Assert.Equal(long.MaxValue,
            MapTileCachePolicy.GetCapBytes(750_000_000, 750_000_000, [Ladder[Finest]], 1, long.MaxValue));
    }

    /// <summary>Arguments out of range are refused.</summary>
    [Fact]
    public void ArgumentsOutOfRangeAreRefused()
    {
        var area = new MapRectangle(2048, 2048, 3840, 2160);
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileCachePolicy.GetCapBytes(0, 1080, Ladder));
        Assert.Throws<ArgumentException>(() => MapTileCachePolicy.GetCapBytes(1920, 1080, []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapTileCachePolicy.GetCapBytes(1920, 1080, Ladder, 64 * Mebibyte, 32 * Mebibyte));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileCachePolicy.GetMaximumTilesAcross(1920, 512, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileCachePolicy.FitsVisible(-1, 0));
        Assert.Equal(48 * Mebibyte, MapTileCachePolicy.GetCapBytes(200, 200, Ladder, 48 * Mebibyte, 64 * Mebibyte));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], default, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapTileCachePolicy.GetMaximumTileCount(Ladder[Finest], area, -1));
        Assert.Throws<ArgumentException>(() => MapTileCachePolicy.ChooseLevel([], 0, area, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapTileCachePolicy.ChooseLevel(Ladder, Ladder.Length, area, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileCachePolicy.ChooseLevel(Ladder, 0, area, -1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileCachePolicy.ChooseLevel(Ladder, 0, area, 1, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileCachePolicy.ChooseLevel(Ladder, 0, area, 1, 0, 0));
    }

    /// <summary>
    ///     The near miss of the pan sweep: the draft's choice from the viewport's own tile count, which drops the margin
    ///     and then goes coarser while that count exceeds the budget.
    /// </summary>
    /// <param name="area">The visible area of the finest level.</param>
    /// <param name="budget">The budget in bytes.</param>
    /// <returns>The level, the margin and whether tiles are planned.</returns>
    private static MapTileCachePolicy.LevelChoice ViewportCountChoice(MapRectangle area, long budget)
    {
        var level = Finest;
        while (true)
        {
            var tileBytes = (long)Ladder[level].PixelWidth * Ladder[level].PixelHeight * 4;
            var visible = MapTileStreamPlanner.CountTiles(Ladder[level], area, 0) * tileBytes;
            var all = MapTileStreamPlanner.CountTiles(Ladder[level], area, 1) * tileBytes;
            if (MapTileCachePolicy.FitsWithMargin(visible, all - visible, budget))
            {
                return new MapTileCachePolicy.LevelChoice(level, 1, true);
            }

            if (MapTileCachePolicy.FitsVisible(visible, budget))
            {
                return new MapTileCachePolicy.LevelChoice(level, 0, true);
            }

            level = MapTileStreamPlanner.FindCoarserLevel(Ladder, level) ??
                    throw new InvalidOperationException("The ladder has no coarser level.");
        }
    }

    /// <summary>
    ///     The most 512-pixel tiles a viewport needs along one axis at 1x shrink: the 2x count of half the viewport,
    ///     ceil(pixels / 512) + 1, without the margin.
    /// </summary>
    /// <param name="pixels">The viewport extent in device pixels.</param>
    /// <returns>The tile count.</returns>
    private static long OneToOneTilesAcross(int pixels)
    {
        return MapTileCachePolicy.GetMaximumTilesAcross(pixels / 2, 512, 0);
    }

    /// <summary>Creates a ladder level of square tiles from map (0, 0) over a 16,384-unit level.</summary>
    /// <param name="tileUnits">The tile edge in map units.</param>
    /// <param name="tilePixels">The tile edge in pixels.</param>
    /// <returns>The level.</returns>
    private static MapTileLevel Level(double tileUnits, int tilePixels)
    {
        var count = (int)(16_384 / tileUnits);
        return new MapTileLevel(default, tileUnits, tileUnits, tilePixels, tilePixels, 0, 0, count, count);
    }
}
