// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     The rows a table shows, and the notifications that move a list control from one set of rows to the next.
///     Expanding, collapsing or filtering keeps the order of the rows that stay, so those changes are sent as
///     single-row removals and insertions, and a row control's container and selection survive them. A new order, or
///     more than <see cref="IncrementalLimit" /> changed rows, is sent as one reset.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
internal sealed class TableRowList<TRow> where TRow : class
{
    /// <summary>The most single-row notifications one publication sends before it sends a reset instead.</summary>
    internal const int IncrementalLimit = 256;

    private readonly List<TableRow<TRow>> _items = [];

    /// <summary>Creates an empty list.</summary>
    internal TableRowList()
    {
        View = _items.AsReadOnly();
    }

    /// <summary>A read-only view of the shown rows that follows every publication.</summary>
    internal ReadOnlyCollection<TableRow<TRow>> View { get; }

    /// <summary>The number of shown rows.</summary>
    internal int Count => _items.Count;

    /// <summary>The shown row at an index.</summary>
    /// <param name="index">A zero-based index.</param>
    internal TableRow<TRow> this[int index] => _items[index];

    /// <summary>The index of a shown row, or -1.</summary>
    /// <param name="row">A row.</param>
    internal int IndexOf(TableRow<TRow> row) => _items.IndexOf(row);

    /// <summary>Makes the shown rows the desired rows and reports each step; the list is current when a step is reported.</summary>
    /// <param name="desired">The rows to show, each once, in display order.</param>
    /// <param name="raise">Reports one change to the list control.</param>
    internal void Publish(TableRow<TRow>[] desired, Action<NotifyCollectionChangedEventArgs> raise)
    {
        if (SameRows(desired))
        {
            return;
        }

        var shown = new HashSet<TableRow<TRow>>(desired);
        var current = new HashSet<TableRow<TRow>>(_items);
        if (!KeepsOrder(desired, shown, current, out var changes) || changes > IncrementalLimit)
        {
            _items.Clear();
            _items.AddRange(desired);
            raise(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            return;
        }

        for (var index = _items.Count - 1; index >= 0; index--)
        {
            var row = _items[index];
            if (shown.Contains(row))
            {
                continue;
            }

            _items.RemoveAt(index);
            raise(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, row, index));
        }

        for (var index = 0; index < desired.Length; index++)
        {
            var row = desired[index];
            if (current.Contains(row))
            {
                continue;
            }

            _items.Insert(index, row);
            raise(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, row, index));
        }
    }

    /// <summary>Whether the desired rows are the shown rows in the same order.</summary>
    /// <param name="desired">The rows to show.</param>
    private bool SameRows(TableRow<TRow>[] desired)
    {
        if (desired.Length != _items.Count)
        {
            return false;
        }

        for (var index = 0; index < desired.Length; index++)
        {
            if (!ReferenceEquals(desired[index], _items[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether the rows that stay keep their order, and how many rows come or go.</summary>
    /// <param name="desired">The rows to show.</param>
    /// <param name="shown">The desired rows as a set.</param>
    /// <param name="current">The shown rows as a set.</param>
    /// <param name="changes">Receives the number of removed and inserted rows.</param>
    private bool KeepsOrder(TableRow<TRow>[] desired, HashSet<TableRow<TRow>> shown,
        HashSet<TableRow<TRow>> current, out int changes)
    {
        changes = 0;
        var next = 0;
        foreach (var row in desired)
        {
            if (!current.Contains(row))
            {
                changes++;
                continue;
            }

            while (next < _items.Count && !shown.Contains(_items[next]))
            {
                changes++;
                next++;
            }

            if (next >= _items.Count || !ReferenceEquals(_items[next], row))
            {
                return false;
            }

            next++;
        }

        for (; next < _items.Count; next++)
        {
            if (shown.Contains(_items[next]))
            {
                return false;
            }

            changes++;
        }

        return true;
    }
}
