// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     A rectangular block of cells of a <see cref="MapGrid" /> in the grid's own numbers, such as the map pixels of a
///     finite world.
/// </summary>
/// <remarks>
///     The numbers are those <see cref="MapGrid.TryGetCell" /> returns and views label, whatever the grid's row and
///     column directions: the range holds columns <see cref="FirstColumn" /> to <see cref="LastColumn" /> and rows
///     <see cref="FirstRow" /> to <see cref="LastRow" />, both inclusive. An uninitialized range holds no cell.
/// </remarks>
public readonly record struct MapGridCellRange
{
    /// <summary>Validates a nonempty range whose last column and row fit a 32-bit integer.</summary>
    /// <param name="firstColumn">The first column of the range.</param>
    /// <param name="firstRow">The first row of the range.</param>
    /// <param name="columnCount">The number of columns, at least one.</param>
    /// <param name="rowCount">The number of rows, at least one.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A count is below one or the range's last cell is not representable.
    /// </exception>
    public MapGridCellRange(int firstColumn, int firstRow, int columnCount, int rowCount)
    {
        if (columnCount < 1 || (long)firstColumn + columnCount - 1 > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(columnCount));
        }

        if (rowCount < 1 || (long)firstRow + rowCount - 1 > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(rowCount));
        }

        FirstColumn = firstColumn;
        FirstRow = firstRow;
        ColumnCount = columnCount;
        RowCount = rowCount;
    }

    /// <summary>Gets the first column.</summary>
    public int FirstColumn { get; }

    /// <summary>Gets the first row.</summary>
    public int FirstRow { get; }

    /// <summary>Gets the number of columns; zero only for an uninitialized range.</summary>
    public int ColumnCount { get; }

    /// <summary>Gets the number of rows; zero only for an uninitialized range.</summary>
    public int RowCount { get; }

    /// <summary>Gets the last column, inclusive.</summary>
    public int LastColumn => FirstColumn + (ColumnCount - 1);

    /// <summary>Gets the last row, inclusive.</summary>
    public int LastRow => FirstRow + (RowCount - 1);

    /// <summary>Tests whether a cell lies in the range; an uninitialized range contains nothing.</summary>
    /// <param name="cell">The cell, in the grid's own numbers.</param>
    /// <returns>True when the cell's column and row both lie in the range.</returns>
    public bool Contains(MapGridCell cell)
    {
        return ColumnCount > 0 && RowCount > 0 &&
               cell.Column >= FirstColumn && cell.Column <= LastColumn &&
               cell.Row >= FirstRow && cell.Row <= LastRow;
    }
}
