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

/// <summary>Owns optional catalog artwork, its native gallery and retryable provider retirement.</summary>
internal sealed class WorldCatalogThumbnails : IDisposable
{
    private readonly WorldCatalogPane _pane;
    private readonly Grid _layout;
    private readonly TextBlock _heading;
    private readonly TextBlock _empty;

    private readonly Dictionary<string, WorldCatalogThumbnailItem> _thumbnailItems = new(StringComparer.Ordinal);
    private readonly ObservableCollection<WorldCatalogThumbnailItem> _visibleThumbnails = [];
    private CancellationToken _thumbnailCancellation;
    private WorldCatalog? _thumbnailCatalog;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2213",
        Justification = "RetireAsync awaits its captured borrower before the provider owner and clears only the matching field; final host close awaits that barrier before Dispose.")]
    private ThumbnailLoader<WorldEntry>? _thumbnailLoader;
    private IWorldCatalogThumbnailProvider? _thumbnailProvider;
    private long _thumbnailRevision;
    private double _thumbnailScale = 1;
    private Task? _thumbnailScaleRefresh;
    private Task _thumbnailDrain = Task.CompletedTask;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2213",
        Justification = "RetireForDisposalAsync awaits selector retirement before the host calls Dispose; source changes intentionally retain the selector, and failed final retirement retains this owner.")]
    private WorldCatalogSelector? _thumbnailSelector;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2213",
        Justification =
            "RetireAsync drains the current borrower before this original provider owner; the host awaits RetireForDisposalAsync before synchronous pane disposal, and failure retains every unfinished owner.")]
    private ThumbnailLoader<WorldEntry>? _thumbnailSourceOwner;

    private IWorldCatalogThumbnailProvider? _unadoptedThumbnailProvider;

    internal WorldCatalogThumbnails(WorldCatalogPane pane, Grid layout, TextBlock heading, TextBlock empty)
    {
        _pane = pane;
        _layout = layout;
        _heading = heading;
        _empty = empty;
    }

    /// <summary>The optional retained gallery, for the existing native world probe.</summary>
    internal ThumbnailGallery? Gallery { get; private set; }

    /// <summary>Stops publication immediately; the retained loader remains reachable until asynchronous retirement succeeds.</summary>
    internal void Cancel()
    {
        ++_thumbnailRevision;
        _thumbnailCatalog = null;
        _thumbnailProvider = null;
        Gallery?.ClearPreviewFocus();
        _visibleThumbnails.Clear();
        foreach (var item in _thumbnailItems.Values)
        {
            item.Reset();
        }

        _thumbnailItems.Clear();
        if (_thumbnailLoader is { } loader)
        {
            _thumbnailDrain = loader.ClearSessionAsync().AsTask();
        }

        UpdateThumbnailVisibility();
    }

    /// <summary>Drains the current worker before the original provider owner; failures retain each unfinished owner for retry.</summary>
    internal async Task RetireAsync()
    {
        Cancel();
        var refresh = _thumbnailScaleRefresh;
        var loader = _thumbnailLoader;
        var owner = _thumbnailSourceOwner;
        var unadopted = _unadoptedThumbnailProvider;
        if (refresh is not null)
        {
            await refresh.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext |
                                         ConfigureAwaitOptions.SuppressThrowing);
        }

        // ClearSessionAsync already tails all overlapping detached workers, including their failures.
        await _thumbnailDrain;

        if (loader is not null && !ReferenceEquals(loader, owner))
        {
            await loader.DisposeAsync();
            if (ReferenceEquals(loader, _thumbnailLoader))
            {
                _thumbnailLoader = null;
            }
        }

        if (owner is null)
        {
            if (unadopted is not null)
            {
                await unadopted.DisposeAsync();
                if (ReferenceEquals(unadopted, _unadoptedThumbnailProvider))
                {
                    _unadoptedThumbnailProvider = null;
                }
            }

            return;
        }

        await owner.DisposeAsync();
        if (ReferenceEquals(owner, _thumbnailLoader))
        {
            _thumbnailLoader = null;
        }

        if (ReferenceEquals(owner, _thumbnailSourceOwner))
        {
            _thumbnailSourceOwner = null;
        }
    }

    /// <summary>Drains final UI ownership after source borrowers; source switches do not retire the selector.</summary>
    internal async Task RetireForDisposalAsync()
    {
        await RetireAsync();
        if (_thumbnailSelector is not null)
        {
            await _thumbnailSelector.DisposeAsync();
            _thumbnailSelector = null;
        }
    }

    /// <summary>Adopts a provider only after its predecessor retired; no source data is read on the UI thread.</summary>
    internal void SetProvider(IWorldCatalogThumbnailProvider provider, WorldCatalog catalog,
        CancellationToken token)
    {
        if (_thumbnailLoader is not null || _thumbnailSourceOwner is not null ||
            _unadoptedThumbnailProvider is not null)
        {
            throw new InvalidOperationException("The previous catalog thumbnail owner has not retired.");
        }

        // Assign the loader before any native event or decoder registration can fail. The host retains it for retry.
        _unadoptedThumbnailProvider = provider;
        var scale = Gallery?.ThumbnailScale ?? _pane.XamlRoot?.RasterizationScale ?? 1;
        var pixels = Math.Clamp((int)Math.Ceiling(96 * scale), 16, 512);
        _thumbnailLoader = new ThumbnailLoader<WorldEntry>(_pane.DispatcherQueue, pixels, scale,
            maximumCacheEntries: 256, maximumCacheBytes: 16L * 1024 * 1024, decoderOwner: provider);
        _thumbnailSourceOwner = _thumbnailLoader;
        _unadoptedThumbnailProvider = null;
        _thumbnailProvider = provider;
        _thumbnailCatalog = catalog;
        _thumbnailCancellation = token;
        _thumbnailScale = double.NaN;
        ++_thumbnailRevision;
        BeginThumbnailSession(_thumbnailLoader, provider, catalog, token);
        _thumbnailScale = scale;
        EnsureThumbnailControls();
        RefreshItems();
        UpdateThumbnailVisibility();
    }

    /// <summary>Binds a worker to the original provider and exact catalog without transferring their ownership.</summary>
    private static void BeginThumbnailSession(ThumbnailLoader<WorldEntry> loader,
        IWorldCatalogThumbnailProvider provider, WorldCatalog catalog, CancellationToken token)
    {
        loader.BeginContentSession((entry, extent, cancellation) =>
        {
            cancellation.ThrowIfCancellationRequested();
            if (entry.SourceGeneration != catalog.SourceGeneration ||
                !catalog.TryGetEntry(entry.Id, out var current) || !ReferenceEquals(current, entry))
            {
                return null;
            }

            // This callback runs only on ThumbnailLoader's worker. Providers may not depend on UI dispatch.
            return provider.RenderAsync(entry, extent, cancellation).AsTask().GetAwaiter().GetResult();
        }, token);
    }

    /// <summary>Observes one coalesced artwork refresh without resetting the selected world or catalog rows.</summary>
    private async void OnThumbnailScaleChanged(object? sender, EventArgs args)
    {
        if (_pane.IsDisposed || _thumbnailProvider is not { } provider || _thumbnailCatalog is not { } catalog ||
            Gallery is not { } gallery || _thumbnailCancellation.IsCancellationRequested ||
            (_thumbnailLoader is not null && _thumbnailScale == gallery.ThumbnailScale) ||
            _thumbnailScaleRefresh is { IsCompleted: false })
        {
            return;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _thumbnailScaleRefresh = completion.Task;
        _ = RefreshThumbnailScaleAsync(provider, catalog, _thumbnailRevision, completion, _thumbnailCancellation);
        try
        {
            await completion.Task;
        }
        catch (Exception failure)
        {
            // The failed worker and original provider remain owned for source-close retry.
            System.Diagnostics.Debug.WriteLine($"World thumbnail scale refresh failed: {failure}");
        }
    }

    /// <summary>Drains only artwork workers; the first loader retains the same provider until source retirement.</summary>
    /// <returns>Completion after the registered outcome is settled.</returns>
    private async Task RefreshThumbnailScaleAsync(IWorldCatalogThumbnailProvider provider, WorldCatalog catalog,
        long revision, TaskCompletionSource completion, CancellationToken token)
    {
        bool IsCurrent()
        {
            return !_pane.IsDisposed && revision == _thumbnailRevision && !token.IsCancellationRequested &&
                   ReferenceEquals(provider, _thumbnailProvider) && ReferenceEquals(catalog, _thumbnailCatalog);
        }

        try
        {
            while (IsCurrent() && Gallery is { } gallery &&
                   (_thumbnailLoader is null || _thumbnailScale != gallery.ThumbnailScale))
            {
                if (_thumbnailLoader is { } previous)
                {
                    if (ReferenceEquals(previous, _thumbnailSourceOwner))
                    {
                        await previous.ClearSessionAsync();
                    }
                    else
                    {
                        await previous.DisposeAsync();
                    }

                    if (ReferenceEquals(previous, _thumbnailLoader))
                    {
                        _thumbnailLoader = null;
                    }
                }

                if (!IsCurrent())
                {
                    break;
                }

                foreach (var tile in _thumbnailItems.Values.ToArray())
                {
                    tile.Reset();
                    if (!IsCurrent())
                    {
                        break;
                    }
                }

                if (!IsCurrent())
                {
                    break;
                }

                var scale = gallery.ThumbnailScale;
                var pixels = Math.Clamp((int)Math.Ceiling(96 * scale), 16, 512);
                // Only the first loader owns the provider. Source teardown drains this borrower first.
                _thumbnailScale = double.NaN;
                _thumbnailLoader = new ThumbnailLoader<WorldEntry>(_pane.DispatcherQueue, pixels, scale,
                    256, 16L * 1024 * 1024);
                BeginThumbnailSession(_thumbnailLoader, provider, catalog, token);
                _thumbnailScale = scale;
                foreach (var tile in _visibleThumbnails.ToArray())
                {
                    if (!IsCurrent())
                    {
                        break;
                    }

                    if (tile.IsRealized && IsCurrentThumbnail(tile))
                    {
                        _thumbnailLoader.Request(tile);
                    }
                }
            }

            completion.TrySetResult();
        }
        catch (Exception failure)
        {
            completion.TrySetException(failure);
        }
    }

    /// <summary>Creates optional gallery controls once; catalogs without a provider retain their original lazy tree.</summary>
    private void EnsureThumbnailControls()
    {
        if (Gallery is not null)
        {
            return;
        }

        var layout = _layout;
        var gallery = new ThumbnailGallery { ViewMode = BrowserViewMode.List };
        Gallery = gallery;
        gallery.ItemsView.ItemsSource = _visibleThumbnails;
        gallery.ItemsView.SelectionMode = ListViewSelectionMode.Single;
        gallery.ItemsView.IsItemClickEnabled = true;
        gallery.ConfigurePreviewFocus(() => _pane.IsDisposed || _thumbnailProvider is null,
            tile => tile is WorldCatalogThumbnailItem item && IsCurrentThumbnail(item));
        gallery.ThumbnailRequested += OnThumbnailRequested;
        gallery.ThumbnailScaleChanged += OnThumbnailScaleChanged;
        gallery.PreviewFocusChanged += OnThumbnailFocused;
        gallery.ViewModeChanged += OnThumbnailModeChanged;
        gallery.ItemsView.ItemClick += OnThumbnailInvoked;
        AutomationProperties.SetAutomationId(gallery, "World.Catalog.Thumbnails");
        AutomationProperties.SetAutomationId(gallery.ItemsView, "World.Catalog.ThumbnailItems");
        AutomationProperties.SetName(gallery.ItemsView, _pane.Strings.GetString("World.Catalog"));
        Grid.SetRow(gallery, 3);
        layout.Children.Insert(layout.Children.IndexOf(_empty), gallery);
        _thumbnailSelector = new WorldCatalogSelector();
        var selector = _thumbnailSelector.View;
        selector.Initialize(gallery, _pane.Strings);
        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.Children.Remove(_heading);
        header.Children.Add(_heading);
        Grid.SetColumn(selector, 1);
        header.Children.Add(selector);
        layout.Children.Add(header);
    }

    /// <summary>
    ///     Projects matching catalog entries only after thumbnail mode is requested, in the filter's order (a search's
    ///     name matches first, as the tree lists them); never opens a map.
    /// </summary>
    internal void RefreshItems()
    {
        if (Gallery?.ViewMode != BrowserViewMode.Thumbnails || _thumbnailProvider is not { } provider ||
            _pane.Catalog is null || _pane.Filter is not { } filter)
        {
            return;
        }

        _visibleThumbnails.Clear();
        foreach (var entry in filter.GetAllVisibleEntries())
        {
            if (!_thumbnailItems.TryGetValue(entry.Id, out var item))
            {
                item = new WorldCatalogThumbnailItem
                {
                    Reference = entry,
                    DisplayName = string.IsNullOrWhiteSpace(entry.Label) ? entry.Id : entry.Label,
                    SupportsArtwork = provider.CanRender(entry)
                };
                item.SetStrings(_pane.Strings);
                _thumbnailItems.Add(entry.Id, item);
            }

            _visibleThumbnails.Add(item);
        }

        Select(_pane.SelectedEntryId);
    }

    /// <summary>Shows the original tree for List and unsupported sources.</summary>
    private void UpdateThumbnailVisibility()
    {
        var enabled = !_pane.IsDisposed && _thumbnailProvider is not null;
        var showTiles = enabled && Gallery?.ViewMode == BrowserViewMode.Thumbnails;
        _pane.Tree.Visibility = showTiles ? Visibility.Collapsed : Visibility.Visible;
        if (Gallery is { } gallery)
        {
            gallery.Visibility = showTiles ? Visibility.Visible : Visibility.Collapsed;
        }

        if (_thumbnailSelector is { } selector)
        {
            selector.View.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Reflects opened or focused identity without activating it again.</summary>
    internal void Select(string? entryId)
    {
        if (Gallery is { } gallery)
        {
            gallery.ItemsView.SelectedItem = entryId is not null &&
                                             _thumbnailItems.TryGetValue(entryId, out var item) &&
                                             _visibleThumbnails.Contains(item)
                ? item
                : null;
        }
    }

    /// <summary>Checks that a visible thumbnail still belongs to this live provider and the exact current catalog occurrence.</summary>
    /// <returns>True only when the pane, source generation, entry reference and visible membership still match.</returns>
    private bool IsCurrentThumbnail(WorldCatalogThumbnailItem item)
    {
        return !_pane.IsDisposed && _thumbnailProvider is not null &&
               _pane.Catalog is { } catalog && item.Reference.SourceGeneration == catalog.SourceGeneration &&
               catalog.TryGetEntry(item.Reference.Id, out var entry) && ReferenceEquals(entry, item.Reference) &&
               _visibleThumbnails.Contains(item);
    }

    /// <summary>Submits a current visible catalog thumbnail to the existing loader when one is available.</summary>
    private void OnThumbnailRequested(object? sender, ThumbnailTile tile)
    {
        if (tile is WorldCatalogThumbnailItem item && IsCurrentThumbnail(item))
        {
            _thumbnailLoader?.Request(item);
        }
    }

    /// <summary>Records the focused current catalog identity without requesting that entry to open.</summary>
    private void OnThumbnailFocused(object? sender, ThumbnailTile tile)
    {
        if (tile is WorldCatalogThumbnailItem item && IsCurrentThumbnail(item))
        {
            _pane.SelectedEntryId = item.Reference.Id;
        }
    }

    /// <summary>Routes a clicked world thumbnail through the current-occurrence activation guard.</summary>
    private void OnThumbnailInvoked(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is WorldCatalogThumbnailItem item)
        {
            ActivateThumbnail(item);
        }
    }

    /// <summary>Records a current visible entry and requests it through the host's existing activation callback.</summary>
    /// <remarks>Updates the selected identity before invoking the host callback; callback failures propagate.</remarks>
    private void ActivateThumbnail(WorldCatalogThumbnailItem item)
    {
        if (!IsCurrentThumbnail(item))
        {
            return;
        }

        _pane.SelectedEntryId = item.Reference.Id;
        _pane.RequestEntry(item.Reference);
    }

    /// <summary>Carries the selected entry between tree and thumbnail modes, refreshes items and updates visible controls.</summary>
    private void OnThumbnailModeChanged(object? sender, EventArgs args)
    {
        if (Gallery?.ViewMode == BrowserViewMode.Thumbnails && _pane.SelectedTreeEntry is { } entry)
        {
            _pane.SelectedEntryId = entry.Id;
        }

        RefreshItems();
        if (Gallery?.ViewMode == BrowserViewMode.List)
        {
            _pane.SelectEntry(_pane.SelectedEntryId);
        }

        UpdateThumbnailVisibility();
    }

    /// <summary>Refreshes display text only; native pixels and the selected occurrence remain intact.</summary>
    internal void RefreshStrings()
    {
        _thumbnailSelector?.View.SetStrings(_pane.Strings);
        foreach (var item in _thumbnailItems.Values)
        {
            item.SetStrings(_pane.Strings);
        }

        if (Gallery is { } gallery)
        {
            AutomationProperties.SetName(gallery.ItemsView, _pane.Strings.GetString("World.Catalog"));
        }
    }

    /// <summary>Detaches optional UI after the host has awaited thumbnail retirement.</summary>
    public void Dispose()
    {
        if (Gallery is not { } gallery)
        {
            return;
        }

        gallery.ThumbnailRequested -= OnThumbnailRequested;
        gallery.ThumbnailScaleChanged -= OnThumbnailScaleChanged;
        gallery.PreviewFocusChanged -= OnThumbnailFocused;
        gallery.ViewModeChanged -= OnThumbnailModeChanged;
        gallery.ItemsView.ItemClick -= OnThumbnailInvoked;
        gallery.Dispose();
        _visibleThumbnails.Clear();
        _thumbnailItems.Clear();
    }
}
