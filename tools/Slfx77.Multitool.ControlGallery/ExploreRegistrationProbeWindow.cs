using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises registered Explore routes against retained native panes and the existing global application shell.</summary>
/// <remarks>No assets or preferences are loaded. The launcher owns timeout and payload correspondence.</remarks>
internal sealed class ExploreRegistrationProbeWindow : Window, IAsyncDisposable
{
    private const int ExpectedCases = 16;
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private static readonly string[] ProbeLimitations =
    [
        "API/native visibility checks do not exercise physical keyboard or pointer input.",
        "No actual AWE sources, asynchronous renderers, playback, export or preferences are exercised.",
        "Source and payload correspondence require the launcher's separate commit/PDB/hash receipt."
    ];
    private readonly string _reportPath;
    private readonly ApplicationShell _frame = new() { Title = "Explore registration probe" };
    private readonly ExploreShell _shell = new();
    private readonly Grid _workspace = new();
    private readonly Border _settings = new() { Child = new TextBlock { Text = "Independent settings" }, Visibility = Visibility.Collapsed };
    private readonly LocalizationController _localization = new(new DisplayLanguage(CreateCatalog, language: "en-US"));
    private readonly Dictionary<string, TextBox> _panes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _factories = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _visibilityTokens = new(StringComparer.Ordinal);
    private readonly List<string> _activity = new();
    private readonly List<string> _variants = new();
    private readonly List<string> _viewEvents = new();
    private readonly List<ExplorePresentation?> _effectiveEvents = new();
    private List<ExplorePresentation?>? _activityObservations;
    private readonly List<object> _cases = new();
    private readonly List<string> _errors = new();
    private readonly CancellationTokenSource _shutdown = new();
    private readonly WindowLifetime _lifetime;
    private readonly PresentationActivity _modelActivity;
    private Task? _run;
    private int _assertions;
    private int _visibilityChanges;
    private int _modelDepartures;
    private int _loads;
    private int _unloads;
    private bool _reenterModels;
    private bool _failModelsStop;
    private bool _failArchiveVariant;
    private bool _failArchiveStart;
    private bool _observeArchiveVariantStop;
    private bool _archiveStoppedBeforeVariant;
    private bool _closing;
    private bool _completed;
    private bool _released;
    private bool _closed;

    /// <summary>Reserves evidence, registers existing native pane instances and mounts them once.</summary>
    /// <param name="reportPath">A new report in an existing directory; existing evidence is never overwritten.</param>
    public ExploreRegistrationProbeWindow(string reportPath)
    {
        _reportPath = Path.GetFullPath(reportPath);
        using var reservation = File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        _shell.WorkspaceContent = _workspace;
        foreach (var id in new[] { "Scripts", "Levels", "Scenes", "Gen4", "Models", "Textures", "Audio", "Archive" }) AddPane(id);
        _shell.RegisterRoute(new("Scripts", "data", new("Scripts"), IsDefault: true));
        AddRoute("Levels", "maps", true); AddRoute("Scenes", "maps"); AddRoute("Gen4", "maps");
        AddRoute("Models", "assets"); AddRoute("Textures", "assets", true); AddRoute("Audio", "assets");
        foreach (var item in _shell.NavigationItems) _frame.ExploreNavigationItem.MenuItems.Add(item);
        var content = new Grid();
        content.Children.Add(_shell); content.Children.Add(_settings);
        _frame.Workspace = content;
        _frame.BindLocalization(_localization);
        _frame.Navigation.SelectionChanged += OnNavigationChanged;
        _shell.SelectedViewChanged += OnViewChanged;
        _shell.EffectivePresentationChanged += OnEffectivePresentationChanged;
        _modelActivity = new PresentationActivity(_panes["Models"], OnModelDeactivated);
        _shell.SetHostActive(true);
        _frame.Navigation.SelectedItem = _shell.SelectedNavigationItem;
        Content = _frame;
        AppWindow.Resize(new SizeInt32(1100, 760));
        _lifetime = new WindowLifetime(this, _frame, ReleaseOwnersAsync, ReportFailure);
        _frame.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Creates application-only route keys, deliberately absent from SharedStrings.</summary>
    /// <param name="culture">The display culture.</param><param name="pseudo">Whether expansion is requested.</param>
    /// <returns>The immutable fixture catalog.</returns>
    private static StringCatalog CreateCatalog(CultureInfo culture, bool pseudo) => new(
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string>
            {
                ["Source.Empty"] = "Open a source",
                ["Route.Levels"] = "Levels", ["Route.Scenes"] = "Scenes", ["Route.Gen4"] = "Grids",
                ["Route.Models"] = "Models", ["Route.Textures"] = "Textures", ["Route.Audio"] = "Audio"
            }
        }, culture, pseudo);

    /// <summary>Registers one application-mounted editor with independently counted native events.</summary>
    /// <param name="id">The fixture pane identity.</param>
    private void AddPane(string id)
    {
        var pane = new TextBox { Text = id + " retained source", AcceptsReturn = true, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(pane, "WorkflowProbe.Pane." + id);
        pane.Loaded += OnPaneLoaded; pane.Unloaded += OnPaneUnloaded;
        _visibilityTokens.Add(id, pane.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, OnPaneVisibilityChanged));
        _panes.Add(id, pane); _workspace.Children.Add(pane); _factories.Add(id, 0);
        _shell.RegisterPane(new(id, () => { _factories[id]++; return pane; },
            active => TrackActivity(id, active), variant => TrackVariant(id, variant)));
    }

    /// <summary>Adds a native child using the borrowed application-language controller.</summary>
    /// <param name="id">The pane and route identity.</param><param name="view">Its parent.</param><param name="isDefault">Whether this is the initial child.</param>
    private void AddRoute(string id, string view, bool isDefault = false) => _shell.RegisterRoute(
        new(id, view, new(id), "Route." + id, "Explore." + view + "." + id, isDefault), _localization);

    /// <summary>Records activity attempts and supplies controlled failure and cross-parent reentrancy.</summary>
    /// <param name="id">The pane identity.</param><param name="active">The requested activity.</param>
    private void TrackActivity(string id, bool active)
    {
        _activityObservations?.Add(_shell.EffectivePresentation);
        _activity.Add(id + ":" + active);
        if (id == "Archive" && active && _failArchiveStart)
        {
            _failArchiveStart = false;
            throw new InvalidOperationException("Controlled Archive activation failure.");
        }
        if (id == "Models" && !active && _failModelsStop)
        {
            _failModelsStop = false;
            throw new InvalidOperationException("Controlled Models deactivation failure.");
        }
        if (id == "Models" && active && _reenterModels) { _reenterModels = false; _shell.SelectRoute("Scenes"); }
    }

    /// <summary>Records variants and rejects one controlled archive command.</summary>
    /// <param name="id">The pane identity.</param><param name="variant">The opaque variant.</param>
    private void TrackVariant(string id, string? variant)
    {
        _variants.Add(id + ":" + (variant ?? "ordinary"));
        if (id == "Archive" && _observeArchiveVariantStop)
        {
            _observeArchiveVariantStop = false;
            _archiveStoppedBeforeVariant = _activity[^1] == "Archive:False";
        }
        if (id == "Archive" && _failArchiveVariant)
        {
            _failArchiveVariant = false;
            throw new InvalidOperationException("Controlled Archive variant failure.");
        }
    }

    /// <summary>Routes the existing native global navigation without adding another owner.</summary>
    /// <param name="sender">The native navigation.</param><param name="args">Its actual selection event.</param>
    private void OnNavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_closing) return;
        if (ReferenceEquals(args.SelectedItem, _frame.SettingsNavigationItem))
        {
            _shell.SetHostActive(false); _shell.Visibility = Visibility.Collapsed; _settings.Visibility = Visibility.Visible;
        }
        else if (_shell.TrySelectNavigationItem(args.SelectedItem) || ReferenceEquals(args.SelectedItem, _frame.ExploreNavigationItem))
        {
            _settings.Visibility = Visibility.Collapsed; _shell.Visibility = Visibility.Visible; _shell.SetHostActive(true);
        }
    }

    /// <summary>Records actual parent notifications for stale-event checks.</summary>
    /// <param name="sender">The existing shell.</param><param name="view">Its reported parent.</param>
    private void OnViewChanged(object? sender, string view) => _viewEvents.Add(view);
    /// <summary>Records only the shell's settled successful presentation at notification time.</summary>
    /// <param name="sender">The existing shell.</param><param name="args">The snapshot-free notification.</param>
    private void OnEffectivePresentationChanged(object? sender, EventArgs args) => _effectiveEvents.Add(_shell.EffectivePresentation);
    /// <summary>Counts native mounting.</summary><param name="sender">The pane.</param><param name="args">Its Loaded event.</param>
    private void OnPaneLoaded(object sender, RoutedEventArgs args) => _loads++;
    /// <summary>Counts native removal.</summary><param name="sender">The pane.</param><param name="args">Its Unloaded event.</param>
    private void OnPaneUnloaded(object sender, RoutedEventArgs args) => _unloads++;
    /// <summary>Counts native visibility changes.</summary><param name="sender">The pane.</param><param name="property">The observed property.</param>
    private void OnPaneVisibilityChanged(DependencyObject sender, DependencyProperty property) => _visibilityChanges++;
    /// <summary>Counts settled departures reported by the production media-presentation observer.</summary>
    private void OnModelDeactivated() => _modelDepartures++;

    /// <summary>Starts after mounting and closes through the existing lifetime after the run drains.</summary>
    /// <param name="sender">The mounted shell.</param><param name="args">Its Loaded event.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _frame.Loaded -= OnLoaded;
        if (_closing) return;
        _run = RunAsync(); await _run; await _lifetime.CloseAsync();
    }

    /// <summary>Runs bounded native routing cases without files, settings or private corpora.</summary>
    /// <returns>Completion before native closure.</returns>
    private async Task RunAsync()
    {
        try
        {
            await AdvanceLayoutAsync();
            await RunCaseAsync("retained-factories-and-defaults", CheckDefaultsAsync);
            await RunCaseAsync("identity-and-registration-rejections", CheckRegistrationAsync);
            await RunCaseAsync("idempotent-navigation-and-localization", CheckIdempotenceAsync);
            await RunCaseAsync("inactive-settings-and-atomic-availability", CheckSettingsAsync);
            await RunCaseAsync("archive-variants-and-child-restoration", CheckArchiveAsync);
            await RunCaseAsync("native-policy-reentrant-selection", CheckPolicyReentrancyAsync);
            await RunCaseAsync("callback-reentrant-selection", CheckReentrancyAsync);
            await RunCaseAsync("failed-activity-retry", CheckActivityFailureAsync);
            await RunCaseAsync("failed-variant-retry", CheckVariantFailureAsync);
            await RunCaseAsync("failed-activation-before-variant", CheckFailedActivationVariantAsync);
            await RunCaseAsync("effective-retention-settings-and-variants", CheckEffectiveRetentionAsync);
            await RunCaseAsync("effective-failures-and-retry", CheckEffectiveFailuresAsync);
            await RunCaseAsync("effective-reentrant-callback-and-policy", CheckEffectiveReentrancyAsync);
            await RunCaseAsync("effective-observer-reentrancy-and-failure", CheckEffectiveObserversAsync);
            await RunCaseAsync("effective-observer-oscillation-bound", CheckEffectiveOscillationAsync);
            await RunCaseAsync("compact-property-row-and-wide-alignment", CheckPropertyRowsAsync);
            _completed = true;
        }
        catch (Exception exception) { ReportFailure(exception); }
        WriteReport();
    }

    /// <summary>Retains each scenario's real assertions and errors while preserving cleanup.</summary>
    /// <param name="name">The case identity.</param><param name="check">Its bounded native check.</param><returns>The recorded check completion.</returns>
    private async Task RunCaseAsync(string name, Func<Task> check)
    {
        var start = _assertions;
        try
        {
            Require(DispatcherQueue.HasThreadAccess && !_closing, "The case requires its live UI thread.");
            await check(); _cases.Add(new { name, passed = true, assertions = _assertions - start });
        }
        catch (Exception exception)
        {
            _cases.Add(new { name, passed = false, assertions = _assertions - start, error = exception.ToString() });
            ReportFailure(new InvalidOperationException("Explore case failed: " + name, exception));
        }
    }

    /// <summary>Checks default routes, legacy parent APIs and original native pane identity.</summary>
    private async Task CheckDefaultsAsync()
    {
        var toolbar = new SourceToolbar { SourcePath = "example.dat" };
        toolbar.SetLocalization(_localization, "Source.Empty");
        var header = new ExplorePageHeader { SourceLabel = "AWE", PlatformLabel = "PC", Toolbar = toolbar };
        _shell.SourceHeader = header;
        await AdvanceLayoutAsync();
        var path = (TextBox)toolbar.FindName("SourcePathText");
        var origin = path.TransformToVisual(header).TransformPoint(default);
        var width = path.ActualWidth;
        var label = (TextBlock)toolbar.FindName("DetectedGame");
        var badge = (Border)toolbar.FindName("PlatformBadge");
        var source = (TextBlock)toolbar.FindName("SourceLabel");
        var detected = (TextBlock)toolbar.FindName("DetectedLabel");
        var gamePeer = FrameworkElementAutomationPeer.CreatePeerForElement(label);
        var platformPeer = FrameworkElementAutomationPeer.CreatePeerForElement((TextBlock)badge.Child);
        Require(gamePeer?.GetName() == "AWE" && platformPeer?.GetName() == "PC" &&
            ReferenceEquals(AutomationProperties.GetLabeledBy(path), source),
            "Automation must read the detected game and platform separately and retain the path field's label.");
        Require(Math.Abs(source.TransformToVisual(header).TransformPoint(default).X -
            detected.TransformToVisual(header).TransformPoint(default).X) < .1 &&
            badge.Visibility == Visibility.Visible && ((TextBlock)badge.Child).Text == "PC",
            "Source and Detected must share a label column with the platform displayed beside the game.");
        var position = label.TransformToVisual(header).TransformPoint(default);
        Require(width > 0 && label.ActualHeight > 0 && position.Y >= origin.Y + path.ActualHeight &&
            Math.Abs(origin.X - position.X) < .1, "The game name must align below the path input.");
        header.SourceLabel = "The Elder Scrolls III: Morrowind - Game of the Year Edition";
        await AdvanceLayoutAsync();
        var renamed = path.TransformToVisual(header).TransformPoint(default);
        Require(Math.Abs(origin.X - renamed.X) < .1 && Math.Abs(width - path.ActualWidth) < .1 &&
            Math.Abs(label.TransformToVisual(header).TransformPoint(default).X - renamed.X) < .1,
            "A longer game name must preserve the path's left edge and available width.");
        Require(gamePeer?.GetName() == header.SourceLabel,
            "Automation must report the replacement game name.");

        header.PlatformLabel = null;
        Require(badge.Visibility == Visibility.Collapsed && label.Visibility == Visibility.Visible,
            "An unknown platform must leave no badge.");
        header.SourceLabel = string.Empty;
        Require(detected.Visibility == Visibility.Collapsed && ((Grid)toolbar.FindName("Detection")).Visibility == Visibility.Collapsed,
            "Clearing the game must hide both sides of the detection row.");
        header.SourceLabel = "AWE";
        Require(detected.Visibility == Visibility.Visible && label.Text == "AWE",
            "The source row must accept a new detection result.");
        Require(_factories.Values.All(count => count == 1), "Every factory must execute once.");
        Require(_shell.SelectedView == "data" && _shell.SelectedPresentation == new ExplorePresentation("Scripts"), "Data must resolve its parent-only default.");
        Require(ReferenceEquals(_shell.SelectedNavigationItem, _shell.SelectedRouteNavigationItem), "Parent-only routes preserve legacy parent selection.");
        Require(_panes.Values.All(pane => ReferenceEquals(VisualTreeHelper.GetParent(pane), _workspace)), "Panes must retain their application-owned native parent.");
        _shell.SelectedView = "maps"; await AdvanceLayoutAsync();
        Require(OnlyVisible("Levels"), "Maps must resolve its Levels default.");
        _shell.SelectedView = "assets"; await AdvanceLayoutAsync();
        Require(OnlyVisible("Textures"), "Assets must resolve its Textures default.");
        Require(path.IsLoaded && path.Text == "example.dat" && ReferenceEquals(header.Toolbar, toolbar),
            "The source toolbar must stay mounted across Data, Maps and Assets.");
        Require(_shell.NavigationItems.Count == 3 && _shell.SelectedNavigationItem.Tag as string == "assets", "Legacy parent items and tags must remain unchanged.");

        using var assetGallery = new ThumbnailGallery();
        await using var assetViews = new BrowserViewSelector(thumbnailsFirst: true);
        await assetViews.InitializeAsync(assetGallery, _localization);
        var details = ((StackPanel)assetViews.Content).Children.OfType<ToggleButton>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "Browser.View.List");
        var detailsPeer = FrameworkElementAutomationPeer.CreatePeerForElement(details);
        Require(detailsPeer?.GetName() == "Details" && Equals(ToolTipService.GetToolTip(details), "Details") &&
            details.Content is FontIcon, "The Assets Details icon must expose its reviewed name to automation and tooltips.");
    }

    /// <summary>Rejects ambiguous identities and failing factories before publishing their registration.</summary>
    private Task CheckRegistrationAsync()
    {
        var before = _shell.SelectedPresentation; var calls = 0;
        Reject<ArgumentException>(() => _shell.RegisterPane(new("Models", () => { calls++; return new TextBox(); })));
        Require(calls == 0, "Duplicate pane IDs must be rejected before invoking factories.");
        Reject<ArgumentException>(() => _shell.RegisterPane(new("DuplicateElement", () => _panes["Models"])));
        Reject<InvalidOperationException>(() => _shell.RegisterPane(new("Throwing", () => throw new InvalidOperationException("Controlled factory failure."))));
        Reject<InvalidOperationException>(() => _shell.RegisterPane(new("Reentrant", () => { _shell.SelectRoute("Audio"); return new TextBox(); })));
        Reject<ArgumentException>(() => _shell.RegisterRoute(new("Models", "assets", new("Models"))));
        Reject<ArgumentException>(() => _shell.RegisterRoute(new("BadPane", "assets", new("Throwing"))));
        Reject<ArgumentException>(() => _shell.RegisterRoute(new("BadParent", "unknown", new("Models"))));
        Reject<ArgumentException>(() => _shell.RegisterRoute(new("DuplicateDefault", "maps", new("Scenes"), IsDefault: true)));
        Reject<ArgumentException>(() => _shell.RegisterRoute(new("DuplicateAutomation", "maps", new("Scenes"), "Route.Scenes", "Explore.assets"), _localization));
        Reject<ArgumentException>(() => _shell.RegisterRoute(new("DuplicateChildAutomation", "maps", new("Scenes"), "Route.Scenes", "Explore.assets.Models"), _localization));
        Require(_shell.SelectedPresentation == before, "Failed registrations must preserve selection.");
        var foreign = new NavigationViewItem { Tag = "Models" };
        AutomationProperties.SetAutomationId(foreign, "Explore.assets.Models");
        Require(!_shell.TrySelectNavigationItem(foreign), "A foreign child with matching IDs must be rejected.");
        Require(!_shell.TrySelectNavigationItem(new NavigationViewItem { Tag = "assets" }), "A foreign parent with a matching tag must be rejected.");
        return Task.CompletedTask;
    }

    /// <summary>Checks native state retention, zero visibility churn and unopened child-menu localization.</summary>
    private async Task CheckIdempotenceAsync()
    {
        _shell.SelectRoute("Models"); await AdvanceLayoutAsync();
        _panes["Models"].Text = "independent direct model catalog"; _panes["Models"].Select(4, 6);
        var changes = _visibilityChanges; var activity = _activity.Count; var variants = _variants.Count;
        var departures = _modelDepartures; var loads = _loads; var unloads = _unloads;
        var child = _shell.SelectedRouteNavigationItem;
        _shell.SelectRoute("Models"); _shell.SelectedView = "assets";
        Require(_shell.TrySelectNavigationItem(_shell.SelectedNavigationItem), "The actual parent must remain selectable.");
        _shell.SetHostActive(true);
        _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
        _shell.RefreshLocalization(SharedStrings.Create(_localization.Language.Culture, true)); await AdvanceLayoutAsync();
        Require((string)child.Content == _localization.Language.GetString("Route.Models"), "Child captions must use the application catalog.");
        Require((string)Child("maps", "Scenes").Content == _localization.Language.GetString("Route.Scenes"), "Unopened menus must receive live application captions.");
        _localization.Language.SetLanguage("en-US");
        _shell.RefreshLocalization(SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))); await AdvanceLayoutAsync();
        Require(_activity.Count == activity && _variants.Count == variants, "Same-route and language updates must run no presentation callbacks.");
        Require(_visibilityChanges == changes && _modelDepartures == departures, "Same-route and language updates must cause no visibility change or media departure.");
        Require(_loads == loads && _unloads == unloads && ReferenceEquals(child, _shell.SelectedRouteNavigationItem), "Panes and navigation items must stay mounted and retained.");
        Require(_panes["Models"].Text == "independent direct model catalog" && _panes["Models"].SelectionStart == 4 && _panes["Models"].SelectionLength == 6, "Independent catalog text and native selection must survive.");
        Require(_factories.Values.All(count => count == 1), "Navigation must not rerun factories.");
    }

    /// <summary>Changes source policy while Settings owns global selection and checks validation-before-publication.</summary>
    private async Task CheckSettingsAsync()
    {
        _frame.Navigation.SelectedItem = _frame.SettingsNavigationItem; await AdvanceLayoutAsync();
        Require(!_shell.IsHostActive && _panes.Values.All(pane => pane.Visibility == Visibility.Collapsed), "Settings must deactivate Explore.");
        var starts = _activity.Count(value => value.EndsWith(":True", StringComparison.Ordinal));
        var hidden = new List<string> { "maps" };
        _shell.ApplyAvailability(new(hidden, Array.Empty<string>(), new Dictionary<string, ExplorePresentation>())); hidden.Clear();
        Require(_shell.NavigationItems.Single(item => (string)item.Tag == "maps").Visibility == Visibility.Collapsed, "Availability must copy caller collections.");
        Require(ReferenceEquals(_frame.Navigation.SelectedItem, _frame.SettingsNavigationItem) && !_shell.IsHostActive, "Background policy changes must retain Settings selection.");
        Require(_activity.Count(value => value.EndsWith(":True", StringComparison.Ordinal)) == starts, "Background changes must not activate previews.");
        var before = _shell.SelectedPresentation;
        Reject<ArgumentException>(() => _shell.ApplyAvailability(new(["assets"], ["missing"], new Dictionary<string, ExplorePresentation>())));
        Require(_shell.SelectedPresentation == before && _shell.SelectedView == "assets", "Invalid policy must preserve the complete prior selection.");
        _shell.ApplyAvailability(FolderPolicy()); _frame.Navigation.SelectedItem = Child("assets", "Audio"); await AdvanceLayoutAsync();
        Require(OnlyVisible("Audio") && _activity.Last(value => value.EndsWith(":True", StringComparison.Ordinal)) == "Audio:True", "Return must activate the chosen new pane.");
        Require(_activity.Count(value => value.EndsWith(":True", StringComparison.Ordinal)) == starts + 1, "Return must not transiently reactivate the old pane.");
    }

    /// <summary>Uses one Archive pane for two variants and restores remembered folder children afterwards.</summary>
    private async Task CheckArchiveAsync()
    {
        _shell.SelectRoute("Models"); _shell.ApplyAvailability(ArchivePolicy()); await AdvanceLayoutAsync();
        Require(OnlyVisible("Archive") && _shell.SelectedPresentation == new ExplorePresentation("Archive", "assets"), "Archive Assets must use the retained Archive pane.");
        Require(ReferenceEquals(_shell.SelectedRouteNavigationItem, _shell.SelectedNavigationItem), "Overrides must retain the existing parent navigation item.");
        Require(!_shell.TrySelectNavigationItem(Child("assets", "Models")), "Overridden children must not be selectable.");
        var variants = _variants.Count;
        _shell.SelectedView = "data"; await AdvanceLayoutAsync();
        Require(OnlyVisible("Archive") && _variants.Count == variants + 1 && _variants[^1] == "Archive:data", "Data must apply its distinct variant once.");
        _shell.SelectedView = "data";
        Require(_variants.Count == variants + 1, "Repeated Data selection must not reapply the variant.");
        _shell.SelectedView = "assets"; _shell.ApplyAvailability(FolderPolicy()); await AdvanceLayoutAsync();
        Require(OnlyVisible("Models") && _panes["Models"].Text == "independent direct model catalog", "Folder return must restore the remembered Models route and content.");
        Require(_factories["Archive"] == 1, "Archive variants must use one factory instance.");
    }

    /// <summary>Uses an actual native visibility callback to select a route during multi-item policy publication.</summary>
    private async Task CheckPolicyReentrancyAsync()
    {
        _shell.SelectRoute("Levels");
        var parent = _shell.NavigationItems.Single(item => (string)item.Tag == "data");
        var hiddenNext = _shell.NavigationItems.Single(item => (string)item.Tag == "maps");
        var callbacks = 0; var starts = _activity.Count(value => value.EndsWith(":True", StringComparison.Ordinal));
        var startsInside = -1;
        var hiddenParentRejected = false;
        var token = parent.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) =>
        {
            if (parent.Visibility != Visibility.Collapsed) return;
            callbacks++; hiddenParentRejected = !_shell.TrySelectView(hiddenNext); _shell.SelectRoute("Audio");
            startsInside = _activity.Count(value => value.EndsWith(":True", StringComparison.Ordinal));
        });
        try { _shell.ApplyAvailability(new(["data", "maps"], Array.Empty<string>(), new Dictionary<string, ExplorePresentation>())); }
        finally { parent.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token); }
        await AdvanceLayoutAsync();
        Require(callbacks == 1 && startsInside == starts, "Native policy callbacks must not activate a partial or intermediate presentation.");
        Require(hiddenParentRejected, "Logical parent unavailability must apply before its native Visibility setter runs.");
        Require(OnlyVisible("Audio") && _activity.Count(value => value.EndsWith(":True", StringComparison.Ordinal)) == starts + 1, "Only the final callback-selected route may activate.");
        _shell.ApplyAvailability(FolderPolicy());
    }

    /// <summary>Changes parents from inside activation and rejects stale final visibility or parent notifications.</summary>
    private async Task CheckReentrancyAsync()
    {
        _shell.SelectRoute("Models"); _shell.SelectRoute("Scripts"); _viewEvents.Clear();
        var activityStart = _activity.Count;
        _reenterModels = true;
        _shell.SelectedView = "assets"; await AdvanceLayoutAsync();
        Require(_shell.SelectedPresentation == new ExplorePresentation("Scenes") && OnlyVisible("Scenes"), "The newer reentrant route must own final presentation.");
        Require(_activity[^1] == "Scenes:True" && _activity.Skip(activityStart).SequenceEqual(["Scripts:False", "Models:True", "Models:False", "Scenes:True"]),
            "The transient Models activation must be retired before the final Scenes activation.");
        Require(_viewEvents.Count > 0 && _viewEvents.All(view => view == "maps"), "Parent notifications must never publish the stale outer assets request.");
    }

    /// <summary>Checks failed deactivation prevents incoming activation until a successful retry.</summary>
    private async Task CheckActivityFailureAsync()
    {
        _shell.SelectRoute("Models"); _failModelsStop = true;
        var starts = _activity.Count(value => value == "Audio:True");
        Reject<AggregateException>(() => _shell.SelectRoute("Audio"));
        Require(_activity.Count(value => value == "Audio:True") == starts && _panes.Values.All(pane => pane.Visibility == Visibility.Collapsed), "A failed stop must suppress incoming activation and hide presentation.");
        _shell.SetHostActive(true); await AdvanceLayoutAsync();
        Require(OnlyVisible("Audio") && _activity.Count(value => value == "Audio:True") == starts + 1, "A later reconciliation must retry the failed stop.");
    }

    /// <summary>Checks a rejected variant remains unapplied and can be retried without another pane instance.</summary>
    private async Task CheckVariantFailureAsync()
    {
        _shell.SelectRoute("Scripts");
        _failArchiveVariant = true;
        Reject<AggregateException>(() => _shell.ApplyAvailability(ArchivePolicy()));
        Require(_panes.Values.All(pane => pane.Visibility == Visibility.Collapsed), "Failed variants must not expose unprepared presentation.");
        var attempts = _variants.Count(value => value == "Archive:data");
        _shell.SetHostActive(true); await AdvanceLayoutAsync();
        Require(OnlyVisible("Archive") && _variants.Count(value => value == "Archive:data") == attempts + 1, "A failed variant must be retried.");
        _shell.ApplyAvailability(FolderPolicy()); _shell.SetHostActive(false); await AdvanceLayoutAsync();
        Require(_panes.Values.All(pane => pane.Visibility == Visibility.Collapsed) && _factories.Values.All(count => count == 1), "Deactivation must retain application-owned pane instances.");
    }

    /// <summary>Requires a successful stop after unknown activation side effects before changing the same pane's variant.</summary>
    private async Task CheckFailedActivationVariantAsync()
    {
        _shell.SetHostActive(true);
        _failArchiveStart = true;
        Reject<AggregateException>(() => _shell.ApplyAvailability(ArchivePolicy()));
        _observeArchiveVariantStop = true;
        _shell.SelectedView = "assets";
        await AdvanceLayoutAsync();
        Require(_archiveStoppedBeforeVariant && OnlyVisible("Archive") && _activity[^1] == "Archive:True",
            "An unknown failed activation must stop successfully before a new variant and activation.");
        _shell.ApplyAvailability(FolderPolicy());
        _shell.SetHostActive(false);
    }

    /// <summary>Checks settled authority, quiet idempotent/localization updates, Settings and applied Archive variants.</summary>
    private async Task CheckEffectiveRetentionAsync()
    {
        _shell.SetHostActive(false); _shell.ApplyAvailability(FolderPolicy()); _shell.SelectRoute("Models");
        var start = _effectiveEvents.Count;
        Require(_shell.EffectivePresentation is null && _shell.SelectedPresentation == new ExplorePresentation("Models"),
            "An inactive request must not authorize pane status.");
        _shell.SetHostActive(true); await AdvanceLayoutAsync();
        Require(_shell.EffectivePresentation == new ExplorePresentation("Models") && OnlyVisible("Models") &&
            _effectiveEvents.Skip(start).SequenceEqual([new ExplorePresentation("Models")]), "Activation must publish the actual retained pane once.");
        start = _effectiveEvents.Count;
        var activity = _activity.Count;
        _shell.SelectRoute("Models"); _shell.SelectedView = "assets"; _shell.SetHostActive(true);
        _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
        _shell.RefreshLocalization(SharedStrings.Create(_localization.Language.Culture, true));
        _localization.Language.SetLanguage("en-US");
        _shell.RefreshLocalization(SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))); await AdvanceLayoutAsync();
        Require(_effectiveEvents.Count == start && _activity.Count == activity && _shell.EffectivePresentation == new ExplorePresentation("Models"),
            "Same-state requests and language changes must neither notify nor reactivate presentation.");
        _frame.Navigation.SelectedItem = _frame.SettingsNavigationItem; await AdvanceLayoutAsync();
        Require(_shell.EffectivePresentation is null && !_shell.IsHostActive && _effectiveEvents.Count == start + 1 && _effectiveEvents[^1] is null,
            "Settings must publish the loss of pane authority exactly once.");
        start = _effectiveEvents.Count;
        _shell.ApplyAvailability(ArchivePolicy()); _shell.SelectedView = "data";
        Require(_shell.EffectivePresentation is null && _effectiveEvents.Count == start,
            "Inactive policy and requested variants must not publish an unpresented Archive pane.");
        _frame.Navigation.SelectedItem = _shell.NavigationItems.Single(item => (string)item.Tag == "assets"); await AdvanceLayoutAsync();
        Require(_shell.EffectivePresentation == new ExplorePresentation("Archive", "assets") && OnlyVisible("Archive") &&
            _effectiveEvents.Skip(start).SequenceEqual([new ExplorePresentation("Archive", "assets")]),
            "Returning to Explore must publish only the applied Archive variant.");
        start = _effectiveEvents.Count;
        _shell.SelectedView = "data";
        Require(_shell.EffectivePresentation == new ExplorePresentation("Archive", "data") &&
            _effectiveEvents.Skip(start).SequenceEqual([new ExplorePresentation("Archive", "data")]),
            "A same-pane variant change must publish the successfully applied variant once.");
        _shell.ApplyAvailability(FolderPolicy());
    }

    /// <summary>Rejects failed stop, variant and activation authority while proving successful retries restore it.</summary>
    private async Task CheckEffectiveFailuresAsync()
    {
        _shell.ApplyAvailability(FolderPolicy()); _shell.SetHostActive(true); _shell.SelectRoute("Models");
        var start = _effectiveEvents.Count;
        _failModelsStop = true;
        Reject<AggregateException>(() => _shell.SelectRoute("Audio"));
        Require(_shell.EffectivePresentation is null && _shell.SelectedPresentation == new ExplorePresentation("Audio") &&
            _effectiveEvents.Count == start + 1 && _effectiveEvents[^1] is null,
            "Failed deactivation must revoke old authority without granting the desired incoming pane.");
        _shell.SelectedView = "assets";
        Require(_shell.EffectivePresentation == new ExplorePresentation("Audio") && OnlyVisible("Audio") && _effectiveEvents.Count == start + 2,
            "An unchanged parent retry must publish successfully activated Audio.");
        _shell.ApplyAvailability(ArchivePolicy()); start = _effectiveEvents.Count;
        _failArchiveVariant = true;
        Reject<AggregateException>(() => _shell.SelectedView = "data");
        Require(_shell.EffectivePresentation is null && _shell.SelectedPresentation == new ExplorePresentation("Archive", "data") &&
            _effectiveEvents.Count == start + 1 && _effectiveEvents[^1] is null,
            "A failed variant must publish neither its requested value nor the old successful value.");
        _shell.SelectedView = "data";
        Require(_shell.EffectivePresentation == new ExplorePresentation("Archive", "data") && _effectiveEvents.Count == start + 2,
            "Variant retry must publish the newly applied Archive value.");
        _shell.SetHostActive(false); start = _effectiveEvents.Count; _failArchiveStart = true;
        Reject<AggregateException>(() => _shell.SetHostActive(true));
        Require(_shell.EffectivePresentation is null && _effectiveEvents.Count == start,
            "A failed activation must not notify successful authority even when native visibility was prepared.");
        _shell.SetHostActive(true);
        Require(_shell.EffectivePresentation == new ExplorePresentation("Archive", "data") && _effectiveEvents.Count == start + 1,
            "A successful activation retry must restore the applied pane and variant.");
        _shell.ApplyAvailability(FolderPolicy()); _shell.SelectRoute("Models"); start = _effectiveEvents.Count;
        _failModelsStop = true;
        Reject<AggregateException>(() => _shell.SetHostActive(false));
        Require(_shell.EffectivePresentation is null && !_shell.IsHostActive && _effectiveEvents.Count == start + 1 && _effectiveEvents[^1] is null,
            "Host deactivation must revoke authority even if an application stop fails.");
        _shell.SetHostActive(false); await AdvanceLayoutAsync();
        Require(_shell.EffectivePresentation is null && _effectiveEvents.Count == start + 1,
            "Successful inactive cleanup must not emit another null notification.");
    }

    /// <summary>Observes final callback and native-policy outcomes without exposing intermediate requested panes.</summary>
    private async Task CheckEffectiveReentrancyAsync()
    {
        _shell.ApplyAvailability(FolderPolicy()); _shell.SetHostActive(true); _shell.SelectRoute("Models"); _shell.SelectRoute("Scripts");
        var start = _effectiveEvents.Count;
        var observations = new List<ExplorePresentation?>();
        _activityObservations = observations; _reenterModels = true;
        try { _shell.SelectedView = "assets"; }
        finally { _activityObservations = null; }
        Require(observations.Count == 4 && observations.All(value => value is null),
            "Reentrant activity callbacks must observe no settled authority during their four transitions.");
        Require(_shell.EffectivePresentation == new ExplorePresentation("Scenes") && OnlyVisible("Scenes") &&
            _effectiveEvents.Skip(start).SequenceEqual([new ExplorePresentation("Scenes")]),
            "Only the final Scenes activation may be published after callback-driven navigation.");
        var parent = _shell.NavigationItems.Single(item => (string)item.Tag == "data");
        var callbacks = 0;
        ExplorePresentation? duringPolicy = new("unexpected");
        start = _effectiveEvents.Count;
        var token = parent.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) =>
        {
            if (parent.Visibility != Visibility.Collapsed) return;
            callbacks++; duringPolicy = _shell.EffectivePresentation; _shell.SelectRoute("Audio");
        });
        try { _shell.ApplyAvailability(new(["data", "maps"], Array.Empty<string>(), new Dictionary<string, ExplorePresentation>())); }
        finally { parent.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token); }
        Require(callbacks == 1 && duringPolicy is null, "Native visibility callbacks must not observe authority during partial policy publication.");
        Require(_shell.EffectivePresentation == new ExplorePresentation("Audio") && OnlyVisible("Audio") &&
            _effectiveEvents.Skip(start).SequenceEqual([new ExplorePresentation("Audio")]),
            "Atomic policy publication must notify only the final successfully active pane.");
        _shell.ApplyAvailability(FolderPolicy()); await AdvanceLayoutAsync();
    }

    /// <summary>Checks observer navigation, unchanged requests, independent delivery and combined application/observer failures.</summary>
    private async Task CheckEffectiveObserversAsync()
    {
        _shell.ApplyAvailability(FolderPolicy()); _shell.SetHostActive(true); _shell.SelectRoute("Scripts");
        var first = new List<ExplorePresentation?>(); var second = new List<ExplorePresentation?>();
        EventHandler navigate = (_, _) =>
        {
            var current = _shell.EffectivePresentation; first.Add(current);
            if (current?.PaneId == "Audio") _shell.SelectRoute("Scenes");
            else _shell.SetHostActive(true);
        };
        EventHandler observe = (_, _) => second.Add(_shell.EffectivePresentation);
        _shell.EffectivePresentationChanged += navigate; _shell.EffectivePresentationChanged += observe;
        try { _shell.SelectRoute("Audio"); }
        finally { _shell.EffectivePresentationChanged -= navigate; _shell.EffectivePresentationChanged -= observe; }
        Require(first.SequenceEqual([new ExplorePresentation("Audio"), new ExplorePresentation("Scenes")]),
            "A navigating observer must receive each changed settled state without looping on an unchanged request.");
        Require(second.SequenceEqual([new ExplorePresentation("Scenes")]) && _shell.EffectivePresentation == new ExplorePresentation("Scenes") && OnlyVisible("Scenes"),
            "Later observers must read the newer settled pane instead of receiving stale Audio authority.");
        _shell.SelectRoute("Models");
        var throws = 0; second.Clear();
        EventHandler reject = (_, _) => { throws++; throw new InvalidOperationException("Controlled effective observer failure."); };
        _shell.EffectivePresentationChanged += reject; _shell.EffectivePresentationChanged += observe;
        try
        {
            AggregateException? failure = null;
            try { _shell.SelectRoute("Audio"); } catch (AggregateException exception) { failure = exception; }
            Require(failure?.Flatten().InnerExceptions.Count == 1 && throws == 1 && second.SequenceEqual([new ExplorePresentation("Audio")]),
                "An observer failure must propagate after later observers receive the successful presentation.");
            Require(_shell.EffectivePresentation == new ExplorePresentation("Audio") && OnlyVisible("Audio"),
                "A failed observer must not roll back successful presentation.");
            _shell.SelectRoute("Audio");
            Require(throws == 1 && second.Count == 1, "An unchanged request must not replay previously delivered notifications after an observer failure.");
        }
        finally { _shell.EffectivePresentationChanged -= reject; _shell.EffectivePresentationChanged -= observe; }
        _shell.SelectRoute("Models"); throws = 0; second.Clear();
        _shell.EffectivePresentationChanged += reject; _shell.EffectivePresentationChanged += observe;
        try
        {
            AggregateException? failure = null; _failModelsStop = true;
            try { _shell.SelectRoute("Audio"); } catch (AggregateException exception) { failure = exception; }
            Require(failure?.Flatten().InnerExceptions.Count == 2 && throws == 1 && second.Count == 1 && second[0] is null &&
                _shell.EffectivePresentation is null, "A failed stop and failed observer must both survive while later observers receive revoked authority.");
        }
        finally { _shell.EffectivePresentationChanged -= reject; _shell.EffectivePresentationChanged -= observe; }
        _shell.SetHostActive(true); await AdvanceLayoutAsync();
        Require(_shell.EffectivePresentation == new ExplorePresentation("Audio") && OnlyVisible("Audio"),
            "An observer failure must not poison a later successful presentation retry.");
    }

    /// <summary>Rejects an endlessly navigating observer at the documented bound while retaining truthful pane state and retryability.</summary>
    private async Task CheckEffectiveOscillationAsync()
    {
        _shell.ApplyAvailability(FolderPolicy()); _shell.SetHostActive(true); _shell.SelectRoute("Scripts");
        var calls = 0;
        EventHandler oscillate = (_, _) =>
        {
            calls++;
            _shell.SelectRoute(_shell.EffectivePresentation?.PaneId == "Audio" ? "Models" : "Audio");
        };
        _shell.EffectivePresentationChanged += oscillate;
        try { Reject<AggregateException>(() => _shell.SelectRoute("Audio")); }
        finally { _shell.EffectivePresentationChanged -= oscillate; }
        Require(calls == 32 && _shell.EffectivePresentation == new ExplorePresentation("Audio") && OnlyVisible("Audio"),
            "Notification oscillation must stop at 32 without inventing or rolling back actual presentation.");
        var start = _effectiveEvents.Count;
        _shell.SetHostActive(true); await AdvanceLayoutAsync();
        Require(_effectiveEvents.Skip(start).SequenceEqual([new ExplorePresentation("Audio")]) && _shell.EffectivePresentation == new ExplorePresentation("Audio"),
            "Removing the oscillating observer must allow the undelivered final state to settle on retry.");
        _shell.SetHostActive(false);
    }

    /// <summary>Checks the native property layout against the measured AWE inspector width, long labels and wider rows.</summary>
    /// <returns>Completion after the existing value and label have been laid out at each width.</returns>
    private async Task CheckPropertyRowsAsync()
    {
        var animation = new TextBlock { Text = "jimmyidle.grn", TextWrapping = TextWrapping.Wrap };
        var file = new TextBlock { Text = "jimmybase.grn", TextWrapping = TextWrapping.Wrap };
        var animationRow = new ExplorePropertyRow("Animation", animation);
        var fileRow = new ExplorePropertyRow("File", file);
        var sample = new StackPanel { Width = 163, HorizontalAlignment = HorizontalAlignment.Left };
        sample.Children.Add(animationRow);
        sample.Children.Add(fileRow);
        var workspace = (Grid)_frame.Workspace!;
        workspace.Children.Add(sample);
        try
        {
            await AdvanceLayoutAsync();
            var label = (TextBlock)((Grid)animationRow.Content).Children[0];
            var shortLabel = (TextBlock)((Grid)fileRow.Content).Children[0];
            Require(Math.Abs(animationRow.ActualWidth - 163) < .1 &&
                    Math.Abs(label.ActualHeight - shortLabel.ActualHeight) < .1 &&
                    animation.TransformToVisual(animationRow).TransformPoint(default).X > 0,
                "The original inspector width must fit Animation on one line with its value beside it.");

            animationRow.Label = "Animationseinstellungen";
            await AdvanceLayoutAsync();
            var name = FrameworkElementAutomationPeer.CreatePeerForElement(label);
            var value = FrameworkElementAutomationPeer.CreatePeerForElement(animation);
            Require(Math.Abs(animation.TransformToVisual(animationRow).TransformPoint(default).X) < .1 &&
                    animation.TransformToVisual(animationRow).TransformPoint(default).Y >
                    label.TransformToVisual(animationRow).TransformPoint(default).Y &&
                    name?.GetName() == "Animationseinstellungen" && value?.GetName() == "jimmyidle.grn",
                "When the localized label cannot share the row, both original elements must remain readable in stacked order.");

            animationRow.Label = "Animation";
            sample.Width = 367;
            await AdvanceLayoutAsync();
            Require(Math.Abs(animation.TransformToVisual(animationRow).TransformPoint(default).X -
                    file.TransformToVisual(fileRow).TransformPoint(default).X) < .1,
                "Wider rows must return to their common column alignment.");

            animationRow.Label = string.Empty;
            await AdvanceLayoutAsync();
            Require(label.Visibility == Visibility.Collapsed &&
                    Math.Abs(animation.TransformToVisual(animationRow).TransformPoint(default).X) < .1,
                "Unlabelled rows must preserve the full-width value.");
        }
        finally
        {
            workspace.Children.Remove(sample);
        }
    }

    /// <summary>Creates an ordinary fully available policy.</summary><returns>A caller-owned snapshot.</returns>
    private static ExploreAvailability FolderPolicy() => new(Array.Empty<string>(), Array.Empty<string>(), new Dictionary<string, ExplorePresentation>());
    /// <summary>Creates the AWE-shaped archive policy without another source or pane.</summary><returns>One complete source-policy snapshot.</returns>
    private static ExploreAvailability ArchivePolicy() => new(["maps"], ["Levels", "Scenes", "Gen4", "Models", "Textures", "Audio"],
        new Dictionary<string, ExplorePresentation> { ["data"] = new("Archive", "data"), ["assets"] = new("Archive", "assets") });
    /// <summary>Finds the actual registered child by its invariant tag.</summary><param name="view">Its parent.</param><param name="id">Its identity.</param><returns>The retained native item.</returns>
    private NavigationViewItem Child(string view, string id) => _shell.NavigationItems.Single(item => (string)item.Tag == view)
        .MenuItems.OfType<NavigationViewItem>().Single(item => (string)item.Tag == id);
    /// <summary>Checks native visibility independently of reported selection.</summary><param name="id">The only visible pane.</param><returns>Whether every pane matches.</returns>
    private bool OnlyVisible(string id) => _panes.All(pair => pair.Value.Visibility == (pair.Key == id ? Visibility.Visible : Visibility.Collapsed));

    /// <summary>Requires the expected exception family from a controlled invalid request.</summary>
    /// <typeparam name="T">The required exception.</typeparam><param name="action">The invalid request.</param>
    private void Reject<T>(Action action) where T : Exception
    {
        _assertions++;
        try { action(); } catch (T) { return; }
        throw new InvalidOperationException("The invalid request did not throw " + typeof(T).Name + ".");
    }

    /// <summary>Awaits bounded real dispatcher/layout progress canceled by existing window shutdown.</summary><returns>One observed native layout pass.</returns>
    private async Task AdvanceLayoutAsync()
    {
        var token = _shutdown.Token;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            try { token.ThrowIfCancellationRequested(); _frame.UpdateLayout(); completion.TrySetResult(); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { completion.TrySetCanceled(token); }
            catch (Exception exception) { completion.TrySetException(exception); }
        })) throw new InvalidOperationException("The native dispatcher rejected layout observation.");
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
    }

    /// <summary>Counts an actual invariant and reports its specific failure.</summary><param name="condition">Observed state.</param><param name="message">The required invariant.</param>
    private void Require(bool condition, string message) { _assertions++; if (!condition) throw new InvalidOperationException(message); }

    /// <summary>Drains the current probe and detaches observations without disposing borrowed pane owners.</summary>
    /// <returns>Completion of existing ordered window cleanup.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true; _frame.Loaded -= OnLoaded; _frame.Navigation.SelectionChanged -= OnNavigationChanged;
        _shell.SelectedViewChanged -= OnViewChanged; _shell.EffectivePresentationChanged -= OnEffectivePresentationChanged; _shutdown.Cancel();
        try { if (_run is not null) await _run; } catch (Exception exception) { ReportFailure(exception); }
        if (!_completed) ReportFailure(new InvalidOperationException("Native closure preceded all registration cases."));
        try { _shell.SetHostActive(false); } catch (Exception exception) { ReportFailure(exception); }
        foreach (var (id, pane) in _panes)
        {
            pane.Loaded -= OnPaneLoaded; pane.Unloaded -= OnPaneUnloaded;
            pane.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, _visibilityTokens[id]);
        }
        _modelActivity.Dispose(); _localization.Dispose(); _shutdown.Dispose(); _released = true;
    }

    /// <summary>Records actual native closure after existing lifetime cleanup.</summary><param name="sender">The destroyed window.</param><param name="args">Its Closed event.</param>
    private void OnClosed(object sender, WindowEventArgs args) { Closed -= OnClosed; _closed = true; WriteReport(); }
    /// <summary>Preserves bounded errors and a failing process exit code.</summary><param name="exception">The actual failure.</param>
    private void ReportFailure(Exception exception)
    {
        Environment.ExitCode = 1; if (_errors.Count < 16) _errors.Add(exception.ToString()); Console.Error.WriteLine(exception);
    }

    /// <summary>Writes observations without claiming consumer, media or payload acceptance.</summary>
    private void WriteReport()
    {
        try
        {
            File.WriteAllText(_reportPath, JsonSerializer.Serialize(new
            {
                probe = "explore-registration", processId = Environment.ProcessId, completed = _completed, released = _released, closed = _closed,
                passed = _completed && _released && _closed && _errors.Count == 0 && _cases.Count == ExpectedCases,
                assertions = _assertions, cases = _cases, errors = _errors, factories = _factories, activity = _activity, variants = _variants,
                visibilityChanges = _visibilityChanges, modelDepartures = _modelDepartures, paneLoads = _loads, paneUnloads = _unloads, viewEvents = _viewEvents,
                effectiveEvents = _effectiveEvents,
                limitations = ProbeLimitations
            }, ReportOptions), new UTF8Encoding(false));
        }
        catch (Exception exception) { ReportFailure(exception); }
    }

    /// <summary>Uses the existing window lifetime's retained cleanup task.</summary><returns>The ordered cleanup operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
