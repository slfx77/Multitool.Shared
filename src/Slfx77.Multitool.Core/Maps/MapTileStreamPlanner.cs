// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     Plans what a map view streams for one tiled layer: the level it draws, the tiles it requests and in which order,
///     the level it keeps pinned, and where a missing tile's stand-in comes from.
/// </summary>
/// <remarks>
///     <para>
///         The level is the source's own choice (<see cref="IMapRasterTileSource.SelectLevel" />) at the device density:
///         the view scale in DIPs per map unit times the drawing session's device pixels per DIP. The visible tiles are
///         those whose interior overlaps the area's interior, so a tile that only touches an edge is not visible, and
///         the margin ring is the tiles up to <c>margin</c> tiles beyond them; both are clamped to the level's declared
///         range, so no tile outside it is ever planned. The visible tiles come first, nearest the area's center first,
///         then the ring in the same order, so an off-screen tile never delays an on-screen one. Distance is measured
///         from each tile's center to the area's center in map units; ties go to the lower row, then the lower column.
///     </para>
///     <para>
///         Levels are ranked by density, finest first (ties by index); "the next coarser level" and the distance
///         between levels count in that rank. The pinned level is the finest single-tile level whose tile holds at most
///         <see cref="MaximumPinnedTileBytes" /> RGBA bytes: views load it first and never evict it, so it is the
///         stand-in of last resort. A missing tile's stand-in is the nearest level, by rank, whose cached tiles cover
///         the missing area: every existing tile of that level overlapping the area is cached, and at least one exists
///         (positions outside a level's declared range hold no tile, so they need none). Each distance is searched in the
///         direction of the last level change first: finer after a zoom-out, whose previous level still holds the
///         on-screen tiles, coarser after a zoom-in and before any change. The pinned level is a candidate like any
///         other; once loaded it covers every area of the map, so the search ends there at the latest.
///     </para>
/// </remarks>
public static class MapTileStreamPlanner
{
    /// <summary>The largest RGBA byte size of the pinned level's one tile, a 512 x 512 tile.</summary>
    public const long MaximumPinnedTileBytes = 1L << 20;

    /// <summary>
    ///     The most tiles a candidate level may need to cover one missing area; a level that needs more does not count
    ///     as covering it, which bounds the work of one stand-in.
    /// </summary>
    public const int MaximumStandInTiles = 1024;

    /// <summary>
    ///     How far, in tiles, an area edge may lie past a tile edge and still count as on it, absorbing rounding;
    ///     <see cref="MapTileCachePolicy.GetMaximumTileCount" /> counts with the same tolerance.
    /// </summary>
    internal const double EdgeTolerance = 1e-9;

    /// <summary>Asks a source for its level at a view's device density and checks the answer.</summary>
    /// <param name="source">The tile source.</param>
    /// <param name="viewScale">The positive finite view scale in DIPs per map unit.</param>
    /// <param name="devicePixelsPerDip">The drawing session's positive finite device pixels per DIP (its DPI over 96).</param>
    /// <returns>An index into the source's levels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A scale is not positive and finite.</exception>
    /// <exception cref="InvalidOperationException">The source lists no levels, or chose an index outside them.</exception>
    public static int SelectLevel(IMapRasterTileSource source, double viewScale, double devicePixelsPerDip)
    {
        ArgumentNullException.ThrowIfNull(source);
        Positive(viewScale, nameof(viewScale));
        Positive(devicePixelsPerDip, nameof(devicePixelsPerDip));
        var count = source.Levels?.Count ?? 0;
        if (count == 0)
        {
            throw new InvalidOperationException("The tile source lists no levels.");
        }

        var level = source.SelectLevel(viewScale * devicePixelsPerDip);
        if (level < 0 || level >= count)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"The tile source chose level {level}, outside its {count} levels."));
        }

        return level;
    }

    /// <summary>Finds the existing tiles whose interior overlaps an area's interior, widened by a margin, within the level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="area">The area, usually the visible viewport.</param>
    /// <param name="margin">The non-negative number of tiles added on every side before clamping to the level's range.</param>
    /// <param name="first">The lowest column and row on success.</param>
    /// <param name="last">The highest column and row on success.</param>
    /// <returns>False when no existing tile lies in the widened range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The area is the uninitialized rectangle or the margin is negative.</exception>
    public static bool TryGetTileRange(MapTileLevel level, MapRectangle area, int margin, out MapGridCell first,
        out MapGridCell last)
    {
        ArgumentNullException.ThrowIfNull(level);
        MapValidation.Rectangle(area, nameof(area));
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        first = default;
        last = default;
        var lowColumn = Math.Max(Math.Floor((area.X - level.Origin.X) / level.TileWidth + EdgeTolerance) - margin,
            level.FirstColumn);
        var highColumn = Math.Min(
            Math.Ceiling((area.Right - level.Origin.X) / level.TileWidth - EdgeTolerance) - 1 + margin,
            level.FirstColumn + (level.ColumnCount - 1.0));
        var lowRow = Math.Max(Math.Floor((area.Y - level.Origin.Y) / level.TileHeight + EdgeTolerance) - margin,
            level.FirstRow);
        var highRow = Math.Min(
            Math.Ceiling((area.Bottom - level.Origin.Y) / level.TileHeight - EdgeTolerance) - 1 + margin,
            level.FirstRow + (level.RowCount - 1.0));
        if (!(lowColumn <= highColumn && lowRow <= highRow))
        {
            return false;
        }

        first = new MapGridCell((int)lowColumn, (int)lowRow);
        last = new MapGridCell((int)highColumn, (int)highRow);
        return true;
    }

    /// <summary>Counts the tiles <see cref="TryGetTileRange" /> finds, without listing them.</summary>
    /// <param name="level">The level.</param>
    /// <param name="area">The area.</param>
    /// <param name="margin">The non-negative margin in tiles.</param>
    /// <returns>The number of tiles, zero when none.</returns>
    public static long CountTiles(MapTileLevel level, MapRectangle area, int margin)
    {
        return TryGetTileRange(level, area, margin, out var first, out var last)
            ? ((long)last.Column - first.Column + 1) * ((long)last.Row - first.Row + 1)
            : 0;
    }

    /// <summary>Appends a level's visible tiles, then its margin ring, each nearest the area's center first.</summary>
    /// <param name="levelIndex">The non-negative index written into every key.</param>
    /// <param name="level">The level.</param>
    /// <param name="area">The visible area.</param>
    /// <param name="margin">The non-negative ring width in tiles.</param>
    /// <param name="destination">The collection the keys are added to, in order.</param>
    /// <returns>The number of visible tiles added; the ring follows them.</returns>
    /// <remarks>
    ///     Bound the count first, with <see cref="CountTiles" /> or with <see cref="MapTileCachePolicy.ChooseLevel" />,
    ///     whose worst-alignment count is never below it: every tile of the range is listed.
    /// </remarks>
    public static int AddTiles(int levelIndex, MapTileLevel level, MapRectangle area, int margin,
        ICollection<MapTileKey> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(levelIndex);
        ArgumentNullException.ThrowIfNull(destination);
        if (!TryGetTileRange(level, area, margin, out var outerFirst, out var outerLast))
        {
            return 0;
        }

        var hasVisible = TryGetTileRange(level, area, 0, out var first, out var last);
        var visible = new List<MapTileKey>();
        var ring = new List<MapTileKey>();
        for (long row = outerFirst.Row; row <= outerLast.Row; row++)
        {
            for (long column = outerFirst.Column; column <= outerLast.Column; column++)
            {
                var inside = hasVisible && row >= first.Row && row <= last.Row && column >= first.Column &&
                             column <= last.Column;
                (inside ? visible : ring).Add(new MapTileKey(levelIndex, (int)column, (int)row));
            }
        }

        var comparer = new NearestFirst(level, area.Center);
        visible.Sort(comparer);
        ring.Sort(comparer);
        foreach (var key in visible)
        {
            destination.Add(key);
        }

        foreach (var key in ring)
        {
            destination.Add(key);
        }

        return visible.Count;
    }

    /// <summary>
    ///     Finds the level views pin: the finest single-tile level whose tile holds at most
    ///     <see cref="MaximumPinnedTileBytes" />.
    /// </summary>
    /// <param name="levels">The source's levels.</param>
    /// <returns>The index, the lowest of equally fine levels, or null when no level qualifies.</returns>
    /// <exception cref="ArgumentException">The list is empty or contains null.</exception>
    public static int? FindPinnedLevel(IReadOnlyList<MapTileLevel> levels)
    {
        Validate(levels);
        int? pinned = null;
        for (var index = 0; index < levels.Count; index++)
        {
            var level = levels[index];
            if (level.ColumnCount != 1 || level.RowCount != 1 ||
                (long)level.PixelWidth * level.PixelHeight * 4 > MaximumPinnedTileBytes)
            {
                continue;
            }

            if (pinned is not { } best || level.PixelsPerMapUnit > levels[best].PixelsPerMapUnit)
            {
                pinned = index;
            }
        }

        return pinned;
    }

    /// <summary>Finds the level one rank coarser than another.</summary>
    /// <param name="levels">The source's levels.</param>
    /// <param name="level">An index into them.</param>
    /// <returns>The next coarser level, or null when the level is the coarsest.</returns>
    /// <exception cref="ArgumentException">The list is empty or contains null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the list.</exception>
    public static int? FindCoarserLevel(IReadOnlyList<MapTileLevel> levels, int level)
    {
        Validate(levels);
        Index(levels, level, nameof(level));
        var order = Ordered(levels);
        var rank = Array.IndexOf(order, level);
        return rank + 1 < order.Length ? order[rank + 1] : null;
    }

    /// <summary>Counts the ranks from one level to another, finest first, ties by index.</summary>
    /// <param name="levels">The source's levels.</param>
    /// <param name="from">The level counted from.</param>
    /// <param name="to">The level counted to.</param>
    /// <returns>Positive when <paramref name="to" /> is coarser, negative when it is finer, zero for the same level.</returns>
    /// <exception cref="ArgumentException">The list is empty or contains null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An index is outside the list.</exception>
    public static int GetLevelDistance(IReadOnlyList<MapTileLevel> levels, int from, int to)
    {
        Validate(levels);
        Index(levels, from, nameof(from));
        Index(levels, to, nameof(to));
        var order = Ordered(levels);
        return Array.IndexOf(order, to) - Array.IndexOf(order, from);
    }

    /// <summary>Finds the level whose cached tiles stand in for a missing tile of the selected level.</summary>
    /// <param name="levels">The source's levels.</param>
    /// <param name="selectedLevel">The level being drawn, whose tile is missing; never its own stand-in.</param>
    /// <param name="missingArea">The area to cover: the missing tile, usually clipped to the visible area.</param>
    /// <param name="preferFinerLevels">
    ///     True after the last level change went coarser (a zoom-out), so finer levels are searched first at each
    ///     distance; false after a zoom-in and before any change.
    /// </param>
    /// <param name="isCached">Whether a tile is cached, with content or known empty; it should not change recency.</param>
    /// <returns>The nearest covering level, or null when no level covers the area.</returns>
    /// <exception cref="ArgumentException">The list is empty or contains null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the list or the area is uninitialized.</exception>
    public static int? FindStandIn(IReadOnlyList<MapTileLevel> levels, int selectedLevel, MapRectangle missingArea,
        bool preferFinerLevels, Func<MapTileKey, bool> isCached)
    {
        Validate(levels);
        Index(levels, selectedLevel, nameof(selectedLevel));
        MapValidation.Rectangle(missingArea, nameof(missingArea));
        ArgumentNullException.ThrowIfNull(isCached);
        var order = Ordered(levels);
        var rank = Array.IndexOf(order, selectedLevel);
        for (var distance = 1; distance < order.Length; distance++)
        {
            var first = preferFinerLevels ? rank - distance : rank + distance;
            var second = preferFinerLevels ? rank + distance : rank - distance;
            if (Covers(levels, order, first, missingArea, isCached))
            {
                return order[first];
            }

            if (Covers(levels, order, second, missingArea, isCached))
            {
                return order[second];
            }
        }

        return null;
    }

    /// <summary>Tests whether the level at a rank has every existing tile over an area cached, and at least one.</summary>
    /// <param name="levels">The levels.</param>
    /// <param name="order">The level indices in rank order.</param>
    /// <param name="rank">The candidate's rank, possibly outside the order.</param>
    /// <param name="area">The area to cover.</param>
    /// <param name="isCached">The cache predicate.</param>
    /// <returns>True when the candidate covers the area.</returns>
    private static bool Covers(IReadOnlyList<MapTileLevel> levels, int[] order, int rank, MapRectangle area,
        Func<MapTileKey, bool> isCached)
    {
        if (rank < 0 || rank >= order.Length)
        {
            return false;
        }

        var index = order[rank];
        if (!TryGetTileRange(levels[index], area, 0, out var first, out var last) ||
            ((long)last.Column - first.Column + 1) * ((long)last.Row - first.Row + 1) > MaximumStandInTiles)
        {
            return false;
        }

        for (long row = first.Row; row <= last.Row; row++)
        {
            for (long column = first.Column; column <= last.Column; column++)
            {
                if (!isCached(new MapTileKey(index, (int)column, (int)row)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Lists the level indices finest first, ties by index.</summary>
    /// <param name="levels">The validated levels.</param>
    /// <returns>The indices in rank order.</returns>
    private static int[] Ordered(IReadOnlyList<MapTileLevel> levels)
    {
        var order = new int[levels.Count];
        for (var index = 0; index < order.Length; index++)
        {
            order[index] = index;
        }

        Array.Sort(order, (left, right) =>
        {
            var byDensity = levels[right].PixelsPerMapUnit.CompareTo(levels[left].PixelsPerMapUnit);
            return byDensity != 0 ? byDensity : left.CompareTo(right);
        });
        return order;
    }

    /// <summary>Rejects a null or empty level list or a null level.</summary>
    /// <param name="levels">The levels.</param>
    private static void Validate(IReadOnlyList<MapTileLevel> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        if (levels.Count == 0)
        {
            throw new ArgumentException("A tiled raster needs at least one level.", nameof(levels));
        }

        for (var index = 0; index < levels.Count; index++)
        {
            if (levels[index] is null)
            {
                throw new ArgumentException("A tile level cannot be null.", nameof(levels));
            }
        }
    }

    /// <summary>Rejects an index outside the level list.</summary>
    /// <param name="levels">The levels.</param>
    /// <param name="index">The index.</param>
    /// <param name="parameter">The argument name.</param>
    private static void Index(IReadOnlyList<MapTileLevel> levels, int index, string parameter)
    {
        if (index < 0 || index >= levels.Count)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Rejects a scale that is not positive and finite.</summary>
    /// <param name="value">The value.</param>
    /// <param name="parameter">The argument name.</param>
    private static void Positive(double value, string parameter)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Orders tiles by the distance of their centers from a point, then by row, then by column.</summary>
    private sealed class NearestFirst : IComparer<MapTileKey>
    {
        private readonly MapPoint _center;
        private readonly MapTileLevel _level;

        /// <summary>Retains the level geometry and the point distances are measured from.</summary>
        /// <param name="level">The level.</param>
        /// <param name="center">The point.</param>
        internal NearestFirst(MapTileLevel level, MapPoint center)
        {
            _level = level;
            _center = center;
        }

        /// <summary>Compares two tiles of the level.</summary>
        /// <param name="x">The first tile.</param>
        /// <param name="y">The second tile.</param>
        /// <returns>Negative when the first comes first.</returns>
        public int Compare(MapTileKey x, MapTileKey y)
        {
            var byDistance = Distance(x).CompareTo(Distance(y));
            if (byDistance != 0)
            {
                return byDistance;
            }

            var byRow = x.Row.CompareTo(y.Row);
            return byRow != 0 ? byRow : x.Column.CompareTo(y.Column);
        }

        /// <summary>Gets the squared distance from a tile's center to the point.</summary>
        /// <param name="key">The tile.</param>
        /// <returns>The squared distance in map units.</returns>
        private double Distance(MapTileKey key)
        {
            var dx = _level.Origin.X + (key.Column + .5) * _level.TileWidth - _center.X;
            var dy = _level.Origin.Y + (key.Row + .5) * _level.TileHeight - _center.Y;
            return dx * dx + dy * dy;
        }
    }
}
