// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     A table's sort: one column and a direction, or none, which keeps the source order. Whichever direction is
///     chosen, a row whose value is unknown sorts after every row whose value is known, so reversing a sort never
///     fills the top of the list with rows that have not loaded yet.
/// </summary>
/// <param name="ColumnId">The sorted column's identity, or null for the source order.</param>
/// <param name="Ascending">The direction; ignored when <paramref name="ColumnId" /> is null.</param>
public readonly record struct TableSort(string? ColumnId, bool Ascending)
{
    /// <summary>No sort: the source order.</summary>
    public static TableSort None { get; } = new(null, true);

    /// <summary>Whether a column is sorted.</summary>
    public bool IsSorted => ColumnId is not null;

    /// <summary>The sort after a header activation: the same column reverses, another column starts ascending.</summary>
    /// <param name="columnId">The activated column's identity.</param>
    /// <returns>The replacement sort.</returns>
    /// <exception cref="ArgumentException">The identity is null, empty or white space.</exception>
    public TableSort Toggle(string columnId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnId);
        return StringComparer.Ordinal.Equals(ColumnId, columnId)
            ? this with { Ascending = !Ascending }
            : new TableSort(columnId, true);
    }
}
