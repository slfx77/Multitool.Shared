// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     Sizes the GPU tile cache a map view keeps for one tiled layer, in bytes, and chooses the level and margin the layer
///     requests to stay within it.
/// </summary>
/// <remarks>
///     <para>
///         The cap is one and a half times the bytes of the tiles a viewport could need while a level is drawn shrunk up
///         to <see cref="PlannedShrink" /> times, the most a covering level is shrunk between level switches: the visible
///         tiles plus a <see cref="MarginTiles" /> ring, counted at the worst alignment
///         (<see cref="GetMaximumTilesAcross" />), clamped to <see cref="MinimumCapBytes" /> and
///         <see cref="MaximumCapBytes" />. It depends on the viewport's device pixels and the source's tile sizes, never
///         on
///         the zoom. A 1920 x 1080 viewport needs at most 54 tiles of 512 pixels visible and 88 with the margin, so 132
///         MiB; 3840 x 2160 needs 160 and 216, 324 MiB clamped to 256. A zoom-out therefore keeps the previous level's
///         on-screen tiles as stand-ins beside the new level's visible ones (54 + 20 = 74 MiB at 1080p), which a cap
///         sized for the new level alone (1.5 x 42 = 63 MiB) would evict. Every level's tile size is counted and the
///         largest requirement wins, which for a source of uniform tiles is the largest tile's.
///     </para>
///     <para>
///         The cap is a byte cap per visible tiled layer, not one cap for the whole map: each such layer has its own cache
///         under its own cap, so N tiled layers drawn at once may hold up to N times <see cref="MaximumCapBytes" />. No
///         designed consumer draws two tiled layers at once (alternative backgrounds form an exclusive group, and a layer
///         that is not drawn keeps only its pinned tile), and one cap shared by two 4K layers would let each evict the
///         tiles the other needs every frame.
///     </para>
///     <para>
///         Each frame a view chooses the level and the margin within its budget, the cap less the bytes it keeps pinned
///         (<see cref="ChooseLevel" />): when the visible tiles and the margin ring together exceed the budget the margin
///         is dropped (<see cref="FitsWithMargin" />), and when the visible tiles alone exceed it, as for a viewport well
///         beyond 4K, the next coarser level is drawn instead (<see cref="FitsVisible" />). Both decisions count the tiles
///         an area of the viewport's size overlaps at the worst alignment (<see cref="GetMaximumTileCount" />), never the
///         viewport's own count, which changes by a row or a column as the view pans across tile edges: at 5120 x 2880
///         and 1.99x shrink it runs from 240 to 273 tiles of 1 MiB around a 255 MiB budget, so deciding from it would
///         switch levels back and forth while panning.
///     </para>
/// </remarks>
public static class MapTileCachePolicy
{
    /// <summary>The smallest cap, 32 MiB.</summary>
    public const long MinimumCapBytes = 32L << 20;

    /// <summary>The largest cap, 256 MiB.</summary>
    public const long MaximumCapBytes = 256L << 20;

    /// <summary>The ring of tiles requested around the visible ones, one tile wide.</summary>
    public const int MarginTiles = 1;

    /// <summary>The largest shrink the cap plans for: a covering level is drawn between 1x and 2x shrunk.</summary>
    public const int PlannedShrink = 2;

    /// <summary>The bytes of one RGBA pixel.</summary>
    private const int BytesPerPixel = 4;

    /// <summary>Computes a viewport's cache cap for a source's levels with the default bounds.</summary>
    /// <param name="viewportPixelWidth">The positive viewport width in device pixels.</param>
    /// <param name="viewportPixelHeight">The positive viewport height in device pixels.</param>
    /// <param name="levels">The source's levels.</param>
    /// <returns>The cap in bytes, from <see cref="MinimumCapBytes" /> to <see cref="MaximumCapBytes" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A viewport dimension is not positive.</exception>
    /// <exception cref="ArgumentException">The level list is empty or contains null.</exception>
    public static long GetCapBytes(int viewportPixelWidth, int viewportPixelHeight, IReadOnlyList<MapTileLevel> levels)
    {
        return GetCapBytes(viewportPixelWidth, viewportPixelHeight, levels, MinimumCapBytes, MaximumCapBytes);
    }

    /// <summary>Computes a viewport's cache cap for a source's levels within explicit bounds.</summary>
    /// <param name="viewportPixelWidth">The positive viewport width in device pixels.</param>
    /// <param name="viewportPixelHeight">The positive viewport height in device pixels.</param>
    /// <param name="levels">The source's levels.</param>
    /// <param name="minimumBytes">The positive smallest cap.</param>
    /// <param name="maximumBytes">The largest cap, at least <paramref name="minimumBytes" />.</param>
    /// <returns>One and a half times the largest level's planned bytes, clamped to the bounds.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or bound is out of range.</exception>
    /// <exception cref="ArgumentException">The level list is empty or contains null.</exception>
    public static long GetCapBytes(int viewportPixelWidth, int viewportPixelHeight, IReadOnlyList<MapTileLevel> levels,
        long minimumBytes, long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportPixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportPixelHeight);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumBytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, minimumBytes);
        if (levels.Count == 0)
        {
            throw new ArgumentException("A tiled raster needs at least one level.", nameof(levels));
        }

        long planned = 0;
        foreach (var level in levels)
        {
            if (level is null)
            {
                throw new ArgumentException("A tile level cannot be null.", nameof(levels));
            }

            planned = Math.Max(planned,
                GetPlannedBytes(viewportPixelWidth, viewportPixelHeight, level.PixelWidth, level.PixelHeight));
        }

        // One and a half times, rounded up, saturating at the maximum: the half is compared with the room left below
        // the maximum before it is added, so the sum is formed only when it fits and never overflows.
        var half = planned / 2 + (planned & 1);
        var cap = planned >= maximumBytes || half >= maximumBytes - planned ? maximumBytes : planned + half;
        return Math.Clamp(cap, minimumBytes, maximumBytes);
    }

    /// <summary>Gets the bytes of the most tiles of one size a viewport could need at the planned shrink, margin included.</summary>
    /// <param name="viewportPixelWidth">The positive viewport width in device pixels.</param>
    /// <param name="viewportPixelHeight">The positive viewport height in device pixels.</param>
    /// <param name="tilePixelWidth">The positive tile width in pixels.</param>
    /// <param name="tilePixelHeight">The positive tile height in pixels.</param>
    /// <returns>The bytes, saturating at <see cref="long.MaxValue" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    public static long GetPlannedBytes(int viewportPixelWidth, int viewportPixelHeight, int tilePixelWidth,
        int tilePixelHeight)
    {
        var bytes = (double)GetMaximumTilesAcross(viewportPixelWidth, tilePixelWidth, MarginTiles) *
                    GetMaximumTilesAcross(viewportPixelHeight, tilePixelHeight, MarginTiles) * tilePixelWidth *
                    tilePixelHeight * BytesPerPixel;
        return bytes >= long.MaxValue ? long.MaxValue : (long)bytes;
    }

    /// <summary>Gets the most tiles of one size a viewport could need along one axis at the planned shrink.</summary>
    /// <param name="viewportPixels">The positive viewport extent in device pixels.</param>
    /// <param name="tilePixels">The positive tile extent in pixels.</param>
    /// <param name="margin">The non-negative margin in tiles on each side.</param>
    /// <returns>
    ///     ceil(<see cref="PlannedShrink" /> x viewport / tile) + 1 + 2 x margin: an extent of L tiles overlaps at most
    ///     ceil(L) + 1 of them, when neither edge lies on a tile edge.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">A size is not positive or the margin is negative.</exception>
    public static long GetMaximumTilesAcross(int viewportPixels, int tilePixels, int margin)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewportPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tilePixels);
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        return (PlannedShrink * (long)viewportPixels + tilePixels - 1) / tilePixels + 1 + 2L * margin;
    }

    /// <summary>
    ///     Counts the most tiles of a level that an area of a given size overlaps at any position, widened by a margin and
    ///     within the level's range: the count at the worst alignment, which does not change while the area pans.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="area">The area, usually the visible viewport; only its size counts, never its position.</param>
    /// <param name="margin">The non-negative margin in tiles on each side.</param>
    /// <returns>
    ///     The product over both axes of min(the level's tiles on the axis, ceil(extent / tile) + 1 + 2 x margin): an
    ///     extent of L tiles overlaps at most ceil(L) + 1 of them, when neither edge lies on a tile edge, and the margin
    ///     ring never holds a tile the level lacks. An extent a rounding error above a whole number of tiles counts as that
    ///     number, with the tolerance <see cref="MapTileStreamPlanner.TryGetTileRange" /> applies, so the count is never
    ///     below the range's at any position of the area.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The area is the uninitialized rectangle or the margin is negative.</exception>
    public static long GetMaximumTileCount(MapTileLevel level, MapRectangle area, int margin)
    {
        ArgumentNullException.ThrowIfNull(level);
        MapValidation.Rectangle(area, nameof(area));
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        return MaximumAcross(area.Width / level.TileWidth, level.ColumnCount, margin) *
               MaximumAcross(area.Height / level.TileHeight, level.RowCount, margin);
    }

    /// <summary>Tests whether the visible tiles and the margin ring together fit a budget.</summary>
    /// <param name="visibleBytes">The non-negative bytes of the visible tiles.</param>
    /// <param name="marginBytes">The non-negative bytes of the margin ring.</param>
    /// <param name="budgetBytes">The non-negative budget: the cap less the pinned bytes.</param>
    /// <returns>False when the margin must be dropped.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative.</exception>
    public static bool FitsWithMargin(long visibleBytes, long marginBytes, long budgetBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(visibleBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(marginBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(budgetBytes);
        return visibleBytes <= budgetBytes && marginBytes <= budgetBytes - visibleBytes;
    }

    /// <summary>Tests whether the visible tiles alone fit a budget.</summary>
    /// <param name="visibleBytes">The non-negative bytes of the visible tiles.</param>
    /// <param name="budgetBytes">The non-negative budget: the cap less the pinned bytes.</param>
    /// <returns>False when the next coarser level must be drawn instead.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative.</exception>
    public static bool FitsVisible(long visibleBytes, long budgetBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(visibleBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(budgetBytes);
        return visibleBytes <= budgetBytes;
    }

    /// <summary>
    ///     Chooses the level a view draws for one tiled layer and the margin it requests within its budget, the same at
    ///     every position of the view.
    /// </summary>
    /// <param name="levels">The source's levels.</param>
    /// <param name="selectedLevel">The level the source chose at the device density, an index into the levels.</param>
    /// <param name="area">The visible area; only its size counts, never its position.</param>
    /// <param name="marginTiles">The non-negative margin requested when it fits.</param>
    /// <param name="budgetBytes">The non-negative budget: the cap less the pinned bytes.</param>
    /// <param name="maximumTiles">The positive most tiles the view plans for the layer in one frame.</param>
    /// <returns>The level to draw, the margin to request, and whether the level's tiles are planned at all.</returns>
    /// <remarks>
    ///     From the selected level toward coarser ones (<see cref="MapTileStreamPlanner.FindCoarserLevel" />), the first
    ///     level whose visible tiles fit the budget (<see cref="FitsVisible" />) and number at most
    ///     <paramref name="maximumTiles" /> is drawn, with the margin when the visible tiles and the ring fit as well
    ///     (<see cref="FitsWithMargin" />), else without it. When no level fits, the coarsest is drawn without a margin,
    ///     its tiles planned only when they number at most <paramref name="maximumTiles" />. Every count is
    ///     <see cref="GetMaximumTileCount" />'s, so panning never drops or restores the margin and never switches the
    ///     level; the tiles actually listed (<see cref="MapTileStreamPlanner.AddTiles" />) are never more than counted.
    /// </remarks>
    /// <exception cref="ArgumentException">The level list is empty or contains null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The selected level is outside the list, the area is the uninitialized rectangle, or the margin, the budget or
    ///     the tile bound is out of range.
    /// </exception>
    public static LevelChoice ChooseLevel(IReadOnlyList<MapTileLevel> levels, int selectedLevel, MapRectangle area,
        int marginTiles, long budgetBytes, int maximumTiles)
    {
        ValidateLevels(levels);
        ArgumentOutOfRangeException.ThrowIfNegative(selectedLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(selectedLevel, levels.Count);
        MapValidation.Rectangle(area, nameof(area));
        ArgumentOutOfRangeException.ThrowIfNegative(marginTiles);
        ArgumentOutOfRangeException.ThrowIfNegative(budgetBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumTiles);
        var index = selectedLevel;
        while (true)
        {
            var level = levels[index];
            var tileBytes = (long)level.PixelWidth * level.PixelHeight * BytesPerPixel;
            var visible = GetMaximumTileCount(level, area, 0);
            if (visible <= maximumTiles && FitsVisible(Times(visible, tileBytes), budgetBytes))
            {
                var all = GetMaximumTileCount(level, area, marginTiles);
                var margin = all <= maximumTiles &&
                             FitsWithMargin(Times(visible, tileBytes), Times(all - visible, tileBytes), budgetBytes)
                    ? marginTiles
                    : 0;
                return new LevelChoice(index, margin, true);
            }

            if (MapTileStreamPlanner.FindCoarserLevel(levels, index) is not { } coarser)
            {
                return new LevelChoice(index, 0, visible <= maximumTiles);
            }

            index = coarser;
        }
    }

    /// <summary>Counts the most tiles along one axis that an extent overlaps at any position, margin included.</summary>
    /// <param name="tiles">The positive extent in tiles.</param>
    /// <param name="count">The level's tiles along the axis.</param>
    /// <param name="margin">The non-negative margin in tiles on each side.</param>
    /// <returns>min(count, ceil(tiles) + 1 + 2 x margin), with the range rule's tolerance.</returns>
    private static long MaximumAcross(double tiles, int count, int margin)
    {
        var across = Math.Ceiling(tiles - MapTileStreamPlanner.EdgeTolerance) + 1 + 2.0 * margin;
        return across >= count ? count : (long)across;
    }

    /// <summary>Multiplies a tile count by a tile size, saturating instead of overflowing.</summary>
    /// <param name="count">The non-negative count.</param>
    /// <param name="bytes">The positive bytes per tile.</param>
    /// <returns>The product, at most <see cref="long.MaxValue" />.</returns>
    private static long Times(long count, long bytes)
    {
        return count > long.MaxValue / bytes ? long.MaxValue : count * bytes;
    }

    /// <summary>Rejects a null or empty level list or a null level.</summary>
    /// <param name="levels">The levels.</param>
    private static void ValidateLevels(IReadOnlyList<MapTileLevel> levels)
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

    /// <summary>What <see cref="ChooseLevel" /> chose for one tiled layer this frame.</summary>
    /// <param name="Level">The index of the level to draw.</param>
    /// <param name="Margin">The margin in tiles to request around the visible tiles; zero when it was dropped.</param>
    /// <param name="Planned">
    ///     Whether the level's tiles are listed at all; false only when even the coarsest level would need more tiles
    ///     than the bound.
    /// </param>
    public readonly record struct LevelChoice(int Level, int Margin, bool Planned);
}
