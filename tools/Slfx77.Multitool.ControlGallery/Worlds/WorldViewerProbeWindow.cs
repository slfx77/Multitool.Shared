// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Maps;
using Slfx77.Multitool.WinUI.Rendering;
using Slfx77.Multitool.WinUI.Shell;
using Slfx77.Multitool.WinUI.Workspaces;
using Slfx77.Multitool.WinUI.Worlds;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>
///     Exercises the shared world viewer host with the shared default 3D presenter on a synthetic source, and records
///     every observation in a new JSON-lines receipt.
/// </summary>
/// <remarks>
///     Route: <c>--world-viewer-probe &lt;receipt.jsonl&gt; [--run-and-close] [--shape-list &lt;file&gt;]</c>. Every gesture
///     goes through an automation peer or a public control/host member; no physical pointer or key input is used, so the
///     window may stay in the background. Pixels are read back from the map canvas with <see cref="RenderTargetBitmap" />.
///     The 3D view opens a Direct3D 12 device (hardware or WARP) through the window's own graphics owner. After the
///     world viewer's own checks come the map raster sampling check (<see cref="WorldViewerProbeSampling" />, offscreen
///     Direct2D devices of its own), the shape-list stress pan (<see cref="WorldViewerProbeShapeStress" />), which
///     draws the list <c>--shape-list</c> names, or a synthetic one, and the tile streaming checks
///     (<see cref="WorldViewerProbeTiles" />), which read the map's internal streaming diagnostics. With
///     <c>--run-and-close</c> the window closes itself after the checks and the process exit code is 0 only when every
///     check passed, the host and the graphics retired,
///     and the receipt was written completely; without it the window stays open for inspection. Impose an external
///     process timeout: probes are real windows.
/// </remarks>
internal sealed class WorldViewerProbeWindow : Window, IAsyncDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    private static readonly string[] ExpectedLayerDecisions =
    [
        WorldViewerProbeContent.TerrainSetId + ":drawn", WorldViewerProbeContent.VariantASetId + ":drawn",
        WorldViewerProbeContent.VariantBSetId + ":hidden", WorldViewerProbeContent.EmptySetId + ":drawn"
    ];

    // The side panel's fold button carries World.InspectorPanel.Collapse or .Expand by its state; the automation
    // check adds the one that applies.
    private static readonly string[] RequiredIds =
    [
        "World.Host", "World.Catalog", "World.Catalog.Search", "World.Catalog.Tree", "World.CatalogSplitter",
        "World.PanelSplitter", "World.ViewMode", "World.Status", "World.Map", "World.Panel.Tabs", "World.Scene",
        "WorldScene.Viewport", "World.SceneCover", "World.InspectorPanel", "World.Panel.Content", "World.List.Fold"
    ];

    // The panel pages the host always offers, and those it offers only with an application's content.
    private static readonly string[] OfferedPages = ["World.Panel.Settings", "World.Panel.Inspection", "World.Panel.Export"];

    private static readonly string[] EmptyPages = ["World.Panel.Filters", "World.Panel.Performance"];

    // Narrower than the open list, the main pane and the open panel at their minima, wide enough for either one folded.
    private const double NarrowWidth = 680;

    private static readonly IStringCatalog English = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

    private static readonly object?[] LayerNoteArguments = [4, 3, 1, 0];

    private static readonly object?[] SourceNoteArguments = [1, 4, 1, 1];

    private static readonly object?[] MissingNoteArguments = [1, 10];

    private readonly Direct3D12Graphics _graphics = new();
    private readonly WorldViewerHost _host = new();
    private readonly WindowLifetime _lifetime;
    private readonly LocalizationController _localization;

    private readonly ContentControl _root = new()
    {
        Padding = new Thickness(12),
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };

    private readonly bool _runAndClose;
    private readonly WorldViewerProbeSource _source;
    private readonly WorldViewerProbeTrace _trace;
    private bool _completed;
    private int _entryChanges;
    private bool _graphicsReleased;
    private bool _hostReleased;
    private WorldViewerSelectionEventArgs? _lastSelection;
    private Task? _run;

    /// <summary>Reserves the receipt and mounts the host with the default presenter factory.</summary>
    /// <param name="receiptPath">A new JSON-lines file in an existing directory.</param>
    /// <param name="runAndClose">Whether to close after the checks and report through the exit code.</param>
    /// <param name="shapeListPath">The stress pan's plain-text shape list, or null for the synthetic list.</param>
    internal WorldViewerProbeWindow(string receiptPath, bool runAndClose, string? shapeListPath = null)
    {
        _runAndClose = runAndClose;
        _source = new WorldViewerProbeSource(shapeListPath);
        if (runAndClose) Environment.ExitCode = 1;
        _trace = new WorldViewerProbeTrace(receiptPath);
        _localization = new LocalizationController(new DisplayLanguage(
            static (culture, pseudo) => SharedStrings.Create(culture, pseudo), language: "en-US"));
        Slfx77.Multitool.WinUI.Localization.Localization.SetContext(_root, _localization);
        _host.SetScenePresenterFactory(_ => _host.Scene ?? new NativeWorldScenePresenter(_graphics));
        _host.EntryChanged += OnEntryChanged;
        _host.SelectionChanged += OnSelectionChanged;
        _root.Content = _host;
        Content = _root;
        Title = "World viewer probe";
        AppWindow.Resize(new SizeInt32(1600, 960));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, failure => _trace.Fail("lifetime", failure));
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Uses the window lifetime for explicit retirement.</summary>
    /// <returns>The retirement.</returns>
    public ValueTask DisposeAsync()
    {
        return _lifetime.DisposeAsync();
    }

    /// <summary>Reads the route's options after the receipt path: <c>--run-and-close</c> and <c>--shape-list &lt;file&gt;</c>.</summary>
    /// <param name="arguments">The command line: the executable, the route, the receipt path, then the options in any order.</param>
    /// <param name="runAndClose">Whether <c>--run-and-close</c> was given.</param>
    /// <param name="shapeListPath">The file <c>--shape-list</c> names, or null.</param>
    /// <returns>False when an option is unknown or repeated, or <c>--shape-list</c> lacks a file.</returns>
    internal static bool TryParseOptions(string[] arguments, out bool runAndClose,
        out string? shapeListPath)
    {
        runAndClose = false;
        shapeListPath = null;
        var index = 3;
        while (index < arguments.Length)
        {
            var option = arguments[index++];
            if (string.Equals(option, "--run-and-close", StringComparison.Ordinal) && !runAndClose)
                runAndClose = true;
            else if (string.Equals(option, "--shape-list", StringComparison.Ordinal) && shapeListPath is null &&
                     index < arguments.Length && !string.IsNullOrWhiteSpace(arguments[index]))
                shapeListPath = arguments[index++];
            else return false;
        }

        return true;
    }

    /// <summary>Runs the checks once mounted, then closes when asked to.</summary>
    /// <param name="sender">The root.</param>
    /// <param name="args">The load notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        _run = RunAsync();
        await _run;
        if (!_runAndClose) return;
        try
        {
            await _lifetime.CloseAsync();
        }
        catch (Exception failure)
        {
            _trace.Fail("close", failure);
        }
    }

    /// <summary>Runs every stage in order; a stage that throws ends the run, and disposal is always checked.</summary>
    /// <returns>The run.</returns>
    private async Task RunAsync()
    {
        var stages = false;
        try
        {
            await CheckCatalogAsync();
            await CheckInspectorAsync();
            await CheckSearchAsync();
            await CheckMapAsync();
            await CheckEntriesAsync();
            await CheckViewStatusAsync();
            await CheckSwitchAsync();
            await CheckLayerSetsAsync();
            await CheckGroundCompositionAsync();
            await CheckStartPoseAsync();
            await CheckSceneWarningsAsync();
            await WorldViewerProbeSoloSwitch.CheckAsync(_host, _trace);
            await WorldViewerProbeCoverMode.CheckAsync(_host, _trace);
            CheckAutomation();
            await WorldViewerProbeSampling.CheckAsync(_host, _trace);
            await WorldViewerProbeShapeStress.CheckAsync(_host, _trace, _source.ShapeListNamed);
            await WorldViewerProbeTiles.CheckAsync(_host, _trace);
            WorldViewerProbePaletteLens.Check(_trace);
            await WorldViewerProbeSceneSampling.CheckAsync(_trace);
            await WorldViewerProbeSceneSampling.CheckPresenterOwnershipAsync(_graphics, _trace);
            await WorldViewerProbeSceneInspection.CheckAsync(_trace);
            await WorldViewerProbeCatalogThumbnails.CheckAsync(_host, _trace, _source, () => _entryChanges);
            stages = true;
        }
        catch (Exception failure)
        {
            _trace.Fail("run", failure);
        }

        if (!_runAndClose)
        {
            _completed = stages;
            return;
        }

        try
        {
            await CheckDisposalAsync();
            _completed = stages;
        }
        catch (Exception failure)
        {
            _trace.Fail("disposal", failure);
        }
    }

    /// <summary>Loads the source and checks the catalog tree, the first entry and the 2D/3D choice.</summary>
    /// <returns>The stage.</returns>
    private async Task CheckCatalogAsync()
    {
        var shown = await _host.SetSourceAsync(_source);
        _trace.Check("source-opens-first-entry",
            shown && _host.Catalog?.Entries.Count == 10 && _host.CurrentEntry?.Id == "town" &&
            _host.Mode == WorldViewerMode.Map2D && _host.Map.Document is not null && _entryChanges == 1,
            Format($"shown={shown}; entry={_host.CurrentEntry?.Id}; mode={_host.Mode}; changes={_entryChanges}"));
        var tree = Require<TreeView>("World.Catalog.Tree");
        _trace.Check("catalog-shows-four-groups", tree.RootNodes.Count == 4,
            Format($"roots={tree.RootNodes.Count}"));
        _trace.Check("view-mode-offered-for-two-views",
            Require<ComboBox>("World.ViewMode").Visibility == Visibility.Visible);
    }

    /// <summary>
    ///     Exercises the side panel of the shared Maps page: its retained pages, its real column, the one fold button whose
    ///     identity follows its state, localization, and which side pane yields when the minima do not fit.
    /// </summary>
    /// <returns>Completion after restoring the host width, the open list and the open panel for subsequent stages.</returns>
    private async Task CheckInspectorAsync()
    {
        var page = MapsPage();
        var sizes = WorldViewerFrame.DefaultSizes;
        var pane = Require<WorkspacePane>("World.InspectorPanel");
        var columns = pane.Parent as Grid ??
                      throw new InvalidOperationException("The side panel does not stand in the page's columns.");
        var column = columns.ColumnDefinitions[Grid.GetColumn(pane)];
        var list = page.Columns.List ?? throw new InvalidOperationException("The Maps page has no list.");
        var listColumn = columns.ColumnDefinitions[Grid.GetColumn(list)];
        var mainColumn = columns.ColumnDefinitions[Grid.GetColumn((FrameworkElement)page.Columns.Main)];
        var pages = Require<Panel>("World.Panel.Content");
        var tabs = Require<SelectorBar>("World.Panel.Tabs");
        var splitter = Require<Control>("World.PanelSplitter");
        var retained = Retained(pages);
        var presentation = _host.MapPresentation;
        var entry = _host.CurrentEntry;
        var width = _host.Width;
        var language = _localization.Language.Language;
        // The inspector opens at start (169e48ad, after the side-panels card of November 25); only a window too
        // narrow for every column folds a side pane.
        _trace.Check("inspector-default-open-at-start",
            await WaitUntilAsync(() => IsShown(pages) && IsShown(tabs) && column.ActualWidth >= sizes.PanelMinimum - .5) &&
            splitter.IsEnabled && Find<Button>(_host, "World.InspectorPanel.Collapse") is not null &&
            SameContent(pages, retained),
            Format($"width={column.ActualWidth:0.#}; minimum={sizes.PanelMinimum}; splitter={splitter.IsEnabled}"));
        var missingPages = OfferedPages.Where(id => Find<SelectorBarItem>(tabs, id) is null).ToArray();
        var emptyPages = EmptyPages.Where(id => Find<SelectorBarItem>(tabs, id) is not null).ToArray();
        _trace.Check("panel-offers-its-pages-and-no-empty-ones", missingPages.Length == 0 && emptyPages.Length == 0,
            "missing=" + string.Join(',', missingPages) + "; empty=" + string.Join(',', emptyPages));
        var openWidth = column.ActualWidth;
        var viewer = Require<FrameworkElement>("World.Viewer");
        await SetInspectorCollapsedAsync(true);
        // A folded pane keeps only its fold button on a narrow edge; the divider stays as a rule but no longer resizes.
        _trace.Check("inspector-collapse-releases-width",
            Math.Abs(column.ActualWidth - WorkspaceMetrics.FoldedWidth) < .5 && column.MinWidth == WorkspaceMetrics.FoldedWidth &&
            column.Width == new GridLength(WorkspaceMetrics.FoldedWidth) && !splitter.IsEnabled && !IsShown(tabs) &&
            Find<Button>(_host, "World.InspectorPanel.Expand") is { } expand && IsShown(expand),
            Format($"width={column.ActualWidth:0.#}; min={column.MinWidth}; splitter={splitter.IsEnabled}"));
        var collapsedViewerWidth = viewer.ActualWidth;
        try
        {
            await SetInspectorCollapsedAsync(false);
            _trace.Check("inspector-expands-with-native-command",
                column.ActualWidth >= sizes.PanelMinimum - .5 && splitter.IsEnabled && IsShown(tabs) &&
                viewer.ActualWidth < collapsedViewerWidth && SameContent(pages, retained));
            // This is the same column property the divider updates when it is dragged.
            column.Width = new GridLength(400);
            _trace.Check("inspector-user-width-is-laid-out", await WaitUntilAsync(() => Math.Abs(column.ActualWidth - 400) < .5));
            await SetInspectorCollapsedAsync(true);
            _trace.Check("inspector-collapse-returns-space-to-viewer",
                Math.Abs(column.ActualWidth - WorkspaceMetrics.FoldedWidth) < .5 && viewer.ActualWidth > collapsedViewerWidth - .5 &&
                SameContent(pages, retained) && ReferenceEquals(_host.MapPresentation, presentation) &&
                ReferenceEquals(_host.CurrentEntry, entry));
            await SetInspectorCollapsedAsync(false);
            _trace.Skip("inspector-restores-user-width-and-minimum",
                "The page keeps a width only when the person chose it on the divider (a drag or the arrow keys), which needs real input; a width set on the column follows the window again after a fold.");
            _trace.Check("inspector-restores-window-width-and-minimum",
                await WaitUntilAsync(() => Math.Abs(column.ActualWidth - openWidth) < .5) && column.MinWidth == sizes.PanelMinimum,
                Format($"width={column.ActualWidth:0.#}; expected={openWidth:0.#}; min={column.MinWidth}"));
            await SetInspectorCollapsedAsync(true);
            _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
            var pseudo = SharedStrings.Create(_localization.Language.Culture, true);
            var expandName = AutomationProperties.GetName(Require<Button>("World.InspectorPanel.Expand"));
            var foldedPages = !IsShown(pages);
            await SetInspectorCollapsedAsync(false);
            var collapseName = AutomationProperties.GetName(Require<Button>("World.InspectorPanel.Collapse"));
            await SetInspectorCollapsedAsync(true);
            // The fold button reads the panel's name; the pages keep the "World.Panels" words as their own name.
            var panelName = pseudo.GetString("World.Panel.Name");
            _trace.Check("inspector-commands-follow-display-language",
                expandName == pseudo.Format("Layout.Panel.Expand", panelName) &&
                collapseName == pseudo.Format("Layout.Panel.Collapse", panelName) &&
                AutomationProperties.GetName(pages) == pseudo.GetString("World.Panels") && foldedPages,
                Format($"expand={expandName}; collapse={collapseName}; pages={AutomationProperties.GetName(pages)}"));
            _localization.Language.SetLanguage(language);
            _host.Width = NarrowWidth;
            _host.UpdateLayout();
            // The page folds the side pane opened longest ago, so expanding the panel folds the list instead.
            InvokeInspectorCommand("Expand");
            await Task.Delay(50);
            _trace.Check("inspector-expand-folds-the-list-opened-before-it",
                await WaitUntilAsync(() => !page.IsListOpen && IsShown(pages) &&
                                           Math.Abs(listColumn.ActualWidth - WorkspaceMetrics.FoldedWidth) < .5) &&
                column.ActualWidth >= sizes.PanelMinimum - .5 && mainColumn.ActualWidth >= sizes.MainMinimum - .5 &&
                ReferenceEquals(_host.MapPresentation, presentation) && ReferenceEquals(_host.CurrentEntry, entry),
                Format($"list={listColumn.ActualWidth:0.#}; main={mainColumn.ActualWidth:0.#}; panel={column.ActualWidth:0.#}"));
            _trace.Skip("inspector-yields-when-expanded-minima-do-not-fit",
                "The page keeps the pane just expanded open and folds the one opened longest ago; the inspector yields when the list opens after it (inspector-yields-to-a-later-opened-list).");
            Invoke("World.List.Fold");
            await Task.Delay(50);
            _trace.Check("inspector-yields-to-a-later-opened-list",
                await WaitUntilAsync(() => page.IsListOpen && !IsShown(pages) &&
                                           Math.Abs(column.ActualWidth - WorkspaceMetrics.FoldedWidth) < .5) &&
                _host.IsInspectorPanelCollapsed && Find<Button>(_host, "World.InspectorPanel.Expand") is not null &&
                mainColumn.ActualWidth >= sizes.MainMinimum - .5 &&
                ReferenceEquals(_host.MapPresentation, presentation) && ReferenceEquals(_host.CurrentEntry, entry),
                Format($"list={listColumn.ActualWidth:0.#}; main={mainColumn.ActualWidth:0.#}; panel={column.ActualWidth:0.#}"));
            _host.Width = width;
            _host.UpdateLayout();
            await Task.Delay(50);
            _host.UpdateLayout();
            _trace.Check("inspector-does-not-reopen-on-window-growth",
                !IsShown(pages) && _host.IsInspectorPanelCollapsed && page.IsListOpen);
        }
        finally
        {
            _host.Width = width;
            _localization.Language.SetLanguage(language);
            _host.UpdateLayout();
            page.IsListOpen = true;
            await SetInspectorCollapsedAsync(false);
        }
    }

    /// <summary>Invokes the side panel's fold button through its real native automation peer.</summary>
    /// <param name="command">The stable Expand or Collapse action suffix, which the button carries while that is its action.</param>
    private void InvokeInspectorCommand(string command)
    {
        Invoke("World.InspectorPanel." + command);
    }

    /// <summary>Invokes an existing button through its real native automation peer.</summary>
    /// <param name="automationId">The button's automation identity.</param>
    private void Invoke(string automationId)
    {
        var button = Require<Button>(automationId);
        if (FrameworkElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke) is
            not IInvokeProvider invoke)
        {
            throw new InvalidOperationException("The button " + automationId + " has no invoke provider.");
        }
        invoke.Invoke();
    }

    /// <summary>Folds or unfolds the side panel with its button and waits for native layout, without replacing its pages.</summary>
    /// <param name="collapsed">The requested state.</param>
    /// <returns>Completion after the retained pages have left or returned to the screen.</returns>
    private async Task SetInspectorCollapsedAsync(bool collapsed)
    {
        var pages = Require<FrameworkElement>("World.Panel.Content");
        if (_host.IsInspectorPanelCollapsed != collapsed)
        {
            InvokeInspectorCommand(collapsed ? "Collapse" : "Expand");
        }
        await Task.Delay(50);
        _host.UpdateLayout();
        if (!await WaitUntilAsync(() => _host.IsInspectorPanelCollapsed == collapsed && IsShown(pages) != collapsed))
        {
            throw new InvalidOperationException("The inspector did not reach the requested collapse state.");
        }
    }

    /// <summary>Whether the side panel is folded, by the host's state and by its pages being off screen.</summary>
    /// <returns>True while folded.</returns>
    private bool IsInspectorFolded()
    {
        return _host.IsInspectorPanelCollapsed && !IsShown(Require<FrameworkElement>("World.Panel.Content"));
    }

    /// <summary>The shared Maps page the host composed when it was first loaded.</summary>
    /// <returns>The page.</returns>
    private MapWorkspace MapsPage()
    {
        return _host.Content as MapWorkspace ??
               throw new InvalidOperationException("The host has not composed the shared Maps page.");
    }

    /// <summary>Whether an element is on screen: it and every ancestor up to the host are visible.</summary>
    /// <param name="element">The element.</param>
    /// <returns>False when it, or an ancestor, is collapsed or when it is not under the host.</returns>
    private bool IsShown(DependencyObject element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: Visibility.Collapsed })
            {
                return false;
            }

            if (ReferenceEquals(current, _host))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The side panel's retained pages and their contents, in order.</summary>
    /// <param name="pages">The pages' container.</param>
    /// <returns>The pages, then each page's content.</returns>
    private static object?[] Retained(Panel pages)
    {
        return [.. pages.Children, .. pages.Children.OfType<ScrollViewer>().Select(static scroll => scroll.Content)];
    }

    /// <summary>Whether the side panel still holds the same pages with the same contents.</summary>
    /// <param name="pages">The pages' container.</param>
    /// <param name="retained">What <see cref="Retained" /> read before.</param>
    /// <returns>True when every page and content is the same instance.</returns>
    private static bool SameContent(Panel pages, object?[] retained)
    {
        return Retained(pages).SequenceEqual(retained, ReferenceEqualityComparer.Instance);
    }

    /// <summary>Searches the catalog through its text input and waits for the production debounce.</summary>
    /// <returns>The stage.</returns>
    private async Task CheckSearchAsync()
    {
        var tree = Require<TreeView>("World.Catalog.Tree");
        var search = Require<TextBox>("World.Catalog.Search");
        _trace.Skip("search-native-value-pattern",
            "TextBox implements its value pattern natively, without the managed IValueProvider surface; external UI automation is checked separately.");
        SetText(search, "level");
        var narrowed = await WaitUntilAsync(() => tree.RootNodes.Count == 1);
        var keep = narrowed && tree.RootNodes[0].Children.Count == 1 ? tree.RootNodes[0].Children[0] : null;
        _trace.Check("search-keeps-matches-and-ancestors",
            narrowed && keep is { IsExpanded: true, Children.Count: 2 } &&
            Equals(keep.Content, "Probe Keep"),
            Format($"roots={tree.RootNodes.Count}; keep={keep?.Content}; levels={keep?.Children.Count}"));
        SetText(search, "");
        _trace.Check("clearing-search-restores-catalog", await WaitUntilAsync(() => tree.RootNodes.Count == 4),
            Format($"roots={tree.RootNodes.Count}"));
    }

    /// <summary>Checks the map: label gates, marker pixels, ranked hits, selection, legend and disabled toggles.</summary>
    /// <returns>The stage.</returns>
    private async Task CheckMapAsync()
    {
        var map = _host.Map;
        var presentation = _host.MapPresentation ?? throw new InvalidOperationException("The map did not load.");
        var document = presentation.Document;
        _trace.Check("map-laid-out", await WaitUntilAsync(() => map.ViewState is not null));
        var center = new MapPoint(4096, 4096);
        map.TrySetView(center, .05);
        var atGate = CountLabels(map, document);
        map.TrySetView(center, .0501);
        var aboveGate = CountLabels(map, document);
        _trace.Check("labels-hidden-at-exactly-0.05", atGate == 0, Format($"labels={atGate}"));
        _trace.Check("labels-shown-above-0.05-within-cap", aboveGate is > 0 and <= 250, Format($"labels={aboveGate}"));

        var pixelMarker = WorldViewerProbeSource.Marker(WorldViewerProbeSource.PixelMarker);
        map.TrySetView(pixelMarker.Position, .2);
        var dot = await ReadMapPixelAsync(pixelMarker.Position);
        var expected = Blend(WorldViewerProbeSource.CategoryColors[0], 200, WorldViewerProbeSource.GroundColor);
        _trace.Check("marker-pixel-has-category-color", Near(dot, expected),
            Format($"pixel={Describe(dot)}; expected={Describe(expected)}"));

        var pairFirst = WorldViewerProbeSource.MarkerId(WorldViewerProbeSource.PairFirst);
        var pairSecond = WorldViewerProbeSource.MarkerId(WorldViewerProbeSource.PairSecond);
        var pairPoint = new MapPoint(4033, 4032);
        map.TrySetView(pairPoint, .2);
        var ranked = RankedIds(presentation, pairPoint);
        var reference = MapMarkerHitTest.Query(document, Context(pairPoint)).Select(static hit => hit.Marker.Id)
            .ToArray();
        _trace.Check("clicks-rank-like-the-hit-test",
            ranked.SequenceEqual(reference) && ranked.Length >= 2 && ranked[0] == pairFirst && ranked[1] == pairSecond,
            Format($"ranked={string.Join(',', ranked)}; reference={string.Join(',', reference)}"));
        _trace.Skip("click-cycling-and-inspection-tab",
            "Repeated clicks and the pick-to-Inspection switch need pointer input; marker automation peers arrive in S3.14.");

        var selected = _host.SelectElement(pairFirst);
        _trace.Check("selection-publishes-element-and-details",
            selected && _lastSelection is { Mode: WorldViewerMode.Map2D } selection && selection.ElementId == pairFirst &&
            selection.Details?.DisplayName == "Marker 39" && _host.SelectedElementId == pairFirst,
            Format($"selected={selected}; element={_lastSelection?.ElementId}; details={_lastSelection?.Details?.DisplayName}"));
        Select(Require<SelectorBarItem>("World.Panel.Inspection"));
        var inspected = await WaitUntilAsync(() =>
            Find<TextBlock>(_host, "MapInspection.Selection")?.Text == "Marker 39");
        _trace.Check("inspection-tab-shows-details", inspected,
            Format($"text={Find<TextBlock>(_host, "MapInspection.Selection")?.Text}"));
        Select(Require<SelectorBarItem>("World.Panel.Settings"));
        _trace.Check("settings-tab-shows-map-settings",
            await WaitUntilAsync(() => Find<CheckBox>(_host, "Map.Settings.ShowDisabled") is not null));

        var legendDoors = Require<ToggleButton>("Map.Legend.Category.doors");
        Toggle(legendDoors);
        map.TrySetView(pixelMarker.Position, .2);
        var hidden = await ReadMapPixelAsync(pixelMarker.Position);
        var hiddenRanked = RankedIds(presentation, pairPoint);
        _trace.Check("legend-toggle-hides-category",
            !map.VisibleCategories.Contains("doors") && hiddenRanked.Length == 0 &&
            Near(hidden, WorldViewerProbeSource.GroundColor),
            Format($"pixel={Describe(hidden)}; hits={hiddenRanked.Length}"));
        Toggle(legendDoors);
        _trace.Check("legend-toggle-restores-category", map.VisibleCategories.Contains("doors"));

        var disabledMarker = WorldViewerProbeSource.Marker(WorldViewerProbeSource.DisabledMarker);
        var disabledId = WorldViewerProbeSource.MarkerId(WorldViewerProbeSource.DisabledMarker);
        map.TrySetView(disabledMarker.Position, .2);
        var showDisabled = Require<CheckBox>("Map.Settings.ShowDisabled");
        var hiddenBefore = !RankedIds(presentation, disabledMarker.Position).Contains(disabledId);
        Toggle(showDisabled);
        var shownAfter = map.IncludeDisabled && RankedIds(presentation, disabledMarker.Position).Contains(disabledId);
        Toggle(showDisabled);
        _trace.Check("initially-disabled-toggle", hiddenBefore && shownAfter && !map.IncludeDisabled,
            Format($"hiddenBefore={hiddenBefore}; shownAfter={shownAfter}; include={map.IncludeDisabled}"));
    }

    /// <summary>Opens a map-only entry, a failing entry, a listing and a child level.</summary>
    /// <returns>The stage.</returns>
    private async Task CheckEntriesAsync()
    {
        var viewMode = Require<ComboBox>("World.ViewMode");
        var retiredCover = new Border();
        _host.SetSceneCover(retiredCover);
        var plain = await _host.SelectEntryAsync("plain");
        _trace.Check("scene-cover-entry-retirement-detaches", retiredCover.Parent is null &&
            Require<Border>("World.SceneCover").Child is null);
        _trace.Check("map-only-entry-hides-view-choice",
            plain && _host.CurrentEntry?.Id == "plain" && viewMode.Visibility == Visibility.Collapsed);
        var failed = await _host.SelectEntryAsync("fails");
        var status = Require<TextBlock>("World.Status");
        _trace.Check("failed-load-is-reported",
            !failed && _host.CurrentEntry?.Id == "fails" &&
            status.Text.Contains("Synthetic load failure.", StringComparison.Ordinal),
            Format($"status={status.Text}"));
        var listing = await _host.SelectEntryAsync("nowhere");
        _trace.Check("listing-entry-is-refused",
            !listing && _host.CurrentEntry?.Id == "fails" &&
            status.Text == English.Format("World.NoViews", "Unlinked Place"), Format($"status={status.Text}"));
        var level = await _host.SelectEntryAsync("keep-l1");
        _trace.Check("child-level-opens", level && _host.CurrentEntry?.Id == "keep-l1");
        _trace.Check("town-reopens", await _host.SelectEntryAsync("town") && _host.Map.Document is not null);
    }

    /// <summary>Checks failed scene status follows its view, retries, and cannot replace a new entry's map failure.</summary>
    /// <returns>The status regression stage using the real host and existing synthetic catalog.</returns>
    private async Task CheckViewStatusAsync()
    {
        const string sceneFailure = "Synthetic scene presenter failure.";
        var status = Require<TextBlock>("World.Status");
        var map = _host.MapPresentation;
        var sceneLoads = _source.SceneLoads;
        _host.SetScenePresenterFactory(_ => throw new InvalidDataException(sceneFailure));
        try
        {
            var first = _host.TrySetMode(WorldViewerMode.Scene3D);
            var firstFailed = await WaitUntilAsync(() => status.Text.Contains(sceneFailure, StringComparison.Ordinal));
            _trace.Check("scene-failure-is-reported", first && firstFailed,
                Format($"mode={_host.Mode}; status={status.Text}"));

            var back = _host.TrySetMode(WorldViewerMode.Map2D);
            _trace.Check("scene-failure-does-not-cover-valid-map",
                back && _host.Mode == WorldViewerMode.Map2D && status.Text.Length == 0 &&
                map is not null && ReferenceEquals(map, _host.MapPresentation),
                Format($"mode={_host.Mode}; status={status.Text}"));

            var retried = _host.TrySetMode(WorldViewerMode.Scene3D);
            var retryFailed = await WaitUntilAsync(() =>
                _source.SceneLoads == sceneLoads + 2 && status.Text.Contains(sceneFailure, StringComparison.Ordinal));
            _trace.Check("scene-retry-restores-current-failure", retried && retryFailed,
                Format($"loads={_source.SceneLoads - sceneLoads}; status={status.Text}"));

            var replacement = await _host.SelectEntryAsync("fails");
            _trace.Check("replacement-map-failure-replaces-scene-status",
                !replacement && _host.CurrentEntry?.Id == "fails" && _host.Mode == WorldViewerMode.Map2D &&
                status.Text.Contains("Synthetic load failure.", StringComparison.Ordinal) &&
                !status.Text.Contains(sceneFailure, StringComparison.Ordinal), Format($"status={status.Text}"));

            var restored = await _host.SelectEntryAsync("town");
            _trace.Check("successful-entry-clears-prior-view-status",
                restored && _host.MapPresentation is not null && status.Text.Length == 0,
                Format($"entry={_host.CurrentEntry?.Id}; status={status.Text}"));
        }
        finally
        {
            _host.SetScenePresenterFactory(_ => _host.Scene ?? new NativeWorldScenePresenter(_graphics));
        }
    }

    /// <summary>Switches to 3D and back, checking focus, selection, composition and walking.</summary>
    /// <returns>The stage.</returns>
    private async Task CheckSwitchAsync()
    {
        await SetInspectorCollapsedAsync(true);
        var map = _host.Map;
        _trace.Check("town-map-laid-out", await WaitUntilAsync(() => map.ViewState is not null));
        var boxElement = WorldViewerProbeSource.MarkerId(4);
        _trace.Check("box-element-selected-in-2d", _host.SelectElement(boxElement));
        var mapCenter = new MapPoint(3000, 5000);
        map.TrySetView(mapCenter, .2);
        var viewMode = Require<ComboBox>("World.ViewMode");
        _trace.Skip("view-mode-native-selection-pattern",
            "Mode changes use SelectedItem and its production handler; the ComboBoxItem framework peer does not expose SelectionItem. External selection is checked separately.");
        var switched = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Scene3D", viewMode));
        var ready = await WaitUntilAsync(() => _host.Scene is { IsReady: true } scene &&
                                               scene.CaptureCamera() is { } eye &&
                                               Math.Abs(eye.Pose.Position.X - mapCenter.X) <= 1e-3);
        var camera = _host.Scene?.CaptureCamera();
        _trace.Check("inspector-stays-collapsed-on-3d-switch", ready && IsInspectorFolded());
        _trace.Check("switch-to-3d-puts-eye-over-map-center",
            switched && ready && camera is not null && Math.Abs(camera.Pose.Position.X - mapCenter.X) <= 1e-3 &&
            Math.Abs(-camera.Pose.Position.Y - mapCenter.Y) <= 1e-3 && Math.Abs(camera.Pose.Position.Z - 600) <= 1e-3,
            Format($"switched={switched}; ready={ready}; eye={camera?.Pose.Position}; status={Require<TextBlock>("World.Status").Text}"));
        _trace.Check("successful-scene-load-has-no-prior-failure",
            ready && Require<TextBlock>("World.Status").Text.Length == 0,
            Format($"status={Require<TextBlock>("World.Status").Text}"));
        if (_host.Scene is not NativeWorldScenePresenter presenter)
            throw new InvalidOperationException("The default presenter was not adopted.");
        _trace.Check("scene-composes-nine-shared-boxes",
            presenter.PlacementCount == 9 && presenter.MissingModelCount == 0 &&
            presenter.CompositionStates == WorldSceneCompositionStates.None && _source.Content.ModelLoads == 1,
            Format($"placements={presenter.PlacementCount}; loads={_source.Content.ModelLoads}; states={presenter.CompositionStates}"));
        _trace.Check("walk-is-available", presenter.CanWalk);
        _trace.Check("document-collision-uses-no-geometry-body", presenter.WalkBody is null,
            Format($"body={presenter.WalkBody?.MaximumStepHeight}"));
        _trace.Check("document-collision-is-walked-as-given",
            presenter.WalkCollision is not null &&
            ReferenceEquals(presenter.WalkCollision, _host.ScenePresentation?.Document.Collision) &&
            presenter.GroundCoveredNodeCount == 0,
            Format($"collision={presenter.WalkCollision?.GetType().Name}; covered={presenter.GroundCoveredNodeCount}"));
        _trace.Check("selection-follows-into-3d",
            presenter.SelectedElementId == boxElement && _host.SelectedElementId == boxElement &&
            presenter.SelectedTarget is not null,
            Format($"presenter={presenter.SelectedElementId}; host={_host.SelectedElementId}"));
        _trace.Check("native-scene-presents",
            await WaitUntilAsync(() => presenter.SceneView.Snapshot.State == NativeSceneViewState.Presented),
            Format($"state={presenter.SceneView.Snapshot.State}; failure={presenter.SceneView.Snapshot.Failure?.Message}"));

        await CheckPresenterFramingAsync(presenter);
        await CheckSceneCoverAsync(presenter);

        var current = presenter.CaptureCamera() ?? throw new InvalidOperationException("The 3D camera is unbound.");
        var moved = new CameraNavigationState(new Vector3(6000, -2500, 400), new Vector3(6000, -2400, 380),
            Vector3.UnitZ, current.Lens, current.Limits);
        var applied = presenter.TryApplyCamera(moved);
        _trace.Check("camera-moves-in-3d", applied && presenter.CaptureCamera()?.Pose.Position == moved.Pose.Position,
            Format($"applied={applied}; eye={presenter.CaptureCamera()?.Pose.Position}"));
        var otherElement = WorldViewerProbeSource.MarkerId(7);
        _trace.Check("element-selected-in-3d",
            _host.SelectElement(otherElement) && presenter.SelectedElementId == otherElement);
        _trace.Check("unknown-element-rejected-in-3d", !_host.SelectElement(WorldViewerProbeSource.MarkerId(30)));

        var back = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Map2D", viewMode));
        var mapView = map.ViewState;
        _trace.Check("switch-to-2d-centers-map-on-eye",
            back && _host.Mode == WorldViewerMode.Map2D && mapView is not null &&
            Math.Abs(mapView.Center.X - 6000) <= 1e-2 && Math.Abs(mapView.Center.Y - 2500) <= 1e-2 &&
            Math.Abs(mapView.Scale - .2) <= 1e-9,
            Format($"back={back}; center={mapView?.Center}; scale={mapView?.Scale}"));
        var mapped = _host.MapPresentation?.ResolveElements() is { } elements &&
                     elements.TryGetElementId(map.SelectedTarget, out var mapElement) && mapElement == otherElement;
        _trace.Check("selection-follows-into-2d", mapped && _host.SelectedElementId == otherElement);
        _trace.Check("inspector-stays-collapsed-on-2d-return", back && IsInspectorFolded());
        await SetInspectorCollapsedAsync(false);
    }

    /// <summary>Exercises a borrowed cover without changing scene ownership, viewport sizing or native capture content.</summary>
    /// <param name="presenter">The mounted town presenter after its framing checks restored the default layout.</param>
    /// <returns>Completion after removing the cover and restoring the camera and inspector.</returns>
    private async Task CheckSceneCoverAsync(NativeWorldScenePresenter presenter)
    {
        var view = presenter.SceneView;
        var input = presenter.CameraInput ?? throw new InvalidOperationException("The cover probe requires bound camera input.");
        var original = presenter.CaptureCamera() ?? throw new InvalidOperationException("The cover probe requires a camera.");
        var before = view.Snapshot;
        var capture = view.CaptureState();
        var binding = input.BindingIdentity;
        var slot = Require<Border>("World.SceneCover");
        var ownClip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, 8192, 8192) };
        var cover = new Border
        {
            Width = 8192,
            Height = 8192,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Magenta),
            Clip = ownClip
        };
        try
        {
            _host.SetSceneCover(cover);
            _host.UpdateLayout();
            _trace.Check("scene-cover-attaches-without-rebinding",
                ReferenceEquals(slot.Child, cover) && slot.Visibility == Visibility.Visible &&
                ReferenceEquals(_host.Scene, presenter) && ReferenceEquals(view.Snapshot.Document, before.Document) &&
                view.Snapshot.RequestIdentity == before.RequestIdentity && input.BindingIdentity == binding &&
                presenter.CaptureCamera()?.Pose.Position == original.Pose.Position &&
                presenter.CaptureCamera()?.Pose.Forward == original.Pose.Forward && view.CaptureState().Width == capture.Width &&
                view.CaptureState().Height == capture.Height);
            _trace.Check("scene-cover-overflow-is-clipped-without-mutating-child",
                slot.Clip is RectangleGeometry clip && clip.Rect.Width == slot.ActualWidth &&
                clip.Rect.Height == slot.ActualHeight && slot.ActualWidth < cover.Width && slot.ActualHeight < cover.Height &&
                ReferenceEquals(cover.Clip, ownClip) && cover.IsHitTestVisible);
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(slot, 32, 32);
            var pixels = (await bitmap.GetPixelsAsync()).ToArray();
            var opaqueMagenta = pixels.Length != 0;
            for (var offset = 0; offset < pixels.Length; offset += 4)
            {
                opaqueMagenta &= pixels[offset] == 255 && pixels[offset + 1] == 0 &&
                    pixels[offset + 2] == 255 && pixels[offset + 3] == 255;
            }
            _trace.Check("scene-cover-renders-borrowed-content", opaqueMagenta);
            _host.SetSceneCover(cover);
            _trace.Check("scene-cover-same-instance-is-idempotent",
                ReferenceEquals(slot.Child, cover) && input.BindingIdentity == binding);

            var parented = new Border();
            var parent = new Grid();
            parent.Children.Add(parented);
            // The detached child collection establishes ownership even when parent getters expose no Grid wrapper.
            var logicalParentBefore = parented.Parent;
            var visualParentBefore = VisualTreeHelper.GetParent(parented);
            var ownedBefore = parent.Children.Count == 1 && parent.Children.IndexOf(parented) == 0;
            var refused = Refuses(parented);
            var logicalParentAfter = parented.Parent;
            var visualParentAfter = VisualTreeHelper.GetParent(parented);
            var ownedAfter = parent.Children.Count == 1 && parent.Children.IndexOf(parented) == 0 &&
                ReferenceEquals(logicalParentBefore, logicalParentAfter) && ReferenceEquals(visualParentBefore, visualParentAfter);
            _trace.Check("scene-cover-invalid-parent-is-atomic", ownedBefore && refused && ownedAfter,
                Format($"ownedBefore={ownedBefore}; refused={refused}; ownedAfter={ownedAfter}; children={parent.Children.Count}; ") +
                Format($"logicalParentIsGrid={ReferenceEquals(logicalParentAfter, parent)}; visualParentIsGrid={ReferenceEquals(visualParentAfter, parent)}; ") +
                Format($"coverRetained={ReferenceEquals(slot.Child, cover)}"));
            var liveRoot = MapsPage().Content as Panel
                ?? throw new InvalidOperationException("The cover probe requires the mounted Maps page's root panel.");
            var liveParent = new Grid { Width = 0, Height = 0, IsHitTestVisible = false };
            var liveChild = new Border();
            liveParent.Children.Add(liveChild);
            try
            {
                liveRoot.Children.Add(liveParent);
                var connected = await WaitUntilAsync(() => liveChild.IsLoaded && liveChild.XamlRoot is not null &&
                    (liveChild.Parent is not null || VisualTreeHelper.GetParent(liveChild) is not null));
                var liveLogicalBefore = liveChild.Parent;
                var liveVisualBefore = VisualTreeHelper.GetParent(liveChild);
                var liveOwnedBefore = liveRoot.Children.IndexOf(liveParent) >= 0 &&
                    liveParent.Children.Count == 1 && liveParent.Children.IndexOf(liveChild) == 0;
                var liveRefused = Refuses(liveChild);
                var liveOwnedAfter = liveRoot.Children.IndexOf(liveParent) >= 0 &&
                    liveParent.Children.Count == 1 && liveParent.Children.IndexOf(liveChild) == 0 &&
                    ReferenceEquals(liveLogicalBefore, liveChild.Parent) &&
                    ReferenceEquals(liveVisualBefore, VisualTreeHelper.GetParent(liveChild));
                _trace.Check("scene-cover-live-parent-is-atomic", connected && liveOwnedBefore && liveRefused &&
                    liveOwnedAfter && ReferenceEquals(slot.Child, cover),
                    Format($"connected={connected}; ownedBefore={liveOwnedBefore}; refused={liveRefused}; ownedAfter={liveOwnedAfter}; ") +
                    Format($"coverRetained={ReferenceEquals(slot.Child, cover)}"));
            }
            finally
            {
                liveRoot.Children.Remove(liveParent);
                liveParent.Children.Clear();
            }
            _trace.Check("scene-cover-self-and-ancestor-are-refused", Refuses(_host) && Refuses(_root));
            parent.Children.Clear();
            var crossThreadRefused = await Task.Run(() =>
            {
                try
                {
                    _host.SetSceneCover(parented);
                    return false;
                }
                catch (InvalidOperationException)
                {
                    return true;
                }
            });
            _trace.Check("scene-cover-requires-owning-thread", crossThreadRefused && ReferenceEquals(slot.Child, cover));

            var replacement = new Border();
            _host.SetSceneCover(replacement);
            _trace.Check("scene-cover-replacement-releases-borrowed-child", cover.Parent is null &&
                ReferenceEquals(slot.Child, replacement) && input.BindingIdentity == binding);
            _host.SetSceneCover(null);
            _trace.Check("scene-cover-null-detaches", replacement.Parent is null && slot.Child is null &&
                slot.Visibility == Visibility.Collapsed && input.BindingIdentity == binding);
            _host.SetSceneCover(cover);
            _host.SetPresentationActive(false);
            _trace.Check("scene-cover-hides-with-inactive-host", slot.Visibility == Visibility.Collapsed &&
                ReferenceEquals(slot.Child, cover));
            _host.SetPresentationActive(true);
            _trace.Check("scene-cover-restores-with-active-host", slot.Visibility == Visibility.Visible &&
                ReferenceEquals(slot.Child, cover));

            var map = _host.TrySetMode(WorldViewerMode.Map2D);
            _trace.Check("scene-cover-hides-in-2d", map && slot.Visibility == Visibility.Collapsed &&
                ReferenceEquals(slot.Child, cover));
            var scene = _host.TrySetMode(WorldViewerMode.Scene3D);
            _trace.Check("scene-cover-restores-in-3d", scene && slot.Visibility == Visibility.Visible &&
                ReferenceEquals(slot.Child, cover) && ReferenceEquals(_host.Scene, presenter) &&
                ReferenceEquals(presenter.CameraInput, input));
            await SetInspectorCollapsedAsync(false);
            Select(Require<SelectorBarItem>("World.Panel.Inspection"));
            Select(Require<SelectorBarItem>("World.Panel.Settings"));
            await SetInspectorCollapsedAsync(true);
            _trace.Check("scene-cover-survives-inspector-and-settings", ReferenceEquals(slot.Child, cover) &&
                slot.Visibility == Visibility.Visible && ReferenceEquals(_host.Scene, presenter));

            var moved = new CameraNavigationState(original.Pose.Position + new Vector3(32, 0, 0),
                original.Pivot + new Vector3(32, 0, 0), original.Pose.Up, original.Lens, original.Limits);
            var generation = view.Snapshot.PresentationGeneration;
            var applied = presenter.TryApplyCamera(moved);
            var acknowledged = await WaitUntilAsync(() => view.Snapshot is
            { CanCapture: true, IsSourceCurrent: true, PresentedCamera: { } camera } snapshot &&
                snapshot.PresentationGeneration > generation && snapshot.SampleRevision == snapshot.PresentedRevision &&
                camera.Pose.Position == moved.Pose.Position);
            _trace.Check("scene-cover-keeps-native-navigation-live", applied && acknowledged &&
                ReferenceEquals(slot.Child, cover) && ReferenceEquals(presenter.CameraInput, input) && input.IsBound);
            if (!applied || !acknowledged)
            {
                throw new InvalidOperationException("The covered scene did not acknowledge its updated camera.");
            }
            var native = view.CaptureFrame();
            var nativePixels = native.Pixels.Span;
            var underlyingScene = false;
            for (var offset = 0; offset < nativePixels.Length; offset += 4)
            {
                if (nativePixels[offset] != 255 || nativePixels[offset + 1] != 0 || nativePixels[offset + 2] != 255)
                {
                    underlyingScene = true;
                    break;
                }
            }
            _trace.Check("scene-cover-is-not-native-capture-content", underlyingScene &&
                native.Width == capture.Width && native.Height == capture.Height &&
                view.CaptureState().Camera.Position == moved.Pose.Position);
        }
        finally
        {
            _host.SetSceneCover(null);
            _host.SetPresentationActive(true);
            _host.TrySetMode(WorldViewerMode.Scene3D);
            await SetInspectorCollapsedAsync(true);
            var restored = presenter.TryApplyCamera(original);
            _trace.Check("scene-cover-restores-probe-state", restored && await WaitUntilAsync(() =>
                view.Snapshot is { CanCapture: true, PresentedCamera: { } camera } && camera.Pose.Position == original.Pose.Position &&
                Vector3.DistanceSquared(camera.Pose.Forward, original.Pose.Forward) < 1e-10f) &&
                cover.Parent is null && slot.Child is null);
        }

        bool Refuses(FrameworkElement invalid)
        {
            try
            {
                _host.SetSceneCover(invalid);
                return false;
            }
            catch (ArgumentException)
            {
                return ReferenceEquals(slot.Child, cover);
            }
        }
    }

    /// <summary>Exercises opt-in framing, actual viewport resize and retained Walk navigation on the town's real ground.</summary>
    /// <param name="presenter">The mounted default presenter already showing the town.</param>
    /// <returns>Completion after restoring its original layout, camera and mode.</returns>
    private async Task CheckPresenterFramingAsync(NativeWorldScenePresenter presenter)
    {
        var view = presenter.SceneView;
        var original = presenter.CaptureCamera() ?? throw new InvalidOperationException("The town camera is unbound.");
        var input = presenter.CameraInput ?? throw new InvalidOperationException("The town input is unbound.");
        var mode = input.Mode;
        var width = view.Width;
        var height = view.Height;
        var actualWidth = view.ActualWidth;
        var actualHeight = view.ActualHeight;
        var document = presenter.Presentation!.Document;
        var collision = presenter.WalkCollision ?? throw new InvalidOperationException("The town has no collision.");
        var source = view.Snapshot;
        var loads = _source.Content.ModelLoads;
        var selection = presenter.SelectedElementId;
        try
        {
            if (!_trace.Check("framing-default-opt-out", !presenter.UsePreferredAspectRatio && document.PreferredAspectRatio == 1))
            {
                throw new InvalidOperationException("The town must declare square framing without enabling it.");
            }
            // Resize the actual mounted viewport through layout, without changing Windows display settings.
            view.Width = 560;
            view.Height = 360;
            var baseline = await CheckFramingFrameAsync(presenter, "framing-default", null, 560, 360,
                source.PresentationGeneration, original.Pose.Position);
            var motion = WorldSceneCameraPlan.CreateMotionOptions(document, document.WorldUp);
            var floor = collision.SampleGround(original.Pose.Position, document.WorldUp, CancellationToken.None)
                ?? throw new InvalidOperationException("The town ground did not answer the walk query.");
            var offset = document.WorldUp * (floor + motion.EyeHeight - Vector3.Dot(original.Pose.Position, document.WorldUp));
            var seated = new CameraNavigationState(original.Pose.Position + offset, original.Pivot + offset,
                document.WorldUp, original.Lens, original.Limits);
            if (!presenter.TryApplyCamera(seated))
            {
                throw new InvalidOperationException("The grounded camera was refused.");
            }
            input.SetMode(CameraMotionMode.Walk);
            var binding = input.BindingIdentity;
            if (!presenter.SetUsePreferredAspectRatio(true))
            {
                throw new InvalidOperationException("Source framing was refused.");
            }
            _trace.Check("framing-toggle-retains-walk", ReferenceEquals(input, presenter.CameraInput) && input.IsBound &&
                input.BindingIdentity > binding && input.Mode == CameraMotionMode.Walk && presenter.CanWalk &&
                ReferenceEquals(collision, presenter.WalkCollision) && presenter.CaptureCamera()?.Pose.Position == seated.Pose.Position);
            var contained = await CheckFramingFrameAsync(presenter, "framing-contained", 1, 560, 360,
                baseline.PresentationGeneration, seated.Pose.Position);
            view.Width = 360;
            view.Height = 560;
            var resized = await CheckFramingFrameAsync(presenter, "framing-resized", 1, 360, 560,
                contained.PresentationGeneration, seated.Pose.Position);
            _trace.Check("framing-resize-retains-walk", input.IsBound && input.Mode == CameraMotionMode.Walk &&
                presenter.CanWalk && ReferenceEquals(collision, presenter.WalkCollision));

            var current = presenter.CaptureCamera() ?? throw new InvalidOperationException("Resize lost the camera.");
            var moved = new CameraNavigationState(current.Pose.Position + Vector3.UnitX * 32,
                current.Pivot + Vector3.UnitX * 32, document.WorldUp, current.Lens, current.Limits);
            binding = input.BindingIdentity;
            // Observe only this synchronous probe command; production camera behavior and rollback remain unchanged.
            var commandThread = Environment.CurrentManagedThreadId;
            var commandFailures = new List<Exception>(8);
            EventHandler<System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs> observe = (_, args) =>
            {
                if (Environment.CurrentManagedThreadId == commandThread && commandFailures.Count < 8)
                {
                    commandFailures.Add(args.Exception);
                }
            };
            bool applied;
            AppDomain.CurrentDomain.FirstChanceException += observe;
            try
            {
                applied = presenter.TryApplyCamera(moved);
            }
            finally
            {
                AppDomain.CurrentDomain.FirstChanceException -= observe;
            }
            if (!applied)
            {
                throw new InvalidOperationException(
                    Format($"Navigation after the toggle was refused; binding={binding}->{input.BindingIdentity}; bound={input.IsBound}; inputFailure={input.Failure}; presenterFailure={presenter.Failure}; state={view.Snapshot.State}."),
                    new AggregateException(commandFailures));
            }
            var navigated = await CheckFramingFrameAsync(presenter, "framing-navigated", 1, 360, 560,
                resized.PresentationGeneration, moved.Pose.Position);
            _trace.Check("framing-navigation-retains-walk", input.IsBound && input.BindingIdentity > binding &&
                input.Mode == CameraMotionMode.Walk && presenter.CanWalk && ReferenceEquals(collision, presenter.WalkCollision));
            binding = input.BindingIdentity;
            if (!presenter.SetUsePreferredAspectRatio(false))
            {
                throw new InvalidOperationException("Full framing was refused.");
            }
            var full = await CheckFramingFrameAsync(presenter, "framing-restored-full", null, 360, 560,
                navigated.PresentationGeneration, moved.Pose.Position);
            _trace.Check("framing-toggle-back-retains-walk", !presenter.UsePreferredAspectRatio && input.IsBound &&
                input.BindingIdentity > binding && input.Mode == CameraMotionMode.Walk && presenter.CanWalk &&
                ReferenceEquals(collision, presenter.WalkCollision));
            _trace.Check("framing-retains-source-selection-and-clock", full.RequestIdentity == source.RequestIdentity &&
                ReferenceEquals(full.Document, source.Document) && full.SampleRevision == source.SampleRevision &&
                full.Position == source.Position && full.PresentationTimeSeconds == source.PresentationTimeSeconds &&
                full.IsPlaying == source.IsPlaying && _source.Content.ModelLoads == loads && presenter.SelectedElementId == selection &&
                ReferenceEquals(full.PresentedCamera?.Lens, original.Lens));
        }
        finally
        {
            var generation = view.Snapshot.PresentationGeneration;
            presenter.SetUsePreferredAspectRatio(false);
            view.Width = width;
            view.Height = height;
            presenter.CameraInput?.SetMode(mode);
            var restored = presenter.TryApplyCamera(original);
            var ready = await WaitUntilAsync(() => view.Snapshot is { CanCapture: true, PresentedCamera: { } camera } &&
                view.Snapshot.PresentationGeneration > generation && camera.Pose.Position == original.Pose.Position &&
                Math.Abs(view.ActualWidth - actualWidth) < .01 && Math.Abs(view.ActualHeight - actualHeight) < .01 &&
                view.CaptureState().PreferredAspectRatio is null);
            _trace.Check("framing-restores-probe-state", restored && ready && presenter.CameraInput?.Mode == mode &&
                view.Width.Equals(width) && view.Height.Equals(height) && ReferenceEquals(collision, presenter.WalkCollision));
        }
    }

    /// <summary>Captures only a new acknowledged native generation with the requested layout, framing and camera.</summary>
    /// <param name="presenter">The mounted presenter.</param><param name="phase">Receipt check prefix.</param>
    /// <param name="aspect">The expected optional source aspect.</param>
    /// <param name="widthDip">Requested viewport width in DIPs.</param><param name="heightDip">Requested viewport height in DIPs.</param>
    /// <param name="afterGeneration">The old generation, which cannot satisfy this check.</param>
    /// <param name="eye">The expected acknowledged camera position.</param>
    /// <returns>The snapshot paired with the checked actual image.</returns>
    private async Task<NativeSceneViewSnapshot> CheckFramingFrameAsync(NativeWorldScenePresenter presenter, string phase,
        double? aspect, double widthDip, double heightDip, long afterGeneration, Vector3 eye)
    {
        var view = presenter.SceneView;
        if (view.Content is not NativeViewport viewport)
        {
            throw new InvalidOperationException("The native viewport is not mounted.");
        }
        var panel = viewport.Panel;
        NativeSceneViewSnapshot? observed = null;
        SceneCaptureState? state = null;
        DecodedImage? image = null;
        var ready = await WaitUntilAsync(() =>
        {
            var before = view.Snapshot;
            if (!before.CanCapture || !before.IsSourceCurrent || before.PresentedCamera is not { } camera ||
                before.PresentationGeneration <= afterGeneration || before.PresentationGeneration != viewport.Session?.Generation ||
                before.SampleRevision != before.PresentedRevision || camera.Pose.Position != eye ||
                Math.Abs(panel.ActualWidth - widthDip) > .01 || Math.Abs(panel.ActualHeight - heightDip) > .01)
            {
                return false;
            }
            try
            {
                var captured = view.CaptureState();
                if (captured.PreferredAspectRatio != aspect || captured.Width != Math.Round(panel.ActualWidth * panel.CompositionScaleX) ||
                    captured.Height != Math.Round(panel.ActualHeight * panel.CompositionScaleY))
                {
                    return false;
                }
                var framing = SceneViewportFraming.Resolve((uint)captured.Width, (uint)captured.Height, aspect);
                if (camera.AspectRatio != framing.AspectRatio)
                {
                    return false;
                }
                var pixels = view.CaptureFrame();
                var after = view.Snapshot;
                if (!after.CanCapture || after.PresentationGeneration != before.PresentationGeneration ||
                    after.RequestIdentity != before.RequestIdentity || after.PresentedRevision != before.PresentedRevision ||
                    after.PresentationGeneration != viewport.Session?.Generation || pixels.Width != captured.Width ||
                    pixels.Height != captured.Height)
                {
                    return false;
                }
                state = captured;
                image = pixels;
                observed = after;
                return true;
            }
            catch (InvalidOperationException)
            {
                // Busy or invalidated frames never become evidence.
                return false;
            }
        });
        if (!_trace.Check(phase + "-current-frame", ready,
                Format($"generation={observed?.PresentationGeneration}; after={afterGeneration}; size={state?.Width}x{state?.Height}; scale={panel.CompositionScaleX},{panel.CompositionScaleY}")) ||
            state is null || image is null || observed is null)
        {
            throw new InvalidOperationException("No current frame satisfied " + phase + ".");
        }
        var content = SceneViewportFraming.Resolve((uint)state.Width, (uint)state.Height, aspect);
        var badBars = 0;
        var colored = 0;
        var pixelsSpan = image.Pixels.Span;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var offset = (y * image.Width + x) * 4;
                var black = pixelsSpan[offset] == 0 && pixelsSpan[offset + 1] == 0 && pixelsSpan[offset + 2] == 0;
                if (x < content.X || x >= content.X + content.Width || y < content.Y || y >= content.Y + content.Height)
                {
                    if (!black || pixelsSpan[offset + 3] != 255)
                    {
                        badBars++;
                    }
                }
                else if (!black)
                {
                    colored++;
                }
            }
        }
        _trace.Check(phase + "-pixels", badBars == 0 && colored > 0 && content.IsFullSurface == (aspect is null),
            Format($"rect={content.X},{content.Y},{content.Width},{content.Height}; badBars={badBars}; colored={colored}"));
        var column = content.X + content.Width / 2;
        var row = content.Y + content.Height / 2;
        var mapped = content.TryGetPixel((column + .5) / image.Width * panel.ActualWidth,
            (row + .5) / image.Height * panel.ActualHeight, panel.ActualWidth, panel.ActualHeight, out var actualColumn, out var actualRow);
        var barRejected = content.IsFullSurface || !content.TryGetPixel(
            (content.X > 0 ? content.X * .5 : column + .5) / image.Width * panel.ActualWidth,
            (content.Y > 0 ? content.Y * .5 : row + .5) / image.Height * panel.ActualHeight,
            panel.ActualWidth, panel.ActualHeight, out _, out _);
        _trace.Check(phase + "-dip-pixel-mapping", mapped && actualColumn == column && actualRow == row && barRejected,
            Format($"expected={column},{row}; actual={actualColumn},{actualRow}; barRejected={barRejected}"));
        return observed;
    }

    /// <summary>
    ///     Opens the keep's scene, whose layered model declares a default-off terrain set and an exclusive group and
    ///     keeps its ground slab's source forms, and checks that the world view lowers the sets (every set drawn, the
    ///     group at its default-on alternative) and the source forms, records and notes both lowerings, and draws the
    ///     terrain and the default alternative but not the other alternative, by reading pixels back from the native
    ///     frame; then returns to the map.
    /// </summary>
    /// <returns>The stage.</returns>
    private async Task CheckLayerSetsAsync()
    {
        var opened = await _host.SelectEntryAsync(WorldViewerProbeSource.LayeredEntryId);
        var viewMode = Require<ComboBox>("World.ViewMode");
        var switched = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Scene3D", viewMode));
        var ready = await WaitUntilAsync(() => _host.Scene is { IsReady: true });
        if (_host.Scene is not NativeWorldScenePresenter presenter)
            throw new InvalidOperationException("The default presenter was not adopted for the keep.");
        var presented = await WaitUntilAsync(() =>
            presenter.SceneView.Snapshot.State == NativeSceneViewState.Presented);
        var status = Require<TextBlock>("World.Status");
        _trace.Check("layered-scene-presents",
            opened && switched && ready && presented && presenter.PlacementCount == 10 &&
            presenter.MissingModelCount == 0 && status.Text.Length == 0,
            Format(
                $"opened={opened}; switched={switched}; ready={ready}; state={presenter.SceneView.Snapshot.State}; placements={presenter.PlacementCount}; missing={presenter.MissingModelCount}; status={status.Text}; failure={presenter.SceneView.Snapshot.Failure?.Message}"));

        _trace.Check("geometry-collision-walks-with-the-document-body",
            presenter.CanWalk && ReferenceEquals(presenter.WalkBody, WorldViewerProbeSource.LayeredWalkBody),
            Format($"canWalk={presenter.CanWalk}; step={presenter.WalkBody?.MaximumStepHeight}; radius={presenter.WalkBody?.Radius}"));

        var lowering = presenter.LayerLowerings.Count == 1 ? presenter.LayerLowerings[0] : null;
        var decisions = lowering?.Sets.Select(static set => set.Id + (set.IsDrawn ? ":drawn" : ":hidden")).ToArray() ??
                        [];
        _trace.Check("layer-sets-lowered-with-world-policy",
            lowering is { IsLowered: true, SetCount: 4, DrawnSetCount: 3, HiddenSetCount: 1, HiddenNodeCount: 1 } &&
            lowering.ModelKey == WorldViewerProbeContent.LayeredKey && lowering.Document.LayerSets.Count == 0 &&
            lowering.MultipleDefaultGroups.Count == 0 && lowering.UndecidedGroups.Count == 0 &&
            decisions.SequenceEqual(ExpectedLayerDecisions, StringComparer.Ordinal),
            Format($"lowerings={presenter.LayerLowerings.Count}; decisions={string.Join(',', decisions)}"));
        var nodes = lowering?.Document.Nodes;
        _trace.Check("terrain-and-default-alternative-visible-other-alternative-hidden",
            nodes is not null && nodes[WorldViewerProbeContent.LayeredGroundNode].Visible &&
            nodes[WorldViewerProbeContent.LayeredVariantANode].Visible &&
            !nodes[WorldViewerProbeContent.LayeredVariantBNode].Visible &&
            nodes[WorldViewerProbeContent.LayeredVariantBNode].MeshIndex is null &&
            nodes[WorldViewerProbeContent.LayeredBodyNode].Visible);
        var layerNote = presenter.Notes.FirstOrDefault(static candidate => candidate.Key == "WorldScene.LayersLowered");
        var layerText = layerNote?.Render(English) ?? "";
        _trace.Check("layer-lowering-in-notes",
            layerNote is { Kind: WorldSceneNoteKind.Information } && layerNote.Arguments.SequenceEqual(LayerNoteArguments) &&
            layerText.Contains("4 source layer sets were lowered", StringComparison.Ordinal) &&
            layerText.Contains("3 drawn in full, 1 non-default alternatives hidden", StringComparison.Ordinal),
            Format($"note={layerText}"));
        _trace.Check("notes-not-drawn-over-scene", Find<TextBlock>(_host, "WorldScene.Note") is null);
        _trace.Check("information-notes-not-in-status",
            status.Text.Length == 0 && presenter.Notes.Count == 2 &&
            presenter.Notes.All(static candidate => candidate.Kind == WorldSceneNoteKind.Information),
            Format($"status={status.Text}; notes={presenter.Notes.Count}"));

        var source = presenter.SourceLowerings.Count == 1 ? presenter.SourceLowerings[0] : null;
        _trace.Check("source-forms-lowered",
            source is
            {
                IsLowered: true, LoweredPrimitiveCount: 1, FaceListCount: 1, PointIndexCount: 1, AttributeStreamCount: 1,
                NormalProvenanceCount: 1, RenormalizedNormalCount: 4, LoweredImageCount: 1, MergedSamplerCount: 1
            } && source.ModelKey == WorldViewerProbeContent.LayeredKey && source.Document.Images[0].Source is null &&
            source.Document.Samplers.Count == 1 && source.Document.Materials[1].Texture?.SamplerIndex == 0 &&
            source.ExtrasCharacterCount == WorldViewerProbeContent.LayeredExtras.Length &&
            source.Document.ExtrasJson is null,
            Format(
                $"lowerings={presenter.SourceLowerings.Count}; primitives={source?.LoweredPrimitiveCount}; normals={source?.RenormalizedNormalCount}; images={source?.LoweredImageCount}; samplers={source?.MergedSamplerCount}; extras={source?.ExtrasCharacterCount}"));
        var sourceNote = presenter.Notes.FirstOrDefault(static candidate => candidate.Key == "WorldScene.SourcesLowered");
        var sourceText = sourceNote?.Render(English) ?? "";
        _trace.Check("source-lowering-in-notes",
            sourceNote is { Kind: WorldSceneNoteKind.Information } && sourceNote.Arguments.SequenceEqual(SourceNoteArguments) &&
            sourceText.Contains("Source forms were lowered to what is drawn: 1 primitives", StringComparison.Ordinal) &&
            sourceText.Contains("4 vertex normals rescaled to unit length", StringComparison.Ordinal) &&
            sourceText.Contains(", 1 images (drawn from the PNG each model carries)", StringComparison.Ordinal) &&
            sourceText.Contains("and 1 samplers (merged into an earlier sampler of equal value)", StringComparison.Ordinal),
            Format($"note={sourceText}"));

        var terrain = await ReadScenePixelAsync(presenter,
            WorldViewerProbeSource.LayeredScenePoint(new Vector3(0, WorldViewerProbeContent.GroundExtent - 2, -1)));
        _trace.Check("terrain-layer-is-drawn", Dominant(terrain, 1), Format($"pixel={Describe(terrain)}"));
        var shown = await ReadScenePixelAsync(presenter,
            WorldViewerProbeSource.LayeredScenePoint(new Vector3(WorldViewerProbeContent.VariantOffset, 0, 0)));
        _trace.Check("default-alternative-is-drawn", Dominant(shown, 0), Format($"pixel={Describe(shown)}"));
        var hidden = await ReadScenePixelAsync(presenter,
            WorldViewerProbeSource.LayeredScenePoint(new Vector3(-WorldViewerProbeContent.VariantOffset, 0, 0)));
        _trace.Check("hidden-alternative-is-not-drawn", Dominant(hidden, 1) && !Dominant(hidden, 2),
            Format($"pixel={Describe(hidden)}"));

        await CheckDisplaySettingsAsync(presenter);
        var display = SharedStrings.Create(_localization.Language.Culture, _localization.Language.IsPseudoLocalized);
        await WorldViewerProbeSceneSampling.CheckPresenterFilteringNotesAsync(presenter, _trace,
            note => status.Text == (note?.Render(display) ?? ""));
        await WorldViewerProbeSceneSampling.CheckPresenterNativeClearAsync(presenter, _trace);

        // The two sampling controls swap foreign scenes into the host's own presenter and end by clearing it, which the
        // host does not see: it still holds the keep as presented. Put the keep back, so the later ground-composition
        // stage finds it shown (since 0040d123 it found the presenter empty).
        var keep = _host.ScenePresentation;
        var restored = keep is not null && await presenter.SetPresentationAsync(keep, CancellationToken.None) &&
                       await WaitUntilAsync(() => presenter is { IsReady: true, IsPreparing: false } &&
                                                  ReferenceEquals(presenter.Presentation, keep));

        var back = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Map2D", viewMode));
        _trace.Check("layered-scene-returns-to-map", restored && back && _host.Mode == WorldViewerMode.Map2D,
            Format($"restored={restored}; back={back}; mode={_host.Mode}"));
    }

    /// <summary>
    ///     On the layered scene, the presenter's display settings: the settings panel lists the terrain set (a set without
    ///     alternatives, so the exclusive group's sets are not listed, and with members, so the empty ceiling set is not
    ///     listed) and the faithful texture filtering switch, both named;
    ///     turning the terrain off recomposes the scene with the set hidden and recorded as turned off, restores the camera
    ///     and stops drawing the ground, and turning it on draws it again (the control); faithful filtering presents every
    ///     composed sampler point sampled where the authored ones were not, keeps the camera, and turning it off restores the
    ///     authored filters.
    /// </summary>
    /// <param name="presenter">The ready presenter showing the keep.</param>
    /// <returns>The stage.</returns>
    private async Task CheckDisplaySettingsAsync(NativeWorldScenePresenter presenter)
    {
        var terrainId = WorldViewerProbeContent.TerrainSetId;
        var terrain = Find<CheckBox>(_host, "WorldScene.Layer." + terrainId);
        var alternative = Find<CheckBox>(_host, "WorldScene.Layer." + WorldViewerProbeContent.VariantASetId);
        var empty = Find<CheckBox>(_host, "WorldScene.Layer." + WorldViewerProbeContent.EmptySetId);
        var filtering = Find<ToggleSwitch>(_host, "WorldScene.PointSampling");
        var distant = Find<ToggleSwitch>(_host, "WorldScene.DistantFiltering");
        _trace.Check("distant-filtering-default-is-listed-and-named", distant is { IsOn: true, IsEnabled: true } &&
            !string.IsNullOrWhiteSpace(AutomationProperties.GetName(distant)) &&
            presenter.SceneView.Snapshot.DisplayFiltering?.Filtering.FiltersDistance == true);
        _trace.Check("display-settings-listed-and-named",
            terrain is { IsChecked: true, IsEnabled: true } && alternative is null && empty is null &&
            filtering is { IsOn: false, IsEnabled: true } &&
            !string.IsNullOrWhiteSpace(AutomationProperties.GetName(terrain)) &&
            !string.IsNullOrWhiteSpace(AutomationProperties.GetName(filtering)),
            Format($"terrain={terrain?.IsChecked}; alternativeListed={alternative is not null}; emptyListed={empty is not null}; filtering={filtering?.IsOn}"));

        var camera = presenter.CaptureCamera() ?? throw new InvalidOperationException("The 3D camera is unbound.");
        var notesBefore = presenter.Notes;
        var off = await presenter.SetLayerSetVisibleAsync(terrainId, false);
        var offReady = await WaitForRecompositionAsync(presenter, camera.Pose.Position);
        var lowering = presenter.LayerLowerings.Count == 1 ? presenter.LayerLowerings[0] : null;
        var turnedOff = Find<CheckBox>(_host, "WorldScene.Layer." + terrainId);
        var layerText = presenter.Notes.FirstOrDefault(static candidate => candidate.Key == "WorldScene.LayersLowered")
            ?.Render(English) ?? "";
        _trace.Check("terrain-turned-off-recomposes-and-keeps-camera",
            off && offReady && lowering is { ViewerHiddenSetCount: 1, HiddenSetCount: 2 } &&
            lowering.Sets[0].IsViewerHidden && !lowering.Sets[0].IsDrawn &&
            !lowering.Document.Nodes[WorldViewerProbeContent.LayeredGroundNode].Visible &&
            presenter.HiddenLayerSets.Contains(terrainId) && turnedOff is { IsChecked: false } &&
            !ReferenceEquals(presenter.Notes, notesBefore) &&
            layerText.Contains("2 drawn in full, 1 non-default alternatives hidden, 1 turned off under Layers",
                StringComparison.Ordinal),
            Format($"off={off}; ready={offReady}; viewerHidden={lowering?.ViewerHiddenSetCount}; eye={presenter.CaptureCamera()?.Pose.Position}; note={layerText}"));
        var ground = WorldViewerProbeSource.LayeredScenePoint(new Vector3(0, WorldViewerProbeContent.GroundExtent - 2, -1));
        var withoutGround = await ReadScenePixelAsync(presenter, ground);
        _trace.Check("turned-off-terrain-is-not-drawn", withoutGround is not null && !Dominant(withoutGround, 1),
            Format($"pixel={Describe(withoutGround)}"));

        camera = presenter.CaptureCamera() ?? throw new InvalidOperationException("The 3D camera is unbound.");
        var on = await presenter.SetLayerSetVisibleAsync(terrainId, true);
        var onReady = await WaitForRecompositionAsync(presenter, camera.Pose.Position);
        var withGround = await ReadScenePixelAsync(presenter, ground);
        _trace.Check("turned-on-terrain-is-drawn-again",
            on && onReady && presenter.HiddenLayerSets.Count == 0 && Dominant(withGround, 1) &&
            presenter.LayerLowerings is [{ ViewerHiddenSetCount: 0 }],
            Format($"on={on}; ready={onReady}; pixel={Describe(withGround)}"));

        var authored = presenter.SceneView.Snapshot.Document?.Samplers.ToArray() ?? [];
        camera = presenter.CaptureCamera() ?? throw new InvalidOperationException("The 3D camera is unbound.");
        var faithful = await presenter.SetPointSampledTexturesAsync(true);
        var faithfulReady = await WaitForRecompositionAsync(presenter, camera.Pose.Position);
        var pointed = presenter.SceneView.Snapshot.Document?.Samplers.ToArray() ?? [];
        var switchOn = Find<ToggleSwitch>(_host, "WorldScene.PointSampling");
        _trace.Check("faithful-filtering-point-samples-and-keeps-camera",
            faithful && faithfulReady && presenter.PointSampledTextures && switchOn is { IsOn: true } &&
            authored.Length > 0 && authored.Any(static sampler => !WorldSceneTextureFiltering.IsPointSampled(sampler)) &&
            pointed.Length > 0 && pointed.All(WorldSceneTextureFiltering.IsPointSampled),
            Format($"faithful={faithful}; ready={faithfulReady}; authored={string.Join(',', authored.Select(static sampler => sampler.MinFilter + "/" + sampler.MagFilter))}; shown={string.Join(',', pointed.Select(static sampler => sampler.MinFilter + "/" + sampler.MagFilter))}"));

        camera = presenter.CaptureCamera() ?? throw new InvalidOperationException("The 3D camera is unbound.");
        var smooth = await presenter.SetPointSampledTexturesAsync(false);
        var smoothReady = await WaitForRecompositionAsync(presenter, camera.Pose.Position);
        var restored = presenter.SceneView.Snapshot.Document?.Samplers.ToArray() ?? [];
        _trace.Check("faithful-filtering-off-restores-authored-filters",
            smooth && smoothReady && !presenter.PointSampledTextures && restored.SequenceEqual(authored),
            Format($"smooth={smooth}; ready={smoothReady}; shown={string.Join(',', restored.Select(static sampler => sampler.MinFilter + "/" + sampler.MagFilter))}"));

        camera = presenter.CaptureCamera() ?? throw new InvalidOperationException("The 3D camera is unbound.");
        var distanceOff = await presenter.SetFilterDistantTexturesAsync(false);
        var distanceOffReady = await WaitForRecompositionAsync(presenter, camera.Pose.Position);
        _trace.Check("distant-filtering-off-retains-camera-and-declared-samplers", distanceOff && distanceOffReady &&
            !presenter.FilterDistantTextures && presenter.SceneView.Snapshot.DisplayFiltering is null &&
            presenter.SceneView.Snapshot.Document?.Samplers.SequenceEqual(authored) == true);
        var distanceOn = await presenter.SetFilterDistantTexturesAsync(true);
        var distanceOnReady = await WaitForRecompositionAsync(presenter, camera.Pose.Position);
        _trace.Check("distant-filtering-on-restores-policy-without-document-mutation", distanceOn && distanceOnReady &&
            presenter.FilterDistantTextures && presenter.SceneView.Snapshot.DisplayFiltering?.Filtering.FiltersDistance == true &&
            presenter.SceneView.Snapshot.Document?.Samplers.SequenceEqual(authored) == true);
    }

    /// <summary>Waits until a display change's recomposed scene has presented and its camera is back where it was.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <param name="eye">The eye position before the change.</param>
    /// <returns>True when the scene presented with the eye restored within the deadline.</returns>
    private static Task<bool> WaitForRecompositionAsync(NativeWorldScenePresenter presenter, Vector3 eye)
    {
        return WaitUntilAsync(() => presenter is { IsReady: true, IsPreparing: false } &&
                                    presenter.SceneView.Snapshot.State == NativeSceneViewState.Presented &&
                                    presenter.CaptureCamera() is { } camera &&
                                    Vector3.Distance(camera.Pose.Position, eye) <= 1e-3f);
    }

    /// <summary>
    ///     Walks the keep composed with a ground collision source (plan slice B13). Control first: the keep's own geometry
    ///     walk stands on its terrain slab. The keep is then presented again declaring a flat ground source 24 units below
    ///     the slab over its <c>scene.terrain</c> set, and the presenter must cover exactly the slab's node and leave it out
    ///     of the native geometry collision (no geometry floor over the slab, where the composition takes the source's
    ///     floor), keep the uncovered body cube walkable (its top, within the step, wins over the source), and stop a walk
    ///     at the cube standing on the slab, through the native filter on the presented scene's node indices. The keep's
    ///     own presentation is restored, walking its geometry alone again, and the view returns to the map.
    /// </summary>
    /// <returns>The stage.</returns>
    /// <remarks>
    ///     The derived presentation is handed to the presenter directly (a public member); the host keeps the keep's own,
    ///     which shares its frame, so focus and selection are unaffected. Collision queries run synchronously on the UI
    ///     thread against the presented scene, as walking does.
    /// </remarks>
    private async Task CheckGroundCompositionAsync()
    {
        const float below = 24;
        var opened = await _host.SelectEntryAsync(WorldViewerProbeSource.LayeredEntryId);
        var viewMode = Require<ComboBox>("World.ViewMode");
        var switched = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Scene3D", viewMode));
        var ready = await WaitUntilAsync(() => _host.Scene is { IsReady: true });
        if (_host.Scene is not NativeWorldScenePresenter presenter || presenter.Presentation is not { } keep)
        {
            // Name the step that fell short, so a failing run says why without a second, traced run.
            throw new InvalidOperationException(Format(
                $"The default presenter did not show the keep: opened={opened}; switched={switched}; ready={ready}; scene={_host.Scene?.GetType().Name ?? "none"}; presentation={(_host.Scene as NativeWorldScenePresenter)?.Presentation is not null}; preparing={_host.Scene?.IsPreparing}; failure={_host.Scene?.Failure?.GetType().Name}: {_host.Scene?.Failure?.Message}."));
        }

        var token = CancellationToken.None;
        var up = Vector3.UnitZ;
        var body = WorldViewerProbeSource.LayeredWalkBody;
        // On the slab, 288 units south of the body cube; on the cube's top, 28 below it (within the 40-unit step); on the
        // slab west of the cube, standing on the source 24 below the slab.
        var slabEye = WorldViewerProbeSource.LayeredScenePoint(new Vector3(0, -4.5f, -1)) + up * body.EyeHeight;
        var cubeTop = WorldViewerProbeSource.LayeredScenePoint(Vector3.UnitZ).Z;
        var topEye = WorldViewerProbeSource.LayeredScenePoint(Vector3.UnitZ) + up * (body.EyeHeight - 28);
        var walkEye = WorldViewerProbeSource.LayeredScenePoint(new Vector3(-5.4375f, 0, -1)) +
                      up * (body.EyeHeight - below);

        var own = presenter.WalkCollision;
        var ownFloor = own?.SampleGround(slabEye, up, token);
        _trace.Check("geometry-walk-stands-on-the-terrain-slab",
            opened && switched && ready && own is not null and not CompositeCameraCollisionProvider &&
            presenter.GroundCoveredNodeCount == 0 && ownFloor is { } floor && Math.Abs(floor) <= 1e-3f,
            Format($"opened={opened}; switched={switched}; ready={ready}; collision={own?.GetType().Name}; covered={presenter.GroundCoveredNodeCount}; floor={ownFloor}"));

        var ground = new WorldViewerProbeGround { Height = -below };
        var grounded = WithGroundCollision(keep, ground);
        var shown = await presenter.SetPresentationAsync(grounded, token);
        var presented = await WaitUntilAsync(() => presenter is { IsReady: true, IsPreparing: false } &&
                                                   ReferenceEquals(presenter.Presentation, grounded) &&
                                                   presenter.SceneView.Snapshot.State == NativeSceneViewState.Presented);
        _trace.Check("ground-collision-scene-presents",
            shown && presented && presenter.PlacementCount == 10 && presenter.CanWalk &&
            ReferenceEquals(presenter.WalkBody, body),
            Format($"shown={shown}; presented={presented}; placements={presenter.PlacementCount}; canWalk={presenter.CanWalk}; failure={presenter.Failure?.Message}"));

        var composite = presenter.WalkCollision as CompositeCameraCollisionProvider;
        _trace.Check("ground-collision-covers-its-terrain-set",
            composite is not null && ReferenceEquals(composite.Ground, ground) &&
            ReferenceEquals(composite.Body, body) && presenter.GroundCoveredNodeCount == 1,
            Format($"collision={presenter.WalkCollision?.GetType().Name}; covered={presenter.GroundCoveredNodeCount}"));

        var slabGeometry = composite?.Geometry.SampleGround(slabEye, up, token);
        var slabFloor = composite?.SampleGround(slabEye, up, token);
        _trace.Check("covered-terrain-is-left-out-of-the-geometry",
            composite is not null && slabGeometry is null && slabFloor is { } source && Math.Abs(source + below) <= 1e-3f,
            Format($"geometry={slabGeometry}; floor={slabFloor}"));

        var topGeometry = composite?.Geometry.SampleGround(topEye, up, token);
        var topFloor = composite?.SampleGround(topEye, up, token);
        _trace.Check("cube-top-within-the-step-wins-over-the-ground",
            topGeometry is { } top && Math.Abs(top - cubeTop) <= 1e-3f && topFloor is { } chosen &&
            Math.Abs(chosen - cubeTop) <= 1e-3f,
            Format($"geometry={topGeometry}; floor={topFloor}; top={cubeTop}"));

        var face = WorldViewerProbeSource.LayeredScenePoint(-Vector3.UnitX).X;
        var expected = face - body.Radius - walkEye.X - body.ContactOffset;
        var move = composite?.ResolveHorizontal(walkEye, new Vector3(400, 0, 0), up, token);
        _trace.Check("mesh-wall-on-terrain-stops-a-walk",
            move is { } stop && Math.Abs(stop.X - expected) <= .01f && Math.Abs(stop.Y) <= 1e-3f &&
            Math.Abs(stop.Z) <= 1e-3f,
            Format($"move={move}; expected={expected}"));

        var restored = await presenter.SetPresentationAsync(keep, token);
        var restoredReady = await WaitUntilAsync(() => presenter is { IsReady: true, IsPreparing: false } &&
                                                       ReferenceEquals(presenter.Presentation, keep));
        var restoredCollision = presenter.WalkCollision;
        var restoredCovered = presenter.GroundCoveredNodeCount;
        var back = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Map2D", viewMode));
        _trace.Check("ground-composition-stage-returns-to-map",
            restored && restoredReady && restoredCollision is not null and not CompositeCameraCollisionProvider &&
            restoredCovered == 0 && back && _host.Mode == WorldViewerMode.Map2D,
            Format($"restored={restored}; ready={restoredReady}; collision={restoredCollision?.GetType().Name}; covered={restoredCovered}; mode={_host.Mode}"));
    }

    /// <summary>The keep's presentation again, its document declaring a ground collision source over its terrain set.</summary>
    /// <param name="keep">The keep's own presentation, which declares no collision.</param>
    /// <param name="ground">The ground source.</param>
    /// <returns>A presentation of the same entry, frame, content, start, motion and body.</returns>
    private static WorldScenePresentation WithGroundCollision(WorldScenePresentation keep,
        ICameraCollisionProvider ground)
    {
        var source = keep.Document;
        var document = new WorldSceneDocument(source.Coordinates, source.WorldUp, source.Units, source.Bounds,
            source.Legend)
        {
            Instances = source.Instances,
            Content = source.Content,
            StartPose = source.StartPose,
            MotionOptions = source.MotionOptions,
            WalkBody = source.WalkBody,
            GroundCollision = new WorldSceneGroundCollision(ground, WorldViewerProbeContent.TerrainSetId)
        };
        return new WorldScenePresentation(keep.Entry, document) { DescribeElement = keep.DescribeElement };
    }

    /// <summary>
    ///     Reopens the town and switches to 3D without touching its map and with nothing selected: the scene opens at its
    ///     own start pose, not over the map's default frame center (the old carry put the eye there). Control: a map moved
    ///     without a selection still carries its center into 3D.
    /// </summary>
    /// <returns>The stage.</returns>
    private async Task CheckStartPoseAsync()
    {
        var opened = await _host.SelectEntryAsync("town");
        var map = _host.Map;
        var laidOut = await WaitUntilAsync(() => map.ViewState is not null);
        var cleared = _host.SelectElement(null) && _host.SelectedElementId is null;
        var home = map.ViewState?.Center;
        var viewMode = Require<ComboBox>("World.ViewMode");
        var switched = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Scene3D", viewMode));
        var ready = await WaitUntilAsync(() => _host.Scene is { IsReady: true } scene && scene.CaptureCamera() is not null);
        var eye = _host.Scene?.CaptureCamera()?.Pose.Position;
        // WorldViewerProbeSource's start pose, deliberately off the default frame center (4096, 4096).
        var start = new Vector3(2048, -6144, 600);
        _trace.Check("unmoved-map-opens-3d-at-the-start-pose",
            opened && laidOut && cleared && switched && ready && eye is { } position &&
            Vector3.Distance(position, start) <= 1e-2f && home is { } center &&
            Math.Abs(center.X - 4096) <= 1e-6 && Math.Abs(center.Y - 4096) <= 1e-6,
            Format($"opened={opened}; home={home}; eye={eye}"));

        var back = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Map2D", viewMode));
        var moved = new MapPoint(5000, 3000);
        var set = map.TrySetView(moved, map.ViewState?.Scale ?? .2);
        var again = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Scene3D", viewMode));
        var carried = await WaitUntilAsync(() => _host.Scene?.CaptureCamera() is { } camera &&
                                                 Math.Abs(camera.Pose.Position.X - moved.X) <= 1e-3 &&
                                                 Math.Abs(-camera.Pose.Position.Y - moved.Y) <= 1e-3);
        _trace.Check("moved-map-carries-its-center-without-a-selection",
            back && set && again && carried && _host.SelectedElementId is null,
            Format($"eye={_host.Scene?.CaptureCamera()?.Pose.Position}"));
        var returned = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Map2D", viewMode));
        _trace.Check("start-pose-stage-returns-to-map", returned && _host.Mode == WorldViewerMode.Map2D,
            Format($"returned={returned}; mode={_host.Mode}"));
    }

    /// <summary>
    ///     With a model no content resolves placed in the town, the 3D status line shows the presenter's warning note and
    ///     the 2D status line stays empty; without it the town's 3D status is empty and its notes hold no warning (the
    ///     control).
    /// </summary>
    /// <returns>The stage.</returns>
    private async Task CheckSceneWarningsAsync()
    {
        var status = Require<TextBlock>("World.Status");
        var viewMode = Require<ComboBox>("World.ViewMode");
        var display = SharedStrings.Create(_localization.Language.Culture, _localization.Language.IsPseudoLocalized);
        _source.PlaceMissingModel = true;
        try
        {
            var opened = await _host.SelectEntryAsync("plain") && await _host.SelectEntryAsync("town");
            var switched = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Scene3D", viewMode));
            var shown = await WaitUntilAsync(() => _host.Scene is { IsReady: true } scene &&
                scene.Notes.FirstOrDefault(static candidate => candidate.Kind == WorldSceneNoteKind.Warning) is { } shownWarning &&
                status.Text == shownWarning.Render(display));
            var warning = _host.Scene?.Notes.FirstOrDefault(static candidate => candidate.Kind == WorldSceneNoteKind.Warning);
            _trace.Check("missing-model-warning-in-3d-status",
                opened && switched && shown && warning is { Key: "WorldScene.MissingModels" } &&
                warning.Arguments.SequenceEqual(MissingNoteArguments) &&
                warning.Render(English) == "1 of 10 placed models could not be loaded.",
                Format($"status={status.Text}; notes={_host.Scene?.Notes.Count}"));
            var back = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Map2D", viewMode));
            _trace.Check("scene-warning-not-in-2d-status",
                back && _host.Mode == WorldViewerMode.Map2D && status.Text.Length == 0, Format($"status={status.Text}"));
        }
        finally
        {
            _source.PlaceMissingModel = false;
        }

        var reopened = await _host.SelectEntryAsync("plain") && await _host.SelectEntryAsync("town");
        var again = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Scene3D", viewMode));
        // The host hides its loading ring in the same step that settles the 3D status line after the scene loads.
        var loading = Require<ProgressRing>("World.Loading");
        var ready = await WaitUntilAsync(() => _host.Scene is { IsReady: true } &&
                                               loading.Visibility == Visibility.Collapsed);
        _trace.Check("town-without-missing-models-has-empty-3d-status",
            reopened && again && ready && status.Text.Length == 0 &&
            _host.Scene?.Notes.Any(static candidate => candidate.Kind == WorldSceneNoteKind.Warning) == false,
            Format($"status={status.Text}; notes={_host.Scene?.Notes.Count}"));
        var returned = await SelectComboItemAsync(viewMode, Require<ComboBoxItem>("World.ViewMode.Map2D", viewMode));
        _trace.Check("scene-warning-stage-returns-to-map", returned && _host.Mode == WorldViewerMode.Map2D,
            Format($"returned={returned}; mode={_host.Mode}"));
    }

    /// <summary>Checks that every new automation identity is present and every interactive one is named.</summary>
    private void CheckAutomation()
    {
        var elements = new List<FrameworkElement>();
        Collect(_host, elements);
        var ids = elements.Select(static element => AutomationProperties.GetAutomationId(element))
            .ToHashSet(StringComparer.Ordinal);
        var (fold, other) = _host.IsInspectorPanelCollapsed
            ? ("World.InspectorPanel.Expand", "World.InspectorPanel.Collapse")
            : ("World.InspectorPanel.Collapse", "World.InspectorPanel.Expand");
        var missing = RequiredIds.Append(fold).Where(id => !ids.Contains(id)).ToArray();
        _trace.Check("automation-ids-present", missing.Length == 0, "missing=" + string.Join(',', missing));
        // One fold button carries the identity of its next action, never both.
        _trace.Check("inspector-fold-identity-follows-state", !ids.Contains(other), "state=" + fold);
        // WinUI creates no automation peer for a collapsed control, which is outside the automation tree until it is
        // shown: such a control is judged by its attached name, the name its peer reports once shown (the view
        // splitter is collapsed until both views are shown; the cover stage checks its peer then).
        var unnamed = elements.Where(static element => element is Control { IsTabStop: true } &&
                                                       string.IsNullOrWhiteSpace(FrameworkElementAutomationPeer
                                                           .CreatePeerForElement(element) is { } peer
                                                           ? peer.GetName()
                                                           : AutomationProperties.GetName(element)))
            .Select(static element =>
            {
                var peer = FrameworkElementAutomationPeer.CreatePeerForElement(element);
                return $"{AutomationProperties.GetAutomationId(element)} ({element.GetType().Name}; name " +
                       $"'{AutomationProperties.GetName(element)}'; peer {peer?.GetType().Name ?? "none"}; " +
                       $"{element.Visibility}; width {element.ActualWidth:0}; loaded {element.IsLoaded})";
            }).ToArray();
        _trace.Check("interactive-controls-named", unnamed.Length == 0, "unnamed=" + string.Join(',', unnamed));
        // The side panel's pages were a ContentControl and are a panel of retained pages now; they keep their name.
        var unnamedSlots = elements.Where(static element => (element.GetType() == typeof(ContentControl) ||
                                                             AutomationProperties.GetAutomationId(element) == "World.Panel.Content") &&
                                                            string.IsNullOrWhiteSpace(AutomationProperties.GetName(element)))
            .Select(static element => AutomationProperties.GetAutomationId(element)).ToArray();
        _trace.Check("content-slots-have-attached-names", unnamedSlots.Length == 0,
            "unnamed=" + string.Join(',', unnamedSlots));
    }

    /// <summary>Disposes the host and checks that it detached and released its native resources.</summary>
    /// <returns>The stage.</returns>
    private async Task CheckDisposalAsync()
    {
        var changes = _entryChanges;
        var cover = new Border();
        _host.SetSceneCover(cover);
        var retirement = _host.DisposeAsync();
        _trace.Check("scene-cover-disposal-detaches-synchronously", cover.Parent is null);
        await retirement;
        _hostReleased = true;
        var refused = false;
        try
        {
            await _host.SelectEntryAsync("town");
        }
        catch (ObjectDisposedException)
        {
            refused = true;
        }

        _trace.Check("dispose-detaches",
            refused && _host.Scene is null && _host.Map.Document is null && _entryChanges == changes &&
            _graphics.LeaseCount == 0, Format($"refused={refused}; leases={_graphics.LeaseCount}"));
        var coverRefused = false;
        try
        {
            _host.SetSceneCover(cover);
        }
        catch (ObjectDisposedException)
        {
            coverRefused = true;
        }
        _trace.Check("scene-cover-disposed-host-refuses", coverRefused && cover.Parent is null);
        _graphics.Dispose();
        _graphicsReleased = true;
    }

    /// <summary>Counts the labels the map draws at its current view.</summary>
    /// <param name="map">The map.</param>
    /// <param name="document">Its document.</param>
    /// <returns>The label count.</returns>
    private static int CountLabels(MapPreviewControl map, MapDocument document)
    {
        var items = new List<MapMarkerDrawItem>();
        MapMarkerDrawPlan.Build(document, map.ViewState!, map.VisibleLayers, map.VisibleCategories,
            map.IncludeDisabled, items);
        return items.Count(static item => item.DrawsLabel);
    }

    /// <summary>Queries the map's provider at a point the way a click does and maps the hits to element identities.</summary>
    /// <param name="presentation">The map presentation.</param>
    /// <param name="point">The map point.</param>
    /// <returns>The ranked identities.</returns>
    private ulong[] RankedIds(WorldMapPresentation presentation, MapPoint point)
    {
        var provider = presentation.ResolveInspection() ?? throw new InvalidOperationException("No map provider.");
        var elements = presentation.ResolveElements() ?? throw new InvalidOperationException("No element bridge.");
        return provider.Query(Context(point)).Select(result => elements.TryGetElementId(result.Target, out var id)
            ? id
            : 0UL).ToArray();
    }

    /// <summary>Builds the inspection context a click at a map point would use.</summary>
    /// <param name="point">The map point.</param>
    /// <returns>The context.</returns>
    private MapInspectionContext Context(MapPoint point)
    {
        var map = _host.Map;
        var view = map.ViewState ?? throw new InvalidOperationException("The map has no view.");
        return new MapInspectionContext(point, map.ViewOptions.HitTolerance / view.Scale, map.VisibleLayers)
        {
            Scale = view.Scale,
            VisibleCategories = map.VisibleCategories,
            IncludeDisabled = map.IncludeDisabled
        };
    }

    /// <summary>Reads the map canvas pixel under a map point after the next frames.</summary>
    /// <param name="point">The map point.</param>
    /// <returns>The RGB pixel, or null when the canvas cannot be captured.</returns>
    private async Task<byte[]?> ReadMapPixelAsync(MapPoint point)
    {
        await Task.Delay(250);
        var canvas = Find<FrameworkElement>(_host.Map, "Map.Viewport");
        if (canvas is null || _host.Map.ViewState is not { } view || canvas.ActualWidth <= 0) return null;
        var screen = view.ToScreen(point);
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(canvas);
        var pixels = (await bitmap.GetPixelsAsync()).ToArray();
        var x = (int)Math.Round(screen.X * bitmap.PixelWidth / canvas.ActualWidth);
        var y = (int)Math.Round(screen.Y * bitmap.PixelHeight / canvas.ActualHeight);
        if (x < 0 || y < 0 || x >= bitmap.PixelWidth || y >= bitmap.PixelHeight) return null;
        var offset = (y * bitmap.PixelWidth + x) * 4;
        return [pixels[offset + 2], pixels[offset + 1], pixels[offset]];
    }

    /// <summary>
    ///     Points the 3D camera at a scene point from 200 units south and 300 above it, waits for the frame presented
    ///     from there, and reads the frame's center pixel, which shows the nearest surface on the ray through the point.
    /// </summary>
    /// <param name="presenter">The presenter, which must be ready.</param>
    /// <param name="target">The scene point.</param>
    /// <returns>The RGB pixel, or null when the camera, the frame or the capture was refused in time.</returns>
    private static async Task<byte[]?> ReadScenePixelAsync(NativeWorldScenePresenter presenter, Vector3 target)
    {
        var current = presenter.CaptureCamera() ?? throw new InvalidOperationException("The 3D camera is unbound.");
        var eye = target + new Vector3(0, -200, 300);
        if (!presenter.TryApplyCamera(new CameraNavigationState(eye, target, Vector3.UnitZ, current.Lens,
                current.Limits))) return null;
        var view = presenter.SceneView;
        var presented = await WaitUntilAsync(() =>
            view.Snapshot is { CanCapture: true, PresentedCamera: { } camera } &&
            Vector3.Distance(camera.Pose.Position, eye) <= 1e-2f);
        if (!presented) return null;
        DecodedImage? frame = null;
        var captured = await WaitUntilAsync(() =>
        {
            try
            {
                frame = view.CaptureFrame();
                return true;
            }
            catch (InvalidOperationException)
            {
                // Busy or not yet acknowledged; the next poll retries.
                return false;
            }
        });
        if (!captured || frame is null) return null;
        var pixels = frame.Pixels;
        var offset = (frame.Height / 2 * frame.Width + frame.Width / 2) * 4;
        return [pixels.Span[offset], pixels.Span[offset + 1], pixels.Span[offset + 2]];
    }

    /// <summary>Tests whether one channel of a pixel exceeds both others by at least 32 levels.</summary>
    /// <param name="pixel">The RGB pixel, or null.</param>
    /// <param name="channel">The channel: 0 red, 1 green, 2 blue.</param>
    /// <returns>True when the channel dominates.</returns>
    private static bool Dominant(byte[]? pixel, int channel)
    {
        if (pixel is null) return false;
        for (var other = 0; other < 3; other++)
            if (other != channel && pixel[channel] < pixel[other] + 32)
                return false;
        return true;
    }

    /// <summary>Blends an 8-bit color at an alpha over an opaque background.</summary>
    /// <param name="color">The RGB color.</param>
    /// <param name="alpha">The alpha, 0 to 255.</param>
    /// <param name="background">The RGB background.</param>
    /// <returns>The blended RGB color.</returns>
    private static byte[] Blend(byte[] color, int alpha, byte[] background)
    {
        return color.Select((channel, index) =>
            (byte)Math.Round((channel * alpha + background[index] * (255 - alpha)) / 255d)).ToArray();
    }

    /// <summary>Compares two colors within 12 levels per channel.</summary>
    /// <param name="actual">The observed color, or null.</param>
    /// <param name="expected">The expected color.</param>
    /// <returns>True when every channel is within tolerance.</returns>
    private static bool Near(byte[]? actual, byte[] expected)
    {
        return actual is not null && actual.Zip(expected).All(static pair => Math.Abs(pair.First - pair.Second) <= 12);
    }

    /// <summary>Formats a color for a receipt line.</summary>
    /// <param name="color">The color, or null.</param>
    /// <returns>The text.</returns>
    private static string Describe(byte[]? color)
    {
        return color is null ? "unavailable" : string.Join(',', color);
    }

    /// <summary>Formats receipt detail invariantly.</summary>
    /// <param name="text">The interpolated detail.</param>
    /// <returns>The text.</returns>
    private static string Format(FormattableString text)
    {
        return text.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Selects a combo box item through its public property and normal SelectionChanged handler.</summary>
    /// <param name="combo">The combo box.</param>
    /// <param name="item">The item.</param>
    /// <returns>Whether the item became selected.</returns>
    private static async Task<bool> SelectComboItemAsync(ComboBox combo, ComboBoxItem item)
    {
        // The item framework peer has no selection patterns; those belong to the parent's native data peer.
        combo.SelectedItem = item;
        return await WaitUntilAsync(() => ReferenceEquals(combo.SelectedItem, item));
    }

    /// <summary>Selects an item through its selection-item automation peer.</summary>
    /// <param name="item">The item.</param>
    private static void Select(UIElement item)
    {
        if (FrameworkElementAutomationPeer.CreatePeerForElement(item)?.GetPattern(PatternInterface.SelectionItem) is
            not ISelectionItemProvider selection) throw new InvalidOperationException("The item cannot be selected.");
        selection.Select();
    }

    /// <summary>Toggles a toggle button or check box through its automation peer.</summary>
    /// <param name="toggle">The control.</param>
    internal static void Toggle(ToggleButton toggle)
    {
        if (FrameworkElementAutomationPeer.CreatePeerForElement(toggle)?.GetPattern(PatternInterface.Toggle) is
            not IToggleProvider provider) throw new InvalidOperationException("The control cannot be toggled.");
        provider.Toggle();
    }

    /// <summary>Sets the text input through its public property, exercising the normal TextChanged path.</summary>
    /// <param name="box">The text box.</param>
    /// <param name="text">The text.</param>
    private static void SetText(TextBox box, string text)
    {
        // TextBox exposes ValuePattern to native UIA clients, not as a managed IValueProvider.
        box.Text = text;
    }

    /// <summary>Polls a condition on the UI thread until it holds or the deadline passes.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>Whether it held in time.</returns>
    internal static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < Deadline)
        {
            if (condition()) return true;
            await Task.Delay(30);
        }

        return condition();
    }

    /// <summary>Finds an element by automation identity, or fails the stage.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="automationId">The identity.</param>
    /// <param name="root">The subtree, by default the host.</param>
    /// <returns>The element.</returns>
    private T Require<T>(string automationId, DependencyObject? root = null) where T : DependencyObject
    {
        return Find<T>(root ?? _host, automationId) ??
               (root is ComboBox combo ? combo.Items.OfType<T>().FirstOrDefault(item =>
                   AutomationProperties.GetAutomationId(item) == automationId) : null) ??
               throw new InvalidOperationException("Missing automation identity " + automationId + ".");
    }

    /// <summary>Finds an element by automation identity in a visual subtree.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="root">The subtree.</param>
    /// <param name="automationId">The identity.</param>
    /// <returns>The element, or null.</returns>
    internal static T? Find<T>(DependencyObject root, string automationId) where T : DependencyObject
    {
        if (root is T match && AutomationProperties.GetAutomationId(root) == automationId) return match;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            if (Find<T>(VisualTreeHelper.GetChild(root, index), automationId) is { } found)
                return found;
        return null;
    }

    /// <summary>Collects every element with a world viewer automation identity.</summary>
    /// <param name="root">The subtree.</param>
    /// <param name="elements">The collected elements.</param>
    private static void Collect(DependencyObject root, List<FrameworkElement> elements)
    {
        if (root is FrameworkElement element &&
            AutomationProperties.GetAutomationId(element).StartsWith("World", StringComparison.Ordinal))
            elements.Add(element);
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            Collect(VisualTreeHelper.GetChild(root, index), elements);
    }

    /// <summary>Counts entry changes.</summary>
    /// <param name="sender">The host.</param>
    /// <param name="args">The change.</param>
    private void OnEntryChanged(object? sender, WorldEntryChangedEventArgs args)
    {
        _entryChanges++;
    }

    /// <summary>Keeps the last selection.</summary>
    /// <param name="sender">The host.</param>
    /// <param name="args">The selection.</param>
    private void OnSelectionChanged(object? sender, WorldViewerSelectionEventArgs args)
    {
        _lastSelection = args;
    }

    /// <summary>Retires the host and the graphics if the run did not, then the localization owner.</summary>
    /// <returns>The retirement.</returns>
    private async Task ReleaseOwnersAsync()
    {
        if (_run is not null) await _run;
        if (!_hostReleased)
        {
            await CheckDisposalAsync();
        }

        if (!_graphicsReleased)
        {
            _graphics.Dispose();
            _graphicsReleased = true;
        }

        _localization.Dispose();
    }

    /// <summary>Writes the summary line, closes the receipt and sets the exit code.</summary>
    /// <param name="sender">The window.</param>
    /// <param name="args">The close notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        var released = _hostReleased && _graphicsReleased;
        _trace.Complete(_completed, released);
        var passed = _completed && released && _trace.Failures == 0 && _trace.WriteFailures == 0;
        _trace.Dispose();
        if (_runAndClose) Environment.ExitCode = passed ? 0 : 1;
    }
}
