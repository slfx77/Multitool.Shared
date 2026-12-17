// SPDX-License-Identifier: 0BSD

using System.Collections.Specialized;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     Publishes a table's shown rows: it evaluates the ordered, filtered rows, gives each row object one lasting
///     <see cref="TableRow{TRow}" />, publishes each row's place, expander, check and status, and moves the shown list
///     to the result. A change made during a publication, or during a bulk change, is published once it ends.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
internal sealed class TablePublisher<TRow> where TRow : class
{
    private readonly Func<TableChecks<TRow>?> _checks;
    private readonly TableExpansionState<TRow> _expansion;
    private readonly TableOptions _options;
    private readonly Action _published;
    private readonly Action<NotifyCollectionChangedEventArgs> _raise;
    private readonly ITableRows<TRow> _rows;
    private readonly Func<IReadOnlyList<TRow>> _shown;
    private readonly TableRowTree<TRow> _tree;
    private readonly Dictionary<TRow, TableRow<TRow>> _wrappers = new(ReferenceEqualityComparer.Instance);
    private int _bulk;
    private bool _pending;
    private bool _rowsReplaced;
    private bool _stopped;

    /// <summary>Creates a publisher with nothing shown yet.</summary>
    /// <param name="tree">The known rows.</param>
    /// <param name="expansion">The expansion state.</param>
    /// <param name="rows">The application's rows, for expanders, checkability and status.</param>
    /// <param name="options">How the table behaves.</param>
    /// <param name="shown">Evaluates the rows to show, in display order.</param>
    /// <param name="checks">The usable checks, or null.</param>
    /// <param name="raise">Reports one step of the shown list to the list control.</param>
    /// <param name="published">Called after each publication.</param>
    internal TablePublisher(TableRowTree<TRow> tree, TableExpansionState<TRow> expansion, ITableRows<TRow> rows,
        TableOptions options, Func<IReadOnlyList<TRow>> shown, Func<TableChecks<TRow>?> checks,
        Action<NotifyCollectionChangedEventArgs> raise, Action published)
    {
        _tree = tree;
        _expansion = expansion;
        _rows = rows;
        _options = options;
        _shown = shown;
        _checks = checks;
        _raise = raise;
        _published = published;
    }

    /// <summary>The shown rows.</summary>
    internal TableRowList<TRow> ShownRows { get; } = new();

    /// <summary>Whether a publication is in progress.</summary>
    internal bool IsPublishing { get; private set; }

    /// <summary>The lasting row of an application row that has been shown, or null.</summary>
    /// <param name="item">An application row.</param>
    internal TableRow<TRow>? Find(TRow item) => _wrappers.GetValueOrDefault(item);

    /// <summary>
    ///     Whether the table expands this row and the rows adapter says it may have children: any row of a tree, and only
    ///     a section header, which is a root, in a list in sections.
    /// </summary>
    /// <param name="item">A row.</param>
    internal bool CanExpand(TRow item) => _options.Expansion switch
    {
        TableExpansion.Rows => _rows.CanExpand(item),
        TableExpansion.Groups => _tree.Contains(item) && _tree.ParentOf(item) is null && _rows.CanExpand(item),
        _ => false
    };

    /// <summary>Stops publishing for good, when the table is disposed.</summary>
    internal void Stop() => _stopped = true;

    /// <summary>Notes that a refresh replaced the rows, so rows no longer known are forgotten at the next publication.</summary>
    internal void MarkRowsReplaced() => _rowsReplaced = true;

    /// <summary>Starts a change whose publications wait until it ends.</summary>
    internal void BeginBulk() => _bulk++;

    /// <summary>Ends a bulk change and publishes what it deferred.</summary>
    internal void EndBulk()
    {
        _bulk--;
        if (_bulk == 0 && _pending)
        {
            Publish();
        }
    }

    /// <summary>Publishes the shown rows now, or after the current publication or bulk change ends.</summary>
    internal void Publish()
    {
        if (_stopped)
        {
            return;
        }

        if (_bulk > 0 || IsPublishing)
        {
            _pending = true;
            return;
        }

        IsPublishing = true;
        try
        {
            do
            {
                _pending = false;
                PublishOnce();
            } while (_pending && !_stopped);
        }
        finally
        {
            IsPublishing = false;
        }

        if (!_stopped)
        {
            _published();
        }
    }

    /// <summary>Reads every shown row's expander, check and status again, without ordering or filtering.</summary>
    internal void RefreshRowStates()
    {
        var checks = _checks();
        foreach (var row in ShownRows.View.ToArray())
        {
            UpdateRow(row, checks);
        }
    }

    /// <summary>Reads every shown row's check again.</summary>
    internal void RefreshCheckStates()
    {
        var checks = _checks();
        foreach (var row in ShownRows.View.ToArray())
        {
            UpdateCheck(row, checks);
        }
    }

    /// <summary>Evaluates, wraps and updates the rows, then moves the shown list to them.</summary>
    private void PublishOnce()
    {
        var checks = _checks();
        _ = checks?.Current();
        var shown = _shown();
        var desired = new TableRow<TRow>[shown.Count];
        for (var index = 0; index < desired.Length; index++)
        {
            var item = shown[index];
            if (!_wrappers.TryGetValue(item, out var row))
            {
                row = new TableRow<TRow>(item);
                _wrappers.Add(item, row);
            }

            UpdateRow(row, checks);
            desired[index] = row;
        }

        ForgetDroppedRows();
        ShownRows.Publish(desired, _raise);
    }

    /// <summary>After a refresh, forgets the row objects the tree no longer knows.</summary>
    private void ForgetDroppedRows()
    {
        if (!_rowsReplaced)
        {
            return;
        }

        _rowsReplaced = false;
        foreach (var item in _wrappers.Keys.Where(item => !_tree.Contains(item)).ToArray())
        {
            _wrappers.Remove(item);
        }
    }

    /// <summary>Publishes one row's place, expander, check and status.</summary>
    /// <param name="row">A shown row.</param>
    /// <param name="checks">The usable checks, or null.</param>
    private void UpdateRow(TableRow<TRow> row, TableChecks<TRow>? checks)
    {
        var item = row.Item;
        var canExpand = CanExpand(item) && !(_tree.IsLoaded(item) && _tree.ChildrenOf(item).Count == 0);
        row.UpdateShape(_tree.DepthOf(item), canExpand, canExpand && _expansion.IsExpanded(item),
            _expansion.IsLoading(item));
        UpdateCheck(row, checks);
        row.UpdateStatus(_rows.Status(item));
    }

    /// <summary>Publishes one row's check; without usable checks the row cannot be checked.</summary>
    /// <param name="row">A shown row.</param>
    /// <param name="checks">The usable checks, or null.</param>
    private void UpdateCheck(TableRow<TRow> row, TableChecks<TRow>? checks)
    {
        var item = row.Item;
        if (checks is not null && checks.Contains(item))
        {
            row.UpdateCheck(_rows.CanCheck(item), checks.GetState(item), _rows.CheckBlockedReason(item));
            return;
        }

        row.UpdateCheck(false, false, null);
    }
}
