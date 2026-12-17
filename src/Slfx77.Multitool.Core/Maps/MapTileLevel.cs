// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>One resolution of a tiled raster: a regular grid of equally sized tiles, each a fixed number of pixels.</summary>
/// <remarks>
///     Tile (c, r) covers <c>[Origin.X + c * TileWidth, Origin.X + (c + 1) * TileWidth]</c> by the same rule in Y; only
///     tiles inside the declared column and row range exist, and a source may still report any of them as empty. Several
///     levels may share a tile size and differ only in pixels (per-cell texture tiers), or grow the tile size (coarse
///     overview tiles, or a single tile covering the whole world).
/// </remarks>
public sealed class MapTileLevel
{
    /// <summary>Validates and retains the level geometry.</summary>
    /// <param name="origin">Finite map position of the corner of tile (0, 0) nearest negative X and Y.</param>
    /// <param name="tileWidth">Positive finite tile width in map units.</param>
    /// <param name="tileHeight">Positive finite tile height in map units.</param>
    /// <param name="pixelWidth">Positive tile width in pixels.</param>
    /// <param name="pixelHeight">Positive tile height in pixels.</param>
    /// <param name="firstColumn">The lowest existing column.</param>
    /// <param name="firstRow">The lowest existing row.</param>
    /// <param name="columnCount">The positive number of existing columns.</param>
    /// <param name="rowCount">The positive number of existing rows.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A value is non-finite or nonpositive, one tile exceeds the raster byte limit, or the range overflows.
    /// </exception>
    public MapTileLevel(MapPoint origin, double tileWidth, double tileHeight, int pixelWidth, int pixelHeight,
        int firstColumn, int firstRow, int columnCount, int rowCount)
    {
        MapValidation.Point(origin, nameof(origin));
        if (!double.IsFinite(tileWidth) || tileWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tileWidth));
        }

        if (!double.IsFinite(tileHeight) || tileHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tileHeight));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelHeight);
        if ((long)pixelWidth * pixelHeight > MapLimits.MaximumRasterBytes / 4)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelHeight), "One tile exceeds the map raster byte limit.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columnCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowCount);
        if ((long)firstColumn + columnCount - 1 > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(columnCount));
        }

        if ((long)firstRow + rowCount - 1 > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(rowCount));
        }

        Origin = origin;
        TileWidth = tileWidth;
        TileHeight = tileHeight;
        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        FirstColumn = firstColumn;
        FirstRow = firstRow;
        ColumnCount = columnCount;
        RowCount = rowCount;
    }

    /// <summary>Gets the map position of the low-X, low-Y corner of tile (0, 0).</summary>
    public MapPoint Origin { get; }

    /// <summary>Gets the tile width in map units.</summary>
    public double TileWidth { get; }

    /// <summary>Gets the tile height in map units.</summary>
    public double TileHeight { get; }

    /// <summary>Gets the tile width in pixels.</summary>
    public int PixelWidth { get; }

    /// <summary>Gets the tile height in pixels.</summary>
    public int PixelHeight { get; }

    /// <summary>Gets the lowest existing column.</summary>
    public int FirstColumn { get; }

    /// <summary>Gets the lowest existing row.</summary>
    public int FirstRow { get; }

    /// <summary>Gets the number of existing columns.</summary>
    public int ColumnCount { get; }

    /// <summary>Gets the number of existing rows.</summary>
    public int RowCount { get; }

    /// <summary>Gets the lower of the horizontal and vertical pixel densities, in pixels per map unit.</summary>
    public double PixelsPerMapUnit => Math.Min(PixelWidth / TileWidth, PixelHeight / TileHeight);

    /// <summary>Tests whether a tile lies inside the declared range.</summary>
    /// <param name="column">The tile column.</param>
    /// <param name="row">The tile row.</param>
    /// <returns>True for an existing tile position.</returns>
    public bool Contains(int column, int row)
    {
        return column >= FirstColumn && column - (long)FirstColumn < ColumnCount &&
               row >= FirstRow && row - (long)FirstRow < RowCount;
    }

    /// <summary>Gets the map rectangle covered by one tile.</summary>
    /// <param name="column">An existing tile column.</param>
    /// <param name="row">An existing tile row.</param>
    /// <returns>The tile bounds, edges included.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The tile is outside the range or its edges are not representable.</exception>
    public MapRectangle GetTileBounds(int column, int row)
    {
        if (!Contains(column, row))
        {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        return new MapRectangle(Origin.X + column * TileWidth, Origin.Y + row * TileHeight,
            TileWidth, TileHeight);
    }

    /// <summary>Finds the existing tiles that touch an area, edges included.</summary>
    /// <param name="area">The map area, usually the visible viewport plus a margin.</param>
    /// <param name="first">The lowest touching column and row on success.</param>
    /// <param name="last">The highest touching column and row on success.</param>
    /// <returns>False when no existing tile touches the area.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The area is the uninitialized rectangle.</exception>
    public bool TryGetTileRange(MapRectangle area, out MapGridCell first, out MapGridCell last)
    {
        MapValidation.Rectangle(area, nameof(area));
        first = default;
        last = default;
        var lowColumn = Math.Max(Math.Floor((area.X - Origin.X) / TileWidth), FirstColumn);
        var highColumn = Math.Min(Math.Floor((area.Right - Origin.X) / TileWidth), FirstColumn + (ColumnCount - 1.0));
        var lowRow = Math.Max(Math.Floor((area.Y - Origin.Y) / TileHeight), FirstRow);
        var highRow = Math.Min(Math.Floor((area.Bottom - Origin.Y) / TileHeight), FirstRow + (RowCount - 1.0));
        if (!(lowColumn <= highColumn && lowRow <= highRow))
        {
            return false;
        }

        first = new MapGridCell((int)lowColumn, (int)lowRow);
        last = new MapGridCell((int)highColumn, (int)highRow);
        return true;
    }

    /// <summary>Picks the coarsest level whose pixel density still covers a requested density.</summary>
    /// <param name="levels">The candidate levels, in any order.</param>
    /// <param name="pixelsPerMapUnit">The density the view needs, in output pixels per map unit.</param>
    /// <returns>
    ///     The index of the level with the smallest density at or above the request, the first of equals; the densest
    ///     level when none covers it.
    /// </returns>
    /// <exception cref="ArgumentException">The list is empty or contains null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The density is negative or NaN.</exception>
    public static int SelectCoveringLevel(IReadOnlyList<MapTileLevel> levels, double pixelsPerMapUnit)
    {
        ArgumentNullException.ThrowIfNull(levels);
        if (levels.Count == 0)
        {
            throw new ArgumentException("A tiled raster needs at least one level.", nameof(levels));
        }

        if (double.IsNaN(pixelsPerMapUnit) || pixelsPerMapUnit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelsPerMapUnit));
        }

        var covering = -1;
        var densest = -1;
        for (var index = 0; index < levels.Count; index++)
        {
            var level = levels[index] ?? throw new ArgumentException("A tile level cannot be null.", nameof(levels));
            var density = level.PixelsPerMapUnit;
            if (densest < 0 || density > levels[densest].PixelsPerMapUnit)
            {
                densest = index;
            }

            if (density >= pixelsPerMapUnit && (covering < 0 || density < levels[covering].PixelsPerMapUnit))
            {
                covering = index;
            }
        }

        return covering >= 0 ? covering : densest;
    }
}
