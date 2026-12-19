// SPDX-License-Identifier: 0BSD

using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Maps;
using Slfx77.Multitool.WinUI.Workspaces;
using WinRT;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>
///     A world viewer for every game: a searchable catalog of worlds, the 2D map and the 3D scene of the open entry with a
///     split or focused layout, and a Settings, Inspection and Export side panel.
/// </summary>
/// <remarks>
///     This is the shared host of Bethesda Multitool's World tab (2D <c>WorldMapControl</c>, 3D
///     <c>WorldView3DControl</c>), driven by an <see cref="IWorldDocumentSource" /> adapter. Three columns: the catalog
///     (300 DIPs, at least 200, hideable), the viewer (at least 400) and the side panel (520, at least 380 when expanded),
///     with
///     splitters between them. The side panel starts open unless the app requests its accessible 36-DIP strip via
///     <see cref="IsInspectorPanelCollapsed" />. It retains its content and expanded width across toggles and never
///     persists its layout. Opening an entry cancels the previous load, loads its
///     map first and its scene when the 3D pane is shown (immediately in a preferred split), and keeps both while the entry stays open;
///     every result is checked against
///     the request and the source's current generation before it is shown. The 2D/3D choice appears only for entries
///     that offer both. Solo switching captures the place from the view still on screen and applies it to the other (the
///     map center, clamped, moves the 3D eye; the 3D eye centers the map), waiting for the 3D view to be ready when
///     needed, and the selection follows by element identity. A pick in either view raises
///     <see cref="SelectionChanged" /> and brings the Inspection tab forward. The adapter is called on the thread pool;
///     everything else runs on the UI thread. The 3D view comes from <see cref="SetScenePresenterFactory" />; without a
///     factory the host is 2D only. The 3D view's status line shows the presenter's first warning note
///     (<see cref="IWorldScenePresenter.Notes" />), such as models that could not be loaded, while no load failure or
///     panel
///     error of the host owns the line; information notes are never shown. Only an explicit consumer cover supplied
///     through
///     <see cref="SetSceneCover" /> is drawn over the scene. Dispose
///     with <see cref="DisposeAsync" /> before the window's graphics retire.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class WorldViewerHost : UserControl, IAsyncDisposable
{
    private const double CatalogMinimumWidth = 190;
    private const double CatalogWidth = 234;
    private const double PanelMinimumWidth = 255;
    private const double PanelWidth = 255;
    private const double ViewerMinimumWidth = 400;

    private readonly WorldCatalogPane _catalog;
    private readonly Border _catalogCard = new();

    private readonly ColumnDefinition _catalogColumn = new()
        { Width = new GridLength(CatalogWidth), MinWidth = CatalogMinimumWidth };

    private readonly ColumnDefinition _catalogGap = new() { Width = new GridLength(1) };
    private readonly GridSplitter _catalogSplitter = new();
    private readonly PanelWidthClamp _clamp;

    private readonly Button _collapsePanelButton = new()
    {
        MinWidth = 28,
        Width = 28,
        Height = 32,
        Padding = new Thickness(0),
        VerticalAlignment = VerticalAlignment.Top,
        Content = new FontIcon { Glyph = "\uE76C", FontSize = 12 }
    };

    private readonly Grid _columns = new();
    private readonly ContentControl _consumerSettings = Slot();
    private readonly ContentControl _defaultSettings = Slot();

    private readonly Button _expandPanelButton = new()
    {
        MinWidth = 28,
        Height = 32,
        Padding = new Thickness(0),
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Top,
        Content = new FontIcon { Glyph = "\uE76B", FontSize = 12 }
    };

    private readonly ContentControl _exportHost = Slot();
    private readonly SelectorBarItem _exportItem = new();

    private readonly TextBlock _exportPlaceholder =
        new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };

    private readonly ScrollViewer _exportPresenter = new();
    private readonly SelectorBarItem _inspectionItem = new();
    private readonly ContentControl _inspectionPresenter = Slot();
    private readonly ProgressRing _loading = new() { Width = 20, Height = 20, Visibility = Visibility.Collapsed };
    private readonly MapLayerSettingsPanel _mapSettings = new();
    private readonly HashSet<Task> _operations = [];

    private readonly Border _panelCard = new();
    private readonly PanelCollapseController _panelCollapse;

    private readonly ColumnDefinition _panelColumn = new()
        { Width = new GridLength(PanelWidth), MinWidth = PanelMinimumWidth };

    private readonly ContentControl _panelContent = Slot();
    private readonly SelectorBar _panelSelector = new();

    private readonly GridSplitter _panelSplitter = new();
    private readonly Border _panelStrip = new() { Padding = new Thickness(2), Visibility = Visibility.Collapsed };
    private readonly Dictionary<(WorldViewerPanelSlot Slot, WorldViewerMode Mode), FrameworkElement?> _panels = [];

    private readonly TextBlock _placeholder = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(12)
    };

    private readonly List<CancellationTokenSource> _retiredCancellations = [];
    private readonly WorldSceneCoverPanel _sceneCover;
    private readonly ContentControl _sceneHost = Slot();
    private readonly MapInspectionPanel _sceneInspection;
    private readonly WorldViewerSession _session = new();
    private readonly WorldViewerSplitPane _viewPanes;
    private readonly SelectorBarItem _settingsItem = new();
    private readonly ScrollViewer _settingsPresenter = new();

    private readonly TextBlock _status = new()
    {
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap
    };

    private readonly WorldViewModeChoice _viewMode;

    /// <summary>The row over the views: the 2D and 3D choice, the loading ring and the status, folded while all are empty.</summary>
    private readonly Grid _bar = new() { ColumnSpacing = 8 };
    private readonly Dictionary<WorldCapabilities, (string Key, object?[] Arguments)> _viewStatuses = [];

    private readonly ColumnDefinition _viewerColumn = new()
        { Width = new GridLength(1, GridUnitType.Star), MinWidth = ViewerMinimumWidth };

    private bool _active = true;
    private Func<IWorldDocumentSource, IWorldCatalogThumbnailProvider?>? _catalogThumbnailFactory;
    private Task? _disposal;
    private bool _disposed;
    private CancellationTokenSource? _entryCancellation;
    private Task<bool>? _entryLoad;
    private CancellationTokenSource? _entryRefresh;
    private FrameworkElement? _inspectionContent;
    private LocalizationController? _localization;
    private MapViewOptions _mapOptions = MapViewOptions.WorldMap;
    private Dictionary<ulong, MapMarker>? _markers;
    private IWorldViewerPanelProvider? _panelProvider;
    private bool _reloading;
    private (WorldScenePresentation Presentation, CameraNavigationState Camera, bool Bound)? _refreshedCamera;
    private bool _retiring;
    private bool _retryThumbnailDisposal;
    private Func<WorldScenePresentation, IWorldScenePresenter?>? _sceneFactory;
    private bool _sceneRequested;
    private Task<bool>? _sceneLoad;
    private (string Key, object?[] Arguments)? _sceneWarning;
    private bool _showCatalog = true;
    private IWorldDocumentSource? _source;
    private CancellationTokenSource? _sourceCancellation;
    private long _sourceChange;
    private object?[] _statusArguments = [];
    private string? _statusKey;
    private IStringCatalog _strings = SharedStrings.Create();
    private string? _catalogCaptionsKey;
    private WorldSceneCoverMode? _coverMode;
    private bool? _focusCoverOnSettle;
    private bool _applyingSceneFocus;

    /// <summary>Creates the host and its retained controls without a source.</summary>
    public WorldViewerHost()
    {
        Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml") });
        _catalog = new WorldCatalogPane(OnEntryRequested);
        _sceneInspection = new MapInspectionPanel(() => { }, () => SelectElement(null));
        // The Settings page lists the layers, so the map's bar offers only the background groups.
        Map = new MapPreviewControl { ViewOptions = _mapOptions, LayersInSettings = true };
        _mapSettings.Bind(Map);
        _sceneCover = new WorldSceneCoverPanel(_sceneHost);
        _viewPanes = new WorldViewerSplitPane(Map, _sceneCover, _placeholder,
            (Style)Resources["ExploreColumnSplitterStyle"], ActivateSplitPane);
        _viewMode = new WorldViewModeChoice(CommitViewChoice);
        BuildLayout();
        _panelCollapse = new PanelCollapseController(_panelColumn, _panelSplitter, _panelCard, _panelStrip,
            _collapsePanelButton, _expandPanelButton, WorkspaceMetrics.FoldedWidth);
        // The inspector starts open, as the owner asked of every side panel (November 25); only too narrow a window
        // collapses it (OnMinimumWidthExceeded).
        _clamp = new PanelWidthClamp(_columns, _catalogColumn, _viewerColumn, _panelColumn);
        _clamp.MinimumWidthExceeded += OnMinimumWidthExceeded;
        Map.SelectionChanged += OnMapSelectionChanged;
        _panelSelector.SelectionChanged += OnPanelSelected;
        Loaded += OnLoaded;
        AutomationProperties.SetAutomationId(this, "World.Host");
        AutomationProperties.SetAutomationId(_catalogSplitter, "World.CatalogSplitter");
        AutomationProperties.SetAutomationId(_panelSplitter, "World.PanelSplitter");
        AutomationProperties.SetAutomationId(_panelCard, "World.InspectorPanel.Content");
        AutomationProperties.SetAutomationId(_panelStrip, "World.InspectorPanel.Strip");
        AutomationProperties.SetAutomationId(_collapsePanelButton, "World.InspectorPanel.Collapse");
        AutomationProperties.SetAutomationId(_expandPanelButton, "World.InspectorPanel.Expand");
        AutomationProperties.SetAutomationId(_status, "World.Status");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_loading, "World.Loading");
        AutomationProperties.SetAutomationId(_placeholder, "World.Empty");
        AutomationProperties.SetAutomationId(_sceneHost, "World.Scene");
        AutomationProperties.SetAutomationId(Map, "World.Map");
        AutomationProperties.SetAutomationId(_panelSelector, "World.Panels");
        AutomationProperties.SetAutomationId(_settingsItem, "World.Panel.Settings");
        AutomationProperties.SetAutomationId(_inspectionItem, "World.Panel.Inspection");
        AutomationProperties.SetAutomationId(_exportItem, "World.Panel.Export");
        AutomationProperties.SetAutomationId(_panelContent, "World.Panel.Content");
        AutomationProperties.SetAutomationId(_exportPlaceholder, "World.Export.Unavailable");
        RefreshText();
        UpdateView();
    }

    /// <summary>Gets the 2D map of the open entry; its public members drive layers, selection and the view.</summary>
    public MapPreviewControl Map { get; }

    /// <summary>Gets the 3D presenter, or null before the first 3D view or without a presenter factory.</summary>
    public IWorldScenePresenter? Scene { get; private set; }

    /// <summary>Gets the catalog shown, or null before a source has loaded one.</summary>
    public WorldCatalog? Catalog => _session.Catalog;

    /// <summary>Gets the open entry, or null.</summary>
    public WorldEntry? CurrentEntry => _session.Entry;

    /// <summary>Gets the active pane; <see cref="WorldViewerMode.Map2D" /> when no entry is open.</summary>
    public WorldViewerMode Mode => _session.View == WorldCapabilities.Scene3D
        ? WorldViewerMode.Scene3D
        : WorldViewerMode.Map2D;

    /// <summary>Gets or sets whether newly opened entries prefer both views when a scene presenter is available.</summary>
    /// <remarks>False by default. Explicit 2D and 3D choices focus the current entry without changing this preference.</remarks>
    public bool PreferSplitView { get; set; }

    /// <summary>Gets whether both presentations of the current entry are visible.</summary>
    public bool IsSplitView => _session.IsSplitView;

    /// <summary>
    ///     Gets whether the last accepted view request was a solo switch, the only kind on which the host carries the
    ///     place from the view on screen to the other view.
    /// </summary>
    /// <remarks>
    ///     True after <see cref="TrySetMode" /> while split view is off, after <see cref="TrySetSceneCover" /> with
    ///     <c>split</c> false while split view is off (the selector's cover item), and after
    ///     <see cref="SelectEntryAsync" /> for the open entry when split view is off afterwards. False after
    ///     <see cref="TrySetMode" /> while split view is shown, after <see cref="TrySetSceneCover" /> with <c>split</c>
    ///     true or while split view is shown, after a pane is activated by pointer or keyboard focus in split view, after
    ///     <see cref="SelectEntryAsync" /> for the open entry when it shows split view, after
    ///     <see cref="TrySetSplitView" />, and after the selector's "2D + 3D" item, which also drops a shown scene cover
    ///     and activates the plain scene without carrying the place. It is set before
    ///     <see cref="ModeChanged" /> is raised, and also by a request that leaves the active view unchanged and so raises
    ///     no event. Refused requests, opening another entry and clearing the source leave it unchanged; it is false before
    ///     the first request. True means a solo switch, not that the camera or the map moved: for example, no place is
    ///     captured while the map has no presentation or when leaving a map at its home center with nothing selected, and
    ///     the 3D view drops a place its scene refuses.
    /// </remarks>
    public bool LastSwitchTransfersFocus { get; private set; }

    /// <summary>Gets the selected element's full identity, carried between the views, or null.</summary>
    public ulong? SelectedElementId => _session.SelectedElementId;

    /// <summary>Gets the map presentation of the open entry, or null before it loads.</summary>
    public WorldMapPresentation? MapPresentation { get; private set; }

    /// <summary>Gets the scene presentation of the open entry, or null before the 3D view loads it.</summary>
    public WorldScenePresentation? ScenePresentation { get; private set; }

    /// <summary>
    ///     Gets or sets the map options for documents without their own; default <see cref="MapViewOptions.WorldMap" />.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public MapViewOptions MapOptions
    {
        get => _mapOptions;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _mapOptions = value;
            if (MapPresentation is null || MapPresentation.ViewOptions is null)
            {
                Map.ViewOptions = value;
            }
        }
    }

    /// <summary>
    ///     The application's catalog key for the list's own words, such as AMT's levels: the key is the title, and
    ///     <c>.Search</c>, <c>.SearchPlaceholder</c>, <c>.Count</c> and <c>.Matches</c> after it the search name, its
    ///     placeholder and the two counts. Null, the default, keeps the shared words for worlds.
    /// </summary>
    public string? CatalogCaptionsKey
    {
        get => _catalogCaptionsKey;
        set
        {
            _catalogCaptionsKey = value;
            _catalog.SetCaptions(value);
        }
    }

    /// <summary>Gets or sets whether the catalog column is shown; true by default.</summary>
    public bool ShowCatalogPane
    {
        get => _showCatalog;
        set
        {
            if (_showCatalog == value)
            {
                return;
            }

            _showCatalog = value;
            _catalogCard.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            _catalogSplitter.Visibility = _catalogCard.Visibility;
            _catalogColumn.MinWidth = value ? CatalogMinimumWidth : 0;
            _catalogColumn.Width = new GridLength(value ? CatalogWidth : 0);
            _catalogGap.Width = new GridLength(value ? 1 : 0);
        }
    }

    /// <summary>Gets or sets whether the Settings, Inspection and Export panel shows its collapsed strip.</summary>
    /// <remarks>The panel starts open. Hosts can set this at construction and leave later changes to the user.</remarks>
    public bool IsInspectorPanelCollapsed
    {
        get => _panelCollapse.IsCollapsed;
        set => _panelCollapse.SetCollapsed(value);
    }

    /// <summary>Retires loads, the map, the panels and the 3D presenter; waits for native retirement.</summary>
    /// <returns>The same retirement for repeated calls, including any cleanup failure.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null && (!_disposal.IsFaulted || !_retryThumbnailDisposal))
        {
            return new ValueTask(_disposal);
        }

        _disposed = true;
        _sceneCover.SetCover(null);
        _sceneCover.SetCoverVisible(false);
        EntryChanged = null;
        ModeChanged = null;
        CoverModeChanged = null;
        SelectionChanged = null;
        _disposal = DisposeCoreAsync();
        return new ValueTask(_disposal);
    }

    /// <summary>Raised after another entry was opened or the entry was closed.</summary>
    public event EventHandler<WorldEntryChangedEventArgs>? EntryChanged;

    /// <summary>Raised after the view changed between 2D and 3D.</summary>
    public event EventHandler? ModeChanged;

    /// <summary>Raised once a change to the registered cover has settled and its pending camera focus is resolved.</summary>
    public event EventHandler? CoverModeChanged;

    /// <summary>Gets whether the scene pane is showing the registered cover choice.</summary>
    public bool IsSceneCoverShown => _session.IsCoverShown;

    /// <summary>Registers a named choice for the scene cover, or returns to the ordinary overlay behavior.</summary>
    /// <param name="mode">The mode to offer, or null to remove it.</param>
    public void SetSceneCoverMode(WorldSceneCoverMode? mode)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _coverMode = mode;
        _viewMode.SetStrings(_strings, mode);
        if (!OffersCover(_session.Entry))
        {
            _session.TrySetCover(false);
            _focusCoverOnSettle = null;
        }

        UpdateView();
        SettleCoverChange();
    }

    private bool OffersCover(WorldEntry? entry) =>
        entry is { HasScene3D: true } && _coverMode?.IsOfferedFor(entry) == true;

    /// <summary>Raised after the selection changed in either view, with the element identity shared by both.</summary>
    public event EventHandler<WorldViewerSelectionEventArgs>? SelectionChanged;

    /// <summary>Loads a source's catalog, shows it and opens its first entry that offers a view.</summary>
    /// <param name="source">The adapter; the host keeps it until another source is set or the host is cleared.</param>
    /// <param name="cancellationToken">Cancels the load; the source stays set.</param>
    /// <returns>True when the catalog is shown and its first viewable entry, if any, opened.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ObjectDisposedException">The host was disposed.</exception>
    public Task<bool> SetSourceAsync(IWorldDocumentSource source, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(source);
        var revision = ++_sourceChange;
        RetireSource();
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _sourceCancellation = cancellation;
        UpdateView();
        SettleCoverChange();
        return Track(AdoptSourceAsync(source, revision, cancellation.Token));
    }

    /// <summary>Forgets the source, its catalog and the open entry.</summary>
    public void ClearSource()
    {
        if (_disposed)
        {
            return;
        }

        ++_sourceChange;
        RetireSource();
        _source = null;
        UpdateView();
        SettleCoverChange();
    }

    /// <summary>Cancels presentation and awaits retired catalog artwork before the caller releases its borrowed source.</summary>
    /// <returns>Completion after workers and native thumbnail resources retire; a failed release can be retried.</returns>
    public async Task ClearSourceAsync()
    {
        ClearSource();
        var pending = _operations.ToArray();
        await _catalog.RetireThumbnailsAsync();
        await Task.WhenAll(pending);
    }

    /// <summary>Sets optional artwork support for subsequently loaded catalogs; null preserves the original lazy tree.</summary>
    /// <param name="factory">
    ///     Called on the UI thread only after prior artwork retirement and current-source/catalog validation.
    ///     A returned provider is exclusively owned by the host. Its borrowed source remains application-owned and
    ///     must survive successful ClearSourceAsync or host disposal. The factory itself must not read source data.
    /// </param>
    public void SetCatalogThumbnailProviderFactory(Func<IWorldDocumentSource, IWorldCatalogThumbnailProvider?>? factory)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _catalogThumbnailFactory = factory;
    }

    /// <summary>Sets how the 3D view is created for a scene; null leaves the host 2D only.</summary>
    /// <param name="factory">
    ///     Returns the presenter for a scene, or null when the scene cannot be shown. The host takes ownership of every
    ///     presenter returned and disposes it when the factory returns another or the host is disposed; returning the
    ///     current <see cref="Scene" /> keeps it, for example <c>p =&gt; host.Scene ?? new MyPresenter()</c>.
    /// </param>
    public void SetScenePresenterFactory(Func<WorldScenePresentation, IWorldScenePresenter?>? factory)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sceneFactory = factory;
    }

    /// <summary>Shows a borrowed application element over the current entry's 3D scene without rebinding its presenter.</summary>
    /// <param name="cover">An unparented element, the already attached cover, or null to detach it.</param>
    /// <remarks>
    ///     Call on the owning UI thread. The cover is clipped to the scene rectangle and cannot enlarge it; its own
    ///     alignment, visibility, hit testing, focus and resources remain application-owned. This method neither moves
    ///     focus nor pauses native rendering. Native captures and exports still contain the underlying scene, not this
    ///     XAML cover. The cover is hidden in 2D or while the host is inactive, retained across same-entry view and panel
    ///     changes, and detached on entry/source retirement or disposal. Reinstall entry-specific content from
    ///     <see cref="EntryChanged" />. Replacement and detachment never dispose the borrowed element.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The caller is not on the owning UI thread.</exception>
    /// <exception cref="ObjectDisposedException">The host was disposed.</exception>
    /// <exception cref="ArgumentException">The element already has a parent, is the host, or contains the host.</exception>
    public void SetSceneCover(FrameworkElement? cover)
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Scene covers must be changed on the owning UI thread.");
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(cover, _sceneCover.Cover))
        {
            return;
        }

        if (cover is not null)
        {
            if (GetElementParent(cover) is not null)
            {
                throw new ArgumentException("A scene cover must not already have a parent.", nameof(cover));
            }

            for (DependencyObject? ancestor = this;
                 ancestor is not null;
                 ancestor = GetElementParent(ancestor))
            {
                if (ReferenceEquals(cover, ancestor))
                {
                    throw new ArgumentException("A scene cover cannot contain its host.", nameof(cover));
                }
            }
        }

        _sceneCover.SetCover(cover);
        UpdateSceneCover();
    }

    /// <summary>Gets the logical parent, falling back to the visual parent.</summary>
    /// <param name="element">The element whose parent is required.</param>
    /// <returns>The parent, or null at the root.</returns>
    private static DependencyObject? GetElementParent(DependencyObject element)
    {
        return element is FrameworkElement { Parent: { } parent }
            ? parent
            : VisualTreeHelper.GetParent(element);
    }

    /// <summary>Updates only the cover's wrapper, preserving the presenter's input and presentation activity.</summary>
    private void UpdateSceneCover()
    {
        _sceneCover.SetCoverVisible(_active && _session.Entry is not null &&
                                    (IsSplitView || _session.View == WorldCapabilities.Scene3D) &&
                                    (_coverMode is null || IsSceneCoverShown));
    }

    /// <summary>Sets the consumer's side-panel content provider, or null for the host's own content only.</summary>
    /// <param name="provider">The provider.</param>
    public void SetPanelProvider(IWorldViewerPanelProvider? provider)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(provider, _panelProvider))
        {
            return;
        }

        _panelProvider = provider;
        _panels.Clear();
        _inspectionContent = null;
        UpdatePanels();
    }

    /// <summary>Opens a catalog entry, loading its map and any visible scene without reloading an already open entry.</summary>
    /// <param name="entryId">The identity of an entry of the current catalog.</param>
    /// <param name="mode">The active pane; preferred split remains enabled when both views are available.</param>
    /// <param name="cancellationToken">Cancels the load, as opening another entry does.</param>
    /// <returns>
    ///     True when the entry's view is shown; false for an unknown entry, an entry that offers no view, a failed load
    ///     (the status line says why) or a canceled one.
    /// </returns>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ObjectDisposedException">The host was disposed.</exception>
    public Task<bool> SelectEntryAsync(string entryId, WorldViewerMode? mode = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(entryId);
        cancellationToken.ThrowIfCancellationRequested();
        if (_session.Catalog is not { } catalog || !catalog.TryGetEntry(entryId, out var entry))
        {
            return Task.FromResult(false);
        }

        if (entry.Capabilities == WorldCapabilities.None)
        {
            var (key, arguments) = WorldCatalogFilter.GetNoViewsMessage(entry);
            SetStatus(key, arguments);
            _catalog.SelectEntry(_session.Entry?.Id);
            return Task.FromResult(false);
        }

        if (ReferenceEquals(entry, _session.Entry))
        {
            _session.TrySetSplitView(PreferSplitView && _sceneFactory is not null);
            var activeView = WorldViewerSession.ResolveView(entry, mode is { } selected ? ToView(selected) : _session.View);
            if (!IsSplitView && activeView == WorldCapabilities.Map2D)
            {
                _session.TrySetCover(false);
                _focusCoverOnSettle = null;
            }

            ActivateView(activeView, transferFocus: !IsSplitView);
            return Track(SelectCurrentEntryAsync(_session.Request, cancellationToken));
        }

        return StartEntryAsync(entry, mode is { } view ? ToView(view) : null, cancellationToken);
    }

    /// <summary>Reloads presentations of the open entry using the current adapter settings.</summary>
    /// <param name="cancellationToken">Cancels preparation before the refreshed presentation is installed.</param>
    /// <returns>False if no current entry can be refreshed, preparation was canceled, or a load or bind failed.</returns>
    /// <remarks>
    ///     Call on the owning UI thread after updating the source's settings snapshot. The catalog, active pane and
    ///     split state stay open. Map and scene cameras carry over when their coordinate frames agree. A newer refresh
    ///     or entry selection supersedes an earlier load. A failed source load leaves the current view available.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The host was disposed.</exception>
    public Task<bool> RefreshCurrentEntryAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (cancellationToken.IsCancellationRequested || _source is not { } source ||
            _sourceCancellation is not { } sourceLifetime || _session.Entry is not { } entry ||
            !_session.IsCurrent(_session.Request, source.CurrentGeneration))
        {
            return Task.FromResult(false);
        }

        CancelEntryRefresh();
        var refresh = CancellationTokenSource.CreateLinkedTokenSource(sourceLifetime.Token);
        _entryRefresh = refresh;
        return Track(RefreshEntryAsync(source, entry, _session.Request, refresh, cancellationToken));
    }

    private async Task<bool> RefreshEntryAsync(IWorldDocumentSource source, WorldEntry entry, long request,
        CancellationTokenSource refresh, CancellationToken callerToken)
    {
        var token = refresh.Token;
        var installed = false;
        using var callerRegistration = callerToken.Register(refresh.Cancel);
        try
        {
            if (_entryLoad is { IsCompleted: false } opening)
            {
                await opening.WaitAsync(token);
            }

            if (!IsCurrentRefresh(source, request, refresh))
            {
                return false;
            }

            // Borrow the retained source until both required presentations are validated. Failed preparation keeps
            // the map and camera usable, and the user can keep navigating while an adapter reads the new settings.
            WorldMapPresentation? map = null;
            if (entry.HasMap2D)
            {
                map = await Task.Run(() => source.LoadMapAsync(entry, token).AsTask(), token);
                if (!IsCurrentRefresh(source, request, refresh))
                {
                    return false;
                }

                if (map is null)
                {
                    SetViewStatus(WorldCapabilities.Map2D, "World.NoMap", WorldCatalogFilter.GetEntryName(entry));
                    return false;
                }

                RequirePresentationEntry(entry, map.Entry, "map");
            }

            WorldScenePresentation? scene = null;
            if (entry.HasScene3D && (IsSplitView || Mode == WorldViewerMode.Scene3D || ScenePresentation is not null))
            {
                scene = await Task.Run(() => source.LoadSceneAsync(entry, token).AsTask(), token);
                if (!IsCurrentRefresh(source, request, refresh))
                {
                    return false;
                }

                if (scene is null)
                {
                    SetViewStatus(WorldCapabilities.Scene3D, "World.NoScene", WorldCatalogFilter.GetEntryName(entry));
                    return false;
                }

                RequirePresentationEntry(entry, scene.Entry, "scene");
            }

            callerRegistration.Dispose();
            if (callerToken.IsCancellationRequested || !IsCurrentRefresh(source, request, refresh))
            {
                return false;
            }

            var camera = CaptureRefreshCamera(scene);
            request = _session.BeginRefresh();
            _entryRefresh = null;
            InstallRefreshedEntry(entry, map, refresh);
            installed = true;
            return scene is null
                ? MapPresentation is not null
                : await EnsureSceneAsync(request, token, scene, camera);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || _disposed || request != _session.Request)
        {
            return false;
        }
        catch (Exception failure)
        {
            if (!_disposed && _session.IsCurrent(request, source.CurrentGeneration) &&
                (installed || ReferenceEquals(_entryRefresh, refresh)))
            {
                SetViewStatus(_session.View, "World.LoadFailed", WorldCatalogFilter.GetEntryName(entry), failure.Message);
            }

            return false;
        }
        finally
        {
            if (!installed && !ReferenceEquals(refresh, _entryCancellation))
            {
                if (ReferenceEquals(_entryRefresh, refresh))
                {
                    _entryRefresh = null;
                }

                callerRegistration.Dispose();
                refresh.Dispose();
            }
        }
    }

    private bool IsCurrentRefresh(IWorldDocumentSource source, long request, CancellationTokenSource refresh) =>
        !_disposed && ReferenceEquals(_source, source) && ReferenceEquals(_entryRefresh, refresh) &&
        !refresh.IsCancellationRequested && _session.IsCurrent(request, source.CurrentGeneration);

    private void CancelEntryRefresh()
    {
        var pending = _entryRefresh;
        _entryRefresh = null;
        pending?.Cancel();
    }

    private void InstallRefreshedEntry(WorldEntry entry, WorldMapPresentation? map, CancellationTokenSource refresh)
    {
        _retiring = true;
        try
        {
            Retire(ref _entryCancellation);
            _entryCancellation = refresh;
            _entryLoad = null;
            _sceneLoad = null;
            _sceneRequested = false;
            _refreshedCamera = null;
            ScenePresentation = null;
            _sceneWarning = null;
            _viewStatuses.Clear();
            _inspectionContent = null;
            _sceneInspection.Present(null, null, null, false, _strings, CancellationToken.None);
            if (map is not null)
            {
                InstallMap(entry, map, refresh.Token, refreshView: true);
            }
        }
        finally
        {
            _retiring = false;
        }

        SetLoading(false);
        UpdateView();
    }

    private CameraNavigationState? CaptureRefreshCamera(WorldScenePresentation? next)
    {
        if (next is null || ScenePresentation is not { } previous ||
            !previous.Document.Coordinates.HasSameFrame(next.Document.Coordinates) ||
            previous.Document.WorldUp != next.Document.WorldUp || !previous.Document.Units.Equals(next.Document.Units))
        {
            return null;
        }

        if (_refreshedCamera is { } pending && ReferenceEquals(pending.Presentation, previous))
        {
            return pending.Camera;
        }

        return Scene is { } presenter && ReferenceEquals(presenter.Presentation, previous)
            ? presenter.CaptureCamera()
            : null;
    }

    /// <summary>Waits for the retained entry rather than resetting a live map, camera or in-flight load.</summary>
    private async Task<bool> SelectCurrentEntryAsync(long request, CancellationToken callerToken)
    {
        try
        {
            if (_entryLoad is { IsCompleted: false } pending)
            {
                await pending.WaitAsync(callerToken);
            }

            if (!IsEntryCurrent(request, callerToken) || _entryCancellation is not { } lifetime)
            {
                return false;
            }

            if (IsSplitView || _session.View == WorldCapabilities.Scene3D)
            {
                var shown = await EnsureSceneAsync(request, lifetime.Token).WaitAsync(callerToken);
                return IsEntryCurrent(request, callerToken) && (shown || (IsSplitView && MapPresentation is not null));
            }

            return MapPresentation is not null;
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Shows only the requested pane, carrying the place between solo views while preserving split-view cameras.</summary>
    /// <param name="mode">The view to show.</param>
    /// <returns>False when no entry is open or it does not offer the view; true when the switch began.</returns>
    /// <remarks>The scene loads on the first switch to 3D; <see cref="Scene" /> reports when it is ready.</remarks>
    public bool TrySetMode(WorldViewerMode mode)
    {
        if (_disposed || !_session.CanShow(ToView(mode)))
        {
            return false;
        }

        var transferFocus = !IsSplitView;
        if (IsSceneCoverShown)
        {
            _focusCoverOnSettle = mode == WorldViewerMode.Scene3D ? false : null;
            _session.TrySetCover(false);
        }

        _session.TrySetSplitView(false);
        return ActivateView(ToView(mode), transferFocus);
    }

    /// <summary>Chooses the offered scene cover, optionally beside the map, subject to its choice-time veto.</summary>
    /// <param name="split">Whether to show both the map and the covered scene.</param>
    /// <returns>False when the choice is unavailable or vetoed. The current view and focus are then preserved.</returns>
    public bool TrySetSceneCover(bool split)
    {
        if (_disposed || _session.Entry is not { } entry || _coverMode is not { } mode || !OffersCover(entry) ||
            (split && (!mode.OffersSplit || !entry.HasMap2D || _sceneFactory is null)) ||
            mode.CanChoose?.Invoke(entry) == false)
        {
            return false;
        }

        var transferFocus = !split && !IsSplitView;
        _session.TrySetSplitView(split);
        _session.TrySetCover(true);
        _focusCoverOnSettle = true;
        return ActivateView(WorldCapabilities.Scene3D, transferFocus);
    }

    /// <summary>Shows both presentations without changing the active pane, selection or existing cameras.</summary>
    /// <returns>False without an entry offering both views and a scene presenter factory.</returns>
    public bool TrySetSplitView() => SetSplitView(choosePlainScene: false);

    private bool SetSplitView(bool choosePlainScene)
    {
        if (_disposed || _sceneFactory is null || !_session.TrySetSplitView(true))
        {
            return false;
        }

        LastSwitchTransfersFocus = false;
        if (choosePlainScene && IsSceneCoverShown)
        {
            _session.TrySetCover(false);
            _focusCoverOnSettle = false;
            ActivateView(WorldCapabilities.Scene3D, transferFocus: false);
        }
        else
        {
            UpdateView();
        }

        if (_entryCancellation is { } cancellation)
        {
            _ = EnsureSceneAsync(_session.Request, cancellation.Token);
        }

        return true;
    }

    /// <summary>Changes the active pane, transferring focus only for an intentional solo-view switch.</summary>
    private bool ActivateView(WorldCapabilities view, bool transferFocus)
    {
        if (_disposed || _session.Entry is not { } entry || !_session.CanShow(view))
        {
            return false;
        }

        // Set after the guard and before the unchanged-view return, so a request that changes nothing still sets it.
        LastSwitchTransfersFocus = transferFocus;
        if (view == _session.View)
        {
            UpdateView();
            SettleActivatedCover();
            return true;
        }

        // Capture from the view still on screen, before either view changes (World tab parity).
        var focus = transferFocus ? CaptureFocus(entry, view) : null;
        _session.TrySwitch(view, focus);
        UpdateView();
        ModeChanged?.Invoke(this, EventArgs.Empty);
        if (view != _session.View || !ReferenceEquals(entry, _session.Entry))
        {
            return true;
        }

        if (view == WorldCapabilities.Scene3D && !_sceneRequested && _entryCancellation is { } cancellation)
        {
            // The newly captured map focus belongs to this attempt, even if the previous load failed.
            _ = EnsureSceneAsync(_session.Request, cancellation.Token);
            SettleCoverChange();
            return true;
        }

        SettleActivatedCover();
        if (view == WorldCapabilities.Map2D)
        {
            ApplyMapFocus();
            ApplyMapSelection();
        }
        else
        {
            ApplySceneFocus();
        }

        return true;
    }

    /// <summary>Pointer and keyboard activity select settings for a visible pane without moving either view.</summary>
    private void ActivateSplitPane(WorldViewerMode mode)
    {
        if (IsSplitView)
        {
            ActivateView(ToView(mode), transferFocus: false);
        }
    }

    /// <summary>Selects an element in the view shown, or clears the selection.</summary>
    /// <param name="elementId">The element's full identity, or null.</param>
    /// <returns>
    ///     True when the view shown accepted it, or when the 3D view is still preparing and will select it once ready;
    ///     false when no entry is open or the view does not know the element.
    /// </returns>
    public bool SelectElement(ulong? elementId)
    {
        if (_disposed || _session.Entry is null)
        {
            return false;
        }

        if (_session.View == WorldCapabilities.Map2D)
        {
            if (elementId is not { } id)
            {
                return Map.Select(null);
            }

            return MapPresentation?.ResolveElements() is { } elements && elements.TryGetTarget(id, out var target) &&
                   Map.Select(target);
        }

        if (Scene is not { IsReady: true } scene)
        {
            _session.Select(elementId);
            return true;
        }

        if (!scene.SelectElement(elementId))
        {
            return false;
        }

        _session.Select(elementId);
        PublishSceneSelection(elementId is null ? MapSelectionOrigin.Clear : MapSelectionOrigin.Programmatic);
        return true;
    }

    /// <summary>Selects an element and frames it in the view shown.</summary>
    /// <param name="elementId">The element's full identity.</param>
    /// <returns>False when the element cannot be selected or framed in the view shown.</returns>
    /// <remarks>
    ///     The map frames a materialized marker as the World tab frames a reference; markers that only an
    ///     <see cref="IMapMarkerSource" /> knows are selected but not framed until marker sources gain a lookup.
    /// </remarks>
    public bool NavigateToElement(ulong elementId)
    {
        if (!SelectElement(elementId))
        {
            return false;
        }

        if (_session.View == WorldCapabilities.Scene3D)
        {
            return Scene?.NavigateToElement(elementId) ?? false;
        }

        if (MapPresentation is not { } presentation)
        {
            return false;
        }

        _markers ??= IndexMarkers(presentation.Document);
        return _markers.TryGetValue(elementId, out var marker) &&
               Map.FrameArea(WorldFocusTransfer.FrameElement(presentation.Document, marker));
    }

    /// <summary>Starts or stops presenting while the host's pane is shown or hidden, keeping everything loaded.</summary>
    /// <param name="active">Whether the pane is shown.</param>
    public void SetPresentationActive(bool active)
    {
        if (_disposed || _active == active)
        {
            return;
        }

        _active = active;
        UpdateView();
    }

    /// <summary>Builds the three columns, the viewer area and the side panel.</summary>
    private void BuildLayout()
    {
        _columns.ColumnDefinitions.Add(_catalogColumn);
        _columns.ColumnDefinitions.Add(_catalogGap);
        _columns.ColumnDefinitions.Add(_viewerColumn);
        _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
        _columns.ColumnDefinitions.Add(_panelColumn);
        // The shared column splitter style supplies the rule, keyboard resizing and a localized default name.
        var splitterStyle = (Style)Resources["ExploreColumnSplitterStyle"];
        _catalogSplitter.Style = splitterStyle;
        _panelSplitter.Style = (Style)Resources["ExploreInspectorSplitterStyle"];
        _catalogCard.Style = (Style)Resources["ExplorePaneStyle"];
        _catalogCard.Padding = new Thickness(0);
        _catalogCard.Child = _catalog;
        Grid.SetColumn(_catalogSplitter, 1);
        var toolbar = _bar;
        toolbar.Style = (Style)Resources["WorkspaceBarStyle"];
        toolbar.Padding = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0);
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_loading, 1);
        Grid.SetColumn(_status, 2);
        toolbar.Children.Add(_viewMode.Control);
        toolbar.Children.Add(_loading);
        toolbar.Children.Add(_status);
        var views = _viewPanes.View;
        var viewer = new Grid();
        viewer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        viewer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(views, 1);
        viewer.Children.Add(toolbar);
        viewer.Children.Add(views);
        Grid.SetColumn(viewer, 2);
        AutomationProperties.SetAutomationId(viewer, "World.Viewer");
        Grid.SetColumn(_panelSplitter, 3);
        var choiceStyle = (Style)Resources["WorkspacePanelTabStyle"];
        _panelSelector.Style = (Style)Resources["WorkspacePanelTabsStyle"];
        _settingsItem.Style = choiceStyle;
        _inspectionItem.Style = choiceStyle;
        _exportItem.Style = choiceStyle;
        _panelSelector.Items.Add(_settingsItem);
        _panelSelector.Items.Add(_inspectionItem);
        _panelSelector.Items.Add(_exportItem);
        _panelSelector.SelectedItem = _settingsItem;
        var settings = new StackPanel { Spacing = 12 };
        settings.Children.Add(_defaultSettings);
        settings.Children.Add(_consumerSettings);
        _settingsPresenter.Content = settings;
        _settingsPresenter.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _settingsPresenter.Padding = _exportPresenter.Padding = new Thickness(WorkspaceMetrics.Inset);
        _exportPresenter.Content = _exportHost;
        _exportPresenter.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _panelContent.Content = _settingsPresenter;
        var panel = new Grid();
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_panelContent, 1);
        var panelCommands = new Grid { Style = (Style)Resources["WorkspaceBarStyle"] };
        foreach (var fold in new[] { _collapsePanelButton, _expandPanelButton })
        {
            fold.Style = (Style)Resources["WorkspaceFoldButtonStyle"];
            fold.MinWidth = 0;
        }
        (_collapsePanelButton.Width, _collapsePanelButton.Height) = (WorkspaceMetrics.FoldedWidth, double.NaN);
        _collapsePanelButton.VerticalAlignment = VerticalAlignment.Stretch;
        _expandPanelButton.Height = WorkspaceMetrics.BarHeight;
        panelCommands.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panelCommands.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_collapsePanelButton, 1);
        panelCommands.Children.Add(_panelSelector);
        panelCommands.Children.Add(_collapsePanelButton);
        panel.Children.Add(panelCommands);
        panel.Children.Add(_panelContent);
        _panelCard.Style = (Style)Resources["ExplorePaneStyle"];
        _panelCard.Padding = new Thickness(0);
        _panelCard.Child = panel;
        _panelStrip.Style = (Style)Resources["ExplorePaneStyle"];
        _panelStrip.Padding = new Thickness(0);
        _panelStrip.Child = _expandPanelButton;
        var inspector = new Grid();
        inspector.Children.Add(_panelCard);
        inspector.Children.Add(_panelStrip);
        AutomationProperties.SetAutomationId(inspector, "World.InspectorPanel");
        Grid.SetColumn(inspector, 4);
        _columns.Children.Add(_catalogCard);
        _columns.Children.Add(_catalogSplitter);
        _columns.Children.Add(viewer);
        _columns.Children.Add(_panelSplitter);
        _columns.Children.Add(inspector);
        Content = _columns;
    }

    /// <summary>Creates a stretching content slot.</summary>
    /// <returns>The slot.</returns>
    private static ContentControl Slot()
    {
        return new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            IsTabStop = false
        };
    }

    /// <summary>Retains the old borrowed source until its artwork retires, then adopts only the latest requested source.</summary>
    private async Task<bool> AdoptSourceAsync(IWorldDocumentSource source, long revision, CancellationToken token)
    {
        await _catalog.RetireThumbnailsAsync();
        if (_disposed || revision != _sourceChange || token.IsCancellationRequested)
        {
            return false;
        }

        _source = source;
        return await LoadSourceAsync(source, token);
    }

    /// <summary>Loads and shows a source's catalog, then opens its first viewable entry.</summary>
    /// <param name="source">The source.</param>
    /// <param name="token">The source lifetime.</param>
    /// <returns>Whether the catalog is shown and its first viewable entry opened.</returns>
    private async Task<bool> LoadSourceAsync(IWorldDocumentSource source, CancellationToken token)
    {
        var request = _session.Reset(null);
        SettleCoverChange();
        SetStatus("World.Catalog.Loading");
        SetLoading(true);
        try
        {
            await _catalog.RetireThumbnailsAsync();
            if (!IsSourceCurrent(source, request, token))
            {
                return false;
            }

            for (var attempt = 0; attempt < 2; attempt++)
            {
                var catalog = await Task.Run(() => source.LoadCatalogAsync(token).AsTask(), token);
                if (!IsSourceCurrent(source, request, token))
                {
                    return false;
                }

                if (catalog.SourceGeneration != source.CurrentGeneration)
                {
                    continue;
                }

                request = _session.Reset(catalog);
                _catalog.SetCatalog(catalog);
                if (_catalogThumbnailFactory?.Invoke(source) is { } thumbnails)
                {
                    _catalog.SetThumbnailProvider(thumbnails, catalog, token);
                }

                SetLoading(false);
                SetStatus(null);
                UpdateView();
                return catalog.Entries.FirstOrDefault(static entry => entry.Capabilities != WorldCapabilities.None)
                    is not { } first || await StartEntryAsync(first, null, token);
            }

            if (IsSourceCurrent(source, request, token))
            {
                SetStatus("World.SourceChanged");
            }

            return false;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested ||
                                                 !IsSourceCurrent(source, request, CancellationToken.None))
        {
            return false;
        }
        catch (Exception failure) when (!_disposed)
        {
            if (!IsSourceCurrent(source, request, CancellationToken.None))
            {
                return false;
            }

            SetStatus("World.SourceFailed", failure.Message);
            return false;
        }
        finally
        {
            if (IsSourceCurrent(source, request, CancellationToken.None) && _session.Entry is null)
            {
                SetLoading(false);
            }
        }
    }

    /// <summary>Retains the entry's whole opening operation for same-entry navigation during loading.</summary>
    private Task<bool> StartEntryAsync(WorldEntry entry, WorldCapabilities? requested, CancellationToken token)
    {
        _entryLoad = Track(OpenEntryAsync(entry, requested, token));
        return _entryLoad;
    }

    /// <summary>Opens an entry: retires the previous one, loads the map, and loads a visible scene.</summary>
    /// <param name="entry">An entry of the current catalog that offers a view.</param>
    /// <param name="requested">The requested view, or null.</param>
    /// <param name="callerToken">The caller's cancellation.</param>
    /// <returns>Whether the entry's view is shown.</returns>
    private async Task<bool> OpenEntryAsync(WorldEntry entry, WorldCapabilities? requested,
        CancellationToken callerToken)
    {
        if (_disposed || _source is not { } source || _sourceCancellation is not { } sourceCancellation)
        {
            return false;
        }

        var previous = _session.Entry;
        RetireEntry();
        var request = _session.BeginEntry(entry, requested, OffersCover(entry));
        _session.TrySetSplitView(PreferSplitView && _sceneFactory is not null);
        SetStatus(null);
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(sourceCancellation.Token, callerToken);
        _entryCancellation = cancellation;
        var token = cancellation.Token;
        _catalog.SelectEntry(entry.Id);
        _panels.Clear();
        _inspectionContent = null;
        UpdateView();
        EntryChanged?.Invoke(this, new WorldEntryChangedEventArgs(entry, previous, Mode));
        SettleCoverChange();
        var name = WorldCatalogFilter.GetEntryName(entry);
        try
        {
            if (entry.HasMap2D)
            {
                SetViewStatus(WorldCapabilities.Map2D, "World.Loading", name);
                SetLoading(true);
                var presentation = await Task.Run(() => source.LoadMapAsync(entry, token).AsTask(), token);
                if (!IsEntryCurrent(request, token))
                {
                    return false;
                }

                if (presentation is null)
                {
                    SetViewStatus(WorldCapabilities.Map2D, "World.NoMap", name);
                }
                else
                {
                    InstallMap(entry, presentation, token);
                    SetViewStatus(WorldCapabilities.Map2D, null);
                }
            }

            if (IsSplitView || _session.View == WorldCapabilities.Scene3D)
            {
                var shown = await EnsureSceneAsync(request, token);
                return IsEntryCurrent(request, token) && (shown || (IsSplitView && MapPresentation is not null));
            }

            SetLoading(false);
            return MapPresentation is not null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || !IsEntryCurrent(request, token))
        {
            return false;
        }
        catch (Exception failure) when (!_disposed)
        {
            if (!IsEntryCurrent(request, CancellationToken.None))
            {
                return false;
            }

            SetLoading(false);
            SetViewStatus(WorldCapabilities.Map2D, "World.LoadFailed", name, failure.Message);
            if (IsSplitView)
            {
                return await EnsureSceneAsync(request, token);
            }

            if (_session.View == WorldCapabilities.Scene3D && !_sceneRequested)
            {
                // Direct 3D opening also depends on this map load; keep its failure visible in the requested view.
                SetViewStatus(WorldCapabilities.Scene3D, "World.LoadFailed", name, failure.Message);
            }

            return false;
        }
        finally
        {
            if (!_disposed && !_retiring && _session.Request == request && _session.HasPendingCoverChange &&
                MapPresentation is null && !_sceneRequested)
            {
                DropPendingFocus(_session.View);
            }
        }
    }

    /// <summary>Shares one scene preparation between entry opening and view changes in the same lifetime.</summary>
    private Task<bool> EnsureSceneAsync(long request, CancellationToken token,
        WorldScenePresentation? refreshedScene = null, CameraNavigationState? refreshedCamera = null)
    {
        if (!IsEntryCurrent(request, token))
        {
            if (!_disposed && !_retiring && request == _session.Request && token.IsCancellationRequested &&
                _session.HasPendingCoverChange)
            {
                DropPendingFocus(WorldCapabilities.Scene3D);
            }

            return Task.FromResult(false);
        }

        if (_sceneLoad is { IsCompleted: false } pending)
        {
            return pending;
        }

        if (_sceneRequested)
        {
            return Task.FromResult(Scene is { IsReady: true });
        }

        _sceneLoad = Track(LoadSceneAsync(request, token, refreshedScene, refreshedCamera));
        return _sceneLoad;
    }

    /// <summary>Installs an entry's map presentation in the map control.</summary>
    /// <param name="entry">The open entry.</param>
    /// <param name="presentation">The loaded map.</param>
    /// <param name="token">The entry lifetime, which also retires the map document.</param>
    /// <param name="refreshView">Whether to keep the viewport when the old and new maps share a frame.</param>
    /// <exception cref="InvalidDataException">The source returned the map of another entry.</exception>
    private void InstallMap(WorldEntry entry, WorldMapPresentation presentation, CancellationToken token,
        bool refreshView = false)
    {
        RequirePresentationEntry(entry, presentation.Entry, "map");
        var previous = MapPresentation?.Document;
        var preserve = refreshView && previous is not null &&
            previous.Coordinates.HasSameFrame(presentation.Document.Coordinates);
        var view = preserve ? Map.ViewState : null;

        MapPresentation = presentation;
        _markers = null;
        Map.ViewOptions = presentation.ViewOptions ?? _mapOptions;
        Map.SetDocument(presentation.Document, presentation.ResolveInspection(), presentation.Describe, preserve, token);
        Map.SetHoverDescriber(presentation.DescribeHover);
        if (view is not null)
        {
            if (!ReferenceEquals(previous!.Domain, presentation.Document.Domain))
            {
                Map.TrySetView(view.Center, view.Scale);
            }
        }
        else if (entry.DefaultFrame is { } frame)
        {
            Map.FrameArea(frame);
        }

        ApplyMapFocus();
        ApplyMapSelection();
    }

    private static void RequirePresentationEntry(WorldEntry entry, WorldEntry presented, string view)
    {
        if (!string.Equals(presented.Id, entry.Id, StringComparison.Ordinal) ||
            presented.SourceGeneration != entry.SourceGeneration)
        {
            throw new InvalidDataException($"The world source returned the {view} of another entry.");
        }
    }

    /// <summary>Loads the open entry's scene once and shows it through the presenter the factory supplies.</summary>
    /// <param name="request">The entry request.</param>
    /// <param name="token">The entry lifetime.</param>
    /// <param name="refreshedScene">The already loaded scene of a refresh, if any.</param>
    /// <param name="refreshedCamera">The camera captured for a compatible refreshed scene.</param>
    /// <returns>Whether the scene is shown.</returns>
    private async Task<bool> LoadSceneAsync(long request, CancellationToken token,
        WorldScenePresentation? refreshedScene, CameraNavigationState? refreshedCamera)
    {
        if (_session.Entry is not { } entry || _source is not { } source || _sceneRequested)
        {
            return false;
        }

        _sceneRequested = true;
        // A presenter from a refused bind may still publish while the replacement document is loading.
        ScenePresentation = null;
        var prepared = false;
        var name = WorldCatalogFilter.GetEntryName(entry);
        try
        {
            SetViewStatus(WorldCapabilities.Scene3D, "World.SceneLoading", name);
            SetLoading(true);
            var presentation = refreshedScene ?? await Task.Run(() => source.LoadSceneAsync(entry, token).AsTask(), token);
            if (!IsEntryCurrent(request, token))
            {
                return false;
            }

            if (presentation is null)
            {
                _sceneRequested = false;
                SetLoading(false);
                SetViewStatus(WorldCapabilities.Scene3D, "World.NoScene", name);
                return false;
            }

            RequirePresentationEntry(entry, presentation.Entry, "scene");

            ScenePresentation = presentation;
            // Keep the captured pose available to a newer refresh even while the presenter is replacing its scene.
            _refreshedCamera = refreshedCamera is { } replacement ? (presentation, replacement, false) : null;
            if (AdoptPresenter(presentation) is not { } presenter)
            {
                _sceneRequested = false;
                SetLoading(false);
                SetViewStatus(WorldCapabilities.Scene3D, "World.NoScenePresenter", name);
                return false;
            }

            var shown = await presenter.SetPresentationAsync(presentation, token);
            if (!IsEntryCurrent(request, token))
            {
                return false;
            }

            SetLoading(false);
            if (!shown)
            {
                _sceneRequested = false;
                SetViewStatus(WorldCapabilities.Scene3D, "World.SceneUnavailable", name,
                    presenter.Failure?.Message ?? "");
                return false;
            }

            SetViewStatus(WorldCapabilities.Scene3D, null);
            _sceneWarning = null;
            ShowSceneWarnings(presenter);
            prepared = true;
            if (refreshedCamera is { } camera)
            {
                _refreshedCamera = (presentation, camera, true);
                ApplyRefreshCamera(presenter);
            }

            ApplySceneFocus();
            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || !IsEntryCurrent(request, token))
        {
            return false;
        }
        catch (Exception failure) when (!_disposed)
        {
            if (!IsEntryCurrent(request, CancellationToken.None))
            {
                return false;
            }

            _sceneRequested = false;
            SetLoading(false);
            SetViewStatus(WorldCapabilities.Scene3D, "World.SceneUnavailable", name, failure.Message);
            return false;
        }
        finally
        {
            if (!prepared && !_disposed && !_retiring && _session.Request == request && _session.HasPendingCoverChange)
            {
                DropPendingFocus(WorldCapabilities.Scene3D);
            }
        }
    }

    /// <summary>Asks the factory for a presenter and adopts it, retiring a replaced one.</summary>
    /// <param name="presentation">The scene to show.</param>
    /// <returns>The presenter, or null without one.</returns>
    private IWorldScenePresenter? AdoptPresenter(WorldScenePresentation presentation)
    {
        var presenter = _sceneFactory?.Invoke(presentation);
        if (presenter is null || ReferenceEquals(presenter, Scene))
        {
            return presenter;
        }

        if (Scene is { } previous)
        {
            previous.SelectionChanged -= OnSceneSelectionChanged;
            previous.StateChanged -= OnSceneStateChanged;
            _sceneHost.Content = null;
            _ = Track(previous.DisposeAsync().AsTask());
        }

        Scene = presenter;
        presenter.SelectionChanged += OnSceneSelectionChanged;
        presenter.StateChanged += OnSceneStateChanged;
        _sceneHost.Content = presenter.View;
        UpdateView();
        return presenter;
    }

    /// <summary>Captures the place to carry into another view from the view still on screen.</summary>
    /// <param name="entry">The open entry.</param>
    /// <param name="destination">The view being switched to.</param>
    /// <returns>The focus, or null when the view shown has no place yet.</returns>
    private WorldFocusTransfer? CaptureFocus(WorldEntry entry, WorldCapabilities destination)
    {
        var selected = _session.SelectedElementId;
        if (MapPresentation is not { } map)
        {
            return null;
        }

        if (destination == WorldCapabilities.Scene3D)
        {
            // The authored default frame, not an intermediate document fit, leaves the scene's start pose intact.
            return WorldFocusTransfer.FromMapView(entry, map.Document, Map.ViewState, selected);
        }

        return Scene?.CaptureCamera() is { } camera && ScenePresentation is { } scene &&
               WorldFocusTransfer.TryFromScene(entry, map.Document, scene.Document, camera, selected, out var focus)
            ? focus
            : null;
    }

    /// <summary>Centers the map on the pending focus, keeping its zoom.</summary>
    private void ApplyMapFocus()
    {
        if (_session.View != WorldCapabilities.Map2D || _session.PendingFocus is not { } focus ||
            MapPresentation is not { } map)
        {
            return;
        }

        if (!focus.TryApplyToMap(map.Document, out var center))
        {
            if (_session.HasPendingCoverChange)
            {
                DropPendingFocus(WorldCapabilities.Map2D);
            }
            return;
        }

        if (Map.ViewState is { } view)
        {
            Map.TrySetView(center, view.Scale);
        }
        else
        {
            var frame = WorldFocusTransfer.ResolveClampArea(map.Entry, map.Document);
            Map.FrameArea(new MapRectangle(center.X - frame.Width / 2, center.Y - frame.Height / 2, frame.Width,
                frame.Height));
        }

        _session.CompleteFocus(focus);
        SettleCoverChange();
    }

    /// <summary>Shows the carried selection on the map.</summary>
    private void ApplyMapSelection()
    {
        if (_session.View != WorldCapabilities.Map2D || MapPresentation?.ResolveElements() is not { } elements)
        {
            return;
        }

        if (_session.SelectedElementId is { } id)
        {
            if (elements.TryGetTarget(id, out var target) && !Equals(target, Map.SelectedTarget))
            {
                Map.Select(target);
            }
        }
        else if (elements.TryGetElementId(Map.SelectedTarget, out _))
        {
            Map.Select(null);
        }
    }

    /// <summary>Moves the 3D camera onto the pending focus and selects the carried element once the presenter is ready.</summary>
    private void ApplySceneFocus()
    {
        if (_applyingSceneFocus || _session.View != WorldCapabilities.Scene3D || Scene is not { IsReady: true } scene)
        {
            return;
        }

        if (_session.PendingFocus is { } focus)
        {
            _applyingSceneFocus = true;
            try
            {
                var camera = scene.CaptureCamera();
                if (camera is not null)
                {
                    var refused = MapPresentation is { } map && ScenePresentation is { } presentation &&
                                  focus.TryApplyToScene(map.Document, presentation.Document, camera, out var next) &&
                                  !scene.TryApplyCamera(next);
                    // A ready refusal is terminal for a pending cover change. An ordinary switch retains its retry.
                    if (!refused || _session.HasPendingCoverChange)
                    {
                        _session.CompleteFocus(focus);
                    }
                }
                else if (_session.HasPendingCoverChange)
                {
                    _session.CompleteFocus(focus);
                }
            }
            finally
            {
                _applyingSceneFocus = false;
            }

            SettleCoverChange();
        }

        if (scene.SelectedElementId != _session.SelectedElementId && scene.SelectElement(_session.SelectedElementId))
        {
            PublishSceneSelection(MapSelectionOrigin.Programmatic);
        }
    }

    /// <summary>Publishes a 2D selection by element identity.</summary>
    /// <param name="sender">The map.</param>
    /// <param name="args">The selection change.</param>
    private void OnMapSelectionChanged(object? sender, MapSelectionChangedEventArgs args)
    {
        if (_disposed || _retiring || _session.Entry is not { } entry)
        {
            return;
        }

        if (_session.View != WorldCapabilities.Map2D && args.Origin == MapSelectionOrigin.Reset)
        {
            return;
        }

        ulong? id = args.Target is { } target && MapPresentation?.ResolveElements() is { } elements &&
                    elements.TryGetElementId(target, out var element)
            ? element
            : null;
        _session.Select(id);
        if (args.Origin == MapSelectionOrigin.Click)
        {
            ActivateSplitPane(WorldViewerMode.Map2D);
        }
        var details = args.Target is { } selected && MapPresentation?.Describe is { } describe
            ? Describe(() => describe(selected))
            : null;
        Publish(new WorldViewerSelectionEventArgs(entry, WorldViewerMode.Map2D, id, args.Target, details,
            args.Origin));
    }

    /// <summary>Publishes a 3D pick or clear.</summary>
    /// <param name="sender">The presenter.</param>
    /// <param name="args">Unused.</param>
    private void OnSceneSelectionChanged(object? sender, EventArgs args)
    {
        if (_disposed || _retiring || !ReferenceEquals(sender, Scene) || Scene is not { } scene)
        {
            return;
        }

        _session.Select(scene.SelectedElementId);
        PublishSceneSelection(scene.SelectedElementId is null ? MapSelectionOrigin.Clear : MapSelectionOrigin.Click);
    }

    /// <summary>Applies waiting focus and selection when the presenter becomes ready, and shows its failures.</summary>
    /// <param name="sender">The presenter.</param>
    /// <param name="args">Unused.</param>
    private void OnSceneStateChanged(object? sender, EventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, Scene) || Scene is not { } scene)
        {
            return;
        }

        if (!_retiring && _sceneRequested && ScenePresentation is not null &&
            ReferenceEquals(scene.Presentation, ScenePresentation))
        {
            if (scene.Failure is not null && _session.HasPendingCoverChange)
            {
                DropPendingFocus(WorldCapabilities.Scene3D);
            }
            else if (scene.IsReady)
            {
                ApplyRefreshCamera(scene);
                ApplySceneFocus();
            }
        }

        // Not while a scene is being prepared or recomposed, so the line does not flicker.
        if (!scene.IsPreparing)
        {
            ShowSceneWarnings(scene);
        }
    }

    private void ApplyRefreshCamera(IWorldScenePresenter scene)
    {
        if (!scene.IsReady || _refreshedCamera is not { Bound: true } pending ||
            !ReferenceEquals(pending.Presentation, ScenePresentation) ||
            !ReferenceEquals(pending.Presentation, scene.Presentation))
        {
            return;
        }

        // Applying a camera can raise StateChanged synchronously.
        _refreshedCamera = null;
        scene.TryApplyCamera(pending.Camera);
    }

    /// <summary>Presents the 3D selection in the inspection card and publishes it.</summary>
    /// <param name="origin">What changed the selection.</param>
    private void PublishSceneSelection(MapSelectionOrigin origin)
    {
        if (_session.Entry is not { } entry || Scene is not { } scene)
        {
            return;
        }

        var id = scene.SelectedElementId;
        var details = id is { } selected && ScenePresentation?.DescribeElement is { } describe
            ? Describe(() => describe(selected))
            : null;
        _sceneInspection.Present(details, scene.SelectedTarget, null, false, _strings,
            _entryCancellation?.Token ?? CancellationToken.None);
        Publish(new WorldViewerSelectionEventArgs(entry, WorldViewerMode.Scene3D, id, scene.SelectedTarget, details,
            origin));
    }

    /// <summary>Updates the inspection slot, brings it forward after a pick and raises <see cref="SelectionChanged" />.</summary>
    /// <param name="selection">The selection.</param>
    private void Publish(WorldViewerSelectionEventArgs selection)
    {
        try
        {
            _inspectionContent = _panelProvider?.GetInspectionContent(selection);
        }
        catch (Exception failure)
        {
            _inspectionContent = null;
            SetViewStatus(ToView(selection.Mode), "World.LoadFailed", WorldCatalogFilter.GetEntryName(selection.Entry),
                failure.Message);
        }

        UpdatePanels();
        if (selection.Origin == MapSelectionOrigin.Click)
        {
            _panelCollapse.SetCollapsed(false);
            _panelSelector.SelectedItem = _inspectionItem;
        }

        SelectionChanged?.Invoke(this, selection);
    }

    /// <summary>Runs a consumer description, showing a failure in the status line instead of throwing.</summary>
    /// <param name="describe">The description call.</param>
    /// <returns>The details, or null on failure.</returns>
    private MapInspectionDetails? Describe(Func<MapInspectionDetails?> describe)
    {
        try
        {
            return describe();
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            SetViewStatus(_session.View, "World.LoadFailed",
                _session.Entry is { } entry ? WorldCatalogFilter.GetEntryName(entry) : "", failure.Message);
            return null;
        }
    }

    /// <summary>Opens an entry the user activated in the catalog.</summary>
    /// <param name="entry">The entry.</param>
    private void OnEntryRequested(WorldEntry entry)
    {
        if (_disposed || ReferenceEquals(entry, _session.Entry))
        {
            return;
        }

        _ = SelectEntryAsync(entry.Id, cancellationToken: CancellationToken.None);
    }

    private bool CommitViewChoice(WorldViewModeChoice.Choice choice)
    {
        var accepted = choice switch
        {
            WorldViewModeChoice.Choice.Cover => TrySetSceneCover(false),
            WorldViewModeChoice.Choice.SplitCover => TrySetSceneCover(true),
            WorldViewModeChoice.Choice.Split => SetSplitView(choosePlainScene: true),
            WorldViewModeChoice.Choice.Map => TrySetMode(WorldViewerMode.Map2D),
            _ => TrySetMode(WorldViewerMode.Scene3D)
        };
        if (!accepted && !_disposed)
        {
            UpdateView();
        }

        return accepted;
    }

    private void DropPendingFocus(WorldCapabilities destination)
    {
        if (_session.View == destination && _session.PendingFocus is { } focus)
        {
            _session.CompleteFocus(focus);
            SettleCoverChange();
        }
    }

    private void SettleActivatedCover()
    {
        // A plain switch can leave a refused camera or a failed preparation pending for a later retry. A cover
        // may be chosen on that already active scene, after its last notification has happened.
        if (_session.HasPendingCoverChange && _session.View == WorldCapabilities.Scene3D &&
            _session.PendingFocus is not null)
        {
            var bound = ScenePresentation is not null && ReferenceEquals(Scene?.Presentation, ScenePresentation);
            if (_entryCancellation?.IsCancellationRequested == true ||
                (_sceneLoad is { IsCompleted: true } load && (!load.IsCompletedSuccessfully || !load.Result)) ||
                (bound && Scene!.Failure is not null))
            {
                DropPendingFocus(WorldCapabilities.Scene3D);
            }
            else if (bound && Scene!.IsReady)
            {
                ApplySceneFocus();
            }
        }

        SettleCoverChange();
    }

    private void SettleCoverChange()
    {
        if (_session.TryTakeSettledCoverChange())
        {
            CoverModeChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_session.PendingFocus is null && _focusCoverOnSettle is { } cover)
        {
            _focusCoverOnSettle = null;
            var request = _session.Request;
            _viewMode.FocusAfterCommit(() =>
            {
                if (_disposed || !_active || request != _session.Request || cover != IsSceneCoverShown ||
                    _session.View != WorldCapabilities.Scene3D)
                {
                    return;
                }

                if (cover)
                {
                    if (_sceneCover.Cover is { } element && !element.Focus(FocusState.Programmatic) &&
                        FocusManager.FindFirstFocusableElement(element) is UIElement first)
                    {
                        first.Focus(FocusState.Programmatic);
                    }
                }
                else
                {
                    Scene?.FocusViewport();
                }
            });
        }
    }

    /// <summary>Shows the side-panel tab the user chose.</summary>
    /// <param name="sender">The tab bar.</param>
    /// <param name="args">The change.</param>
    private void OnPanelSelected(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!_disposed)
        {
            UpdatePanels();
        }
    }

    /// <summary>Releases the inspector's expanded minimum when the retained columns cannot fit the window.</summary>
    /// <param name="sender">The host's existing width clamp after its shrink calculation.</param>
    /// <param name="args">The insufficient-width notification.</param>
    /// <remarks>O(H) focus-ancestry work and O(1) retained state, excluding native layout. Widening never reopens the panel.</remarks>
    private void OnMinimumWidthExceeded(object? sender, EventArgs args)
    {
        if (!_disposed && ReferenceEquals(sender, _clamp) && !_panelCollapse.IsCollapsed)
        {
            _panelCollapse.SetCollapsed(true);
        }
    }

    /// <summary>Adopts the window's language owner once mounted.</summary>
    /// <param name="sender">This host.</param>
    /// <param name="args">The load notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed || Localization.Localization.GetContext(this) is not { } owner ||
            ReferenceEquals(owner, _localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = owner;
        owner.Language.Changed += OnLanguageChanged;
        RefreshText();
    }

    /// <summary>Refreshes every caption in the new display language.</summary>
    /// <param name="sender">The language.</param>
    /// <param name="args">Unused.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        RefreshText();
    }

    /// <summary>Shows the views, toolbar choice and panels of the current entry and view.</summary>
    private void UpdateView()
    {
        var view = _session.View;
        var entry = _session.Entry;
        var mapVisible = IsSplitView || view == WorldCapabilities.Map2D;
        var sceneVisible = IsSplitView || view == WorldCapabilities.Scene3D;
        _viewPanes.Update(IsSplitView, Mode);
        Map.Visibility = mapVisible ? Visibility.Visible : Visibility.Collapsed;
        Map.SetPresentationActive(_active && mapVisible);
        _sceneHost.Visibility = sceneVisible ? Visibility.Visible : Visibility.Collapsed;
        _sceneCover.Visibility = sceneVisible ? Visibility.Visible : Visibility.Collapsed;
        UpdateSceneCover();
        Scene?.SetPresentationActive(_active && sceneVisible);
        _placeholder.Visibility = entry is null ? Visibility.Visible : Visibility.Collapsed;
        _viewMode.Update(_session, _sceneFactory is not null, OffersCover(entry), _coverMode?.OffersSplit == true);

        UpdatePanels();
        RenderStatus();
        FitBar();
    }

    /// <summary>Fills the side panel for the selected tab and the current view.</summary>
    private void UpdatePanels()
    {
        var mode = Mode;
        var scene = _session.View == WorldCapabilities.Scene3D;
        if (scene)
        {
            _defaultSettings.Content = Scene?.SettingsPanel;
        }
        else
        {
            _defaultSettings.Content = _session.Entry is null ? null : _mapSettings;
        }

        _consumerSettings.Content = Panel(WorldViewerPanelSlot.Settings, mode);
        _exportHost.Content = Panel(WorldViewerPanelSlot.Export, mode) ?? _exportPlaceholder;
        _inspectionPresenter.Content = _inspectionContent ?? (scene ? _sceneInspection : Map.InspectionPanel);
        if (ReferenceEquals(_panelSelector.SelectedItem, _inspectionItem))
        {
            _panelContent.Content = _inspectionPresenter;
        }
        else if (ReferenceEquals(_panelSelector.SelectedItem, _exportItem))
        {
            _panelContent.Content = _exportPresenter;
        }
        else
        {
            _panelContent.Content = _settingsPresenter;
        }
    }

    /// <summary>Gets the consumer's content for a slot and view, asking the provider once per entry.</summary>
    /// <param name="slot">The slot.</param>
    /// <param name="mode">The view.</param>
    /// <returns>The content, or null.</returns>
    private FrameworkElement? Panel(WorldViewerPanelSlot slot, WorldViewerMode mode)
    {
        if (_panelProvider is null || _session.Entry is null)
        {
            return null;
        }

        if (_panels.TryGetValue((slot, mode), out var cached))
        {
            return cached;
        }

        FrameworkElement? panel;
        try
        {
            panel = _panelProvider.GetPanel(slot, mode, _session.Entry);
        }
        catch (Exception failure)
        {
            panel = null;
            SetViewStatus(ToView(mode), "World.LoadFailed", WorldCatalogFilter.GetEntryName(_session.Entry),
                failure.Message);
        }

        _panels[(slot, mode)] = panel;
        return panel;
    }

    /// <summary>Sets a source or catalog status that takes precedence over the current view's message.</summary>
    /// <param name="key">The resource key, or null to clear.</param>
    /// <param name="arguments">The format arguments.</param>
    private void SetStatus(string? key, params object?[] arguments)
    {
        _statusKey = key;
        _statusArguments = arguments;
        RenderStatus();
    }

    /// <summary>Retains a current entry's view-specific message without replacing the other view's status.</summary>
    /// <param name="view">The map or scene that owns the message.</param>
    /// <param name="key">The resource key, or null to clear only this view's status.</param>
    /// <param name="arguments">The format arguments, retained for live localization.</param>
    private void SetViewStatus(WorldCapabilities view, string? key, params object?[] arguments)
    {
        if (key is null)
        {
            _viewStatuses.Remove(view);
        }
        else
        {
            _viewStatuses[view] = (key, arguments);
        }

        RenderStatus();
    }

    /// <summary>
    ///     Shows the presenter's first warning note in the 3D view's status line, or clears the warning this host put
    ///     there, unless another 3D status (a load failure, a panel's error) owns the line.
    /// </summary>
    /// <param name="scene">The adopted presenter.</param>
    /// <remarks>Information notes are never shown. The same warning shown again changes nothing.</remarks>
    private void ShowSceneWarnings(IWorldScenePresenter scene)
    {
        if (_viewStatuses.TryGetValue(WorldCapabilities.Scene3D, out var current) &&
            (_sceneWarning is not { } shown || !string.Equals(current.Key, shown.Key, StringComparison.Ordinal) ||
             !ReferenceEquals(current.Arguments, shown.Arguments)))
        {
            return;
        }

        var warning = scene.Notes.FirstOrDefault(static note => note.Kind == WorldSceneNoteKind.Warning);
        if (warning is null)
        {
            if (_sceneWarning is null)
            {
                return;
            }

            _sceneWarning = null;
            SetViewStatus(WorldCapabilities.Scene3D, null);
            return;
        }

        if (_sceneWarning is { } previous && string.Equals(previous.Key, warning.Key, StringComparison.Ordinal) &&
            previous.Arguments.SequenceEqual(warning.Arguments))
        {
            return;
        }

        object?[] arguments = [.. warning.Arguments];
        _sceneWarning = (warning.Key, arguments);
        SetViewStatus(WorldCapabilities.Scene3D, warning.Key, arguments);
    }

    /// <summary>Renders the source status or the currently visible view's status in the current language.</summary>
    private void RenderStatus()
    {
        var key = _statusKey;
        var arguments = _statusArguments;
        if (key is null && _viewStatuses.TryGetValue(_session.View, out var viewStatus))
        {
            key = viewStatus.Key;
            arguments = viewStatus.Arguments;
        }

        var otherView = _session.View == WorldCapabilities.Map2D ? WorldCapabilities.Scene3D : WorldCapabilities.Map2D;
        if (key is null && IsSplitView && _viewStatuses.TryGetValue(otherView, out var otherStatus))
        {
            key = otherStatus.Key;
            arguments = otherStatus.Arguments;
        }

        if (key is null)
        {
            _status.Text = "";
        }
        else if (arguments.Length == 0)
        {
            _status.Text = _strings.GetString(key);
        }
        else
        {
            _status.Text = _strings.Format(key, arguments);
        }

        ToolTipService.SetToolTip(_status, _status.Text.Length == 0 ? null : _status.Text);
        FitBar();
    }

    /// <summary>Folds the row over the views while it has nothing to offer, so a map's own bar stands at the top, as the designs draw it.</summary>
    private void FitBar() =>
        _bar.Visibility = _viewMode.Control.Visibility == Visibility.Visible || _loading.IsActive || _status.Text.Length > 0
            ? Visibility.Visible
            : Visibility.Collapsed;

    /// <summary>Shows or hides the loading indicator.</summary>
    /// <param name="loading">Whether a load is running.</param>
    private void SetLoading(bool loading)
    {
        _loading.IsActive = loading;
        _loading.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        FitBar();
    }

    /// <summary>Refreshes captions, accessible names and the status line from the shared catalog.</summary>
    private void RefreshText()
    {
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        AutomationProperties.SetName(this, _strings.GetString("World.Host"));
        AutomationProperties.SetName(Map, _strings.GetString("World.ViewMode.Map2D"));
        AutomationProperties.SetName(_sceneHost, _strings.GetString("World.ViewMode.Scene3D"));
        AutomationProperties.SetName(_loading, _strings.GetString("World.Progress"));
        var panelTitle = _strings.GetString("World.Panels");
        AutomationProperties.SetName(_panelContent, panelTitle);
        var collapse = _strings.Format("Layout.Panel.Collapse", panelTitle);
        var expand = _strings.Format("Layout.Panel.Expand", panelTitle);
        AutomationProperties.SetName(_collapsePanelButton, collapse);
        AutomationProperties.SetName(_expandPanelButton, expand);
        ToolTipService.SetToolTip(_collapsePanelButton, collapse);
        ToolTipService.SetToolTip(_expandPanelButton, expand);
        AutomationProperties.SetName(_catalogSplitter, _strings.GetString("World.CatalogSplitter"));
        AutomationProperties.SetName(_panelSplitter, _strings.GetString("World.PanelSplitter"));
        _viewMode.SetStrings(_strings, _coverMode);
        _viewPanes.SetSplitterName(_strings.GetString("World.ViewSplitter"));
        AutomationProperties.SetName(_panelSelector, _strings.GetString("World.Panels"));
        Caption(_settingsItem, "World.Panel.Settings");
        Caption(_inspectionItem, "World.Panel.Inspection");
        Caption(_exportItem, "World.Panel.Export");
        _placeholder.Text = _strings.GetString("World.Empty");
        _exportPlaceholder.Text = _strings.GetString("World.Export.Unavailable");
        _catalog.SetStrings(_strings, _localization?.Language.Catalog);
        RenderStatus();
    }

    /// <summary>Sets a tab's caption and accessible name.</summary>
    /// <param name="item">The tab.</param>
    /// <param name="key">The resource key.</param>
    private void Caption(SelectorBarItem item, string key)
    {
        var text = _strings.GetString(key);
        item.Text = text;
        AutomationProperties.SetName(item, text);
    }

    /// <summary>Tests whether a catalog load is still current.</summary>
    /// <param name="source">The source it loads from.</param>
    /// <param name="request">The request it captured.</param>
    /// <param name="token">Its cancellation.</param>
    /// <returns>True while nothing newer started and the source is still set.</returns>
    private bool IsSourceCurrent(IWorldDocumentSource source, long request, CancellationToken token)
    {
        return !_disposed && !token.IsCancellationRequested && ReferenceEquals(source, _source) &&
               request == _session.Request;
    }

    /// <summary>Tests whether an entry load is still current, and reloads the catalog once when the source changed.</summary>
    /// <param name="request">The request it captured.</param>
    /// <param name="token">Its cancellation.</param>
    /// <returns>True while the entry is open and its generation is the source's.</returns>
    private bool IsEntryCurrent(long request, CancellationToken token)
    {
        if (_disposed || token.IsCancellationRequested || _source is not { } source)
        {
            return false;
        }

        if (_session.IsCurrent(request, source.CurrentGeneration))
        {
            return true;
        }

        if (request == _session.Request && !_reloading && _sourceCancellation is { } cancellation)
        {
            // The adapter reloaded under the open entry: show its new catalog once, as the World tab retries a build.
            _reloading = true;
            SetStatus("World.SourceChanged");
            RetireEntry();
            _ = Track(ReloadAsync(source, cancellation.Token));
        }

        return false;
    }

    /// <summary>Reloads the catalog after the source changed under an open entry.</summary>
    /// <param name="source">The source.</param>
    /// <param name="token">The source lifetime.</param>
    /// <returns>Whether the reloaded catalog is shown.</returns>
    private async Task<bool> ReloadAsync(IWorldDocumentSource source, CancellationToken token)
    {
        try
        {
            return await LoadSourceAsync(source, token);
        }
        finally
        {
            _reloading = false;
        }
    }

    /// <summary>Cancels the open entry's loads and forgets its documents, presenter scene and panels.</summary>
    private void RetireEntry()
    {
        // The map's own reset notifications belong to the entry being retired and are not published.
        _retiring = true;
        try
        {
            CancelEntryRefresh();
            _refreshedCamera = null;
            _focusCoverOnSettle = null;
            _sceneCover.SetCover(null);
            _sceneCover.SetCoverVisible(false);
            Retire(ref _entryCancellation);
            _entryLoad = null;
            MapPresentation = null;
            ScenePresentation = null;
            _sceneRequested = false;
            _sceneLoad = null;
            _viewStatuses.Clear();
            _sceneWarning = null;
            _markers = null;
            _inspectionContent = null;
            _panels.Clear();
            Map.Clear();
            _sceneInspection.Present(null, null, null, false, _strings, CancellationToken.None);
            if (Scene is { } scene)
            {
                _ = Track(scene.ClearAsync());
            }
        }
        finally
        {
            _retiring = false;
        }
    }

    /// <summary>Cancels every load and forgets the catalog and the open entry.</summary>
    private void RetireSource()
    {
        RetireEntry();
        Retire(ref _sourceCancellation);
        _catalog.CancelThumbnails();
        _session.Reset(null);
        _catalog.SetCatalog(null);
        SetLoading(false);
        SetStatus(null);
    }

    /// <summary>Cancels a lifetime and keeps it until the operations that may hold its token have finished.</summary>
    /// <param name="cancellation">The lifetime field; cleared.</param>
    private void Retire(ref CancellationTokenSource? cancellation)
    {
        if (cancellation is not { } retired)
        {
            return;
        }

        cancellation = null;
        _retiredCancellations.Add(retired);
        retired.Cancel();
    }

    /// <summary>Records an operation so disposal waits for it.</summary>
    /// <typeparam name="T">The operation task type.</typeparam>
    /// <param name="operation">The operation.</param>
    /// <returns>The same operation.</returns>
    private T Track<T>(T operation) where T : Task
    {
        if (operation.IsCompleted)
        {
            return operation;
        }

        _operations.Add(operation);
        _ = ObserveAsync(operation);
        return operation;
    }

    /// <summary>Forgets a finished operation and releases retired lifetimes once nothing runs.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The observation.</returns>
    private async Task ObserveAsync(Task operation)
    {
        try
        {
            // The caller awaits the same task and observes its failure; this continuation only keeps the books,
            // on the captured (UI) context, so the operation's outcome is deliberately not rethrown here.
            await operation.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext |
                                           ConfigureAwaitOptions.SuppressThrowing);
        }
        finally
        {
            _operations.Remove(operation);
            if (_operations.Count == 0)
            {
                DisposeRetiredCancellations();
            }
        }
    }

    /// <summary>Disposes retired lifetimes.</summary>
    private void DisposeRetiredCancellations()
    {
        foreach (var cancellation in _retiredCancellations)
        {
            cancellation.Dispose();
        }

        _retiredCancellations.Clear();
    }

    /// <summary>Indexes the materialized markers of a document by element identity.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The index.</returns>
    private static Dictionary<ulong, MapMarker> IndexMarkers(MapDocument document)
    {
        var index = new Dictionary<ulong, MapMarker>();
        foreach (var marker in document.Layers.SelectMany(static layer => layer.Markers))
        {
            index[marker.Id] = marker;
        }

        return index;
    }

    /// <summary>Converts a viewer mode to its capability flag.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The flag.</returns>
    private static WorldCapabilities ToView(WorldViewerMode mode)
    {
        return mode == WorldViewerMode.Scene3D ? WorldCapabilities.Scene3D : WorldCapabilities.Map2D;
    }

    /// <summary>Retires every owner, waiting for loads and the presenter's native resources.</summary>
    /// <returns>The retirement, failing with every cleanup failure.</returns>
    private async Task DisposeCoreAsync()
    {
        // Fail before releasing any source-dependent owner. A failed thumbnail disposal is explicitly retryable.
        try
        {
            await _catalog.RetireForDisposalAsync();
            _retryThumbnailDisposal = false;
        }
        catch
        {
            _retryThumbnailDisposal = true;
            throw;
        }

        List<Exception> failures = [];
        Loaded -= OnLoaded;
        Map.SelectionChanged -= OnMapSelectionChanged;
        _viewMode.Dispose();
        _panelSelector.SelectionChanged -= OnPanelSelected;
        _clamp.MinimumWidthExceeded -= OnMinimumWidthExceeded;
        _viewPanes.Dispose();
        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = null;
        try
        {
            CancelEntryRefresh();
            Retire(ref _entryCancellation);
            Retire(ref _sourceCancellation);
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        var scene = Scene;
        Scene = null;
        if (scene is not null)
        {
            scene.SelectionChanged -= OnSceneSelectionChanged;
            scene.StateChanged -= OnSceneStateChanged;
        }

        try
        {
            await Task.WhenAll(_operations.ToArray());
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        try
        {
            _panelCollapse.Dispose();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        try
        {
            _catalog.Dispose();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        foreach (var retire in new[]
                 {
                     () => _mapSettings.Dispose(), () => _sceneInspection.Dispose(),
                     () => _clamp.Dispose(), () => Map.Dispose()
                 })
        {
            try
            {
                retire();
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        _sceneHost.Content = null;
        _panelContent.Content = null;
        if (scene is not null)
        {
            try
            {
                await scene.DisposeAsync();
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        DisposeRetiredCancellations();
        _source = null;
        if (failures.Count != 0)
        {
            throw new AggregateException("World viewer retirement failed.", failures);
        }
    }
}
