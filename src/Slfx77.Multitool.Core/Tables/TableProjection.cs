// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     The rows a table shows, in display order. It takes the application's rows of any depth; sorts each sibling list
///     with unknown values last in both directions and children kept under their parent; filters by search, type and
///     predicate, keeping the ancestors of matches; expands and collapses rows, loading children on first expansion; and
///     checks rows through <see cref="TableChecks{TRow}" />. A list control binds to it as its items, each a
///     <see cref="TableRow{TRow}" />. It takes over the role of the Presentation SortedTableView for tables.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference; each occurs once in the tree.</typeparam>
/// <remarks>
///     Use on one presentation thread whose synchronization context runs continuations there; the rows adapter raises
///     <see cref="ITableRows{TRow}.RowsChanged" /> there too. A change made while the projection publishes is published
///     right after. One projection serves one source opening: for a new source, create a new projection. After
///     <see cref="Dispose" />, every command throws <see cref="ObjectDisposedException" />.
/// </remarks>
[SuppressMessage("Design", "CA1010:Generic interface should also be implemented",
    Justification =
        "WinUI item controls bind this non-generic IList with INotifyCollectionChanged; a generic list interface would change the projected collection contract, as for SortedTableView.")]
public sealed class TableProjection<TRow> : IList, INotifyCollectionChanged, IDisposable where TRow : class
{
    private readonly TableCheckAttachment<TRow> _checks;
    private readonly TableExpansionCommands<TRow> _commands;
    private readonly TableExpansionState<TRow> _expansion;
    private readonly TableRowFilter<TRow> _filter;
    private readonly TableRowOrder<TRow> _order;
    private readonly TablePublisher<TRow> _publisher;
    private readonly ITableRows<TRow> _rows;
    private readonly Func<TRow, IEnumerable<string?>>? _searchFields;
    private readonly TableRowTree<TRow> _tree = new();
    private bool _disposed;

    /// <summary>Shows the roots of the rows in the options' default sort, with nothing expanded, filtered or checked.</summary>
    /// <param name="columns">The columns in display order.</param>
    /// <param name="rows">The application's rows; the projection follows its <see cref="ITableRows{TRow}.RowsChanged" />.</param>
    /// <param name="options">How the table behaves.</param>
    /// <param name="searchFields">A row's searchable texts, or null to search the text of every shown text column.</param>
    /// <param name="siblingGroup">
    ///     A row's group among its siblings, lower groups first in both sort directions, such as folders before files;
    ///     null keeps one group.
    /// </param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">Two columns share an identity, or a root is null or occurs twice.</exception>
    public TableProjection(IReadOnlyList<TableColumn<TRow>> columns, ITableRows<TRow> rows, TableOptions options,
        Func<TRow, IEnumerable<string?>>? searchFields = null, Func<TRow, int>? siblingGroup = null)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(options);
        _rows = rows;
        Options = options;
        _searchFields = searchFields;
        _order = new TableRowOrder<TRow>(_tree, columns, options.TieBreakColumnId, siblingGroup,
            options.Expansion != TableExpansion.Groups);
        _order.SetSort(options.DefaultSort);
        _tree.ReplaceRoots(rows.Roots);
        _expansion = new TableExpansionState<TRow>(rows, _tree, RequestPublish, ReportLoadFailed);
        _filter = new TableRowFilter<TRow>(_tree, SearchFields, ChildrenShown, _expansion.IsExpanded, RequestPublish);
        _publisher = new TablePublisher<TRow>(_tree, _expansion, rows, options, EvaluateShownRows, UsableChecks,
            RaiseCollectionChanged, RaiseProjectionChanged);
        _commands = new TableExpansionCommands<TRow>(_tree, _expansion, _publisher);
        _checks = new TableCheckAttachment<TRow>(options.Checks, _tree, rows, _publisher);
        rows.RowsChanged += Rows_RowsChanged;
        _publisher.Publish();
    }

    /// <summary>How the table behaves.</summary>
    public TableOptions Options { get; }

    /// <summary>The columns in display order.</summary>
    public IReadOnlyList<TableColumn<TRow>> Columns => _order.Columns;

    /// <summary>The chosen sort, kept while its column is not shown.</summary>
    public TableSort Sort => _order.Sort;

    /// <summary>The sort in effect: the chosen one, or none while its column is missing, hidden or not sortable.</summary>
    public TableSort EffectiveSort => _order.EffectiveSort;

    /// <summary>The search text.</summary>
    public string Query => _filter.Query;

    /// <summary>Whether a search that is not blank, the predicate or a type selection that leaves a type out narrows the rows.</summary>
    public bool IsFiltered => _filter.IsActive;

    /// <summary>The attached checks, or null before <see cref="AttachChecks" />.</summary>
    public TableChecks<TRow>? Checks => _checks.Checks;

    /// <summary>The shown rows in display order; the same view follows every publication.</summary>
    public IReadOnlyList<TableRow<TRow>> Rows => _publisher.ShownRows.View;

    /// <summary>The number of rows the table knows: the roots and every loaded child, shown or not.</summary>
    public int KnownRowCount => _tree.Count;

    /// <summary>Whether the projection is publishing; a selection change seen meanwhile follows from the publication.</summary>
    public bool IsUpdating => _publisher.IsPublishing;

    /// <summary>The number of shown rows.</summary>
    public int Count => _publisher.ShownRows.Count;

    /// <summary>Always true: the rows change only through the projection's own methods.</summary>
    public bool IsReadOnly => true;

    /// <summary>Always true: the list cannot be changed through <see cref="IList" />.</summary>
    public bool IsFixedSize => true;

    /// <summary>Always false: use the projection on its presentation thread.</summary>
    public bool IsSynchronized => false;

    /// <summary>A token kept for <see cref="ICollection" />; the projection takes no lock.</summary>
    public object SyncRoot { get; } = new();

    /// <summary>The shown <see cref="TableRow{TRow}" /> at an index; setting is not supported.</summary>
    /// <param name="index">A zero-based index.</param>
    /// <exception cref="NotSupportedException">A value is set.</exception>
    public object? this[int index]
    {
        get => _publisher.ShownRows[index];
        set => throw new NotSupportedException();
    }

    /// <summary>Raised on the presentation thread for each step of a publication: a removal, an insertion or a reset.</summary>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>Raised after a publication finished and <see cref="IsUpdating" /> is false, for restoring a selection.</summary>
    public event EventHandler? ProjectionChanged;

    /// <summary>Raised after a row's children failed to load; the row has collapsed.</summary>
    public event EventHandler<TableLoadFailedEventArgs<TRow>>? LoadFailed;

    /// <summary>The shown row at an index.</summary>
    /// <param name="index">A zero-based index.</param>
    public TableRow<TRow> RowAt(int index) => _publisher.ShownRows[index];

    /// <summary>The shown index of an application row, or -1 when it is not shown.</summary>
    /// <param name="item">An application row.</param>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public int IndexOfItem(TRow item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _publisher.Find(item) is { } row ? _publisher.ShownRows.IndexOf(row) : -1;
    }

    /// <summary>Whether the table knows a row: a root or a loaded child, shown or hidden by a filter or a collapse.</summary>
    /// <param name="item">An application row.</param>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public bool IsKnown(TRow item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _tree.Contains(item);
    }

    /// <summary>A known row's parent, or null for a root or an unknown row.</summary>
    /// <param name="item">An application row.</param>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public TRow? ParentOf(TRow item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _tree.ParentOf(item);
    }

    /// <summary>Whether a row is expanded.</summary>
    /// <param name="item">An application row.</param>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public bool IsExpanded(TRow item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _expansion.IsExpanded(item);
    }

    /// <summary>Replaces the columns without a remount; the chosen sort applies again once its column is shown.</summary>
    /// <param name="columns">The new columns in display order.</param>
    /// <exception cref="ArgumentNullException">The list is null.</exception>
    /// <exception cref="ArgumentException">A column is null or two columns share an identity.</exception>
    public void SetColumns(IReadOnlyList<TableColumn<TRow>> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _order.SetColumns(columns);
        _publisher.Publish();
    }

    /// <summary>Chooses a sort and applies it, even when unchanged, so values that loaded since then take effect.</summary>
    /// <param name="sort">The sort; a column this table does not show keeps the source order until it is shown.</param>
    /// <exception cref="ArgumentException">The sort names a blank column.</exception>
    public void SetSort(TableSort sort)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (sort.ColumnId is { } id && string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("A sorted column has an identity.", nameof(sort));
        }

        _order.SetSort(sort);
        _publisher.Publish();
    }

    /// <summary>Applies a header activation: the sorted column reverses, another column sorts ascending.</summary>
    /// <param name="columnId">The activated column.</param>
    /// <returns>The sort now in effect.</returns>
    /// <exception cref="ArgumentException">The column is blank, missing, hidden or not sortable.</exception>
    public TableSort ToggleSort(string columnId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnId);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_order.FindColumn(columnId) is not { Visible: true, CanSort: true })
        {
            throw new ArgumentException("Only a shown, sortable column sorts.", nameof(columnId));
        }

        var sort = _order.EffectiveSort.Toggle(columnId);
        SetSort(sort);
        return sort;
    }

    /// <summary>Sets the search text: rows with a field containing it, ignoring case, with their ancestors and descendants.</summary>
    /// <param name="query">The search text; empty or white space shows every row.</param>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public void SetSearch(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_filter.SetSearch(query))
        {
            _publisher.Publish();
        }
    }

    /// <summary>Sets the application's own row filter, such as "Readable only"; ancestors of eligible rows stay as context.</summary>
    /// <param name="predicate">Whether a row is eligible, or null for every row.</param>
    public void SetPredicate(Predicate<TRow>? predicate)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _filter.SetPredicate(predicate);
        _publisher.Publish();
    }

    /// <summary>
    ///     Follows the Filters type selection: rows of unchosen types are hidden, and so is a row without a type, such as
    ///     a folder, when no loaded row below it has a chosen type; one whose children have not loaded stays.
    /// </summary>
    /// <param name="types">The type selection, or null to stop filtering by type.</param>
    /// <param name="typeIdOf">A row's type identity, or null when <paramref name="types" /> is null.</param>
    /// <exception cref="ArgumentException">Only one of the two arguments is null.</exception>
    public void SetTypeFilter(BrowserTypeFilterSelection? types, Func<TRow, string?>? typeIdOf)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if ((types is null) != (typeIdOf is null))
        {
            throw new ArgumentException("A type filter needs both the selection and the rows' types.", nameof(typeIdOf));
        }

        _filter.SetTypeFilter(types, typeIdOf);
        _publisher.Publish();
    }

    /// <summary>Expands a row, loading its children the first time; rows below it that were expanded expand again.</summary>
    /// <param name="item">A known row.</param>
    /// <returns>Whether the row is expanded with its children once loading ends; false when it cannot expand.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    /// <exception cref="ArgumentException">The table does not know the row.</exception>
    public Task<bool> ExpandAsync(TRow item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_tree.Contains(item))
        {
            throw new ArgumentException("The table does not know this row.", nameof(item));
        }

        return _publisher.CanExpand(item) ? _commands.ExpandAsync(item) : Task.FromResult(false);
    }

    /// <summary>Collapses a row; its loaded children are kept, so expanding it again loads nothing.</summary>
    /// <param name="item">An application row.</param>
    /// <returns>Whether the row was expanded.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public bool Collapse(TRow item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_expansion.Collapse(item))
        {
            return false;
        }

        _publisher.Publish();
        return true;
    }

    /// <summary>The row command and the Left/Right keys: collapses an expanded row, expands a collapsed one.</summary>
    /// <param name="item">A known row.</param>
    /// <returns>Whether the row is expanded afterwards.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    /// <exception cref="ArgumentException">The table does not know the row.</exception>
    public Task<bool> ToggleExpansionAsync(TRow item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!_expansion.IsExpanded(item))
        {
            return ExpandAsync(item);
        }

        Collapse(item);
        return Task.FromResult(false);
    }

    /// <summary>
    ///     Expand all: expands every expandable row at every depth, loading children as it goes. Rows that load at once
    ///     publish together; each slower load publishes when it ends, so the rows appear as they arrive.
    /// </summary>
    /// <param name="cancellationToken">
    ///     Stops expanding further rows; rows already expanded stay expanded, and rows not reached stay collapsed.
    /// </param>
    /// <returns>Completion once every row is expanded.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task ExpandAllAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _commands.ExpandAllAsync(cancellationToken);
    }

    /// <summary>Collapse all: collapses every row; loaded children are kept.</summary>
    public void CollapseAll()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _expansion.CollapseAll();
        _publisher.Publish();
    }

    /// <summary>
    ///     Reads the roots again and forgets loaded children, keeping expansion: expanded rows load their children again
    ///     and show expanded. Called on <see cref="ITableRows{TRow}.RowsChanged" />.
    /// </summary>
    /// <exception cref="ArgumentException">A root is null or occurs twice; nothing changes.</exception>
    public void Refresh()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var known = _tree.KnownRows();
        _tree.ReplaceRoots(_rows.Roots);
        _publisher.BeginBulk();
        try
        {
            _expansion.Restart(known);
            _order.Invalidate();
            _publisher.MarkRowsReplaced();
            _commands.ReloadExpanded();
            _publisher.Publish();
        }
        finally
        {
            _publisher.EndBulk();
        }
    }

    /// <summary>Reads every shown row's expander, check and status from the rows adapter again, without sorting.</summary>
    public void RefreshRowStates()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _publisher.RefreshRowStates();
    }

    /// <summary>
    ///     Attaches check boxes for a source opening, replacing any attached before. Every known row starts unchecked;
    ///     rows that load later join the checks.
    /// </summary>
    /// <param name="snapshot">The source opening the rows belong to.</param>
    /// <param name="exportIdentity">A row's export identity, or null for a row nothing is exported for.</param>
    /// <returns>The checks.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">Two rows have the same export identity, or an identity is foreign.</exception>
    /// <exception cref="InvalidOperationException">The table has no checks, or the opening was retired.</exception>
    public TableChecks<TRow> AttachChecks(BrowserSnapshot snapshot, Func<TRow, AssetReference?> exportIdentity)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(exportIdentity);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Options.Checks == TableCheckMode.None)
        {
            throw new InvalidOperationException("This table has no check boxes.");
        }

        return _checks.Attach(snapshot, exportIdentity);
    }

    /// <summary>Removes the check boxes; shown rows cannot be checked until checks are attached again.</summary>
    public void DetachChecks() => _checks.Detach();

    /// <summary>Stops following the rows, the type selection and the checks, and cancels every load.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _rows.RowsChanged -= Rows_RowsChanged;
        _checks.Stop();
        _publisher.Stop();
        _expansion.Dispose();
        _filter.Dispose();
    }

    /// <summary>Whether this <see cref="TableRow{TRow}" /> is shown.</summary>
    /// <param name="value">A value.</param>
    public bool Contains(object? value) => IndexOf(value) >= 0;

    /// <summary>The index of a shown <see cref="TableRow{TRow}" />, or -1.</summary>
    /// <param name="value">A value.</param>
    public int IndexOf(object? value) => value is TableRow<TRow> row ? _publisher.ShownRows.IndexOf(row) : -1;

    /// <summary>Copies the shown rows into an array.</summary>
    /// <param name="array">The destination.</param>
    /// <param name="index">The first destination index.</param>
    public void CopyTo(Array array, int index) => ((ICollection)_publisher.ShownRows.View).CopyTo(array, index);

    /// <summary>Enumerates the shown rows.</summary>
    public IEnumerator GetEnumerator() => _publisher.ShownRows.View.GetEnumerator();

    /// <summary>Not supported: the projection is read-only.</summary>
    /// <param name="value">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public int Add(object? value) => throw new NotSupportedException();

    /// <summary>Not supported: the projection is read-only.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Clear() => throw new NotSupportedException();

    /// <summary>Not supported: the projection is read-only.</summary>
    /// <param name="index">Unused.</param>
    /// <param name="value">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Insert(int index, object? value) => throw new NotSupportedException();

    /// <summary>Not supported: the projection is read-only.</summary>
    /// <param name="value">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Remove(object? value) => throw new NotSupportedException();

    /// <summary>Not supported: the projection is read-only.</summary>
    /// <param name="index">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void RemoveAt(int index) => throw new NotSupportedException();

    /// <summary>The attached checks while their source opening is current.</summary>
    private TableChecks<TRow>? UsableChecks() => _checks.Usable;

    /// <summary>Publishes after an expansion, a load or a type selection changed what the table shows.</summary>
    private void RequestPublish() => _publisher.Publish();

    /// <summary>The rows to show: the ordered roots through the filters.</summary>
    private IReadOnlyList<TRow> EvaluateShownRows() => _filter.Evaluate(_order.Roots());

    /// <summary>Reports one step of a publication to the list control.</summary>
    /// <param name="args">The step.</param>
    private void RaiseCollectionChanged(NotifyCollectionChangedEventArgs args) => CollectionChanged?.Invoke(this, args);

    /// <summary>Reports a finished publication.</summary>
    private void RaiseProjectionChanged() => ProjectionChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>The children the filter may show under a row: none in a flat list.</summary>
    /// <param name="item">A row.</param>
    private IReadOnlyList<TRow> ChildrenShown(TRow item) =>
        Options.Expansion == TableExpansion.None ? Array.Empty<TRow>() : _order.ChildrenOf(item);

    /// <summary>A row's searchable texts: the application's, or the text of every shown text column.</summary>
    /// <param name="item">A row.</param>
    private IEnumerable<string?> SearchFields(TRow item) => _searchFields?.Invoke(item) ?? _order.ColumnTexts(item);

    /// <summary>Reports a failed load.</summary>
    /// <param name="item">The row whose children failed to load.</param>
    /// <param name="error">The failure.</param>
    private void ReportLoadFailed(TRow item, Exception error)
    {
        LoadFailed?.Invoke(this, new TableLoadFailedEventArgs<TRow>(item, error));
    }

    /// <summary>Refreshes after the rows adapter reported changed rows.</summary>
    /// <param name="sender">The rows adapter.</param>
    /// <param name="args">Unused.</param>
    private void Rows_RowsChanged(object? sender, EventArgs args)
    {
        if (!_disposed)
        {
            Refresh();
        }
    }
}
