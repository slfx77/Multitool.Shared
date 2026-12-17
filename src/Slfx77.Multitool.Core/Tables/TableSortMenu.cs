// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     The entries of a table's sort menu, as BMT's Assets gallery offers them beside its view switch so that Thumbnail
///     mode, which has no header, can sort too: one entry per shown sortable column, the sorted one checked, then
///     Ascending and Descending, the one in effect checked and both disabled while nothing is sorted.
/// </summary>
/// <remarks>
///     Choosing a column sorts by it in the current direction (ascending when nothing is sorted); choosing a direction
///     keeps the sorted column. The menu offers the same sort the header does, so unknown values stay last in both
///     directions and a chosen sort is kept like a header activation.
/// </remarks>
public static class TableSortMenu
{
    /// <summary>The string-catalog key of the Ascending entry.</summary>
    public const string AscendingKey = "Table.SortAscending";

    /// <summary>The string-catalog key of the Descending entry.</summary>
    public const string DescendingKey = "Table.SortDescending";

    /// <summary>The menu's entries: the shown sortable columns in display order, then the two directions.</summary>
    /// <typeparam name="TRow">The application's row object.</typeparam>
    /// <param name="columns">The table's columns in display order, hidden ones included.</param>
    /// <param name="effective">The sort in effect.</param>
    /// <returns>The entries in menu order.</returns>
    /// <exception cref="ArgumentNullException">The columns are null.</exception>
    public static IReadOnlyList<TableSortChoice> Choices<TRow>(IReadOnlyList<TableColumn<TRow>> columns,
        TableSort effective) where TRow : class
    {
        ArgumentNullException.ThrowIfNull(columns);
        return Choices(
            [.. columns.Where(static column => column is { Visible: true, CanSort: true }).Select(static column => (column.Id, column.CaptionKey))],
            effective);
    }

    /// <summary>The menu's entries for a list without a table: the given columns, then the two directions.</summary>
    /// <param name="columns">Each column's identity and the string-catalog key of its caption, in menu order.</param>
    /// <param name="effective">The sort in effect.</param>
    /// <returns>The entries in menu order.</returns>
    /// <exception cref="ArgumentNullException">The columns are null.</exception>
    public static IReadOnlyList<TableSortChoice> Choices(IReadOnlyList<(string Id, string CaptionKey)> columns,
        TableSort effective)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var choices = new List<TableSortChoice>(columns.Count + 2);
        foreach (var (id, captionKey) in columns)
        {
            choices.Add(new TableSortChoice(id, null, captionKey, StringComparer.Ordinal.Equals(effective.ColumnId, id), true));
        }

        choices.Add(new TableSortChoice(null, true, AscendingKey, effective is { IsSorted: true, Ascending: true },
            effective.IsSorted));
        choices.Add(new TableSortChoice(null, false, DescendingKey, effective is { IsSorted: true, Ascending: false },
            effective.IsSorted));
        return choices;
    }

    /// <summary>The sort an entry chooses from the sort in effect.</summary>
    /// <param name="choice">An entry of <see cref="Choices{TRow}" />.</param>
    /// <param name="effective">The sort in effect when the menu opened.</param>
    /// <returns>
    ///     For a column, that column in the current direction, ascending when nothing is sorted; for a direction, the
    ///     sorted column in that direction, or the unchanged sort while nothing is sorted.
    /// </returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    /// <exception cref="ArgumentException">The entry names neither a column nor a direction.</exception>
    public static TableSort Choose(TableSortChoice choice, TableSort effective)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (choice.ColumnId is { } columnId)
        {
            return new TableSort(columnId, !effective.IsSorted || effective.Ascending);
        }

        if (choice.Ascending is not { } ascending)
        {
            throw new ArgumentException("A sort menu entry names a column or a direction.", nameof(choice));
        }

        return effective.IsSorted ? effective with { Ascending = ascending } : effective;
    }
}
