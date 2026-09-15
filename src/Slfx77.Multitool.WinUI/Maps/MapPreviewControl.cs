using Microsoft.Graphics.Canvas.UI;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using MapLayer = Slfx77.Multitool.Core.Maps.MapLayer;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Retained native raster/vector map with shared navigation, layers and occurrence-based inspection.</summary>
/// <remarks>Use on the window UI thread. The caller retains source pixels and providers until Clear or
/// Dispose returns. Drawing is synchronous; source cancellation revokes admission immediately and queues
/// retirement on the UI thread. Native canvases retire on unmount, while document/view state survives navigation.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class MapPreviewControl : UserControl, IDisposable
{
    private readonly Grid _surface = new();
    private readonly TextBlock _placeholder = new() { HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12) };
    private readonly ProgressRing _loading = new() { Width = 32, Height = 32, Visibility = Visibility.Collapsed };
    private readonly Button _fit = new() { MinWidth = 0 };
    private readonly Button _actualSize = new() { Content = "100%", MinWidth = 0 };
    private readonly Button _zoomOut = new() { Content = "−", MinWidth = 32 };
    private readonly Button _zoomIn = new() { Content = "+", MinWidth = 32 };
    private readonly TextBlock _zoom = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 44 };
    private readonly CheckBox _filtering = new() { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
    private readonly DropDownButton _layers = new() { MinWidth = 0 };
    private readonly Flyout _layerFlyout = new();
    private readonly StackPanel _layerChoices = new() { Spacing = 4 };
    private readonly TextBlock _status = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly InspectionSelection _selection = new(32, 64);
    private readonly MapInspectionPanel _inspection;
    private readonly HashSet<string> _visible = new(StringComparer.Ordinal);
    private NativeMapRenderer _renderer = new();
    private CanvasControl? _canvas;
    private MapInputController? _input;
    private MapDocument? _document;
    private MapViewportState? _view;
    private MapFocus? _pendingFocus;
    private IInspectionProvider<MapInspectionContext>? _provider;
    private Func<InspectionTarget, MapInspectionDetails>? _describe;
    private MapInspectionDetails? _details;
    private CancellationToken _sourceCancellation;
    private CancellationTokenRegistration _sourceRegistration;
    private LocalizationController? _localization;
    private IStringCatalog _strings = SharedStrings.Create();
    private string? _placeholderKey;
    private string? _error;
    private string? _inspectionError;
    private MapPoint? _cursor;
    private long _generation;
    private bool _fitToView = true;
    private bool _active = true;
    private bool _disposed;

    /// <summary>Creates shared native controls; the device surface is mounted only while loaded.</summary>
    public MapPreviewControl()
    {
        Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml") });
        _inspection = new MapInspectionPanel(Back, ClearSelection);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var control in new UIElement[] { _fit, _actualSize, _zoomOut, _zoomIn, _zoom, _layers, _filtering })
            toolbar.Children.Add(control);
        // Horizontal overflow remains keyboard accessible at narrow widths and under pseudo-localization.
        var toolbarScroll = new ScrollViewer { Content = toolbar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled };
        var card = new Border { Style = (Style)Resources["MultitoolCardBorderStyle"], Child = _surface, Padding = new Thickness(1) };
        _surface.Children.Add(_placeholder); _surface.Children.Add(_loading);
        var layout = new Grid { RowSpacing = 8 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(card, 1); Grid.SetRow(_status, 2);
        layout.Children.Add(toolbarScroll); layout.Children.Add(card); layout.Children.Add(_status); Content = layout;
        _layerFlyout.Content = new ScrollViewer { Content = _layerChoices, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _layers.Flyout = _layerFlyout;
        _fit.Click += FitClicked; _actualSize.Click += ActualSizeClicked;
        _zoomIn.Click += ZoomInClicked; _zoomOut.Click += ZoomOutClicked;
        _filtering.Checked += FilteringChanged; _filtering.Unchecked += FilteringChanged;
        _surface.SizeChanged += SurfaceSizeChanged; Loaded += OnLoaded; Unloaded += OnUnloaded;
        AutomationProperties.SetAutomationId(_fit, "Map.Fit");
        AutomationProperties.SetAutomationId(_actualSize, "Map.ActualSize");
        AutomationProperties.SetAutomationId(_zoomIn, "Map.ZoomIn");
        AutomationProperties.SetAutomationId(_zoomOut, "Map.ZoomOut");
        AutomationProperties.SetAutomationId(_zoom, "Map.Zoom");
        AutomationProperties.SetAutomationId(_layers, "Map.Layers");
        AutomationProperties.SetAutomationId(_filtering, "Map.Filtering");
        AutomationProperties.SetAutomationId(_status, "Map.Coordinates");
        RefreshText();
    }

    /// <summary>Gets shared inspection content for the caller's existing native sidebar.</summary>
    public FrameworkElement InspectionPanel => _inspection;
    /// <summary>Gets the retained map transform, or null before a document has been installed.</summary>
    public MapViewportState? ViewState => _view;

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
            throw new ArgumentException("The map provider must use the document's exact inspection domain.", nameof(provider));
        sourceCancellation.ThrowIfCancellationRequested();
        var retain = preserveView && _document is { } previous && ReferenceEquals(previous.Domain, document.Domain)
            && previous.Coordinates.HasSameFrame(document.Coordinates);
        var formerLayers = retain ? _document!.Layers.Select(layer => layer.Id).ToHashSet(StringComparer.Ordinal) : null;
        _sourceRegistration.Dispose(); _input?.Reset(); _layerFlyout.Hide(); ResetRenderer();
        var generation = ++_generation;
        _sourceCancellation = sourceCancellation; _document = document; _provider = provider; _describe = describe;
        _selection.Bind(document.Domain); InvalidateInspection(); _error = null;
        if (!retain) { _selection.Clear(); _visible.Clear(); _fitToView = true; _view = null; _pendingFocus = null; _cursor = null; }
        _visible.IntersectWith(document.Layers.Select(layer => layer.Id));
        foreach (var layer in document.Layers)
            if ((formerLayers is null || !formerLayers.Contains(layer.Id)) && layer.Visible) _visible.Add(layer.Id);
        UpdateSize(); BuildLayerChoices(); SetLoading(false); RefreshSelection(); UpdateVisibility(); Invalidate();
        _sourceRegistration = sourceCancellation.Register(() => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && generation == _generation) Clear();
        }));
    }

    /// <summary>Releases borrowed source references and all native bitmap caches synchronously on the UI thread.</summary>
    public void Clear()
    {
        ++_generation; _sourceRegistration.Dispose(); _sourceRegistration = default;
        _sourceCancellation = default; _input?.Reset(); _layerFlyout.Hide(); ResetRenderer();
        _document = null; _provider = null; _describe = null; _view = null; _details = null; _cursor = null; _error = null; _inspectionError = null;
        _pendingFocus = null;
        _selection.Bind(null); _visible.Clear(); _layerChoices.Children.Clear();
        SetLoading(false); RefreshSelection(); UpdateVisibility(); Invalidate();
    }

    /// <summary>Shows nonblocking preparation progress without discarding the retained map.</summary>
    public void SetLoading(bool loading)
    {
        _loading.IsActive = loading; _loading.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        UpdateVisibility();
    }

    /// <summary>Retains a domain-specific empty-state resource under the window's existing localization owner.</summary>
    public void SetPlaceholderKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key); _placeholderKey = key; RefreshText();
    }

    /// <summary>Deactivates input and drawing on navigation without losing map position or sidebar selection.</summary>
    public void SetPresentationActive(bool active)
    {
        if (_disposed || _active == active) return;
        _active = active; _input?.Reset(); _layerFlyout.Hide(); InvalidateInspection();
        if (_canvas is { } canvas) canvas.IsEnabled = active;
        _inspection.SetPresentationActive(active);
        UpdateVisibility();
        if (active) Invalidate();
    }

    /// <summary>Captures the center and selection in their explicit source/world/cell coordinate frame.</summary>
    public MapFocus? CaptureFocus() => IsCurrent && _document is { } document && _view is { } view
        ? new MapFocus(document.Domain, document.Coordinates, view.Center, _selection.SelectedTarget) : null;

    /// <summary>Restores compatible shared focus, rejecting replaced sources or different coordinate frames.</summary>
    /// <returns>True when the current document accepts the position and selection, including before its first layout.</returns>
    public bool TryRestoreFocus(MapFocus focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (!IsCurrent || _document is null || !focus.IsCompatibleWith(_document)) return false;
        if (_view is null) _pendingFocus = focus;
        else
        {
            _pendingFocus = null;
            _view = new MapViewportState(focus.Point, _view.Scale, _view.ViewportWidth, _view.ViewportHeight);
            _fitToView = false;
        }
        _selection.Select(focus.SelectedTarget); RefreshSelection(); Invalidate(); return true;
    }

    /// <summary>Checks admission without treating a queued cancellation callback as a live source.</summary>
    private bool IsCurrent => !_disposed && _document is not null && !_sourceCancellation.IsCancellationRequested;

    /// <summary>Mounts one fresh native surface while reusing the source and viewport retained by this control.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed) return;
        if (Slfx77.Multitool.WinUI.Localization.Localization.GetContext(this) is { } owner && !ReferenceEquals(owner, _localization))
        {
            if (_localization is not null) _localization.Language.Changed -= LanguageChanged;
            _localization = owner; owner.Language.Changed += LanguageChanged;
        }
        if (_canvas is null)
        {
            _canvas = new CanvasControl { IsTabStop = true, IsEnabled = _active };
            AutomationProperties.SetAutomationId(_canvas, "Map.Viewport");
            _canvas.CreateResources += CreateResources; _canvas.Draw += Draw;
            _input = new MapInputController(_canvas, Pan, ZoomAt, Inspect, Hover, Fit);
            _surface.Children.Insert(0, _canvas);
        }
        RefreshText(); UpdateSize(); UpdateVisibility(); Invalidate();
    }

    /// <summary>Breaks native/managed canvas cycles on unmount while retaining portable presentation state.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _layerFlyout.Hide(); InvalidateInspection(); Unmount();
    }

    /// <summary>Disposes input and device images before removing the Win2D native visual tree.</summary>
    private void Unmount()
    {
        _input?.Dispose(); _input = null; ResetRenderer();
        if (_canvas is not { } canvas) return;
        _canvas = null; canvas.CreateResources -= CreateResources; canvas.Draw -= Draw;
        _surface.Children.Remove(canvas); canvas.RemoveFromVisualTree();
    }

    /// <summary>Expires bitmap resources whenever Win2D replaces its device.</summary>
    private void CreateResources(CanvasControl sender, CanvasCreateResourcesEventArgs args) => ResetRenderer();

    /// <summary>Draws only current active bindings; renderer failures become visible diagnostics instead of stale pixels.</summary>
    private void Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        if (!ReferenceEquals(sender, _canvas) || !_active || !IsCurrent || _view is null || _error is not null) return;
        try { _renderer.Draw(sender.Device, args.DrawingSession, _document!, _view, _visible,
            _filtering.IsChecked == true, _details?.Bounds, _sourceCancellation); }
        catch (OperationCanceledException) when (_sourceCancellation.IsCancellationRequested) { }
        catch (Exception exception)
        {
            _error = string.IsNullOrWhiteSpace(exception.Message)
                ? $"{exception.GetType().Name} (0x{exception.HResult:X8})" : exception.Message;
            ResetRenderer(); RefreshText(); UpdateVisibility();
        }
    }

    /// <summary>Releases all images owned by the previous document, device or canvas.</summary>
    private void ResetRenderer() { _renderer.Dispose(); _renderer = new NativeMapRenderer(); }

    /// <summary>Requests a single native draw after a presentation change.</summary>
    private void Invalidate() { if (!_disposed && _active) _canvas?.Invalidate(); UpdateStatus(); }

    /// <summary>Fits the initial document or preserves the manual camera center when the available area changes.</summary>
    private void UpdateSize()
    {
        if (_document is null || _surface.ActualWidth <= 0 || _surface.ActualHeight <= 0) return;
        _view = _fitToView || _view is null ? MapViewportState.Fit(_document.Bounds, _surface.ActualWidth, _surface.ActualHeight)
            : _view.Resize(_surface.ActualWidth, _surface.ActualHeight);
        if (_pendingFocus is { } focus)
        {
            _pendingFocus = null;
            if (IsCurrent && focus.IsCompatibleWith(_document))
            {
                _view = new MapViewportState(focus.Point, _view.Scale, _view.ViewportWidth, _view.ViewportHeight);
                _fitToView = false;
            }
        }
        InvalidateInspection(); UpdateStatus();
    }

    /// <summary>Updates projection once after a real viewport resize.</summary>
    private void SurfaceSizeChanged(object sender, SizeChangedEventArgs args) { UpdateSize(); Invalidate(); }

    /// <summary>Centers all document bounds without changing the inspected source occurrence.</summary>
    private void Fit() { if (!IsCurrent || !_active) return; _fitToView = true; UpdateSize(); Invalidate(); }
    /// <summary>Dispatches the fit button to the shared viewport math.</summary>
    private void FitClicked(object sender, RoutedEventArgs args) => Fit();
    /// <summary>Selects one DIP per map unit while retaining the current center.</summary>
    private void ActualSizeClicked(object sender, RoutedEventArgs args) { if (_view is { } view) ZoomCenter(1 / view.Scale); }
    /// <summary>Zooms inward around the current center.</summary>
    private void ZoomInClicked(object sender, RoutedEventArgs args) => ZoomCenter(1.2);
    /// <summary>Zooms outward around the current center.</summary>
    private void ZoomOutClicked(object sender, RoutedEventArgs args) => ZoomCenter(1 / 1.2);
    /// <summary>Applies a center-based toolbar zoom through the same cursor-anchored operation.</summary>
    private void ZoomCenter(double factor) { if (_view is { } view) ZoomAt(new MapPoint(view.ViewportWidth / 2, view.ViewportHeight / 2), factor); }

    /// <summary>Moves content in DIPs, preserving selected identities while expiring previous hit evidence.</summary>
    private void Pan(double dx, double dy)
    {
        if (!IsCurrent || !_active || _view is null) return;
        _view = _view.Pan(dx, dy); _fitToView = false; InvalidateInspection(); Invalidate();
    }

    /// <summary>Keeps the map point beneath a screen position fixed during zoom.</summary>
    private void ZoomAt(MapPoint screen, double factor)
    {
        if (!IsCurrent || !_active || _view is null) return;
        _view = _view.ZoomAt(screen, factor); _fitToView = false; InvalidateInspection(); Invalidate();
    }

    /// <summary>Shows current map and optional world coordinates without issuing a geometry query.</summary>
    private void Hover(MapPoint screen) { if (IsCurrent) { _cursor = screen; UpdateStatus(); } }

    /// <summary>Applies a bounded provider query through existing source-bound cycling and history.</summary>
    private void Inspect(MapPoint screen)
    {
        if (!IsCurrent || !_active || _provider is null || _view is null) return;
        var generation = _generation; var token = _sourceCancellation;
        try
        {
            _inspection.ClearEvidence(); _inspectionError = null;
            var query = _selection.BeginQuery();
            var hits = _provider.Query(new MapInspectionContext(_view.ToMap(screen), 6 / _view.Scale, _visible), token);
            if (generation != _generation || !IsCurrent) return;
            if (_selection.TryApply(query, hits, InspectionMissBehavior.ClearSelection, token)) { RefreshSelection(); Invalidate(); }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (generation == _generation) { _inspectionError = exception.Message; UpdateStatus(); }
        }
    }

    /// <summary>Restores the previous source occurrence using the existing bounded history.</summary>
    private void Back() { if (!IsCurrent || !_active) return; _selection.Back(); RefreshSelection(); Invalidate(); }
    /// <summary>Clears source selection and history without changing camera or export checks.</summary>
    private void ClearSelection() { if (_disposed || !_active) return; _selection.Clear(); RefreshSelection(); Invalidate(); }

    /// <summary>Refreshes copied property presentation and optional highlight bounds without decoding source data.</summary>
    private void RefreshSelection()
    {
        var generation = _generation;
        try
        {
            var details = IsCurrent && _selection.SelectedTarget is { } target ? _describe?.Invoke(target) : null;
            if (generation != _generation) return;
            _details = details; _inspectionError = null;
        }
        catch (Exception exception)
        {
            if (generation != _generation) return;
            _details = null; _inspectionError = exception.Message;
        }
        _inspection.Present(_details, IsCurrent ? _selection.SelectedTarget : null,
            _selection.CurrentResult, _selection.HistoryCount > 0, _strings, _sourceCancellation);
    }

    /// <summary>Revokes current geometric evidence while retaining copied properties, history and target identity.</summary>
    private void InvalidateInspection() { _selection.InvalidateQueries(); _inspection.ClearEvidence(); }

    /// <summary>Builds checkbox visibility commands without changing application source-layer composition.</summary>
    private void BuildLayerChoices()
    {
        _layerChoices.Children.Clear();
        if (_document is null) return;
        foreach (var layer in _document.Layers)
        {
            var choice = new CheckBox { Content = LayerLabel(layer), Tag = layer.Id, IsChecked = _visible.Contains(layer.Id) };
            AutomationProperties.SetAutomationId(choice, "Map.Layer." + layer.Id);
            choice.Checked += LayerChanged; choice.Unchecked += LayerChanged; _layerChoices.Children.Add(choice);
        }
        _layers.Visibility = _document.Layers.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Changes only shared presentation visibility and clears potentially hidden selection evidence.</summary>
    private void LayerChanged(object sender, RoutedEventArgs args)
    {
        if (sender is not CheckBox { Tag: string id } choice || !IsCurrent) return;
        if (choice.IsChecked == true) _visible.Add(id); else _visible.Remove(id);
        _selection.Clear(); RefreshSelection(); Invalidate();
    }

    /// <summary>Changes native raster interpolation without allocating another decoded image.</summary>
    private void FilteringChanged(object sender, RoutedEventArgs args) => Invalidate();

    /// <summary>Updates common captions in place when the window's display language changes.</summary>
    private void LanguageChanged(object? sender, EventArgs args) => RefreshText();

    /// <summary>Resolves shared labels while preserving uninterpreted application/source names.</summary>
    /// <param name="layer">The current immutable layer and optional shared resource key.</param>
    /// <returns>The current display caption; invariant layer identities never change with language.</returns>
    private string LayerLabel(MapLayer layer) => layer.LabelResourceKey is { } key ? _strings.GetString(key) : layer.Label;

    /// <summary>Refreshes display strings, preserving canvas, camera, selection and application jobs.</summary>
    private void RefreshText()
    {
        _strings = SharedStrings.Create(_localization?.Language.Culture, _localization?.Language.IsPseudoLocalized ?? false);
        if (_document is { } document)
            for (var index = 0; index < document.Layers.Count && index < _layerChoices.Children.Count; index++)
                ((CheckBox)_layerChoices.Children[index]).Content = LayerLabel(document.Layers[index]);
        _fit.Content = _strings.GetString("Image.ZoomToFit"); _layers.Content = _strings.GetString("Map.Layers");
        _filtering.Content = _strings.GetString("Image.Filtering");
        ToolTipService.SetToolTip(_filtering, _strings.GetString("Image.FilteringHelp"));
        AutomationProperties.SetName(_zoomIn, _strings.GetString("Map.ZoomIn"));
        AutomationProperties.SetName(_zoomOut, _strings.GetString("Map.ZoomOut"));
        if (_canvas is { } canvas) AutomationProperties.SetName(canvas, _strings.GetString("Map.NavigationHelp"));
        _placeholder.Text = _error is { } error ? _strings.Format("Map.RenderFailed", error)
            : _placeholderKey is { } key && _localization is { } owner ? owner.Language.GetString(key) : _strings.GetString("Map.Empty");
        RefreshSelection(); UpdateStatus();
    }

    /// <summary>Shows explicit coordinate units and scale using the display culture.</summary>
    private void UpdateStatus()
    {
        _zoom.Text = _view is { } view ? (view.Scale * 100).ToString("0.#", _strings.Culture) + "%" : "";
        if (_inspectionError is { } error) { _status.Text = _strings.Format("Map.InspectionFailed", error); return; }
        if (_document is null || _view is null) { _status.Text = ""; return; }
        var point = _cursor is { } cursor ? _view.ToMap(cursor) : _view.Center;
        _status.Text = _strings.Format("Map.Coordinates", point.X, point.Y, _document.Coordinates.Units);
        if (_document.Coordinates.TryToWorld(point, out var world))
            _status.Text += "  ·  " + _strings.Format("Map.WorldCoordinates", world.X, world.Y, world.Z);
        ToolTipService.SetToolTip(_status, _status.Text);
    }

    /// <summary>Retains control geometry while reflecting empty, loading, failed and usable states.</summary>
    private void UpdateVisibility()
    {
        var usable = IsCurrent && _error is null;
        if (_canvas is { } canvas) canvas.Visibility = usable ? Visibility.Visible : Visibility.Collapsed;
        _placeholder.Visibility = _error is not null || (!usable && !_loading.IsActive) ? Visibility.Visible : Visibility.Collapsed;
        _fit.IsEnabled = _actualSize.IsEnabled = _zoomIn.IsEnabled = _zoomOut.IsEnabled = _filtering.IsEnabled = usable && _active;
        _layers.IsEnabled = usable && _active;
        if (_document is null) _layers.Visibility = Visibility.Collapsed;
    }

    /// <summary>Retires the canvas and source binding and detaches the window's localization subscription.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        Clear(); Unmount(); _inspection.Dispose(); _disposed = true;
        Loaded -= OnLoaded; Unloaded -= OnUnloaded; _surface.SizeChanged -= SurfaceSizeChanged;
        if (_localization is not null) _localization.Language.Changed -= LanguageChanged;
        _localization = null;
    }
}
