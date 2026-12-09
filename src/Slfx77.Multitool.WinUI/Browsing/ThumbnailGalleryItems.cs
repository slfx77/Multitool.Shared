using System.Collections;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Owns source notifications and reference-counted native container realization.</summary>
internal sealed class ThumbnailGalleryItems
{
    private readonly ThumbnailGallery _gallery;
    private readonly Dictionary<ThumbnailTile, int> _realized = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<FrameworkElement, ThumbnailTile> _realizedContainers = new(ReferenceEqualityComparer.Instance);
    private INotifyCollectionChanged? _observedSource;
    private long _itemsSourceToken;

    internal ThumbnailGalleryItems(ThumbnailGallery gallery) => _gallery = gallery;

    internal void ObserveSource()
    {
        _itemsSourceToken = _gallery.ItemsView.RegisterPropertyChangedCallback(
            ItemsControl.ItemsSourceProperty, OnItemsSourceChanged);
    }

    internal void StopObservingSource()
    {
        _gallery.ItemsView.UnregisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, _itemsSourceToken);
        if (_observedSource is not null)
        {
            _observedSource.CollectionChanged -= OnItemsChanged;
        }
        _observedSource = null;
    }

    internal void RetireAbsent(Predicate<ThumbnailTile> isCurrent)
    {
        var realized = _realizedContainers.ToArray();
        foreach (var pair in realized.Where(pair => !isCurrent(pair.Value)))
        {
            RetireContainer(pair.Key, pair.Value);
        }
    }

    /// <summary>Releases recycled bitmaps and requests only tiles whose native bindings have completed.</summary>
    /// <param name="sender">The retained native gallery.</param>
    /// <param name="args">The current item, realization phase and recycle state.</param>
    internal void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (_gallery.IsDisposed)
        {
            return;
        }

        if (args.InRecycleQueue)
        {
            // A shared table's items are its rows; the gallery tracks the tile each row shows.
            var recycledTile = _gallery.TileOf(args.Item);
            if (recycledTile is not null &&
                _realizedContainers.TryGetValue(args.ItemContainer, out var current) &&
                !ReferenceEquals(current, recycledTile))
            {
                return;
            }

            args.ItemContainer.ClearValue(AutomationProperties.NameProperty);
            args.ItemContainer.ClearValue(AutomationProperties.HelpTextProperty);
            args.ItemContainer.ClearValue(ToolTipService.ToolTipProperty);
            RetireContainer(args.ItemContainer, recycledTile);
            return;
        }

        if (_gallery.TileOf(args.Item) is not { } item)
        {
            RetireContainer(args.ItemContainer);
            return;
        }

        // Normal bindings run first; marking phase zero handled would suppress tile captions and art.
        if (args.Phase == 0)
        {
            if (_realizedContainers.TryGetValue(args.ItemContainer, out var previous) &&
                !ReferenceEquals(previous, item))
            {
                RetireContainer(args.ItemContainer, previous);
            }

            BindMetadata(args.ItemContainer, item, AutomationProperties.NameProperty,
                nameof(ThumbnailTile.DisplayName));
            BindMetadata(args.ItemContainer, item, AutomationProperties.HelpTextProperty,
                nameof(ThumbnailTile.PresentationMetadata));
            BindMetadata(args.ItemContainer, item, ToolTipService.ToolTipProperty,
                nameof(ThumbnailTile.PresentationMetadata));
            if (!_gallery.RequestsThumbnails)
            {
                return;
            }

            args.RegisterUpdateCallback(1, OnContainerContentChanging);
            return;
        }

        if (!_gallery.RequestsThumbnails)
        {
            return;
        }

        if (_gallery.ViewMode == BrowserViewMode.Thumbnails &&
            _gallery.ItemsView.ItemsPanelRoot is ItemsWrapGrid panel &&
            args.ItemContainer.ContentTemplateRoot is FrameworkElement content)
        {
            // The wrap slot is known before arrange; ActualWidth can still be zero in this phase.
            // Read the panel's logical width rather than making content measurement depend on itself.
            var margin = args.ItemContainer.Margin;
            var padding = args.ItemContainer.Padding;
            content.MaxWidth = Math.Max(0, panel.ItemWidth - margin.Left - margin.Right -
                                           padding.Left - padding.Right);
        }

        RealizeAndRequest(args.ItemContainer, item, args.ItemIndex);
    }

    /// <summary>Realizes a container still bound to a current tile, places it and requests its thumbnail.</summary>
    /// <param name="container">The native container after its normal template-binding phase.</param>
    /// <param name="item">The exact tile the container was bound to.</param>
    /// <param name="index">The container's item index, which orders the tile's thumbnail work by the view.</param>
    private void RealizeAndRequest(FrameworkElement container, ThumbnailTile item, int index)
    {
        if (!ReferenceEquals(_gallery.TileOf(_gallery.ItemsView.ItemFromContainer(container)), item))
        {
            return;
        }

        if (_gallery.Groups.IsGrouped && !_gallery.Groups.ContainsTile(item))
        {
            return;
        }

        RealizeContainer(container, item);
        item.PlaceInView(_gallery.ViewOrder.Range, index);
        if (item.CanRequestThumbnail)
        {
            _gallery.RaiseThumbnailRequested(item);
        }
    }

    /// <summary>Realizes and requests the List panel's current containers once List-mode requests are switched on.</summary>
    /// <remarks>
    ///     Reads the native panel's realized cache range, so rows bound while requests were off are requested once;
    ///     unrealized rows wait for their ordinary container phases. No template, panel or scroll offset is replaced.
    ///     A wrap grid here is the previous Thumbnail panel awaiting regeneration; its replacement containers arrive
    ///     through ordinary phases instead.
    /// </remarks>
    internal void RequestRealizedContainers()
    {
        if (_gallery.ItemsView.ItemsPanelRoot is not ItemsStackPanel { FirstCacheIndex: >= 0 } panel)
        {
            return;
        }

        var last = panel.LastCacheIndex;
        for (var index = panel.FirstCacheIndex; index <= last; index++)
        {
            if (_gallery.ItemsView.ContainerFromIndex(index) is not FrameworkElement container ||
                _gallery.TileOf(_gallery.ItemsView.ItemFromContainer(container)) is not { } item)
            {
                continue;
            }

            if (_realizedContainers.TryGetValue(container, out var realized) && ReferenceEquals(realized, item))
            {
                continue;
            }

            RealizeAndRequest(container, item, index);
        }
    }

    /// <summary>Records each realized tile's item index again after a structural change shifted positions.</summary>
    /// <param name="range">The gallery's live view range.</param>
    /// <remarks>
    ///     Runs once in the layout pass after the change. A container the view no longer maps leaves its tile unplaced
    ///     until the container is bound again.
    /// </remarks>
    internal void RefreshPlacements(ThumbnailViewRange range)
    {
        foreach (var (container, item) in _realizedContainers)
        {
            item.PlaceInView(range, _gallery.ItemsView.IndexFromContainer(container));
        }
    }

    /// <summary>Tracks one native presentation while sharing a tile's visual until its last container retires.</summary>
    /// <param name="container">The current native item container.</param>
    /// <param name="item">The exact leaf object, which may also appear in another native container.</param>
    private void RealizeContainer(FrameworkElement container, ThumbnailTile item)
    {
        if (_realizedContainers.TryGetValue(container, out var previous))
        {
            if (ReferenceEquals(previous, item))
            {
                return;
            }

            RetireContainer(container, previous);
        }

        _realizedContainers.Add(container, item);
        _realized.TryGetValue(item, out var count);
        _realized[item] = count + 1;
        item.IsRealized = true;
    }

    /// <summary>Retires only a matching presentation; another current container keeps the tile's bitmap alive.</summary>
    /// <param name="container">The native container being recycled, rebound or removed.</param>
    /// <param name="expected">An optional old item that rejects a stale retirement after the container was rebound.</param>
    private void RetireContainer(FrameworkElement container, ThumbnailTile? expected = null)
    {
        if (!_realizedContainers.TryGetValue(container, out var item) ||
            (expected is not null && !ReferenceEquals(item, expected)))
        {
            return;
        }

        _realizedContainers.Remove(container);
        var count = _realized[item];
        if (count > 1)
        {
            _realized[item] = count - 1;
        }
        else
        {
            _realized.Remove(item);
            item.IsRealized = false;
        }
    }

    /// <summary>Keeps complete metadata on the keyboard-focusable native container through language changes.</summary>
    private static void BindMetadata(FrameworkElement container, ThumbnailTile item,
        DependencyProperty property, string path)
    {
        container.SetBinding(property,
            new Binding { Source = item, Path = new PropertyPath(path), Mode = BindingMode.OneWay });
    }

    /// <summary>Detaches the prior observable source and retires visuals before observing replacement items.</summary>
    /// <param name="sender">The retained native gallery whose source changed.</param>
    /// <param name="property">The native ItemsSource property.</param>
    private void OnItemsSourceChanged(DependencyObject sender, DependencyProperty property)
    {
        if (_gallery.Groups.IsGrouped && !_gallery.Groups.IsCurrentSource)
        {
            _gallery.Groups.Detach();
        }

        if (_observedSource is not null)
        {
            _observedSource.CollectionChanged -= OnItemsChanged;
        }

        ReleaseRealizedTiles();
        _gallery.ResetScrollPositions();
        _observedSource = !_gallery.Groups.IsGrouped ? _gallery.ItemsView.ItemsSource as INotifyCollectionChanged : null;
        if (_observedSource is not null)
        {
            _observedSource.CollectionChanged += OnItemsChanged;
        }

        _gallery.QueuePreviewFocusRestore();
    }

    /// <summary>Releases removed or reset items even when the platform reuses their containers without a recycle notification.</summary>
    /// <param name="sender">The current observable source.</param>
    /// <param name="args">The source mutation, including removed items when available.</param>
    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_gallery.IsDisposed || !ReferenceEquals(sender, _observedSource))
        {
            return;
        }

        _gallery.Viewport.Trace.Write("items-changed", nativeEvent: args);
        _gallery.QueuePreviewFocusRestore();
        if (args.Action == NotifyCollectionChangedAction.Reset)
        {
            ReleaseRealizedTiles();
            _gallery.ResetScrollPositions();
            return;
        }

        if (args.Action != NotifyCollectionChangedAction.Replace || !_gallery.Viewport.IsPublishing)
        {
            _gallery.Viewport.InvalidatePublicationScrollRestore();
        }

        if (args.Action != NotifyCollectionChangedAction.Replace)
        {
            // Added, removed or moved items shift the indices that order waiting thumbnail work.
            _gallery.ViewOrder.InvalidatePlacements();
        }

        if (args.Action is not (NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace) ||
            args.OldItems is null)
        {
            return;
        }

        var absent = new HashSet<ThumbnailTile>(
            args.OldItems.Cast<object?>().Select(_gallery.TileOf).OfType<ThumbnailTile>(),
            ReferenceEqualityComparer.Instance);
        // Read committed source contents, not native collection-view notification timing. A shared table's rows are
        // unique, so a removed row's tile is absent; scanning its rows for tiles would read every row per change.
        if (_gallery.TileResolver is null)
        {
            TableSourceItems.RemovePresent(absent,
                _gallery.ItemsView.ItemsSource as IEnumerable ?? _gallery.ItemsView.Items);
        }
        var realized = _realizedContainers.ToArray();
        foreach (var pair in realized.Where(pair => absent.Contains(pair.Value)))
        {
            RetireContainer(pair.Key, pair.Value);
        }
    }

    /// <summary>Clears the native bitmap references of currently realized tiles without modifying source or selection.</summary>
    internal void ReleaseRealizedTiles()
    {
        foreach (var item in _realized.Keys)
        {
            item.IsRealized = false;
        }

        _realized.Clear();
        _realizedContainers.Clear();
    }
}
