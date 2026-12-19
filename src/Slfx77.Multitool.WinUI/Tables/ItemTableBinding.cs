// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     One source's rows shown in an <see cref="ItemTable" />: the projection that sorts, filters and expands them, the
///     column set, the sort, the selected row, the checks, the expansion commands and the row events, typed by the
///     application's row. <see cref="ItemTable.Bind{TRow}" /> creates it; disposing it, or binding the table again,
///     empties the table.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
/// <remarks>
///     Type and predicate filters go to <see cref="Projection" /> directly; the search comes from the table's toolbar
///     (<see cref="ItemTable.Toolbar" />) or from <c>Projection.SetSearch</c>. Columns, the sort, the checks and expansion
///     go through this binding, which keeps the header, rows and check-all box in step with them. With a settings key
///     (<see cref="TableOptions.SettingsKey" />) and the table's store (<see cref="ItemTable.Settings" />) the sort, the
///     column widths and the hidden columns the user chose are kept across sources and sessions; without the store,
///     across sources while the table lives. A row whose children fail to load collapses and is reported by
///     <c>Projection.LoadFailed</c>. With <see cref="TableViews.ListAndThumbnails" /> the gallery's view switch also shows
///     the rows as tiles, and with <see cref="TableOptions.PageSize" /> the gallery shows one page of them
///     (<see cref="Pages" />). Use on the UI thread.
/// </remarks>
public sealed class ItemTableBinding<TRow> : IDisposable where TRow : class
{
    private readonly ItemTableCheckCells<TRow> _checks;
    private readonly ItemTableColumnSet<TRow> _columnSet;
    private readonly ItemTableColumns<TRow> _columns;
    private readonly ItemTableCopy<TRow> _copy;
    private readonly ItemTableExpansion<TRow> _expansion;
    private readonly ItemTableRowFactory<TRow> _factory;
    private readonly ThumbnailGallery _gallery;
    private readonly ItemTableHeader<TRow> _header;
    private readonly ItemTableKeyboard<TRow> _keyboard;
    private readonly LocalizationController _localization;
    private readonly ItemTablePaging<TRow>? _paging;
    private readonly string _prefix;
    private readonly ItemTableSelection<TRow> _selection;
    private readonly ItemTableRowSync<TRow> _sync;
    private readonly ItemTable _table;
    private readonly Dictionary<string, DataTemplate> _templates;
    private readonly ItemTableGallery<TRow> _tiles;
    private readonly ItemTableViewState _view;
    private bool _disposed;

    /// <summary>Shows the rows in the table's gallery; called by <see cref="ItemTable.Bind{TRow}" /> after validation.</summary>
    internal ItemTableBinding(ItemTable table, ThumbnailGallery gallery, ItemTableStyles styles,
        ItemTableSettings settings, IReadOnlyList<TableColumn<TRow>> columns, ITableRows<TRow> rows,
        TableOptions options, LocalizationController localization, Dictionary<string, DataTemplate> templates,
        Func<TRow, IEnumerable<string?>>? searchFields, Func<TRow, int>? siblingGroup,
        Func<TRow, ThumbnailTile?>? tileOf)
    {
        _table = table;
        _gallery = gallery;
        _templates = templates;
        _localization = localization;
        _columnSet = new ItemTableColumnSet<TRow>(columns, options, templates);
        Projection = new TableProjection<TRow>(columns, rows, options, searchFields, siblingGroup);
        var prefix = AutomationProperties.GetAutomationId(table) is { Length: > 0 } id ? id : "Table";
        _prefix = prefix;
        _view = new ItemTableViewState(settings, options.SettingsKey, ApplyKeptView);
        _checks = new ItemTableCheckCells<TRow>(Projection, options.CheckAll, styles, localization, prefix);
        _expansion = new ItemTableExpansion<TRow>(Projection, localization);
        var tree = new ItemTableTreeCells<TRow>(rows, options, styles, _checks, localization, prefix, _expansion.Toggle);
        _header = new ItemTableHeader<TRow>(styles, localization, _checks, ToggleSort, prefix);
        _columns = new ItemTableColumns<TRow>(_header.Strip, localization, _view.WidthChosen, options.SharesWidth);
        _factory = new ItemTableRowFactory<TRow>(styles, templates, _checks, tree, prefix, ThemeBrush.Create(table, LinkText.BrushKey),
            (row, column) => LinkInvoked?.Invoke(this, new ItemTableLinkInvokedEventArgs<TRow>(row, column)));
        _sync = new ItemTableRowSync<TRow>(gallery, _header, _columns, _factory, Projection);
        _selection = new ItemTableSelection<TRow>(gallery.ItemsView, Projection, options.Selection,
            Projection.IsKnown, RaiseSelectionChanged, () => ItemActivated is not null, RaiseItemActivated);
        _tiles = new ItemTableGallery<TRow>(gallery, styles, options, _checks, tileOf);
        _copy = new ItemTableCopy<TRow>(gallery.ItemsView, Projection, () => _factory.Columns, localization, prefix,
            () => !_disposed, () => _tiles.ShowsList, RaiseContextRequested);
        _keyboard = new ItemTableKeyboard<TRow>(gallery.ItemsView, Projection, options.Selection, _checks, _expansion,
            () => _factory.Columns);
        ViewSettings = _view.CreateViewModeSettings();
        if (options.PageSize > 0)
        {
            // Created before the binding follows the projection, so a publication pages the rows before selecting.
            Pages = new TablePageView<TRow>(Projection, rows, options.PageSize);
            _paging = new ItemTablePaging<TRow>(table.Pager, Pages, localization, prefix);
        }

        gallery.RowContainerStyle = styles.RowContainer;
        gallery.ListItemTemplate = styles.RowTemplate;
        gallery.ListHeader = _header.Strip;
        _tiles.Attach();
        AutomationProperties.SetAutomationId(gallery.ItemsView, prefix + ".Rows");
        ShowColumns();
        _sync.Attach();
        Projection.ProjectionChanged += Projection_ProjectionChanged;
        _selection.Attach();
        _copy.Attach();
        _keyboard.Attach();
        table.Adopt(this, _sync.ShowRow, _sync.RowLoaded, _tiles.ShowTile,
            new ItemTable.ToolbarCommands(_checks.SelectAll, _checks.SelectNone, Search, PopulateSortMenu));
        _selection.Guard(() => gallery.ItemsView.ItemsSource = (IList?)Pages ?? Projection);
        _paging?.Attach();
        _header.ShowSort(Projection.EffectiveSort);
        _checks.RefreshHeader();
        ShowNoMatches();
        _view.Start();
    }

    /// <summary>The shown rows: filter with <c>SetPredicate</c> and <c>SetTypeFilter</c>, search with <c>SetSearch</c>.</summary>
    public TableProjection<TRow> Projection { get; }

    /// <summary>The sort in effect: the chosen one, or none while its column is not shown.</summary>
    public TableSort Sort => Projection.EffectiveSort;

    /// <summary>The attached checks, or null before <see cref="AttachChecks" />.</summary>
    public TableChecks<TRow>? Checks => Projection.Checks;

    /// <summary>The identities of the columns the user hid (<see cref="SetColumnHidden" />), kept with the table's view.</summary>
    public IReadOnlyCollection<string> HiddenColumns => _columnSet.Hidden;

    /// <summary>
    ///     The view mode setting kept under the table's settings key, the one Shared's view switch reads and writes
    ///     (<see cref="BrowserFilterToolbar.InitializeAsync" /> with <see cref="ItemTable.Gallery" />), or null without a
    ///     settings key or store. A table that shows only a list stays in List mode whatever the switch chooses.
    /// </summary>
    public BrowserViewSettings? ViewSettings { get; }

    /// <summary>
    ///     The page the table shows, with its moves, or null for a table that shows every row
    ///     (<see cref="TableOptions.PageSize" />). A new search or new rows start again at the first page.
    /// </summary>
    public TablePageView<TRow>? Pages { get; }

    /// <summary>Expand all, labelled from the Shared catalog, for the application's own menu; it runs while the table expands rows.</summary>
    public XamlUICommand ExpandAllCommand => _expansion.ExpandAllCommand;

    /// <summary>Collapse all, labelled from the Shared catalog, for the application's own menu; it runs while the table expands rows.</summary>
    public XamlUICommand CollapseAllCommand => _expansion.CollapseAllCommand;

    /// <summary>
    ///     The selected row, kept while a filter or a collapse hides it; null for none. Setting it selects the row without
    ///     a notification; with <see cref="TableSelection.None" /> it stays null.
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

    /// <summary>Whether the column headings show. Off for a plain list of names; List mode only.</summary>
    public bool ShowsHeader
    {
        get => _gallery.Table.ShowsHeader;
        set => _gallery.Table.ShowsHeader = value;
    }

    /// <summary>Whether a filtered table without a row left says "No matches". Off for a list that only fills while something runs.</summary>
    public bool ShowsNoMatches
    {
        get;
        set
        {
            field = value;
            ShowNoMatches();
        }
    } = true;

    /// <summary>Scrolls the selected row to the middle without moving the keyboard focus; a table not yet on screen does so once it is.</summary>
    public void ShowSelected()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var view = _gallery.ItemsView;
        if (view.IsLoaded)
        {
            Scroll();
        }
        else
        {
            view.Loaded += OnLoaded;
        }

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            view.Loaded -= OnLoaded;
            view.DispatcherQueue.TryEnqueue(Scroll);
        }

        void Scroll()
        {
            if (_disposed || view.SelectedItem is not { } row)
            {
                return;
            }
            view.ScrollIntoView(row);
            view.UpdateLayout();
            if (view.ContainerFromItem(row) is UIElement container)
            {
                container.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = .5 });
            }
        }
    }

    /// <summary>Raised when the user selects a row or clears the selection, or when the source drops the selected row (null).</summary>
    public event EventHandler<TRow?>? SelectionChanged;

    /// <summary>Raised for a double-click, double-tap or Enter on a row, outside its check box and buttons.</summary>
    public event EventHandler<TRow>? ItemActivated;

    /// <summary>Raised when the user opens a link in a cell of a column with <see cref="TableColumn{TRow}.IsLink" />.</summary>
    public event EventHandler<ItemTableLinkInvokedEventArgs<TRow>>? LinkInvoked;

    /// <summary>
    ///     Raised after a header activation changed the sort, or after the kept sort, read once the binding was made,
    ///     replaced it, with the sort now in effect, as BMT's Details list reports its restored sort. A binding that
    ///     starts from a view the table has already read shows its sort at once: read <see cref="Sort" /> after binding.
    /// </summary>
    public event EventHandler<TableSort>? SortChanged;

    /// <summary>
    ///     Raised for a right-click, press and hold, the context-menu key or Shift+F10 on a row or tile, for the
    ///     application to add its menu entries; in List mode the table adds its Copy after them. A section header has no
    ///     menu.
    /// </summary>
    public event EventHandler<ItemTableContextRequestedEventArgs<TRow>>? ContextRequested;

    /// <summary>
    ///     Applies a sort from code without <see cref="SortChanged" /> and without keeping it; for this binding it
    ///     overrides the kept sort, also one read later. A table's starting sort is <see cref="TableOptions.DefaultSort" />,
    ///     which the kept sort replaces.
    /// </summary>
    /// <param name="sort">The sort; a column the table does not show keeps the source order until it is shown.</param>
    /// <exception cref="ArgumentException">The sort names a blank column.</exception>
    public void SetSort(TableSort sort)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Projection.SetSort(sort);
        _header.ShowSort(Projection.EffectiveSort);
        _view.SortChosen(sort, byUser: false);
    }

    /// <summary>
    ///     Fills a sort menu with this table's choices as it opens, as BMT's Assets gallery fills its own: each shown
    ///     sortable column, then Ascending and Descending. A choice is the user's, as a header activation is: it is kept
    ///     and reported by <see cref="SortChanged" />. The table's toolbar calls this for its own sort menu; call it for
    ///     a sort button of the application's.
    /// </summary>
    /// <param name="menu">The opening menu; its entries are replaced.</param>
    public void PopulateSortMenu(MenuFlyout menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        if (_disposed)
        {
            menu.Items.Clear();
            return;
        }

        ItemTableSortMenu.Populate(menu, Projection, _localization, _prefix, ChooseSort);
    }

    /// <summary>
    ///     Attaches check boxes for a source opening; every row starts unchecked and the check-all box follows them.
    ///     Attach through this binding rather than the projection, so the header box and the tiles follow.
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
        var checks = _checks.Attach(snapshot, exportIdentity);
        _tiles.Follow(checks);
        return checks;
    }

    /// <summary>Removes the check boxes' checks; the boxes hide until checks are attached again, as BMT's do.</summary>
    public void DetachChecks()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _checks.Detach();
        _tiles.Follow(null);
    }

    /// <summary>
    ///     Replaces the application's columns without a remount, such as when the source or scope changes which columns
    ///     it can fill. An equal column set changes nothing, as in BMT's Details list. A width the user chose is kept for
    ///     a column that stays, a column the user hid stays hidden, and the chosen sort applies again once its column is
    ///     shown.
    /// </summary>
    /// <param name="columns">The columns in display order, hidden ones included.</param>
    /// <exception cref="ArgumentException">The columns break a rule of <see cref="ItemTable.Bind{TRow}" />.</exception>
    public void SetColumns(IReadOnlyList<TableColumn<TRow>> columns)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(columns);
        if (_columnSet.Replace(columns))
        {
            Projection.SetColumns(_columnSet.Effective());
            ShowColumns();
        }
    }

    /// <summary>
    ///     Shows or hides one column of the application's set, as a scope rule such as BMT's Folder column does, keeping
    ///     the others and their widths. It is not kept; a column the user hid stays hidden.
    /// </summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="visible">Whether the application shows it.</param>
    /// <exception cref="ArgumentException">The table has no such column.</exception>
    public void SetColumnVisible(string columnId, bool visible)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(columnId);
        if (_columnSet.WithVisible(columnId, visible) is { } columns)
        {
            SetColumns(columns);
        }
    }

    /// <summary>
    ///     Hides a column, or shows it again, as the user's choice, such as from a column menu: it stays hidden whatever
    ///     column set the application shows, and is kept under the table's settings key.
    /// </summary>
    /// <param name="columnId">A column of the current set.</param>
    /// <param name="hidden">Whether the user hides it.</param>
    /// <exception cref="ArgumentException">The table has no such column.</exception>
    public void SetColumnHidden(string columnId, bool hidden)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(columnId);
        if (!_columnSet.SetHidden(columnId, hidden))
        {
            return;
        }

        Projection.SetColumns(_columnSet.Effective());
        ShowColumns();
        _view.HiddenChosen(columnId, hidden);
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
        if (_columnSet.All[_columnSet.IndexOf(columnId)].Kind != TableColumnKind.Custom)
        {
            throw new ArgumentException("Only a custom column has a cell template.", nameof(columnId));
        }

        _templates[columnId] = template;
        _factory.Invalidate();
        _sync.Synchronize(refill: false);
    }

    /// <summary>Reads every shown cell again, for rows whose values changed without a property notification.</summary>
    public void RefreshCells()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sync.Synchronize(refill: true);
    }

    /// <summary>
    ///     Expand all: expands every expandable row at every depth, loading children as it goes, after stopping an Expand
    ///     all already running. Collapse all or the end of the binding stops it; the rows it reached stay expanded.
    /// </summary>
    /// <param name="cancellationToken">The caller's stop; the rows already expanded stay expanded.</param>
    /// <returns>Completion once every row is expanded or the run was stopped; at once for a table without expansion.</returns>
    /// <exception cref="OperationCanceledException">The caller's token was cancelled.</exception>
    public Task ExpandAllAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _expansion.ExpandAllAsync(cancellationToken);
    }

    /// <summary>Collapse all: stops a running Expand all and collapses every row; loaded children are kept.</summary>
    public void CollapseAll()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _expansion.CollapseAll();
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
        _view.Stop();
        _expansion.Dispose();
        Projection.ProjectionChanged -= Projection_ProjectionChanged;
        _keyboard.Detach();
        _sync.Stop();
        _columns.Stop();
        _copy.Detach();
        _checks.Stop();
        _header.Clear();
        _paging?.Stop();
        _selection.Detach();
        _selection.Guard(() => _gallery.ItemsView.ItemsSource = null);
        _tiles.Stop();
        if (!_gallery.IsDisposed)
        {
            _gallery.ListHeader = null;
            _gallery.ListItemTemplate = null;
            _gallery.RowContainerStyle = null;
        }

        Pages?.Dispose();
        Projection.Dispose();
        SelectionChanged = null;
        ItemActivated = null;
        SortChanged = null;
        ContextRequested = null;
    }

    /// <summary>
    ///     Lays the header and rows out for the shown columns: the application's visible columns less the hidden ones,
    ///     less a tree's check column, whose boxes sit in the naming cells.
    /// </summary>
    private void ShowColumns()
    {
        var shown = _factory.SetSchema(_columnSet.Effective().Where(column => column.Visible).ToArray());
        _columns.Apply(shown, _header.Prefix);
        _header.Build(shown);
        _header.ShowSort(Projection.EffectiveSort);
        _checks.RefreshHeader();
        _sync.ColumnsApplied();
    }

    /// <summary>
    ///     Applies the table's kept view: its widths, its hidden columns and, unless a sort was chosen since binding, its
    ///     sort, which replaces the options' default sort and is reported when it changes the sort in effect. A view
    ///     without a sort leaves the default in place.
    /// </summary>
    /// <param name="view">The kept view.</param>
    /// <param name="applySort">Whether the kept sort applies.</param>
    private void ApplyKeptView(TableViewSettings view, bool applySort)
    {
        if (_disposed)
        {
            return;
        }

        if (applySort && view.Sort.IsSorted)
        {
            var before = Projection.EffectiveSort;
            Projection.SetSort(view.Sort);
            _header.ShowSort(Projection.EffectiveSort);
            if (Projection.EffectiveSort != before)
            {
                SortChanged?.Invoke(this, Projection.EffectiveSort);
            }
        }

        _columns.Restore(view.ColumnWidths);
        if (_columnSet.RestoreHidden(view.HiddenColumns))
        {
            Projection.SetColumns(_columnSet.Effective());
            ShowColumns();
        }
        else
        {
            _sync.QueueSync();
        }
    }

    /// <summary>Applies a header activation: the sorted column reverses, another column sorts ascending.</summary>
    /// <param name="columnId">The activated column, which the header shows only for a shown sortable column.</param>
    private void ToggleSort(string columnId) => ChooseSort(Projection.EffectiveSort.Toggle(columnId));

    /// <summary>
    ///     Applies a sort the user chose by a header activation or the sort menu, keeps it and reports it; a menu choice
    ///     of the sort already chosen changes nothing, as in BMT's gallery.
    /// </summary>
    /// <param name="sort">The chosen sort.</param>
    private void ChooseSort(TableSort sort)
    {
        if (_disposed || sort == Projection.Sort)
        {
            return;
        }

        Projection.SetSort(sort);
        _header.ShowSort(Projection.EffectiveSort);
        _view.SortChosen(sort, byUser: true);
        SortChanged?.Invoke(this, sort);
    }

    /// <summary>Searches the rows for the toolbar's text, from the first page of a paged table.</summary>
    /// <param name="query">The search text.</param>
    private void Search(string query)
    {
        if (!_disposed)
        {
            Projection.SetSearch(query);
            Pages?.MoveFirst();
        }
    }

    /// <summary>After a publication: the sort glyph, the selection, the check-all box and the tiles follow the rows.</summary>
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
        _tiles.RefreshTiles();
        _sync.QueueSync();
        ShowNoMatches();
    }

    private void ShowNoMatches() =>
        _gallery.ShowNoMatches(_localization, ShowsNoMatches && Projection.IsFiltered && Projection.Count == 0);

    /// <summary>Reports a selection change.</summary>
    /// <param name="item">The selected row, or null.</param>
    private void RaiseSelectionChanged(TRow? item) => SelectionChanged?.Invoke(this, item);

    /// <summary>Reports an activated row.</summary>
    /// <param name="item">The row.</param>
    private void RaiseItemActivated(TRow item) => ItemActivated?.Invoke(this, item);

    /// <summary>Asks the application for its menu entries for a row.</summary>
    /// <param name="request">The gesture's request.</param>
    private void RaiseContextRequested(ItemTableContextRequestedEventArgs<TRow> request) =>
        ContextRequested?.Invoke(this, request);
}
