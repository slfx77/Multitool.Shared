// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Worlds;

internal sealed partial class WorldCatalogPane
{
    private readonly Dictionary<string, WorldCatalogThumbnailItem> _thumbnailItems = new(StringComparer.Ordinal);
    private readonly ObservableCollection<WorldCatalogThumbnailItem> _visibleThumbnails = [];
    private ThumbnailGallery? _thumbnailGallery;
    private BrowserViewSelector? _thumbnailSelector;
    private ThumbnailLoader<WorldEntry>? _thumbnailLoader;
    private IWorldCatalogThumbnailProvider? _thumbnailProvider;
    private IWorldCatalogThumbnailProvider? _unadoptedThumbnailProvider;

    /// <summary>The optional retained gallery, for the existing native world probe.</summary>
    internal ThumbnailGallery? ThumbnailGallery => _thumbnailGallery;

    /// <summary>Stops publication immediately; the retained loader remains reachable until asynchronous retirement succeeds.</summary>
    internal void CancelThumbnails()
    {
        _thumbnailProvider = null;
        _thumbnailGallery?.ClearPreviewFocus();
        _visibleThumbnails.Clear();
        foreach (var item in _thumbnailItems.Values) item.Reset();
        _thumbnailItems.Clear();
        if (_thumbnailLoader is { } loader) _ = loader.ClearSessionAsync();
        UpdateThumbnailVisibility();
    }

    /// <summary>Drains workers and native resources; a failed decoder disposal retains the same loader for retry.</summary>
    internal async Task RetireThumbnailsAsync()
    {
        CancelThumbnails();
        if (_thumbnailLoader is not { } loader)
        {
            if (_unadoptedThumbnailProvider is { } unadopted)
            {
                await unadopted.DisposeAsync();
                _unadoptedThumbnailProvider = null;
            }
            return;
        }
        await loader.DisposeAsync();
        if (ReferenceEquals(loader, _thumbnailLoader)) _thumbnailLoader = null;
    }

    /// <summary>Adopts a provider only after its predecessor retired; no source data is read on the UI thread.</summary>
    /// <param name="provider">The newly created exclusive owner; ownership transfers on entry.</param>
    /// <param name="catalog">The exact catalog the source just returned.</param>
    /// <param name="token">The source lifetime.</param>
    internal void SetThumbnailProvider(IWorldCatalogThumbnailProvider provider, WorldCatalog catalog,
        CancellationToken token)
    {
        if (_thumbnailLoader is not null || _unadoptedThumbnailProvider is not null)
            throw new InvalidOperationException("The previous catalog thumbnail owner has not retired.");
        // Assign the loader before any native event or decoder registration can fail. The host retains it for retry.
        _unadoptedThumbnailProvider = provider;
        var scale = XamlRoot?.RasterizationScale ?? 1;
        var pixels = Math.Clamp((int)Math.Ceiling(96 * scale), 16, 512);
        _thumbnailLoader = new ThumbnailLoader<WorldEntry>(DispatcherQueue, pixels, scale,
            maximumCacheEntries: 256, maximumCacheBytes: 16L * 1024 * 1024, decoderOwner: provider);
        _unadoptedThumbnailProvider = null;
        _thumbnailProvider = provider;
        _thumbnailLoader.BeginContentSession((entry, extent, cancellation) =>
        {
            cancellation.ThrowIfCancellationRequested();
            if (entry.SourceGeneration != catalog.SourceGeneration ||
                !catalog.TryGetEntry(entry.Id, out var current) || !ReferenceEquals(current, entry)) return null;
            // This callback runs only on ThumbnailLoader's worker. Providers may not depend on UI dispatch.
            return provider.RenderAsync(entry, extent, cancellation).AsTask().GetAwaiter().GetResult();
        }, token);
        EnsureThumbnailControls();
        RefreshThumbnailItems();
        UpdateThumbnailVisibility();
    }

    /// <summary>Creates optional gallery controls once; catalogs without a provider retain their original lazy tree.</summary>
    private void EnsureThumbnailControls()
    {
        if (_thumbnailGallery is not null) return;
        var layout = (Grid)Content;
        var gallery = new ThumbnailGallery { ViewMode = BrowserViewMode.List };
        _thumbnailGallery = gallery;
        gallery.ItemsView.ItemsSource = _visibleThumbnails;
        gallery.ItemsView.SelectionMode = ListViewSelectionMode.Single;
        gallery.ItemsView.IsItemClickEnabled = true;
        gallery.ConfigurePreviewFocus(() => _disposed || _thumbnailProvider is null,
            tile => tile is WorldCatalogThumbnailItem item && IsCurrentThumbnail(item));
        gallery.ThumbnailRequested += OnThumbnailRequested;
        gallery.PreviewFocusChanged += OnThumbnailFocused;
        gallery.ViewModeChanged += OnThumbnailModeChanged;
        gallery.ItemsView.ItemClick += OnThumbnailInvoked;
        AutomationProperties.SetAutomationId(gallery, "World.Catalog.Thumbnails");
        AutomationProperties.SetAutomationId(gallery.ItemsView, "World.Catalog.ThumbnailItems");
        AutomationProperties.SetName(gallery.ItemsView, _strings.GetString("World.Catalog"));
        Grid.SetRow(gallery, 3);
        layout.Children.Insert(layout.Children.IndexOf(_empty), gallery);
        var selector = new BrowserViewSelector();
        _thumbnailSelector = selector;
        selector.Initialize(gallery, _strings);
        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.Children.Remove(_heading);
        header.Children.Add(_heading);
        Grid.SetColumn(selector, 1);
        header.Children.Add(selector);
        layout.Children.Add(header);
    }

    /// <summary>Projects matching catalog entries only after thumbnail mode is requested; never opens a map.</summary>
    private void RefreshThumbnailItems()
    {
        if (_thumbnailGallery?.ViewMode != BrowserViewMode.Thumbnails || _thumbnailProvider is not { } provider ||
            _catalog is not { } catalog || Filter is not { } filter) return;
        _visibleThumbnails.Clear();
        foreach (var entry in catalog.Entries)
        {
            if (!filter.IsVisible(entry)) continue;
            if (!_thumbnailItems.TryGetValue(entry.Id, out var item))
            {
                item = new WorldCatalogThumbnailItem
                {
                    Reference = entry, DisplayName = entry.Label, Description = provider.Description,
                    Groups = catalog.GetGroupPath(entry.Id).ToArray(),
                    SupportsArtwork = provider.CanRender(entry)
                };
                item.SetStrings(_strings);
                _thumbnailItems.Add(entry.Id, item);
            }
            _visibleThumbnails.Add(item);
        }
        SelectThumbnail(_selectedEntryId);
    }

    /// <summary>Shows the original tree for List and unsupported sources.</summary>
    private void UpdateThumbnailVisibility()
    {
        var enabled = !_disposed && _thumbnailProvider is not null;
        var showTiles = enabled && _thumbnailGallery?.ViewMode == BrowserViewMode.Thumbnails;
        Tree.Visibility = showTiles ? Visibility.Collapsed : Visibility.Visible;
        if (_thumbnailGallery is { } gallery) gallery.Visibility = showTiles ? Visibility.Visible : Visibility.Collapsed;
        if (_thumbnailSelector is { } selector) selector.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Reflects opened or focused identity without activating it again.</summary>
    private void SelectThumbnail(string? entryId)
    {
        if (_thumbnailGallery is { } gallery)
            gallery.ItemsView.SelectedItem = entryId is not null && _thumbnailItems.TryGetValue(entryId, out var item) &&
                                             _visibleThumbnails.Contains(item) ? item : null;
    }

    /// <summary>Checks that a visible thumbnail still belongs to this live provider and the exact current catalog occurrence.</summary>
    /// <param name="item">The retained thumbnail item to validate without transferring ownership.</param>
    /// <returns>True only when the pane, source generation, entry reference and visible membership still match.</returns>
    private bool IsCurrentThumbnail(WorldCatalogThumbnailItem item) => !_disposed && _thumbnailProvider is not null &&
        _catalog is { } catalog && item.Reference.SourceGeneration == catalog.SourceGeneration &&
        catalog.TryGetEntry(item.Reference.Id, out var entry) && ReferenceEquals(entry, item.Reference) &&
        _visibleThumbnails.Contains(item);

    /// <summary>Submits a current visible catalog thumbnail to the existing loader when one is available.</summary>
    /// <param name="sender">The gallery event source; unused.</param>
    /// <param name="tile">The requested tile, ignored when it is not a current world-catalog item.</param>
    private void OnThumbnailRequested(object? sender, ThumbnailTile tile)
    {
        if (tile is WorldCatalogThumbnailItem item && IsCurrentThumbnail(item)) _thumbnailLoader?.Request(item);
    }

    /// <summary>Records the focused current catalog identity without requesting that entry to open.</summary>
    /// <param name="sender">The gallery event source; unused.</param>
    /// <param name="tile">The focused tile, ignored when its catalog occurrence is no longer current.</param>
    private void OnThumbnailFocused(object? sender, ThumbnailTile tile)
    {
        if (tile is WorldCatalogThumbnailItem item && IsCurrentThumbnail(item)) _selectedEntryId = item.Reference.Id;
    }

    /// <summary>Routes a clicked world thumbnail through the current-occurrence activation guard.</summary>
    /// <param name="sender">The item-view event source; unused.</param>
    /// <param name="args">The click whose item is activated only when it is a world-catalog thumbnail.</param>
    private void OnThumbnailInvoked(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is WorldCatalogThumbnailItem item) ActivateThumbnail(item);
    }

    /// <summary>Records a current visible entry and requests it through the host's existing activation callback.</summary>
    /// <param name="item">The borrowed catalog thumbnail; stale occurrences are ignored.</param>
    /// <remarks>Updates the selected identity before invoking the host callback; callback failures propagate.</remarks>
    private void ActivateThumbnail(WorldCatalogThumbnailItem item)
    {
        if (!IsCurrentThumbnail(item)) return;
        _selectedEntryId = item.Reference.Id;
        _requestEntry(item.Reference);
    }

    /// <summary>Carries the selected entry between tree and thumbnail modes, refreshes items and updates visible controls.</summary>
    /// <param name="sender">The gallery event source; unused.</param>
    /// <param name="args">The mode-change event data; unused.</param>
    private void OnThumbnailModeChanged(object? sender, EventArgs args)
    {
        if (_thumbnailGallery?.ViewMode == BrowserViewMode.Thumbnails && Tree.SelectedNode is { } node &&
            _items.TryGetValue(node, out var value) && value is WorldEntry entry) _selectedEntryId = entry.Id;
        RefreshThumbnailItems();
        if (_thumbnailGallery?.ViewMode == BrowserViewMode.List) SelectEntry(_selectedEntryId);
        UpdateThumbnailVisibility();
    }

    /// <summary>Refreshes display text only; native pixels and the selected occurrence remain intact.</summary>
    private void RefreshThumbnailStrings()
    {
        _thumbnailSelector?.SetStrings(_strings);
        foreach (var item in _thumbnailItems.Values) item.SetStrings(_strings);
        if (_thumbnailGallery is { } gallery)
            AutomationProperties.SetName(gallery.ItemsView, _strings.GetString("World.Catalog"));
    }

    /// <summary>Detaches optional UI after the host has awaited thumbnail retirement.</summary>
    private void DisposeThumbnailControls()
    {
        if (_thumbnailGallery is not { } gallery) return;
        gallery.ThumbnailRequested -= OnThumbnailRequested;
        gallery.PreviewFocusChanged -= OnThumbnailFocused;
        gallery.ViewModeChanged -= OnThumbnailModeChanged;
        gallery.ItemsView.ItemClick -= OnThumbnailInvoked;
        gallery.Dispose();
        if (_thumbnailSelector is { } selector) _ = selector.DisposeAsync(); // No settings owner was supplied.
        _visibleThumbnails.Clear();
        _thumbnailItems.Clear();
    }
}
