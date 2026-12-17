// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Pins what a map view streams for a tiled layer: the visible tiles and the margin ring, their order, the level at
///     device density, the pinned level and where a missing tile's stand-in comes from.
/// </summary>
/// <remarks>
///     <para>
///         The ladder is the design's 128 x 128 Arena level (16,384 x 16,384 native units, the map unit here): 128, 64,
///         32,
///         16, 8 and 4 pixels a voxel in 512-pixel tiles (32, 16, 8, 4, 2 and 1 across), then 2 and 1 pixels a voxel as
///         one 256- and one 128-pixel tile. Its source selects the 128 level at a device density of 1 and above, else the
///         coarsest covering level from the 64 level down (the design's rule).
///     </para>
///     <para>
///         Expected counts are worked by hand. A viewport of L tiles overlaps at most ceil(L) + 1 of them, when neither
///         edge lies on a tile edge; the areas below put the left edge 0.75 of a tile and the top edge 0.9 of a tile into
///         a
///         tile, which reaches that worst case on both axes. At 2x shrink a 512-pixel tile covers 256 device pixels:
///         1920 / 256 = 7.5 tiles (9 overlapped), 1080 / 256 = 4.22 (6), so 54 visible and 11 x 8 = 88 with the margin;
///         3840 x 2160 gives 16 x 10 = 160 and 18 x 12 = 216. At 1x, 1920 / 512 = 3.75 (5) and 1080 / 512 = 2.11 (4): 20
///         visible and 7 x 6 = 42 with the margin. Each rule a plausible alternative would replace has a near miss
///         asserted to differ: corner-first order, a two-tile margin, and design v2's stand-in rule (coarser levels
///         first, down to the pinned level).
///     </para>
/// </remarks>
public sealed class MapTileStreamPlannerTests
{
    /// <summary>The ladder's level size in map units.</summary>
    private const double LevelUnits = 16_384;

    /// <summary>The index of the 128 pixels a voxel level, 1 pixel a unit.</summary>
    private const int Finest = 0;

    /// <summary>The index of the 64 pixels a voxel level, 0.5 pixels a unit, 1,024-unit tiles.</summary>
    private const int Level64 = 1;

    /// <summary>The index of the 32 pixels a voxel level, 0.25 pixels a unit, 2,048-unit tiles.</summary>
    private const int Level32 = 2;

    /// <summary>The index of the 4 pixels a voxel level: one 512-pixel tile, 1 MiB.</summary>
    private const int Pinned = 5;

    /// <summary>The pinned level's one tile.</summary>
    private static readonly MapTileKey PinKey = new(Pinned, 0, 0);

    /// <summary>The visible columns of the corner area.</summary>
    private static readonly int[] CornerColumns = [0, 1];

    /// <summary>The 128 x 128 Arena ladder, finest first.</summary>
    private static readonly MapTileLevel[] Ladder =
    [
        Level(512, 512), Level(1024, 512), Level(2048, 512), Level(4096, 512), Level(8192, 512),
        Level(16_384, 512), Level(16_384, 256), Level(16_384, 128)
    ];

    /// <summary>1920 x 1080 device pixels at 1x shrink of the finest level (1 unit a pixel), worst alignment.</summary>
    private static readonly MapRectangle FullHdAtOne = new(5504, 5580.8, 1920, 1080);

    /// <summary>1920 x 1080 device pixels at 2x shrink of the finest level (2 units a pixel), worst alignment.</summary>
    private static readonly MapRectangle FullHdAtTwo = new(5504, 5580.8, 3840, 2160);

    /// <summary>3840 x 2160 device pixels at 2x shrink of the finest level, worst alignment.</summary>
    private static readonly MapRectangle UltraHdAtTwo = new(5504, 5580.8, 7680, 4320);

    /// <summary>
    ///     1920 x 1080 device pixels at 2x shrink of the 64 level (4 units a pixel), worst alignment: its left edge 0.75
    ///     and its top edge 0.9 of a 1,024-unit tile into one.
    /// </summary>
    private static readonly MapRectangle FullHdOverLevel64 = new(4864, 5017.6, 7680, 4320);

    /// <summary>The visible range and the ring with the margin, at 1x and 2x shrink and at 4K.</summary>
    [Fact]
    public void VisibleTilesAndMarginRingCountTheWorstAlignment()
    {
        Assert.Equal(20, MapTileStreamPlanner.CountTiles(Ladder[Finest], FullHdAtOne, 0));
        Assert.Equal(42, MapTileStreamPlanner.CountTiles(Ladder[Finest], FullHdAtOne, 1));
        Assert.Equal(54, MapTileStreamPlanner.CountTiles(Ladder[Finest], FullHdAtTwo, 0));
        Assert.Equal(88, MapTileStreamPlanner.CountTiles(Ladder[Finest], FullHdAtTwo, 1));
        Assert.Equal(160, MapTileStreamPlanner.CountTiles(Ladder[Finest], UltraHdAtTwo, 0));
        Assert.Equal(216, MapTileStreamPlanner.CountTiles(Ladder[Finest], UltraHdAtTwo, 1));
        Assert.True(MapTileStreamPlanner.TryGetTileRange(Ladder[Finest], FullHdAtTwo, 0, out var first, out var last));
        Assert.Equal(new MapGridCell(10, 10), first);
        Assert.Equal(new MapGridCell(18, 15), last);
        Assert.True(MapTileStreamPlanner.TryGetTileRange(Ladder[Finest], FullHdAtTwo, 1, out first, out last));
        Assert.Equal(new MapGridCell(9, 9), first);
        Assert.Equal(new MapGridCell(19, 16), last);
    }

    /// <summary>Near miss: a two-tile margin requests 13 x 10 = 130 tiles at 1080p, not the 88 the count rows pin.</summary>
    [Fact]
    public void ATwoTileMarginFailsTheCountRows()
    {
        Assert.Equal(130, MapTileStreamPlanner.CountTiles(Ladder[Finest], FullHdAtTwo, 2));
        Assert.NotEqual(88, MapTileStreamPlanner.CountTiles(Ladder[Finest], FullHdAtTwo, 2));
    }

    /// <summary>
    ///     A tile is visible only when its interior overlaps the area's: an area whose edges lie on tile edges overlaps
    ///     exactly the tiles inside, not the neighbors it touches.
    /// </summary>
    [Fact]
    public void TilesThatOnlyTouchAnEdgeAreNotVisible()
    {
        var aligned = new MapRectangle(1024, 2048, 1024, 512);
        Assert.True(MapTileStreamPlanner.TryGetTileRange(Ladder[Finest], aligned, 0, out var first, out var last));
        Assert.Equal(new MapGridCell(2, 4), first);
        Assert.Equal(new MapGridCell(3, 4), last);
        Assert.True(Ladder[Finest].TryGetTileRange(aligned, out var touchingFirst, out var touchingLast));
        Assert.NotEqual((first, last), (touchingFirst, touchingLast));
    }

    /// <summary>
    ///     The ring follows the visible tiles: the list holds the 54 visible tiles first and the 34 ring tiles after them,
    ///     every ring tile outside the visible range and adjacent to it.
    /// </summary>
    [Fact]
    public void TheMarginRingFollowsTheVisibleTiles()
    {
        var tiles = new List<MapTileKey>();
        var visible = MapTileStreamPlanner.AddTiles(Finest, Ladder[Finest], FullHdAtTwo, 1, tiles);
        Assert.Equal(54, visible);
        Assert.Equal(88, tiles.Count);
        Assert.Equal(88, tiles.Distinct().Count());
        Assert.All(tiles.Take(visible),
            key => Assert.True(key.Column is >= 10 and <= 18 && key.Row is >= 10 and <= 15));
        Assert.All(tiles.Skip(visible), key =>
        {
            Assert.False(key.Column is >= 10 and <= 18 && key.Row is >= 10 and <= 15);
            Assert.True(key.Column is >= 9 and <= 19 && key.Row is >= 9 and <= 16);
        });
        Assert.All(tiles, key => Assert.Equal(Finest, key.Level));
    }

    /// <summary>
    ///     Tiles come nearest the area's center first, ties by row then column, the visible ones before the ring. Near
    ///     miss: the corner-first (row-major) order starts at the top-left tile, far from the center.
    /// </summary>
    [Fact]
    public void TilesComeNearestTheCenterFirst()
    {
        var tiles = new List<MapTileKey>();
        var visible = MapTileStreamPlanner.AddTiles(Finest, Ladder[Finest], FullHdAtTwo, 1, tiles);
        var center = FullHdAtTwo.Center;
        var distances = tiles.Select(key => Distance(key, center)).ToArray();
        for (var index = 1; index < visible; index++)
        {
            Assert.True(distances[index - 1] <= distances[index], $"Visible tile {index} is nearer than {index - 1}.");
        }

        for (var index = visible + 1; index < tiles.Count; index++)
        {
            Assert.True(distances[index - 1] <= distances[index], $"Ring tile {index} is nearer than {index - 1}.");
        }

        // The center (7424, 6660.8) lies in tile (14, 13), whose center (7424, 6912) is 251.2 units away.
        Assert.Equal(new MapTileKey(Finest, 14, 13), tiles[0]);
        var cornerFirst = tiles.Take(visible).OrderBy(static key => key.Row).ThenBy(static key => key.Column).ToArray();
        Assert.Equal(new MapTileKey(Finest, 10, 10), cornerFirst[0]);
        Assert.NotEqual(cornerFirst, tiles.Take(visible).ToArray());
    }

    /// <summary>Equally distant tiles are ordered by row, then by column.</summary>
    [Fact]
    public void EquallyDistantTilesOrderByRowThenColumn()
    {
        // A 2 x 2 tile area centered on the shared corner of tiles (4, 4) to (5, 5): all four are equally distant.
        var tiles = new List<MapTileKey>();
        MapTileStreamPlanner.AddTiles(Finest, Ladder[Finest], new MapRectangle(2048, 2048, 1024, 1024), 0, tiles);
        Assert.Equal(
            new[]
            {
                new MapTileKey(Finest, 4, 4), new MapTileKey(Finest, 5, 4), new MapTileKey(Finest, 4, 5),
                new MapTileKey(Finest, 5, 5)
            }, tiles);
    }

    /// <summary>No tile outside the level's range is planned, even with the margin at a corner of the level.</summary>
    [Fact]
    public void NoTileOutsideTheLevelIsPlanned()
    {
        var tiles = new List<MapTileKey>();
        // Columns -1 to 1 and rows -1 to 1 overlap the area; the level starts at 0, so 2 x 2 are visible, 3 x 3 with the ring.
        var corner = new MapRectangle(-300, -200, 1000, 900);
        var visible = MapTileStreamPlanner.AddTiles(Finest, Ladder[Finest], corner, 1, tiles);
        Assert.Equal(CornerColumns, tiles.Take(visible).Select(static key => key.Column).Distinct().Order());
        Assert.All(tiles, key => Assert.True(Ladder[Finest].Contains(key.Column, key.Row)));
        Assert.Equal(4, visible);
        Assert.Equal(9, tiles.Count);
        Assert.Equal(0, MapTileStreamPlanner.CountTiles(Ladder[Finest], new MapRectangle(-5000, -5000, 100, 100), 1));
    }

    /// <summary>The level comes from the source at the view scale times the device pixels per DIP.</summary>
    [Fact]
    public void TheLevelIsTheSourcesChoiceAtDeviceDensity()
    {
        var source = new LadderSource();
        Assert.Equal(Level32, MapTileStreamPlanner.SelectLevel(source, .125, 2));
        Assert.Equal(.25, source.LastDensity);
        Assert.Equal(Level64, MapTileStreamPlanner.SelectLevel(source, .2, 1.5));
        Assert.Equal(.3, source.LastDensity, 12);
        Assert.Equal(Finest, MapTileStreamPlanner.SelectLevel(source, .5, 2));
        Assert.Equal(Level64, MapTileStreamPlanner.SelectLevel(source, .5, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileStreamPlanner.SelectLevel(source, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapTileStreamPlanner.SelectLevel(source, 1, double.NaN));
        Assert.Throws<InvalidOperationException>(() =>
            MapTileStreamPlanner.SelectLevel(new LadderSource { Answer = Ladder.Length }, 1, 1));
    }

    /// <summary>The pinned level of the 128 x 128 Arena ladder is 4 pixels a voxel: its one 512-pixel tile is 1 MiB.</summary>
    [Fact]
    public void ThePinnedLevelIsTheFinestSingleTileLevelOfAtMostOneMebibyte()
    {
        Assert.Equal(Pinned, MapTileStreamPlanner.FindPinnedLevel(Ladder));
        Assert.Equal(1L << 20, (long)Ladder[Pinned].PixelWidth * Ladder[Pinned].PixelHeight * 4);
        Assert.Null(MapTileStreamPlanner.FindPinnedLevel([Ladder[Finest], Level(16_384, 1024)]));
        Assert.Equal(2, MapTileStreamPlanner.FindPinnedLevel([Ladder[Finest], Ladder[7], Ladder[6]]));
    }

    /// <summary>Ranks count finest first: the next coarser level and the distance between levels.</summary>
    [Fact]
    public void LevelsAreRankedByDensity()
    {
        MapTileLevel[] shuffled = [Ladder[3], Ladder[0], Ladder[5], Ladder[1]];
        Assert.Equal(0, MapTileStreamPlanner.FindCoarserLevel(shuffled, 3));
        Assert.Equal(3, MapTileStreamPlanner.FindCoarserLevel(shuffled, 1));
        Assert.Null(MapTileStreamPlanner.FindCoarserLevel(shuffled, 2));
        Assert.Equal(3, MapTileStreamPlanner.GetLevelDistance(shuffled, 1, 2));
        Assert.Equal(-2, MapTileStreamPlanner.GetLevelDistance(shuffled, 0, 1));
    }

    /// <summary>
    ///     The zoom-out switch: a 1920 x 1080 view at 2x shrink of the 64 level with every visible tile cached zooms out
    ///     one step; the 32 level is selected at 1x, and every missing tile's stand-in is the 64 level, which covers the
    ///     visible part of it. Near miss: design v2's rule (coarser levels first, down to the pinned level) finds only the
    ///     pinned level for every one of those tiles.
    /// </summary>
    [Fact]
    public void AZoomOutDrawsTheFinerLevelsCachedTilesAsStandIns()
    {
        var source = new LadderSource();
        Assert.Equal(Level64, MapTileStreamPlanner.SelectLevel(source, .25 * (1 + 1e-6), 1));
        var visible = new List<MapTileKey>();
        Assert.Equal(54, MapTileStreamPlanner.AddTiles(Level64, Ladder[Level64], FullHdOverLevel64, 0, visible));
        var cached = visible.Append(PinKey).ToHashSet();

        Assert.Equal(Level32, MapTileStreamPlanner.SelectLevel(source, .25, 1));
        var missing = new List<MapTileKey>();
        var count = MapTileStreamPlanner.AddTiles(Level32, Ladder[Level32], FullHdOverLevel64, 0, missing);
        Assert.Equal(15, count);
        foreach (var key in missing)
        {
            var area = Clip(Ladder[Level32].GetTileBounds(key.Column, key.Row), FullHdOverLevel64);
            Assert.Equal(Level64, MapTileStreamPlanner.FindStandIn(Ladder, Level32, area, true, cached.Contains));
            Assert.Equal(Pinned, VersionTwoStandIn(Level32, area, cached.Contains));
        }
    }

    /// <summary>
    ///     After a zoom-in the coarser of two equally distant covering levels is preferred, after a zoom-out the finer,
    ///     and before any level change the coarser.
    /// </summary>
    [Fact]
    public void TheDirectionOfTheLastLevelChangeIsSearchedFirst()
    {
        var area = Ladder[Level64].GetTileBounds(5, 5);
        var cached = new HashSet<MapTileKey>
        {
            new(Level32, 2, 2), new(Finest, 10, 10), new(Finest, 11, 10), new(Finest, 10, 11), new(Finest, 11, 11)
        };
        Assert.Equal(Level32, MapTileStreamPlanner.FindStandIn(Ladder, Level64, area, false, cached.Contains));
        Assert.Equal(Finest, MapTileStreamPlanner.FindStandIn(Ladder, Level64, area, true, cached.Contains));
        cached.Remove(new MapTileKey(Finest, 11, 11));
        Assert.Equal(Level32, MapTileStreamPlanner.FindStandIn(Ladder, Level64, area, true, cached.Contains));
    }

    /// <summary>With nothing cached but the pin, the stand-in is the pinned level; with nothing cached at all, there is none.</summary>
    [Fact]
    public void ThePinnedLevelIsTheStandInOfLastResort()
    {
        var area = Ladder[Level64].GetTileBounds(5, 5);
        var pinOnly = new HashSet<MapTileKey> { PinKey };
        Assert.Equal(Pinned, MapTileStreamPlanner.FindStandIn(Ladder, Level64, area, false, pinOnly.Contains));
        Assert.Equal(Pinned, MapTileStreamPlanner.FindStandIn(Ladder, Level64, area, true, pinOnly.Contains));
        Assert.Null(MapTileStreamPlanner.FindStandIn(Ladder, Level64, area, true, static _ => false));
        Assert.Null(MapTileStreamPlanner.FindStandIn(Ladder, Pinned, area, true, pinOnly.Contains));
    }

    /// <summary>Design v2's stand-in rule: the coarser levels in rank order, down to the pinned level, the first that covers.</summary>
    /// <param name="selected">The selected level.</param>
    /// <param name="area">The missing area.</param>
    /// <param name="isCached">The cache predicate.</param>
    /// <returns>The stand-in level, or null.</returns>
    private static int? VersionTwoStandIn(int selected, MapRectangle area, Func<MapTileKey, bool> isCached)
    {
        for (var level = selected + 1; level <= Pinned; level++)
        {
            if (MapTileStreamPlanner.TryGetTileRange(Ladder[level], area, 0, out var first, out var last) &&
                Enumerable.Range(first.Row, last.Row - first.Row + 1).All(row =>
                    Enumerable.Range(first.Column, last.Column - first.Column + 1)
                        .All(column => isCached(new MapTileKey(level, column, row)))))
            {
                return level;
            }
        }

        return null;
    }

    /// <summary>Gets the distance from a finest-level tile's center to a point.</summary>
    /// <param name="key">The tile.</param>
    /// <param name="point">The point.</param>
    /// <returns>The distance in units.</returns>
    private static double Distance(MapTileKey key, MapPoint point)
    {
        var bounds = Ladder[key.Level].GetTileBounds(key.Column, key.Row);
        return Math.Sqrt(Math.Pow(bounds.Center.X - point.X, 2) + Math.Pow(bounds.Center.Y - point.Y, 2));
    }

    /// <summary>Intersects two overlapping rectangles.</summary>
    /// <param name="left">The first rectangle.</param>
    /// <param name="right">The second rectangle.</param>
    /// <returns>The overlap.</returns>
    private static MapRectangle Clip(MapRectangle left, MapRectangle right)
    {
        var x = Math.Max(left.X, right.X);
        var y = Math.Max(left.Y, right.Y);
        return new MapRectangle(x, y, Math.Min(left.Right, right.Right) - x, Math.Min(left.Bottom, right.Bottom) - y);
    }

    /// <summary>Creates a ladder level of square tiles from map (0, 0) over the 16,384-unit level.</summary>
    /// <param name="tileUnits">The tile edge in map units.</param>
    /// <param name="tilePixels">The tile edge in pixels.</param>
    /// <returns>The level.</returns>
    private static MapTileLevel Level(double tileUnits, int tilePixels)
    {
        var count = (int)(LevelUnits / tileUnits);
        return new MapTileLevel(default, tileUnits, tileUnits, tilePixels, tilePixels, 0, 0, count, count);
    }

    /// <summary>The ladder as a source: the 128 level at 1 pixel a unit and above, else the coarsest covering level below it.</summary>
    private sealed class LadderSource : IMapRasterTileSource
    {
        /// <summary>Gets the density of the last selection.</summary>
        internal double LastDensity { get; private set; }

        /// <summary>Gets a fixed answer to return instead of the rule, or null.</summary>
        internal int? Answer { get; init; }

        /// <inheritdoc />
        /// <summary>Returns the fixed generation used to isolate planner geometry and level-selection behavior.</summary>
        public long Generation => 1;

        /// <inheritdoc />
        /// <summary>Returns the shared test ladder without loading or generating any tile pixels.</summary>
        public IReadOnlyList<MapTileLevel> Levels => Ladder;

        /// <inheritdoc />
        /// <summary>Records the requested density and selects either the injected answer or the fixture ladder covering level.</summary>
        /// <param name="pixelsPerMapUnit">The density supplied by the planner.</param>
        /// <returns>
        ///     The explicit answer when configured; otherwise the finest level at density one or above, or a covering coarser
        ///     level.
        /// </returns>
        public int SelectLevel(double pixelsPerMapUnit)
        {
            LastDensity = pixelsPerMapUnit;
            if (Answer is { } answer)
            {
                return answer;
            }

            return pixelsPerMapUnit >= 1 ? Finest : 1 + MapTileLevel.SelectCoveringLevel(Ladder[1..], pixelsPerMapUnit);
        }

        /// <inheritdoc />
        /// <summary>Rejects tile loading so planner tests fail if planning unexpectedly requests raster pixels.</summary>
        /// <param name="key">The unused requested tile identity.</param>
        /// <param name="cancellationToken">The unused request token.</param>
        /// <returns>No raster; this fixture always throws.</returns>
        /// <exception cref="NotSupportedException">Planner-only fixtures cannot load tiles.</exception>
        public ValueTask<MapRaster?> LoadTileAsync(MapTileKey key, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("The planner never loads a tile.");
        }
    }
}
