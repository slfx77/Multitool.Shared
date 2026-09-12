using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Presents AWT's virtualized thumbnail tiles with shared container and bitmap lifecycle.</summary>
/// <remarks>Each tile belongs to one gallery. Source decoding and export selection remain separate from native preview focus.</remarks>
public sealed partial class ThumbnailGallery : UserControl, IDisposable
{
    private readonly HashSet<ThumbnailTile> _realized = [];
    private readonly long _itemsSourceToken;
    private INotifyCollectionChanged? _observedSource;
    private bool _disposed;
    private BrowserViewMode _viewMode = BrowserViewMode.Thumbnails;
    private readonly double[] _verticalOffsets = new double[2];
    private double? _pendingOffset;

    /// <summary>The source-art cell size in device-independent pixels, before label and container spacing.</summary>
    public const int ThumbnailCellDips = 96;

    /// <summary>Creates the retained native gallery, tile template and recycling subscriptions.</summary>
    public ThumbnailGallery()
    {
        InitializeComponent();
        _itemsSourceToken = Tiles.RegisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, OnItemsSourceChanged);
    }

    /// <summary>The native view used for source binding, preview focus, keyboard navigation and scrolling.</summary>
    public GridView ItemsView => Tiles;

    /// <summary>The current virtualized presentation of the same source and selected item.</summary>
    /// <remarks>Changing layout never replaces ItemsSource or raises a new preview selection.</remarks>
    public BrowserViewMode ViewMode
    {
        get => _viewMode;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (value is not (BrowserViewMode.List or BrowserViewMode.Thumbnails))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_viewMode == value) return;
            _verticalOffsets[(int)_viewMode] = _pendingOffset ?? FindScrollViewer(Tiles)?.VerticalOffset ?? 0;
            CancelScrollRestore();
            ReleaseRealizedTiles();
            _viewMode = value;
            Tiles.ItemsPanel = (ItemsPanelTemplate)Resources[value == BrowserViewMode.List ? "ListPanel" : "ThumbnailPanel"];
            Tiles.ItemTemplate = (DataTemplate)Resources[value == BrowserViewMode.List ? "ListTemplate" : "ThumbnailTemplate"];
            RestoreScrollAfterLayout(_verticalOffsets[(int)value]);
            ViewModeChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Raised after a presentation change; source ownership and export checks are unchanged.</summary>
    public event EventHandler? ViewModeChanged;

    /// <summary>Requests thumbnail work after a current tile's normal template-binding phase.</summary>
    /// <remarks>The application connects its typed shared thumbnail loader; recycling never changes export selection.</remarks>
    public event EventHandler<ThumbnailTile>? ThumbnailRequested;

    /// <summary>Releases recycled bitmaps and requests only tiles whose native bindings have completed.</summary>
    /// <param name="sender">The retained native gallery.</param>
    /// <param name="args">The current item, realization phase and recycle state.</param>
    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (_disposed || args.Item is not ThumbnailTile item) return;
        if (args.InRecycleQueue)
        {
            args.ItemContainer.ClearValue(AutomationProperties.NameProperty);
            args.ItemContainer.ClearValue(AutomationProperties.HelpTextProperty);
            args.ItemContainer.ClearValue(ToolTipService.ToolTipProperty);
            item.IsRealized = false;
            _realized.Remove(item);
            return;
        }

        // Normal bindings run first; marking phase zero handled would suppress tile captions and art.
        if (args.Phase == 0)
        {
            BindMetadata(args.ItemContainer, item, AutomationProperties.NameProperty, nameof(ThumbnailTile.DisplayName));
            BindMetadata(args.ItemContainer, item, AutomationProperties.HelpTextProperty, nameof(ThumbnailTile.Metadata));
            BindMetadata(args.ItemContainer, item, ToolTipService.ToolTipProperty, nameof(ThumbnailTile.Metadata));
            if (_viewMode != BrowserViewMode.Thumbnails) return;
            args.RegisterUpdateCallback(1, OnContainerContentChanging);
            return;
        }

        if (_viewMode != BrowserViewMode.Thumbnails) return;
        if (!ReferenceEquals(Tiles.ItemFromContainer(args.ItemContainer), item)) return;
        item.IsRealized = true;
        _realized.Add(item);
        ThumbnailRequested?.Invoke(this, item);
    }

    /// <summary>Keeps complete metadata on the keyboard-focusable native container through language changes.</summary>
    private static void BindMetadata(FrameworkElement container, ThumbnailTile item,
        DependencyProperty property, string path) => container.SetBinding(property,
            new Binding { Source = item, Path = new PropertyPath(path), Mode = BindingMode.OneWay });

    /// <summary>Detaches the prior observable source and retires visuals before observing replacement items.</summary>
    /// <param name="sender">The retained native gallery whose source changed.</param>
    /// <param name="property">The native ItemsSource property.</param>
    private void OnItemsSourceChanged(DependencyObject sender, DependencyProperty property)
    {
        if (_observedSource is not null) _observedSource.CollectionChanged -= OnItemsChanged;
        ReleaseRealizedTiles();
        ResetScrollPositions();
        _observedSource = Tiles.ItemsSource as INotifyCollectionChanged;
        if (_observedSource is not null) _observedSource.CollectionChanged += OnItemsChanged;
    }

    /// <summary>Releases removed or reset items even when the platform reuses their containers without a recycle notification.</summary>
    /// <param name="sender">The current observable source.</param>
    /// <param name="args">The source mutation, including removed items when available.</param>
    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _observedSource)) return;
        if (args.Action == NotifyCollectionChangedAction.Reset)
        {
            ReleaseRealizedTiles();
            ResetScrollPositions();
            return;
        }
        if (args.Action is not (NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace) ||
            args.OldItems is null) return;
        foreach (var previous in args.OldItems)
        {
            if (previous is ThumbnailTile item && _realized.Remove(item)) item.IsRealized = false;
        }
    }

    /// <summary>Clears the native bitmap references of currently realized tiles without modifying source or selection.</summary>
    private void ReleaseRealizedTiles()
    {
        foreach (var item in _realized) item.IsRealized = false;
        _realized.Clear();
    }

    /// <summary>Starts new source or filter results at the beginning in both layouts.</summary>
    public void ResetScrollPositions()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Array.Clear(_verticalOffsets);
        RestoreScrollAfterLayout(0);
    }

    /// <summary>Waits for native layout before restoring an offset; no forced layout or render tick is used.</summary>
    private void RestoreScrollAfterLayout(double offset)
    {
        CancelScrollRestore();
        _pendingOffset = offset;
        Tiles.LayoutUpdated += OnLayoutUpdated;
    }

    /// <summary>Applies the pending offset only to the current layout and then detaches its one-shot observer.</summary>
    private void OnLayoutUpdated(object? sender, object args)
    {
        if (_disposed || _pendingOffset is not { } offset) { CancelScrollRestore(); return; }
        if (_viewMode == BrowserViewMode.List && Tiles.ItemsPanelRoot is not ItemsStackPanel ||
            _viewMode == BrowserViewMode.Thumbnails && Tiles.ItemsPanelRoot is not ItemsWrapGrid) return;
        if (!Tiles.IsLoaded || Tiles.ActualHeight <= 0 || FindScrollViewer(Tiles) is not { } scroll) return;
        CancelScrollRestore();
        scroll.ChangeView(null, Math.Min(offset, scroll.ScrollableHeight), null, disableAnimation: true);
    }

    /// <summary>Invalidates pending work on source replacement, another mode change or disposal.</summary>
    private void CancelScrollRestore()
    {
        Tiles.LayoutUpdated -= OnLayoutUpdated;
        _pendingOffset = null;
    }

    /// <summary>Finds only the native item view's scroll host without descending into realized item templates.</summary>
    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer scroll) return scroll;
        if (root is ItemsPresenter) return null;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            if (FindScrollViewer(VisualTreeHelper.GetChild(root, index)) is { } child) return child;
        return null;
    }

    /// <summary>Detaches recycling callbacks and releases every realized tile's native bitmap.</summary>
    /// <remarks>The caller retires its source loader before disposing this view. Repeated disposal is harmless.</remarks>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CancelScrollRestore();
        Tiles.ContainerContentChanging -= OnContainerContentChanging;
        Tiles.UnregisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, _itemsSourceToken);
        if (_observedSource is not null) _observedSource.CollectionChanged -= OnItemsChanged;
        _observedSource = null;
        ThumbnailRequested = null;
        ViewModeChanged = null;
        ReleaseRealizedTiles();
    }
}
