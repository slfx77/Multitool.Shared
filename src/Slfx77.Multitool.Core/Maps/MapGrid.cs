// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A uniform cell grid laid over map coordinates, such as Gamebryo exterior cells or Arena voxels.</summary>
/// <remarks>
///     Column <c>c</c> spans <c>[Origin.X + c * CellWidth, Origin.X + (c + 1) * CellWidth]</c>. Rows increase with map Y
///     unless <see cref="InvertRows" /> is set, in which case row <c>r</c> spans
///     <c>[Origin.Y - (r + 1) * CellHeight, Origin.Y - r * CellHeight]</c>, so a north-up map of a +Y-north world keeps
///     the
///     source's own row numbers. Likewise <see cref="InvertColumns" /> numbers column <c>c</c> over
///     <c>[Origin.X - (c + 1) * CellWidth, Origin.X - c * CellWidth]</c>, for a source whose columns run toward map -X
///     (Arena's MIF columns run east to west on a north-up, east-right map). The grid is descriptive: views draw lines,
///     labels and cursor cells from it, and scene
///     chunk sources use it as their chunk layout.
/// </remarks>
public sealed class MapGrid
{
    /// <summary>Validates and retains the grid geometry and its label threshold.</summary>
    /// <param name="origin">Finite map position of the corner shared by cells (0, -1), (0, 0) and their neighbors.</param>
    /// <param name="cellWidth">Positive finite cell width in map units.</param>
    /// <param name="cellHeight">Positive finite cell height in map units.</param>
    /// <param name="invertRows">Whether row numbers increase toward negative map Y.</param>
    /// <param name="labelMinimumScale">
    ///     Views label cells only above this scale in device-independent pixels per map unit; positive infinity
    ///     disables labels.
    /// </param>
    /// <param name="invertColumns">Whether column numbers increase toward negative map X.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is non-finite, nonpositive or negative.</exception>
    public MapGrid(MapPoint origin, double cellWidth, double cellHeight, bool invertRows = false,
        double labelMinimumScale = 0, bool invertColumns = false)
    {
        MapValidation.Point(origin, nameof(origin));
        if (!double.IsFinite(cellWidth) || cellWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cellWidth));
        }

        if (!double.IsFinite(cellHeight) || cellHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cellHeight));
        }

        if (double.IsNaN(labelMinimumScale) || labelMinimumScale < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(labelMinimumScale));
        }

        Origin = origin;
        CellWidth = cellWidth;
        CellHeight = cellHeight;
        InvertRows = invertRows;
        InvertColumns = invertColumns;
        LabelMinimumScale = labelMinimumScale;
    }

    /// <summary>Gets the map position of the cell corner at column zero and the row-zero boundary.</summary>
    public MapPoint Origin { get; }

    /// <summary>Gets the cell width in map units.</summary>
    public double CellWidth { get; }

    /// <summary>Gets the cell height in map units.</summary>
    public double CellHeight { get; }

    /// <summary>Gets whether row numbers increase toward negative map Y.</summary>
    public bool InvertRows { get; }

    /// <summary>Gets whether column numbers increase toward negative map X.</summary>
    public bool InvertColumns { get; }

    /// <summary>Gets the exclusive scale threshold above which views label cells.</summary>
    public double LabelMinimumScale { get; }

    /// <summary>Finds the cell containing a map point; a point on a shared edge belongs to the higher-numbered cell.</summary>
    /// <param name="point">The map point.</param>
    /// <param name="cell">The containing cell on success; otherwise the default cell.</param>
    /// <returns>False when the point is non-finite or its cell number does not fit a 32-bit integer.</returns>
    public bool TryGetCell(MapPoint point, out MapGridCell cell)
    {
        cell = default;
        var column = InvertColumns
            ? Math.Floor((Origin.X - point.X) / CellWidth)
            : Math.Floor((point.X - Origin.X) / CellWidth);
        var row = InvertRows
            ? Math.Floor((Origin.Y - point.Y) / CellHeight)
            : Math.Floor((point.Y - Origin.Y) / CellHeight);
        if (!(column >= int.MinValue && column <= int.MaxValue && row >= int.MinValue && row <= int.MaxValue))
        {
            return false;
        }

        cell = new MapGridCell((int)column, (int)row);
        return true;
    }

    /// <summary>Gets the map rectangle covered by one cell.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>The cell's bounds, including its edges.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cell's edges are not representable.</exception>
    public MapRectangle GetCellBounds(MapGridCell cell)
    {
        var left = InvertColumns
            ? Origin.X - ((double)cell.Column + 1) * CellWidth
            : Origin.X + cell.Column * CellWidth;
        var top = InvertRows
            ? Origin.Y - ((double)cell.Row + 1) * CellHeight
            : Origin.Y + cell.Row * CellHeight;
        return new MapRectangle(left, top, CellWidth, CellHeight);
    }
}
