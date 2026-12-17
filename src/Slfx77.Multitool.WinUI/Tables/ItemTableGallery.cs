// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The bridge between a binding's rows and the Shared gallery's tiles. The gallery's items stay the table's rows in
///     both modes, so the switch keeps one source, the sort, the filters, the selection and each mode's scroll position;
///     in Thumbnail mode each row shows the tile the application gives for it, drawn with the gallery's own tile
///     template, so the tile's look, its hover-revealed check and its badge are the gallery's. The gallery requests a
///     row's thumbnail through its tile, in Thumbnail mode and, when asked, for list rows too.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     <para>
///         While the table has checks, each shown tile's export check is the row's check: the tile reads the row's
///         published check and a click on the tile's box checks or clears the row as Space does, so a tile check and
///         a list check are one check. A row that cannot be checked shows no box on its tile. A table without checks
///         leaves the tiles' export checks to the application.
///     </para>
///     <para>
///         A table that shows only a list keeps the gallery in List mode: a view switch handed the table's gallery
///         returns to the list. Selection, activation, the row menu and the keys stay the table's in both modes
///         (<see cref="ItemTableSelection{TRow}" />, <see cref="ItemTableCopy{TRow}" />,
///         <see cref="ItemTableKeyboard{TRow}" />); a tile's menu has no cell Copy. Use on the UI thread.
///     </para>
/// </remarks>
internal sealed class ItemTableGallery<TRow> where TRow : class
{
    private readonly Dictionary<ThumbnailTile, TableRow<TRow>> _bound = new(ReferenceEqualityComparer.Instance);
    private readonly TableCheckMode _checkMode;
    private readonly ItemTableCheckCells<TRow> _checks;
    private readonly ThumbnailGallery _gallery;
    private readonly ItemTableStyles _styles;
    private readonly Func<TRow, ThumbnailTile?>? _tileOf;
    private readonly TableViews _views;
    private TableChecks<TRow>? _followed;
    private bool _stopped;

    /// <summary>Creates the bridge of one binding; it takes over the gallery once attached.</summary>
    /// <param name="gallery">The presenter.</param>
    /// <param name="styles">The table's look.</param>
    /// <param name="options">The binding's options.</param>
    /// <param name="checks">The check cells, which check or clear a row.</param>
    /// <param name="tileOf">A row's tile, or null when the rows have none.</param>
    internal ItemTableGallery(ThumbnailGallery gallery, ItemTableStyles styles, TableOptions options,
        ItemTableCheckCells<TRow> checks, Func<TRow, ThumbnailTile?>? tileOf)
    {
        _gallery = gallery;
        _styles = styles;
        _checks = checks;
        _tileOf = tileOf;
        _views = options.Views;
        _checkMode = options.Checks;
    }

    /// <summary>Whether the gallery shows the list, whose cells the row menu can copy.</summary>
    internal bool ShowsList => _gallery.ViewMode == BrowserViewMode.List;

    /// <summary>
    ///     Gives the gallery the rows' tiles and the table's tile template, before the rows become its source, and keeps
    ///     a list-only table in List mode; a table that also shows thumbnails keeps the mode the user chose last.
    /// </summary>
    internal void Attach()
    {
        _gallery.TileResolver = _tileOf is null ? null : TileOfItem;
        _gallery.ThumbnailItemTemplate = _styles.TileTemplate;
        _gallery.ViewModeChanged += Gallery_ViewModeChanged;
        if (_views == TableViews.List)
        {
            _gallery.ViewMode = BrowserViewMode.List;
        }
    }

    /// <summary>Follows another attachment of checks, or none, and shows it on the realized tiles.</summary>
    /// <param name="checks">The attached checks, or null.</param>
    internal void Follow(TableChecks<TRow>? checks)
    {
        if (_followed is { } previous)
        {
            previous.Changed -= Checks_Changed;
        }

        _followed = _stopped ? null : checks;
        if (_followed is { } next)
        {
            next.Changed += Checks_Changed;
        }

        RefreshTiles();
    }

    /// <summary>Shows a row's tile in a Thumbnail-mode item, a new one or a recycled one.</summary>
    /// <param name="presenter">The item template's root.</param>
    /// <param name="value">Its data context: a projection row, or null.</param>
    internal void ShowTile(ContentPresenter presenter, object? value)
    {
        // The item's data context is its row; a tile here is the presenter's own content reaching it, not a new row.
        if (value is ThumbnailTile)
        {
            return;
        }

        var row = _stopped ? null : value as TableRow<TRow>;
        var tile = row is null ? null : _tileOf?.Invoke(row.Item);
        presenter.Tag = row;
        if (row is not null && tile is not null)
        {
            ApplyCheck(tile, row);
        }

        presenter.ContentTemplate = tile is null ? null : _gallery.TileTemplate;
        presenter.Content = tile;
    }

    /// <summary>Shows every realized tile's check again, after a publication or a change of checks.</summary>
    internal void RefreshTiles()
    {
        if (_stopped || _gallery.IsDisposed || _gallery.ViewMode != BrowserViewMode.Thumbnails ||
            _gallery.ItemsView.ItemsPanelRoot is not Panel panel)
        {
            return;
        }

        foreach (var child in panel.Children)
        {
            if (child is GridViewItem
                {
                    ContentTemplateRoot: ContentPresenter { Tag: TableRow<TRow> row, Content: ThumbnailTile tile }
                })
            {
                ApplyCheck(tile, row);
            }
        }
    }

    /// <summary>Hands the gallery back: its own tile template, no tiles to resolve, and the tiles' checks released.</summary>
    internal void Stop()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        Follow(null);
        _gallery.ViewModeChanged -= Gallery_ViewModeChanged;
        foreach (var tile in _bound.Keys)
        {
            tile.ClearExportCheck();
        }

        _bound.Clear();
        _gallery.TileResolver = null;
        if (!_gallery.IsDisposed)
        {
            _gallery.ThumbnailItemTemplate = null;
        }
    }

    /// <summary>
    ///     Makes a tile's export check the row's check while the table has checks: bound once per row, refreshed after,
    ///     and released when the row cannot be checked.
    /// </summary>
    /// <param name="tile">The row's tile.</param>
    /// <param name="row">The shown row.</param>
    private void ApplyCheck(ThumbnailTile tile, TableRow<TRow> row)
    {
        if (_checkMode == TableCheckMode.None)
        {
            return;
        }

        if (!row.CanCheck)
        {
            if (_bound.Remove(tile))
            {
                tile.ClearExportCheck();
            }

            return;
        }

        if (_bound.TryGetValue(tile, out var bound) && ReferenceEquals(bound, row))
        {
            tile.RefreshExportCheck();
            return;
        }

        _bound[tile] = row;
        tile.BindExportGroupCheck(() => row.CheckState, value => Write(row, value));
    }

    /// <summary>Checks or clears a row from its tile's box, as Space on the row does.</summary>
    /// <param name="row">The shown row.</param>
    /// <param name="value">The box's new check.</param>
    private void Write(TableRow<TRow> row, bool value)
    {
        if (!_stopped && row.CheckState != value)
        {
            _checks.Toggle(row);
        }
    }

    /// <summary>The tile of one of the gallery's items, which are the table's rows.</summary>
    /// <param name="item">An item of the gallery's source.</param>
    private ThumbnailTile? TileOfItem(object? item) =>
        item is TableRow<TRow> row && _tileOf is { } tileOf ? tileOf(row.Item) : null;

    /// <summary>Returns a list-only table to the list when a view switch chose thumbnails.</summary>
    /// <param name="sender">The gallery.</param>
    /// <param name="args">Unused.</param>
    private void Gallery_ViewModeChanged(object? sender, EventArgs args)
    {
        if (!_stopped && !_gallery.IsDisposed && _views == TableViews.List &&
            _gallery.ViewMode != BrowserViewMode.List)
        {
            _gallery.ViewMode = BrowserViewMode.List;
        }
    }

    /// <summary>Shows the changed checks on the realized tiles.</summary>
    /// <param name="sender">The checks.</param>
    /// <param name="args">Unused.</param>
    private void Checks_Changed(object? sender, EventArgs args) => RefreshTiles();
}
