using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Foundation;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises the actual shared panel's native slots, buttons, layout and focus in one owned window.</summary>
/// <remarks>No assets or preferences are read. The launcher must impose a process timeout and validate final closure.</remarks>
internal sealed class CollapsiblePanelProbeWindow : Window, IAsyncDisposable
{
    private const int ExpectedCases = 22;
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private readonly string _reportPath;
    private readonly ContentControl _root = new();
    private readonly Grid _columns = new();
    private readonly ColumnDefinition _leftColumn = new() { Width = new GridLength(260), MinWidth = 120 };
    private readonly ColumnDefinition _centerColumn = new() { MinWidth = 160 };
    private readonly ColumnDefinition _rightColumn = new() { Width = new GridLength(260), MinWidth = 120 };
    private readonly CollapsiblePanel _left = new();
    private readonly CollapsiblePanel _right = new();
    private readonly GridSplitter _splitter = new() { Width = 8, ResizeDirection = GridSplitter.GridResizeDirection.Columns };
    private readonly TextBox _editor = new() { Text = "Retained input", Margin = new Thickness(8) };
    private readonly ListView _list = new() { ItemsSource = Enumerable.Range(0, 80).Select(index => $"Item {index:00}").ToArray() };
    private readonly Grid _body = new();
    private readonly ResponsiveSelectorBar _header = new();
    private readonly SelectorBarItem _details = new() { Text = "Details" };
    private readonly SelectorBarItem _layers = new() { Text = "Layers" };
    private readonly SelectorBarItem _export = new() { Text = "Export" };
    private readonly Canvas _textMeasurements = new() { IsHitTestVisible = false, Opacity = 0 };
    private readonly List<object> _selectorMeasurements = [];
    private readonly List<object> _splitterResourceDiagnostics = [];
    private readonly TextBox _inspector = new() { Text = "Inspector data", Margin = new Thickness(8) };
    private readonly TextBox _outside = new() { Text = "Independent center focus", Margin = new Thickness(12) };
    private readonly TextBlock _state = new() { Text = "Running native collapsible panel probe." };
    private readonly LocalizationController _localization = new(new DisplayLanguage(CreateCatalog, language: "en-US"));
    private readonly CancellationTokenSource _shutdown = new();
    private readonly TaskCompletionSource _activated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<object> _cases = [];
    private readonly List<string> _errors = [];
    private readonly WindowLifetime _lifetime;
    private PanelWidthClamp? _clamp;
    private Task? _run;
    private int _assertions;
    private int _changes;
    private int _bodyLoads;
    private int _bodyUnloads;
    private bool _completed;
    private bool _closing;
    private bool _released;
    private bool _closed;
    private int _splitterLoads;
    private int _splitterUnloads;
    private int _splitterNameChanges;
    private int _splitterNameChangesAtUnload;
    private bool _shutdownNamePrepared;
    private bool _shutdownNameQueued;
    private bool _shutdownSplitterUnloaded;
    private readonly List<object> _splitterLifecycleReadiness = new();
    private int _shutdownPreparationPasses;
    private int _splitterRenderFrames;

    /// <summary>Reserves new evidence and composes two production panels around existing native content.</summary>
    /// <param name="reportPath">A new report in an existing directory; an existing file is never reused.</param>
    public CollapsiblePanelProbeWindow(string reportPath)
    {
        _reportPath = Path.GetFullPath(reportPath);
        using var reservation = File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _body.RowDefinitions.Add(new RowDefinition());
        _body.Children.Add(_editor);
        Grid.SetRow(_list, 1);
        _body.Children.Add(_list);
        _body.Loaded += OnBodyLoaded;
        _body.Unloaded += OnBodyUnloaded;
        _left.PanelContent = _body;
        _header.Items.Add(_details);
        _header.Items.Add(_layers);
        _header.Items.Add(_export);
        _localization.Bind(_details, SelectorBarItem.TextProperty, "Section.Details");
        _localization.Bind(_layers, SelectorBarItem.TextProperty, "Section.Layers");
        _localization.Bind(_export, SelectorBarItem.TextProperty, "Section.Export");
        _header.SelectedItem = _export;
        _right.HeaderContent = _header;
        _right.PanelContent = _inspector;
        _columns.ColumnDefinitions.Add(_leftColumn);
        _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        _columns.ColumnDefinitions.Add(_centerColumn);
        _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        _columns.ColumnDefinitions.Add(_rightColumn);
        _columns.Children.Add(_left);
        // Observe before first mounting so style/helper retirement cannot make the probe add a new first Loaded listener.
        _splitter.Loaded += OnSplitterLoaded;
        _splitter.Unloaded += OnSplitterUnloaded;
        Grid.SetColumn(_splitter, 1); _columns.Children.Add(_splitter);
        Grid.SetColumn(_outside, 2); _outside.VerticalAlignment = VerticalAlignment.Top; _columns.Children.Add(_outside);
        Grid.SetColumn(_right, 4); _columns.Children.Add(_right);
        _left.Initialize(_leftColumn, _splitter, _localization, "Library", "PanelProbe.Left");
        _right.Initialize(_rightColumn, null, _localization, "Inspector", "PanelProbe.Right", collapseToRight: true, stripWidth: 44);
        _left.CollapsedChanged += OnCollapsedChanged;
        var layout = new Grid { Padding = new Thickness(24), RowSpacing = 12 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition());
        layout.Children.Add(_state);
        Grid.SetRow(_columns, 1); layout.Children.Add(_columns);
        layout.Children.Add(_textMeasurements);
        _root.Content = layout;
        Content = _root;
        Title = "Collapsible panel probe";
        AutomationProperties.SetAutomationId(_state, "PanelProbe.State");
        AppWindow.Resize(new SizeInt32(1120, 700));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Activated += OnActivated;
        Closed += OnClosed;
    }

    /// <summary>Returns deterministic titles without touching application settings or process culture.</summary>
    /// <param name="culture">The window's requested display culture.</param>
    /// <param name="pseudo">Whether shared pseudo-localization is requested.</param>
    /// <returns>The small immutable fixture-language views, including retained section captions.</returns>
    private static StringCatalog CreateCatalog(CultureInfo culture, bool pseudo) => new(
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string>
            {
                ["Library"] = "Library", ["Inspector"] = "Inspector", ["Preview"] = "Preview",
                ["Section.Details"] = "Details", ["Section.Layers"] = "Layers", ["Section.Export"] = "Export"
            },
            ["fr-FR"] = new Dictionary<string, string>
            {
                ["Library"] = "Biblioth\u00E8que", ["Inspector"] = "Inspecteur", ["Preview"] = "Aper\u00E7u"
            }
        }, culture, pseudo);

    /// <summary>Observes real native activation before any focus assertion can run.</summary>
    /// <param name="sender">This owned window.</param><param name="args">Actual native activation state.</param>
    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated) _activated.TrySetResult();
    }

    /// <summary>Counts actual body mounting instead of assuming visibility toggles preserve its visual lifetime.</summary>
    /// <param name="sender">The retained body.</param><param name="args">Native Loaded notification.</param>
    private void OnBodyLoaded(object sender, RoutedEventArgs args) => _bodyLoads++;

    /// <summary>Counts any body removal so a remount cannot masquerade as retained content.</summary>
    /// <param name="sender">The retained body.</param><param name="args">Native Unloaded notification.</param>
    private void OnBodyUnloaded(object sender, RoutedEventArgs args) => _bodyUnloads++;

    /// <summary>Counts completed transitions independently of the reported collapse state.</summary>
    /// <param name="sender">The shared panel.</param><param name="args">Completed transition notification.</param>
    private void OnCollapsedChanged(object? sender, EventArgs args) => _changes++;

    /// <summary>Starts once after actual loading and closes through the existing lifetime after the run drains.</summary>
    /// <param name="sender">The mounted root.</param><param name="args">Native Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        if (_closing) return;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Runs bounded native layout scenarios and retains actual failures before coordinated closure.</summary>
    /// <returns>Completion of the bounded assertions, not window destruction.</returns>
    private async Task RunAsync()
    {
        try
        {
            await _activated.Task.WaitAsync(TimeSpan.FromSeconds(5), _shutdown.Token);
            await WaitForAsync(() => _body.IsLoaded && _header.IsLoaded && _columns.ActualWidth > 0, "Native slots never loaded.");
            await RunCaseAsync("mounted-slots", CheckSlotsAsync);
            await RunCaseAsync("pixel-native-buttons", CheckPixelAsync);
            await RunCaseAsync("star-auto-native-buttons", CheckRelativeWidthsAsync);
            await RunCaseAsync("collapsed-width-bounds", CheckCollapsedBoundsAsync);
            await RunCaseAsync("optional-splitter", CheckOptionalSplitterAsync);
            await RunCaseAsync("original-splitter-visibility", CheckSplitterVisibilityAsync);
            await RunCaseAsync("focus-restoration", CheckFocusAsync);
            await RunCaseAsync("focus-fallback", CheckFocusFallbackAsync);
            await RunCaseAsync("center-focus-not-stolen", CheckNoFocusStealAsync);
            await RunCaseAsync("language-retains-collapsed-content", CheckLanguageAsync);
            await RunCaseAsync("responsive-section-selector", CheckResponsiveSelectorAsync);
            await RunCaseAsync("localized-splitter-names", CheckSplitterNamesAsync);
            await RunCaseAsync("splitter-unloaded-binding-lifetime", CheckSplitterLifetimeAsync);
            await RunCaseAsync("browser-workspace-retained-layout", CheckBrowserWorkspaceAsync);
            await RunCaseAsync("browser-workspace-narrow-panel-access", CheckNarrowWorkspaceAsync);
            await RunCaseAsync("browser-workspace-optional-inspector", CheckOptionalInspectorWorkspaceAsync);
            await RunCaseAsync("browser-workspace-hierarchical-panels", CheckHierarchicalWorkspaceAsync);
            await RunCaseAsync("browser-workspace-collapsible-preview-fill", CheckCollapsiblePreviewFillAsync);
            await RunCaseAsync("browser-workspace-without-preview", CheckBrowserInspectorWorkspaceAsync);
            await RunCaseAsync("explore-assets-tree-width-retained", CheckExploreAssetsTreeWidthAsync);
            await RunCaseAsync("clamp-disposal", CheckClampAsync);
            await RunCaseAsync("panel-disposal", CheckDisposalAsync);
            _completed = true;
            _state.Text = _errors.Count == 0 ? "Collapsible panel probe passed." : "Collapsible panel probe failed.";
        }
        catch (Exception exception) { ReportFailure(exception); }
        WriteReport();
    }

    /// <summary>Captures each scenario's native assertion count and failure without suppressing later cleanup.</summary>
    /// <param name="name">Invariant case identifier.</param><param name="check">The UI-thread native scenario.</param>
    /// <returns>Completion after recording the actual outcome.</returns>
    private async Task RunCaseAsync(string name, Func<Task> check)
    {
        var start = _assertions;
        try
        {
            Require(DispatcherQueue.HasThreadAccess && !_closing, "The case requires its live owning UI thread.");
            await check();
            _cases.Add(new { name, passed = true, assertions = _assertions - start });
        }
        catch (Exception exception)
        {
            _cases.Add(new { name, passed = false, assertions = _assertions - start, error = exception.ToString() });
            ReportFailure(new InvalidOperationException($"Native panel case failed: {name}.", exception));
        }
    }

    /// <summary>Verifies actual accessible groups, presenters, default/custom headers and retained native list selection.</summary>
    private async Task CheckSlotsAsync()
    {
        _list.SelectedIndex = 23;
        await AdvanceLayoutAsync();
        var leftPeer = FrameworkElementAutomationPeer.CreatePeerForElement(_left);
        var rightPeer = FrameworkElementAutomationPeer.CreatePeerForElement(_right);
        Require(leftPeer is not null && rightPeer is not null, "Both mounted panels must create actual native automation peers.");
        Require(leftPeer?.GetAutomationControlType() == AutomationControlType.Group && rightPeer?.GetAutomationControlType() == AutomationControlType.Group,
            "Both panel peers must expose the standard accessible group role.");
        Require(leftPeer?.GetAutomationId() == "PanelProbe.Left" && rightPeer?.GetAutomationId() == "PanelProbe.Right" &&
            leftPeer?.GetName() == "Library" && rightPeer?.GetName() == "Inspector",
            "Panel peers must expose their stable container identities and current localized names.");
        Require(ReferenceEquals(_left.PanelContent, _body) && ReferenceEquals(_right.PanelContent, _inspector), "Panels must retain supplied bodies.");
        Require(ReferenceEquals(Part<ContentPresenter>(_right, "HeaderPresenter").Content, _header), "The actual custom-header presenter must host the supplied SelectorBar.");
        Require(Part<TextBlock>(_left, "TitleText").Text == "Library" && Part<TextBlock>(_left, "TitleText").Visibility == Visibility.Visible,
            "The default title must be localized and visible.");
        Require(Part<TextBlock>(_right, "TitleText").Visibility == Visibility.Collapsed && ReferenceEquals(_header.SelectedItem, _export),
            "A custom header must replace the default title without changing its selection.");
        Require(_bodyLoads == 1 && _bodyUnloads == 0 && _list.SelectedIndex == 23, "The body must be mounted once with native selection.");
    }

    /// <summary>Uses native button peers to restore a user-sized Pixel column and its original body parent.</summary>
    private async Task CheckPixelAsync()
    {
        var parent = VisualTreeHelper.GetParent(_body);
        _leftColumn.Width = new GridLength(287);
        _leftColumn.MinWidth = 137;
        var before = _changes;
        await ClickAsync(_left, "Collapse", true);
        Require(_leftColumn.Width.IsAbsolute && _leftColumn.Width.Value == 36 && _leftColumn.MinWidth == 36,
            "Collapse must reserve a reachable strip independent of the expanded minimum.");
        Require(Part<Border>(_left, "CollapsedStrip").ActualWidth >= 36 && _splitter.Visibility == Visibility.Collapsed,
            "The native strip must have real width and hide its adjacent splitter.");
        _left.SetCollapsed(true);
        Require(_changes == before + 1, "A repeated state request must not recapture strip geometry or emit another event.");
        await ClickAsync(_left, "Expand", false);
        Require(_leftColumn.Width == new GridLength(287) && _leftColumn.MinWidth == 137 && _splitter.Visibility == Visibility.Visible,
            "Expand must restore the captured Pixel width, minimum and splitter.");
        Require(_changes == before + 2 && ReferenceEquals(VisualTreeHelper.GetParent(_body), parent) && _bodyLoads == 1 && _bodyUnloads == 0 && _list.SelectedIndex == 23,
            "Native clicks must retain the same mounted body, list selection and transition count.");
    }

    /// <summary>Checks unit-preserving native button round trips instead of comparing only pixel measurements.</summary>
    private async Task CheckRelativeWidthsAsync()
    {
        foreach (var width in new[] { new GridLength(2.5, GridUnitType.Star), GridLength.Auto })
        {
            _leftColumn.Width = width;
            _leftColumn.MinWidth = 151;
            await AdvanceLayoutAsync();
            await ClickAsync(_left, "Collapse", true);
            await ClickAsync(_left, "Expand", false);
            Require(_leftColumn.Width.GridUnitType == width.GridUnitType && _leftColumn.Width.Value == width.Value && _leftColumn.MinWidth == 151,
                $"Native expansion must restore {width.GridUnitType} value {width.Value} and its minimum.");
        }
        _leftColumn.Width = new GridLength(260);
        _leftColumn.MinWidth = 120;
    }

    /// <summary>Constrains external width requests while collapsed and restores finite or unbounded expanded maxima.</summary>
    /// <returns>Completion after actual native layout verifies the collapsed width and restored constraints.</returns>
    private async Task CheckCollapsedBoundsAsync()
    {
        foreach (var maximum in new[] { 333.0, double.PositiveInfinity })
        {
            _leftColumn.MinWidth = 137;
            _leftColumn.MaxWidth = maximum;
            _leftColumn.Width = new GridLength(287);
            await AdvanceLayoutAsync();
            await ClickAsync(_left, "Collapse", true);
            // Model an external width request from another adjacent splitter. Native
            // layout must enforce the strip bounds independently of the requested Width.
            _leftColumn.Width = new GridLength(144);
            await AdvanceLayoutAsync();
            Require(_left.IsCollapsed && Math.Abs(_leftColumn.ActualWidth - 36) < 0.01 &&
                Math.Abs(Part<Border>(_left, "CollapsedStrip").ActualWidth - 36) < 0.01,
                "A collapsed strip must remain 36 pixels after an external growth request.");
            await ClickAsync(_left, "Expand", false);
            Require(_leftColumn.Width == new GridLength(287) && _leftColumn.MinWidth == 137 &&
                _leftColumn.MaxWidth == maximum && Math.Abs(_leftColumn.ActualWidth - 287) < 0.01,
                "Expansion must restore the original width and both original bounds.");
        }
        _leftColumn.MinWidth = 120;
        _leftColumn.Width = new GridLength(260);
    }

    /// <summary>Exercises the actual right-facing strip with no adjacent splitter object.</summary>
    private async Task CheckOptionalSplitterAsync()
    {
        var headerParent = VisualTreeHelper.GetParent(_header);
        await ClickAsync(_right, "Collapse", true);
        Require(_rightColumn.Width.Value == 44 && _rightColumn.MinWidth == 44 && Part<Border>(_right, "CollapsedStrip").ActualWidth >= 44,
            "A null splitter must still produce the configured native strip.");
        await ClickAsync(_right, "Expand", false);
        Require(_rightColumn.Width == new GridLength(260) && _rightColumn.MinWidth == 120 &&
            ReferenceEquals(VisualTreeHelper.GetParent(_header), headerParent) && ReferenceEquals(_header.SelectedItem, _export),
            "The optional-splitter round trip must retain custom-header identity and state.");
    }

    /// <summary>Requires expansion to preserve an already hidden splitter instead of revealing it.</summary>
    private async Task CheckSplitterVisibilityAsync()
    {
        _splitter.Visibility = Visibility.Collapsed;
        try
        {
            await ClickAsync(_left, "Collapse", true);
            await ClickAsync(_left, "Expand", false);
            Require(_splitter.Visibility == Visibility.Collapsed, "An originally hidden splitter must remain hidden after expansion.");
        }
        finally { _splitter.Visibility = Visibility.Visible; }
    }

    /// <summary>Moves real focus out of hidden content and restores the same editable native descendant.</summary>
    private async Task CheckFocusAsync()
    {
        await FocusAsync(_editor);
        await ClickAsync(_left, "Collapse", true);
        Require(ReferenceEquals(Focused(), Part<Button>(_left, "ExpandButton")), "Collapsed content must transfer keyboard focus to its expand button.");
        await ClickAsync(_left, "Expand", false);
        await WaitForAsync(() => ReferenceEquals(Focused(), _editor), "Expansion did not restore the retained editor focus.");
        Require(_editor.Text == "Retained input", "Focus restoration must preserve the editor's authored data.");
    }

    /// <summary>Disables a remembered target while collapsed and requires the existing collapse command as fallback.</summary>
    private async Task CheckFocusFallbackAsync()
    {
        await FocusAsync(_editor);
        await ClickAsync(_left, "Collapse", true);
        _editor.IsEnabled = false;
        try
        {
            await ClickAsync(_left, "Expand", false);
            await WaitForAsync(() => ReferenceEquals(Focused(), Part<Button>(_left, "CollapseButton")), "An unusable saved target did not fall back to the collapse command.");
            Require(!_editor.IsEnabled && _body.IsLoaded, "Fallback must not enable or recreate the invalid target.");
        }
        finally { _editor.IsEnabled = true; }
    }

    /// <summary>Changes both panel states while focus belongs to the unaffected central workflow.</summary>
    private async Task CheckNoFocusStealAsync()
    {
        await FocusAsync(_outside);
        _left.SetCollapsed(true);
        _right.SetCollapsed(true);
        await AdvanceLayoutAsync();
        Require(ReferenceEquals(Focused(), _outside), "Programmatic side collapse must not steal central focus.");
        _left.SetCollapsed(false);
        _right.SetCollapsed(false);
        await AdvanceLayoutAsync();
        Require(ReferenceEquals(Focused(), _outside), "Programmatic expansion must not steal central focus.");
    }

    /// <summary>Refreshes actual hidden titles, accessible commands and unopened tooltips without remounting slots.</summary>
    private async Task CheckLanguageAsync()
    {
        await ClickAsync(_left, "Collapse", true);
        var bodyParent = VisualTreeHelper.GetParent(_body);
        _localization.Language.SetLanguage("fr-FR");
        await AdvanceLayoutAsync();
        var expand = Part<Button>(_left, "ExpandButton");
        Require(_left.IsCollapsed && _leftColumn.Width.Value == 36 && Part<TextBlock>(_left, "TitleText").Text == "Biblioth\u00E8que",
            "Language change must retain collapse state while refreshing the hidden default title.");
        Require(AutomationProperties.GetName(expand).Contains("Biblioth\u00E8que", StringComparison.Ordinal) &&
            ToolTipService.GetToolTip(expand) is ToolTip { Content: string tooltip } && tooltip.Contains("Biblioth\u00E8que", StringComparison.Ordinal),
            "The real expand command and never-opened tooltip must use the current domain title.");
        Require(ReferenceEquals(VisualTreeHelper.GetParent(_body), bodyParent) && _bodyLoads == 1 && _bodyUnloads == 0 &&
            ReferenceEquals(_right.HeaderContent, _header) && ReferenceEquals(_header.SelectedItem, _export),
            "Language refresh must preserve native slots, mount count and custom-header selection.");
        _localization.Language.SetLanguage("en-US");
        await ClickAsync(_left, "Expand", false);
    }

    /// <summary>Measures complete native captions through wrapping, larger fonts and collapse without replacing section items.</summary>
    /// <returns>Completion after observing native layout, selection providers and focus restoration.</returns>
    /// <remarks>Larger probe fonts exercise measured row height; this does not change the operating system's text-scale setting.</remarks>
    private async Task CheckResponsiveSelectorAsync()
    {
        var items = new[] { _details, _layers, _export };
        var fonts = items.Select(item => item.FontSize).ToArray();
        var theme = _root.RequestedTheme;
        var selectionChanges = 0;
        // Count notifications from the retained selector; this local handler is detached in finally.
        // <summary>Counts notifications from the retained selector during width, language and font changes.</summary>
        void OnSelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) => selectionChanges++;
        _header.SelectionChanged += OnSelectionChanged;
        try
        {
            _root.RequestedTheme = ElementTheme.Light;
            _rightColumn.Width = new GridLength(500);
            await AdvanceLayoutAsync();
            MeasureSelector("wide-en-US-light", wrapped: false);
            _localization.Language.SetLanguage("qps-ploc");
            await AdvanceLayoutAsync();
            MeasureSelector("wide-pseudo", wrapped: false);
            _rightColumn.Width = new GridLength(300);
            await AdvanceLayoutAsync();
            MeasureSelector("narrow-pseudo-light", wrapped: true);
            _root.RequestedTheme = ElementTheme.Dark;
            for (var index = 0; index < items.Length; index++) items[index].FontSize = Math.Max(21, fonts[index] * 1.5);
            await AdvanceLayoutAsync();
            MeasureSelector("narrow-pseudo-larger-font", wrapped: true);
            Require(items.Select((item, index) => ReferenceEquals(_header.Items[index], item)).All(retained => retained) &&
                ReferenceEquals(_header.SelectedItem, _export) && _export.IsSelected && selectionChanges == 0,
                "Width, language and font changes must retain the exact items and native selection without selection events.");
            SelectNativeSection(_layers);
            await WaitForAsync(() => ReferenceEquals(_header.SelectedItem, _layers), "The native section selection provider did not select Layers.");
            Require(selectionChanges == 1 && _layers.IsSelected && !_export.IsSelected,
                "A native section selection must publish exactly one event on the retained SelectorBar.");
            await FocusAsync(_layers);
            await ClickAsync(_right, "Collapse", true);
            await ClickAsync(_right, "Expand", false);
            await WaitForAsync(() => ReferenceEquals(Focused(), _layers), "Expansion did not restore the selected native section focus.");
            Require(ReferenceEquals(_header.SelectedItem, _layers) && selectionChanges == 1,
                "Collapsing and expanding the inspector must retain section selection without a new selection event.");
            MeasureSelector("expanded-pseudo-larger-font", wrapped: true);
            SelectNativeSection(_export);
            await WaitForAsync(() => ReferenceEquals(_header.SelectedItem, _export), "The native provider did not restore Export.");
            Require(selectionChanges == 2, "Restoring Export must publish one further native selection event.");
        }
        finally
        {
            _header.SelectionChanged -= OnSelectionChanged;
            _right.SetCollapsed(false);
            for (var index = 0; index < items.Length; index++) items[index].FontSize = fonts[index];
            _header.SelectedItem = _export;
            _root.RequestedTheme = theme;
            _localization.Language.SetLanguage("en-US");
            _rightColumn.Width = new GridLength(260);
            await AdvanceLayoutAsync();
        }
    }

    /// <summary>Compares each rendered native text part with independent, unconstrained text measurement in the same XAML root.</summary>
    /// <param name="phase">The invariant observation phase written to the probe receipt.</param>
    /// <param name="wrapped">Whether at least one additional item row must be present.</param>
    /// <remarks>Clipped UIA rectangles alone cannot satisfy these intrinsic-width and ancestor-containment checks.</remarks>
    private void MeasureSelector(string phase, bool wrapped)
    {
        var tops = new List<double>();
        foreach (var item in _header.Items)
        {
            var text = FindNativePart<TextBlock>(item, "PART_TextVisual") ??
                throw new InvalidOperationException("The pinned native section template has no PART_TextVisual.");
            var measure = new TextBlock
            {
                Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight,
                FontStyle = text.FontStyle, FontStretch = text.FontStretch, CharacterSpacing = text.CharacterSpacing,
                IsTextScaleFactorEnabled = text.IsTextScaleFactorEnabled, TextLineBounds = text.TextLineBounds,
                Language = text.Language, FlowDirection = text.FlowDirection,
                UseLayoutRounding = false,
                TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.None
            };
            _textMeasurements.Children.Add(measure);
            try
            {
                measure.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var desired = measure.DesiredSize;
                var textBounds = text.TransformToVisual(_header).TransformBounds(new Rect(0, 0, text.ActualWidth, text.ActualHeight));
                var itemBounds = item.TransformToVisual(_header).TransformBounds(new Rect(0, 0, item.ActualWidth, item.ActualHeight));
                tops.Add(itemBounds.Y);
                _selectorMeasurements.Add(new
                {
                    phase, text = text.Text, fontSize = text.FontSize, theme = _root.ActualTheme.ToString(),
                    intrinsic = new { width = desired.Width, height = desired.Height },
                    textBounds, itemBounds, headerWidth = _header.ActualWidth, headerHeight = _header.ActualHeight,
                    inspectorWidth = _rightColumn.ActualWidth, trimmed = text.IsTextTrimmed
                });
                Require(desired.Width > 0 && desired.Height > 0 && !text.IsTextTrimmed &&
                    text.ActualWidth + 0.5 >= desired.Width && text.ActualHeight + 0.5 >= desired.Height,
                    $"{phase}: the complete caption '{text.Text}' must fit its actual native text part.");
                Require(textBounds.X >= itemBounds.X - 0.5 && textBounds.Right <= itemBounds.Right + 0.5 &&
                    textBounds.Y >= itemBounds.Y - 0.5 && textBounds.Bottom <= itemBounds.Bottom + 0.5 &&
                    itemBounds.X >= -0.5 && itemBounds.Right <= _header.ActualWidth + 0.5 &&
                    itemBounds.Y >= -0.5 && itemBounds.Bottom <= _header.ActualHeight + 0.5,
                    $"{phase}: complete text and item bounds must fit their native item and header, including all rows.");
            }
            finally { _textMeasurements.Children.Remove(measure); }
        }
        Require(tops.Count == 3 && (tops.Max() - tops.Min() > 1) == wrapped,
            $"{phase}: native section items must use {(wrapped ? "multiple rows" : "one row")}.");
        var headerBounds = _header.TransformToVisual(_right).TransformBounds(new Rect(0, 0, _header.ActualWidth, _header.ActualHeight));
        var bodyBounds = _inspector.TransformToVisual(_right).TransformBounds(new Rect(0, 0, _inspector.ActualWidth, _inspector.ActualHeight));
        Require(headerBounds.X >= 0 && headerBounds.Right <= _right.ActualWidth + 0.5 &&
            headerBounds.Bottom <= bodyBounds.Y + 0.5,
            $"{phase}: wrapping must grow the actual header above the retained inspector without clipping or overlap.");
    }

    /// <summary>Finds an actual template part in the small native visual tree rather than relying on a clipped automation peer.</summary>
    /// <typeparam name="T">The required native element type.</typeparam>
    /// <param name="parent">The current native visual subtree.</param><param name="name">The pinned template part name.</param>
    /// <returns>The existing matching element, or null if the applied template is incompatible.</returns>
    private static T? FindNativePart<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        if (parent is T element && element.Name == name) return element;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            if (FindNativePart<T>(VisualTreeHelper.GetChild(parent, index), name) is { } found) return found;
        return null;
    }

    /// <summary>Selects the existing native section through its actual SDK selection-item provider.</summary>
    /// <param name="item">The mounted and visible retained native section.</param>
    /// <exception cref="InvalidOperationException">The SDK does not expose the expected native selection provider.</exception>
    private static void SelectNativeSection(SelectorBarItem item)
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(item);
        if (peer?.GetPattern(PatternInterface.SelectionItem) is not ISelectionItemProvider select)
            throw new InvalidOperationException("The native section has no SelectionItem provider.");
        select.Select();
    }

    /// <summary>Exercises actual shared splitter styles, native automation names, deferred ownership and local overrides.</summary>
    /// <returns>Completion after native property bindings and automation peers reflect every observed change.</returns>
    /// <remarks>The existing window controller is borrowed; this creates no global language or additional controller.</remarks>
    private async Task CheckSplitterNamesAsync()
    {
        Console.Error.WriteLine("PANEL_PROBE_CASE_START localized-splitter-names");
        Console.Error.Flush();
        var oldStyle = _splitter.Style;
        Application.Current.DebugSettings.BindingFailed += OnSplitterBindingFailed;
        try
        {
            Require(Slfx77.Multitool.WinUI.Localization.Localization.GetContext(_splitter) is null,
                "Standalone splitter styles must first be tested without any window localization owner.");
            foreach (var (style, expected) in new[]
            {
                ("MultitoolSplitterStyle", "Resize panels"),
                ("MultitoolRowSplitterStyle", "Resize panel heights"),
                ("MultitoolColumnSplitterStyle", "Resize panel widths")
            })
            {
                Console.Error.WriteLine($"PANEL_PROBE_SPLITTER_STYLE_BEGIN {style}");
                Console.Error.Flush();
                try { _splitter.Style = (Style)Application.Current.Resources[style]; }
                catch
                {
                    CaptureSplitterResourceDiagnostics();
                    throw;
                }
                await AdvanceLayoutAsync();
                await WaitForSplitterNameAsync(expected, "names-unowned-" + style);
                Require(NativeSplitterName() == expected,
                    $"An unowned {style} must expose its readable fallback through the actual native peer.");
            }

            AutomationProperties.SetName(_splitter, "Application override");
            Slfx77.Multitool.WinUI.Localization.Localization.SetContext(_splitter, _localization);
            _localization.Language.SetLanguage("qps-ploc");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Application override", "names-local-override");
            Require(NativeSplitterName() == "Application override",
                "Deferred localization and language changes must not replace an application-local accessible name.");
            _splitter.ClearValue(AutomationProperties.NameProperty);
            await AdvanceLayoutAsync();
            var pseudo = SharedStrings.Create(_localization.Language.Culture, true).GetString("Layout.Splitter.ResizeColumns");
            await WaitForSplitterNameAsync(pseudo, "names-cleared-local-override");
            Require(NativeSplitterName() == pseudo,
                "Clearing a local override must reveal the current pseudo-localized style value.");

            AutomationProperties.SetName(_splitter, pseudo);
            Require(Equals(_splitter.ReadLocalValue(AutomationProperties.NameProperty), pseudo),
                "The equal-text override must actually establish a native local property value.");
            _localization.Language.SetLanguage("en-US");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync(pseudo, "names-equal-text-override");
            Require(NativeSplitterName() == pseudo,
                "An equal-value application override must survive later shared language changes.");
            _splitter.ClearValue(AutomationProperties.NameProperty);
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panel widths", "names-cleared-equal-override");
            Require(NativeSplitterName() == "Resize panel widths",
                "Removing the equal-value override must reveal the updated English style value.");

            _splitter.SetBinding(AutomationProperties.NameProperty, new Binding
            {
                Source = _inspector, Path = new PropertyPath(nameof(TextBox.Text)), Mode = BindingMode.OneWay
            });
            _localization.Language.SetLanguage("qps-ploc");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync(_inspector.Text, "names-application-binding");
            Require(NativeSplitterName() == _inspector.Text,
                "A native application binding must remain above the localized style value after a language change.");
            _splitter.ClearValue(AutomationProperties.NameProperty);
            _localization.Language.SetLanguage("en-US");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panel widths", "names-cleared-application-binding");
            Require(NativeSplitterName() == "Resize panel widths",
                "Removing an application binding must reveal the current shared style value.");

            SplitterPresentation.SetNameKey(_splitter, "Layout.Splitter.Resize");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panels", "names-local-key");
            Require(NativeSplitterName() == "Resize panels", "A local shared-name key must override the style's default key.");
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panel widths", "names-cleared-local-key");
            Require(NativeSplitterName() == "Resize panel widths", "Clearing the local resource key must restore its retained style key.");

            var sharedStyle = _splitter.Style;
            var applicationStyle = new Style(typeof(GridSplitter)) { BasedOn = sharedStyle };
            applicationStyle.Setters.Add(new Setter(AutomationProperties.NameProperty, "Application style name"));
            _splitter.Style = applicationStyle;
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Application style name", "names-application-style");
            Require(NativeSplitterName() == "Application style name", "A meaningful derived-style name must override the shared default.");
            _localization.Language.SetLanguage("qps-ploc");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Application style name", "names-localized-application-style");
            Require(NativeSplitterName() == "Application style name", "Language changes must preserve a derived-style name.");
            _splitter.Style = sharedStyle;
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync(pseudo, "names-restored-shared-style");
            Require(NativeSplitterName() == pseudo, "Returning to the shared style must restore its current localized default.");

            SplitterPresentation.SetNameKey(_splitter, null);
            await AdvanceLayoutAsync();
            await WaitForSplitterStateAsync(() => _splitter.IsLoaded &&
                _splitter.GetBindingExpression(AutomationProperties.NameProperty) is null,
                "The disabled shared name did not finish retiring its native binding.");
            Require(_splitter.GetBindingExpression(AutomationProperties.NameProperty) is null,
                "Disabling the shared name must retire its native binding after deferred style reconciliation.");
            AutomationProperties.SetName(_splitter, "Name after retirement");
            _localization.Language.SetLanguage("en-US");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Name after retirement", "names-override-after-retirement");
            Require(NativeSplitterName() == "Name after retirement", "Retired callbacks must not replace a later application name.");
            _splitter.ClearValue(AutomationProperties.NameProperty);
            Require(_splitter.GetBindingExpression(AutomationProperties.NameProperty) is null,
                "Retired callbacks must not reinstall a binding after ClearValue.");
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panel widths", "names-reenabled-key");
            Require(NativeSplitterName() == "Resize panel widths", "Re-enabling the style key must restore the current default.");

            SplitterPresentation.SetNameKey(_splitter, null);
            AutomationProperties.SetName(_splitter, "Application name before queued retirement");
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Application name before queued retirement", "names-override-before-retirement");
            Require(NativeSplitterName() == "Application name before queued retirement",
                "Deferred retirement must preserve an application name assigned before its queued clear.");
            _splitter.ClearValue(AutomationProperties.NameProperty);
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            SplitterPresentation.SetNameKey(_splitter, null);
            await AdvanceLayoutAsync();
            await WaitForSplitterStateAsync(() => _splitter.IsLoaded &&
                _splitter.GetBindingExpression(AutomationProperties.NameProperty) is null,
                "The helper retired before reconciliation left a native binding installed.");
            Require(_splitter.GetBindingExpression(AutomationProperties.NameProperty) is null,
                "A helper retired before its first queued reconciliation must not install a native binding.");
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panel widths", "names-later-active-helper");
            Require(NativeSplitterName() == "Resize panel widths", "A later active helper must still restore its current default.");
        }
        finally
        {
            Application.Current.DebugSettings.BindingFailed -= OnSplitterBindingFailed;
            _splitter.ClearValue(AutomationProperties.NameProperty);
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            _localization.Language.SetLanguage("en-US");
            _splitter.Style = oldStyle;
            await AdvanceLayoutAsync();
        }
    }

    /// <summary>Exercises actual native removal before queued name work and exact binding retirement on remount.</summary>
    /// <remarks>Binding/peer queries occur only while mounted. Detached checks use event counters, not disconnected native binding access.</remarks>
    private async Task CheckSplitterLifetimeAsync()
    {
        RecordSplitterLifetimeState("before-initial-loaded-wait");
        await WaitForSplitterStateAsync(() => _splitter.IsLoaded, "The original splitter did not finish loading before its lifecycle case.");
        var index = _columns.Children.IndexOf(_splitter);
        Require(index >= 0 && _splitter.IsLoaded, "The lifecycle case requires the original mounted native splitter.");
        RecordSplitterLifetimeState("before-state-capture");
        var oldStyle = _splitter.Style;
        var oldName = _splitter.ReadLocalValue(AutomationProperties.NameProperty);
        var oldBinding = _splitter.GetBindingExpression(AutomationProperties.NameProperty)?.ParentBinding;
        var oldKey = _splitter.ReadLocalValue(SplitterPresentation.NameKeyProperty);
        var oldContext = _splitter.ReadLocalValue(Slfx77.Multitool.WinUI.Localization.Localization.ContextProperty);
        var oldLanguage = _localization.Language.Language;
        RecordSplitterLifetimeState("before-scoped-name-observer");
        var nameToken = _splitter.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, OnSplitterNameChanged);
        RecordSplitterLifetimeState("after-name-observer");
        List<Exception> failures = new();
        try
        {
            RecordSplitterLifetimeState("before-baseline-reset");
            _splitter.ClearValue(AutomationProperties.NameProperty);
            RecordSplitterLifetimeState("after-name-reset");
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            RecordSplitterLifetimeState("after-key-reset");
            Slfx77.Multitool.WinUI.Localization.Localization.SetContext(_splitter, _localization);
            RecordSplitterLifetimeState("after-context");
            _localization.Language.SetLanguage("en-US");
            RecordSplitterLifetimeState("after-language");
            _splitter.Style = (Style)Application.Current.Resources["MultitoolColumnSplitterStyle"];
            RecordSplitterLifetimeState("after-style");
            await AdvanceLayoutAsync();
            RecordSplitterLifetimeState("after-layout");
            await WaitForSplitterNameAsync("Resize panel widths", "mounted-baseline");
            Require(NativeSplitterName() == "Resize panel widths", "The mounted lifecycle baseline must expose its English native name.");
            Require(_splitter.GetBindingExpression(AutomationProperties.NameProperty) is not null,
                "The removal scenario must begin with a real installed native binding.");
            var loads = _splitterLoads;
            var unloads = _splitterUnloads;

            _localization.Language.SetLanguage("qps-ploc");
            await RemoveSplitterAsync();
            await AdvanceLayoutAsync();
            Require(_splitterNameChanges == _splitterNameChangesAtUnload,
                "Queued localization must not change the native name after actual Unloaded.");
            await RestoreSplitterAsync(index);
            var pseudo = SharedStrings.Create(_localization.Language.Culture, true).GetString("Layout.Splitter.ResizeColumns");
            await WaitForSplitterNameAsync(pseudo, "localized-remount");
            Require(NativeSplitterName() == pseudo, "Remounting must reconcile the current language through the same native splitter.");

            await RemoveSplitterAsync();
            SplitterPresentation.SetNameKey(_splitter, null);
            _localization.Language.SetLanguage("en-US");
            await AdvanceLayoutAsync();
            Require(_splitterNameChanges == _splitterNameChangesAtUnload,
                "Retiring an owned binding while detached must defer native name access until remount.");
            await RestoreSplitterAsync(index);
            Require(_splitter.GetBindingExpression(AutomationProperties.NameProperty) is null,
                "Remounting a retired helper must clear only its still-owned binding.");
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panel widths", "retired-binding-reenabled");
            Require(NativeSplitterName() == "Resize panel widths", "Re-enabling the remounted splitter must install the current English name.");

            await RemoveSplitterAsync();
            SplitterPresentation.SetNameKey(_splitter, null);
            AutomationProperties.SetName(_splitter, "Application name while detached");
            var afterOverride = _splitterNameChanges;
            await AdvanceLayoutAsync();
            Require(_splitterNameChanges == afterOverride, "Deferred retired work must not replace an application name assigned while detached.");
            await RestoreSplitterAsync(index);
            await WaitForSplitterNameAsync("Application name while detached", "application-override-remount");
            Require(NativeSplitterName() == "Application name while detached",
                "Remounted retirement must preserve the application's newer local name.");
            Require(_splitter.GetBindingExpression(AutomationProperties.NameProperty) is null,
                "Preserving an application name must not reinstall the retired helper binding.");
            _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Application name while detached", "reenabled-application-override");
            Require(NativeSplitterName() == "Application name while detached", "Re-enabling the helper must preserve that existing application override.");
            _splitter.ClearValue(AutomationProperties.NameProperty);
            await AdvanceLayoutAsync();
            await WaitForSplitterNameAsync("Resize panel widths", "cleared-override-default");
            Require(NativeSplitterName() == "Resize panel widths", "Clearing the override after re-enabling must restore the current native default.");
            Require(_splitterLoads == loads + 3 && _splitterUnloads == unloads + 3,
                "All three scenarios must remove and reload the actual retained splitter, not merely hide it.");
        }
        catch (Exception exception) { failures.Add(exception); }
        finally
        {
            try
            {
                if (!_columns.Children.Contains(_splitter)) _columns.Children.Insert(index, _splitter);
                await WaitForSplitterStateAsync(() => _splitter.IsLoaded, "Restoring the original splitter parent never loaded it.");
                _splitter.Style = oldStyle;
                RestoreLocalProperty(_splitter, SplitterPresentation.NameKeyProperty, oldKey);
                RestoreLocalProperty(_splitter, Slfx77.Multitool.WinUI.Localization.Localization.ContextProperty, oldContext);
                if (oldBinding is not null) _splitter.SetBinding(AutomationProperties.NameProperty, oldBinding);
                else RestoreLocalProperty(_splitter, AutomationProperties.NameProperty, oldName);
                _localization.Language.SetLanguage(oldLanguage);
                await AdvanceLayoutAsync();
            }
            catch (Exception cleanupFailure) { failures.Add(cleanupFailure); }
            finally
            {
                try { _splitter.UnregisterPropertyChangedCallback(AutomationProperties.NameProperty, nameToken); }
                catch (Exception exception) { failures.Add(exception); }
            }
        }
        if (failures.Count != 0) throw new AggregateException("The splitter lifecycle case or its cleanup failed.", failures);
    }

    /// <summary>Records mounted-tree and dispatcher state around lifecycle setup without reading native bindings or peers.</summary>
    /// <param name="phase">The invariant observation point in the still-owned native window.</param>
    private void RecordSplitterLifetimeState(string phase)
    {
        if (_splitterLifecycleReadiness.Count >= 64) return;
        _splitterLifecycleReadiness.Add(new
        {
            phase, uiThread = DispatcherQueue.HasThreadAccess, threadId = Environment.CurrentManagedThreadId,
            context = SynchronizationContext.Current?.GetType().FullName,
            loaded = _splitter.IsLoaded, visible = _splitter.Visibility.ToString(),
            rootLoaded = _root.IsLoaded, columnsLoaded = _columns.IsLoaded,
            inOriginalParent = ReferenceEquals(VisualTreeHelper.GetParent(_splitter), _columns),
            hasRoot = _splitter.XamlRoot is not null, width = _splitter.ActualWidth, height = _splitter.ActualHeight,
            panelCollapsed = _left.IsCollapsed, loads = _splitterLoads, unloads = _splitterUnloads
        });
    }

    /// <summary>Waits for the exact expected native name after asynchronous style/loading reconciliation and records the actual observations.</summary>
    /// <param name="expected">The complete required name; no substring or fallback is accepted.</param><param name="phase">The invariant lifecycle observation identity.</param>
    /// <returns>Completion only after exact native readiness; the five-second polling deadline and separate frame timeout bound waiting.</returns>
    private async Task WaitForSplitterNameAsync(string expected, string phase)
    {
        var reads = 0;
        string? actual = null;
        var ready = false;
        try
        {
            await WaitForSplitterStateAsync(() =>
            {
                if (!_splitter.IsLoaded) return false;
                reads++;
                actual = NativeSplitterName();
                return string.Equals(actual, expected, StringComparison.Ordinal);
            }, "The native splitter name did not become ready for " + phase + "; expected: " + expected);
            ready = true;
        }
        finally
        {
            if (_splitterLifecycleReadiness.Count < 64)
                _splitterLifecycleReadiness.Add(new { phase, expected, actual, reads, ready,
                    loads = _splitterLoads, unloads = _splitterUnloads });
        }
    }

    /// <summary>Waits for a specific native lifecycle observation after actual composition frames and native layout.</summary>
    /// <param name="condition">The exact required event, mounted state or native name observation.</param>
    /// <param name="message">The invariant reported when the five-second readiness bound expires.</param>
    /// <returns>Completion only after the condition succeeds; an observed frame never substitutes for the required state.</returns>
    private async Task WaitForSplitterStateAsync(Func<bool> condition, string message)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            _shutdown.Token.ThrowIfCancellationRequested();
            if (condition()) return;
            if (elapsed.Elapsed >= TimeSpan.FromSeconds(5))
            {
                RecordSplitterLifetimeState("readiness-deadline: " + message);
                throw new InvalidOperationException(message);
            }
            await AdvanceSplitterFrameAsync(_shutdown.Token);
        }
    }

    /// <summary>Removes the actual native element and requires its real Unloaded event before detached observations.</summary>
    private async Task RemoveSplitterAsync()
    {
        var unloads = _splitterUnloads;
        Require(_splitter.IsLoaded && _columns.Children.Contains(_splitter), "Only the original mounted splitter may be removed.");
        _columns.Children.Remove(_splitter);
        await WaitForSplitterStateAsync(() => _splitterUnloads == unloads + 1 && !_splitter.IsLoaded,
            "Removing the actual splitter did not deliver one native Unloaded event.");
        await AdvanceLayoutAsync();
    }

    /// <summary>Reinserts the retained splitter at its original native parent position and waits for current queued naming work.</summary>
    /// <param name="index">Its original position in the application's existing column grid.</param>
    private async Task RestoreSplitterAsync(int index)
    {
        var loads = _splitterLoads;
        _columns.Children.Insert(index, _splitter);
        await WaitForSplitterStateAsync(() => _splitterLoads == loads + 1 && _splitter.IsLoaded,
            "Reinserting the retained splitter did not deliver one native Loaded event.");
        await AdvanceLayoutAsync();
        Require(ReferenceEquals(VisualTreeHelper.GetParent(_splitter), _columns) && _columns.Children.IndexOf(_splitter) == index,
            "Remounting must restore the same native splitter to its original parent position.");
    }

    /// <summary>Restores an original local dependency-property value without converting an absent value into a local override.</summary>
    /// <param name="target">The retained mounted control.</param><param name="property">Its original property.</param><param name="value">The captured local value or native unset sentinel.</param>
    private static void RestoreLocalProperty(DependencyObject target, DependencyProperty property, object value)
    {
        if (Equals(value, DependencyProperty.UnsetValue)) target.ClearValue(property);
        else target.SetValue(property, value);
    }

    /// <summary>Counts actual loading of the retained splitter.</summary><param name="sender">The retained element.</param><param name="args">Its native Loaded notification.</param>
    private void OnSplitterLoaded(object sender, RoutedEventArgs args) => _splitterLoads++;
    /// <summary>Records actual unloading and the name-notification boundary without querying native binding infrastructure.</summary>
    /// <param name="sender">The retained element.</param><param name="args">Its native Unloaded notification.</param>
    private void OnSplitterUnloaded(object sender, RoutedEventArgs args)
    {
        _splitterUnloads++;
        _splitterNameChangesAtUnload = _splitterNameChanges;
    }
    /// <summary>Counts native name notifications without reading the disconnected property's binding or automation peer.</summary>
    /// <param name="sender">The retained splitter.</param><param name="property">The observed native name property.</param>
    private void OnSplitterNameChanged(DependencyObject sender, DependencyProperty property) => _splitterNameChanges++;

    /// <summary>Records a bounded native binding diagnostic without changing the failure policy or acceptance checks.</summary>
    /// <param name="sender">The actual application's debug settings.</param>
    /// <param name="args">The native binding failure observed only during the splitter case.</param>
    private void OnSplitterBindingFailed(object sender, BindingFailedEventArgs args)
    {
        if (_splitterResourceDiagnostics.Count < 32)
            _splitterResourceDiagnostics.Add(new { kind = "binding-failed", message = args.Message[..Math.Min(args.Message.Length, 4096)] });
    }

    /// <summary>Inspects existing dictionaries and a separate parse candidate only after the real style lookup fails.</summary>
    /// <remarks>The candidate is never installed or accepted. Diagnostic failures never replace the original lookup exception.</remarks>
    private void CaptureSplitterResourceDiagnostics()
    {
        try
        {
            var remaining = 4;
            CaptureResourceDictionary(Application.Current.Resources, "Application", 0, ref remaining);
        }
        catch (Exception exception)
        {
            _splitterResourceDiagnostics.Add(new { kind = "dictionary-inspection-failed", error = DescribeResourceFailure(exception) });
        }
        try
        {
            var candidate = new ResourceDictionary
            {
                Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/PlatformStyles.xaml")
            };
            var remaining = 1;
            CaptureResourceDictionary(candidate, "Standalone diagnostic candidate; never adopted", 2, ref remaining);
        }
        catch (Exception exception)
        {
            _splitterResourceDiagnostics.Add(new { kind = "standalone-parse-failed", error = DescribeResourceFailure(exception) });
        }
    }

    /// <summary>Records up to eight actual keys and five lookups through at most four application/theme/platform dictionaries.</summary>
    /// <param name="dictionary">The existing dictionary or isolated diagnostic candidate.</param>
    /// <param name="label">Its diagnostic path, separate from its actual source URI.</param>
    /// <param name="depth">Current traversal depth; merged SDK dictionaries are not entered.</param>
    /// <param name="remaining">The remaining bounded dictionary budget.</param>
    private void CaptureResourceDictionary(ResourceDictionary dictionary, string label, int depth, ref int remaining)
    {
        if (remaining-- <= 0) return;
        var entries = new List<object>();
        string? enumerationError = null;
        try
        {
            foreach (var entry in dictionary)
            {
                var text = entry.Key?.ToString();
                entries.Add(new { keyType = entry.Key?.GetType().FullName,
                    keyText = text?[..Math.Min(text.Length, 512)], valueType = entry.Value?.GetType().FullName });
                if (entries.Count == 8) break;
            }
        }
        catch (Exception exception) { enumerationError = DescribeResourceFailure(exception); }
        var lookups = new List<object>();
        foreach (var key in new[] { "MultitoolCardBorderStyle", "MultitoolIoTextBoxStyle", "MultitoolSplitterStyle",
            "MultitoolColumnSplitterStyle", "MultitoolRowSplitterStyle" })
        {
            bool? contains = null;
            string? containsError = null;
            try { contains = dictionary.ContainsKey(key); }
            catch (Exception exception) { containsError = DescribeResourceFailure(exception); }
            try
            {
                var value = dictionary[key];
                lookups.Add(new { key, contains, containsError, lookupSucceeded = true,
                    valueType = value?.GetType().FullName, targetType = (value as Style)?.TargetType?.FullName });
            }
            catch (Exception exception)
            {
                lookups.Add(new { key, contains, containsError, lookupSucceeded = false, error = DescribeResourceFailure(exception) });
            }
        }
        _splitterResourceDiagnostics.Add(new { kind = "dictionary", label, source = dictionary.Source?.ToString(),
            count = dictionary.Count, mergedCount = dictionary.MergedDictionaries.Count, entries, enumerationError, lookups });
        if (depth >= 2) return;
        for (var index = 0; index < Math.Min(dictionary.MergedDictionaries.Count, 8) && remaining > 0; index++)
        {
            var merged = dictionary.MergedDictionaries[index];
            var source = merged.Source?.ToString();
            if (source is not null && (source.EndsWith("/Styles/AwtTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.EndsWith("/Styles/PlatformStyles.xaml", StringComparison.OrdinalIgnoreCase)))
                CaptureResourceDictionary(merged, $"{label}.Merged[{index}]", depth + 1, ref remaining);
        }
    }

    /// <summary>Retains the native exception type, HRESULT and bounded message for a diagnostic operation.</summary>
    /// <param name="exception">The actual diagnostic failure.</param>
    /// <returns>At most 4,096 message characters plus fixed identifying fields.</returns>
    private static string DescribeResourceFailure(Exception exception) =>
        $"{exception.GetType().FullName} (0x{exception.HResult:X8}): {exception.Message[..Math.Min(exception.Message.Length, 4096)]}";

    /// <summary>Reads the actual Toolkit automation peer rather than assuming the attached display value is accessible.</summary>
    /// <returns>The peer's current readable name.</returns>
    /// <exception cref="InvalidOperationException">The mounted native splitter has no automation peer.</exception>
    private string NativeSplitterName()
    {
        var name = (FrameworkElementAutomationPeer.CreatePeerForElement(_splitter) ??
            throw new InvalidOperationException("The native splitter has no automation peer.")).GetName();
        if (_splitterResourceDiagnostics.Count < 128)
        {
            var local = _splitter.ReadLocalValue(AutomationProperties.NameProperty);
            var binding = _splitter.GetBindingExpression(AutomationProperties.NameProperty)?.ParentBinding;
            _splitterResourceDiagnostics.Add(new { kind = "native-name", name,
                localizedName = SplitterPresentation.GetLocalizedName(_splitter), key = SplitterPresentation.GetNameKey(_splitter),
                localType = local?.GetType().FullName, localText = local as string,
                bindingPresent = binding is not null, bindingPath = binding?.Path?.Path,
                bindingSourceType = binding?.Source?.GetType().FullName, bindingSourceText = binding?.Source as string });
        }
        return name;
    }

    /// <summary>Checks the composed workspace's retained native slots and three-column allocation through nested content insets.</summary>
    /// <returns>Completion after native collapse, language refresh, width restoration and constrained layout settle.</returns>
    private async Task CheckBrowserWorkspaceAsync()
    {
        var layout = _root.Content as Grid ?? throw new InvalidOperationException("The probe layout is not mounted.");
        var host = new Grid { Padding = new Thickness(19, 8, 31, 8), Margin = new Thickness(11, 0, 17, 0), MaxWidth = 760 };
        var inset = new Grid { Padding = new Thickness(13, 5, 23, 5), Margin = new Thickness(7, 0, 11, 0) };
        var browserHeader = new TextBlock { Text = "Browser header", TextWrapping = TextWrapping.Wrap };
        var browser = new TextBox { Text = "Retained browser", MinWidth = 0 };
        var preview = new TextBox { Text = "Retained preview", MinWidth = 0 };
        var inspectorHeader = new TextBlock { Text = "Inspector header", TextWrapping = TextWrapping.Wrap };
        var inspector = new TextBox { Text = "Retained inspector", MinWidth = 0 };
        var workspace = new BrowserWorkspace
        {
            InitialBrowserWidth = new GridLength(220), BrowserMinimumWidth = 80, PreviewMinimumWidth = 100,
            InitialInspectorWidth = new GridLength(210), InspectorMinimumWidth = 80, Margin = new Thickness(5, 0, 9, 0),
            BrowserHeader = browserHeader, BrowserContent = browser, PreviewContent = preview,
            InspectorHeader = inspectorHeader, InspectorContent = inspector
        };
        var oldLanguage = _localization.Language.Language;
        var previewLoads = 0;
        var previewUnloads = 0;
        RoutedEventHandler onPreviewLoaded = (_, _) => previewLoads++;
        RoutedEventHandler onPreviewUnloaded = (_, _) => previewUnloads++;
        preview.Loaded += onPreviewLoaded;
        preview.Unloaded += onPreviewUnloaded;
        try
        {
            workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.WorkspaceCase");
            inset.Children.Add(workspace);
            host.Children.Add(inset);
            Grid.SetRow(host, 1);
            layout.Children.Add(host);
            // Native ContentPresenter children can enter the live tree on the next composition frame.
            await AdvanceSplitterFrameAsync(_shutdown.Token);
            await WaitForAsync(() => browserHeader.IsLoaded && browser.IsLoaded && preview.IsLoaded &&
                inspectorHeader.IsLoaded && inspector.IsLoaded && workspace.ActualWidth > 0,
                "The workspace's supplied native slots never mounted.");
            var columns = workspace.FindName("ColumnsGrid") as Grid ??
                throw new InvalidOperationException("The workspace columns are missing.");
            var leftSplitter = workspace.FindName("LeftSplitter") as GridSplitter ??
                throw new InvalidOperationException("The workspace browser splitter is missing.");
            var rightSplitter = workspace.FindName("RightSplitter") as GridSplitter ??
                throw new InvalidOperationException("The workspace inspector splitter is missing.");
            var leftColumn = columns.ColumnDefinitions[0];
            var centerColumn = columns.ColumnDefinitions[2];
            var rightColumn = columns.ColumnDefinitions[4];
            await AdvanceLayoutAsync();
            Require(ReferenceEquals(workspace.BrowserPanel.PanelContent, browser) &&
                ReferenceEquals(Part<ContentPresenter>(workspace.BrowserPanel, "HeaderPresenter").Content, browserHeader) &&
                ReferenceEquals(workspace.InspectorPanel.PanelContent, inspector) &&
                ReferenceEquals(Part<ContentPresenter>(workspace.InspectorPanel, "HeaderPresenter").Content, inspectorHeader),
                "The workspace must present the exact supplied browser and inspector content and headers.");
            var previewParent = VisualTreeHelper.GetParent(preview);
            Require(previewParent is ContentPresenter presenter && ReferenceEquals(presenter.Content, preview) &&
                ReferenceEquals(VisualTreeHelper.GetParent(presenter), ((Border)workspace.FindName("PreviewCard")).Child),
                "The exact preview must be mounted inside the workspace's native card presenter.");
            var headerRow = (Grid)workspace.FindName("PreviewHeaderRow");
            var previewHeading = (ContentPresenter)workspace.FindName("PreviewHeading");
            Require(headerRow.Visibility == Visibility.Collapsed, "An empty heading must reserve no preview space.");
            var heading = new TextBlock { Text = "Preview header" };
            workspace.PreviewHeader = heading;
            await AdvanceLayoutAsync();
            Require(ReferenceEquals(previewHeading.Content, heading) && headerRow.Visibility == Visibility.Visible &&
                previewHeading.ActualHeight >= 34 && ReferenceEquals(VisualTreeHelper.GetParent(preview), previewParent),
                "The fixed preview header must appear without replacing or reparenting the preview.");
            workspace.PreviewHeader = null;
            await AdvanceLayoutAsync();
            Require(previewHeading.Content is null && headerRow.Visibility == Visibility.Collapsed,
                "Clearing the fixed header must give the space back to the retained preview.");
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(workspace);
            Require(peer?.GetAutomationControlType() == AutomationControlType.Group &&
                peer?.GetAutomationId() == "PanelProbe.WorkspaceCase.Workspace",
                "The mounted workspace must expose its stable native group identity.");
            foreach (var (element, suffix) in new[]
            {
                ((FrameworkElement)workspace.BrowserPanel, "BrowserPanel"),
                (workspace.InspectorPanel, "InspectorPanel"), (leftSplitter, "BrowserSplitter"), (rightSplitter, "InspectorSplitter")
            })
            {
                Require(FrameworkElementAutomationPeer.CreatePeerForElement(element)?.GetAutomationId() == "PanelProbe.WorkspaceCase." + suffix,
                    "A workspace panel or splitter lost its existing native automation identity.");
            }
            Require(columns.ColumnDefinitions[1].ActualWidth == 1 && columns.ColumnDefinitions[3].ActualWidth == 1,
                "Each splitter must reserve only its single visible rule.");
            foreach (var (splitter, index) in new[] { (leftSplitter, 1), (rightSplitter, 3) })
            {
                var center = splitter.TransformToVisual(columns).TransformPoint(new Windows.Foundation.Point(splitter.ActualWidth / 2, 0)).X;
                var boundary = columns.ColumnDefinitions.Take(index).Sum(column => column.ActualWidth) + 0.5;
                Require(splitter.ActualWidth >= 8 && Math.Abs(center - boundary) < 1,
                    "The wider pointer target must be centered on its boundary.");
            }
            var leftWidth = leftColumn.Width;
            var rightWidth = rightColumn.Width;
            await ClickAsync(workspace.BrowserPanel, "Collapse", true);
            await ClickAsync(workspace.InspectorPanel, "Collapse", true);
            workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.WorkspaceCase");
            _localization.Language.SetLanguage("fr-FR");
            await AdvanceLayoutAsync();
            Require(workspace.BrowserPanel.IsCollapsed && workspace.InspectorPanel.IsCollapsed &&
                Part<TextBlock>(workspace.BrowserPanel, "TitleText").Text == "Biblioth\u00E8que" &&
                Part<TextBlock>(workspace.InspectorPanel, "TitleText").Text == "Inspecteur",
                "Repeated initialization and language refresh must preserve collapsed panels while updating their titles.");
            Require(previewLoads == 1 && previewUnloads == 0 && preview.IsLoaded && IsPresented(preview) &&
                ReferenceEquals(VisualTreeHelper.GetParent(preview), previewParent) && preview.Text == "Retained preview",
                "Collapsing either side must keep the exact preview mounted, visible and unchanged.");
            await ClickAsync(workspace.BrowserPanel, "Expand", false);
            await ClickAsync(workspace.InspectorPanel, "Expand", false);
            Require(leftColumn.Width == leftWidth && rightColumn.Width == rightWidth &&
                ReferenceEquals(workspace.BrowserContent, browser) && ReferenceEquals(workspace.BrowserHeader, browserHeader) &&
                ReferenceEquals(workspace.PreviewContent, preview) && ReferenceEquals(workspace.InspectorContent, inspector) &&
                ReferenceEquals(workspace.InspectorHeader, inspectorHeader),
                "Expansion must restore both captured widths and all five retained application slots.");

            host.MaxWidth = Math.Min(520, host.ActualWidth);
            leftColumn.Width = new GridLength(5000);
            rightColumn.Width = new GridLength(5000);
            // The host's finite maximum prevents an inflated child DesiredSize from becoming the expected allocation.
            var reserved = host.Padding.Left + host.Padding.Right + inset.Margin.Left + inset.Margin.Right +
                inset.Padding.Left + inset.Padding.Right + workspace.Margin.Left + workspace.Margin.Right;
            await AdvanceLayoutAsync();
            await WaitForAsync(() => leftColumn.Width.Value < 5000 && rightColumn.Width.Value < 5000 &&
                columns.ColumnDefinitions.Sum(column => column.ActualWidth) <= host.ActualWidth - reserved + 1,
                "The workspace's three columns overflowed their nested padded host after clamping.");
            Require(host.ActualWidth <= host.MaxWidth + 1 && leftColumn.ActualWidth >= leftColumn.MinWidth &&
                rightColumn.ActualWidth >= rightColumn.MinWidth && centerColumn.ActualWidth >= centerColumn.MinWidth,
                "Clamping must fit the allocated host while preserving all three usable column minima.");
            Require(previewLoads == 1 && previewUnloads == 0 && preview.IsLoaded && IsPresented(preview),
                "Nested width clamping must not unload or hide the retained preview.");

            host.MaxWidth = 760;
            leftColumn.Width = new GridLength(1, GridUnitType.Star);
            rightColumn.Width = new GridLength(1, GridUnitType.Star);
            await AdvanceLayoutAsync();
            workspace.Visibility = Visibility.Collapsed;
            host.MaxWidth = 460;
            await AdvanceLayoutAsync();
            workspace.Visibility = Visibility.Visible;
            await AdvanceLayoutAsync();
            Require(leftColumn.Width.IsStar && rightColumn.Width.IsStar &&
                columns.ColumnDefinitions.Sum(column => column.ActualWidth) <= host.ActualWidth - reserved + 1,
                "Returning to a retained tab after a resize must preserve proportional pane widths.");
        }
        catch (Exception error)
        {
            var state = new
            {
                workspaceLoaded = workspace.IsLoaded, workspaceWidth = workspace.ActualWidth,
                browserHeaderLoaded = browserHeader.IsLoaded, browserLoaded = browser.IsLoaded,
                previewLoaded = preview.IsLoaded, inspectorHeaderLoaded = inspectorHeader.IsLoaded,
                inspectorLoaded = inspector.IsLoaded, browserPanelLoaded = workspace.BrowserPanel.IsLoaded,
                inspectorPanelLoaded = workspace.InspectorPanel.IsLoaded,
                browserBound = ReferenceEquals(workspace.BrowserPanel.PanelContent, browser),
                inspectorBound = ReferenceEquals(workspace.InspectorPanel.PanelContent, inspector),
                previewParent = VisualTreeHelper.GetParent(preview)?.GetType().FullName,
                previewParentLoaded = (VisualTreeHelper.GetParent(preview) as FrameworkElement)?.IsLoaded,
                previewRootMatches = ReferenceEquals(preview.XamlRoot, workspace.XamlRoot),
                previewWidth = preview.ActualWidth, previewVisibility = preview.Visibility.ToString(),
                nativeChildren = ((Grid)workspace.FindName("ColumnsGrid")).Children.OfType<FrameworkElement>()
                    .Select(child => new { type = child.GetType().Name, child.Name, child.IsLoaded, child.ActualWidth,
                        column = Grid.GetColumn(child), visibility = child.Visibility.ToString() }).ToArray()
            };
            throw new InvalidOperationException("Native workspace state: " + JsonSerializer.Serialize(state), error);
        }
        finally
        {
            try { workspace.Dispose(); }
            finally
            {
                preview.Loaded -= onPreviewLoaded;
                preview.Unloaded -= onPreviewUnloaded;
                layout.Children.Remove(host);
                _localization.Language.SetLanguage(oldLanguage);
                await AdvanceLayoutAsync();
            }
        }
    }

    /// <summary>Reproduces the NMT mesh minima and swaps retained side panels when their minima cannot fit.</summary>
    /// <returns>Completion after real native layout, disclosure commands, focus, selection and disposal checks.</returns>
    private async Task CheckNarrowWorkspaceAsync()
    {
        var layout = _root.Content as Grid ?? throw new InvalidOperationException("The probe layout is not mounted.");
        var host = new Grid { MaxWidth = 1000, Padding = new Thickness(13, 0, 19, 0) };
        var editor = new TextBox { Text = "Retained mesh filter", MinWidth = 0 };
        var items = new ListView { ItemsSource = Enumerable.Range(0, 20).Select(index => $"Mesh {index}").ToArray(), SelectedIndex = 7 };
        var browser = new Grid();
        browser.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        browser.RowDefinitions.Add(new RowDefinition());
        browser.Children.Add(editor);
        Grid.SetRow(items, 1);
        browser.Children.Add(items);
        var preview = new TextBox { Text = "Retained native preview", MinWidth = 0 };
        var inspector = new TextBox { Text = "Retained animation options", MinWidth = 0 };
        var workspace = new BrowserWorkspace
        {
            InitialBrowserWidth = new GridLength(360), BrowserMinimumWidth = 360, PreviewMinimumWidth = 300,
            InitialInspectorWidth = new GridLength(320), InspectorMinimumWidth = 280,
            BrowserContent = browser, PreviewContent = preview, InspectorContent = inspector
        };
        var originalSize = AppWindow.Size;
        var selectionChanges = 0;
        var inspectorFocusObserved = false;
        var browserFocusObserved = false;
        RoutedEventHandler inspectorGotFocus = (_, args) => inspectorFocusObserved |= ReferenceEquals(args.OriginalSource, inspector);
        RoutedEventHandler browserGotFocus = (_, args) => browserFocusObserved |= ReferenceEquals(args.OriginalSource, editor);
        SelectionChangedEventHandler selectionChanged = (_, _) => selectionChanges++;
        workspace.InspectorPanel.GotFocus += inspectorGotFocus;
        workspace.BrowserPanel.GotFocus += browserGotFocus;
        items.SelectionChanged += selectionChanged;
        try
        {
            // Match the reported effective-pixel widths even when the probe runs on a scaled monitor.
            AppWindow.Resize(new SizeInt32((int)Math.Ceiling(1120 * _root.XamlRoot.RasterizationScale), originalSize.Height));
            workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.NarrowWorkspace");
            host.Children.Add(workspace);
            Grid.SetRow(host, 1);
            layout.Children.Add(host);
            await AdvanceSplitterFrameAsync(_shutdown.Token);
            await WaitForAsync(() => editor.IsLoaded && inspector.IsLoaded && preview.IsLoaded && host.ActualWidth > 0,
                "The narrow-workspace fixture did not mount its native content.");
            var columns = (Grid)workspace.FindName("ColumnsGrid");
            Require(host.ActualWidth - 32 >= 942 && !workspace.BrowserPanel.IsCollapsed && !workspace.InspectorPanel.IsCollapsed,
                "The wide baseline must fit the actual NMT minima before exercising narrow allocation.");
            var previewParent = VisualTreeHelper.GetParent(preview);
            await FocusAsync(inspector);
            // FocusManager changes before routed GotFocus; wait until the controller can remember each target.
            await WaitForAsync(() => inspectorFocusObserved, "The inspector's initial content focus event did not reach its panel.");
            await FocusAsync(editor);
            await WaitForAsync(() => browserFocusObserved, "The browser's initial content focus event did not reach its panel.");
            var selected = items.SelectedItem;
            selectionChanges = 0;

            host.MaxWidth = 900;
            await WaitForAsync(() => workspace.InspectorPanel.IsCollapsed, "Insufficient width did not retain the inspector as an accessible strip.");
            await AdvanceLayoutAsync();
            Require(!workspace.BrowserPanel.IsCollapsed && ReferenceEquals(Focused(), editor),
                "Initial narrowing must preserve browser access and its existing focus.");
            RequireWorkspaceFits(workspace, columns, host.ActualWidth - 32);

            await FocusAsync(Part<Button>(workspace.InspectorPanel, "ExpandButton"));
            await ClickAsync(workspace.InspectorPanel, "Expand", false);
            await WaitForAsync(() => workspace.BrowserPanel.IsCollapsed, "Opening the inspector must collapse the opposite side at narrow width.");
            await AdvanceLayoutAsync();
            await WaitForAsync(() => ReferenceEquals(Focused(), inspector),
                "The opened inspector must restore its remembered content focus. Observed before wait: " +
                (Focused()?.GetType().Name ?? "none") + "/" + (Focused() as FrameworkElement)?.Name);
            Require(ReferenceEquals(Focused(), inspector), "The opened inspector must restore its remembered content focus.");
            RequireWorkspaceFits(workspace, columns, host.ActualWidth - 32);

            await FocusAsync(Part<Button>(workspace.BrowserPanel, "ExpandButton"));
            await ClickAsync(workspace.BrowserPanel, "Expand", false);
            await WaitForAsync(() => workspace.InspectorPanel.IsCollapsed, "Opening the browser must restore browser access rather than immediately collapse it again.");
            await AdvanceLayoutAsync();
            await WaitForAsync(() => ReferenceEquals(Focused(), editor),
                "The reopened browser must restore its remembered filter focus. Observed before wait: " +
                (Focused()?.GetType().Name ?? "none") + "/" + (Focused() as FrameworkElement)?.Name);
            Require(ReferenceEquals(Focused(), editor), "The reopened browser must restore its remembered filter focus.");
            RequireWorkspaceFits(workspace, columns, host.ActualWidth - 32);
            Require(items.SelectedIndex == 7 && ReferenceEquals(items.SelectedItem, selected) && selectionChanges == 0 &&
                editor.Text == "Retained mesh filter" && inspector.Text == "Retained animation options" &&
                ReferenceEquals(workspace.BrowserContent, browser) && ReferenceEquals(workspace.InspectorContent, inspector) &&
                ReferenceEquals(VisualTreeHelper.GetParent(preview), previewParent) && preview.IsLoaded && IsPresented(preview),
                "Responsive side changes must retain selection, filter, inspector values and the mounted visible preview.");

            host.MaxWidth = 1000;
            await AdvanceLayoutAsync();
            Require(workspace.InspectorPanel.IsCollapsed && !workspace.BrowserPanel.IsCollapsed,
                "Growing the window must not reopen a session-collapsed panel.");
            await ClickAsync(workspace.InspectorPanel, "Expand", false);
            await AdvanceLayoutAsync();
            Require(!workspace.BrowserPanel.IsCollapsed && !workspace.InspectorPanel.IsCollapsed,
                "Both panels must remain accessible when explicitly reopened with sufficient width.");
            await FocusAsync(preview);
            host.MaxWidth = 900;
            await WaitForAsync(() => workspace.BrowserPanel.IsCollapsed, "Narrowing again must preserve the last explicitly opened inspector.");
            await AdvanceLayoutAsync();
            Require(!workspace.InspectorPanel.IsCollapsed && ReferenceEquals(Focused(), preview),
                "Responsive collapse must not steal focus from the independent preview.");
            RequireWorkspaceFits(workspace, columns, host.ActualWidth - 32);

            workspace.Dispose();
            host.MaxWidth = 1000;
            Invoke(Part<Button>(workspace.BrowserPanel, "ExpandButton"));
            await AdvanceLayoutAsync();
            Require(workspace.BrowserPanel.IsCollapsed && !workspace.InspectorPanel.IsCollapsed &&
                items.SelectedIndex == 7 && selectionChanges == 0 && ReferenceEquals(workspace.PreviewContent, preview),
                "Retirement must detach responsive and disclosure handlers without clearing borrowed content.");
        }
        finally
        {
            try { workspace.Dispose(); }
            finally
            {
                workspace.InspectorPanel.GotFocus -= inspectorGotFocus;
                workspace.BrowserPanel.GotFocus -= browserGotFocus;
                items.SelectionChanged -= selectionChanged;
                layout.Children.Remove(host);
                AppWindow.Resize(originalSize);
                await AdvanceLayoutAsync();
            }
        }
    }

    /// <summary>Checks actual panel bounds rather than accepting UIA rectangles clipped by an ancestor.</summary>
    /// <param name="workspace">The mounted production workspace.</param>
    /// <param name="columns">Its existing native grid and column definitions.</param>
    /// <param name="available">The independently bounded host allocation after padding.</param>
    private void RequireWorkspaceFits(BrowserWorkspace workspace, Grid columns, double available)
    {
        Require(columns.ColumnDefinitions.Sum(column => column.ActualWidth) <= available + 0.5,
            "The retained columns must fit inside the finite host allocation.");
        foreach (var panel in new[] { workspace.BrowserPanel, workspace.InspectorPanel })
        {
            var bounds = panel.TransformToVisual(columns).TransformBounds(new Rect(0, 0, panel.ActualWidth, panel.ActualHeight));
            Require(bounds.X >= -0.5 && bounds.Right <= available + 0.5,
                "Both the expanded panel and opposite disclosure strip must remain inside the visible allocation.");
        }
    }

    /// <summary>Checks retained two-column workspaces with the Archive star widths and Levels fixed browser width.</summary>
    /// <returns>Completion after native mounting, collapse, language refresh and narrow-host allocation for both compositions.</returns>
    private async Task CheckOptionalInspectorWorkspaceAsync()
    {
        var layout = _root.Content as Grid ?? throw new InvalidOperationException("The probe layout is not mounted.");
        var oldLanguage = _localization.Language.Language;
        foreach (var initialWidth in new[] { new GridLength(1, GridUnitType.Star), new GridLength(320) })
        {
            var host = new Grid { Padding = new Thickness(13, 5, 23, 5), Margin = new Thickness(7, 0, 11, 0), MaxWidth = 760 };
            var browser = new TextBox { Text = "Retained browser", MinWidth = 0 };
            var preview = new TextBox { Text = "Retained preview", MinWidth = 0 };
            var workspace = new BrowserWorkspace
            {
                HasInspector = false, InitialBrowserWidth = initialWidth, BrowserMinimumWidth = 220,
                PreviewMinimumWidth = initialWidth.IsStar ? 220 : 320, Margin = new Thickness(5, 0, 9, 0),
                BrowserSplitterAutomationId = initialWidth.IsStar ? "PanelProbe.LegacySplitter" : null,
                BrowserContent = browser, PreviewContent = preview
            };
            var loads = 0;
            var unloads = 0;
            RoutedEventHandler onLoaded = (_, _) => loads++;
            RoutedEventHandler onUnloaded = (_, _) => unloads++;
            preview.Loaded += onLoaded;
            preview.Unloaded += onUnloaded;
            try
            {
                workspace.Initialize(_localization, "Library", null, "PanelProbe.TwoColumn");
                host.Children.Add(workspace);
                Grid.SetRow(host, 1);
                layout.Children.Add(host);
                await AdvanceSplitterFrameAsync(_shutdown.Token);
                await WaitForAsync(() => browser.IsLoaded && preview.IsLoaded && workspace.ActualWidth > 0,
                    "The optional-inspector workspace's native slots never mounted.");
                var columns = (Grid)workspace.FindName("ColumnsGrid");
                var rightSplitter = (GridSplitter)workspace.FindName("RightSplitter");
                var leftColumn = columns.ColumnDefinitions[0];
                var centerColumn = columns.ColumnDefinitions[2];
                var previewParent = VisualTreeHelper.GetParent(preview);
                Require(workspace.InspectorHeader is null && workspace.InspectorContent is null &&
                    !IsPresented(workspace.InspectorPanel) && !IsPresented(rightSplitter) &&
                    columns.ColumnDefinitions[3].Width == new GridLength(0) && columns.ColumnDefinitions[4].Width == new GridLength(0) &&
                    columns.ColumnDefinitions[3].ActualWidth == 0 && columns.ColumnDefinitions[4].ActualWidth == 0,
                    "An omitted inspector must have no visible panel, splitter or reserved columns.");
                Require(ReferenceEquals(workspace.BrowserPanel.PanelContent, browser) &&
                    previewParent is ContentPresenter presenter && ReferenceEquals(presenter.Content, preview),
                    "The two-column workspace must present the exact supplied native content.");
                Require(FrameworkElementAutomationPeer.CreatePeerForElement((GridSplitter)workspace.FindName("LeftSplitter"))?.GetAutomationId() ==
                    (initialWidth.IsStar ? "PanelProbe.LegacySplitter" : "PanelProbe.TwoColumn.BrowserSplitter"),
                    "The native browser splitter must expose its configured legacy or default identity.");
                Require(leftColumn.Width == initialWidth && centerColumn.Width.IsStar &&
                    (!initialWidth.IsStar || Math.Abs(leftColumn.ActualWidth - centerColumn.ActualWidth) <= 1),
                    "The initial Archive columns must share width equally; Levels must retain its fixed browser width.");
                await ClickAsync(workspace.BrowserPanel, "Collapse", true);
                workspace.Initialize(_localization, "Library", null, "PanelProbe.TwoColumn");
                _localization.Language.SetLanguage("fr-FR");
                await AdvanceLayoutAsync();
                Require(workspace.BrowserPanel.IsCollapsed &&
                    Part<TextBlock>(workspace.BrowserPanel, "TitleText").Text == "Biblioth\u00E8que" &&
                    loads == 1 && unloads == 0 && preview.IsLoaded && IsPresented(preview),
                    "Repeated initialization and language refresh must retain collapse state and the mounted preview.");
                await ClickAsync(workspace.BrowserPanel, "Expand", false);
                Require(leftColumn.Width == initialWidth && ReferenceEquals(VisualTreeHelper.GetParent(preview), previewParent) &&
                    (!initialWidth.IsStar || Math.Abs(leftColumn.ActualWidth - centerColumn.ActualWidth) <= 1),
                    "Expansion must restore the exact star or pixel width without replacing the native preview.");
                host.MaxWidth = initialWidth.IsStar ? 520 : 620;
                var reserved = host.Padding.Left + host.Padding.Right + workspace.Margin.Left + workspace.Margin.Right;
                await AdvanceLayoutAsync();
                await WaitForAsync(() => host.ActualWidth <= host.MaxWidth + 1 &&
                    columns.ColumnDefinitions.Sum(column => column.ActualWidth) <= host.ActualWidth - reserved + 1,
                    "The two-column workspace overflowed its narrower padded host.");
                Require(leftColumn.ActualWidth >= 220 && centerColumn.ActualWidth >= workspace.PreviewMinimumWidth &&
                    (initialWidth.IsStar ? leftColumn.Width.IsStar : leftColumn.Width.Value < 320) &&
                    loads == 1 && unloads == 0 && preview.IsLoaded && IsPresented(preview),
                    "Narrow layout must preserve usable minima, adapt the browser width and retain the loaded preview.");
            }
            finally
            {
                try { workspace.Dispose(); }
                finally
                {
                    preview.Loaded -= onLoaded;
                    preview.Unloaded -= onUnloaded;
                    layout.Children.Remove(host);
                    _localization.Language.SetLanguage(oldLanguage);
                    await AdvanceLayoutAsync();
                }
            }
        }
    }

    /// <summary>Exercises a files/items/details composition through native collapse, resizing and language changes.</summary>
    /// <returns>Completion after retained slots, focus, widths, automation identities and presentation departures are observed.</returns>
    private async Task CheckHierarchicalWorkspaceAsync()
    {
        var layout = _root.Content as Grid ?? throw new InvalidOperationException("The probe layout is not mounted.");
        var oldLanguage = _localization.Language.Language;
        var host = new Grid { Padding = new Thickness(12), Margin = new Thickness(6, 0, 6, 0), MaxWidth = 1010 };
        var browserHeader = new TextBlock { Text = "Files header" };
        var previewHeader = new TextBlock { Text = "Items header" };
        var inspectorHeader = new TextBlock { Text = "Details header" };
        var browser = new TextBox { Text = "Retained files filter", MinWidth = 0 };
        var editor = new TextBox { Text = "Retained items filter", MinWidth = 0 };
        var items = new ListView { ItemsSource = Enumerable.Range(0, 20).Select(index => $"Entry {index:00}").ToArray() };
        var preview = new Grid();
        preview.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        preview.RowDefinitions.Add(new RowDefinition());
        preview.Children.Add(editor);
        Grid.SetRow(items, 1);
        preview.Children.Add(items);
        var inspector = new TextBox { Text = "Retained structured details", MinWidth = 0 };
        var workspace = new BrowserWorkspace
        {
            HasCollapsiblePreview = true, FillPanel = BrowserWorkspaceFillPanel.Inspector,
            InitialBrowserWidth = new GridLength(280), BrowserMinimumWidth = 180,
            InitialPreviewWidth = new GridLength(340), PreviewMinimumWidth = 200,
            InitialInspectorWidth = new GridLength(1, GridUnitType.Star), InspectorMinimumWidth = 280,
            BrowserPanelAutomationId = "Scripts.FilesPanel", PreviewPanelAutomationId = "Scripts.ItemsPanel",
            InspectorPanelAutomationId = "Data.DetailsPanel", BrowserSplitterAutomationId = "Scripts.FilesSplitter",
            InspectorSplitterAutomationId = "Scripts.ItemsSplitter", Margin = new Thickness(4, 0, 4, 0),
            BrowserHeader = browserHeader, BrowserContent = browser,
            PreviewHeader = previewHeader, PreviewContent = preview,
            InspectorHeader = inspectorHeader, InspectorContent = inspector
        };
        var originalPreviewPresenter = workspace.FindName("PreviewPresenter") as ContentPresenter ??
            throw new InvalidOperationException("The hierarchical workspace's original preview presenter is missing.");
        var retained = new FrameworkElement[] { browserHeader, browser, previewHeader, preview, inspectorHeader, inspector };
        var loads = 0;
        var unloads = 0;
        var previewDepartures = 0;
        var inspectorDepartures = 0;
        RoutedEventHandler onLoaded = (_, _) => loads++;
        RoutedEventHandler onUnloaded = (_, _) => unloads++;
        foreach (var element in retained)
        {
            element.Loaded += onLoaded;
            element.Unloaded += onUnloaded;
        }
        using var previewActivity = new PresentationActivity(preview, () => previewDepartures++);
        using var inspectorActivity = new PresentationActivity(inspector, () => inspectorDepartures++);
        try
        {
            _localization.Language.SetLanguage("en-US");
            var rejectedMissingTitle = false;
            try { workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.Hierarchical"); }
            catch (ArgumentException) { rejectedMissingTitle = true; }
            Require(rejectedMissingTitle, "A collapsible preview must require its own accessible localized title before mounting.");
            workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.Hierarchical", "Preview");
            host.Children.Add(workspace);
            Grid.SetRow(host, 1);
            layout.Children.Add(host);
            await AdvanceSplitterFrameAsync(_shutdown.Token);
            await WaitForAsync(() => retained.All(element => element.IsLoaded) && workspace.ActualWidth > 0,
                "The hierarchical workspace did not mount all six native slots.");
            var columns = (Grid)workspace.FindName("ColumnsGrid");
            var leftColumn = columns.ColumnDefinitions[0];
            var centerColumn = columns.ColumnDefinitions[2];
            var rightColumn = columns.ColumnDefinitions[4];
            var leftSplitter = (GridSplitter)workspace.FindName("LeftSplitter");
            var rightSplitter = (GridSplitter)workspace.FindName("RightSplitter");
            var previewPanel = workspace.PreviewPanel;
            // The retained presenter changes native namescopes when it moves into CenterPanel.
            var retainedPresenter = previewPanel.PanelContent as ContentPresenter ??
                throw new InvalidOperationException("The native center panel is not hosting the retained preview presenter.");
            Require(ReferenceEquals(previewPanel, workspace.FindName("CenterPanel")),
                "The public preview panel must expose the actual shared native center panel.");
            foreach (var (panel, header, body) in new[]
            {
                (workspace.BrowserPanel, browserHeader, (FrameworkElement)browser),
                (previewPanel, previewHeader, (FrameworkElement)retainedPresenter),
                (workspace.InspectorPanel, inspectorHeader, (FrameworkElement)inspector)
            })
            {
                Require(ReferenceEquals(panel.PanelContent, body) &&
                    ReferenceEquals(Part<ContentPresenter>(panel, "HeaderPresenter").Content, header),
                    $"The hierarchical {panel.Name} must retain its exact supplied body and header.");
            }
            var parents = retained.Select(VisualTreeHelper.GetParent).ToArray();
            Require(ReferenceEquals(originalPreviewPresenter, retainedPresenter) &&
                ReferenceEquals(parents[3], retainedPresenter) && ReferenceEquals(retainedPresenter.Content, preview) &&
                ((Border)workspace.FindName("PreviewCard")).Child is null &&
                ((Border)workspace.FindName("PreviewCard")).Visibility == Visibility.Collapsed,
                "The retained preview presenter must have exactly one active host; the ordinary card must stay empty.");
            foreach (var (element, identity) in new[]
            {
                ((FrameworkElement)workspace.BrowserPanel, "Scripts.FilesPanel"),
                (previewPanel, "Scripts.ItemsPanel"), (workspace.InspectorPanel, "Data.DetailsPanel"),
                (leftSplitter, "Scripts.FilesSplitter"), (rightSplitter, "Scripts.ItemsSplitter")
            })
            {
                Require(FrameworkElementAutomationPeer.CreatePeerForElement(element)?.GetAutomationId() == identity,
                    "A hierarchical panel or splitter must preserve the consumer's existing automation identity.");
            }
            Require(leftColumn.Width == new GridLength(280) && centerColumn.Width == new GridLength(340) &&
                rightColumn.Width == new GridLength(1, GridUnitType.Star) && rightSplitter.Visibility == Visibility.Visible,
                "The initial hierarchy must have fixed files/items widths and a filling details panel.");
            Require(previewActivity.IsActive && inspectorActivity.IsActive && previewDepartures == 0 && inspectorDepartures == 0,
                "Mounting visible native bodies must not report playback departures.");
            items.SelectedIndex = 9;
            await FocusAsync(editor);
            editor.Select(3, 7);
            leftColumn.Width = new GridLength(293);
            centerColumn.Width = new GridLength(366);
            await AdvanceLayoutAsync();
            workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.Hierarchical", "Preview");
            _localization.Language.SetLanguage("fr-FR");
            await AdvanceLayoutAsync();
            Require(ReferenceEquals(Focused(), editor) && items.SelectedIndex == 9 && editor.SelectionStart == 3 && editor.SelectionLength == 7 &&
                leftColumn.Width == new GridLength(293) && centerColumn.Width == new GridLength(366),
                "Repeated initialization and language changes must preserve focus, selection and user-sized columns.");
            Require(Part<TextBlock>(previewPanel, "TitleText").Text == "Aper\u00E7u" &&
                Part<TextBlock>(workspace.InspectorPanel, "TitleText").Text == "Inspecteur" &&
                previewDepartures == 0 && inspectorDepartures == 0,
                "Live language changes must update panel labels without deactivating visible presentations.");
            await ClickAsync(workspace.BrowserPanel, "Collapse", true);
            Require(leftColumn.Width == new GridLength(36) && previewActivity.IsActive && inspectorActivity.IsActive &&
                previewDepartures == 0 && inspectorDepartures == 0 && ReferenceEquals(Focused(), editor),
                "Collapsing files must keep both independent presentations active and preserve central focus.");
            await ClickAsync(workspace.BrowserPanel, "Expand", false);
            Require(leftColumn.Width == new GridLength(293), "Expanding files must restore its user-sized width.");

            // Exercise both dependency orders: items first, then details; details first, then items.
            for (var order = 0; order < 2; order++)
            {
                await FocusAsync(editor);
                if (order == 0)
                {
                    await ClickAsync(previewPanel, "Collapse", true);
                    Require(centerColumn.Width == new GridLength(36) && rightColumn.Width.IsStar &&
                        rightSplitter.Visibility == Visibility.Collapsed && !previewActivity.IsActive && inspectorActivity.IsActive &&
                        previewDepartures == 1 && inspectorDepartures == 0,
                        "Hiding items must retire only its own presentation while keeping details as the fill column.");
                    await ClickAsync(workspace.InspectorPanel, "Collapse", true);
                }
                else
                {
                    await ClickAsync(workspace.InspectorPanel, "Collapse", true);
                    Require(centerColumn.Width.IsStar && rightColumn.Width == new GridLength(36) &&
                        rightSplitter.Visibility == Visibility.Collapsed && previewActivity.IsActive && !inspectorActivity.IsActive &&
                        previewDepartures == 1 && inspectorDepartures == 2 && ReferenceEquals(Focused(), editor),
                        "Hiding details must lend fill space to items without stopping or replacing the central presentation.");
                    await ClickAsync(previewPanel, "Collapse", true);
                }
                Require(previewPanel.IsCollapsed && workspace.InspectorPanel.IsCollapsed &&
                    Math.Abs(centerColumn.ActualWidth - 36) < 0.01 && Math.Abs(rightColumn.ActualWidth - 36) < 0.01 &&
                    centerColumn.MaxWidth == 36 && rightColumn.MaxWidth == 36 && rightSplitter.Visibility == Visibility.Collapsed &&
                    !previewActivity.IsActive && !inspectorActivity.IsActive && previewDepartures == order + 1 && inspectorDepartures == order + 1,
                    "Either collapse order must leave two reachable 36-pixel strips and report exactly one departure per hidden body.");
                workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.Hierarchical", "Preview");
                _localization.Language.SetLanguage(order == 0 ? "en-US" : "fr-FR");
                await AdvanceLayoutAsync();
                Require(centerColumn.MaxWidth == 36 && rightColumn.MaxWidth == 36 &&
                    previewDepartures == order + 1 && inspectorDepartures == order + 1,
                    "Language refresh and repeated initialization must retain both strips without additional departures.");
                if (order == 0)
                {
                    await ClickAsync(previewPanel, "Expand", false);
                    Require(centerColumn.Width.IsStar && previewActivity.IsActive && !inspectorActivity.IsActive &&
                        rightSplitter.Visibility == Visibility.Collapsed && ReferenceEquals(Focused(), editor),
                        "Expanding items while details stay hidden must restore its focus and borrow fill space.");
                    await ClickAsync(workspace.InspectorPanel, "Expand", false);
                }
                else
                {
                    await ClickAsync(workspace.InspectorPanel, "Expand", false);
                    Require(centerColumn.Width == new GridLength(36) && rightColumn.Width.IsStar &&
                        rightSplitter.Visibility == Visibility.Collapsed && !previewActivity.IsActive && inspectorActivity.IsActive,
                        "Expanding details while items stay hidden must keep the center strip and shared boundary hidden.");
                    await ClickAsync(previewPanel, "Expand", false);
                }
                Require(centerColumn.Width == new GridLength(366) && rightColumn.Width == new GridLength(1, GridUnitType.Star) &&
                    centerColumn.MinWidth == 200 && rightColumn.MinWidth == 280 && rightSplitter.Visibility == Visibility.Visible &&
                    previewActivity.IsActive && inspectorActivity.IsActive &&
                    previewDepartures == order + 1 && inspectorDepartures == order + 1,
                    "Expansion in either order must restore fixed items width, filling details and the available shared splitter.");
            }
            Require(loads == retained.Length && unloads == 0 && items.SelectedIndex == 9 &&
                retained.Select(VisualTreeHelper.GetParent).SequenceEqual(parents) &&
                editor.Text == "Retained items filter" && inspector.Text == "Retained structured details",
                "Collapse and language cycles must keep all six slots mounted under their original native parents.");

            host.MaxWidth = 760;
            leftColumn.Width = new GridLength(5000);
            centerColumn.Width = new GridLength(5000);
            var reserved = host.Padding.Left + host.Padding.Right + workspace.Margin.Left + workspace.Margin.Right;
            await AdvanceLayoutAsync();
            await WaitForAsync(() => leftColumn.Width.Value < 5000 && centerColumn.Width.Value < 5000 &&
                columns.ColumnDefinitions.Sum(column => column.ActualWidth) <= host.ActualWidth - reserved + 1,
                "The hierarchical workspace overflowed its narrowed host instead of reserving the details minimum.");
            Require(leftColumn.ActualWidth >= 180 && centerColumn.ActualWidth >= 200 && rightColumn.ActualWidth >= 280 &&
                rightColumn.Width.IsStar && loads == retained.Length && unloads == 0,
                "Narrow layout must clamp both fixed columns while preserving native minima and all retained bodies.");
            var narrowedCenter = centerColumn.Width;
            await ClickAsync(workspace.InspectorPanel, "Collapse", true);
            Require(centerColumn.Width.IsStar && previewActivity.IsActive && inspectorDepartures == 3 && previewDepartures == 2,
                "After resizing, hiding details must still lend space without stopping visible items.");
            await ClickAsync(workspace.InspectorPanel, "Expand", false);
            Require(centerColumn.Width == narrowedCenter && rightSplitter.Visibility == Visibility.Visible,
                "Details expansion must restore the clamped user-session width instead of the original default.");
        }
        finally
        {
            previewActivity.Dispose();
            inspectorActivity.Dispose();
            try { workspace.Dispose(); }
            finally
            {
                foreach (var element in retained)
                {
                    element.Loaded -= onLoaded;
                    element.Unloaded -= onUnloaded;
                }
                layout.Children.Remove(host);
                _localization.Language.SetLanguage(oldLanguage);
                await AdvanceLayoutAsync();
            }
        }
    }

    /// <summary>Checks that a normally filling collapsible preview temporarily lends space to its fixed-width inspector.</summary>
    /// <returns>Completion after both collapse orders restore the configured inspector width and preserve collapsed-strip bounds.</returns>
    private async Task CheckCollapsiblePreviewFillAsync()
    {
        var layout = _root.Content as Grid ?? throw new InvalidOperationException("The probe layout is not mounted.");
        var host = new Grid { MaxWidth = 760 };
        var workspace = new BrowserWorkspace
        {
            HasCollapsiblePreview = true, InitialBrowserWidth = new GridLength(200), BrowserMinimumWidth = 120,
            PreviewMinimumWidth = 160, InitialInspectorWidth = new GridLength(230), InspectorMinimumWidth = 120,
            BrowserContent = new TextBox { Text = "Files", MinWidth = 0 },
            PreviewContent = new TextBox { Text = "Preview", MinWidth = 0 },
            InspectorContent = new TextBox { Text = "Inspector", MinWidth = 0 }
        };
        try
        {
            workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.PreviewFill", "Preview");
            host.Children.Add(workspace);
            Grid.SetRow(host, 1);
            layout.Children.Add(host);
            await AdvanceSplitterFrameAsync(_shutdown.Token);
            await WaitForAsync(() => workspace.PreviewPanel.IsLoaded && workspace.InspectorPanel.IsLoaded && workspace.ActualWidth > 0,
                "The collapsible preview-fill workspace did not mount.");
            var columns = (Grid)workspace.FindName("ColumnsGrid");
            var centerColumn = columns.ColumnDefinitions[2];
            var rightColumn = columns.ColumnDefinitions[4];
            var rightSplitter = (GridSplitter)workspace.FindName("RightSplitter");
            Require(workspace.FillPanel == BrowserWorkspaceFillPanel.Preview && centerColumn.Width.IsStar &&
                rightColumn.Width == new GridLength(230),
                "The default fill policy must retain a proportional preview and configured fixed-width inspector.");
            for (var order = 0; order < 2; order++)
            {
                var first = order == 0 ? workspace.PreviewPanel : workspace.InspectorPanel;
                var second = order == 0 ? workspace.InspectorPanel : workspace.PreviewPanel;
                await ClickAsync(first, "Collapse", true);
                Require(rightSplitter.Visibility == Visibility.Collapsed && (order == 0
                        ? centerColumn.Width == new GridLength(36) && rightColumn.Width.IsStar
                        : centerColumn.Width.IsStar && rightColumn.Width == new GridLength(36)),
                    "Collapsing the primary preview must lend fill space to the inspector; collapsing only the inspector must preserve preview fill.");
                await ClickAsync(second, "Collapse", true);
                Require(Math.Abs(centerColumn.ActualWidth - 36) < 0.01 && Math.Abs(rightColumn.ActualWidth - 36) < 0.01 &&
                    centerColumn.MaxWidth == 36 && rightColumn.MaxWidth == 36 && rightSplitter.Visibility == Visibility.Collapsed,
                    "Both collapse orders must preserve two bounded strips even when the inspector temporarily borrowed fill space.");
                await ClickAsync(first, "Expand", false);
                Require(rightSplitter.Visibility == Visibility.Collapsed && (order == 0
                        ? centerColumn.Width.IsStar && rightColumn.Width == new GridLength(36)
                        : centerColumn.Width == new GridLength(36) && rightColumn.Width.IsStar),
                    "Expanding either neighbor alone must fill available space while leaving the other strip bounded.");
                await ClickAsync(second, "Expand", false);
                Require(centerColumn.Width == new GridLength(1, GridUnitType.Star) && rightColumn.Width == new GridLength(230) &&
                    centerColumn.MinWidth == 160 && rightColumn.MinWidth == 120 && rightSplitter.Visibility == Visibility.Visible,
                    "Both expansion orders must restore the configured inspector width, preview fill and shared boundary.");
            }
        }
        finally
        {
            try { workspace.Dispose(); }
            finally { layout.Children.Remove(host); await AdvanceLayoutAsync(); }
        }

        var standaloneHost = new Grid { MaxWidth = 760 };
        var retainedBody = new TextBox { Text = "Retained two-column preview", MinWidth = 0 };
        var standalone = new BrowserWorkspace
        {
            HasInspector = false, HasCollapsiblePreview = true,
            InitialBrowserWidth = new GridLength(200), BrowserMinimumWidth = 120, PreviewMinimumWidth = 160,
            BrowserContent = new TextBox { Text = "Files", MinWidth = 0 }, PreviewContent = retainedBody
        };
        try
        {
            standalone.Initialize(_localization, "Library", null, "PanelProbe.OnlyPreviewFill", "Preview");
            standaloneHost.Children.Add(standalone);
            Grid.SetRow(standaloneHost, 1);
            layout.Children.Add(standaloneHost);
            await AdvanceSplitterFrameAsync(_shutdown.Token);
            await WaitForAsync(() => retainedBody.IsLoaded && standalone.ActualWidth > 0,
                "The collapsible two-column preview did not mount.");
            var parent = VisualTreeHelper.GetParent(retainedBody);
            var columns = (Grid)standalone.FindName("ColumnsGrid");
            var centerColumn = columns.ColumnDefinitions[2];
            await ClickAsync(standalone.PreviewPanel, "Collapse", true);
            await AdvanceSplitterFrameAsync(_shutdown.Token);
            Require(centerColumn.Width == new GridLength(36) && centerColumn.MinWidth == 36 && centerColumn.MaxWidth == 36 &&
                Math.Abs(centerColumn.ActualWidth - 36) < 0.01 && columns.ColumnDefinitions[4].ActualWidth == 0,
                "Without an inspector, native layout must preserve the collapsed preview's fixed width and both strip bounds.");
            await ClickAsync(standalone.PreviewPanel, "Expand", false);
            Require(centerColumn.Width.IsStar && centerColumn.MinWidth == 160 && double.IsPositiveInfinity(centerColumn.MaxWidth) &&
                retainedBody.IsLoaded && IsPresented(retainedBody) && ReferenceEquals(VisualTreeHelper.GetParent(retainedBody), parent) &&
                retainedBody.Text == "Retained two-column preview",
                "Expanding a two-column preview must restore proportional width and the exact retained native body.");
        }
        finally
        {
            try { standalone.Dispose(); }
            finally { layout.Children.Remove(standaloneHost); await AdvanceLayoutAsync(); }
        }
    }

    /// <summary>Exercises native browser/inspector composition without allocating a preview pane or replacing its retained bodies.</summary>
    /// <returns>Completion after both fill choices and collapse orders preserve widths, identity, language and disposal boundaries.</returns>
    private async Task CheckBrowserInspectorWorkspaceAsync()
    {
        var layout = _root.Content as Grid ?? throw new InvalidOperationException("The probe layout is not mounted.");
        foreach (var fill in new[] { BrowserWorkspaceFillPanel.Browser, BrowserWorkspaceFillPanel.Inspector })
        {
            var body = new TextBox { Text = "Retained files", MinWidth = 0 };
            var options = new TextBox { Text = "Retained workflow options", MinWidth = 0 };
            var bodyLoads = 0;
            var bodyUnloads = 0;
            var optionLoads = 0;
            var optionUnloads = 0;
            body.Loaded += (_, _) => bodyLoads++;
            body.Unloaded += (_, _) => bodyUnloads++;
            options.Loaded += (_, _) => optionLoads++;
            options.Unloaded += (_, _) => optionUnloads++;
            var host = new Grid { MaxWidth = 760 };
            var workspace = new BrowserWorkspace
            {
                HasPreview = false, FillPanel = fill,
                InitialBrowserWidth = new GridLength(200), BrowserMinimumWidth = 120,
                InitialInspectorWidth = new GridLength(230), InspectorMinimumWidth = 120,
                BrowserContent = body, InspectorContent = options
            };
            try
            {
                workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.NoPreview." + fill);
                host.Children.Add(workspace);
                Grid.SetRow(host, 1);
                layout.Children.Add(host);
                await WaitForAsync(() => body.IsLoaded && options.IsLoaded && workspace.ActualWidth > 0,
                    "The browser/inspector workspace did not mount.");
                var columns = (Grid)workspace.FindName("ColumnsGrid");
                var left = (ColumnDefinition)workspace.FindName("LeftColumn");
                var right = (ColumnDefinition)workspace.FindName("RightColumn");
                var center = (ColumnDefinition)workspace.FindName("CenterColumn");
                var gap = (ColumnDefinition)workspace.FindName("RightGapColumn");
                var parent = VisualTreeHelper.GetParent(body);
                var optionsParent = VisualTreeHelper.GetParent(options);
                Require(center.MinWidth == 0 && center.ActualWidth == 0 && gap.ActualWidth == 0 &&
                    ((Border)workspace.FindName("PreviewCard")).Visibility == Visibility.Collapsed &&
                    workspace.PreviewPanel.Visibility == Visibility.Collapsed &&
                    ((GridSplitter)workspace.FindName("RightSplitter")).Visibility == Visibility.Collapsed,
                    "A missing preview must reserve no card, strip, width or second splitter boundary.");
                Require(AutomationProperties.GetAutomationId(workspace.BrowserPanel) == "PanelProbe.NoPreview." + fill + ".BrowserPanel" &&
                    AutomationProperties.GetAutomationId(workspace.InspectorPanel) == "PanelProbe.NoPreview." + fill + ".InspectorPanel",
                    "Both implemented panels must retain their stable native automation identities.");
                for (var order = 0; order < 2; order++)
                {
                    var first = order == 0 ? workspace.BrowserPanel : workspace.InspectorPanel;
                    var second = order == 0 ? workspace.InspectorPanel : workspace.BrowserPanel;
                    await ClickAsync(first, "Collapse", true);
                    Require((order == 0 ? right : left).Width.IsStar,
                        "The remaining expanded panel must receive available width.");
                    await ClickAsync(second, "Collapse", true);
                    Require(Math.Abs(left.MaxWidth - 36) < 1e-6 && Math.Abs(right.MaxWidth - 36) < 1e-6 &&
                        Math.Abs(left.ActualWidth - 36) < 0.01 && Math.Abs(right.ActualWidth - 36) < 0.01,
                        "Both collapsed panels must retain bounded native strips.");
                    _localization.Language.SetLanguage("fr-FR");
                    await AdvanceLayoutAsync();
                    workspace.Initialize(_localization, "Library", "Inspector", "PanelProbe.NoPreview." + fill);
                    Require(first.IsCollapsed && second.IsCollapsed,
                        "Repeating initialization must retain both collapsed states.");
                    Require(Part<TextBlock>(workspace.BrowserPanel, "TitleText").Text == "Biblioth\u00E8que" &&
                        Part<TextBlock>(workspace.InspectorPanel, "TitleText").Text == "Inspecteur",
                        "Language changes must refresh the same two panels without creating a preview.");
                    await ClickAsync(first, "Expand", false);
                    Require((order == 0 ? left : right).Width.IsStar,
                        "An expanded panel must fill while its neighbor remains collapsed.");
                    await ClickAsync(second, "Expand", false);
                    Require(fill == BrowserWorkspaceFillPanel.Browser
                            ? left.Width.IsStar && right.Width == new GridLength(230)
                            : right.Width.IsStar && left.Width == new GridLength(200),
                        "Both collapse orders must restore the configured fixed neighbor and primary fill.");
                    Require(Math.Abs(left.MinWidth - 120) < 1e-6 && Math.Abs(right.MinWidth - 120) < 1e-6 &&
                        ReferenceEquals(VisualTreeHelper.GetParent(body), parent) &&
                        ReferenceEquals(VisualTreeHelper.GetParent(options), optionsParent) &&
                        body.Text == "Retained files" && options.Text == "Retained workflow options" &&
                        bodyLoads == 1 && optionLoads == 1 && bodyUnloads == 0 && optionUnloads == 0,
                        "Layout and language transitions must preserve the original bodies, bounds and values.");
                    _localization.Language.SetLanguage("en-US");
                }
                var side = fill == BrowserWorkspaceFillPanel.Browser ? right : left;
                var fillColumn = fill == BrowserWorkspaceFillPanel.Browser ? left : right;
                host.MaxWidth = 430;
                side.Width = new GridLength(5000);
                await WaitForAsync(() => side.Width.Value < 5000 && columns.ActualWidth <= 430.01,
                    "The two-column clamp did not constrain the native host allocation.");
                var sessionWidth = side.Width;
                Require(side.Width.IsAbsolute && side.Width.Value >= side.MinWidth && fillColumn.Width.IsStar,
                    "The existing clamp must shrink only the fixed sidebar and preserve the fill minimum.");
                var sidePanel = fill == BrowserWorkspaceFillPanel.Browser ? workspace.InspectorPanel : workspace.BrowserPanel;
                await ClickAsync(sidePanel, "Collapse", true);
                await ClickAsync(sidePanel, "Expand", false);
                Require(side.Width == sessionWidth, "Expanding must restore the narrowed session width.");
                var nativeCollapse = Part<Button>(workspace.BrowserPanel, "CollapseButton");
                workspace.Dispose();
                var width = left.Width;
                Invoke(nativeCollapse);
                await AdvanceLayoutAsync();
                Require(left.Width == width, "Retired native button handlers must not mutate the columns.");
                var rejected = false;
                try { workspace.BrowserPanel.SetCollapsed(true); }
                catch (ObjectDisposedException) { rejected = true; }
                Require(rejected, "Direct collapse commands must reject a retired workspace panel.");
            }
            finally
            {
                _localization.Language.SetLanguage("en-US");
                try { workspace.Dispose(); }
                finally { layout.Children.Remove(host); await AdvanceLayoutAsync(); }
            }
        }
    }

    /// <summary>Restores the live Assets tree after a temporary compact allocation, even while its tab is hidden.</summary>
    private async Task CheckExploreAssetsTreeWidthAsync()
    {
        var layout = _root.Content as Grid ?? throw new InvalidOperationException("The probe layout is not mounted.");
        var host = new Grid { MaxWidth = 853 };
        var assets = new AssetBrowserLayout
        {
            UseExploreLayout = true,
            TreeContent = new TextBlock { Text = "Original folder" },
            GalleryContent = new TextBlock { Text = "Original files" },
            PreviewContent = new TextBlock { Text = "Original preview" }
        };
        var originalSize = AppWindow.Size;
        try
        {
            AppWindow.Resize(new SizeInt32((int)Math.Ceiling(1120 * _root.XamlRoot.RasterizationScale), originalSize.Height));
            assets.Initialize(_localization, null, "PanelProbe.ExploreAssets");
            var tree = (ColumnDefinition)assets.FindName("TreeColumn");
            host.Children.Add(assets);
            Grid.SetRow(host, 1);
            layout.Children.Add(host);
            await WaitForAsync(() => tree.ActualWidth == 184, "Assets did not lay out its initial 184-DIP tree.");

            host.MaxWidth = 781;
            await WaitForAsync(() => tree.ActualWidth is >= 180 and < 183.5, "The temporary compact host must constrain the live tree.");
            assets.Visibility = Visibility.Collapsed;
            host.MaxWidth = 853;
            await AdvanceLayoutAsync();
            assets.Visibility = Visibility.Visible;
            await WaitForAsync(() => tree.ActualWidth == 184, "Returning to Assets must restore the original tree width.");

            tree.Width = new GridLength(212);
            await WaitForAsync(() => tree.ActualWidth == 212, "The restored tree must still accept a new splitter width.");
            host.MaxWidth = 781;
            await WaitForAsync(() => tree.ActualWidth is >= 180 and < 183.5, "The chosen tree width must still respect a compact slot.");
            assets.TreePanel.SetCollapsed(true);
            host.MaxWidth = 853;
            await AdvanceLayoutAsync();
            assets.TreePanel.SetCollapsed(false);
            await WaitForAsync(() => tree.ActualWidth == 212, "Expanding the tree must restore the newest width after a compact layout.");
            Require(tree.Width == new GridLength(212), "The restored tree must keep the explicit splitter width.");
        }
        finally
        {
            try { await assets.DisposeAsync(); }
            finally
            {
                layout.Children.Remove(host);
                AppWindow.Resize(originalSize);
                await AdvanceLayoutAsync();
            }
        }
    }

    /// <summary>Observes actual mounted width clamping, then proves disposal stops subsequent layout-driven mutation.</summary>
    private async Task CheckClampAsync()
    {
        _clamp = new PanelWidthClamp(_columns, _leftColumn, _centerColumn, _rightColumn);
        try
        {
            _leftColumn.Width = new GridLength(5000);
            await WaitForAsync(() => _leftColumn.Width.Value < 5000, "The mounted clamp never reduced an overflowing native column.");
            Require(_leftColumn.Width.Value >= _leftColumn.MinWidth && _centerColumn.ActualWidth >= _centerColumn.MinWidth,
                "Clamping must preserve usable side and central minima.");
            _clamp.Dispose();
            _leftColumn.Width = new GridLength(5000);
            await AdvanceLayoutAsync();
            await AdvanceLayoutAsync();
            Require(_leftColumn.Width.Value == 5000, "A disposed clamp must not change width during later native layout passes.");
        }
        finally
        {
            _clamp.Dispose();
            _leftColumn.Width = new GridLength(260);
            _rightColumn.Width = new GridLength(260);
            await AdvanceLayoutAsync();
        }
    }

    /// <summary>Invokes a surviving native button after panel disposal and checks borrowed content remains usable.</summary>
    private async Task CheckDisposalAsync()
    {
        var collapse = Part<Button>(_left, "CollapseButton");
        var width = _leftColumn.Width;
        var changes = _changes;
        _left.Dispose();
        _left.Dispose();
        Invoke(collapse);
        await AdvanceLayoutAsync();
        Require(_leftColumn.Width == width && _changes == changes && Part<Border>(_left, "ExpandedCard").Visibility == Visibility.Visible,
            "Disposed button handlers must not mutate the mounted layout or publish a transition.");
        var rejected = false;
        try { _left.SetCollapsed(true); }
        catch (ObjectDisposedException) { rejected = true; }
        Require(rejected, "SetCollapsed must reject a permanently disposed panel.");
        await FocusAsync(_editor);
        _editor.Text = "Borrowed content still usable";
        Require(ReferenceEquals(_left.PanelContent, _body) && _editor.Text == "Borrowed content still usable",
            "Panel disposal must not dispose or clear the application's borrowed body.");
    }

    /// <summary>Invokes the production button through its actual native automation provider and awaits layout.</summary>
    /// <param name="panel">The mounted production panel.</param><param name="action">Collapse or Expand.</param>
    /// <param name="collapsed">The state the real click must eventually publish.</param>
    private async Task ClickAsync(CollapsiblePanel panel, string action, bool collapsed)
    {
        var button = Part<Button>(panel, action + "Button");
        Require(button.IsLoaded && button.IsEnabled && IsPresented(button), "The native action must be loaded, enabled and visible through its actual ancestry.");
        Invoke(button);
        await WaitForAsync(() => panel.IsCollapsed == collapsed, $"The native {action} action did not change panel state.");
        await AdvanceLayoutAsync();
    }

    /// <summary>Uses the SDK button peer's Invoke provider instead of directly calling a controller or raising a fake event.</summary>
    /// <param name="button">The existing mounted native button.</param>
    private static void Invoke(Button button)
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button)
            ?? throw new InvalidOperationException("The native button has no automation peer.");
        if (peer.GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke)
            throw new InvalidOperationException("The native button has no Invoke provider.");
        invoke.Invoke();
    }

    /// <summary>Reads an actual named part from the production control's own XAML namescope.</summary>
    /// <typeparam name="T">The expected native part type.</typeparam>
    /// <param name="panel">The production control.</param><param name="name">An authored part name.</param>
    /// <returns>The same native element constructed by its XAML.</returns>
    private static T Part<T>(CollapsiblePanel panel, string name) where T : FrameworkElement =>
        panel.FindName(name) as T ?? throw new InvalidOperationException($"Missing native panel part: {name}.");

    /// <summary>Checks actual visible ancestry so a hidden strip's button cannot substitute for a native action.</summary>
    /// <param name="element">The mounted native button or content being inspected.</param>
    /// <returns>Whether every visual ancestor is currently visible.</returns>
    private static bool IsPresented(UIElement element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is UIElement { Visibility: not Visibility.Visible }) return false;
        return true;
    }

    /// <summary>Reads focus only from this window's actual XAML root.</summary>
    /// <returns>The native focus target, or null when this root has none.</returns>
    private object? Focused() => FocusManager.GetFocusedElement(_root.XamlRoot);

    /// <summary>Requires a real successful focus transition before testing a panel's focus policy.</summary>
    /// <param name="control">An existing enabled native control in this window.</param>
    private async Task FocusAsync(Control control)
    {
        Require(control.Focus(FocusState.Programmatic), "The native control rejected initial focus.");
        await WaitForAsync(() => ReferenceEquals(Focused(), control), "The actual native focus target did not settle.");
    }

    /// <summary>Observes a condition over bounded actual dispatcher/layout passes rather than assuming a delay loaded a view.</summary>
    /// <param name="condition">The native state that must become true.</param><param name="message">Failure invariant.</param>
    private async Task WaitForAsync(Func<bool> condition, string message)
    {
        for (var pass = 0; pass < 128; pass++)
        {
            _shutdown.Token.ThrowIfCancellationRequested();
            if (condition()) return;
            await AdvanceLayoutAsync();
        }
        throw new InvalidOperationException(message);
    }

    /// <summary>Awaits a lower-priority UI callback and performs native layout on the still-mounted root.</summary>
    /// <returns>One observed layout pass, canceled by window shutdown or failed if the dispatcher cannot run it.</returns>
    private async Task AdvanceLayoutAsync()
    {
        var token = _shutdown.Token;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            try
            {
                token.ThrowIfCancellationRequested();
                _root.UpdateLayout();
                completion.TrySetResult();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { completion.TrySetCanceled(token); }
            catch (Exception exception) { completion.TrySetException(exception); }
        })) throw new InvalidOperationException("The native dispatcher rejected the layout observation.");
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
    }

    /// <summary>Counts an observed invariant and fails the current native scenario precisely.</summary>
    /// <param name="condition">Actual native/state observation.</param><param name="message">Required invariant.</param>
    private void Require(bool condition, string message)
    {
        _assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Cancels pending observations and attempts every owned attachment before native window destruction.</summary>
    /// <returns>Completion after run draining, panel/clamp disposal and language unsubscription.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _root.Loaded -= OnLoaded;
        Activated -= OnActivated;
        _shutdown.Cancel();
        _activated.TrySetCanceled();
        try { if (_run is not null) await _run; }
        catch (Exception exception) { ReportFailure(exception); }
        if (!_completed) ReportFailure(new InvalidOperationException("Native closure preceded all panel scenarios."));
        var closePrepared = true;
        if (_completed && _errors.Count == 0)
        {
            try { await PrepareSplitterShutdownAsync(); }
            catch (Exception exception) { ReportFailure(exception); closePrepared = false; }
        }
        var released = true;
        try { _splitter.Loaded -= OnSplitterLoaded; }
        catch (Exception exception) { ReportFailure(exception); released = false; }
        try { _splitter.Unloaded -= OnSplitterUnloaded; }
        catch (Exception exception) { ReportFailure(exception); released = false; }
        _left.CollapsedChanged -= OnCollapsedChanged;
        _body.Loaded -= OnBodyLoaded;
        _body.Unloaded -= OnBodyUnloaded;
        released &= Release(_clamp) && closePrepared;
        released &= Release(_left);
        released &= Release(_right);
        if (_shutdownNamePrepared)
        {
            try
            {
                SplitterPresentation.SetLocalizedName(_splitter, "Queued immediately before native window closure");
                _shutdownNameQueued = true;
            }
            catch (Exception exception) { ReportFailure(exception); released = false; }
        }
        released &= Release(_localization);
        _released = released;
        _shutdown.Dispose();
    }

    /// <summary>Establishes an owned binding on the still-mounted splitter before deliberately queuing final name work at closure.</summary>
    /// <remarks>The ordinary probe run has already drained. Bounded actual frame observations do not await that run or reuse its canceled token.</remarks>
    /// <returns>Completion after verifying the actual mounted binding; failure prevents a successful release claim.</returns>
    private async Task PrepareSplitterShutdownAsync()
    {
        _splitter.ClearValue(AutomationProperties.NameProperty);
        _splitter.ClearValue(SplitterPresentation.NameKeyProperty);
        Slfx77.Multitool.WinUI.Localization.Localization.SetContext(_splitter, _localization);
        _splitter.Style = (Style)Application.Current.Resources["MultitoolColumnSplitterStyle"];
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < TimeSpan.FromSeconds(5))
        {
            _shutdownPreparationPasses++;
            await AdvanceSplitterFrameAsync(CancellationToken.None);
            if (!_splitter.IsLoaded || _splitter.GetBindingExpression(AutomationProperties.NameProperty) is null)
                continue;
            _splitter.Unloaded += OnShutdownSplitterUnloaded;
            _shutdownNamePrepared = true;
            return;
        }
        throw new InvalidOperationException("Queued closure work requires a still-mounted splitter with an actual native binding.");
    }

    /// <summary>Observes one actual native composition frame, then lays out the retained root on its UI thread.</summary>
    /// <param name="token">The existing case cancellation, or no cancellation while the drained window prepares closure.</param>
    /// <returns>Completion after a Rendering event within five seconds and native layout; neither proves a name or loaded state.</returns>
    /// <remarks>The temporary static event handler is removed in finally on the captured UI context. No window, source or playback owner is added.</remarks>
    private async Task AdvanceSplitterFrameAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Count only the first actual frame for this observation; do not query native bindings from the callback.
        EventHandler<object> onRendering = (_, _) =>
        {
            if (completion.TrySetResult()) _splitterRenderFrames++;
        };

        CompositionTarget.Rendering += onRendering;
        try { await completion.Task.WaitAsync(TimeSpan.FromSeconds(5), token); }
        finally { CompositionTarget.Rendering -= onRendering; }
        token.ThrowIfCancellationRequested();
        _root.UpdateLayout();
    }

    /// <summary>Records native unloading during closure without touching the disconnected binding or peer.</summary>
    /// <param name="sender">The retained splitter.</param><param name="args">Its actual Unloaded notification.</param>
    private void OnShutdownSplitterUnloaded(object sender, RoutedEventArgs args)
    {
        _splitter.Unloaded -= OnShutdownSplitterUnloaded;
        _shutdownSplitterUnloaded = true;
        if (_closed) WriteReport();
    }

    /// <summary>Attempts one independent owner so its failure cannot skip later resources.</summary>
    /// <param name="owner">The optional attachment owned by this probe.</param>
    /// <returns>Whether this disposal completed without failure.</returns>
    private bool Release(IDisposable? owner)
    {
        try { owner?.Dispose(); return true; }
        catch (Exception exception) { ReportFailure(exception); return false; }
    }

    /// <summary>Records real closure after the existing window lifetime has drained its owners.</summary>
    /// <param name="sender">This destroyed native window.</param><param name="args">Actual Closed notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _closed = true;
        WriteReport();
    }

    /// <summary>Retains bounded failure evidence and marks this process unsuccessful.</summary>
    /// <param name="exception">The actual assertion, dispatch or cleanup failure.</param>
    private void ReportFailure(Exception exception)
    {
        Environment.ExitCode = 1;
        if (_errors.Count < 16) _errors.Add(exception.ToString());
        Console.Error.WriteLine(exception);
    }

    /// <summary>Writes observations to the new reserved report without claiming external payload correspondence.</summary>
    private void WriteReport()
    {
        try
        {
            var report = new
            {
                probe = "collapsible-panel", processId = Environment.ProcessId, uiThread = DispatcherQueue.HasThreadAccess,
                galleryAssembly = typeof(CollapsiblePanelProbeWindow).Assembly.FullName,
                sharedAssembly = typeof(CollapsiblePanel).Assembly.FullName,
                completed = _completed, released = _released, closed = _closed,
                passed = _completed && _released && _closed && _errors.Count == 0 && _cases.Count == ExpectedCases
                    && _shutdownNamePrepared && _shutdownNameQueued,
                assertions = _assertions, cases = _cases, selectorMeasurements = _selectorMeasurements,
                splitterResourceDiagnostics = _splitterResourceDiagnostics, errors = _errors,
                splitterLifecycle = new { loads = _splitterLoads, unloads = _splitterUnloads, nameChanges = _splitterNameChanges,
                    shutdownBindingPrepared = _shutdownNamePrepared, shutdownNameQueued = _shutdownNameQueued,
                    shutdownUnloadedObserved = _shutdownSplitterUnloaded, shutdownPreparationPasses = _shutdownPreparationPasses,
                    observedRenderFrames = _splitterRenderFrames,
                    readiness = _splitterLifecycleReadiness },
                limitations = new[] { "Native automation invocation is not a physical pointer/keyboard-input test.",
                    "No assets, media playback, preferences, cross-window behavior or consumer parity are exercised.",
                    "Larger probe fonts exercise native measurement; the operating system text-scale setting is not changed.",
                    "Source and binary correspondence require the launcher's separate commit/PDB/hash receipt.",
                    "Window Closed and splitter Unloaded ordering is observed, not assumed; queued close work does not prove the actual AWE consumer teardown." }
            };
            File.WriteAllText(_reportPath, JsonSerializer.Serialize(report, ReportOptions), new UTF8Encoding(false));
        }
        catch (Exception exception) { ReportFailure(exception); }
    }

    /// <summary>Uses the same retained cleanup task when explicitly retired by the gallery application.</summary>
    /// <returns>The existing window lifetime's cleanup operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
