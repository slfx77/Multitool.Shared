using System.Collections;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Tables;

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
    private const double ScrollGeometryToleranceDips = 0.001;

    private readonly GroupStyle _groupStyle;
    private readonly long _itemsSourceToken;
    private readonly HashSet<INotifyCollectionChanged> _observedLeaves = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ThumbnailTile, int> _realized = new(ReferenceEqualityComparer.Instance);
    private bool _measuresUnrealizedRows = true;

    private readonly Dictionary<FrameworkElement, ThumbnailTile> _realizedContainers =
        new(ReferenceEqualityComparer.Instance);

    private readonly double[] _verticalOffsets = new double[2];
    private readonly (double Width, double Height)?[] _modeViewports = new (double Width, double Height)?[2];
    private readonly RectangleGeometry _headerClip = new();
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
    private double? _pendingHorizontalOffset;
    private long _scrollRestoreRevision;
    private bool _publishingPreservedView;
    private bool _pendingPublicationRestore;
    private (double Width, double Height)? _pendingRestoreViewport;
    private double _listHorizontalOffset;
    private Grid? _tableHeader;
    private double _tableMinimumWidth;
    private double _tableLeadingInset;
    private double _tableTrailingInset;
    private double _tableExtentWidth;
    private bool _restoreTableOffsets;
    private ScrollViewer? _scrollViewer;
    private bool _requestsThumbnailsInList;
    private Func<ContextRequestedEventArgs, MenuFlyoutItemBase?>? _tableCopyItem;
    private BrowserViewMode _viewMode = BrowserViewMode.Thumbnails;
    private Func<bool>? _previewSelectionSuppressed;
    private Predicate<ThumbnailTile>? _previewItemCurrent;
    private ThumbnailTile? _previewFocusedItem;
    private long _previewFocusRevision;
    private long? _queuedPreviewFocusRevision;
    private bool _restoringPreviewFocus;
    private bool _previewFocusUnmounted;

    /// <summary>Creates the retained native gallery, tile template, recycling and context-gesture subscriptions.</summary>
    public ThumbnailGallery()
    {
        InitializeComponent();
        _tableLeadingInset = Tiles.Padding.Left;
        _tableTrailingInset = Tiles.Padding.Right;
        _groupStyle = new GroupStyle
        {
            HeaderTemplate = (DataTemplate)Resources["GroupHeaderTemplate"],
            HidesIfEmpty = false
        };
        _itemsSourceToken =
            Tiles.RegisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, OnItemsSourceChanged);
        // Subscribed before any consumer handler, so a composed menu marks the gesture handled first.
        Tiles.ContextRequested += OnTilesContextRequested;
        Tiles.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnViewPointerNavigation), true);
        Tiles.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnViewPointerNavigation), true);
        Tiles.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnViewKeyNavigation), true);
        ConfigureScrollTrace(attach: true);
        Tiles.Loaded += OnTilesLoaded;
        Tiles.Unloaded += OnTilesUnloaded;
    }

    /// <summary>The native view used for source binding, preview focus, keyboard navigation and scrolling.</summary>
    public GridView ItemsView => Tiles;

    /// <summary>The retained preview item, including a focused item temporarily hidden by a visibility filter.</summary>
    /// <remarks>Export checks, keyboard focus, decoding and source ownership remain with their existing owners.
    /// No item is retained until preview-focus behavior is configured and a native selection is admitted.</remarks>
    public ThumbnailTile? PreviewFocusedItem => _previewFocusedItem;

    /// <summary>Reports one newly admitted preview item after its exact reference has become the retained focus.</summary>
    /// <remarks>Restoration, deselection, filtering, clearing and repeated selection of the same item do not report
    /// another preview request. Consumer notification failures propagate after focus has been committed.</remarks>
    public event EventHandler<ThumbnailTile>? PreviewFocusChanged;

    /// <summary>Adopts the native gallery's preview selection while borrowing application-specific admission rules.</summary>
    /// <param name="isSelectionSuppressed">Whether a projection, type update or retired adapter must ignore transient selection.</param>
    /// <param name="isCurrentItem">Checks exact current-source membership; it must not reject an item merely because search hides it.</param>
    /// <exception cref="ArgumentNullException">An admission callback is null.</exception>
    /// <exception cref="ObjectDisposedException">The gallery is retired.</exception>
    /// <remarks>Call on the owning UI thread after the adapter and its projection exist. Existing consumers remain
    /// unchanged unless they configure this behavior and replace their own native preview-selection handlers.
    /// Reconfiguration replaces borrowed callbacks and invalidates queued restoration without dispatching an
    /// initial preview. Source replacement must explicitly call ClearPreviewFocus; projection resets retain focus.</remarks>
    public void ConfigurePreviewFocus(Func<bool> isSelectionSuppressed, Predicate<ThumbnailTile> isCurrentItem)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(isSelectionSuppressed);
        ArgumentNullException.ThrowIfNull(isCurrentItem);
        var alreadyConfigured = _previewSelectionSuppressed is not null;
        InvalidatePreviewFocusRestore();
        _previewSelectionSuppressed = isSelectionSuppressed;
        _previewItemCurrent = isCurrentItem;
        if (!alreadyConfigured)
        {
            Tiles.SelectionChanged += OnPreviewSelectionChanged;
        }
    }

    /// <summary>Drops preview focus and native selection on explicit source replacement without requesting a preview.</summary>
    /// <remarks>Call on the owning UI thread before releasing old adapter items. This does not change export checks,
    /// playback or scrolling. A retired gallery is already clear, so repeated post-disposal calls are harmless.</remarks>
    public void ClearPreviewFocus()
    {
        if (_disposed)
        {
            return;
        }
        InvalidatePreviewFocusRestore();
        _previewFocusedItem = null;
        var previousRestore = _restoringPreviewFocus;
        _restoringPreviewFocus = true;
        try
        {
            Tiles.SelectedItem = null;
        }
        finally
        {
            _restoringPreviewFocus = previousRestore;
        }
    }

    /// <summary>Restores a retained current occurrence synchronously without requesting another preview.</summary>
    /// <returns>Whether the still-current exact retained item is selected in the native projection.</returns>
    /// <remarks>Call on the owning UI thread before an explicit reveal requests scrolling or keyboard focus.
    /// This bypasses transient selection-suppression and mount checks, but still requires current-source admission,
    /// exact native item membership and unchanged focus authority. It does not explicitly scroll or focus the view.
    /// Hidden items, cleared focus and retired sources return false without changing retained focus.</remarks>
    public bool RestorePreviewFocus()
    {
        if (_disposed || _previewFocusedItem is not { } focused)
        {
            return false;
        }
        return RestorePreviewFocus(_previewFocusRevision, focused, false);
    }

    /// <summary>Rebinds retained preview focus when its presentation wrapper changes for the same source occurrence.</summary>
    /// <param name="previous">The exact currently retained wrapper, including a hidden or unmounted item.</param>
    /// <param name="replacement">The new wrapper already installed in the adapter's current-source membership.</param>
    /// <returns>Whether the unchanged retained occurrence was rebound to the admitted replacement.</returns>
    /// <exception cref="ArgumentNullException">Either wrapper is null.</exception>
    /// <remarks>The caller proves that both wrappers represent the same original asset and archive occurrence.
    /// The current-item predicate must independently reject source retirement; transient selection suppression is
    /// not consulted. Rebinding invalidates queued old-wrapper restoration and emits no preview notification.
    /// Visibility and mounting do not prevent semantic rebinding; native selection restores after publication.</remarks>
    public bool RebindPreviewFocus(ThumbnailTile previous, ThumbnailTile replacement)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(replacement);
        if (_disposed || _previewItemCurrent is not { } current || !ReferenceEquals(_previewFocusedItem, previous))
        {
            return false;
        }
        var revision = _previewFocusRevision;
        if (!current(replacement) || _disposed || revision != _previewFocusRevision ||
            !ReferenceEquals(_previewFocusedItem, previous))
        {
            return false;
        }
        InvalidatePreviewFocusRestore();
        _previewFocusedItem = replacement;
        QueuePreviewFocusRestore();
        return true;
    }

    /// <summary>Coalesces native selection restoration after the current projection or layout finishes updating.</summary>
    /// <remarks>The owning UI queue restores only a still-current, visible exact item reference. A newer selection,
    /// clear, reconfiguration, unload or disposal invalidates the queued request. Restoration does not explicitly
    /// move keyboard focus or request scrolling; native selection behavior is retained. No preview notification is
    /// repeated. Unmounted galleries restore after their next load.</remarks>
    public void QueuePreviewFocusRestore()
    {
        if (_disposed || _previewFocusUnmounted || _previewSelectionSuppressed is null ||
            _previewFocusedItem is not { } focused || _queuedPreviewFocusRevision == _previewFocusRevision)
        {
            return;
        }
        var revision = _previewFocusRevision;
        _queuedPreviewFocusRevision = revision;
        if (!DispatcherQueue.TryEnqueue(() => RestorePreviewFocus(revision, focused, true)) &&
            _queuedPreviewFocusRevision == revision)
        {
            _queuedPreviewFocusRevision = null;
        }
    }

    /// <summary>Rejects transient native choices and commits one admitted exact-reference preview before notification.</summary>
    /// <param name="sender">The retained native item view.</param>
    /// <param name="args">The native selection notification, independent of export check changes.</param>
    private void OnPreviewSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_disposed || _previewFocusUnmounted || _restoringPreviewFocus ||
            _previewSelectionSuppressed is not { } suppressed || _previewItemCurrent is not { } current ||
            Tiles.SelectedItem is not ThumbnailTile item || ReferenceEquals(item, _previewFocusedItem))
        {
            return;
        }
        var revision = _previewFocusRevision;
        if (suppressed() || _disposed || revision != _previewFocusRevision || !current(item) ||
            _disposed || revision != _previewFocusRevision || !ReferenceEquals(Tiles.SelectedItem, item))
        {
            return;
        }
        InvalidatePreviewFocusRestore();
        _previewFocusedItem = item;
        PreviewFocusChanged?.Invoke(this, item);
    }

    /// <summary>Restores only the queued item's still-current visible reference without dispatching another preview.</summary>
    /// <param name="revision">The source, configuration and focus revision captured before queue admission.</param>
    /// <param name="focused">The exact retained item captured for this restoration.</param>
    /// <param name="isQueued">Whether transient publication and unmounted views must defer restoration.</param>
    /// <returns>Whether the same still-current retained item is selected after native notification completes.</returns>
    private bool RestorePreviewFocus(long revision, ThumbnailTile focused, bool isQueued)
    {
        if (_queuedPreviewFocusRevision == revision)
        {
            _queuedPreviewFocusRevision = null;
        }
        if (_disposed || revision != _previewFocusRevision || !ReferenceEquals(_previewFocusedItem, focused) ||
            _previewSelectionSuppressed is not { } suppressed || _previewItemCurrent is not { } current ||
            (isQueued && (_previewFocusUnmounted || !Tiles.IsLoaded)))
        {
            return false;
        }
        if ((isQueued && suppressed()) || _disposed || revision != _previewFocusRevision || !current(focused) ||
            _disposed || revision != _previewFocusRevision || !ContainsNativePreviewItem(focused) ||
            !ReferenceEquals(_previewFocusedItem, focused))
        {
            return false;
        }
        var previousRestore = _restoringPreviewFocus;
        _restoringPreviewFocus = true;
        try
        {
            Tiles.SelectedItem = focused;
        }
        finally
        {
            _restoringPreviewFocus = previousRestore;
        }
        return !_disposed && revision == _previewFocusRevision && ReferenceEquals(_previewFocusedItem, focused)
            && ReferenceEquals(Tiles.SelectedItem, focused);
    }

    /// <summary>Requires exact native item identity instead of comparing names or an item's overridden equality.</summary>
    /// <param name="focused">The retained source occurrence, which may currently be hidden.</param>
    /// <returns>Whether this exact object is present in the native projection.</returns>
    private bool ContainsNativePreviewItem(ThumbnailTile focused)
    {
        return TableSourceItems.ContainsReference(Tiles.Items, focused);
    }

    /// <summary>Invalidates pending restoration while leaving semantic focus to its explicit caller.</summary>
    private void InvalidatePreviewFocusRestore()
    {
        _previewFocusRevision++;
        _queuedPreviewFocusRevision = null;
    }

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
            InvalidatePublicationScrollRestore();
            _listItemTemplate = value;
            if (_viewMode == BrowserViewMode.List)
                Tiles.ItemTemplate = value ?? (DataTemplate)Resources["ListTemplate"];
        }
    }

    /// <summary>Whether a requested column fit measures all source rows, including unrealized rows; defaults to true.</summary>
    /// <remarks>Set false for a lazy source to measure only the header and realized cells. This does not change
    /// selection, row membership, sorting or native virtualization. A table host can independently disable the scan.</remarks>
    public bool MeasuresUnrealizedRows
    {
        get => _measuresUnrealizedRows;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _measuresUnrealizedRows = value;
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
            InvalidatePublicationScrollRestore();
            if (_tableHeader is { } previous)
            {
                DetachTableLayout(previous);
            }
            ListHeaderHost.Content = value;
            _listHeader = value;
            UpdateListHeaderVisibility();
        }
    }

    /// <summary>The current virtualized presentation of the same source and selected item.</summary>
    /// <remarks>Changing layout never replaces ItemsSource or raises a new preview selection. Each mode retains
    /// its own viewport qualification through provisional native extent changes. Structural or template changes
    /// invalidate that qualification; a genuinely changed viewport permits normal offset clamping.</remarks>
    public BrowserViewMode ViewMode
    {
        get => _viewMode;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (value is not (BrowserViewMode.List or BrowserViewMode.Thumbnails))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_viewMode == value) return;
            var scroll = FindScrollViewer(Tiles);
            _verticalOffsets[(int)_viewMode] = _pendingOffset ??
                (_restoreTableOffsets && _viewMode == BrowserViewMode.List
                    ? _verticalOffsets[(int)_viewMode] : scroll?.VerticalOffset ?? 0);
            if (_viewMode == BrowserViewMode.List)
            {
                _listHorizontalOffset = _pendingHorizontalOffset ??
                    (_restoreTableOffsets ? _listHorizontalOffset : scroll?.HorizontalOffset ?? 0);
            }
            RememberScrollViewport(scroll);
            CancelScrollRestore();
            ReleaseRealizedTiles();
            _viewMode = value;
            Tiles.ItemsPanel =
                (ItemsPanelTemplate)Resources[value == BrowserViewMode.List ? "ListPanel" : "ThumbnailPanel"];
            Tiles.ItemTemplate = value == BrowserViewMode.List
                ? _listItemTemplate ?? (DataTemplate)Resources["ListTemplate"]
                : (DataTemplate)Resources["ThumbnailTemplate"];
            UpdateListHeaderVisibility();
            UpdateTableViewport();
            RestoreScrollAfterLayout(_verticalOffsets[(int)value],
                value == BrowserViewMode.List ? _listHorizontalOffset : 0);
            ViewModeChanged?.Invoke(this, EventArgs.Empty);
            QueuePreviewFocusRestore();
        }
    }

    /// <summary>Whether List mode realizes tiles and raises <see cref="ThumbnailRequested" /> as Thumbnail mode does.</summary>
    /// <remarks>
    ///     False by default: rows request no artwork and hold no bitmap. Enable it when a list template shows loader
    ///     results, such as artwork or inspected media metadata. Changing it in List mode applies to the rows already
    ///     realized: true realizes each one and requests it once, false releases every realized bitmap. Recycling,
    ///     source replacement and mode changes release realized tiles exactly as in Thumbnail mode, which this value does
    ///     not affect.
    /// </remarks>
    public bool RequestsThumbnailsInList
    {
        get => _requestsThumbnailsInList;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_requestsThumbnailsInList == value) return;
            _requestsThumbnailsInList = value;
            if (_viewMode != BrowserViewMode.List) return;
            if (value) RequestRealizedContainers();
            else ReleaseRealizedTiles();
        }
    }

    /// <summary>Whether the current presentation realizes tiles and requests their thumbnails.</summary>
    private bool RequestsThumbnails => _viewMode == BrowserViewMode.Thumbnails || _requestsThumbnailsInList;

    /// <summary>Detaches recycling and context callbacks and releases every realized tile's native bitmap.</summary>
    /// <remarks>The caller retires its source loader before disposing this view. Repeated disposal is harmless.</remarks>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DetachThumbnailRoot();
        ThumbnailScaleChanged = null;
        InvalidatePreviewFocusRestore();
        Tiles.SelectionChanged -= OnPreviewSelectionChanged;
        _previewFocusedItem = null;
        _previewSelectionSuppressed = null;
        _previewItemCurrent = null;
        PreviewFocusChanged = null;
        CancelScrollRestore();
        Tiles.ContainerContentChanging -= OnContainerContentChanging;
        Tiles.ContextRequested -= OnTilesContextRequested;
        Tiles.RemoveHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnViewPointerNavigation));
        Tiles.RemoveHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnViewPointerNavigation));
        Tiles.RemoveHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnViewKeyNavigation));
        ConfigureScrollTrace(attach: false);
        Tiles.Loaded -= OnTilesLoaded;
        Tiles.Unloaded -= OnTilesUnloaded;
        DetachScrollViewer();
        if (_tableHeader is { } header)
        {
            header.BringIntoViewRequested -= OnHeaderBringIntoViewRequested;
            _tableHeader = null;
        }
        Tiles.UnregisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, _itemsSourceToken);
        if (_observedSource is not null) _observedSource.CollectionChanged -= OnItemsChanged;
        _observedSource = null;
        DetachGroups();
        ThumbnailRequested = null;
        ViewModeChanged = null;
        GroupExpansionRequested = null;
        ItemContextRequested = null;
        _tableCopyItem = null;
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

    /// <summary>The native horizontal displacement used to compare a realized row with its fixed header.</summary>
    internal double TableHorizontalOffset => _scrollViewer?.HorizontalOffset ?? 0;

    /// <summary>Whether the retained header currently supplies a horizontally reachable native table.</summary>
    private bool HasTableLayout => _viewMode == BrowserViewMode.List &&
        _tableHeader is not null && ReferenceEquals(_tableHeader, _listHeader);

    /// <summary>Supplies finite column geometry without changing the caller's authored or resized column definitions.</summary>
    /// <param name="header">The exact schema header already owned by this gallery.</param>
    /// <param name="minimumWidth">The sum of fixed widths and minimum fluid widths, including column gaps.</param>
    /// <param name="leadingInset">A measured row's cell origin, or null to retain it while rows are unrealized.</param>
    /// <param name="trailingInset">Measured padding beyond the last cell, or null to retain the preceding geometry.</param>
    /// <returns>Whether the current mode uses this table geometry.</returns>
    internal bool UpdateTableLayout(Grid header, double minimumWidth, double? leadingInset, double? trailingInset)
    {
        if (_disposed || !ReferenceEquals(header, _listHeader))
        {
            return false;
        }

        if (!ReferenceEquals(_tableHeader, header))
        {
            if (_tableHeader is { } previous)
            {
                previous.BringIntoViewRequested -= OnHeaderBringIntoViewRequested;
            }
            _tableHeader = header;
            header.BringIntoViewRequested += OnHeaderBringIntoViewRequested;
        }

        if (Math.Abs(_tableMinimumWidth - minimumWidth) > ScrollGeometryToleranceDips ||
            (leadingInset is { } nextLeading && Math.Abs(nextLeading - _tableLeadingInset) > ScrollGeometryToleranceDips) ||
            (trailingInset is { } nextTrailing && Math.Abs(nextTrailing - _tableTrailingInset) > ScrollGeometryToleranceDips))
        {
            InvalidatePublicationScrollRestore();
        }
        _tableMinimumWidth = minimumWidth;
        if (leadingInset is { } leading)
        {
            _tableLeadingInset = leading;
        }
        if (trailingInset is { } trailing)
        {
            _tableTrailingInset = trailing;
        }
        UpdateTableViewport();
        if (_restoreTableOffsets)
        {
            _restoreTableOffsets = false;
            if (HasTableLayout)
            {
                RestoreScrollAfterLayout(_verticalOffsets[(int)BrowserViewMode.List], _listHorizontalOffset);
            }
        }
        return HasTableLayout;
    }

    /// <summary>Releases only the geometry supplied by the table that is being unmounted.</summary>
    /// <param name="header">The retiring table's borrowed header.</param>
    internal void DetachTableLayout(Grid header)
    {
        if (!ReferenceEquals(_tableHeader, header))
        {
            return;
        }

        if (HasTableLayout)
        {
            var scroll = _scrollViewer ?? FindScrollViewer(Tiles);
            _verticalOffsets[(int)BrowserViewMode.List] = _pendingOffset ?? scroll?.VerticalOffset ?? 0;
            _listHorizontalOffset = _pendingHorizontalOffset ?? scroll?.HorizontalOffset ?? 0;
            RememberScrollViewport(scroll);
            _restoreTableOffsets = true;
            CancelScrollRestore();
        }
        header.BringIntoViewRequested -= OnHeaderBringIntoViewRequested;
        _tableHeader = null;
        UpdateTableViewport();
    }

    /// <summary>Observes the native item scroller after template creation without adding a second scroll owner.</summary>
    private void OnTilesLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }
        ObserveThumbnailRoot();
        if (_disposed || !Tiles.IsLoaded)
        {
            return;
        }
        _previewFocusUnmounted = false;
        ObserveScrollViewer();
        UpdateTableViewport();
        QueuePreviewFocusRestore();
    }

    /// <summary>Detaches template events while the retained gallery is unmounted.</summary>
    private void OnTilesUnloaded(object sender, RoutedEventArgs args)
    {
        DetachThumbnailRoot();
        _previewFocusUnmounted = true;
        InvalidatePreviewFocusRestore();
        CancelScrollRestore();
        DetachScrollViewer();
    }

    /// <summary>Subscribes once to the current native template's viewport and offset notifications.</summary>
    private void ObserveScrollViewer()
    {
        var scroll = FindScrollViewer(Tiles);
        if (ReferenceEquals(scroll, _scrollViewer))
        {
            return;
        }
        DetachScrollViewer();
        _scrollViewer = scroll;
        if (scroll is not null)
        {
            scroll.ViewChanged += OnNativeViewChanged;
            scroll.SizeChanged += OnNativeViewportSizeChanged;
        }
    }

    /// <summary>Releases borrowed template subscriptions without changing either native scroll offset.</summary>
    private void DetachScrollViewer()
    {
        if (_scrollViewer is not { } scroll)
        {
            return;
        }
        scroll.ViewChanged -= OnNativeViewChanged;
        scroll.SizeChanged -= OnNativeViewportSizeChanged;
        _scrollViewer = null;
    }

    /// <summary>Keeps the clipped header on the same horizontal coordinate as the native rows.</summary>
    private void OnNativeViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        if (!_disposed && ReferenceEquals(sender, _scrollViewer))
        {
            TraceScroll("native-view-changed", _scrollViewer, nativeEvent: args);
            UpdateHeaderTranslation();
        }
    }

    /// <summary>Recalculates the finite table extent when the native viewport changes size.</summary>
    private void OnNativeViewportSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (!_disposed && ReferenceEquals(sender, _scrollViewer))
        {
            UpdateTableViewport();
        }
    }

    /// <summary>Clips the fixed header to its viewport, including after a header-height change.</summary>
    private void OnHeaderViewportSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (!_disposed)
        {
            UpdateTableViewport();
        }
    }

    /// <summary>Bounds horizontal table measurement while the existing GridView retains its finite vertical viewport.</summary>
    private void UpdateTableViewport()
    {
        var table = HasTableLayout;
        // Arrange the translated header at its full schema width. A viewport-sized star slot would
        // layout-clip the host before its transform, hiding reachable columns as that clip scrolls left.
        ListHeaderColumn.Width = table ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        ScrollViewer.SetHorizontalScrollMode(Tiles, table ? ScrollMode.Enabled : ScrollMode.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(Tiles,
            table ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        if (!table || _tableHeader is not { } header)
        {
            ListHeaderHost.Width = double.NaN;
            ListHeaderHost.HorizontalAlignment = HorizontalAlignment.Stretch;
            ListHeaderViewport.Clip = null;
            ListHeaderTranslation.X = 0;
            _tableExtentWidth = 0;
            if (Tiles.ItemsPanelRoot is ItemsStackPanel oldPanel)
            {
                oldPanel.MinWidth = 0;
            }
            return;
        }

        var viewport = _scrollViewer is { ViewportWidth: > 0 } scroll ? scroll.ViewportWidth : Tiles.ActualWidth;
        var cells = Math.Max(_tableMinimumWidth, viewport - _tableLeadingInset - _tableTrailingInset);
        _tableExtentWidth = cells + _tableLeadingInset + _tableTrailingInset;
        ListHeaderHost.HorizontalAlignment = HorizontalAlignment.Left;
        ListHeaderHost.Width = cells + header.Padding.Left + header.Padding.Right +
                               header.Margin.Left + header.Margin.Right;
        _headerClip.Rect = new Rect(0, 0, Math.Max(0, Math.Min(ListHeaderViewport.ActualWidth, viewport)),
            Math.Max(0, ListHeaderViewport.ActualHeight));
        ListHeaderViewport.Clip = _headerClip;
        if (Tiles.ItemsPanelRoot is ItemsStackPanel panel)
        {
            panel.MinWidth = Math.Max(0, _tableExtentWidth - Tiles.Padding.Left - Tiles.Padding.Right);
        }
        UpdateHeaderTranslation();
    }

    /// <summary>Aligns the first schema cell despite caller header and row padding differences.</summary>
    private void UpdateHeaderTranslation()
    {
        if (HasTableLayout && _tableHeader is { } header)
        {
            ListHeaderTranslation.X = _tableLeadingInset - header.Padding.Left - header.Margin.Left -
                                      TableHorizontalOffset;
        }
    }

    /// <summary>Forwards keyboard focus on an offscreen header or splitter to the native horizontal scroll owner.</summary>
    private void OnHeaderBringIntoViewRequested(UIElement sender, BringIntoViewRequestedEventArgs args)
    {
        if (!HasTableLayout || _scrollViewer is not { } scroll)
        {
            return;
        }
        var target = args.TargetElement.TransformToVisual(ListHeaderViewport).TransformBounds(args.TargetRect);
        var delta = target.Left < 0 ? target.Left : Math.Max(0, target.Right - scroll.ViewportWidth);
        if (delta != 0)
        {
            scroll.ChangeView(Math.Clamp(scroll.HorizontalOffset + delta, 0, scroll.ScrollableWidth), null, null, true);
            args.Handled = true;
        }
    }

    /// <summary>Requests thumbnail work after a current tile's normal template-binding phase.</summary>
    /// <remarks>The application connects its typed shared thumbnail loader; recycling never changes export selection.</remarks>
    public event EventHandler<ThumbnailTile>? ThumbnailRequested;

    /// <summary>Requests an application-owned expansion change without selecting or previewing a leaf.</summary>
    public event EventHandler<ThumbnailGroup>? GroupExpansionRequested;

    /// <summary>Collects application commands for a context gesture on one current tile, in either presentation.</summary>
    /// <remarks>
    ///     Raised on the UI thread for a right-click, press and hold, Shift+F10 or the Menu key, after the gesture's tile
    ///     passes the same current-membership and recycled-container checks as <see cref="ApplyExportCheck" />; a stale
    ///     visual or replaced source raises nothing. The gallery shows one menu of the added items, at the pointer or
    ///     beside the focused tile, and marks the gesture handled. When a shared table owns this gallery's item view, a
    ///     pointer gesture in List mode appends that table's localized Copy after a separator, and the table opens no
    ///     menu of its own for tiles. Nothing is shown when no entry exists. Selection, preview and export checks are
    ///     never changed.
    /// </remarks>
    public event EventHandler<ThumbnailContextRequestedEventArgs>? ItemContextRequested;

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
            if (_disposed || !IsCurrentVisual(checkBox, out var container)) return;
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

    /// <summary>Admits only checks and gestures still inside this native view, independently of thumbnail decoding.</summary>
    /// <param name="element">The activating checkbox or gesture source, possibly retained after recycling.</param>
    /// <param name="container">Its nearest tile container, or null for a group header.</param>
    /// <returns>True when the loaded element's visual ancestry reaches the current gallery view.</returns>
    private bool IsCurrentVisual(FrameworkElement element, out GridViewItem? container)
    {
        container = null;
        if (!element.IsLoaded) return false;
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, Tiles)) return true;
            if (container is null && current is GridViewItem itemContainer) container = itemContainer;
        }

        return false;
    }

    /// <summary>Raises <see cref="ItemContextRequested" /> for a current tile and shows the one composed menu.</summary>
    /// <param name="sender">The retained native item view.</param>
    /// <param name="args">The pointer, touch or keyboard gesture; only pointer and touch input carry a position.</param>
    private void OnTilesContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (_disposed || args.Handled || ItemContextRequested is null ||
            !TryFindCurrentTile(args.OriginalSource as FrameworkElement, out var tile, out var container)) return;
        var request = new ThumbnailContextRequestedEventArgs(tile, _viewMode);
        ItemContextRequested?.Invoke(this, request);
        // Handlers may dispose the gallery or replace its source before the menu is composed.
        if (_disposed || !TryFindCurrentTile(args.OriginalSource as FrameworkElement, out var current, out var currentContainer) ||
            !ReferenceEquals(current, tile) || !ReferenceEquals(currentContainer, container)) return;
        var cellCopy = _viewMode == BrowserViewMode.List ? _tableCopyItem?.Invoke(args) : null;
        var entries = ComposeContextMenu(request.Items, cellCopy);
        if (entries.Count == 0) return;
        var flyout = new MenuFlyout();
        foreach (var entry in entries) flyout.Items.Add(entry);
        var options = new FlyoutShowOptions();
        if (args.TryGetPosition(container, out var position)) options.Position = position;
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
            Tiles.ItemFromContainer(found) is not ThumbnailTile current) return false;
        // A template element still bound to another tile belongs to a rebound or recycled container.
        if (source.DataContext is ThumbnailTile bound && !ReferenceEquals(bound, current)) return false;
        if (!ContainsCurrentTile(current)) return false;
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
                throw new InvalidOperationException("ItemContextRequested handlers must add non-null items.");
            entries.Add(command);
        }

        if (cellCopy is null) return entries;
        if (entries.Count > 0) entries.Add(new MenuFlyoutSeparator());
        entries.Add(cellCopy);
        return entries;
    }

    /// <summary>Accepts the cell Copy factory of a mounted shared table whose item view is this gallery's.</summary>
    /// <param name="factory">Creates localized cell or keyboard column copying, or returns null.</param>
    /// <remarks>Only List-mode gestures that this gallery composes call the factory.</remarks>
    internal void AttachTableCopy(Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> factory)
    {
        if (!_disposed) _tableCopyItem = factory;
    }

    /// <summary>Releases a table's Copy factory when that table stops; a later attachment is retained.</summary>
    /// <param name="factory">The exact factory the stopping table attached.</param>
    internal void DetachTableCopy(Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> factory)
    {
        if (ReferenceEquals(_tableCopyItem, factory)) _tableCopyItem = null;
    }

    /// <summary>Tells an owning table that this gallery composes the menu for a gesture inside one of its tiles.</summary>
    /// <param name="source">The original source of the table's pointer gesture.</param>
    /// <returns>
    ///     True while handlers are attached and the source lies inside a tile container of this view, including a stale
    ///     one that the gallery deliberately leaves without a menu; group headers stay with the table.
    /// </returns>
    internal bool HandlesItemContext(DependencyObject? source)
    {
        return !_disposed && ItemContextRequested is not null && source is FrameworkElement element &&
               IsCurrentVisual(element, out var container) && container is not null;
    }

    /// <summary>Validates a table's captured row against current tile membership, including deferred group updates.</summary>
    /// <param name="container">The realized native row captured when the menu opened.</param>
    /// <param name="item">The exact tile object whose displayed text was captured.</param>
    /// <param name="originalSource">The table's borrowed source, used only after gallery retirement.</param>
    /// <returns>Whether the row still holds that tile. A retired gallery preserves the table's source membership check.</returns>
    internal bool IsCurrentTableItem(FrameworkElement container, object item, IEnumerable? originalSource)
    {
        return _disposed
            ? originalSource is null || TableSourceItems.ContainsReference(originalSource, item)
            : TryFindCurrentTile(container, out var tile, out var current) &&
                ReferenceEquals(tile, item) && ReferenceEquals(current, container);
    }

    /// <summary>Checks committed source membership even if native recycling has not caught up with a replacement.</summary>
    /// <param name="tile">The exact tile identity carried by the activating control.</param>
    /// <returns>Whether the current source still contains that exact tile; lazy lists can answer by index lookup.</returns>
    private bool ContainsCurrentTile(ThumbnailTile tile)
    {
        if (_groupView is not null) return _groupMembers.Values.Any(members => members.Contains(tile));
        return TableSourceItems.ContainsReference(Tiles.ItemsSource as IEnumerable ?? Tiles.Items, tile);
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
        if (args.Action != NotifyCollectionChangedAction.Replace || !_publishingPreservedView)
            InvalidatePublicationScrollRestore();
        _groupMembers = CollectGroupMembers(_groups, _groupMembers);
        ObserveGroupLeaves();
        ReleaseAbsentGroupTiles();
        QueuePreviewFocusRestore();
    }

    /// <summary>Updates only changed leaf memberships, preserving unrelated groups' realized artwork.</summary>
    /// <param name="sender">The exact observed leaf collection, including its original generic runtime type.</param>
    /// <param name="args">The committed leaf collection change.</param>
    private void OnGroupLeavesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_disposed || sender is not INotifyCollectionChanged source || !_observedLeaves.Contains(source)) return;
        if (args.Action != NotifyCollectionChangedAction.Replace || !_publishingPreservedView)
            InvalidatePublicationScrollRestore();
        var groups = _groupMembers.Keys.ToArray();
        foreach (var group in groups.Where(group => ReferenceEquals(group.Items, sender)))
            _groupMembers[group] = new HashSet<ThumbnailTile>(group.Items, ReferenceEqualityComparer.Instance);
        ReleaseAbsentGroupTiles();
        QueuePreviewFocusRestore();
    }

    /// <summary>Releases removed bitmap references while retaining any tile still visible in another group.</summary>
    private void ReleaseAbsentGroupTiles()
    {
        var realized = _realizedContainers.ToArray();
        foreach (var pair in realized.Where(pair => !_groupMembers.Values.Any(members => members.Contains(pair.Value))))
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
            if (!RequestsThumbnails) return;
            args.RegisterUpdateCallback(1, OnContainerContentChanging);
            return;
        }

        if (!RequestsThumbnails) return;
        if (_viewMode == BrowserViewMode.Thumbnails &&
            Tiles.ItemsPanelRoot is ItemsWrapGrid panel &&
            args.ItemContainer.ContentTemplateRoot is FrameworkElement content)
        {
            // The wrap slot is known before arrange; ActualWidth can still be zero in this phase.
            // Read the panel's logical width rather than making content measurement depend on itself.
            var margin = args.ItemContainer.Margin;
            var padding = args.ItemContainer.Padding;
            content.MaxWidth = Math.Max(0, panel.ItemWidth - margin.Left - margin.Right -
                padding.Left - padding.Right);
        }
        RealizeAndRequest(args.ItemContainer, item);
    }

    /// <summary>Realizes a container still bound to a current tile and requests its thumbnail.</summary>
    /// <param name="container">The native container after its normal template-binding phase.</param>
    /// <param name="item">The exact tile the container was bound to.</param>
    private void RealizeAndRequest(FrameworkElement container, ThumbnailTile item)
    {
        if (!ReferenceEquals(Tiles.ItemFromContainer(container), item)) return;
        if (_groupView is not null && !_groupMembers.Values.Any(members => members.Contains(item))) return;
        RealizeContainer(container, item);
        if (item.CanRequestThumbnail) ThumbnailRequested?.Invoke(this, item);
    }

    /// <summary>Realizes and requests the List panel's current containers once List-mode requests are switched on.</summary>
    /// <remarks>
    ///     Reads the native panel's realized cache range, so rows bound while requests were off are requested once;
    ///     unrealized rows wait for their ordinary container phases. No template, panel or scroll offset is replaced.
    ///     A wrap grid here is the previous Thumbnail panel awaiting regeneration; its replacement containers arrive
    ///     through ordinary phases instead.
    /// </remarks>
    private void RequestRealizedContainers()
    {
        if (Tiles.ItemsPanelRoot is not ItemsStackPanel { FirstCacheIndex: >= 0 } panel) return;
        var last = panel.LastCacheIndex;
        for (var index = panel.FirstCacheIndex; index <= last; index++)
        {
            if (Tiles.ContainerFromIndex(index) is not FrameworkElement container ||
                Tiles.ItemFromContainer(container) is not ThumbnailTile item) continue;
            if (_realizedContainers.TryGetValue(container, out var realized) && ReferenceEquals(realized, item))
                continue;
            RealizeAndRequest(container, item);
        }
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
        QueuePreviewFocusRestore();
    }

    /// <summary>Releases removed or reset items even when the platform reuses their containers without a recycle notification.</summary>
    /// <param name="sender">The current observable source.</param>
    /// <param name="args">The source mutation, including removed items when available.</param>
    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _observedSource)) return;
        TraceScroll("items-changed", nativeEvent: args);
        QueuePreviewFocusRestore();
        if (args.Action == NotifyCollectionChangedAction.Reset)
        {
            ReleaseRealizedTiles();
            ResetScrollPositions();
            return;
        }

        if (args.Action != NotifyCollectionChangedAction.Replace || !_publishingPreservedView)
            InvalidatePublicationScrollRestore();

        if (args.Action is not (NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace) ||
            args.OldItems is null) return;
        var absent =
            new HashSet<ThumbnailTile>(args.OldItems.OfType<ThumbnailTile>(), ReferenceEqualityComparer.Instance);
        // Read committed source contents, not native collection-view notification timing.
        TableSourceItems.RemovePresent(absent, Tiles.ItemsSource as IEnumerable ?? Tiles.Items);
        var realized = _realizedContainers.ToArray();
        foreach (var pair in realized.Where(pair => absent.Contains(pair.Value)))
            RetireContainer(pair.Key, pair.Value);
    }

    /// <summary>Clears the native bitmap references of currently realized tiles without modifying source or selection.</summary>
    private void ReleaseRealizedTiles()
    {
        foreach (var item in _realized.Keys) item.IsRealized = false;
        _realized.Clear();
        _realizedContainers.Clear();
    }

    /// <summary>Publishes immutable item replacements and selection rebinding without moving the current viewport.</summary>
    /// <param name="publication">Synchronous publication retaining membership, ordering and row geometry on the owning UI thread.</param>
    /// <exception cref="ArgumentNullException">The publication is null.</exception>
    /// <exception cref="InvalidOperationException">Another preserved publication is running.</exception>
    /// <exception cref="ObjectDisposedException">The gallery is retired.</exception>
    /// <remarks>
    ///     Uses the existing native scroll host and pending layout restoration. The other mode's position remains
    ///     unchanged. Source replacement, structural notifications, explicit reset, mode changes, unmounting,
    ///     disposal or subsequent pointer/keyboard navigation invalidate the captured position. The existing
    ///     layout observer waits through provisional extent contraction while the viewport is unchanged;
    ///     a changed viewport permits normal clamping. Geometry-changing updates, ordinary search and source
    ///     changes must remain outside this scope. Publication failures propagate without rollback;
    ///     failure to schedule restoration cannot replace the original publication exception.
    /// </remarks>
    public void PublishPreservingView(Action publication)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(publication);
        if (_publishingPreservedView)
        {
            throw new InvalidOperationException("A preserved gallery publication is already running.");
        }
        var scroll = Tiles.IsLoaded ? FindScrollViewer(Tiles) : null;
        var revision = _scrollRestoreRevision;
        var mode = _viewMode;
        var hadPendingRestore = _pendingOffset is not null;
        var publicationOwnsRestore = !hadPendingRestore || _pendingPublicationRestore;
        var offset = _pendingOffset ?? scroll?.VerticalOffset;
        var horizontal = _pendingHorizontalOffset ?? scroll?.HorizontalOffset ?? 0;
        // A pending mode/reset target keeps its own geometry and cancellation authority through publication.
        var viewport = _pendingRestoreViewport;
        if (!hadPendingRestore)
        {
            viewport = scroll is null ? null : (scroll.ViewportWidth, scroll.ViewportHeight);
        }
        TraceScroll("scope-enter", scroll, capturedRevision: revision, requested: (offset, horizontal));
        var completed = false;
        _publishingPreservedView = true;
        try
        {
            publication();
            completed = true;
        }
        finally
        {
            _publishingPreservedView = false;
            try
            {
                TraceScroll("scope-exit", scroll, requested: (offset, horizontal));
                if (!_disposed && Tiles.IsLoaded && offset is { } vertical && mode == _viewMode &&
                    revision == _scrollRestoreRevision && ReferenceEquals(scroll, FindScrollViewer(Tiles)))
                {
                    RestoreScrollAfterLayout(vertical, horizontal);
                    _pendingPublicationRestore = publicationOwnsRestore;
                    _pendingRestoreViewport = viewport;
                }
                else TraceScroll("scope-abandoned", scroll);
            }
            catch when (!completed) { /* Preserve the original publication exception. */ }
        }
    }

    /// <summary>Invalidates only publication-owned scroll work while retaining an intentional reset or mode request.</summary>
    /// <param name="reason">The compiled caller name, used only by opt-in observations.</param>
    private void InvalidatePublicationScrollRestore(
        [System.Runtime.CompilerServices.CallerMemberName] string reason = "")
    {
        TraceScroll("structural-invalidation", reason: reason);
        _scrollRestoreRevision++;
        Array.Clear(_modeViewports);
        _pendingRestoreViewport = null;
        if (_pendingPublicationRestore) CancelScrollRestore(reason);
    }

    /// <summary>Lets an explicit pointer gesture supersede a queued viewport restoration.</summary>
    /// <param name="sender">The native gallery receiving the routed gesture.</param>
    /// <param name="args">The pointer or wheel gesture, including a handled child gesture.</param>
    private void OnViewPointerNavigation(object sender, PointerRoutedEventArgs args) => CancelScrollRestore();

    /// <summary>Lets keyboard navigation supersede a queued viewport restoration, including handled child keys.</summary>
    /// <param name="sender">The native gallery receiving the routed key.</param>
    /// <param name="args">The key that supersedes pending viewport restoration.</param>
    private void OnViewKeyNavigation(object sender, KeyRoutedEventArgs args) => CancelScrollRestore();

    /// <summary>Starts new source or filter results at the beginning in both layouts.</summary>
    public void ResetScrollPositions()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Array.Clear(_verticalOffsets);
        Array.Clear(_modeViewports);
        _listHorizontalOffset = 0;
        RestoreScrollAfterLayout(0, 0);
    }

    /// <summary>Remembers the outgoing mode's own viewport without replacing an unapplied target with provisional geometry.</summary>
    /// <param name="scroll">The existing native item scroller, if it has been created.</param>
    private void RememberScrollViewport(ScrollViewer? scroll)
    {
        if (_pendingOffset is not null)
        {
            _modeViewports[(int)_viewMode] = _pendingRestoreViewport;
        }
        else if (!_restoreTableOffsets || _viewMode != BrowserViewMode.List)
        {
            _modeViewports[(int)_viewMode] = scroll is null ? null : (scroll.ViewportWidth, scroll.ViewportHeight);
        }
    }

    /// <summary>Waits for native layout before restoring an offset; no forced layout or render tick is used.</summary>
    /// <param name="offset">The vertical position retained independently for the current presentation.</param>
    /// <param name="horizontalOffset">The List table's horizontal position, or zero for Thumbnails.</param>
    /// <param name="reason">The compiled caller name, used only by opt-in observations.</param>
    private void RestoreScrollAfterLayout(double offset, double horizontalOffset,
        [System.Runtime.CompilerServices.CallerMemberName] string reason = "")
    {
        CancelScrollRestore(reason);
        _pendingOffset = offset;
        _pendingHorizontalOffset = horizontalOffset;
        _pendingRestoreViewport = _modeViewports[(int)_viewMode];
        TraceScroll("restore-queued", requested: (offset, horizontalOffset), reason: reason);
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
        ObserveScrollViewer();
        UpdateTableViewport();
        if (HasTableLayout && scroll.ExtentWidth + 1 < _tableExtentWidth)
        {
            return;
        }
        var horizontal = _viewMode == BrowserViewMode.List ? _pendingHorizontalOffset ?? 0 : 0;
        // Virtualized replacement or a mode return can temporarily underestimate extent despite unchanged row geometry.
        // A 0.001-DIP tolerance ignores viewport and extent floating-point noise; real resizing permits clamping.
        if (_pendingRestoreViewport is { } viewport &&
            Math.Abs(scroll.ViewportWidth - viewport.Width) <= ScrollGeometryToleranceDips &&
            Math.Abs(scroll.ViewportHeight - viewport.Height) <= ScrollGeometryToleranceDips &&
            (offset > scroll.ScrollableHeight + ScrollGeometryToleranceDips ||
             horizontal > scroll.ScrollableWidth + ScrollGeometryToleranceDips))
        {
            TraceScroll("restore-waits-for-extent", scroll, requested: (offset, horizontal));
            return;
        }
        TraceScroll("restore-ready", scroll, requested: (offset, horizontal));
        CancelScrollRestore();
        var clampedHorizontal = Math.Min(horizontal, scroll.ScrollableWidth);
        var clampedVertical = Math.Min(offset, scroll.ScrollableHeight);
        var changed = scroll.ChangeView(clampedHorizontal, clampedVertical, null, true);
        TraceScroll("restore-change-view", scroll, requested: (offset, horizontal),
            restore: (clampedVertical, clampedHorizontal, changed));
    }

    /// <summary>Invalidates pending work on source replacement, another mode change or disposal.</summary>
    /// <param name="reason">The compiled caller name, used only by opt-in observations.</param>
    private void CancelScrollRestore([System.Runtime.CompilerServices.CallerMemberName] string reason = "")
    {
        TraceScroll("restore-invalidated", reason: reason);
        _scrollRestoreRevision++;
        Tiles.LayoutUpdated -= OnLayoutUpdated;
        _pendingOffset = null;
        _pendingHorizontalOffset = null;
        _pendingPublicationRestore = false;
        _pendingRestoreViewport = null;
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
