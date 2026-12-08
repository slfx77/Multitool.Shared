// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     One source's rows shown in an <see cref="ItemTable" />: the projection that sorts and filters them, the column
///     set, the sort, the selected row, the checks and the row events, typed by the application's row.
///     <see cref="ItemTable.Bind{TRow}" /> creates it; disposing it, or binding the table again, empties the table.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
/// <remarks>
///     Search, type and predicate filters go to <see cref="Projection" /> directly. Columns, the sort and the checks go
///     through this binding, which keeps the header, rows and check-all box in step with them. Use on the UI thread.
/// </remarks>
public sealed class ItemTableBinding<TRow> : IDisposable where TRow : class
{
    private readonly ItemTableCheckCells<TRow> _checks;
    private readonly ItemTableColumns<TRow> _columns;
    private readonly ItemTableCopy<TRow> _copy;
    private readonly ItemTableRowFactory<TRow> _factory;
    private readonly ThumbnailGallery _gallery;
    private readonly ItemTableHeader<TRow> _header;
    private readonly ItemTableRowLayout _layout;
    private readonly ITableRows<TRow> _rows;
    private readonly ItemTableSelection<TRow> _selection;
    private readonly ItemTable _table;
    private readonly Dictionary<string, DataTemplate> _templates;
    private TableColumn<TRow>[] _all;
    private bool _autoFitPending;
    private bool _disposed;
    private bool _syncQueued;

    /// <summary>Shows the rows in the table's gallery; called by <see cref="ItemTable.Bind{TRow}" /> after validation.</summary>
    internal ItemTableBinding(ItemTable table, ThumbnailGallery gallery, ItemTableStyles styles,
        IReadOnlyList<TableColumn<TRow>> columns, ITableRows<TRow> rows, TableOptions options,
        LocalizationController localization, Dictionary<string, DataTemplate> templates,
        Func<TRow, IEnumerable<string?>>? searchFields, Func<TRow, int>? siblingGroup)
    {
        _table = table;
        _gallery = gallery;
        _rows = rows;
        _templates = templates;
        _all = columns.ToArray();
        Projection = new TableProjection<TRow>(columns, rows, options, searchFields, siblingGroup);
        var prefix = AutomationProperties.GetAutomationId(table) is { Length: > 0 } id ? id : "Table";
        _checks = new ItemTableCheckCells<TRow>(Projection, options.CheckAll, styles, localization, prefix);
        _header = new ItemTableHeader<TRow>(styles, localization, _checks, ToggleSort, prefix);
        _columns = new ItemTableColumns<TRow>(_header.Strip, localization);
        _factory = new ItemTableRowFactory<TRow>(styles, templates, _checks, prefix);
        _layout = new ItemTableRowLayout(gallery, _header.Strip);
        _selection = new ItemTableSelection<TRow>(gallery.ItemsView, Projection, options.Selection, IsKnown,
            RaiseSelectionChanged, () => ItemActivated is not null, RaiseItemActivated);
        _copy = new ItemTableCopy<TRow>(gallery.ItemsView, Projection, () => _factory.Columns, localization, prefix,
            () => !_disposed);

        gallery.ListItemTemplate = styles.RowTemplate;
        gallery.ListHeader = _header.Strip;
        gallery.ViewMode = BrowserViewMode.List;
        AutomationProperties.SetAutomationId(gallery.ItemsView, prefix + ".Rows");
        ApplyColumns(columns);
        _columns.Changed += Columns_Changed;
        _columns.FitRequested += Columns_FitRequested;
        _header.Strip.SizeChanged += Header_SizeChanged;
        gallery.ItemsView.ContainerContentChanging += Rows_ContainerContentChanging;
        Projection.ProjectionChanged += Projection_ProjectionChanged;
        _selection.Attach();
        _copy.Attach();
        table.Adopt(this, ShowRow, RowLoaded);
        _selection.Guard(() => gallery.ItemsView.ItemsSource = Projection);
        _header.ShowSort(Projection.EffectiveSort);
        _checks.RefreshHeader();
    }

    /// <summary>The shown rows: search with <c>SetSearch</c>, filter with <c>SetPredicate</c> and <c>SetTypeFilter</c>.</summary>
    public TableProjection<TRow> Projection { get; }

    /// <summary>The sort in effect: the chosen one, or none while its column is not shown.</summary>
    public TableSort Sort => Projection.EffectiveSort;

    /// <summary>The attached checks, or null before <see cref="AttachChecks" />.</summary>
    public TableChecks<TRow>? Checks => Projection.Checks;

    /// <summary>
    ///     The selected row, kept while a filter hides it; null for none. Setting it selects the row without a
    ///     notification; with <see cref="TableSelection.None" /> it stays null.
    /// </summary>
    public TRow? SelectedItem
    {
        get => _selection.Selected;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _selection.Select(value);
        }
    }

    /// <summary>Raised when the user selects a row or clears the selection, or when the source drops the selected row (null).</summary>
    public event EventHandler<TRow?>? SelectionChanged;

    /// <summary>Raised for a double-click, double-tap or Enter on a row, outside its check box and buttons.</summary>
    public event EventHandler<TRow>? ItemActivated;

    /// <summary>Raised after a header activation changed the sort, with the sort now in effect, for the application to keep.</summary>
    public event EventHandler<TableSort>? SortChanged;

    /// <summary>Applies a sort from code, such as a restored one, without <see cref="SortChanged" />.</summary>
    /// <param name="sort">The sort; a column the table does not show keeps the source order until it is shown.</param>
    /// <exception cref="ArgumentException">The sort names a blank column.</exception>
    public void SetSort(TableSort sort)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Projection.SetSort(sort);
        _header.ShowSort(Projection.EffectiveSort);
    }

    /// <summary>
    ///     Attaches check boxes for a source opening; every row starts unchecked and the check-all box follows them.
    ///     Attach through this binding rather than the projection, so the header box follows.
    /// </summary>
    /// <param name="snapshot">The source opening the rows belong to.</param>
    /// <param name="exportIdentity">A row's export identity, or null for a row nothing is exported for.</param>
    /// <returns>The checks: Select all, Select none and the checked rows.</returns>
    /// <exception cref="InvalidOperationException">The table has no checks, or the opening was retired.</exception>
    public TableChecks<TRow> AttachChecks(BrowserSnapshot snapshot, Func<TRow, AssetReference?> exportIdentity)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(exportIdentity);
        return _checks.Attach(snapshot, exportIdentity);
    }

    /// <summary>Removes the check boxes' checks; the boxes hide until checks are attached again, as BMT's do.</summary>
    public void DetachChecks()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _checks.Detach();
    }

    /// <summary>
    ///     Replaces the columns without a remount, such as when the source or scope changes which columns it can fill.
    ///     An equal column set changes nothing, as in BMT's Details list. A width the user dragged or fitted is kept for
    ///     a column that stays; the chosen sort applies again once its column is shown.
    /// </summary>
    /// <param name="columns">The columns in display order, hidden ones included.</param>
    /// <exception cref="ArgumentException">The columns break a rule of <see cref="ItemTable.Bind{TRow}" />.</exception>
    /// <exception cref="NotSupportedException">A column is a status or icon column.</exception>
    public void SetColumns(IReadOnlyList<TableColumn<TRow>> columns)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(columns);
        if (columns.SequenceEqual(_all))
        {
            return;
        }

        ItemTableRowFactory<TRow>.Validate(columns, Projection.Options, _templates);
        Projection.SetColumns(columns);
        _all = columns.ToArray();
        ApplyColumns(columns);
    }

    /// <summary>Shows or hides one column, keeping the others and their widths.</summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="visible">Whether it is shown.</param>
    /// <exception cref="ArgumentException">The table has no such column.</exception>
    public void SetColumnVisible(string columnId, bool visible)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnId);
        var index = IndexOf(columnId);
        if (_all[index].Visible == visible)
        {
            return;
        }

        var columns = _all.ToArray();
        columns[index] = columns[index] with { Visible = visible };
        SetColumns(columns);
    }

    /// <summary>Replaces a custom column's cell template; shown rows are drawn with it at once.</summary>
    /// <param name="columnId">A custom column's identity.</param>
    /// <param name="template">The template; its data is the application's row.</param>
    /// <exception cref="ArgumentException">The table has no such custom column.</exception>
    public void SetCellTemplate(string columnId, DataTemplate template)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(columnId);
        ArgumentNullException.ThrowIfNull(template);
        if (_all[IndexOf(columnId)].Kind != TableColumnKind.Custom)
        {
            throw new ArgumentException("Only a custom column has a cell template.", nameof(columnId));
        }

        _templates[columnId] = template;
        _factory.Invalidate();
        Synchronize(refill: false);
    }

    /// <summary>Reads every shown cell again, for rows whose values changed without a property notification.</summary>
    public void RefreshCells()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Synchronize(refill: true);
    }

    /// <summary>Empties the table and disposes the projection. Repeated disposal is harmless.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _table.Release(this);
        Projection.ProjectionChanged -= Projection_ProjectionChanged;
        _gallery.ItemsView.ContainerContentChanging -= Rows_ContainerContentChanging;
        _header.Strip.SizeChanged -= Header_SizeChanged;
        _columns.Changed -= Columns_Changed;
        _columns.FitRequested -= Columns_FitRequested;
        _columns.Stop();
        _copy.Detach();
        _checks.Stop();
        _header.Clear();
        foreach (var (_, row) in _layout.RealizedRows())
        {
            _factory.Release(row);
        }

        _selection.Detach();
        _selection.Guard(() => _gallery.ItemsView.ItemsSource = null);
        if (!_gallery.IsDisposed)
        {
            _gallery.ListHeader = null;
            _gallery.ListItemTemplate = null;
        }

        Projection.Dispose();
        SelectionChanged = null;
        ItemActivated = null;
        SortChanged = null;
    }

    /// <summary>Lays the header and rows out for a column set and fits its automatic columns once rows show.</summary>
    /// <param name="columns">The columns, hidden ones included.</param>
    private void ApplyColumns(IReadOnlyList<TableColumn<TRow>> columns)
    {
        var shown = columns.Where(column => column.Visible).ToArray();
        _columns.Apply(shown, _header.Prefix);
        _header.Build(shown);
        _factory.SetSchema(shown);
        _autoFitPending = _columns.AutoColumns().Count > 0;
        _header.ShowSort(Projection.EffectiveSort);
        _checks.RefreshHeader();
        Synchronize(refill: false);
    }

    /// <summary>The index of a column by identity.</summary>
    /// <param name="columnId">The identity.</param>
    /// <exception cref="ArgumentException">The table has no such column.</exception>
    private int IndexOf(string columnId)
    {
        for (var index = 0; index < _all.Length; index++)
        {
            if (StringComparer.Ordinal.Equals(_all[index].Id, columnId))
            {
                return index;
            }
        }

        throw new ArgumentException($"The table has no column {columnId}.", nameof(columnId));
    }

    /// <summary>Whether the source still has a row: in a flat list, whether it is one of the roots.</summary>
    /// <param name="item">The application's row.</param>
    private bool IsKnown(TRow item)
    {
        foreach (var root in _rows.Roots)
        {
            if (ReferenceEquals(root, item))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Applies a header activation and reports the new sort.</summary>
    /// <param name="columnId">The activated column.</param>
    private void ToggleSort(string columnId)
    {
        if (_disposed)
        {
            return;
        }

        var sort = Projection.ToggleSort(columnId);
        _header.ShowSort(Projection.EffectiveSort);
        SortChanged?.Invoke(this, sort);
    }

    /// <summary>
    ///     Fits a column to the header cell, the realized cells and, unless the table measures only realized rows
    ///     (<see cref="ItemTable.MeasuresUnrealizedRows" />), the text of every shown row.
    /// </summary>
    /// <param name="index">The column.</param>
    /// <param name="remember">Whether the width is kept as the user's choice.</param>
    private void FitColumn(int index, bool remember)
    {
        var width = Math.Max(_header.MeasureCell(index), _layout.MeasureColumn(index));
        if (_gallery.MeasuresUnrealizedRows)
        {
            width = Math.Max(width, _factory.MeasureTexts(index, Projection.Rows));
        }

        _columns.Fit(index, width, remember);
    }

    /// <summary>Lays the rows out once the current layout pass has run; repeated requests coalesce.</summary>
    private void QueueSync()
    {
        if (_syncQueued || _disposed)
        {
            return;
        }

        _syncQueued = true;
        if (!_header.Strip.DispatcherQueue.TryEnqueue(() =>
            {
                _syncQueued = false;
                Synchronize(refill: false);
            }))
        {
            _syncQueued = false;
        }
    }

    /// <summary>
    ///     Rebuilds realized rows of an older column set, fits the automatic columns the first time rows show, then
    ///     gives the rows the header's widths and the gallery the table's extent.
    /// </summary>
    /// <param name="refill">Whether every realized row reads its cells again.</param>
    private void Synchronize(bool refill)
    {
        if (_disposed)
        {
            return;
        }

        var rows = _layout.RealizedRows();
        var widths = _layout.LaidOutWidths();
        foreach (var (container, row) in rows)
        {
            _factory.Show(row, _gallery.ItemsView.ItemFromContainer(container) as TableRow<TRow>, widths, refill);
        }

        if (_autoFitPending && widths is not null && rows.Length > 0 && Projection.Count > 0)
        {
            _autoFitPending = false;
            foreach (var index in _columns.AutoColumns())
            {
                FitColumn(index, remember: false);
            }

            // The fitted widths reach the header in the next layout pass; its size change lays the rows out.
            return;
        }

        _layout.Apply(rows, _columns.MinimumExtent());
    }

    /// <summary>Shows a row template root's new row.</summary>
    /// <param name="row">The root.</param>
    /// <param name="value">Its data context.</param>
    private void ShowRow(Grid row, object? value)
    {
        if (!_disposed)
        {
            _factory.Show(row, value as TableRow<TRow>, _layout.LaidOutWidths(), refill: false);
        }
    }

    /// <summary>Lets a row follow its objects while loaded, and lays the rows out when one arrives.</summary>
    /// <param name="row">The root.</param>
    /// <param name="loaded">Whether it is in the visual tree.</param>
    private void RowLoaded(Grid row, bool loaded)
    {
        if (_disposed)
        {
            return;
        }

        _factory.SetLive(row, loaded);
        if (loaded)
        {
            QueueSync();
        }
    }

    /// <summary>Names a newly bound container after its row and lays the rows out.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The container's binding notification; only the first phase of a live container is used.</param>
    private void Rows_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (_disposed || args.InRecycleQueue || args.Phase != 0 ||
            args.Item is not TableRow<TRow> row || args.ItemContainer is not GridViewItem container)
        {
            return;
        }

        _factory.NameContainer(container, row.Item);
        QueueSync();
    }

    /// <summary>After a publication: the sort glyph, the selection and the check-all box follow the shown rows.</summary>
    /// <param name="sender">The projection.</param>
    /// <param name="args">Unused.</param>
    private void Projection_ProjectionChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _header.ShowSort(Projection.EffectiveSort);
        _selection.Restore();
        _checks.RefreshHeader();
        QueueSync();
    }

    /// <summary>Lays the rows out after a header column changed width.</summary>
    private void Columns_Changed(object? sender, EventArgs args) => QueueSync();

    /// <summary>Fits a double-tapped handle's column and keeps the width as the user's choice.</summary>
    private void Columns_FitRequested(object? sender, int index)
    {
        if (!_disposed)
        {
            FitColumn(index, remember: true);
        }
    }

    /// <summary>Lays the rows out after the header's size changed, such as when the window is resized.</summary>
    private void Header_SizeChanged(object sender, SizeChangedEventArgs args) => QueueSync();

    /// <summary>Reports a selection change.</summary>
    /// <param name="item">The selected row, or null.</param>
    private void RaiseSelectionChanged(TRow? item) => SelectionChanged?.Invoke(this, item);

    /// <summary>Reports an activated row.</summary>
    /// <param name="item">The row.</param>
    private void RaiseItemActivated(TRow item) => ItemActivated?.Invoke(this, item);
}
