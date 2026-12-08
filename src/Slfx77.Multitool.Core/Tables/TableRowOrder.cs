// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     Holds a table's columns and sort and orders each sibling list once per sort: the roots among the roots and each
///     row's children among themselves, so children always stay under their parent. In a list in sections the roots
///     are the section headers, which keep the source order.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     As in BMT's asset gallery, a sort reads the values rows have when it is applied; a value that changes later
///     moves its row only when the sort is applied again. The sort is a preference: while its column is missing, hidden
///     or not sortable the rows keep the source order, and a later column set that shows the column sorts by it again.
/// </remarks>
internal sealed class TableRowOrder<TRow> where TRow : class
{
    private readonly Dictionary<TRow, TRow[]> _children = new(ReferenceEqualityComparer.Instance);
    private readonly Func<TRow, int>? _siblingGroup;
    private readonly bool _sortRoots;
    private readonly string? _tieBreakColumnId;
    private readonly TableRowTree<TRow> _tree;
    private TRow[]? _roots;

    /// <summary>Orders a tree's rows by the given columns, in source order until a sort is set.</summary>
    /// <param name="tree">The known rows.</param>
    /// <param name="columns">The validated columns.</param>
    /// <param name="tieBreakColumnId">The column that orders tied rows, or null.</param>
    /// <param name="siblingGroup">A row's group among its siblings, lower first in both directions, or null.</param>
    /// <param name="sortRoots">Whether the roots sort; section headers keep the source order.</param>
    internal TableRowOrder(TableRowTree<TRow> tree, IReadOnlyList<TableColumn<TRow>> columns, string? tieBreakColumnId,
        Func<TRow, int>? siblingGroup, bool sortRoots)
    {
        _tree = tree;
        _tieBreakColumnId = tieBreakColumnId;
        _siblingGroup = siblingGroup;
        _sortRoots = sortRoots;
        Columns = Validate(columns);
    }

    /// <summary>The columns in display order; callers do not change the array.</summary>
    internal TableColumn<TRow>[] Columns { get; private set; }

    /// <summary>The chosen sort, kept while its column is not shown.</summary>
    internal TableSort Sort { get; private set; } = TableSort.None;

    /// <summary>The sort in effect: the chosen one, or none while its column is missing, hidden or not sortable.</summary>
    internal TableSort EffectiveSort => SortColumn() is null ? TableSort.None : Sort;

    /// <summary>Finds a column by its identity.</summary>
    /// <param name="id">The column's identity.</param>
    /// <returns>The column, or null.</returns>
    internal TableColumn<TRow>? FindColumn(string id)
    {
        foreach (var column in Columns)
        {
            if (StringComparer.Ordinal.Equals(column.Id, id))
            {
                return column;
            }
        }

        return null;
    }

    /// <summary>The text of every shown text column, such as the name, folder or type, as BMT searches names and paths.</summary>
    /// <param name="row">A row.</param>
    /// <returns>The texts, read as they are enumerated.</returns>
    internal IEnumerable<string?> ColumnTexts(TRow row)
    {
        foreach (var column in Columns)
        {
            if (column.Visible && column.Kind == TableColumnKind.Text)
            {
                yield return column.GetText(row);
            }
        }
    }

    /// <summary>Replaces the columns, without a remount, and orders every list again.</summary>
    /// <param name="columns">The new columns in display order.</param>
    /// <exception cref="ArgumentException">A column is null or two columns share an identity.</exception>
    internal void SetColumns(IReadOnlyList<TableColumn<TRow>> columns)
    {
        Columns = Validate(columns);
        Invalidate();
    }

    /// <summary>Chooses a sort and orders every list again, even when the sort is unchanged.</summary>
    /// <param name="sort">The sort.</param>
    internal void SetSort(TableSort sort)
    {
        Sort = sort;
        Invalidate();
    }

    /// <summary>Forgets every ordered list, after a refresh or a change of sort or columns.</summary>
    internal void Invalidate()
    {
        _roots = null;
        _children.Clear();
    }

    /// <summary>
    ///     The roots in display order, or in source order when they are section headers; a new array after each change,
    ///     then the same one until the next.
    /// </summary>
    internal TRow[] Roots() => _roots ??= _sortRoots ? Order(_tree.Roots) : _tree.Roots.ToArray();

    /// <summary>A row's loaded children in display order; empty before they load.</summary>
    /// <param name="row">A known row.</param>
    internal TRow[] ChildrenOf(TRow row)
    {
        if (!_tree.IsLoaded(row))
        {
            return Array.Empty<TRow>();
        }

        if (!_children.TryGetValue(row, out var ordered))
        {
            ordered = Order(_tree.ChildrenOf(row));
            _children.Add(row, ordered);
        }

        return ordered;
    }

    /// <summary>Copies a column list, rejecting a null column or a repeated identity.</summary>
    /// <param name="columns">The supplied columns.</param>
    /// <returns>The copied columns.</returns>
    /// <exception cref="ArgumentException">A column is null or two columns share an identity.</exception>
    private static TableColumn<TRow>[] Validate(IReadOnlyList<TableColumn<TRow>> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var copy = new TableColumn<TRow>[columns.Count];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < copy.Length; index++)
        {
            var column = columns[index];
            if (column is null || !ids.Add(column.Id))
            {
                throw new ArgumentException("Each column is present and has its own identity.", nameof(columns));
            }

            copy[index] = column;
        }

        return copy;
    }

    /// <summary>The sorted column when the sort can apply: present, shown and sortable, as BMT's EffectiveFor.</summary>
    private TableColumn<TRow>? SortColumn() =>
        Sort.ColumnId is { } id && FindColumn(id) is { Visible: true, CanSort: true } column ? column : null;

    /// <summary>
    ///     Orders one sibling list by the sibling group, then the sort in effect, then the tie-break column, then the
    ///     source order.
    /// </summary>
    /// <param name="rows">Sibling rows in source order.</param>
    private TRow[] Order(IReadOnlyList<TRow> rows)
    {
        var tieBreak = _tieBreakColumnId is { } id ? FindColumn(id) : null;
        return TableValueOrder.Order(rows, SortColumn(), Sort.Ascending, tieBreak, _siblingGroup);
    }
}
