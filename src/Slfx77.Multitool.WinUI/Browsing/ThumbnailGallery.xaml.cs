using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
            item.IsRealized = false;
            _realized.Remove(item);
            return;
        }

        // Normal bindings run first; marking phase zero handled would suppress tile captions and art.
        if (args.Phase == 0)
        {
            args.RegisterUpdateCallback(1, OnContainerContentChanging);
            return;
        }

        if (!ReferenceEquals(Tiles.ItemFromContainer(args.ItemContainer), item)) return;
        item.IsRealized = true;
        _realized.Add(item);
        ThumbnailRequested?.Invoke(this, item);
    }

    /// <summary>Detaches the prior observable source and retires visuals before observing replacement items.</summary>
    /// <param name="sender">The retained native gallery whose source changed.</param>
    /// <param name="property">The native ItemsSource property.</param>
    private void OnItemsSourceChanged(DependencyObject sender, DependencyProperty property)
    {
        if (_observedSource is not null) _observedSource.CollectionChanged -= OnItemsChanged;
        ReleaseRealizedTiles();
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

    /// <summary>Detaches recycling callbacks and releases every realized tile's native bitmap.</summary>
    /// <remarks>The caller retires its source loader before disposing this view. Repeated disposal is harmless.</remarks>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Tiles.ContainerContentChanging -= OnContainerContentChanging;
        Tiles.UnregisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, _itemsSourceToken);
        if (_observedSource is not null) _observedSource.CollectionChanged -= OnItemsChanged;
        _observedSource = null;
        ThumbnailRequested = null;
        ReleaseRealizedTiles();
    }
}
