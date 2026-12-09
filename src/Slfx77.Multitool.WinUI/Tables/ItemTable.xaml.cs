// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The one table control: a header and rows built from the same <see cref="TableColumn{TRow}" /> list, over a
///     <see cref="TableProjection{TRow}" /> of the application's <see cref="ITableRows{TRow}" />. It sorts from the header
///     with unknown values last, resizes and fits columns, offers a row menu with a cell Copy, selects one row or none,
///     activates a row on double-click or Enter, shows check boxes (three-state in a tree) with an optional header
///     check-all, shows a tree of any depth or a list in sections, draws status and icon cells, shows its rows as
///     thumbnail tiles as well when asked, pages them when asked, and keeps the user's sort, widths and hidden columns.
/// </summary>
/// <remarks>
///     <para>
///         Bind a source with <see cref="Bind{TRow}" />; the returned <see cref="ItemTableBinding{TRow}" /> carries the
///         projection, the sort, the selection, the checks, the expansion commands and the row events, typed by the
///         application's row. A new source is a new binding: binding again replaces the previous one, while the
///         toolbar, the store and the views kept in it stay with the table. The table's look is BMT's Assets Details list
///         until the owner's mock-ups replace it.
///     </para>
///     <para>
///         The presenter is the Shared <see cref="ThumbnailGallery" /> (<see cref="Gallery" />), as plan B.2 keeps both
///         view modes on it: its virtualized GridView of CacheLength 2.0, its per-mode scroll offsets and its List header
///         geometry, which scrolls a wide table and its header sideways together. The gallery's items are the table's
///         rows in both modes; with <see cref="TableViews.ListAndThumbnails" /> each row shows the tile the application
///         gives for it, in the gallery's own tile look (<see cref="ItemTableGallery{TRow}" />). With
///         <see cref="TableOptions.PageSize" /> the gallery shows one page and a pager sits under it
///         (<see cref="ItemTablePaging{TRow}" />).
///     </para>
///     <para>
///         Keys on a focused row: Space checks or clears it, Left and Right collapse and expand it or move to its parent
///         or first child, Enter activates it, and the context-menu key or Shift+F10 opens its menu. A section header
///         is not an item, as the gallery's group header is not: moving onto it leaves the selection, Enter opens or
///         closes its section, and it has no menu. On a tile the arrow keys move between tiles, and the menu has no
///         cell Copy.
///     </para>
///     <para>
///         Automation identities derive from this control's AutomationId (or "Table"): <c>{id}.Header</c>,
///         <c>{id}.Sort.{column}</c>, <c>{id}.Caption.{column}</c>, <c>{id}.Resize.{column}</c>, <c>{id}.CheckAll</c>,
///         <c>{id}.Rows</c>, <c>{id}.Row</c>, <c>{id}.Check</c>, <c>{id}.Expander</c>, <c>{id}.GroupHeader</c>,
///         <c>{id}.Copy.*</c>, <c>{id}.SortMenu.*</c>, <c>{id}.PreviousPage</c>, <c>{id}.NextPage</c> and
///         <c>{id}.Page</c>. Set it before binding. Use on the UI thread.
///     </para>
/// </remarks>
public sealed partial class ItemTable : UserControl, IDisposable
{
    private IDisposable? _binding;
    private ToolbarCommands? _commands;
    private bool _disposed;
    private Action<Grid, bool>? _rowLoaded;
    private Action<Grid, object?>? _showRow;
    private Action<ContentPresenter, object?>? _showTile;
    private ItemTableStyles? _styles;
    private BrowserFilterToolbar? _toolbar;

    /// <summary>Creates an empty table that keeps the user's choices in memory until it has a store.</summary>
    public ItemTable()
    {
        InitializeComponent();
        KeptViews = new ItemTableSettings(DispatcherQueue, RaiseSettingsFailed);
        Pager = new PagerParts(PagerPanel, PreviousPageButton, PageText, NextPageButton);
    }

    /// <summary>
    ///     The gallery the table draws both views in. Use it for the thumbnails: answer its
    ///     <see cref="ThumbnailGallery.ThumbnailRequested" /> with the application's loader, follow its
    ///     <see cref="ThumbnailGallery.ThumbnailScale" />, set <see cref="ThumbnailGallery.RequestsThumbnailsInList" /> for
    ///     pictures and media details in list rows, and hand it to the toolbar's view switch with the binding's
    ///     <see cref="ItemTableBinding{TRow}.ViewSettings" /> (<see cref="BrowserFilterToolbar.InitializeAsync" />). The
    ///     table owns its source, templates, header, selection, menus and activation: answer the binding's events, not the
    ///     gallery's item menu, activation or preview events.
    /// </summary>
    public ThumbnailGallery Gallery => Presenter;

    /// <summary>
    ///     Whether fitting a column also measures the text of rows that are not realized; true by default. Set false for
    ///     a lazy or very large source, as BMT's Assets and NMT's Files lists set it on their gallery, so a fit reads
    ///     only the header and the realized cells.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Set after the table was disposed.</exception>
    public bool MeasuresUnrealizedRows
    {
        get => Presenter.MeasuresUnrealizedRows;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            Presenter.MeasuresUnrealizedRows = value;
        }
    }

    /// <summary>
    ///     The application's workflow store the table keeps its views in, under each binding's
    ///     <see cref="TableOptions.SettingsKey" />: the sort, the column widths and the hidden columns the user chose, as
    ///     BMT keeps its Details sort. Null keeps them only while the table lives, without writing them, as BMT keeps its
    ///     Details widths for the tab's life. Set it before binding: a binding made earlier does not show the kept view,
    ///     though the choices the user makes in it from then on are kept. Replacing it writes what is waiting to the
    ///     previous store and forgets the views kept so far.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Set after the table was disposed.</exception>
    public WorkflowSettingsStore? Settings
    {
        get => KeptViews.Store;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            KeptViews.Store = value;
        }
    }

    /// <summary>
    ///     The toolbar whose search box and Select all and Clear selection requests drive this table's rows, or null. The
    ///     table searches each binding's rows for the toolbar's text. It answers Select all as BMT's Select all does: it
    ///     checks every row of the source, or, while a search or filter narrows the rows, only the shown ones (the
    ///     owner's choice of December 7); and Clear selection clears every check. Whether the toolbar shows those two
    ///     buttons stays the application's choice (<see cref="BrowserFilterToolbar.SelectionCommandsVisible" />), as
    ///     BMT keeps them below its list. The toolbar's sort menu, when the application shows it
    ///     (<see cref="BrowserFilterToolbar.SortCommandVisible" />, as BMT's Assets gallery does in both views), offers the
    ///     binding's sort choices (<see cref="ItemTableBinding{TRow}.PopulateSortMenu" />). The application still
    ///     initializes and disposes the toolbar; set this to null before disposing it.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Set after the table was disposed.</exception>
    public BrowserFilterToolbar? Toolbar
    {
        get => _toolbar;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_toolbar, value))
            {
                return;
            }

            ReleaseToolbar();
            _toolbar = value;
            if (value is null)
            {
                return;
            }

            value.SearchChanged += Toolbar_SearchChanged;
            value.SelectAllRequested += Toolbar_SelectAllRequested;
            value.SelectNoneRequested += Toolbar_SelectNoneRequested;
            value.SortMenuOpening += Toolbar_SortMenuOpening;
            if (value.Query.Length > 0)
            {
                _commands?.Search(value.Query);
            }
        }
    }

    /// <summary>The table's look, read on first use.</summary>
    internal ItemTableStyles Styles => _styles ??= new ItemTableStyles(Resources);

    /// <summary>The views the table keeps across its bindings.</summary>
    internal ItemTableSettings KeptViews { get; }

    /// <summary>The pager's controls under the rows, which a paged binding shows.</summary>
    internal PagerParts Pager { get; }

    /// <summary>Raised on the UI thread when a kept view could not be read or written; the table goes on without it.</summary>
    public event EventHandler<Exception>? SettingsFailed;

    /// <summary>
    ///     Shows a source's rows, replacing the current binding. The table owns the projection it creates and disposes it
    ///     with the binding.
    /// </summary>
    /// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
    /// <param name="columns">The columns in display order; hidden ones are kept for later.</param>
    /// <param name="rows">The application's rows.</param>
    /// <param name="options">
    ///     Checks, check-all, expansion, selection, views, page size, the tie-break column and the settings key.
    /// </param>
    /// <param name="localization">The window's live localization; captions are catalog keys.</param>
    /// <param name="cellTemplates">The template of each <see cref="TableColumnKind.Custom" /> column by identity; each gets the application's row as its data.</param>
    /// <param name="searchFields">A row's searchable texts, or null to search every shown text column.</param>
    /// <param name="siblingGroup">A row's group among its siblings, lower first in both directions, or null.</param>
    /// <param name="tileOf">
    ///     A row's thumbnail tile, or null for a row without one: what Thumbnail mode shows for the row and what the
    ///     gallery requests the row's thumbnail through, also for list rows when it requests thumbnails in List mode. It
    ///     is called often, so it should be a lookup, such as the row itself when the row is a tile. Required with
    ///     <see cref="TableViews.ListAndThumbnails" />; null otherwise means the rows have no tiles.
    /// </param>
    /// <returns>The binding: the projection, sort, selection, checks, expansion, pages and row events.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Two columns share an identity, a check column is in a table without checks, a custom column has no template,
    ///     a header check-all has no check column or is asked of a tree, thumbnails have no tiles, thumbnails or pages
    ///     are asked of rows that expand, pages are asked of thumbnails or of a table that selects rows, or with a
    ///     settings key a column identity no setting can hold.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The table was disposed.</exception>
    public ItemTableBinding<TRow> Bind<TRow>(IReadOnlyList<TableColumn<TRow>> columns, ITableRows<TRow> rows,
        TableOptions options, LocalizationController localization,
        IReadOnlyDictionary<string, DataTemplate>? cellTemplates = null,
        Func<TRow, IEnumerable<string?>>? searchFields = null, Func<TRow, int>? siblingGroup = null,
        Func<TRow, ThumbnailTile?>? tileOf = null)
        where TRow : class
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(localization);
        if (options.Views == TableViews.ListAndThumbnails && tileOf is null)
        {
            throw new ArgumentException("A table that shows thumbnails needs each row's tile.", nameof(tileOf));
        }

        var templates = cellTemplates is null
            ? new Dictionary<string, DataTemplate>(StringComparer.Ordinal)
            : new Dictionary<string, DataTemplate>(cellTemplates, StringComparer.Ordinal);
        ItemTableColumnSet<TRow>.Validate(columns, options, templates);
        Unbind();
        return new ItemTableBinding<TRow>(this, Presenter, Styles, KeptViews, columns, rows, options, localization,
            templates, searchFields, siblingGroup, tileOf);
    }

    /// <summary>Disposes the current binding, leaving the table empty.</summary>
    public void Unbind()
    {
        var binding = _binding;
        Forget();
        binding?.Dispose();
    }

    /// <summary>Disposes the binding and the presenter, and writes what is waiting to the store. Repeated disposal is harmless.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unbind();
        ReleaseToolbar();
        _toolbar = null;
        KeptViews.Dispose();
        Presenter.Dispose();
    }

    /// <summary>Makes a binding the one whose rows this table's row template and toolbar report to.</summary>
    /// <param name="binding">The new binding.</param>
    /// <param name="showRow">Shows a row template root's new data.</param>
    /// <param name="rowLoaded">Reports a row template root entering or leaving the visual tree.</param>
    /// <param name="showTile">Shows a Thumbnail-mode item's new data.</param>
    /// <param name="commands">What the toolbar's search, selection and sort commands do to the binding's rows.</param>
    internal void Adopt(IDisposable binding, Action<Grid, object?> showRow, Action<Grid, bool> rowLoaded,
        Action<ContentPresenter, object?> showTile, ToolbarCommands commands)
    {
        _binding = binding;
        _showRow = showRow;
        _rowLoaded = rowLoaded;
        _showTile = showTile;
        _commands = commands;
        if (_toolbar is { } toolbar && toolbar.Query.Length > 0)
        {
            commands.Search(toolbar.Query);
        }
    }

    /// <summary>Forgets a binding that is disposing, if it is still the current one.</summary>
    /// <param name="binding">The disposing binding.</param>
    internal void Release(IDisposable binding)
    {
        if (ReferenceEquals(_binding, binding))
        {
            Forget();
        }
    }

    /// <summary>Exposes the table as one group that keeps the peers of its header and rows.</summary>
    /// <returns>The table's automation peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new ItemTableAutomationPeer(this);
    }

    /// <summary>Forgets the current binding, its row callbacks and its toolbar commands.</summary>
    private void Forget()
    {
        _binding = null;
        _showRow = null;
        _rowLoaded = null;
        _showTile = null;
        _commands = null;
    }

    /// <summary>Stops following the toolbar.</summary>
    private void ReleaseToolbar()
    {
        if (_toolbar is not { } toolbar)
        {
            return;
        }

        toolbar.SearchChanged -= Toolbar_SearchChanged;
        toolbar.SelectAllRequested -= Toolbar_SelectAllRequested;
        toolbar.SelectNoneRequested -= Toolbar_SelectNoneRequested;
        toolbar.SortMenuOpening -= Toolbar_SortMenuOpening;
    }

    /// <summary>Reports a kept view that could not be read or written.</summary>
    /// <param name="failure">The failure.</param>
    private void RaiseSettingsFailed(Exception failure) => SettingsFailed?.Invoke(this, failure);

    /// <summary>Searches the bound rows for the toolbar's new text.</summary>
    /// <param name="sender">The toolbar.</param>
    /// <param name="args">Unused.</param>
    private void Toolbar_SearchChanged(object? sender, EventArgs args)
    {
        if (_toolbar is { } toolbar)
        {
            _commands?.Search(toolbar.Query);
        }
    }

    /// <summary>Checks every row of the bound source, or the shown ones while a search or filter narrows them.</summary>
    /// <param name="sender">The toolbar.</param>
    /// <param name="args">Unused.</param>
    private void Toolbar_SelectAllRequested(object sender, RoutedEventArgs args) => _commands?.SelectAll();

    /// <summary>Clears every check of the bound source.</summary>
    /// <param name="sender">The toolbar.</param>
    /// <param name="args">Unused.</param>
    private void Toolbar_SelectNoneRequested(object sender, RoutedEventArgs args) => _commands?.SelectNone();

    /// <summary>Fills the toolbar's sort menu with the bound rows' choices, or empties it without a binding.</summary>
    /// <param name="sender">The toolbar.</param>
    /// <param name="menu">The opening menu.</param>
    private void Toolbar_SortMenuOpening(object? sender, MenuFlyout menu)
    {
        if (_commands is { } commands)
        {
            commands.SortMenu(menu);
        }
        else
        {
            menu.Items.Clear();
        }
    }

    /// <summary>Gives a Thumbnail-mode item its new row's tile, a new item or a recycled one.</summary>
    /// <param name="sender">The item template's root.</param>
    /// <param name="args">The new data context: a projection row, or null.</param>
    private void OnTileDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is not ContentPresenter tile)
        {
            return;
        }

        if (_showTile is { } showTile)
        {
            showTile(tile, args.NewValue);
        }
        else
        {
            tile.Content = null;
        }
    }

    /// <summary>Gives a row template root its new row, a new one or a recycled one.</summary>
    /// <param name="sender">The row template root.</param>
    /// <param name="args">The new data context: a projection row, or null.</param>
    private void OnRowDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is Grid row)
        {
            _showRow?.Invoke(row, args.NewValue);
        }
    }

    /// <summary>Lets a row follow its data while it is in the visual tree.</summary>
    /// <param name="sender">The row template root.</param>
    /// <param name="args">Unused.</param>
    private void OnRowLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is Grid row)
        {
            _rowLoaded?.Invoke(row, true);
        }
    }

    /// <summary>Stops a row following its data once it leaves the visual tree.</summary>
    /// <param name="sender">The row template root.</param>
    /// <param name="args">Unused.</param>
    private void OnRowUnloaded(object sender, RoutedEventArgs args)
    {
        if (sender is Grid row)
        {
            _rowLoaded?.Invoke(row, false);
        }
    }

    /// <summary>What a binding does for the table's toolbar; a binding without checks ignores the two check commands.</summary>
    /// <param name="SelectAll">Checks every row of the source, or the shown ones while a filter narrows them.</param>
    /// <param name="SelectNone">Clears every check.</param>
    /// <param name="Search">Searches the rows for a text.</param>
    /// <param name="SortMenu">Fills the opening sort menu with the rows' sort choices.</param>
    internal sealed record ToolbarCommands(
        Action SelectAll,
        Action SelectNone,
        Action<string> Search,
        Action<MenuFlyout> SortMenu);

    /// <summary>The pager under the rows: its panel, the Previous button, the page number and the Next button.</summary>
    /// <param name="Panel">The pager's row, collapsed unless a binding pages its rows.</param>
    /// <param name="Previous">The Previous button.</param>
    /// <param name="Text">The page number.</param>
    /// <param name="Next">The Next button.</param>
    internal sealed record PagerParts(Grid Panel, Button Previous, TextBlock Text, Button Next);
}
