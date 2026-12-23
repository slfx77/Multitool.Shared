using System.Collections.Frozen;
using Microsoft.Graphics.Canvas.UI;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Presentation;
using WinRT;
using MapLayer = Slfx77.Multitool.Core.Maps.MapLayer;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Retained native raster/vector map with shared navigation, layers and occurrence-based inspection.</summary>
/// <remarks>
///     Use on the window UI thread. The caller retains source pixels and providers until Clear or
///     Dispose returns. Drawing is synchronous; source cancellation revokes admission immediately and queues
///     retirement on the UI thread. Native canvases retire on unmount, while document/view state survives navigation.
///     <para>
///         World viewers additionally draw the document's markers, labels and cell grid, query hover feedback, and
///         drive visibility, selection and the view through the public members below. <see cref="ViewOptions" />
///         defaults to <see cref="MapViewOptions.Default" />, which keeps the original behavior for existing hosts. An
///         application may draw its own element over the drawing surface in viewport coordinates, such as a 3D camera's
///         marker (<see cref="SetViewportCover" />).
///     </para>
///     <para>
///         Layers with a <see cref="MapLayer.TileSource" /> stream through one <see cref="MapTileStreamer" /> the
///         control owns. A new document, <see cref="Clear" />, an unmount, a new device and a draw error reset it, as they
///         reset the renderer; a DPI change replaces the renderer but keeps the streamer, whose tiles stay valid on the
///         same device and whose failed tiles are not retried. <see cref="SetPresentationActive" /> with false cancels its
///         loads, drops its queued tiles, stops its upload timer and releases every tile but the pins. A tile that fails
///         to
///         load never sets the control's error.
///         A tile source that also implements <see cref="IMapTileSourceStatus" /> puts "label: building" or
///         "label: failed: reason" at the start of the status line while its layer is visible and not ready.
///     </para>
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class MapPreviewControl : UserControl, IDisposable
{
    private readonly Button _actualSize = new() { MinWidth = 0 };

    /// <summary>A list per background group at the start of the bar, when a settings panel lists the other layers.</summary>
    private readonly StackPanel _barChoices = new() { Orientation = Orientation.Horizontal, Spacing = 4 };

    /// <summary>
    ///     The clip of the application's viewport cover: the drawing surface (<see cref="SetViewportCover" />).
    /// </summary>
    private readonly Microsoft.UI.Xaml.Media.RectangleGeometry _coverClip = new();

    private readonly Border _coverHost = new() { Visibility = Visibility.Collapsed };
    private readonly DispatcherQueue _dispatcher;
    private readonly StackPanel _exclusiveChoices = new() { Spacing = 4, Visibility = Visibility.Collapsed };
    private readonly CheckBox _filtering = new() { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _fit = new() { MinWidth = 0 };

    /// <summary>The bordered frame around the drawing surface, between the toolbar and the coordinates line.</summary>
    private readonly Border _frame;

    /// <summary>The toolbar, the frame and the coordinates line, top to bottom.</summary>
    private readonly Grid _layout;

    /// <summary>The view's own choices at the toolbar's start.</summary>
    private readonly StackPanel _barStart;

    /// <summary>The scale and zoom commands at the toolbar's end.</summary>
    private readonly StackPanel _barEnd;

    /// <summary>The toolbar's row, which scrolls sideways when it is too narrow.</summary>
    private readonly ScrollViewer _toolbarScroll;
    private readonly Grid _toolbar;

    private readonly MapInspectionPanel _inspection;

    private readonly LayerSelectionControl _layerChoices = new()
    {
        ShowBulkActions = false, ShowSummary = false,
        LayerAutomationIdPrefix = "Map.Layer."
    };

    private readonly Flyout _layerFlyout = new();
    private readonly LayerSelection _layerSelection = new();
    private readonly DropDownButton _layers = new() { MinWidth = 0 };
    private readonly Border _legendHost = new() { Visibility = Visibility.Collapsed };
    private readonly ProgressRing _loading = new() { Width = 32, Height = 32, Visibility = Visibility.Collapsed };

    private readonly TextBlock _placeholder = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12)
    };

    private readonly InspectionSelection _selection = new(32, 64);
    private readonly TextBlock _status = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Grid _surface = new();
    private readonly List<MapTileStatusText.Layer> _tileStatusEntries = [];
    private readonly List<(MapLayer Layer, IMapTileSourceStatus Status)> _tileStatusLayers = [];
    private readonly HashSet<IMapTileSourceStatus> _tileStatusSources = new(ReferenceEqualityComparer.Instance);
    private readonly MapTileStreamer _tiles;
    private readonly TextBlock _zoom = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 44 };
    private readonly Button _zoomIn = new() { MinWidth = 0 };
    private readonly Button _zoomOut = new() { MinWidth = 0 };
    private bool _active = true;
    private CanvasControl? _canvas;
    private FrozenSet<string> _categoryIds = FrozenSet<string>.Empty;
    private MapPoint? _cursor;
    private Func<InspectionTarget, MapInspectionDetails>? _describe;
    private Func<InspectionTarget, string?>? _describeHover;
    private MapInspectionDetails? _details;
    private bool _disposed;
    private MapDocument? _document;
    private string? _error;
    private Dictionary<string, string?> _exclusiveSelection = new(StringComparer.Ordinal);
    private bool _fitToView = true;
    private long _generation;
    private InputSystemCursor? _handCursor;
    private bool _handShown;
    private InspectionResult? _hover;
    private string? _hoverText;
    private bool _includeDisabled;
    private MapInputController? _input;
    private string? _inspectionError;
    private MapLegendPanel? _legend;
    private LocalizationController? _localization;
    private Dictionary<ulong, (int LayerIndex, MapMarker Marker)>? _markers;
    private MapFocus? _pendingFocus;
    private (MapRectangle? Area, MapPoint Center, double Scale)? _pendingView;
    private string? _placeholderKey;
    private IInspectionProvider<MapInspectionContext>? _provider;
    private InspectionTarget? _publishedSelection;
    private bool _publishingSelection;
    private NativeMapRenderer _renderer = new();
    private bool _showGrid = true;
    private CancellationToken _sourceCancellation;
    private CancellationTokenRegistration _sourceRegistration;
    private IStringCatalog _strings = SharedStrings.Create();
    private bool _updatingChoices;
    private MapViewOptions _viewOptions = MapViewOptions.Default;
    private FrozenSet<string> _visibleCategories = FrozenSet<string>.Empty;

    /// <summary>Creates shared native controls; the device surface is mounted only while loaded.</summary>
    public MapPreviewControl()
    {
        _dispatcher = DispatcherQueue;
        _tiles = new MapTileStreamer(_dispatcher, MapTileStreamingOptions.Default, InvalidateTiles);
        Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml") });
        _inspection = new MapInspectionPanel(Back, ClearSelection);
        // The view's own choices at the start; the scale and the zoom commands at the end, as Shared's ZoomBar draws them.
        var start = _barStart = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _barChoices, _layers, _filtering } };
        var end = _barEnd = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _zoom, _zoomOut, _zoomIn, _actualSize, _fit } };
        foreach (var (button, glyph) in new[] { (_zoomOut, "\uE71F"), (_zoomIn, "\uE8A3"), (_fit, "\uE740") })
        {
            button.Content = new FontIcon { Glyph = glyph, FontSize = 14 };
            (button.Width, button.Height, button.Padding) = (32, 32, new Thickness(0));
        }
        Grid.SetColumn(end, 1);
        var toolbar = _toolbar = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            Children = { start, end }
        };

        // Horizontal overflow remains keyboard accessible at narrow widths and under pseudo-localization.
        var toolbarScroll = _toolbarScroll = new ScrollViewer
        {
            Content = toolbar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled
        };
        // At least as wide as the bar, so the zoom commands keep to its right end until the bar is too narrow and scrolls.
        toolbarScroll.SizeChanged += (_, args) => toolbar.MinWidth = args.NewSize.Width;
        _frame = new Border
            { Style = (Style)Resources["MultitoolCardBorderStyle"], Child = _surface, Padding = new Thickness(1) };
        // Over the canvas (mounted at index 0), under the placeholder, the loading ring and the legend.
        _coverHost.Clip = _coverClip;
        _surface.Children.Add(_coverHost);
        _surface.Children.Add(_placeholder);
        _surface.Children.Add(_loading);
        _legendHost.HorizontalAlignment = HorizontalAlignment.Left;
        _legendHost.VerticalAlignment = VerticalAlignment.Bottom;
        _legendHost.Margin = new Thickness(8, 8, 8, 8);
        _surface.Children.Add(_legendHost);
        var layout = _layout = new Grid { RowSpacing = 8 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_frame, 1);
        Grid.SetRow(_status, 2);
        layout.Children.Add(toolbarScroll);
        layout.Children.Add(_frame);
        layout.Children.Add(_status);
        Content = layout;
        var choices = new StackPanel { Spacing = 8 };
        choices.Children.Add(_exclusiveChoices);
        choices.Children.Add(_layerChoices);
        _layerFlyout.Content = new ScrollViewer
            { Content = choices, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _layers.Flyout = _layerFlyout;
        _layerChoices.Initialize(_layerSelection, null, "Map.LayerChoices");
        _layerChoices.UserSelectionChanged += LayerChanged;
        _fit.Click += FitClicked;
        _actualSize.Click += ActualSizeClicked;
        _zoomIn.Click += ZoomInClicked;
        _zoomOut.Click += ZoomOutClicked;
        _filtering.Checked += FilteringChanged;
        _filtering.Unchecked += FilteringChanged;
        _surface.SizeChanged += SurfaceSizeChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        AutomationProperties.SetAutomationId(_fit, "Map.Fit");
        AutomationProperties.SetAutomationId(_actualSize, "Map.ActualSize");
        AutomationProperties.SetAutomationId(_zoomIn, "Map.ZoomIn");
        AutomationProperties.SetAutomationId(_zoomOut, "Map.ZoomOut");
        AutomationProperties.SetAutomationId(_zoom, "Map.Zoom");
        AutomationProperties.SetAutomationId(_layers, "Map.Layers");
        AutomationProperties.SetAutomationId(_filtering, "Map.Filtering");
        AutomationProperties.SetAutomationId(_status, "Map.Coordinates");
        AutomationProperties.SetAutomationId(_exclusiveChoices, "Map.LayerChoices.Exclusive");
        AutomationProperties.SetAutomationId(_coverHost, "Map.ViewportCover");
        RefreshText();
    }

    /// <summary>Gets shared inspection content for the caller's existing native sidebar.</summary>
    public FrameworkElement InspectionPanel => _inspection;

    /// <summary>
    ///     Whether a settings panel beside the map lists its layers (<see cref="MapLayerSettingsPanel" />): the bar then
    ///     leaves out its Layers menu and offers each background group as a list at its start. Set it before the first map.
    /// </summary>
    public bool LayersInSettings { get; set; }

    /// <summary>
    ///     Gets the bordered frame around the drawing surface, between the toolbar and the coordinates line, which the
    ///     world viewer's side-by-side layout lines the 3D view up with.
    /// </summary>
    internal FrameworkElement ViewportFrame => _frame;

    /// <summary>
    ///     Hands the toolbar's two ends and the coordinates line to a host that shows them in its own bars, as the Maps
    ///     page does, and lets the drawing surface fill the control without its card. The commands keep their handlers,
    ///     names and automation identities.
    /// </summary>
    /// <returns>The view's own choices, the scale and zoom commands and the coordinates line, each without a parent.</returns>
    internal (FrameworkElement Start, FrameworkElement End, TextBlock Coordinates) TakeBars()
    {
        // Removed from the bar's own grid by reference: Parent can be null for an element not yet in the live tree,
        // and the frame cannot take a bar that still has a parent.
        _toolbar.Children.Remove(_barStart);
        _toolbar.Children.Remove(_barEnd);
        _layout.Children.Remove(_toolbarScroll);
        _layout.Children.Remove(_status);
        _layout.RowSpacing = 0;
        Grid.SetColumn(_barEnd, 0);
        _frame.Style = null;
        _frame.Padding = new Thickness(0);
        return (_barStart, _barEnd, _status);
    }

    /// <summary>Gets the retained map transform, or null before a document has been installed.</summary>
    public MapViewportState? ViewState { get; private set; }

    /// <summary>Gets or sets the navigation, drawing and interaction policy; default <see cref="MapViewOptions.Default" />.</summary>
    /// <remarks>Setting new options clamps the current zoom into their scale range and redraws.</remarks>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The options' minimum scale exceeds their maximum scale.</exception>
    public MapViewOptions ViewOptions
    {
        get => _viewOptions;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.MinimumScale > value.MaximumScale)
            {
                throw new ArgumentException("The minimum map scale exceeds the maximum map scale.", nameof(value));
            }

            if (ReferenceEquals(value, _viewOptions))
            {
                return;
            }

            _viewOptions = value;
            if (_input is not null)
            {
                _input.Options = value;
            }

            if (ViewState is { } view)
            {
                SetView(ClampView(view));
            }

            if (!value.QueryOnHover)
            {
                SetHover(null, null);
            }

            UpdateLegendOverlay();
            Invalidate();
        }
    }

    /// <summary>Gets the installed document while its source is current; null otherwise.</summary>
    public MapDocument? Document => IsCurrent ? _document : null;

    /// <summary>Gets the identities of the layers currently drawn and hit-tested.</summary>
    public IReadOnlySet<string> VisibleLayers { get; private set; } = FrozenSet<string>.Empty;

    /// <summary>Gets the identities of the legend categories currently drawn and hit-tested.</summary>
    public IReadOnlySet<string> VisibleCategories => _visibleCategories;

    /// <summary>Gets or sets whether markers flagged disabled are drawn (dimmed) and hit-tested; false by default.</summary>
    public bool IncludeDisabled
    {
        get => _includeDisabled;
        set
        {
            if (_includeDisabled == value)
            {
                return;
            }

            _includeDisabled = value;
            VisibilityUpdated();
        }
    }

    /// <summary>Gets or sets whether the document's cell grid is drawn; true by default, ignored without a grid.</summary>
    public bool ShowGrid
    {
        get => _showGrid;
        set
        {
            if (_showGrid == value)
            {
                return;
            }

            _showGrid = value;
            Invalidate();
            VisibilityChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Gets the selected occurrence while the source is current; null otherwise.</summary>
    public InspectionTarget? SelectedTarget => IsCurrent ? _selection.SelectedTarget : null;

    /// <summary>Gets or sets the tile streaming limits; setting them restarts streaming. The world viewer probe uses it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A limit is out of range.</exception>
    internal MapTileStreamingOptions TileStreaming
    {
        get => _tiles.Options;
        set
        {
            _tiles.Options = value;
            Invalidate();
        }
    }

    /// <summary>Gets a snapshot of the tile streaming counters and state; the world viewer probe reads it.</summary>
    internal MapTileStreamDiagnostics TileDiagnostics => _tiles.Diagnostics;

    /// <summary>Checks admission without treating a queued cancellation callback as a live source.</summary>
    private bool IsCurrent => !_disposed && _document is not null && !_sourceCancellation.IsCancellationRequested;

    /// <summary>Retires the canvas and source binding and detaches the window's localization subscription.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // Host subscriptions end first, so retiring the source raises no events into a disposing owner.
        DocumentChanged = null;
        VisibilityChanged = null;
        SelectionChanged = null;
        HoverChanged = null;
        ViewChanged = null;
        Clear();
        Unmount();
        _tiles.Dispose();
        _inspection.Dispose();
        _layerChoices.UserSelectionChanged -= LayerChanged;
        _layerChoices.Dispose();
        RetireExclusiveChoices();
        _coverHost.Child = null;
        _legendHost.Child = null;
        _legend?.Dispose();
        _legend = null;
        _handCursor?.Dispose();
        _handCursor = null;
        _disposed = true;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        _surface.SizeChanged -= SurfaceSizeChanged;
        if (_localization is not null)
        {
            _localization.Language.Changed -= LanguageChanged;
        }

        _localization = null;
    }

    /// <summary>Raised after a document is installed or cleared; layer, category and grid state were reset or retained.</summary>
    public event EventHandler? DocumentChanged;

    /// <summary>Raised after layer, category, disabled-marker or grid visibility changes.</summary>
    public event EventHandler? VisibilityChanged;

    /// <summary>Raised after the selected occurrence changes, and after every accepted click on the map.</summary>
    /// <remarks>A handler may not call <see cref="Select" />; such a call returns false, so selections never echo.</remarks>
    public event EventHandler<MapSelectionChangedEventArgs>? SelectionChanged;

    /// <summary>Raised when the hit or text under the pointer changes while <see cref="MapViewOptions.QueryOnHover" /> is set.</summary>
    public event EventHandler<MapHoverChangedEventArgs>? HoverChanged;

    /// <summary>Raised after the view's center, scale or size changes.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>Installs a borrowed document/provider binding and expires previous rendering work.</summary>
    /// <param name="document">Bounded immutable raster/vector presentation.</param>
    /// <param name="provider">Optional provider whose exact domain must match the document.</param>
    /// <param name="describe">Optional display-only property lookup over the same stable occurrences.</param>
    /// <param name="preserveView">Retains camera, visibility, selection and history only within the same exact domain/frame.</param>
    /// <param name="sourceCancellation">Existing source lifetime; cancellation invalidates drawing and picks.</param>
    /// <exception cref="ArgumentException">The provider has a foreign domain.</exception>
    /// <exception cref="OperationCanceledException">The supplied source has already retired.</exception>
    public void SetDocument(MapDocument document, IInspectionProvider<MapInspectionContext>? provider = null,
        Func<InspectionTarget, MapInspectionDetails>? describe = null, bool preserveView = false,
        CancellationToken sourceCancellation = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(document);
        if (provider is not null && !ReferenceEquals(provider.Domain, document.Domain))
        {
            throw new ArgumentException("The map provider must use the document's exact inspection domain.",
                nameof(provider));
        }

        sourceCancellation.ThrowIfCancellationRequested();
        var retain = preserveView && _document is { } previous && ReferenceEquals(previous.Domain, document.Domain)
                     && previous.Coordinates.HasSameFrame(document.Coordinates);
        _sourceRegistration.Dispose();
        _input?.Reset();
        _layerFlyout.Hide();
        ResetRenderer();
        var generation = ++_generation;
        _sourceCancellation = sourceCancellation;
        _document = document;
        AttachTileStatus(document);
        _provider = provider;
        _describe = describe;
        _markers = null;
        _selection.Bind(document.Domain);
        InvalidateInspection();
        _error = null;
        if (!retain)
        {
            _selection.Clear();
            _fitToView = true;
            SetView(null);
            _pendingFocus = null;
            _pendingView = null;
            _cursor = null;
            _describeHover = null;
            _includeDisabled = false;
            _showGrid = true;
        }

        UpdateSize();
        BuildLayerChoices(retain);
        BuildCategories(retain);
        SetHover(null, null);
        SetLoading(false);
        RefreshSelection();
        UpdateVisibility();
        Invalidate();
        _sourceRegistration = sourceCancellation.Register(() => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && generation == _generation)
            {
                Clear();
            }
        }));
        DocumentChanged?.Invoke(this, EventArgs.Empty);
        PublishSelection(MapSelectionOrigin.Reset, false);
    }

    /// <summary>Releases borrowed source references and all native bitmap caches synchronously on the UI thread.</summary>
    public void Clear()
    {
        ++_generation;
        _sourceRegistration.Dispose();
        _sourceRegistration = default;
        _sourceCancellation = default;
        _input?.Reset();
        _layerFlyout.Hide();
        ResetRenderer();
        DetachTileStatus();
        _document = null;
        _provider = null;
        _describe = null;
        _describeHover = null;
        _markers = null;
        SetView(null);
        _details = null;
        _cursor = null;
        _error = null;
        _inspectionError = null;
        _pendingFocus = null;
        _pendingView = null;
        _selection.Bind(null);
        _layerSelection.ReplaceOptions([]);
        _exclusiveSelection = new Dictionary<string, string?>(StringComparer.Ordinal);
        RebuildExclusiveChoices();
        _categoryIds = FrozenSet<string>.Empty;
        _visibleCategories = FrozenSet<string>.Empty;
        VisibleLayers = FrozenSet<string>.Empty;
        SetHover(null, null);
        SetLoading(false);
        RefreshSelection();
        UpdateVisibility();
        Invalidate();
        DocumentChanged?.Invoke(this, EventArgs.Empty);
        PublishSelection(MapSelectionOrigin.Reset, false);
    }

    /// <summary>Shows nonblocking preparation progress without discarding the retained map.</summary>
    public void SetLoading(bool loading)
    {
        _loading.IsActive = loading;
        _loading.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        UpdateVisibility();
    }

    /// <summary>Retains a domain-specific empty-state resource under the window's existing localization owner.</summary>
    public void SetPlaceholderKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        _placeholderKey = key;
        RefreshText();
    }

    /// <summary>Deactivates input and drawing on navigation without losing map position or sidebar selection.</summary>
    /// <remarks>
    ///     Deactivation also stops tile streaming: pending and running loads are canceled, queued tiles are dropped, the
    ///     upload timer stops and every tile but the pins is released, so nothing arrives while the map is hidden.
    ///     Reactivation streams again from the next frame.
    /// </remarks>
    public void SetPresentationActive(bool active)
    {
        if (_disposed || _active == active)
        {
            return;
        }

        _active = active;
        if (active)
        {
            _tiles.Activate();
        }
        else
        {
            _tiles.Deactivate();
        }

        _input?.Reset();
        _layerFlyout.Hide();
        InvalidateInspection();
        if (!active)
        {
            SetHover(null, null);
        }

        if (_canvas is { } canvas)
        {
            canvas.IsEnabled = active;
        }

        _inspection.SetPresentationActive(active);
        UpdateVisibility();
        if (active)
        {
            Invalidate();
        }
    }

    /// <summary>Shows a borrowed application element over the map's drawing surface, or detaches it.</summary>
    /// <param name="cover">An unparented element, the already attached cover, or null to detach it.</param>
    /// <remarks>
    ///     Call on the owning UI thread. The cover is arranged over the drawing surface and clipped to it, so its
    ///     coordinates are the viewport's: <see cref="MapViewportState.ToScreen" /> of <see cref="ViewState" />
    ///     places a map point in it, and <see cref="ViewChanged" /> says when that changes. It is drawn over the map
    ///     and under the legend, the loading ring and the placeholder, and never changes the surface's size. Its
    ///     visibility, hit testing and content stay the application's (a cover that must not take pointer input sets
    ///     <see cref="UIElement.IsHitTestVisible" /> false). Replacement, detachment and <see cref="Dispose" />
    ///     release the element without disposing it.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The caller is not on the owning UI thread.</exception>
    /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
    /// <exception cref="ArgumentException">The element already has a parent.</exception>
    public void SetViewportCover(FrameworkElement? cover)
    {
        if (!_dispatcher.HasThreadAccess)
        {
            throw new InvalidOperationException("Viewport covers must be changed on the owning UI thread.");
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(cover, _coverHost.Child))
        {
            return;
        }

        if (cover is { Parent: not null })
        {
            throw new ArgumentException("A viewport cover must not already have a parent.", nameof(cover));
        }

        _coverHost.Child = cover;
        _coverHost.Visibility = cover is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Captures the center and selection in their explicit source/world/cell coordinate frame.</summary>
    public MapFocus? CaptureFocus()
    {
        return IsCurrent && _document is { } document && ViewState is { } view
            ? new MapFocus(document.Domain, document.Coordinates, view.Center, _selection.SelectedTarget)
            : null;
    }

    /// <summary>Restores compatible shared focus, rejecting replaced sources or different coordinate frames.</summary>
    /// <returns>True when the current document accepts the position and selection, including before its first layout.</returns>
    public bool TryRestoreFocus(MapFocus focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (!IsCurrent || _document is null || !focus.IsCompatibleWith(_document))
        {
            return false;
        }

        if (ViewState is null)
        {
            _pendingFocus = focus;
            _pendingView = null;
        }
        else
        {
            _pendingFocus = null;
            SetView(new MapViewportState(focus.Point, ViewState.Scale, ViewState.ViewportWidth,
                ViewState.ViewportHeight));
            _fitToView = false;
        }

        _selection.Select(focus.SelectedTarget);
        RefreshSelection();
        Invalidate();
        PublishSelection(MapSelectionOrigin.Programmatic, false);
        return true;
    }

    /// <summary>Shows or hides one layer; showing a layer of an exclusive group hides the rest of its group.</summary>
    /// <param name="layerId">The identity of a layer of the current document.</param>
    /// <param name="visible">Whether the layer is drawn and hit-tested.</param>
    /// <remarks>Unlike the Layers checklist, this keeps the selection, as the World tab's layer toggles do.</remarks>
    /// <exception cref="ArgumentException">The identity is blank or names no layer of the current document.</exception>
    public void SetLayerVisibility(string layerId, bool visible)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(layerId);
        var layer = IsCurrent
            ? _document!.Layers.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, layerId, StringComparison.Ordinal))
            : null;
        if (layer is null)
        {
            throw new ArgumentException("The layer is not in the current map document.", nameof(layerId));
        }

        if (layer.ExclusiveGroupId is { } group)
        {
            var current = _exclusiveSelection.GetValueOrDefault(group);
            var hidesCurrent = !visible && string.Equals(current, layerId, StringComparison.Ordinal);
            var next = visible ? layerId : current;
            if (hidesCurrent)
            {
                next = null;
            }

            if (string.Equals(next, current, StringComparison.Ordinal))
            {
                return;
            }

            _exclusiveSelection[group] = next;
            SyncExclusiveChoices();
        }
        else
        {
            if (_layerSelection.IsSelected(layerId) == visible)
            {
                return;
            }

            _layerSelection.SetSelected(layerId, visible);
        }

        VisibilityUpdated();
    }

    /// <summary>Shows or hides the markers of one legend category, in drawing, hit testing and the legend alike.</summary>
    /// <param name="categoryId">The identity of a category of the current document's legend.</param>
    /// <param name="visible">Whether the category's markers are drawn and hit-tested.</param>
    /// <exception cref="ArgumentException">The identity is blank or names no category of the current legend.</exception>
    public void SetCategoryVisibility(string categoryId, bool visible)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryId);
        if (!IsCurrent || !_document!.Legend.TryGetIndex(categoryId, out _))
        {
            throw new ArgumentException("The category is not in the current map legend.", nameof(categoryId));
        }

        if (_visibleCategories.Contains(categoryId) == visible)
        {
            return;
        }

        var next = new HashSet<string>(_visibleCategories, StringComparer.Ordinal);
        if (visible)
        {
            next.Add(categoryId);
        }
        else
        {
            next.Remove(categoryId);
        }

        _visibleCategories = next.ToFrozenSet(StringComparer.Ordinal);
        VisibilityUpdated();
    }

    /// <summary>Selects an occurrence as if the host had picked it, without querying geometry.</summary>
    /// <param name="target">An occurrence of the current document's domain, or null to clear the selection.</param>
    /// <returns>
    ///     False when no current document accepts the target, or when called from a <see cref="SelectionChanged" />
    ///     handler; true otherwise. A change raises <see cref="SelectionChanged" /> with
    ///     <see cref="MapSelectionOrigin.Programmatic" />.
    /// </returns>
    public bool Select(InspectionTarget? target)
    {
        if (_publishingSelection || !IsCurrent ||
            (target is not null && !ReferenceEquals(target.Domain, _document!.Domain)))
        {
            return false;
        }

        _selection.Select(target);
        RefreshSelection();
        Invalidate();
        PublishSelection(MapSelectionOrigin.Programmatic, false);
        return true;
    }

    /// <summary>Sets the one-line hover text lookup over the current document's occurrences.</summary>
    /// <param name="describe">The lookup, or null to use marker labels and cell numbers.</param>
    /// <remarks>Call after <see cref="SetDocument" />; installing a document of another domain removes the lookup.</remarks>
    public void SetHoverDescriber(Func<InspectionTarget, string?>? describe)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _describeHover = describe;
        SetHover(null, null);
        UpdateStatus();
    }

    /// <summary>Fits a map area into the view with the options' fit margin and scale limits.</summary>
    /// <param name="area">The area to frame.</param>
    /// <returns>False when no current document is installed or the area is uninitialized.</returns>
    public bool FrameArea(MapRectangle area)
    {
        if (!IsCurrent || area.Width <= 0 || area.Height <= 0)
        {
            return false;
        }

        _fitToView = false;
        _pendingFocus = null;
        if (ViewState is null)
        {
            _pendingView = (area, default, 0d);
        }
        else
        {
            SetView(FitArea(area, ViewState.ViewportWidth, ViewState.ViewportHeight));
        }

        InvalidateInspection();
        Invalidate();
        return true;
    }

    /// <summary>Centers the view on a map point at a scale clamped to the options' limits.</summary>
    /// <param name="center">The finite map point for the viewport center.</param>
    /// <param name="scale">The positive finite scale in DIPs per map unit.</param>
    /// <returns>False when no current document is installed or a value is not finite and positive.</returns>
    public bool TrySetView(MapPoint center, double scale)
    {
        if (!IsCurrent || !double.IsFinite(center.X) || !double.IsFinite(center.Y) || !double.IsFinite(scale) ||
            scale <= 0)
        {
            return false;
        }

        var clamped = _viewOptions.ClampScale(scale);
        _fitToView = false;
        _pendingFocus = null;
        if (ViewState is null)
        {
            _pendingView = (null, center, clamped);
        }
        else
        {
            SetView(new MapViewportState(center, clamped, ViewState.ViewportWidth, ViewState.ViewportHeight));
        }

        InvalidateInspection();
        Invalidate();
        return true;
    }

    /// <summary>Fits the document and restores the default layers, categories, disabled filter and grid.</summary>
    /// <remarks>The selection is kept; hosts that frame an entry's default area call <see cref="FrameArea" /> next.</remarks>
    public void ResetView()
    {
        if (!IsCurrent)
        {
            return;
        }

        BuildLayerChoices(false);
        BuildCategories(false);
        _includeDisabled = false;
        _showGrid = true;
        _fitToView = true;
        _pendingFocus = null;
        _pendingView = null;
        UpdateSize();
        VisibilityUpdated();
    }

    /// <summary>Mounts one fresh native surface while reusing the source and viewport retained by this control.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        if (Localization.Localization.GetContext(this) is { } owner && !ReferenceEquals(owner, _localization))
        {
            if (_localization is not null)
            {
                _localization.Language.Changed -= LanguageChanged;
            }

            _localization = owner;
            owner.Language.Changed += LanguageChanged;
            _layerChoices.SetLocalization(owner);
        }

        if (_canvas is null)
        {
            _canvas = new CanvasControl { IsTabStop = true, IsEnabled = _active };
            AutomationProperties.SetAutomationId(_canvas, "Map.Viewport");
            _canvas.CreateResources += CreateResources;
            _canvas.Draw += Draw;
            _input = new MapInputController(_canvas, Pan, ZoomAt, Inspect, Hover, Fit) { Options = _viewOptions };
            _surface.Children.Insert(0, _canvas);
        }

        RefreshText();
        UpdateSize();
        UpdateVisibility();
        Invalidate();
    }

    /// <summary>Breaks native/managed canvas cycles on unmount while retaining portable presentation state.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _layerFlyout.Hide();
        InvalidateInspection();
        Unmount();
    }

    /// <summary>Disposes input and device images before removing the Win2D native visual tree.</summary>
    private void Unmount()
    {
        _input?.Dispose();
        _input = null;
        ResetRenderer();
        if (_canvas is not { } canvas)
        {
            return;
        }

        _canvas = null;
        canvas.CreateResources -= CreateResources;
        canvas.Draw -= Draw;
        _surface.Children.Remove(canvas);
        canvas.RemoveFromVisualTree();
    }

    /// <summary>
    ///     Replaces the renderer whenever Win2D creates resources, and starts tile streaming over unless only the DPI
    ///     changed: a DPI change keeps the device, so cached tiles stay valid and failed tiles are not retried.
    /// </summary>
    private void CreateResources(CanvasControl sender, CanvasCreateResourcesEventArgs args)
    {
        ReplaceRenderer();
        if (args.Reason != CanvasCreateResourcesReason.DpiChanged)
        {
            _tiles.Reset();
        }
    }

    /// <summary>Draws only current active bindings; renderer failures become visible diagnostics instead of stale pixels.</summary>
    private void Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        if (!ReferenceEquals(sender, _canvas) || !_active || !IsCurrent || ViewState is null ||
            _error is not null)
        {
            return;
        }

        try
        {
            var frame = new NativeMapRenderer.Frame
            {
                VisibleLayers = VisibleLayers, VisibleCategories = _visibleCategories,
                IncludeDisabled = _includeDisabled, ShowGrid = _showGrid, Filtering = _filtering.IsChecked == true,
                Options = _viewOptions, SelectionItem = ResolveMarkerItem(_selection.SelectedTarget),
                SelectionBounds = _details?.Bounds,
                HoverItem = _hover is { Kind: InspectionHitKind.MapMarker } hover
                    ? ResolveMarkerItem(hover.Target)
                    : null,
                Tiles = _tiles
            };
            _renderer.Draw(sender.Device, args.DrawingSession, _document!, ViewState, frame, _sourceCancellation);
        }
        catch (OperationCanceledException) when (_sourceCancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _error = string.IsNullOrWhiteSpace(exception.Message)
                ? $"{exception.GetType().Name} (0x{exception.HResult:X8})"
                : exception.Message;
            ResetRenderer();
            RefreshText();
            UpdateVisibility();
        }
    }

    /// <summary>Releases all images and streamed tiles owned by the previous document, device or canvas.</summary>
    private void ResetRenderer()
    {
        ReplaceRenderer();
        _tiles.Reset();
    }

    /// <summary>Disposes the renderer's cached images, text layouts and geometry for a fresh renderer; streamed tiles stay.</summary>
    private void ReplaceRenderer()
    {
        _renderer.Dispose();
        _renderer = new NativeMapRenderer();
    }

    /// <summary>Requests a single native draw after a presentation change.</summary>
    private void Invalidate()
    {
        if (!_disposed && _active)
        {
            _canvas?.Invalidate();
        }

        UpdateStatus();
    }

    /// <summary>Requests one native draw after uploaded tiles changed what the map shows.</summary>
    private void InvalidateTiles()
    {
        if (!_disposed && _active)
        {
            _canvas?.Invalidate();
        }
    }

    /// <summary>Follows the build status of every tiled layer whose source reports one.</summary>
    /// <param name="document">The installed document.</param>
    private void AttachTileStatus(MapDocument document)
    {
        DetachTileStatus();
        foreach (var layer in document.Layers)
        {
            if (layer.TileSource is not IMapTileSourceStatus status)
            {
                continue;
            }

            _tileStatusLayers.Add((layer, status));
            if (_tileStatusSources.Add(status))
            {
                status.StatusChanged += TileStatusChanged;
            }
        }
    }

    /// <summary>Stops following the tiled layers' build status.</summary>
    private void DetachTileStatus()
    {
        foreach (var status in _tileStatusSources)
        {
            status.StatusChanged -= TileStatusChanged;
        }

        _tileStatusSources.Clear();
        _tileStatusLayers.Clear();
    }

    /// <summary>Marshals a tile source's status change to the UI thread, then redraws and refreshes the status line.</summary>
    /// <param name="sender">The tile source, on any thread.</param>
    /// <param name="args">Unused.</param>
    private void TileStatusChanged(object? sender, EventArgs args)
    {
        _ = _dispatcher.TryEnqueue(() =>
        {
            if (!_disposed && sender is IMapTileSourceStatus status && _tileStatusSources.Contains(status))
            {
                Invalidate();
            }
        });
    }

    /// <summary>Composes the status-line prefix of the visible tiled layers that are building or failed.</summary>
    /// <returns>The prefix, or null when every visible tiled layer is ready or none reports a status.</returns>
    private string? TileStatusPrefix()
    {
        if (_tileStatusLayers.Count == 0 || _document is not { } document)
        {
            return null;
        }

        _tileStatusEntries.Clear();
        var documentStrings = _localization?.Language.Catalog ?? _strings;
        foreach (var (layer, status) in _tileStatusLayers)
        {
            var drawn = VisibleLayers.Contains(layer.Id) && !document.Layers.Any(other =>
                VisibleLayers.Contains(other.Id) &&
                other.SupersedesLayerIds.Contains(layer.Id, StringComparer.Ordinal));
            var state = status.State switch
            {
                MapTileSourceState.Building => MapTileStatusText.LayerStatus.Building,
                MapTileSourceState.Failed => MapTileStatusText.LayerStatus.Failed,
                _ => MapTileStatusText.LayerStatus.Ready
            };
            _tileStatusEntries.Add(new MapTileStatusText.Layer(
                layer.LabelResourceKey is { } key ? documentStrings.GetString(key) : layer.Label, drawn, state,
                status.Message));
        }

        return MapTileStatusText.Prefix(_tileStatusEntries, _strings.GetString("Map.TileLayerBuilding"),
            _strings.GetString("Map.TileLayerFailed"), _strings.Culture);
    }

    /// <summary>Fits the initial document or preserves the manual camera center when the available area changes.</summary>
    private void UpdateSize()
    {
        if (_document is null || _surface.ActualWidth <= 0 || _surface.ActualHeight <= 0)
        {
            return;
        }

        var width = _surface.ActualWidth;
        var height = _surface.ActualHeight;
        var next = _fitToView || ViewState is null
            ? FitArea(_document.Bounds, width, height)
            : ViewState.Resize(width, height);
        if (_pendingFocus is { } focus)
        {
            _pendingFocus = null;
            if (IsCurrent && focus.IsCompatibleWith(_document))
            {
                next = new MapViewportState(focus.Point, next.Scale, next.ViewportWidth, next.ViewportHeight);
                _fitToView = false;
            }
        }

        if (_pendingView is { } pending)
        {
            _pendingView = null;
            next = pending.Area is { } area
                ? FitArea(area, width, height)
                : new MapViewportState(pending.Center, pending.Scale, width, height);
            _fitToView = false;
        }

        SetView(next);
        InvalidateInspection();
        UpdateStatus();
    }

    /// <summary>Fits an area with the options' margin and scale limits.</summary>
    /// <param name="area">The map area.</param>
    /// <param name="width">The viewport width in DIPs.</param>
    /// <param name="height">The viewport height in DIPs.</param>
    /// <returns>The fitted viewport.</returns>
    private MapViewportState FitArea(MapRectangle area, double width, double height)
    {
        return ClampView(MapViewportState.Fit(area, width, height, _viewOptions.FitMargin));
    }

    /// <summary>Clamps a viewport's scale into the options' limits, returning it unchanged when already inside.</summary>
    /// <param name="view">The viewport.</param>
    /// <returns>The admitted viewport.</returns>
    private MapViewportState ClampView(MapViewportState view)
    {
        return view.Scale >= _viewOptions.MinimumScale && view.Scale <= _viewOptions.MaximumScale
            ? view
            : new MapViewportState(view.Center, _viewOptions.ClampScale(view.Scale), view.ViewportWidth,
                view.ViewportHeight);
    }

    /// <summary>Replaces the retained transform and reports a change.</summary>
    /// <param name="view">The new transform, or null before layout or after clearing.</param>
    private void SetView(MapViewportState? view)
    {
        if (ReferenceEquals(view, ViewState))
        {
            return;
        }

        ViewState = view;
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Updates projection and the viewport cover's clip once after a real viewport resize.</summary>
    private void SurfaceSizeChanged(object sender, SizeChangedEventArgs args)
    {
        _coverClip.Rect = new Windows.Foundation.Rect(0, 0, args.NewSize.Width, args.NewSize.Height);
        UpdateSize();
        Invalidate();
    }

    /// <summary>Centers all document bounds without changing the inspected source occurrence.</summary>
    private void Fit()
    {
        if (!IsCurrent || !_active)
        {
            return;
        }

        _fitToView = true;
        UpdateSize();
        Invalidate();
    }

    /// <summary>Dispatches the fit button to the shared viewport math.</summary>
    private void FitClicked(object sender, RoutedEventArgs args)
    {
        Fit();
    }

    /// <summary>Selects one DIP per map unit while retaining the current center.</summary>
    private void ActualSizeClicked(object sender, RoutedEventArgs args)
    {
        if (ViewState is { } view)
        {
            ZoomCenter(1 / view.Scale);
        }
    }

    /// <summary>Zooms inward around the current center.</summary>
    private void ZoomInClicked(object sender, RoutedEventArgs args)
    {
        ZoomCenter(_viewOptions.ButtonZoomFactor);
    }

    /// <summary>Zooms outward around the current center.</summary>
    private void ZoomOutClicked(object sender, RoutedEventArgs args)
    {
        ZoomCenter(1 / _viewOptions.ButtonZoomFactor);
    }

    /// <summary>Applies a center-based toolbar zoom through the same cursor-anchored operation.</summary>
    private void ZoomCenter(double factor)
    {
        if (ViewState is { } view)
        {
            ZoomAt(new MapPoint(view.ViewportWidth / 2, view.ViewportHeight / 2), factor);
        }
    }

    /// <summary>Moves content in DIPs, preserving selected identities while expiring previous hit evidence.</summary>
    private void Pan(double dx, double dy)
    {
        if (!IsCurrent || !_active || ViewState is null)
        {
            return;
        }

        SetView(ViewState.Pan(dx, dy));
        _fitToView = false;
        InvalidateInspection();
        Invalidate();
    }

    /// <summary>Keeps the map point beneath a screen position fixed during zoom, within the options' scale limits.</summary>
    private void ZoomAt(MapPoint screen, double factor)
    {
        if (!IsCurrent || !_active || ViewState is not { } view)
        {
            return;
        }

        var target = view.Scale * factor;
        if (target >= _viewOptions.MinimumScale && target <= _viewOptions.MaximumScale)
        {
            SetView(view.ZoomAt(screen, factor));
        }
        else
        {
            // The same cursor anchoring as MapViewportState.ZoomAt, at the options' clamped scale.
            var anchor = view.ToMap(screen);
            var scale = Math.Clamp(target, _viewOptions.MinimumScale, _viewOptions.MaximumScale);
            SetView(new MapViewportState(new MapPoint(anchor.X - (screen.X - view.ViewportWidth * .5) / scale,
                    anchor.Y - (screen.Y - view.ViewportHeight * .5) / scale), scale, view.ViewportWidth,
                view.ViewportHeight));
        }

        _fitToView = false;
        InvalidateInspection();
        Invalidate();
    }

    /// <summary>Shows current map and optional world coordinates, and queries hover feedback when the options ask for it.</summary>
    /// <param name="screen">The pointer position, or null when the pointer left the map.</param>
    /// <param name="dragging">Whether a drag is panning, which suspends hover queries.</param>
    private void Hover(MapPoint? screen, bool dragging)
    {
        if (!IsCurrent)
        {
            return;
        }

        if (screen is not { } point)
        {
            SetHover(null, null);
            UpdateStatus();
            return;
        }

        _cursor = point;
        if (!dragging && _active && _viewOptions.QueryOnHover)
        {
            QueryHover(point);
        }

        UpdateStatus();
    }

    /// <summary>Asks the provider what lies under the pointer, exactly as a click would, without changing the selection.</summary>
    /// <param name="screen">The pointer position.</param>
    private void QueryHover(MapPoint screen)
    {
        if (_provider is null || ViewState is null)
        {
            return;
        }

        var generation = _generation;
        var token = _sourceCancellation;
        try
        {
            var hits = _provider.Query(CreateContext(screen), token);
            if (generation != _generation || !IsCurrent)
            {
                return;
            }

            SetHover(hits.Count > 0 ? hits[0] : null, ViewState.ToMap(screen));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer document or source cancelled this hover query; its own query reports instead.
        }
        catch (Exception exception)
        {
            if (generation != _generation)
            {
                return;
            }

            _inspectionError = exception.Message;
            SetHover(null, null);
        }
    }

    /// <summary>Records the hover hit and text, redrawing and raising <see cref="HoverChanged" /> only on a change.</summary>
    /// <param name="hit">The best hit under the pointer, or null.</param>
    /// <param name="point">The pointer's map position, or null when the pointer left the map.</param>
    private void SetHover(InspectionResult? hit, MapPoint? point)
    {
        var text = point is { } position ? HoverText(hit, position) : null;
        var targetChanged = !Equals(hit?.Target, _hover?.Target) || hit?.Kind != _hover?.Kind;
        var changed = targetChanged || !string.Equals(text, _hoverText, StringComparison.Ordinal);
        _hover = hit;
        _hoverText = text;
        SetHandCursor(hit is not null);
        if (targetChanged && !_disposed && _active)
        {
            _canvas?.Invalidate();
        }

        if (changed)
        {
            HoverChanged?.Invoke(this, new MapHoverChangedEventArgs(hit, text));
        }
    }

    /// <summary>
    ///     Resolves the status-line hover text: the host's lookup, else a marker label or the cell numbers; a cell outside
    ///     the grid's cell bounds names no coordinate.
    /// </summary>
    /// <param name="hit">The best hit, or null.</param>
    /// <param name="point">The pointer's map position.</param>
    /// <returns>The text, or null for none.</returns>
    private string? HoverText(InspectionResult? hit, MapPoint point)
    {
        if (hit is not null && _describeHover is { } describe)
        {
            try
            {
                if (describe(hit.Target) is { } text)
                {
                    return text;
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _inspectionError = exception.Message;
            }
        }

        if (hit is { Kind: InspectionHitKind.MapMarker } && TryResolveMarker(hit.Target, out _, out var marker) &&
            marker.Label.Length > 0)
        {
            return _strings.Format("Map.Hover.Marker", marker.Label);
        }

        return _document?.Grid is { } grid && grid.TryGetCell(point, out var cell) && grid.Contains(cell)
            ? _strings.Format("Map.Hover.Cell", cell.Column, cell.Row)
            : null;
    }

    /// <summary>Shows the hand cursor while the pointer is over something a click would select, as the World tab does.</summary>
    /// <param name="hand">Whether a click would select something.</param>
    private void SetHandCursor(bool hand)
    {
        if (hand == _handShown)
        {
            return;
        }

        _handShown = hand;
        ProtectedCursor = hand ? _handCursor ??= InputSystemCursor.Create(InputSystemCursorShape.Hand) : null;
    }

    /// <summary>Builds the query context shared by clicks and hovers from the current view and visibility.</summary>
    /// <param name="screen">The pointer position.</param>
    /// <returns>The context.</returns>
    private MapInspectionContext CreateContext(MapPoint screen)
    {
        var view = ViewState!;
        return new MapInspectionContext(view.ToMap(screen), _viewOptions.HitTolerance / view.Scale, VisibleLayers)
        {
            Scale = view.Scale, VisibleCategories = _visibleCategories, IncludeDisabled = _includeDisabled
        };
    }

    /// <summary>Applies a bounded provider query through existing source-bound cycling and history.</summary>
    private void Inspect(MapPoint screen)
    {
        if (!IsCurrent || !_active || _provider is null || ViewState is null)
        {
            return;
        }

        var generation = _generation;
        var token = _sourceCancellation;
        try
        {
            _inspection.ClearEvidence();
            _inspectionError = null;
            var query = _selection.BeginQuery();
            var hits = _provider.Query(CreateContext(screen), token);
            if (generation != _generation || !IsCurrent)
            {
                return;
            }

            if (_selection.TryApply(query, hits, InspectionMissBehavior.ClearSelection, token))
            {
                RefreshSelection();
                Invalidate();
                PublishSelection(MapSelectionOrigin.Click, true);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (generation == _generation)
            {
                _inspectionError = exception.Message;
                UpdateStatus();
            }
        }
    }

    /// <summary>Restores the previous source occurrence using the existing bounded history.</summary>
    private void Back()
    {
        if (!IsCurrent || !_active)
        {
            return;
        }

        _selection.Back();
        RefreshSelection();
        Invalidate();
        PublishSelection(MapSelectionOrigin.Back, false);
    }

    /// <summary>Clears source selection and history without changing camera or export checks.</summary>
    private void ClearSelection()
    {
        if (_disposed || !_active)
        {
            return;
        }

        _selection.Clear();
        RefreshSelection();
        Invalidate();
        PublishSelection(MapSelectionOrigin.Clear, false);
    }

    /// <summary>Raises <see cref="SelectionChanged" /> when the selection differs from the last one reported.</summary>
    /// <param name="origin">What changed the selection.</param>
    /// <param name="always">Whether to report even an unchanged selection, as every accepted click is reported.</param>
    private void PublishSelection(MapSelectionOrigin origin, bool always)
    {
        var target = IsCurrent ? _selection.SelectedTarget : null;
        if (!always && Equals(target, _publishedSelection))
        {
            return;
        }

        _publishedSelection = target;
        if (SelectionChanged is null)
        {
            return;
        }

        _publishingSelection = true;
        try
        {
            SelectionChanged?.Invoke(this, new MapSelectionChangedEventArgs(target,
                origin == MapSelectionOrigin.Click ? _selection.CurrentResult : null, origin));
        }
        finally
        {
            _publishingSelection = false;
        }
    }

    /// <summary>Refreshes copied property presentation and optional highlight bounds without decoding source data.</summary>
    private void RefreshSelection()
    {
        var generation = _generation;
        try
        {
            var details = IsCurrent && _selection.SelectedTarget is { } target ? _describe?.Invoke(target) : null;
            if (generation != _generation)
            {
                return;
            }

            _details = details;
            _inspectionError = null;
        }
        catch (Exception exception)
        {
            if (generation != _generation)
            {
                return;
            }

            _details = null;
            _inspectionError = exception.Message;
        }

        _inspection.Present(_details, IsCurrent ? _selection.SelectedTarget : null,
            _selection.CurrentResult, _selection.HistoryCount > 0, _strings, _sourceCancellation);
    }

    /// <summary>Revokes current geometric evidence while retaining copied properties, history and target identity.</summary>
    private void InvalidateInspection()
    {
        _selection.InvalidateQueries();
        _inspection.ClearEvidence();
    }

    /// <summary>Finds the marker behind an occurrence through the marker provider's element bridge.</summary>
    /// <param name="target">The occurrence.</param>
    /// <param name="layerIndex">The marker's layer index when found.</param>
    /// <param name="marker">The marker when found.</param>
    /// <returns>True when the occurrence is a materialized marker of the current document.</returns>
    private bool TryResolveMarker(InspectionTarget? target, out int layerIndex, out MapMarker marker)
    {
        layerIndex = -1;
        marker = default;
        if (target is null || _document is not { } document ||
            _provider is not MapMarkerInspectionProvider provider ||
            !provider.Targets.TryGetElementId(target, out var id))
        {
            return false;
        }

        _markers ??= IndexMarkers(document);
        if (!_markers.TryGetValue(id, out var entry))
        {
            return false;
        }

        (layerIndex, marker) = entry;
        return true;
    }

    /// <summary>Resolves the selected or hovered marker at the current scale for its outline.</summary>
    /// <param name="target">The occurrence.</param>
    /// <returns>The resolved marker, or null when the occurrence is not a materialized marker.</returns>
    private MapMarkerDrawItem? ResolveMarkerItem(InspectionTarget? target)
    {
        return ViewState is { } view && TryResolveMarker(target, out var layerIndex, out var marker) &&
               MapMarkerDrawPlan.TryCreateItem(_document!, layerIndex, marker, view, out var item)
            ? item
            : null;
    }

    /// <summary>Indexes the document's materialized markers by identity once per document.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The index.</returns>
    private static Dictionary<ulong, (int LayerIndex, MapMarker Marker)> IndexMarkers(MapDocument document)
    {
        var index = new Dictionary<ulong, (int LayerIndex, MapMarker Marker)>();
        for (var layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            foreach (var marker in document.Layers[layerIndex].Markers)
            {
                index[marker.Id] = (layerIndex, marker);
            }
        }

        return index;
    }

    /// <summary>Adapts immutable map layers into the shared checklist without executing visibility gestures.</summary>
    /// <param name="retain">Whether existing layer decisions belong to the same source domain and coordinate frame.</param>
    /// <remarks>Layers of an exclusive group are offered as radio buttons above the checklist instead.</remarks>
    private void BuildLayerChoices(bool retain)
    {
        if (_document is null)
        {
            return;
        }

        _layerSelection.ReplaceOptions(_document.Layers.Where(static layer => layer.ExclusiveGroupId is null)
            .Select(layer => new LayerSelectionOption(layer.Id,
                layer.LabelResourceKey is { } key ? DocumentText.Resource(key) : DocumentText.Raw(layer.Label),
                layer.Visible)), retain);
        var previous = retain ? _exclusiveSelection : new Dictionary<string, string?>(StringComparer.Ordinal);
        _exclusiveSelection = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var group in _document.Layers.Select(static layer => layer.ExclusiveGroupId).OfType<string>()
                     .Distinct(StringComparer.Ordinal))
        {
            var members = _document.Layers.Where(layer =>
                string.Equals(layer.ExclusiveGroupId, group, StringComparison.Ordinal)).ToArray();
            _exclusiveSelection[group] = previous.TryGetValue(group, out var kept) &&
                                         members.Any(layer => string.Equals(layer.Id, kept, StringComparison.Ordinal))
                ? kept
                : members.FirstOrDefault(static layer => layer.Visible)?.Id;
        }

        RebuildExclusiveChoices();
        _layers.Visibility = _document.Layers.Count > 1 && !LayersInSettings ? Visibility.Visible : Visibility.Collapsed;
        VisibleLayers = ComputeVisibleLayers();
    }

    /// <summary>Sets the visible categories to the legend defaults, or keeps known decisions within one domain.</summary>
    /// <param name="retain">Whether existing category decisions belong to the same source domain and coordinate frame.</param>
    private void BuildCategories(bool retain)
    {
        if (_document is null)
        {
            return;
        }

        var visible = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in _document.Legend.Categories)
        {
            var shown = retain && _categoryIds.Contains(category.Id)
                ? _visibleCategories.Contains(category.Id)
                : category.VisibleByDefault;
            if (shown)
            {
                visible.Add(category.Id);
            }
        }

        _categoryIds = _document.Legend.Categories.Select(static category => category.Id)
            .ToFrozenSet(StringComparer.Ordinal);
        _visibleCategories = visible.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Combines the checklist's layers with the chosen layer of every exclusive group.</summary>
    /// <returns>The visible layer identities.</returns>
    private IReadOnlySet<string> ComputeVisibleLayers()
    {
        var chosen = _exclusiveSelection.Values.OfType<string>().ToArray();
        if (chosen.Length == 0)
        {
            return _layerSelection.SelectedIds;
        }

        return _layerSelection.SelectedIds.Concat(chosen).ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Recreates the radio buttons of the exclusive layer groups in the Layers flyout.</summary>
    private void RebuildExclusiveChoices()
    {
        RetireExclusiveChoices();
        if (_document is not { } document || _exclusiveSelection.Count == 0)
        {
            _exclusiveChoices.Visibility = Visibility.Collapsed;
            return;
        }

        foreach (var group in _exclusiveSelection.Keys)
        {
            var heading = new TextBlock { Tag = group };
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level3);
            var buttons = new StackPanel { Spacing = 2 };
            foreach (var layer in document.Layers.Where(candidate =>
                         string.Equals(candidate.ExclusiveGroupId, group, StringComparison.Ordinal)))
            {
                var radio = new RadioButton { Tag = layer };
                AutomationProperties.SetAutomationId(radio, "Map.Layer." + layer.Id);
                radio.Checked += ExclusiveChoiceChecked;
                buttons.Children.Add(radio);
            }

            _exclusiveChoices.Children.Add(heading);
            _exclusiveChoices.Children.Add(buttons);
            if (LayersInSettings)
            {
                var list = new ComboBox { Tag = group, MinWidth = 160 };
                AutomationProperties.SetAutomationId(list, "Map.LayerGroup." + group);
                foreach (var layer in document.Layers.Where(candidate =>
                             string.Equals(candidate.ExclusiveGroupId, group, StringComparison.Ordinal)))
                {
                    list.Items.Add(new ComboBoxItem { Tag = layer });
                }

                list.SelectionChanged += ExclusiveListChanged;
                _barChoices.Children.Add(list);
            }
        }

        _exclusiveChoices.Visibility = Visibility.Visible;
        SyncExclusiveChoices();
        RefreshExclusiveText();
    }

    /// <summary>Detaches and removes the radio buttons of the exclusive layer groups.</summary>
    private void RetireExclusiveChoices()
    {
        foreach (var radio in ExclusiveRadios())
        {
            radio.Checked -= ExclusiveChoiceChecked;
        }

        foreach (var list in _barChoices.Children.OfType<ComboBox>())
        {
            list.SelectionChanged -= ExclusiveListChanged;
        }

        _exclusiveChoices.Children.Clear();
        _barChoices.Children.Clear();
    }

    /// <summary>Lists the radio buttons of the exclusive layer groups.</summary>
    /// <returns>The radio buttons in display order.</returns>
    private IEnumerable<RadioButton> ExclusiveRadios()
    {
        return _exclusiveChoices.Children.OfType<StackPanel>().SelectMany(static panel => panel.Children)
            .OfType<RadioButton>();
    }

    /// <summary>Mirrors the chosen layer of every group into its radio buttons without raising user gestures.</summary>
    private void SyncExclusiveChoices()
    {
        _updatingChoices = true;
        try
        {
            foreach (var radio in ExclusiveRadios())
            {
                var layer = (MapLayer)radio.Tag;
                radio.IsChecked = string.Equals(_exclusiveSelection.GetValueOrDefault(layer.ExclusiveGroupId!),
                    layer.Id, StringComparison.Ordinal);
            }

            foreach (var list in _barChoices.Children.OfType<ComboBox>())
            {
                var chosen = _exclusiveSelection.GetValueOrDefault((string)list.Tag);
                list.SelectedItem = list.Items.OfType<ComboBoxItem>()
                    .FirstOrDefault(item => string.Equals(((MapLayer)item.Tag).Id, chosen, StringComparison.Ordinal));
            }
        }
        finally
        {
            _updatingChoices = false;
        }
    }

    /// <summary>Applies a user's choice of background layer from the Layers flyout.</summary>
    private void ExclusiveChoiceChecked(object sender, RoutedEventArgs args)
    {
        if (_updatingChoices || !IsCurrent || sender is not RadioButton { Tag: MapLayer layer })
        {
            return;
        }

        SetLayerVisibility(layer.Id, true);
    }

    /// <summary>Applies a user's choice of background layer from a list at the start of the bar.</summary>
    private void ExclusiveListChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_updatingChoices || !IsCurrent || sender is not ComboBox { SelectedItem: ComboBoxItem { Tag: MapLayer layer } })
        {
            return;
        }

        SetLayerVisibility(layer.Id, true);
    }

    /// <summary>Refreshes the group headings and radio labels in the current display language.</summary>
    private void RefreshExclusiveText()
    {
        foreach (var heading in _exclusiveChoices.Children.OfType<TextBlock>())
        {
            heading.Text = _strings.GetString("Map.Layers.Background");
        }

        var documentStrings = _localization?.Language.Catalog ?? _strings;
        foreach (var radio in ExclusiveRadios())
        {
            var layer = (MapLayer)radio.Tag;
            var label = layer.LabelResourceKey is { } key ? documentStrings.GetString(key) : layer.Label;
            radio.Content = label;
            AutomationProperties.SetName(radio, label);
        }

        foreach (var list in _barChoices.Children.OfType<ComboBox>())
        {
            AutomationProperties.SetName(list, _strings.GetString("Map.Layers.Background"));
            foreach (var item in list.Items.OfType<ComboBoxItem>())
            {
                var layer = (MapLayer)item.Tag;
                item.Content = layer.LabelResourceKey is { } key ? documentStrings.GetString(key) : layer.Label;
            }
        }
    }

    /// <summary>Applies a programmatic or panel visibility change: drawing, hit testing and hover all follow it.</summary>
    private void VisibilityUpdated()
    {
        VisibleLayers = ComputeVisibleLayers();
        InvalidateInspection();
        SetHover(null, null);
        Invalidate();
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Invalidates map visibility and inspection only after a committed user checklist gesture.</summary>
    private void LayerChanged(object? sender, EventArgs args)
    {
        if (!IsCurrent)
        {
            return;
        }

        VisibleLayers = ComputeVisibleLayers();
        _selection.Clear();
        SetHover(null, null);
        RefreshSelection();
        Invalidate();
        PublishSelection(MapSelectionOrigin.Reset, false);
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Hosts the legend over the map's bottom-left corner while the options ask for it.</summary>
    private void UpdateLegendOverlay()
    {
        if (_viewOptions.ShowLegendOverlay && _legend is null && !_disposed)
        {
            _legend = new MapLegendPanel();
            _legend.Bind(this);
            _legendHost.Child = _legend;
        }
        else if (!_viewOptions.ShowLegendOverlay && _legend is { } legend)
        {
            _legendHost.Child = null;
            legend.Dispose();
            _legend = null;
        }

        UpdateVisibility();
    }

    /// <summary>
    ///     Switches enlarged rasters between hard-edged texels and linear interpolation without allocating another
    ///     decoded image; shrunk rasters are smoothed either way.
    /// </summary>
    private void FilteringChanged(object sender, RoutedEventArgs args)
    {
        Invalidate();
    }

    /// <summary>Updates common captions in place when the window's display language changes.</summary>
    private void LanguageChanged(object? sender, EventArgs args)
    {
        RefreshText();
    }

    /// <summary>Refreshes display strings, preserving canvas, camera, selection and application jobs.</summary>
    private void RefreshText()
    {
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        foreach (var (button, textKey) in new[] { (_fit, "Image.ZoomToFit"), (_zoomIn, "Map.ZoomIn"), (_zoomOut, "Map.ZoomOut") })
        {
            var name = _strings.GetString(textKey);
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
        }

        _actualSize.Content = _strings.GetString("Map.ActualSize");
        _layers.Content = _strings.GetString("Map.Layers");
        _filtering.Content = _strings.GetString("Image.Filtering");
        ToolTipService.SetToolTip(_filtering, _strings.GetString("Map.FilteringHelp"));
        if (_canvas is { } canvas)
        {
            AutomationProperties.SetName(canvas, _strings.GetString("Map.NavigationHelp"));
        }

        _placeholder.Text = _error is { } error ? _strings.Format("Map.RenderFailed", error)
            : _placeholderKey is { } key && _localization is { } owner ? owner.Language.GetString(key)
            : _strings.GetString("Map.Empty");
        RefreshExclusiveText();
        RefreshSelection();
        UpdateStatus();
    }

    /// <summary>
    ///     Shows explicit coordinate units and scale using the display culture, after any hover text, and after any tiled
    ///     layer's build status.
    /// </summary>
    private void UpdateStatus()
    {
        _zoom.Text = ViewState is { } view ? view.Scale.ToString("P0", _strings.Culture) : "";
        var tileStatus = TileStatusPrefix();
        if (_inspectionError is { } error)
        {
            _status.Text = MapTileStatusText.Compose(tileStatus, _strings.Format("Map.InspectionFailed", error));
            return;
        }

        if (_document is null || ViewState is null)
        {
            _status.Text = MapTileStatusText.Compose(tileStatus, "");
            return;
        }

        var point = _cursor is { } cursor ? ViewState.ToMap(cursor) : ViewState.Center;
        var text = _strings.Format("Map.Coordinates", point.X, point.Y, _document.Coordinates.Units);
        if (_document.Coordinates.TryToWorld(point, out var world))
        {
            text += "  ·  " + _strings.Format("Map.WorldCoordinates", world.X, world.Y, world.Z);
        }

        if (_hoverText is { } hover)
        {
            text = hover + "  ·  " + text;
        }

        _status.Text = MapTileStatusText.Compose(tileStatus, text);
        ToolTipService.SetToolTip(_status, _status.Text);
    }

    /// <summary>Retains control geometry while reflecting empty, loading, failed and usable states.</summary>
    private void UpdateVisibility()
    {
        var usable = IsCurrent && _error is null;
        if (_canvas is { } canvas)
        {
            canvas.Visibility = usable ? Visibility.Visible : Visibility.Collapsed;
        }

        _placeholder.Visibility = _error is not null || (!usable && !_loading.IsActive)
            ? Visibility.Visible
            : Visibility.Collapsed;
        _legendHost.Visibility = usable && _legend is not null ? Visibility.Visible : Visibility.Collapsed;
        _fit.IsEnabled = _actualSize.IsEnabled =
            _zoomIn.IsEnabled = _zoomOut.IsEnabled = _filtering.IsEnabled = usable && _active;
        _layers.IsEnabled = usable && _active;
        _layerChoices.IsEnabled = usable && _active;
        foreach (var radio in ExclusiveRadios())
        {
            radio.IsEnabled = usable && _active;
        }

        foreach (var list in _barChoices.Children.OfType<ComboBox>())
        {
            list.IsEnabled = usable && _active;
        }

        if (_document is null)
        {
            _layers.Visibility = Visibility.Collapsed;
        }
    }
}
