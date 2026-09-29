using System.Collections;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Presents AWT's virtualized thumbnail tiles with shared container and bitmap lifecycle.</summary>
/// <remarks>
///     Each tile belongs to one gallery. Source decoding and export selection remain separate from native preview
///     focus.
/// </remarks>
public sealed partial class ThumbnailGallery : UserControl, IDisposable
{
    /// <summary>The source-art cell size in device-independent pixels, before label and container spacing.</summary>
    public const int ThumbnailCellDips = 96;

    private readonly GroupStyle _groupStyle;
    private readonly long _itemsSourceToken;
    private readonly HashSet<INotifyCollectionChanged> _observedLeaves = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ThumbnailTile, int> _realized = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<FrameworkElement, ThumbnailTile> _realizedContainers =
        new(ReferenceEqualityComparer.Instance);

    private readonly double[] _verticalOffsets = new double[2];
    private bool _disposed;
    private bool? _flatCurrentItemSynchronization;
    private Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>> _groupMembers = new(ReferenceEqualityComparer.Instance);
    private IEnumerable<ThumbnailGroup>? _groups;
    private CollectionViewSource? _groupView;
    private UIElement? _listHeader;
    private DataTemplate? _listItemTemplate;
    private INotifyCollectionChanged? _observedGroups;
    private INotifyCollectionChanged? _observedSource;
    private double? _pendingOffset;
    private BrowserViewMode _viewMode = BrowserViewMode.Thumbnails;

    /// <summary>Creates the retained native gallery, tile template and recycling subscriptions.</summary>
    public ThumbnailGallery()
    {
        InitializeComponent();
        _groupStyle = new GroupStyle
        {
            HeaderTemplate = (DataTemplate)Resources["GroupHeaderTemplate"],
            HidesIfEmpty = false
        };
        _itemsSourceToken =
            Tiles.RegisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, OnItemsSourceChanged);
    }

    /// <summary>The native view used for source binding, preview focus, keyboard navigation and scrolling.</summary>
    public GridView ItemsView => Tiles;

    /// <summary>Provides an application's column schema while reusing the gallery's native table and lifecycle.</summary>
    /// <remarks>
    ///     The List template receives the same tile objects used by the thumbnail layout. Null uses the shared two-line
    ///     list row.
    /// </remarks>
    public DataTemplate? ListItemTemplate
    {
        get => _listItemTemplate;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_listItemTemplate, value)) return;
            _listItemTemplate = value;
            if (_viewMode == BrowserViewMode.List)
                Tiles.ItemTemplate = value ?? (DataTemplate)Resources["ListTemplate"];
        }
    }

    /// <summary>The retained column header displayed only in List mode.</summary>
    /// <remarks>
    ///     The caller owns column definitions and commands; the shared table behavior supplies resizing, sorting and
    ///     copying.
    /// </remarks>
    public UIElement? ListHeader
    {
        get => _listHeader;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_listHeader, value)) return;
            ListHeaderHost.Content = value;
            _listHeader = value;
            UpdateListHeaderVisibility();
        }
    }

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
            Tiles.ItemsPanel =
                (ItemsPanelTemplate)Resources[value == BrowserViewMode.List ? "ListPanel" : "ThumbnailPanel"];
            Tiles.ItemTemplate = value == BrowserViewMode.List
                ? _listItemTemplate ?? (DataTemplate)Resources["ListTemplate"]
                : (DataTemplate)Resources["ThumbnailTemplate"];
            UpdateListHeaderVisibility();
            RestoreScrollAfterLayout(_verticalOffsets[(int)value]);
            ViewModeChanged?.Invoke(this, EventArgs.Empty);
        }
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
        DetachGroups();
        ThumbnailRequested = null;
        ViewModeChanged = null;
        GroupExpansionRequested = null;
        ReleaseRealizedTiles();
        ListHeaderHost.Content = null;
        _listHeader = null;
        if (_listItemTemplate is not null && ReferenceEquals(Tiles.ItemTemplate, _listItemTemplate))
            Tiles.ClearValue(ItemsControl.ItemTemplateProperty);
        _listItemTemplate = null;
    }

    /// <summary>Raised after a presentation change; source ownership and export checks are unchanged.</summary>
    public event EventHandler? ViewModeChanged;

    /// <summary>Shows the existing header only when the selected presentation uses its column schema.</summary>
    private void UpdateListHeaderVisibility()
    {
        ListHeaderHost.Visibility =
            _viewMode == BrowserViewMode.List && _listHeader is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Requests thumbnail work after a current tile's normal template-binding phase.</summary>
    /// <remarks>The application connects its typed shared thumbnail loader; recycling never changes export selection.</remarks>
    public event EventHandler<ThumbnailTile>? ThumbnailRequested;

    /// <summary>Requests an application-owned expansion change without selecting or previewing a leaf.</summary>
    public event EventHandler<ThumbnailGroup>? GroupExpansionRequested;

    /// <summary>Presents existing group and leaf objects through the native grouped view.</summary>
    /// <param name="groups">
    ///     A repeatable UI-thread collection; observable outer and leaf collections retain their exact
    ///     notification identities.
    /// </param>
    /// <remarks>
    ///     The caller owns filtering, expansion and assets. Empty groups keep their headers. Mode changes retain
    ///     this source. Setting the same source is a no-op; replace observable contents to change its projection.
    ///     Native binding or source-enumeration failures propagate; this method does not promise rollback of native callbacks.
    /// </remarks>
    public void SetGroupedSource(IEnumerable<ThumbnailGroup> groups)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(groups);
        if (ReferenceEquals(groups, _groups)) return;
        var members = CollectGroupMembers(groups, null);
        var view = new CollectionViewSource
            { IsSourceGrouped = true, ItemsPath = new PropertyPath(nameof(ThumbnailGroup.Items)) };
        view.Source = groups;
        ClearGroupedSource();
        _flatCurrentItemSynchronization = Tiles.IsSynchronizedWithCurrentItem;
        _groups = groups;
        _groupView = view;
        _groupMembers = members;
        _observedGroups = groups as INotifyCollectionChanged;
        if (_observedGroups is not null) _observedGroups.CollectionChanged += OnGroupsChanged;
        ObserveGroupLeaves();
        Tiles.IsSynchronizedWithCurrentItem = false;
        Tiles.GroupStyle.Add(_groupStyle);
        Tiles.ItemsSource = view.View;
    }

    /// <summary>Detaches grouped presentation so the caller can reuse the same gallery with a flat source.</summary>
    /// <remarks>Assets and source collections remain caller-owned. An active grouped native source is cleared.</remarks>
    public void ClearGroupedSource()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_groupView is null) return;
        DetachGroups();
    }

    /// <summary>Forwards only current, enabled group-header activation and leaves native preview selection alone.</summary>
    /// <param name="sender">The native header button whose data context identifies the group.</param>
    /// <param name="args">Keyboard or pointer activation, separate from leaf selection.</param>
    private void OnGroupHeaderClick(object sender, RoutedEventArgs args)
    {
        if (_disposed || sender is not FrameworkElement { DataContext: ThumbnailGroup group } ||
            !group.CanExpand || !_groupMembers.ContainsKey(group)) return;
        GroupExpansionRequested?.Invoke(this, group);
    }

    /// <summary>Initializes mixed checks whose null display value equals the attached property's default.</summary>
    /// <param name="sender">The realized group or tile checkbox.</param>
    /// <param name="args">The native loaded notification after template binding.</param>
    private void OnCheckLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is CheckBox checkBox)
            InitializeExportCheck(checkBox);
    }

    /// <summary>Initializes a custom list template's check using the same nullable state as built-in templates.</summary>
    /// <param name="checkBox">The realized checkbox whose CheckBoxState binding supplies its display value.</param>
    /// <exception cref="ArgumentNullException">The checkbox is null.</exception>
    /// <remarks>Call from the custom template's Loaded handler on the owning UI thread.</remarks>
    public void InitializeExportCheck(CheckBox checkBox)
    {
        ArgumentNullException.ThrowIfNull(checkBox);
        if (!_disposed) checkBox.IsChecked = (bool?)CheckBoxState.GetValue(checkBox);
    }

    /// <summary>Forwards user activation once while source notifications remain display-only.</summary>
    /// <param name="sender">The current native checkbox; its checked value carries the requested toggle.</param>
    /// <param name="args">Pointer, keyboard or automation activation, independent of preview focus.</param>
    /// <remarks>Restore the committed state even when an adapter rejects a stale request or throws.</remarks>
    private void OnCheckClick(object sender, RoutedEventArgs args)
    {
        if (sender is CheckBox checkBox) ApplyExportCheck(checkBox);
    }

    /// <summary>Applies a custom list template's user check through current membership and recycled-container validation.</summary>
    /// <param name="checkBox">The activating checkbox hosted beneath this gallery's current native item view.</param>
    /// <exception cref="ArgumentNullException">The checkbox is null.</exception>
    /// <remarks>
    ///     Call from the custom template's Click handler. The captured adapter validates its source authority;
    ///     this gallery rejects obsolete visuals and restores committed state even when that adapter throws.
    /// </remarks>
    public void ApplyExportCheck(CheckBox checkBox)
    {
        ArgumentNullException.ThrowIfNull(checkBox);
        try
        {
            if (_disposed || !IsCurrentCheckContainer(checkBox, out var container)) return;
            switch (checkBox.DataContext)
            {
                case ThumbnailTile tile when tile.CanCheck && container is not null &&
                                             ReferenceEquals(Tiles.ItemFromContainer(container), tile) &&
                                             ContainsCurrentTile(tile):
                    tile.IsChecked = checkBox.IsChecked == true;
                    break;
                case ThumbnailGroup group when group.CanCheck && _groupMembers.ContainsKey(group):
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

    /// <summary>Admits only checks still inside this native view, independently of thumbnail decoding.</summary>
    /// <param name="checkBox">The activating checkbox, possibly retained after recycling.</param>
    /// <param name="container">Its nearest tile container, or null for a group header.</param>
    /// <returns>True when the loaded checkbox's visual ancestry reaches the current gallery view.</returns>
    private bool IsCurrentCheckContainer(CheckBox checkBox, out GridViewItem? container)
    {
        container = null;
        if (!checkBox.IsLoaded) return false;
        for (DependencyObject? current = checkBox; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, Tiles)) return true;
            if (container is null && current is GridViewItem itemContainer) container = itemContainer;
        }

        return false;
    }

    /// <summary>Checks committed source membership even if native recycling has not caught up with a replacement.</summary>
    /// <param name="tile">The exact tile identity carried by the activating control.</param>
    /// <returns>Whether the current source still contains that tile; flat scans run only for explicit activation.</returns>
    private bool ContainsCurrentTile(ThumbnailTile tile)
    {
        if (_groupView is not null) return _groupMembers.Values.Any(members => members.Contains(tile));
        foreach (var item in Tiles.ItemsSource as IEnumerable ?? Tiles.Items)
            if (ReferenceEquals(item, tile))
                return true;
        return false;
    }

    /// <summary>Snapshots reference membership for bitmap retirement without replacing group or tile objects.</summary>
    /// <param name="groups">The current repeatable outer projection.</param>
    /// <param name="previous">Membership already maintained by leaf notifications, or null for a new source.</param>
    /// <returns>One reference-identity set per distinct group object.</returns>
    private static Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>> CollectGroupMembers(
        IEnumerable<ThumbnailGroup> groups, Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>>? previous)
    {
        var result = new Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>>(ReferenceEqualityComparer.Instance);
        foreach (var group in groups)
        {
            ArgumentNullException.ThrowIfNull(group);
            if (result.ContainsKey(group)) continue;
            result.Add(group, previous is not null && previous.TryGetValue(group, out var members)
                ? members
                : new HashSet<ThumbnailTile>(group.Items, ReferenceEqualityComparer.Instance));
        }

        return result;
    }

    /// <summary>Observes each exact leaf collection once, including covariant typed read-only collections.</summary>
    private void ObserveGroupLeaves()
    {
        foreach (var source in _observedLeaves) source.CollectionChanged -= OnGroupLeavesChanged;
        _observedLeaves.Clear();
        foreach (var group in _groupMembers.Keys)
            if (group.Items is INotifyCollectionChanged source && _observedLeaves.Add(source))
                source.CollectionChanged += OnGroupLeavesChanged;
    }

    /// <summary>Reconciles group subscriptions and retires only visuals absent from the current projection.</summary>
    /// <param name="sender">The exact observed outer projection.</param>
    /// <param name="args">The committed group collection change.</param>
    private void OnGroupsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_disposed || _groups is null || !ReferenceEquals(sender, _observedGroups)) return;
        _groupMembers = CollectGroupMembers(_groups, _groupMembers);
        ObserveGroupLeaves();
        ReleaseAbsentGroupTiles();
    }

    /// <summary>Updates only changed leaf memberships, preserving unrelated groups' realized artwork.</summary>
    /// <param name="sender">The exact observed leaf collection, including its original generic runtime type.</param>
    /// <param name="args">The committed leaf collection change.</param>
    private void OnGroupLeavesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_disposed || sender is not INotifyCollectionChanged source || !_observedLeaves.Contains(source)) return;
        foreach (var group in _groupMembers.Keys.ToArray())
            if (ReferenceEquals(group.Items, sender))
                _groupMembers[group] = new HashSet<ThumbnailTile>(group.Items, ReferenceEqualityComparer.Instance);
        ReleaseAbsentGroupTiles();
    }

    /// <summary>Releases removed bitmap references while retaining any tile still visible in another group.</summary>
    private void ReleaseAbsentGroupTiles()
    {
        foreach (var pair in _realizedContainers.ToArray())
            if (!_groupMembers.Values.Any(members => members.Contains(pair.Value)))
                RetireContainer(pair.Key, pair.Value);
    }

    /// <summary>Detaches only the grouping owned by this control and restores the preceding flat selection policy.</summary>
    private void DetachGroups()
    {
        if (_groupView is null) return;
        if (_observedGroups is not null) _observedGroups.CollectionChanged -= OnGroupsChanged;
        foreach (var source in _observedLeaves) source.CollectionChanged -= OnGroupLeavesChanged;
        _observedLeaves.Clear();
        _observedGroups = null;
        _groups = null;
        _groupMembers.Clear();
        var previous = _groupView;
        _groupView = null;
        // Detach the old current-item view before restoring a caller's default synchronization policy.
        if (ReferenceEquals(Tiles.ItemsSource, previous.View)) Tiles.ItemsSource = null;
        Tiles.GroupStyle.Remove(_groupStyle);
        Tiles.IsSynchronizedWithCurrentItem = _flatCurrentItemSynchronization;
        previous.Source = null;
    }

    /// <summary>Releases recycled bitmaps and requests only tiles whose native bindings have completed.</summary>
    /// <param name="sender">The retained native gallery.</param>
    /// <param name="args">The current item, realization phase and recycle state.</param>
    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (_disposed) return;
        if (args.InRecycleQueue)
        {
            if (args.Item is ThumbnailTile recycled &&
                _realizedContainers.TryGetValue(args.ItemContainer, out var current) &&
                !ReferenceEquals(current, recycled)) return;
            args.ItemContainer.ClearValue(AutomationProperties.NameProperty);
            args.ItemContainer.ClearValue(AutomationProperties.HelpTextProperty);
            args.ItemContainer.ClearValue(ToolTipService.ToolTipProperty);
            RetireContainer(args.ItemContainer, args.Item as ThumbnailTile);
            return;
        }

        if (args.Item is not ThumbnailTile item)
        {
            RetireContainer(args.ItemContainer);
            return;
        }

        // Normal bindings run first; marking phase zero handled would suppress tile captions and art.
        if (args.Phase == 0)
        {
            if (_realizedContainers.TryGetValue(args.ItemContainer, out var previous) &&
                !ReferenceEquals(previous, item))
                RetireContainer(args.ItemContainer, previous);
            BindMetadata(args.ItemContainer, item, AutomationProperties.NameProperty,
                nameof(ThumbnailTile.DisplayName));
            BindMetadata(args.ItemContainer, item, AutomationProperties.HelpTextProperty,
                nameof(ThumbnailTile.PresentationMetadata));
            BindMetadata(args.ItemContainer, item, ToolTipService.ToolTipProperty,
                nameof(ThumbnailTile.PresentationMetadata));
            if (_viewMode != BrowserViewMode.Thumbnails) return;
            args.RegisterUpdateCallback(1, OnContainerContentChanging);
            return;
        }

        if (_viewMode != BrowserViewMode.Thumbnails) return;
        if (!ReferenceEquals(Tiles.ItemFromContainer(args.ItemContainer), item)) return;
        if (_groupView is not null && !_groupMembers.Values.Any(members => members.Contains(item))) return;
        RealizeContainer(args.ItemContainer, item);
        if (item.CanRequestThumbnail) ThumbnailRequested?.Invoke(this, item);
    }

    /// <summary>Tracks one native presentation while sharing a tile's visual until its last container retires.</summary>
    /// <param name="container">The current native item container.</param>
    /// <param name="item">The exact leaf object, which may also appear in another native container.</param>
    private void RealizeContainer(FrameworkElement container, ThumbnailTile item)
    {
        if (_realizedContainers.TryGetValue(container, out var previous))
        {
            if (ReferenceEquals(previous, item)) return;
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
            (expected is not null && !ReferenceEquals(item, expected))) return;
        _realizedContainers.Remove(container);
        var count = _realized[item];
        if (count > 1) _realized[item] = count - 1;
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
        if (_groupView is not null && !ReferenceEquals(Tiles.ItemsSource, _groupView.View)) DetachGroups();
        if (_observedSource is not null) _observedSource.CollectionChanged -= OnItemsChanged;
        ReleaseRealizedTiles();
        ResetScrollPositions();
        _observedSource = _groupView is null ? Tiles.ItemsSource as INotifyCollectionChanged : null;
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
        var absent =
            new HashSet<ThumbnailTile>(args.OldItems.OfType<ThumbnailTile>(), ReferenceEqualityComparer.Instance);
        // Read committed source contents, not native collection-view notification timing.
        foreach (var current in Tiles.ItemsSource as IEnumerable ?? Tiles.Items)
            if (current is ThumbnailTile item)
                absent.Remove(item);
        foreach (var pair in _realizedContainers.ToArray())
            if (absent.Contains(pair.Value))
                RetireContainer(pair.Key, pair.Value);
    }

    /// <summary>Clears the native bitmap references of currently realized tiles without modifying source or selection.</summary>
    private void ReleaseRealizedTiles()
    {
        foreach (var item in _realized.Keys) item.IsRealized = false;
        _realized.Clear();
        _realizedContainers.Clear();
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
        if (_disposed || _pendingOffset is not { } offset)
        {
            CancelScrollRestore();
            return;
        }

        if ((_viewMode == BrowserViewMode.List && Tiles.ItemsPanelRoot is not ItemsStackPanel) ||
            (_viewMode == BrowserViewMode.Thumbnails && Tiles.ItemsPanelRoot is not ItemsWrapGrid)) return;
        if (!Tiles.IsLoaded || Tiles.ActualHeight <= 0 || FindScrollViewer(Tiles) is not { } scroll) return;
        CancelScrollRestore();
        scroll.ChangeView(null, Math.Min(offset, scroll.ScrollableHeight), null, true);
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
            if (FindScrollViewer(VisualTreeHelper.GetChild(root, index)) is { } child)
                return child;
        return null;
    }
}
