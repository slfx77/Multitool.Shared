using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Validates export checks and composes context menus against current native containers.</summary>
internal sealed class ThumbnailGalleryInteraction : IDisposable
{
    private readonly ThumbnailGallery _gallery;
    private ThumbnailTile? _focused;
    private ThumbnailTile? _pointed;
    private ThumbnailTile? _selected;
    private Func<ContextRequestedEventArgs, MenuFlyoutItemBase?>? _tableCopyItem;

    internal ThumbnailGalleryInteraction(ThumbnailGallery gallery) => _gallery = gallery;

    internal void Attach()
    {
        _gallery.ItemsView.ContextRequested += OnTilesContextRequested;
        _gallery.ItemsView.DoubleTapped += OnTilesDoubleTapped;
        _gallery.ItemsView.KeyDown += OnTilesKeyDown;
        _gallery.ItemsView.GotFocus += OnTilesGotFocus;
        _gallery.ItemsView.LostFocus += OnTilesLostFocus;
        _gallery.ItemsView.SelectionChanged += OnTilesSelectionChanged;
    }

    public void Dispose()
    {
        _gallery.ItemsView.ContextRequested -= OnTilesContextRequested;
        _gallery.ItemsView.DoubleTapped -= OnTilesDoubleTapped;
        _gallery.ItemsView.KeyDown -= OnTilesKeyDown;
        _gallery.ItemsView.GotFocus -= OnTilesGotFocus;
        _gallery.ItemsView.LostFocus -= OnTilesLostFocus;
        _gallery.ItemsView.SelectionChanged -= OnTilesSelectionChanged;
        _tableCopyItem = null;
        RevealCheck(null);
        RevealFocusedCheck(null);
        Move(ref _selected, null, ThumbnailCheckReveal.Selection);
    }

    /// <summary>Raises <see cref="ThumbnailGallery.ItemActivated" /> for a double-click or double-tap on a current tile.</summary>
    /// <remarks>A gesture on a check or another button inside the tile stays with that control.</remarks>
    private void OnTilesDoubleTapped(object sender, DoubleTappedRoutedEventArgs args)
    {
        if (_gallery.IsDisposed || args.Handled || !_gallery.HasItemActivationHandlers)
        {
            return;
        }

        var source = args.OriginalSource as FrameworkElement;
        for (DependencyObject? current = source;
             current is not null and not GridViewItem;
             current = VisualTreeHelper.GetParent(current))
        {
            if (current is ButtonBase)
            {
                return;
            }
        }

        if (TryFindCurrentTile(source, out var tile, out _))
        {
            args.Handled = true;
            _gallery.RaiseItemActivated(tile);
        }
    }

    /// <summary>Raises <see cref="ThumbnailGallery.ItemActivated" /> for Enter on the focused tile container.</summary>
    private void OnTilesKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (_gallery.IsDisposed || args.Handled || args.Key != Windows.System.VirtualKey.Enter ||
            !_gallery.HasItemActivationHandlers || args.OriginalSource is not GridViewItem container)
        {
            return;
        }

        if (TryFindCurrentTile(container, out var tile, out _))
        {
            args.Handled = true;
            _gallery.RaiseItemActivated(tile);
        }
    }

    /// <summary>Shows the unchecked thumbnail check of the one tile under the pointer.</summary>
    /// <param name="tile">The hovered tile, or null when the pointer has left.</param>
    /// <remarks>Only one tile is revealed at a time, so a recycled container cannot leave an earlier tile's check shown.</remarks>
    internal void RevealCheck(ThumbnailTile? tile) => Move(ref _pointed, tile, ThumbnailCheckReveal.Pointer);

    /// <summary>Shows the unchecked thumbnail check of the one tile whose container or check holds keyboard focus.</summary>
    /// <param name="tile">The focused tile, or null when focus has left the tiles.</param>
    internal void RevealFocusedCheck(ThumbnailTile? tile) => Move(ref _focused, tile, ThumbnailCheckReveal.Focus);

    /// <summary>Moves one reveal reason from the tile that held it to another tile.</summary>
    /// <param name="holder">The field naming the tile that holds the reason.</param>
    /// <param name="tile">The tile that holds it now, or null.</param>
    /// <param name="reason">The pointer, keyboard focus or selection.</param>
    private void Move(ref ThumbnailTile? holder, ThumbnailTile? tile, ThumbnailCheckReveal reason)
    {
        if (ReferenceEquals(holder, tile))
        {
            return;
        }

        holder?.RevealCheck(reason, false);
        holder = _gallery.IsDisposed ? null : tile;
        holder?.RevealCheck(reason, true);
    }

    /// <summary>Shows the check of a tile whose container takes keyboard focus, as BMT's Assets gallery does.</summary>
    /// <remarks>Focus on the check itself is reported by the template, through <see cref="RevealFocusedCheck" />.</remarks>
    private void OnTilesGotFocus(object sender, RoutedEventArgs args)
    {
        // ItemTable's thumbnail items are rows whose container presents the tile, so resolve through the gallery.
        if (args.OriginalSource is SelectorItem container &&
            _gallery.TileOf(_gallery.ItemsView.ItemFromContainer(container)) is { } tile)
        {
            RevealFocusedCheck(tile);
        }
    }

    /// <summary>Hides the focused tile's unchecked check when focus leaves; the next GotFocus shows the new one.</summary>
    private void OnTilesLostFocus(object sender, RoutedEventArgs args) => RevealFocusedCheck(null);

    private void OnTilesSelectionChanged(object sender, SelectionChangedEventArgs args) => RefreshSelectedCheck();

    /// <summary>Applies the consumer's thumbnail check policy to the selected tile.</summary>
    internal void RefreshSelectedCheck() => Move(ref _selected, _gallery.RevealUncheckedCheckForSelection
        ? _gallery.TileOf(_gallery.ItemsView.SelectedItem)
        : null, ThumbnailCheckReveal.Selection);

    /// <summary>Initializes a custom list template's check using the same nullable state as built-in templates.</summary>
    /// <param name="checkBox">The realized checkbox whose CheckBoxState binding supplies its display value.</param>
    /// <exception cref="ArgumentNullException">The checkbox is null.</exception>
    /// <remarks>Call from the custom template's Loaded handler on the owning UI thread.</remarks>
    internal void InitializeExportCheck(CheckBox checkBox)
    {
        ArgumentNullException.ThrowIfNull(checkBox);
        if (!_gallery.IsDisposed)
        {
            checkBox.IsChecked = (bool?)CheckBoxState.GetValue(checkBox);
        }
    }

    /// <summary>Applies a custom list template's user check through current membership and recycled-container validation.</summary>
    /// <param name="checkBox">The activating checkbox hosted beneath this gallery's current native item view.</param>
    /// <exception cref="ArgumentNullException">The checkbox is null.</exception>
    /// <remarks>
    ///     Call from the custom template's Click handler. The captured adapter validates its source authority;
    ///     this gallery rejects obsolete visuals and restores committed state even when that adapter throws.
    /// </remarks>
    internal void ApplyExportCheck(CheckBox checkBox)
    {
        ArgumentNullException.ThrowIfNull(checkBox);
        try
        {
            if (_gallery.IsDisposed || !IsCurrentVisual(checkBox, out var container))
            {
                return;
            }

            switch (checkBox.DataContext)
            {
                case ThumbnailTile tile when tile.CanCheck && container is not null &&
                                             ReferenceEquals(
                                                 _gallery.TileOf(_gallery.ItemsView.ItemFromContainer(container)),
                                                 tile) &&
                                             _gallery.Groups.ContainsTile(tile):
                    tile.IsChecked = checkBox.IsChecked == true;
                    break;
                case ThumbnailGroup group when group.CanCheck && _gallery.Groups.ContainsGroup(group):
                    group.IsChecked = group.IsChecked != true;
                    break;
            }
        }
        finally
        {
            checkBox.IsChecked = checkBox.DataContext switch
            {
                ThumbnailTile tile => tile.ExportCheckState,
                ThumbnailGroup group => group.IsChecked,
                _ => (bool?)CheckBoxState.GetValue(checkBox)
            };
        }
    }

    /// <summary>Admits only checks and gestures still inside this native view, independently of thumbnail decoding.</summary>
    /// <param name="element">The activating checkbox or gesture source, possibly retained after recycling.</param>
    /// <param name="container">Its nearest tile container, or null for a group header.</param>
    /// <returns>True when the loaded element's visual ancestry reaches the current gallery view.</returns>
    private bool IsCurrentVisual(FrameworkElement element, out GridViewItem? container)
    {
        container = null;
        if (!element.IsLoaded)
        {
            return false;
        }

        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, _gallery.ItemsView))
            {
                return true;
            }

            if (container is null && current is GridViewItem itemContainer)
            {
                container = itemContainer;
            }
        }

        return false;
    }

    /// <summary>Raises <see cref="ThumbnailGallery.ItemContextRequested" /> for a current tile and shows the one composed menu.</summary>
    /// <param name="sender">The retained native item view.</param>
    /// <param name="args">The pointer, touch or keyboard gesture; only pointer and touch input carry a position.</param>
    private void OnTilesContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (_gallery.IsDisposed || args.Handled || !_gallery.HasItemContextHandlers ||
            !TryFindCurrentTile(args.OriginalSource as FrameworkElement, out var tile, out var container))
        {
            return;
        }

        var request = new ThumbnailContextRequestedEventArgs(tile, _gallery.ViewMode);
        _gallery.RaiseItemContextRequested(request);
        // Handlers may dispose the gallery or replace its source before the menu is composed.
        if (_gallery.IsDisposed || !TryFindCurrentTile(args.OriginalSource as FrameworkElement, out var current,
                out var currentContainer) ||
            !ReferenceEquals(current, tile) || !ReferenceEquals(currentContainer, container))
        {
            return;
        }

        var cellCopy = _gallery.ViewMode == BrowserViewMode.List ? _tableCopyItem?.Invoke(args) : null;
        var entries = ComposeContextMenu(request.Items, cellCopy);
        if (entries.Count == 0)
        {
            return;
        }

        var flyout = new MenuFlyout();
        foreach (var entry in entries)
        {
            flyout.Items.Add(entry);
        }

        var options = new FlyoutShowOptions();
        if (args.TryGetPosition(container, out var position))
        {
            options.Position = position;
        }

        flyout.ShowAt(container, options);
        args.Handled = true;
    }

    /// <summary>Resolves a gesture to its tile with the export check's membership and recycled-container rules.</summary>
    /// <param name="source">The gesture's original source: a template element, or the focused container itself.</param>
    /// <param name="tile">The exact current tile, or null for a group header, empty space, stale visual or replaced source.</param>
    /// <param name="container">The current native container holding the tile, or null when none qualifies.</param>
    /// <returns>Whether the gesture targets a current tile.</returns>
    private bool TryFindCurrentTile(FrameworkElement? source, [NotNullWhen(true)] out ThumbnailTile? tile,
        [NotNullWhen(true)] out GridViewItem? container)
    {
        tile = null;
        container = null;
        if (source is null || !IsCurrentVisual(source, out var found) || found is null ||
            _gallery.TileOf(_gallery.ItemsView.ItemFromContainer(found)) is not { } current)
        {
            return false;
        }

        // A template element still bound to another tile belongs to a rebound or recycled container.
        if (source.DataContext is ThumbnailTile bound && !ReferenceEquals(bound, current))
        {
            return false;
        }

        if (!_gallery.Groups.ContainsTile(current))
        {
            return false;
        }

        tile = current;
        container = found;
        return true;
    }

    /// <summary>Orders one gesture's menu: application commands, then a separator and the table's cell Copy.</summary>
    /// <param name="commands">The handlers' entries, in the order they were added.</param>
    /// <param name="cellCopy">The owning table's pointer cell action or keyboard column submenu, or null.</param>
    /// <returns>The entries to show; empty when neither the application nor the table offers one.</returns>
    /// <exception cref="InvalidOperationException">A handler added a null entry.</exception>
    /// <remarks>A table Copy alone keeps the table's own one-item menu when the application adds nothing.</remarks>
    private static List<MenuFlyoutItemBase> ComposeContextMenu(IList<MenuFlyoutItemBase> commands,
        MenuFlyoutItemBase? cellCopy)
    {
        var entries = new List<MenuFlyoutItemBase>(commands.Count + 2);
        foreach (var command in commands)
        {
            if (command is null)
            {
                throw new InvalidOperationException("ItemContextRequested handlers must add non-null items.");
            }

            entries.Add(command);
        }

        if (cellCopy is null)
        {
            return entries;
        }

        if (entries.Count > 0)
        {
            entries.Add(new MenuFlyoutSeparator());
        }

        entries.Add(cellCopy);
        return entries;
    }

    /// <summary>Accepts the cell Copy factory of a mounted shared table whose item view is this gallery's.</summary>
    /// <param name="factory">Creates localized cell or keyboard column copying, or returns null.</param>
    /// <remarks>Only List-mode gestures that this gallery composes call the factory.</remarks>
    internal void AttachTableCopy(Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> factory)
    {
        if (!_gallery.IsDisposed)
        {
            _tableCopyItem = factory;
        }
    }

    /// <summary>Releases a table's Copy factory when that table stops; a later attachment is retained.</summary>
    /// <param name="factory">The exact factory the stopping table attached.</param>
    internal void DetachTableCopy(Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> factory)
    {
        if (ReferenceEquals(_tableCopyItem, factory))
        {
            _tableCopyItem = null;
        }
    }

    /// <summary>Tells an owning table that this gallery composes the menu for a gesture inside one of its tiles.</summary>
    /// <param name="source">The original source of the table's pointer gesture.</param>
    /// <returns>
    ///     True while handlers are attached and the source lies inside a tile container of this view, including a stale
    ///     one that the gallery deliberately leaves without a menu; group headers stay with the table.
    /// </returns>
    internal bool HandlesItemContext(DependencyObject? source)
    {
        return !_gallery.IsDisposed && _gallery.HasItemContextHandlers && source is FrameworkElement element &&
               IsCurrentVisual(element, out var container) && container is not null;
    }

    /// <summary>Validates a table's captured row against current tile membership, including deferred group updates.</summary>
    /// <param name="container">The realized native row captured when the menu opened.</param>
    /// <param name="item">The exact tile object whose displayed text was captured.</param>
    /// <param name="originalSource">The table's borrowed source, used only after gallery retirement.</param>
    /// <returns>Whether the row still holds that tile. A retired gallery preserves the table's source membership check.</returns>
    internal bool IsCurrentTableItem(FrameworkElement container, object item, IEnumerable? originalSource)
    {
        return _gallery.IsDisposed
            ? originalSource is null || TableSourceItems.ContainsReference(originalSource, item)
            : TryFindCurrentTile(container, out var tile, out var current) &&
              ReferenceEquals(tile, item) && ReferenceEquals(current, container);
    }
}
