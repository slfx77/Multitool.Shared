using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using System.Text.Json.Nodes;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Rendering;
using Slfx77.Multitool.WinUI.Shell;
using Slfx77.Multitool.WinUI.Workflows;
using Windows.Graphics;
using LayoutInformation = Microsoft.UI.Xaml.Controls.Primitives.LayoutInformation;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Checks actual native scene selection, framing and source retirement through the shared presenter.</summary>
/// <remarks>
///     After the replacement source is presented, the overlay stage checks the preview's two one-line strips on two
///     more fixtures and shows the replacement again, so the stages after it run unchanged. The preview sits in a host
///     scroll viewer that is disabled in both directions, so it is measured at its own size as on a plain host, except
///     in the one check that measures it without a height limit; ruler text blocks beside it give every expectation
///     about the strips' text independently of the strips. The launcher must retain a process deadline if native
///     shutdown cannot drain.
///     <para>
///         The overlay stage ends with the picture-first layout (owner request, December 7, 2026): the host's opt-in
///         calls move the wireframe toggle and the Overlays button onto the picture and the Save image and camera
///         commands into a render pane beside the preview, and <see cref="ScenePictureLayoutChecks" /> checks the
///         result. Up to that point the preview is the default layout, so every earlier check also shows that a host
///         which opts into nothing is unchanged. The picture-layout route runs only that last part and leaves the
///         window open for a screenshot; its report is written when the window is closed.
///     </para>
/// </remarks>
internal sealed class SceneSelectionProbeWindow : Window, IAsyncDisposable
{
    private const string EmptySceneFailure = "The selected scene has no finite native framing bounds.";
    private const string Prefix = "SceneSelectionProbe";
    private const string FailureKey = "failure";
    private const string Typical = "typical";
    private const string Selected = "selected";
    private const string Failed = "error";
    private const string Animated = "animated";
    private const string Shown = "shown";
    private const string Hidden = "hidden";
    private const string Expanded = "expanded";
    private const string Picture = "picture";
    private const string OverlayName = "probe-model.nif";
    private const string SelectedPartName = "duplicate";
    private const string DetailsId = "SceneInspection.ShowDetails";
    private const string AnimationIdPrefix = "SceneAnimation.";
    private const string ChevronDown = "\uE70D";
    private const string ChevronUp = "\uE70E";
    private const double LargeSide = 420;
    private const double SmallWidth = 320;
    private const double SmallHeight = 240;
    private const double NarrowSide = 240;
    private const double NarrowestWidth = 200;
    private const double CapHeight = 160;
    private const double OneLineCapHeight = 100;
    private const double ViewportMinimum = 160;
    private const double ScrollHostHeight = 700;
    private const double WideHostWidth = 640;
    private const double PaneWidth = 280;
    private const double Tolerance = 0.5;
    private const double StripPadding = 8;
    private const double StripVerticalPadding = 4;
    private const double SegmentGap = 12;
    private const double ChevronGap = 4;
    private const double MinimumChevron = 24;
    private const double ExpandedShare = 0.40;
    private const double LargeCoverageGate = 0.14;
    private const double SmallCoverageGate = 0.24;
    private const double OneLineGate = 28.5;
    private const double UncoveredShare = 0.20;
    private const double TextContrast = 4.5;
    private const double GlyphContrast = 3;
    private const double ScaleTolerance = 0.001;
    private const double LanguageMargin = 30;
    private const double ThresholdBeyond = 8;
    private const double TextMargin = 2;
    private const int StageSizeRounds = 4;
    private const int ThresholdReach = 8;
    private const int StabilityDelay = 16;
    private const int LongCaptionRepeats = 6;
    private const int LongHelpRepeats = 3;
    private const char ToolTipLineBreak = '\n';
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private static readonly string[] RemainingGaps = ["Actual AWE scene-selector interaction",
        "Rendered pixels and game-scene parity", "Native resource-adoption failure injection",
        "The H key, pointer input on the strips and chevrons, and Enter or Space on a focused chevron",
        "The chevrons' expansion state through an ExpandCollapse pattern (screen readers hear the switched name)",
        "Right-to-left, fractional display scales and text scales other than the machine's",
        "High contrast unless the system runs it",
        "With the commands on the picture: the keyboard focus walk, popups, pointer input and commands that strips leave no room for"];
    private static readonly string[] Languages = ["en-US", DisplayLanguage.PseudoLanguage];
    private static readonly (double Width, double Height)[] Sizes = [(LargeSide, LargeSide), (SmallWidth, SmallHeight)];
    private static readonly double[] ScanWidths = [NarrowestWidth, NarrowSide, SmallWidth, LargeSide, 600, 1000, 1600];
    private static readonly double[] CapHeights = [CapHeight, LargeSide, CapHeight];
    private static readonly int[] RisingOffsets = [.. Enumerable.Range(-ThresholdReach, 2 * ThresholdReach + 1)];
    private static readonly int[] FallingOffsets = [.. RisingOffsets.Select(static offset => -offset)];
    private static readonly byte[] SceneGrays = [255, 0];
    private static readonly TimeSpan StabilityLimit = TimeSpan.FromSeconds(5);
    private static readonly string[] MapToolbarIds =
        ["Map.Fit", "Map.ActualSize", "Map.ZoomOut", "Map.ZoomIn", "Map.Zoom", "Map.Layers", "Map.Filtering"];
    private static readonly string[] StagePeerIds =
        [Prefix + ".Statistics", Prefix + ".Viewport", Prefix + ".ControlsHelp"];
    private static readonly (string Id, bool FocusHelpChevron)[] PopupOwners =
    [
        ("SceneCamera.Mode", false), ("SceneCamera.Views", false), ("SceneRender.SaveImage", false),
        (Prefix + ".Overlays", false), (Prefix + ".Overlays", true)
    ];
    private static readonly (string Name, bool Statistics, bool ControlsHelp)[] VisibilityCases =
    [
        ("hiding-statistics-keeps-viewport-size", false, true),
        ("hiding-controls-help-keeps-viewport-size", true, false),
        ("hiding-both-keeps-viewport-size", false, false)
    ];

    private static readonly MapCoordinateSpace OverlayCoordinates =
        new("scene-selection-probe", null, "units", Vector3.Zero, Vector3.UnitX, Vector3.UnitY);

    private readonly string _reportPath;
    private readonly ContentControl _root = new()
    {
        Padding = new Thickness(16), HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly ScrollViewer _host = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly Canvas _rulers = new() { IsHitTestVisible = false, Opacity = 0 };
    private readonly TextBlock _ruler = new() { TextTrimming = TextTrimming.None };
    private readonly NativeScenePreview _preview = new() { AutomationPrefix = Prefix };
    private readonly SceneRenderPane _pane = new() { VerticalAlignment = VerticalAlignment.Top };
    private readonly ScenePictureLayoutChecks _picture;
    private readonly ScenePreviewMessageChecks _messageChecks;
    private readonly bool _pictureLayoutOnly;
    private readonly DisplayLanguage _language = new(GalleryStrings.Create);
    private readonly LocalizationController _localization;
    private readonly BrowserSession _browser = new();
    private readonly Direct3D12Graphics _graphics = new();
    private readonly NativeScenePresenter _presenter;
    private readonly WindowLifetime _lifetime;
    private readonly CancellationTokenSource _shutdown;
    private readonly JsonArray _checks = [];
    private readonly List<string> _failures = [];
    private readonly List<string> _expectedDiagnostics = [];
    private readonly List<string> _overlayFailures = [];
    private readonly Dictionary<string, (double Top, double Bottom)> _typicalStrips = new(StringComparer.Ordinal);
    private Task? _run;
    private TaskCompletionSource? _holdEntered;
    private TaskCompletionSource? _holdRelease;
    private CancellationToken _heldToken;
    private bool _holdNext;
    private int _preparations;
    private int _completedHolds;
    private (float Aspect, double Width, double Height) _framedViewport;
    private bool _completed;
    private bool _released;
    private bool _graphicsReleased;
    private double? _unboundedShown;

    /// <summary>Reserves one new JSON report and mounts the same native presenter composition used by consumers.</summary>
    /// <param name="reportPath">A fresh report path whose parent directory already exists.</param>
    /// <param name="pictureLayoutOnly">
    ///     True shows one fixture in the picture-first layout with its render pane, checks only that layout and leaves
    ///     the window open for a screenshot; the report is written when the window is closed.
    /// </param>
    internal SceneSelectionProbeWindow(string reportPath, bool pictureLayoutOnly = false)
    {
        _pictureLayoutOnly = pictureLayoutOnly;
        // A window held open for a screenshot has no run deadline; its launcher closes it.
        _shutdown = pictureLayoutOnly
            ? new CancellationTokenSource()
            : new CancellationTokenSource(TimeSpan.FromSeconds(180));
        _reportPath = Path.GetFullPath(reportPath);
        File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read).Dispose();
        _localization = new LocalizationController(_language);
        var services = new WindowWorkflowServices(this, _localization, _ => { }, (_, _) => { }, OnWorkflowFailure);
        _presenter = new NativeScenePresenter(_preview, _graphics, services);
        // The pane's headings follow the window's language through the owner assigned here, as under an application shell.
        Slfx77.Multitool.WinUI.Localization.Localization.SetContext(_pane, _localization);
        _picture = new ScenePictureLayoutChecks(_preview, _pane, Prefix, _language, CheckOverlay, SettleAsync,
            SetStageSizeAsync);
        _messageChecks = new ScenePreviewMessageChecks(_preview, Prefix, CheckOverlay, SettleAsync, SetStageSizeAsync);
        _rulers.Children.Add(_ruler);
        AutomationProperties.SetAccessibilityView(_rulers, AccessibilityView.Raw);
        _host.Content = _preview;
        UseFixedHost();
        var layout = new Grid();
        // The pane's column is empty, and so without width, until the picture layout gives the pane its content.
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_pane, 1);
        layout.Children.Add(_rulers);
        layout.Children.Add(_host);
        layout.Children.Add(_pane);
        _root.Content = layout;
        Content = _root;
        Title = pictureLayoutOnly ? "Native scene picture layout" : "Native scene selection probe";
        AppWindow.Resize(new SizeInt32(1400, 1400));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>The kind of element one keyboard focus stop reaches.</summary>
    private enum FocusStop
    {
        /// <summary>No element is focused.</summary>
        None,

        /// <summary>An element of the command row above the viewport, the Overlays button included.</summary>
        Command,

        /// <summary>The chevron of an overlay strip.</summary>
        Chevron,

        /// <summary>The native viewport.</summary>
        Viewport,

        /// <summary>An element of the rows below the viewport.</summary>
        Row,

        /// <summary>An element of a strip other than its chevron, which should have no tab stop.</summary>
        StripText,

        /// <summary>Another element of the preview, such as the map.</summary>
        Preview,

        /// <summary>An element outside the preview.</summary>
        Outside
    }

    /// <summary>One classified keyboard focus stop.</summary>
    /// <param name="Kind">Where the stop lies.</param>
    /// <param name="Id">The focused element's automation identity.</param>
    private readonly record struct FocusEntry(FocusStop Kind, string Id);

    /// <summary>The stops a forward focus walk must reach between the commands and the end.</summary>
    /// <param name="StatisticsChevron">Whether the Statistics chevron is shown and must follow the commands.</param>
    /// <param name="HelpChevron">Whether the controls help chevron is shown and must follow the viewport.</param>
    /// <param name="Animation">Whether the animation controls must follow.</param>
    /// <param name="Details">Whether the inspection row's details button must follow.</param>
    private readonly record struct FocusExpectation(bool StatisticsChevron, bool HelpChevron, bool Animation,
        bool Details);

    /// <summary>One overlay strip and its segments, as the checks address them.</summary>
    /// <param name="Name">The strip's name in check names: statistics or help.</param>
    /// <param name="Strip">The strip.</param>
    /// <param name="Lead">Its lead segment.</param>
    /// <param name="Trail">Its trail segment, or null.</param>
    /// <param name="BottomEdge">Whether it lies along the viewport's bottom edge.</param>
    /// <param name="ExpandKey">The shared key of the chevron's name while the strip is collapsed.</param>
    /// <param name="CollapseKey">The shared key of the chevron's name while the strip is expanded.</param>
    private sealed record StripParts(string Name, NativeSceneOverlayStrip Strip, TextBlock Lead, TextBlock? Trail,
        bool BottomEdge, string ExpandKey, string CollapseKey);

    /// <summary>What the rulers say one strip's text needs, measured without the strip.</summary>
    /// <param name="LeadWidth">The lead's natural one-line width.</param>
    /// <param name="TrailWidth">The trail's natural one-line width; zero without a trail.</param>
    /// <param name="LineHeight">The taller one-line height of the two.</param>
    private sealed record StripExpectation(double LeadWidth, double TrailWidth, double LineHeight)
    {
        /// <summary>Gets the chevron's side: 24 DIP, or one text line when that is taller.</summary>
        internal double ChevronSize => Math.Max(MinimumChevron, LineHeight);

        /// <summary>Gets the natural width of the line, with the segment spacing only between two segments.</summary>
        internal double Natural => NaturalWidth(LeadWidth, TrailWidth);

        /// <summary>Gets the one-line height: the line with its padding, or the chevron when that is taller.</summary>
        internal double OneLine => Math.Max(LineHeight + 2 * StripVerticalPadding, ChevronSize);

        /// <summary>Gets the narrowest strip width at which the text fits: W* = N + 16.</summary>
        internal double Threshold => Natural + 2 * StripPadding;

        /// <summary>Gets the width the text takes beside the chevron in a strip of a width.</summary>
        /// <param name="width">The strip's width.</param>
        /// <returns>T = W - 16 - s - 4, at least zero.</returns>
        internal double Trimmed(double width)
        {
            return Math.Max(0, width - 2 * StripPadding - ChevronSize - ChevronGap);
        }

        /// <summary>Gets whether the text overflows a strip of a width: N &gt; F.</summary>
        /// <param name="width">The strip's width.</param>
        /// <returns>True when the natural width exceeds the free width.</returns>
        internal bool Overflows(double width)
        {
            return Natural > FreeWidth(width);
        }
    }

    /// <summary>How one strip looked before, during or after an expansion.</summary>
    /// <param name="IsExpanded">The strip's expansion state.</param>
    /// <param name="Glyph">The chevron's glyph.</param>
    /// <param name="Name">The chevron's accessible name.</param>
    /// <param name="Height">The strip's height.</param>
    /// <param name="Edge">The chevron's distance from the viewport's edge along which the strip lies.</param>
    /// <param name="Trimmed">Whether a segment reports trimmed text.</param>
    /// <param name="View">The view's size.</param>
    private sealed record ExpansionState(bool IsExpanded, string Glyph, string Name, double Height, double Edge,
        bool Trimmed, Size View);

    /// <summary>One text whose contrast is measured over the scrim.</summary>
    /// <param name="Text">Which text: statistics, help or chevron.</param>
    /// <param name="Foreground">The text's brush.</param>
    /// <param name="Scrim">The strip's scrim color.</param>
    /// <param name="Fill">The fill between the scrim and the text, or null for strip text.</param>
    /// <param name="Gate">The smallest admitted ratio.</param>
    private sealed record ContrastTarget(string Text, Brush Foreground, Windows.UI.Color Scrim, Windows.UI.Color? Fill,
        double Gate);

    /// <summary>Where the overlay lies in the window.</summary>
    /// <param name="Offset">The host scroll viewer's vertical offset.</param>
    /// <param name="Bounds">
    ///     The window bounds of the viewport, both strips and both chevrons, in that order; empty for a hidden one.
    /// </param>
    private sealed record OverlayPlaces(double Offset, Rect[] Bounds);

    /// <summary>One width scan across a strip's threshold.</summary>
    /// <param name="Passed">
    ///     Whether every gated step showed the chevron exactly below the threshold and when trimmed.
    /// </param>
    /// <param name="Transitions">How often the chevron's state changed between steps.</param>
    /// <param name="Boundary">The offset of the hidden step at the last change, or null without one.</param>
    /// <param name="Mixed">Whether both a shown and a hidden chevron occurred.</param>
    /// <param name="Steps">The steps' records.</param>
    private sealed record ThresholdScan(bool Passed, int Transitions, int? Boundary, bool Mixed, JsonArray Steps);

    /// <summary>Runs once after real mount and requests ordinary pre-close retirement when observations finish.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The actual Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        _run = _pictureLayoutOnly ? RunPictureLayoutAsync() : RunAsync();
        await _run;
        // The picture-layout route stays open for a screenshot; closing the window writes its report.
        if (!_pictureLayoutOnly)
        {
            await _lifetime.CloseAsync();
        }
    }

    /// <summary>
    ///     Runs the picture-layout route: checks the picture-first layout and leaves it on screen with the single-scene
    ///     fixture, the stage 420 x 420, in English.
    /// </summary>
    /// <returns>Completion of the checks; the window stays open until it is closed.</returns>
    private async Task RunPictureLayoutAsync()
    {
        try
        {
            await _browser.ReplaceAsync(new FolderAssetSource(Path.GetTempPath()), _shutdown.Token);
            await CheckPictureLayoutAsync();
            _completed = true;
            if (_overlayFailures.Count != 0)
            {
                _failures.Add("Native scene picture-layout checks failed: " + string.Join(", ", _overlayFailures));
            }
        }
        catch (Exception failure)
        {
            ReportFailure(failure);
        }
    }

    /// <summary>
    ///     Checks the default layout once more, makes the host's opt-in calls and checks the picture-first layout: with
    ///     nothing presented, the commands on the picture over a message in the viewport's place; then the commands'
    ///     places and identities, the render pane, the corner below the Statistics strip, the controls over the
    ///     viewport under the new rule, the row above the picture with and without selectors, map mode and the
    ///     wireframe event.
    /// </summary>
    /// <returns>
    ///     Completion with the single-scene fixture shown, the stage 420 x 420, in English. The opt-in is one way: the
    ///     preview keeps the picture-first layout for whatever runs afterwards.
    /// </returns>
    private async Task CheckPictureLayoutAsync()
    {
        _language.SetLanguage(Languages[0]);
        await SettleAsync();
        _picture.CheckDefaultLayout();
        _pane.Width = PaneWidth;
        _pane.Margin = new Thickness(16, 0, 0, 0);
        _picture.MoveOntoPicture();
        await _presenter.ClearAsync();
        await WaitUntilAsync(() => _preview.View.Visibility == Visibility.Collapsed && _preview.View.Content is null);
        await _messageChecks.CheckUnderCommandsAsync();
        var several = CreateOverlayDocument();
        await ShowAsync(several, OverlayCoordinates);
        await WaitForShownAsync(several, 1);
        await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(Help());
        _picture.CheckCommands();
        CheckOverlayIdentities(Picture);
        await _picture.CheckPaneAsync();
        await _picture.CheckCornerAsync();
        await CheckControlsOutsideAsync(Picture);
        await _picture.CheckRowAsync(true, "with-selectors");
        await _picture.CheckMapAsync();
        await _picture.CheckWireframeChangedAsync();
        var single = CreateAnimatedDocument();
        await ShowAsync(single);
        await WaitForShownAsync(single, 0);
        await SetStageSizeAsync(LargeSide, LargeSide);
        await _picture.CheckRowAsync(false, "without-selectors");
    }

    /// <summary>Exercises scene changes through the actual native selector and waits for acknowledged frames.</summary>
    /// <returns>Completion of the bounded observations, with disposal checks left to the window lifetime.</returns>
    private async Task RunAsync()
    {
        try
        {
            var selectionMessage = FindSelectionMessage();
            var original = CreateDocument("first");
            await _browser.ReplaceAsync(new FolderAssetSource(Path.GetTempPath()), _shutdown.Token);
            var firstSource = _browser.Current!;
            await ShowAsync(original);
            await WaitForPresentedAsync(original, 1);
            await CheckRevealFramingAsync(original);
            var initial = _preview.View.Snapshot;
            var initialCamera = _presenter.CaptureCameraState()!.Camera;
            Check("nonzero-default-and-capture-identity", _preview.SceneSelector.SelectedIndex == 1 &&
                _preview.SceneSelector.Items.Count == 3 && original.Scenes[0].Name == original.Scenes[1].Name &&
                _preview.View.CaptureState().SceneIndex == 1);

            _preview.SceneSelector.SelectedIndex = 0;
            await WaitForPresentedAsync(original, 0);
            var alternate = _preview.View.Snapshot;
            var alternateCamera = _presenter.CaptureCameraState()!.Camera;
            Check("duplicate-name-selection-reframes-requested-roots", alternate.RequestIdentity != initial.RequestIdentity &&
                Math.Abs(alternateCamera.Pivot.X + 4) < ScaleTolerance && Math.Abs(initialCamera.Pivot.X - 4) < ScaleTolerance &&
                _preview.View.CaptureState().SceneIndex == 0 && original.DefaultSceneIndex == 1);

            _preview.SceneSelector.SelectedIndex = 2;
            await WaitForAsync(() => _preview.SceneSelector.IsEnabled && _preview.SceneSelector.SelectedIndex == 0 &&
                selectionMessage.Visibility == Visibility.Visible &&
                selectionMessage.Text.Contains(EmptySceneFailure, StringComparison.Ordinal), "Visible empty-scene failure");
            await WaitForPresentedAsync(original, 0);
            Check("empty-alternate-retains-presented-scene", _preview.View.Snapshot.RequestIdentity == alternate.RequestIdentity &&
                _preview.View.CaptureState().SceneIndex == 0 && _expectedDiagnostics.Count == 1);

            var chosenItem = _preview.SceneSelector.SelectedItem;
            var preparationCount = _preparations;
            _language.SetLanguage(DisplayLanguage.PseudoLanguage);
            await WaitForPresentedAsync(original, 0);
            Check("language-retains-selection-request-and-camera", ReferenceEquals(chosenItem, _preview.SceneSelector.SelectedItem) &&
                _preview.View.Snapshot.RequestIdentity == alternate.RequestIdentity && _preparations == preparationCount &&
                _presenter.CaptureCameraState()!.Camera.Pivot == alternateCamera.Pivot);

            HoldNextPreparation();
            _preview.SceneSelector.SelectedIndex = 1;
            await WaitForAsync(() => _holdEntered!.Task.IsCompleted, "Held alternate-scene preparation");
            await _browser.ReplaceAsync(new FolderAssetSource(Path.GetTempPath()), _shutdown.Token);
            var replacement = CreateDocument("replacement");
            await ShowAsync(replacement);
            var canceledByReplacement = _heldToken.IsCancellationRequested;
            _holdRelease!.TrySetResult();
            await WaitForAsync(() => _completedHolds == 1, "Retired alternate callback completion");
            await WaitForPresentedAsync(replacement, 1);
            Check("source-replacement-cancels-held-work-without-stale-adoption", canceledByReplacement &&
                firstSource.CancellationToken.IsCancellationRequested && _browser.Current!.Generation != firstSource.Generation &&
                _preview.View.CaptureState().SceneIndex == 1);
            await CheckOverlayLayoutAsync(replacement);

            HoldNextPreparation();
            _preview.SceneSelector.SelectedIndex = 0;
            await WaitForAsync(() => _holdEntered!.Task.IsCompleted, "Held preparation before window shutdown");
            _completed = true;
            // Reported after the last stage: a failure earlier would stop the waits of the stages after it.
            if (_overlayFailures.Count != 0)
                _failures.Add("Native scene-selection probe overlay checks failed: " + string.Join(", ", _overlayFailures));
        }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>
    ///     Checks the overlay strips: with nothing presented, with the preview's message in the viewport's place until
    ///     the overlay fixture's adoption clears it and then below the picture, then on the overlay fixture their
    ///     identities, the statistics, the unplaced diagnostic control, the idle help and inspection row, the controls
    ///     outside the viewport, the visibility event, the viewport's size, the native capture, contrast, the unbounded
    ///     measure, the one-line height, the chevron rule, expansion and its cap, hit testing, popups, focus, the tab
    ///     order, the authored camera's help, map mode and the selected state with its details flyout; then the error
    ///     state, the animated fixture and, last because the host's opt-in is one way, the picture-first layout.
    /// </summary>
    /// <param name="replacement">The presented replacement document, shown again at scene 1 when the stage ends.</param>
    /// <returns>Completion after every overlay check was recorded and the replacement presents again.</returns>
    /// <remarks>
    ///     Each check is recorded with its details; a failed check is collected and reported after the probe's last
    ///     stage, so one run shows every overlay result and the stages after this one still run. Inside a check every
    ///     wait is bounded and an expired wait fails that check; a timeout while a fixture is shown, or an exception,
    ///     still ends the run at once, as in the other stages.
    /// </remarks>
    private async Task CheckOverlayLayoutAsync(ModelDocument replacement)
    {
        var width = _preview.Width;
        var height = _preview.Height;
        var overlayDocument = CreateOverlayDocument();
        var animated = CreateAnimatedDocument();
        try
        {
            _language.SetLanguage(Languages[0]);
            await CheckNothingPresentedAsync();
            await _messageChecks.CheckInPlaceAsync();
            await ShowAsync(overlayDocument, OverlayCoordinates);
            await WaitForShownAsync(overlayDocument, 1);
            _messageChecks.CheckClearedByAdoption();
            await _messageChecks.CheckBelowPictureAsync();
            await CheckPresentedStripsAsync();
            await CheckChevronsAsync();
            await CheckInteractionAsync();
            await CheckSelectedStateAsync();
            await CheckErrorStateAsync();
            await CheckAnimatedStateAsync(animated);
            await CheckPictureLayoutAsync();
        }
        finally
        {
            RestoreOverlayDefaults(width, height);
        }

        await ShowAsync(replacement);
        await WaitForPresentedAsync(replacement, 1);
    }

    /// <summary>
    ///     Checks the strips as presented at 420 x 420: identities and names, the statistics, the unplaced diagnostic
    ///     control, the idle help, the controls outside the viewport, the visibility event, the viewport's size with
    ///     strips hidden, the native capture, contrast, the unbounded measure and the one-line height.
    /// </summary>
    /// <returns>Completion with both strips shown and collapsed at 420 x 420 in English.</returns>
    private async Task CheckPresentedStripsAsync()
    {
        await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(Help());
        CheckOverlayIdentities();
        CheckStatisticsContent();
        CheckDiagnosticUnplaced();
        CheckIdleHelp();
        await CheckControlsOutsideAsync(Typical);
        await CheckVisibilityEventsAsync();
        await CheckViewportSizeAsync();
        await CheckNativeCaptureAsync();
        await CheckContrastAsync();
        await CheckUnboundedMeasureAsync(Shown);
        await CheckUnboundedMeasureAsync(Hidden);
        await CheckUnboundedMeasureAsync(Expanded);
        await CheckStripsOneLineAsync(Typical);
    }

    /// <summary>
    ///     Checks the chevron rule (seven widths, one DIP across each threshold both ways, a language change and text
    ///     changes at a fixed width), expansion and collapse, an expanded strip across its threshold and under a
    ///     one-line cap, the expanded cap and its following of the viewport's height, also inside a scroll viewer, and
    ///     the strips' width inside a scroll viewer that does not limit it.
    /// </summary>
    /// <returns>Completion with both strips collapsed at 420 x 420 in English.</returns>
    private async Task CheckChevronsAsync()
    {
        await CheckChevronScansAsync();
        await CheckChevronThresholdsAsync();
        await CheckChevronFollowsLanguageAsync();
        await CheckChevronFollowsTextAsync();
        await CheckChevronFollowsHelpTextAsync();
        await CheckExpansionsAsync();
        await CheckExpandedFollowsWidthAsync();
        await CheckOneLineCapAsync();
        await CheckExpandedCapAsync();
        await CheckCapFollowsHeightAsync();
        await CheckCapInScrollViewerAsync();
        await CheckWidthInScrollViewerAsync();
    }

    /// <summary>
    ///     Checks hit testing, popups over the strips, the focus hand-off, the tab order, the authored camera's help
    ///     with the help strip shown and hidden, and map mode.
    /// </summary>
    /// <returns>Completion with both strips collapsed at 420 x 420 in English.</returns>
    private async Task CheckInteractionAsync()
    {
        await CheckHitTestingAsync();
        await CheckPopupsAsync();
        await CheckChevronFocusAsync();
        await CheckTabOrderAsync(Typical);
        await CheckAuthoredCameraHelpAsync();
        await CheckAuthoredCameraRowAsync();
        await CheckMapModeAsync();
    }

    /// <summary>
    ///     Clears the presenter and checks that neither strip shows with nothing presented: after the clear (the view
    ///     collapsed) and as before the first adoption (the view shown but empty), each time with the stage measured as
    ///     the view.
    /// </summary>
    /// <returns>Completion with the view left collapsed, as the clear left it.</returns>
    private async Task CheckNothingPresentedAsync()
    {
        await _presenter.ClearAsync();
        var cleared = await WaitUntilAsync(() =>
            _preview.View.Visibility == Visibility.Collapsed && _preview.View.Content is null);
        await SettleAsync();
        var (collapsedPassed, collapsed) = ReadNothingPresented();
        _preview.View.Visibility = Visibility.Visible;
        await SettleAsync();
        var (emptyPassed, empty) = ReadNothingPresented();
        _preview.View.Visibility = Visibility.Collapsed;
        await SettleAsync();
        CheckOverlay("nothing-presented-hides-strips", cleared && collapsedPassed && emptyPassed,
            new JsonObject { ["cleared"] = cleared, ["viewCollapsed"] = collapsed, ["viewShownEmpty"] = empty });
    }

    /// <summary>Reads both strips and the stage's measure with nothing presented.</summary>
    /// <returns>
    ///     Whether both strips are collapsed, no chevron is shown and the stage measures as the view, with the record.
    /// </returns>
    private (bool Passed, JsonObject Detail) ReadNothingPresented()
    {
        var overlay = _preview.Overlay;
        var statistics = overlay.StatisticsStrip.Visibility;
        var help = overlay.ControlsHelpStrip.Visibility;
        var chevrons = IsShown(overlay.StatisticsStrip.Chevron) || IsShown(overlay.ControlsHelpStrip.Chevron);
        var stage = overlay.DesiredSize.Height;
        var view = _preview.View.DesiredSize.Height;
        var passed = statistics == Visibility.Collapsed && help == Visibility.Collapsed && !chevrons &&
                     Near(stage, view);
        return (passed, new JsonObject
        {
            ["statistics"] = statistics.ToString(), ["controlsHelp"] = help.ToString(), ["chevronShown"] = chevrons,
            ["stageDesiredHeight"] = stage, ["viewDesiredHeight"] = view
        });
    }

    /// <summary>
    ///     Checks the strips' identities and names: both strips are named groups, their texts and chevrons carry their
    ///     identities, the Overlays button is the last command (of the row above the viewport, or of the panel over the
    ///     viewport's corner once the host moved the commands onto the picture), its items carry theirs, every name is
    ///     non-empty in the current language and no element of the v1 controls strip remains.
    /// </summary>
    /// <param name="state">A suffix for the check's name, or null for the default layout's check.</param>
    private void CheckOverlayIdentities(string? state = null)
    {
        var overlay = _preview.Overlay;
        var strings = Strings();
        (string Name, bool Found)[] identities =
        [
            (".Statistics", Identified(".Statistics", overlay.StatisticsStrip)),
            (".Statistics.Caption", Identified(".Statistics.Caption", overlay.StatisticsCaption)),
            (".Statistics.Values", Identified(".Statistics.Values", overlay.StatisticsValues)),
            (".Statistics.Expand", Identified(".Statistics.Expand", overlay.StatisticsStrip.Chevron)),
            (".ControlsHelp", Identified(".ControlsHelp", overlay.ControlsHelpStrip)),
            (".ControlsHelp.Text", Identified(".ControlsHelp.Text", overlay.ControlsHelpText)),
            (".ControlsHelp.Expand", Identified(".ControlsHelp.Expand", overlay.ControlsHelpStrip.Chevron)),
            (".Overlays",
                ReferenceEquals(FindById<DropDownButton>(_preview, Prefix + ".Overlays"), overlay.OptionsButton))
        ];
        var found = new JsonObject();
        foreach (var (name, identified) in identities)
        {
            found[name] = identified;
        }

        var statisticsGroup = IsNamedGroup(overlay.StatisticsStrip, strings.GetString("SceneOverlay.Statistics"));
        var helpGroup = IsNamedGroup(overlay.ControlsHelpStrip, strings.GetString("SceneOverlay.ControlsHelp"));
        var lastCommand = IsLastCommand(overlay.OptionsButton);
        var statisticsItem = AutomationProperties.GetAutomationId(overlay.StatisticsItem);
        var helpItem = AutomationProperties.GetAutomationId(overlay.ControlsHelpItem);
        string[] names =
        [
            AutomationProperties.GetName(overlay.StatisticsStrip.Chevron),
            AutomationProperties.GetName(overlay.ControlsHelpStrip.Chevron),
            AutomationProperties.GetName(overlay.OptionsButton), PeerName(overlay.StatisticsItem),
            PeerName(overlay.ControlsHelpItem)
        ];
        var named = Array.TrueForAll(names, static name => !string.IsNullOrWhiteSpace(name));
        var noControls = FindById<DependencyObject>(_preview, Prefix + ".Controls") is null &&
                         FindById<DependencyObject>(_preview, Prefix + ".Overlays.Controls") is null;
        // Tab order and the automation tree follow the stage's children; ZIndex only draws the strips on top.
        var statisticsIndex = overlay.Children.IndexOf(overlay.StatisticsStrip);
        var viewIndex = overlay.Children.IndexOf(_preview.View);
        var helpIndex = overlay.Children.IndexOf(overlay.ControlsHelpStrip);
        var childOrder = statisticsIndex >= 0 && statisticsIndex < viewIndex && viewIndex < helpIndex;
        var peerOrder = PeerOrder(overlay.StatisticsStrip, StagePeerIds);
        var peersInOrder = peerOrder[0] >= 0 && peerOrder[0] < peerOrder[1] && peerOrder[1] < peerOrder[2];
        CheckOverlay("overlay-elements-identified-and-named" + (state is null ? "" : "-" + state),
            Array.TrueForAll(identities, static entry => entry.Found) && statisticsGroup && helpGroup && lastCommand &&
            statisticsItem == Prefix + ".Overlays.Statistics" && helpItem == Prefix + ".Overlays.ControlsHelp" &&
            named && noControls && childOrder && peersInOrder,
            new JsonObject
            {
                ["found"] = found, ["statisticsGroup"] = statisticsGroup, ["controlsHelpGroup"] = helpGroup,
                ["overlaysLastCommand"] = lastCommand, ["statisticsItem"] = statisticsItem,
                ["controlsHelpItem"] = helpItem, ["names"] = TextArray(names), ["noControlsElement"] = noControls,
                ["stageChildOrder"] = new JsonArray(statisticsIndex, viewIndex, helpIndex),
                ["peerOrder"] = new JsonArray(peerOrder[0], peerOrder[1], peerOrder[2])
            });
    }

    /// <summary>
    ///     Finds where peers stand among the children of an element's parent automation peer, by automation identity.
    /// </summary>
    /// <param name="element">The element whose peer's parent is read.</param>
    /// <param name="identities">The automation identities to find, in the order expected.</param>
    /// <returns>Each identity's index among the parent's child peers, or -1 when absent or nothing is read.</returns>
    private static int[] PeerOrder(UIElement element, string[] identities)
    {
        var children = FrameworkElementAutomationPeer.CreatePeerForElement(element)?.GetParent()?.GetChildren();
        var found = children?.Select(static child => child.GetAutomationId()).ToList() ?? [];
        return Array.ConvertAll(identities, identity => found.IndexOf(identity));
    }

    /// <summary>
    ///     Checks that the Statistics strip shows the fixture's name and its scene's counts in the current language.
    /// </summary>
    private void CheckStatisticsContent()
    {
        var overlay = _preview.Overlay;
        var expected = Strings().Format("SceneStatistics.Values", 1L, 1L, 0);
        CheckOverlay("statistics-show-document-name-and-counts",
            overlay.StatisticsStrip.Visibility == Visibility.Visible && overlay.StatisticsCaption.Text == OverlayName &&
            overlay.StatisticsValues.Text == expected,
            new JsonObject
            {
                ["caption"] = overlay.StatisticsCaption.Text, ["values"] = overlay.StatisticsValues.Text,
                ["expectedValues"] = expected
            });
    }

    /// <summary>Checks that the diagnostic control is bound for the fixture's note but placed nowhere.</summary>
    private void CheckDiagnosticUnplaced()
    {
        var diagnostics = _preview.DiagnosticControls;
        var placed = VisualTreeHelper.GetParent(diagnostics) is not null;
        var placedIdentities = CountIdsStartingWith(_preview, "SceneDiagnostics.");
        CheckOverlay("diagnostic-control-bound-but-unplaced",
            diagnostics.Visibility == Visibility.Visible && !placed && placedIdentities == 0,
            new JsonObject
            {
                ["visibility"] = diagnostics.Visibility.ToString(), ["parent"] = placed,
                ["placedIdentities"] = placedIdentities
            });
    }

    /// <summary>
    ///     Checks the idle state: the help strip shows the prompt, which is the help text of the mounted viewport and
    ///     of the view, and the inspection row is shown, empty and as high as its reserved details button.
    /// </summary>
    private void CheckIdleHelp()
    {
        var overlay = _preview.Overlay;
        var (helpHolds, help) = ReadHelp(Strings().GetString("SceneInspection.Prompt"));
        var inspection = _preview.InspectionControls;
        var details = DetailsButton();
        var reserved = details is not null && IsReserved(details);
        var buttonHeight = details?.DesiredSize.Height ?? 0;
        CheckOverlay("idle-help-shown-and-inspection-row-empty",
            overlay.ControlsHelpStrip.Visibility == Visibility.Visible && helpHolds &&
            inspection.Visibility == Visibility.Visible && _preview.InspectionText.Text.Length == 0 && reserved &&
            buttonHeight > 0 && inspection.ActualHeight >= buttonHeight - Tolerance,
            new JsonObject
            {
                ["help"] = help, ["rowVisibility"] = inspection.Visibility.ToString(),
                ["rowText"] = _preview.InspectionText.Text, ["details"] = DescribeDetails(details),
                ["rowHeight"] = inspection.ActualHeight, ["detailsDesiredHeight"] = buttonHeight
            });
    }

    /// <summary>
    ///     Checks at 420 x 420 and 320 x 240 in English that no shown control under the preview other than the
    ///     chevrons, and outside the view, shares area with the stage, and that no shown scroll viewer lies in it.
    ///     Once the host moved the commands onto the picture, the wireframe toggle and the Overlays button are the two
    ///     controls admitted over the stage, and only where the rule puts them: below the Statistics strip, 8 DIP
    ///     inside the viewport's right edge and apart from both strips.
    /// </summary>
    /// <param name="state">The state: typical, selected, error, animated or picture.</param>
    /// <returns>Completion at 420 x 420.</returns>
    private async Task CheckControlsOutsideAsync(string state)
    {
        _language.SetLanguage(Languages[0]);
        var samples = new JsonArray();
        var passed = true;
        foreach (var (width, height) in Sizes)
        {
            var sized = await SetStageSizeAsync(width, height);
            var (clear, sample) = ReadControlsOutside();
            sample["sized"] = sized;
            passed &= sized && clear;
            samples.Add(sample);
        }

        await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("controls-outside-viewport-" + state, passed, new JsonObject { ["samples"] = samples });
    }

    /// <summary>
    ///     Lists the shown controls that share area with the stage and the shown scroll viewers inside it, and reads
    ///     the on-picture commands against their rule.
    /// </summary>
    /// <returns>
    ///     Whether there are none and the on-picture commands, absent in the default layout, lie where the rule puts
    ///     them, with the stage's bounds, each offender and the commands' record.
    /// </returns>
    private (bool Clear, JsonObject Detail) ReadControlsOutside()
    {
        var overlay = _preview.Overlay;
        var stage = BoundsInPreview(overlay);
        UIElement[] chevrons = [overlay.StatisticsStrip.Chevron, overlay.ControlsHelpStrip.Chevron];
        var (cornerHolds, corner) = _picture.ReadCorner();
        var over = Descendants(_preview).OfType<Control>()
            .Where(control => !ReferenceEquals(control, _preview) && IsShown(control) && !IsWithin(control, _preview.View) &&
                              !Array.Exists(chevrons, chevron => IsWithin(control, chevron)) &&
                              !_picture.IsOnPictureCommand(control) &&
                              Intersects(BoundsInPreview(control), stage))
            .ToArray();
        var scrollers = Descendants(overlay).OfType<ScrollViewer>()
            .Count(scroller => IsShown(scroller) && !IsWithin(scroller, _preview.View));
        var offenders = new JsonArray();
        foreach (var control in over)
        {
            offenders.Add(new JsonObject
            {
                ["type"] = control.GetType().Name, ["id"] = AutomationProperties.GetAutomationId(control)
            });
        }

        return (over.Length == 0 && scrollers == 0 && cornerHolds, new JsonObject
        {
            ["stageX"] = stage.X, ["stageY"] = stage.Y, ["stageWidth"] = stage.Width, ["stageHeight"] = stage.Height,
            ["controlsOverStage"] = offenders, ["scrollViewersInStage"] = scrollers, ["onPictureCommands"] = corner
        });
    }

    /// <summary>Toggles each menu item off and on through its automation peer and counts the visibility events.</summary>
    /// <returns>Completion after the four toggles and the check.</returns>
    private async Task CheckVisibilityEventsAsync()
    {
        var overlay = _preview.Overlay;
        var events = 0;
        EventHandler counted = (_, _) => { events++; };
        _preview.OverlayVisibilityChanged += counted;
        var observed = new JsonArray();
        var passed = true;
        try
        {
            foreach (var (item, statistics, show) in new[]
                     {
                         (overlay.StatisticsItem, true, false), (overlay.ControlsHelpItem, false, false),
                         (overlay.StatisticsItem, true, true), (overlay.ControlsHelpItem, false, true)
                     })
            {
                var before = events;
                var path = ToggleItem(item);
                await SettleAsync();
                var shown = statistics ? _preview.ShowStatistics : _preview.ShowControlsHelp;
                passed &= events - before == 1 && shown == show && item.IsChecked == show;
                observed.Add(new JsonObject
                {
                    ["statisticsItem"] = statistics, ["path"] = path, ["events"] = events - before, ["shown"] = shown,
                    ["expectedShown"] = show, ["checked"] = item.IsChecked
                });
            }
        }
        finally
        {
            _preview.OverlayVisibilityChanged -= counted;
        }

        CheckOverlay("overlay-visibility-event-once-per-toggle",
            passed && _preview.ShowStatistics && _preview.ShowControlsHelp,
            new JsonObject { ["toggles"] = observed, ["total"] = events });
    }

    /// <summary>
    ///     Hides the Statistics strip, the controls help strip and then both at 420 x 420, checking that the viewport
    ///     keeps its size and that a hidden strip is collapsed with its chevron.
    /// </summary>
    /// <returns>Completion after the strips are shown again.</returns>
    private async Task CheckViewportSizeAsync()
    {
        var overlay = _preview.Overlay;
        var view = _preview.View;
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        var width = view.ActualWidth;
        var height = view.ActualHeight;
        foreach (var (name, statistics, help) in VisibilityCases)
        {
            _preview.ShowStatistics = statistics;
            _preview.ShowControlsHelp = help;
            await SettleAsync();
            var hiddenCollapsed = (statistics || IsHiddenStrip(overlay.StatisticsStrip)) &&
                                  (help || IsHiddenStrip(overlay.ControlsHelpStrip));
            var detail = SizeDetail(width, height, view.ActualWidth, view.ActualHeight);
            detail["sized"] = sized;
            detail["hiddenStripsCollapsed"] = hiddenCollapsed;
            CheckOverlay(name, sized && width > 0 && Near(view.ActualWidth, width) && Near(view.ActualHeight, height) &&
                               hiddenCollapsed, detail);
        }

        _preview.ShowStatistics = true;
        _preview.ShowControlsHelp = true;
        await SettleAsync();
    }

    /// <summary>
    ///     Captures the native frame with the strips collapsed, with the help expanded and with both strips hidden, and
    ///     a render of the preview shown and hidden, at 420 x 420 in English.
    /// </summary>
    /// <returns>Completion after the strips are shown and collapsed again.</returns>
    private async Task CheckNativeCaptureAsync()
    {
        var help = Help();
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(help);
        var collapsedFrame = await CaptureFrameAsync();
        var shownRender = await RenderPreviewAsync();
        var expanded = await SetExpandedAsync(help, true);
        var expandedFrame = await CaptureFrameAsync();
        await SetExpandedAsync(help, false);
        _preview.ShowStatistics = false;
        _preview.ShowControlsHelp = false;
        await SettleAsync();
        var hiddenFrame = await CaptureFrameAsync();
        var hiddenRender = await RenderPreviewAsync();
        _preview.ShowStatistics = true;
        _preview.ShowControlsHelp = true;
        await SettleAsync();
        var expandedEqual = FramesEqual(collapsedFrame, expandedFrame);
        var hiddenEqual = FramesEqual(collapsedFrame, hiddenFrame);
        var rendersCaptured = shownRender is not null && hiddenRender is not null;
        var renderDiffers = rendersCaptured && !shownRender.AsSpan().SequenceEqual(hiddenRender);
        CheckOverlay("native-capture-unchanged-by-overlays",
            sized && expanded is null && expandedEqual && hiddenEqual && renderDiffers,
            new JsonObject
            {
                ["sized"] = sized, [FailureKey] = expanded, ["frameCaptured"] = collapsedFrame is not null,
                ["frameWidth"] = collapsedFrame?.Width, ["frameHeight"] = collapsedFrame?.Height,
                ["expandedFrameEqual"] = expandedEqual, ["hiddenFrameEqual"] = hiddenEqual,
                ["renderCaptured"] = rendersCaptured, ["renderDiffers"] = renderDiffers
            });
    }

    /// <summary>
    ///     Checks the Statistics counts and the help text over their scrims, and the help chevron's glyph over its
    ///     resting fill on the scrim, against the scrim composited on white and on black, with the root in the Light
    ///     and the Dark theme at 420 x 420 in English, and in high contrast only when the system runs it.
    /// </summary>
    /// <returns>Completion after the root's theme is restored.</returns>
    private async Task CheckContrastAsync()
    {
        await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(Help());
        var samples = new JsonArray();
        var passed = true;
        try
        {
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                _root.RequestedTheme = theme;
                await SettleAsync();
                passed &= RecordContrast(samples, theme.ToString());
            }
        }
        finally
        {
            _root.RequestedTheme = ElementTheme.Default;
            await SettleAsync();
        }

        CheckOverlay("overlay-text-contrast", passed, new JsonObject { ["samples"] = samples });
        if (HighContrastUnavailable() is { } reason)
        {
            Skip("overlay-text-contrast-high-contrast", reason);
            return;
        }

        var high = new JsonArray();
        CheckOverlay("overlay-text-contrast-high-contrast", RecordContrast(high, "HighContrast"),
            new JsonObject { ["samples"] = high });
    }

    /// <summary>Tells why the high-contrast contrast check cannot run.</summary>
    /// <returns>Null while the system runs high contrast, else the reason.</returns>
    private static string? HighContrastUnavailable()
    {
        try
        {
            return new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast
                ? null
                : "The system does not run high contrast.";
        }
        catch (Exception failure) when (failure is InvalidOperationException or COMException or UnauthorizedAccessException)
        {
            return "The high contrast state is unavailable: " + failure.Message;
        }
    }

    /// <summary>
    ///     Records the contrast of the Statistics counts and the help text over their scrims (at least 4.5:1) and of
    ///     the help chevron's glyph over its resting fill on the scrim (at least 3:1), on white and on black.
    /// </summary>
    /// <param name="samples">The receiving detail array.</param>
    /// <param name="theme">The root's theme for the record.</param>
    /// <returns>Whether every ratio reaches its gate.</returns>
    private bool RecordContrast(JsonArray samples, string theme)
    {
        var overlay = _preview.Overlay;
        var chevron = overlay.ControlsHelpStrip.Chevron;
        if (ScrimColor(overlay.StatisticsStrip) is not { } top ||
            ScrimColor(overlay.ControlsHelpStrip) is not { } bottom ||
            (chevron.Background as SolidColorBrush)?.Color is not { } fill || !IsShown(chevron))
        {
            samples.Add(new JsonObject
            {
                ["theme"] = theme,
                [FailureKey] =
                    "A scrim or the chevron's resting fill is not a solid brush, or the help chevron is hidden."
            });
            return false;
        }

        var passed = true;
        foreach (var target in new ContrastTarget[]
                 {
                     new("statistics", overlay.StatisticsValues.Foreground, top, null, TextContrast),
                     new("help", overlay.ControlsHelpText.Foreground, bottom, null, TextContrast),
                     new("chevron", chevron.Foreground, bottom, fill, GlyphContrast)
                 })
        {
            passed &= RecordContrastTarget(samples, theme, target);
        }

        return passed;
    }

    /// <summary>Records one text's contrast over its scrim on white and on black.</summary>
    /// <param name="samples">The receiving detail array.</param>
    /// <param name="theme">The root's theme for the record.</param>
    /// <param name="target">The text, its scrim, the fill between them and its gate.</param>
    /// <returns>Whether both ratios reach the gate.</returns>
    private static bool RecordContrastTarget(JsonArray samples, string theme, ContrastTarget target)
    {
        var foreground = (target.Foreground as SolidColorBrush)?.Color;
        var passed = true;
        foreach (var scene in SceneGrays)
        {
            var surface = Composite((scene, scene, scene), target.Scrim);
            if (target.Fill is { } face)
            {
                surface = Composite(surface, face);
            }

            double? ratio = foreground is { } color ? Math.Round(Contrast(color, surface), 3) : null;
            passed &= ratio >= target.Gate;
            samples.Add(new JsonObject
            {
                ["theme"] = theme, ["text"] = target.Text, ["scene"] = scene, ["ratio"] = ratio, ["gate"] = target.Gate,
                ["foreground"] = foreground is { } text ? Hex(text) : null, ["scrim"] = Hex(target.Scrim),
                ["fill"] = target.Fill is { } over ? Hex(over) : null
            });
        }

        return passed;
    }

    /// <summary>Gets the color of a strip's scrim.</summary>
    /// <param name="strip">The strip.</param>
    /// <returns>The scrim's solid color, or null when it has none.</returns>
    private static Windows.UI.Color? ScrimColor(NativeSceneOverlayStrip strip)
    {
        return strip.Children.OfType<Border>().FirstOrDefault()?.Background is SolidColorBrush brush
            ? brush.Color
            : null;
    }

    /// <summary>
    ///     Measures the preview at 420 wide without a height limit with the viewport's minimum height 160: the stage
    ///     must measure 160, and the preview with the strips hidden or a part selected must measure as with the strips
    ///     shown. The expanded state is its own check (<see cref="CheckUnboundedExpandedAsync" />).
    /// </summary>
    /// <param name="state">The state: shown, hidden (both strips), expanded (the help), selected or animated.</param>
    /// <returns>Completion at 420 x 420 with the strips shown and collapsed.</returns>
    private async Task CheckUnboundedMeasureAsync(string state)
    {
        if (state == Expanded)
        {
            await CheckUnboundedExpandedAsync();
            return;
        }

        if (state == Hidden)
        {
            await ShowBothStripsAsync(false);
        }

        _preview.View.MinHeight = ViewportMinimum;
        var (preview, stage, restored) = await MeasureUnboundedAsync(LargeSide);
        if (state == Hidden)
        {
            await ShowBothStripsAsync(true);
        }

        _preview.View.MinHeight = 0;
        restored &= await SetStageSizeAsync(LargeSide, LargeSide);
        var detail = new JsonObject
        {
            ["previewDesiredHeight"] = preview, ["stageDesiredHeight"] = stage,
            ["shownPreviewDesiredHeight"] = _unboundedShown, ["restored"] = restored
        };
        if (state == Shown)
        {
            _unboundedShown = preview;
        }

        var compared = state is Shown or Animated || (_unboundedShown is { } shown && Near(preview, shown));
        CheckOverlay("unbounded-measure-ignores-strips-" + state,
            restored && Near(stage, ViewportMinimum) && compared, detail);
    }

    /// <summary>
    ///     Measures the preview 240 wide without a height limit, with the viewport's minimum height 160, first with the
    ///     help collapsed and then with it expanded: the stage must measure 160 and the preview as with the help
    ///     collapsed; back at 240 x 420, the expanded help must show every line the rulers find, untrimmed.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English with both strips collapsed.</returns>
    /// <remarks>
    ///     At 240 the help needs more lines than a cap left behind by the unbounded measure's 160 DIP basis allows
    ///     (else the check fails as a sample that does not discriminate); at 420 two lines would pass either way.
    /// </remarks>
    private async Task CheckUnboundedExpandedAsync()
    {
        var help = Help();
        var sized = await SetStageSizeAsync(NarrowSide, LargeSide);
        await StabilizeAsync(help);
        _preview.View.MinHeight = ViewportMinimum;
        var (collapsedPreview, collapsedStage, collapsedRestored) = await MeasureUnboundedAsync(NarrowSide);
        await StabilizeAsync(help);
        var expanded = await SetExpandedAsync(help, true);
        var (preview, stage, restored) = await MeasureUnboundedAsync(NarrowSide);
        var stable = await StabilizeAsync(help);
        var expect = Expect(help);
        var width = _preview.Overlay.ActualWidth;
        var full = FullExpandedHeight(help, expect, width);
        var lines = FullLines(help, expect, width);
        var leftBehind = AllowedLines(ExpandedShare * ViewportMinimum, expect.LineHeight);
        var discriminates = lines > leftBehind;
        var height = help.Strip.ActualHeight;
        var trimmed = IsTrimmed(help);
        await SetExpandedAsync(help, false);
        _preview.View.MinHeight = 0;
        var back = await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("unbounded-measure-ignores-strips-" + Expanded,
            sized && collapsedRestored && expanded is null && restored && stable && back &&
            Near(collapsedStage, ViewportMinimum) && Near(stage, ViewportMinimum) && Near(preview, collapsedPreview) &&
            discriminates && Near(height, full) && !trimmed,
            new JsonObject
            {
                [FailureKey] = expanded ?? (discriminates
                    ? null
                    : "The sample does not discriminate: the help fits the lines a 160 DIP basis allows."),
                ["width"] = width, ["collapsedPreviewDesiredHeight"] = collapsedPreview,
                ["previewDesiredHeight"] = preview, ["stageDesiredHeight"] = stage, ["expandedHeight"] = height,
                ["expectedHeight"] = full, ["lines"] = lines, ["linesLeftBehind"] = leftBehind, ["trimmed"] = trimmed,
                ["restored"] = sized && collapsedRestored && restored && back
            });
    }

    /// <summary>Shows or hides both strips and settles.</summary>
    /// <param name="shown">Whether the strips are shown.</param>
    /// <returns>Completion after layout settled.</returns>
    private async Task ShowBothStripsAsync(bool shown)
    {
        _preview.ShowStatistics = shown;
        _preview.ShowControlsHelp = shown;
        await SettleAsync();
    }

    /// <summary>
    ///     Records each strip's collapsed height and both strips' share of the viewport at 420 x 420 and 320 x 240, in
    ///     English and pseudo-localized, for one state.
    /// </summary>
    /// <param name="state">The state: typical, selected, error or animated.</param>
    /// <returns>Completion at 420 x 420 in English.</returns>
    private async Task CheckStripsOneLineAsync(string state)
    {
        foreach (var language in Languages)
        {
            _language.SetLanguage(language);
            foreach (var (width, height) in Sizes)
            {
                var sized = await SetStageSizeAsync(width, height);
                await StabilizeAsync(Statistics());
                await StabilizeAsync(Help());
                CheckOneLine(state, language, width < LargeSide, sized);
            }
        }

        _language.SetLanguage(Languages[0]);
        await SetStageSizeAsync(LargeSide, LargeSide);
    }

    /// <summary>
    ///     Checks one sample: each strip one line high, as its own measure and as the rulers say; at text scale 1.0 one
    ///     line at most 28.5 DIP and the strips' share of the viewport within the gate (otherwise recorded with the
    ///     scale); in the selected state the same heights as with nothing selected.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="language">The display language.</param>
    /// <param name="small">Whether the viewport is 320 x 240 rather than 420 x 420.</param>
    /// <param name="sized">Whether the viewport reached its size.</param>
    private void CheckOneLine(string state, string language, bool small, bool sized)
    {
        var statistics = Statistics();
        var help = Help();
        var top = statistics.Strip.ActualHeight;
        var bottom = help.Strip.ActualHeight;
        var topLine = Expect(statistics).OneLine;
        var bottomLine = Expect(help).OneLine;
        var viewport = _preview.View.ActualHeight;
        var coverage = viewport > 0 ? (top + bottom) / viewport : double.PositiveInfinity;
        var scale = TextScale();
        var unitScale = scale is { } factor && Math.Abs(factor - 1) < ScaleTolerance;
        var gate = small ? SmallCoverageGate : LargeCoverageGate;
        var size = small ? "320x240" : "420x420";
        var key = size + "-" + language;
        var heights = sized && statistics.Strip.Visibility == Visibility.Visible &&
                      help.Strip.Visibility == Visibility.Visible && Near(top, statistics.Strip.OneLineHeight) &&
                      Near(top, topLine) && Near(bottom, help.Strip.OneLineHeight) && Near(bottom, bottomLine);
        var gated = !unitScale || (topLine <= OneLineGate && bottomLine <= OneLineGate && coverage <= gate);
        var matchesTypical = true;
        if (state == Typical)
        {
            _typicalStrips[key] = (top, bottom);
        }
        else if (state == Selected)
        {
            matchesTypical = _typicalStrips.TryGetValue(key, out var typical) && Near(top, typical.Top) &&
                             Near(bottom, typical.Bottom);
        }

        CheckOverlay("strips-one-line-" + size + "-" + state + "-" + language, heights && gated && matchesTypical,
            new JsonObject
            {
                ["top"] = top, ["bottom"] = bottom, ["rulerTop"] = topLine, ["rulerBottom"] = bottomLine,
                ["viewport"] = viewport, ["coverage"] = Finite(Math.Round(coverage, 4)), ["gate"] = gate,
                ["previewShare"] = Finite(Math.Round((top + bottom) / _preview.ActualHeight, 4)),
                ["textScale"] = scale, ["gatedAtTextScale"] = unitScale, ["sized"] = sized,
                ["matchesTypical"] = matchesTypical,
                ["chevronsShown"] = (IsShown(statistics.Strip.Chevron) ? 1 : 0) + (IsShown(help.Strip.Chevron) ? 1 : 0)
            });
    }

    /// <summary>
    ///     Scans seven widths at a viewport height of 420, collapsed, in both languages: each strip's natural and text
    ///     widths agree with the rulers, the chevron shows exactly when the rulers' natural width exceeds the free
    ///     width and exactly when the text is cut, the strip is one line high, the segments lie where the rule puts
    ///     them and a shown chevron is where and as large as the rule says; at 1,600 no chevron and nothing trimmed,
    ///     at 200 both chevrons.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English.</returns>
    private async Task CheckChevronScansAsync()
    {
        foreach (var language in Languages)
        {
            _language.SetLanguage(language);
            var statisticsSteps = new JsonArray();
            var helpSteps = new JsonArray();
            var statisticsPassed = true;
            var helpPassed = true;
            for (var index = 0; index < ScanWidths.Length; index++)
            {
                var sized = await SetStageSizeAsync(ScanWidths[index], LargeSide);
                var (statistics, statisticsStep) = await ScanStepAsync(Statistics(), index, sized);
                var (help, helpStep) = await ScanStepAsync(Help(), index, sized);
                statisticsPassed &= statistics;
                helpPassed &= help;
                statisticsSteps.Add(statisticsStep);
                helpSteps.Add(helpStep);
            }

            CheckOverlay("chevron-only-when-trimmed-statistics-" + language, statisticsPassed,
                new JsonObject { ["steps"] = statisticsSteps });
            CheckOverlay("chevron-only-when-trimmed-help-" + language, helpPassed,
                new JsonObject { ["steps"] = helpSteps });
        }

        _language.SetLanguage(Languages[0]);
        await SetStageSizeAsync(LargeSide, LargeSide);
    }

    /// <summary>Stabilizes one strip and checks it against the rulers at one scan width.</summary>
    /// <param name="parts">The strip.</param>
    /// <param name="index">The width's index in <see cref="ScanWidths" />; the first and last are gated ends.</param>
    /// <param name="sized">Whether the viewport reached the width.</param>
    /// <returns>Whether the step holds, with its record.</returns>
    private async Task<(bool Passed, JsonObject Detail)> ScanStepAsync(StripParts parts, int index, bool sized)
    {
        var stable = await StabilizeAsync(parts);
        var expect = Expect(parts);
        var strip = parts.Strip;
        var width = _preview.Overlay.ActualWidth;
        var free = FreeWidth(width);
        var trimmedWidth = expect.Trimmed(width);
        var overflows = expect.Overflows(width);
        var shown = strip.Chevron.Visibility == Visibility.Visible;
        var trimmed = IsTrimmed(parts);
        var (placed, segments) = ReadSegments(parts, expect, width, shown);
        var (chevronHolds, chevron) = ReadChevron(parts, expect, shown);
        var ends = index switch
        {
            0 => shown,
            _ when index == ScanWidths.Length - 1 => !shown && !trimmed,
            _ => true
        };
        var passed = sized && stable && Near(strip.NaturalWidth, expect.Natural) &&
                     Near(strip.TextWidth, overflows ? trimmedWidth : free) && shown == overflows && shown == trimmed &&
                     Near(strip.ActualHeight, expect.OneLine) && placed && chevronHolds && ends;
        return (passed, new JsonObject
        {
            ["width"] = width, ["rasterizationScale"] = _preview.XamlRoot?.RasterizationScale, ["sized"] = sized,
            ["stable"] = stable, ["natural"] = strip.NaturalWidth, ["rulerNatural"] = expect.Natural,
            ["textWidth"] = strip.TextWidth, ["rulerFree"] = free, ["rulerTrimmed"] = trimmedWidth,
            ["chevron"] = shown, ["trimmed"] = trimmed, ["height"] = strip.ActualHeight,
            ["rulerOneLine"] = expect.OneLine, ["segments"] = segments, ["chevronPlace"] = chevron, ["ends"] = ends,
            ["passed"] = passed
        });
    }

    /// <summary>
    ///     Checks where a one-line strip laid its segments out. The lead's room starts at the padding. While the text
    ///     fits, the trail's (or a lone lead's) room ends at the free width's end and the lead's room stops the
    ///     spacing short of the counts' text. While it is cut beside the chevron, the trail's (or a lone lead's) room
    ///     ends at the trimmed width's end, the lead is left out or its room is at least a chevron wide and stops the
    ///     spacing short of the counts' text, and counts that fit the line are not trimmed. The counts are
    ///     end-aligned in their room.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <param name="expect">The rulers' reading of its text.</param>
    /// <param name="width">The strip's width.</param>
    /// <param name="cut">Whether the chevron shows, so the text lies beside it.</param>
    /// <returns>Whether the segments lie where the rule puts them, with the record.</returns>
    /// <remarks>
    ///     The edges read are the segments' rooms (<see cref="Room" />), which the strip makes wider than their text;
    ///     the counts are end-aligned, so their text begins at the room's end less the rulers' trail width. A text
    ///     block's own bounds are not its room: they start at the room's start and are as wide as its text, so the
    ///     end-aligned counts draw past them, flush with the room's end. The text widths are recorded beside the
    ///     rooms.
    /// </remarks>
    private static (bool Placed, JsonObject Detail) ReadSegments(StripParts parts, StripExpectation expect,
        double width, bool cut)
    {
        var text = cut ? expect.Trimmed(width) : FreeWidth(width);
        var end = StripPadding + text;
        var lead = parts.Lead;
        var leadRoom = Room(lead);
        // An empty lead shows nothing wherever it lies.
        var leftOut = LeadLeftOut(parts) || lead.Text.Length == 0;
        var leadWide = !cut || leftOut || leadRoom.Width >= expect.ChevronSize - Tolerance;
        double? trailRight = null;
        double? trailTextWidth = null;
        bool ending;
        bool clear;
        var countsWhole = true;
        var endAligned = true;
        if (parts.Trail is { } trail && expect.TrailWidth > 0)
        {
            trailRight = Room(trail).Right;
            trailTextWidth = trail.ActualWidth;
            var countsStart = end - Math.Min(expect.TrailWidth, text);
            ending = Near(trailRight.Value, end);
            clear = leftOut || leadRoom.Right <= countsStart - SegmentGap + Tolerance;
            countsWhole = expect.TrailWidth > text || !trail.IsTextTrimmed;
            endAligned = trail.TextAlignment == TextAlignment.End;
        }
        else
        {
            ending = leftOut || Near(leadRoom.Right, end);
            clear = true;
        }

        var placed = Near(leadRoom.X, StripPadding) && leadWide && ending && clear && countsWhole && endAligned;
        return (placed, new JsonObject
        {
            ["textEnd"] = end, ["leadLeft"] = leadRoom.X, ["leadRight"] = leadRoom.Right, ["leadLeftOut"] = leftOut,
            ["leadTextWidth"] = lead.ActualWidth, ["trailRight"] = trailRight, ["trailTextWidth"] = trailTextWidth,
            ["trailEndAligned"] = endAligned, ["countsWhole"] = countsWhole, ["placed"] = placed
        });
    }

    /// <summary>
    ///     Checks a shown chevron: square at the rulers' side, at the strip's trailing end inside the padding and the
    ///     chevron spacing past the text, centered on the line along the strip's fixed edge, its tooltip naming its
    ///     action and then the strip's whole text. A hidden chevron holds trivially.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <param name="expect">The rulers' reading of its text.</param>
    /// <param name="shown">Whether the chevron is shown.</param>
    /// <returns>Whether the chevron is placed and named as the rule says, with the record.</returns>
    private static (bool Holds, JsonObject? Detail) ReadChevron(StripParts parts, StripExpectation expect, bool shown)
    {
        if (!shown)
        {
            return (true, null);
        }

        var strip = parts.Strip;
        var chevron = strip.Chevron;
        var side = expect.ChevronSize;
        var bounds = chevron.TransformToVisual(strip)
            .TransformBounds(new Rect(0, 0, chevron.ActualWidth, chevron.ActualHeight));
        var lineTop = parts.BottomEdge ? strip.ActualHeight - expect.OneLine : 0;
        var center = bounds.Y + bounds.Height / 2;
        var name = AutomationProperties.GetName(chevron);
        var tip = ToolTipService.GetToolTip(chevron) as string;
        string[] lines = [name, parts.Lead.Text, parts.Trail?.Text ?? ""];
        var expectedTip = string.Join(ToolTipLineBreak, lines.Where(static line => line.Length > 0));
        var holds = Near(chevron.ActualWidth, side) && Near(chevron.ActualHeight, side) &&
                    Near(bounds.X, strip.ActualWidth - StripPadding - side) &&
                    bounds.X >= StripPadding + expect.Trimmed(strip.ActualWidth) + ChevronGap - Tolerance &&
                    WithinLayoutRounding(center, lineTop + expect.OneLine / 2) && !string.IsNullOrEmpty(name) &&
                    tip == expectedTip;
        return (holds, new JsonObject
        {
            ["x"] = bounds.X, ["y"] = bounds.Y, ["width"] = chevron.ActualWidth, ["height"] = chevron.ActualHeight,
            ["rulerSide"] = side, ["name"] = name, ["toolTip"] = tip, ["holds"] = holds
        });
    }

    /// <summary>
    ///     Scans each strip one DIP at a time from eight below to eight above the rulers' threshold W* = N + 16 and
    ///     back, in both languages: the chevron shows exactly below W* and exactly when trimmed, with one change each
    ///     way at the same width.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English.</returns>
    private async Task CheckChevronThresholdsAsync()
    {
        foreach (var language in Languages)
        {
            _language.SetLanguage(language);
            foreach (var parts in new[] { Statistics(), Help() })
            {
                await SetStageSizeAsync(LargeSide, LargeSide);
                await CheckThresholdAsync(parts, language);
            }
        }

        _language.SetLanguage(Languages[0]);
        await SetStageSizeAsync(LargeSide, LargeSide);
    }

    /// <summary>Scans one strip across its threshold, up and then down.</summary>
    /// <param name="parts">The strip.</param>
    /// <param name="language">The display language, for the check's name.</param>
    /// <returns>Completion once the check is recorded.</returns>
    private async Task CheckThresholdAsync(StripParts parts, string language)
    {
        await StabilizeAsync(parts);
        var expect = Expect(parts);
        var threshold = expect.Threshold;
        var scale = _preview.XamlRoot?.RasterizationScale ?? 1;
        var rising = await ScanThresholdAsync(parts, threshold, RisingOffsets, scale);
        var falling = await ScanThresholdAsync(parts, threshold, FallingOffsets, scale);
        var passed = rising.Passed && falling.Passed && rising.Transitions == 1 && falling.Transitions == 1 &&
                     rising.Boundary is { } up && falling.Boundary is { } down && up == down && rising.Mixed &&
                     falling.Mixed;
        CheckOverlay("chevron-threshold-" + parts.Name + "-" + language, passed, new JsonObject
        {
            ["rulerNatural"] = expect.Natural, ["threshold"] = threshold, ["rasterizationScale"] = scale,
            ["risingTransitions"] = rising.Transitions, ["fallingTransitions"] = falling.Transitions,
            ["risingBoundary"] = rising.Boundary, ["fallingBoundary"] = falling.Boundary, ["rising"] = rising.Steps,
            ["falling"] = falling.Steps
        });
    }

    /// <summary>
    ///     Steps one strip's viewport width through offsets from its threshold. At a fractional display scale the steps
    ///     within one physical pixel of the threshold are recorded, not gated.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <param name="threshold">The rulers' threshold W*.</param>
    /// <param name="offsets">The offsets, in order.</param>
    /// <param name="scale">The display's rasterization scale.</param>
    /// <returns>The scan.</returns>
    private async Task<ThresholdScan> ScanThresholdAsync(StripParts parts, double threshold, int[] offsets,
        double scale)
    {
        var steps = new JsonArray();
        var passed = true;
        var transitions = 0;
        int? boundary = null;
        (bool Shown, int Offset)? previous = null;
        var anyShown = false;
        var anyHidden = false;
        var fractional = Math.Abs(scale - Math.Round(scale)) > ScaleTolerance;
        foreach (var offset in offsets)
        {
            var sized = await SetStageSizeAsync(threshold + offset, LargeSide);
            var stable = await StabilizeAsync(parts);
            var actual = _preview.Overlay.ActualWidth;
            var shown = parts.Strip.Chevron.Visibility == Visibility.Visible;
            var trimmed = IsTrimmed(parts);
            var gated = !fractional || Math.Abs(actual - threshold) >= 1 / scale;
            var holds = sized && stable && shown == (actual < threshold) && shown == trimmed;
            passed &= !gated || holds;
            if (previous is { } last && last.Shown != shown)
            {
                transitions++;
                boundary = shown ? last.Offset : offset;
            }

            previous = (shown, offset);
            anyShown |= shown;
            anyHidden |= !shown;
            steps.Add(new JsonObject
            {
                ["offset"] = offset, ["width"] = actual, ["sized"] = sized, ["stable"] = stable, ["chevron"] = shown,
                ["trimmed"] = trimmed, ["gated"] = gated, ["holds"] = holds
            });
        }

        return new ThresholdScan(passed, transitions, boundary, anyShown && anyHidden, steps);
    }

    /// <summary>
    ///     Sets the viewport 30 DIP wider than the English help needs, where the pseudo-localized help overflows, and
    ///     switches the language without resizing: pseudo-localized shows the chevron and trims, English shows neither,
    ///     pseudo-localized again shows both. A behavior check: a language switch changes the trimmed text's width, so
    ///     the help's own measure runs again with or without the strip's text callbacks; the in-place text samples
    ///     (<see cref="CheckChevronFollowsTextAsync" />, <see cref="CheckChevronFollowsHelpTextAsync" />) catch a
    ///     strip without them. Each step records the help's desired width.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English.</returns>
    private async Task CheckChevronFollowsLanguageAsync()
    {
        var help = Help();
        _language.SetLanguage(Languages[0]);
        await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(help);
        var english = Expect(help).Natural;
        _language.SetLanguage(Languages[1]);
        await StabilizeAsync(help);
        var pseudo = Expect(help).Natural;
        var width = english + LanguageMargin;
        var discriminates = pseudo > FreeWidth(width);
        var sized = await SetStageSizeAsync(width, LargeSide);
        var steps = new JsonArray();
        var passed = sized && discriminates;
        passed &= await LanguageStepAsync(help, Languages[1], true, steps);
        passed &= await LanguageStepAsync(help, Languages[0], false, steps);
        passed &= await LanguageStepAsync(help, Languages[1], true, steps);
        _language.SetLanguage(Languages[0]);
        await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("chevron-follows-language-at-fixed-width-help", passed, new JsonObject
        {
            ["englishNatural"] = english, ["pseudoNatural"] = pseudo, ["width"] = width, ["sized"] = sized,
            [FailureKey] = discriminates ? null : "The sample does not discriminate: the pseudo-localized help fits.",
            ["steps"] = steps
        });
    }

    /// <summary>Switches the language at a fixed width and reads the strip once it is stable.</summary>
    /// <param name="parts">The strip.</param>
    /// <param name="language">The language to switch to.</param>
    /// <param name="overflows">Whether the chevron and trimming are expected.</param>
    /// <param name="steps">Receives the step's record.</param>
    /// <returns>Whether the chevron and trimming are as expected.</returns>
    private async Task<bool> LanguageStepAsync(StripParts parts, string language, bool overflows, JsonArray steps)
    {
        _language.SetLanguage(language);
        var stable = await StabilizeAsync(parts);
        var shown = parts.Strip.Chevron.Visibility == Visibility.Visible;
        var trimmed = IsTrimmed(parts);
        steps.Add(new JsonObject
        {
            ["language"] = language, ["width"] = _preview.Overlay.ActualWidth, ["stable"] = stable,
            ["chevron"] = shown, ["trimmed"] = trimmed, ["leadDesiredWidth"] = parts.Lead.DesiredSize.Width
        });
        return stable && shown == overflows && trimmed == overflows;
    }

    /// <summary>
    ///     Changes the Statistics caption in place at 420 x 420 in English, the strip shown throughout: a caption too
    ///     long for the line (chevron, trimmed), a caption cut so that the line lies between T + 2 and F - 2 (no
    ///     chevron, nothing trimmed), then the fixture's caption again (no chevron).
    /// </summary>
    /// <returns>Completion with the fixture's caption shown.</returns>
    private async Task CheckChevronFollowsTextAsync()
    {
        _language.SetLanguage(Languages[0]);
        var statistics = Statistics();
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(statistics);
        var counts = new SceneDrawStatistics(1, 1, 0);
        var width = _preview.Overlay.ActualWidth;
        var expect = Expect(statistics);
        var free = FreeWidth(width);
        var trimmedWidth = expect.Trimmed(width);
        var longCaption = string.Join(' ', Enumerable.Repeat(OverlayName, LongCaptionRepeats));
        var longNatural = CaptionNatural(statistics, expect, longCaption);
        var cut = CutCaption(statistics, expect, longCaption, trimmedWidth + TextMargin, free - TextMargin);
        var steps = new JsonArray();
        var passed = sized && longNatural > free && cut is not null;
        passed &= await CaptionStepAsync(statistics, longCaption, counts, true, steps);
        if (cut is not null)
        {
            passed &= await CaptionStepAsync(statistics, cut, counts, false, steps);
        }

        passed &= await CaptionStepAsync(statistics, OverlayName, counts, false, steps);
        CheckOverlay("chevron-follows-text-at-fixed-width-statistics", passed, new JsonObject
        {
            ["width"] = width, ["rulerFree"] = free, ["rulerTrimmed"] = trimmedWidth, ["longNatural"] = longNatural,
            ["cutCaption"] = cut, ["cutNatural"] = cut is null ? null : CaptionNatural(statistics, expect, cut),
            ["sized"] = sized, ["steps"] = steps
        });
    }

    /// <summary>Gets the rulers' natural line width of the Statistics strip with another caption.</summary>
    /// <param name="parts">The Statistics strip.</param>
    /// <param name="expect">The rulers' reading of its current counts.</param>
    /// <param name="caption">The caption.</param>
    /// <returns>The natural width of the caption and the counts.</returns>
    private double CaptionNatural(StripParts parts, StripExpectation expect, string caption)
    {
        return NaturalWidth(RulerSize(parts.Lead, caption, double.PositiveInfinity, TextWrapping.NoWrap, 0).Width,
            expect.TrailWidth);
    }

    /// <summary>Finds the shortest prefix of a caption whose line lies strictly between two widths.</summary>
    /// <param name="parts">The Statistics strip.</param>
    /// <param name="expect">The rulers' reading of its current counts.</param>
    /// <param name="caption">The caption to cut.</param>
    /// <param name="low">The width the line must exceed.</param>
    /// <param name="high">The width the line must stay below.</param>
    /// <returns>The prefix, never ending in a space, or null when no prefix lands between the widths.</returns>
    private string? CutCaption(StripParts parts, StripExpectation expect, string caption, double low, double high)
    {
        for (var length = 1; length <= caption.Length; length++)
        {
            var prefix = caption[..length];
            var natural = CaptionNatural(parts, expect, prefix);
            if (!prefix.EndsWith(' ') && natural > low && natural < high)
            {
                return prefix;
            }
        }

        return null;
    }

    /// <summary>
    ///     Shows another caption in place through the bound Statistics strip and reads the strip once stable.
    /// </summary>
    /// <param name="parts">The Statistics strip.</param>
    /// <param name="caption">The caption.</param>
    /// <param name="counts">The fixture's counts, shown unchanged.</param>
    /// <param name="overflows">Whether the chevron and trimming are expected.</param>
    /// <param name="steps">Receives the step's record.</param>
    /// <returns>Whether the strip stayed shown and the chevron and trimming are as expected.</returns>
    private async Task<bool> CaptionStepAsync(StripParts parts, string caption, SceneDrawStatistics counts,
        bool overflows, JsonArray steps)
    {
        _preview.Overlay.Statistics.Show(caption, counts, _localization);
        var stable = await StabilizeAsync(parts);
        var visible = parts.Strip.Visibility == Visibility.Visible;
        var shown = parts.Strip.Chevron.Visibility == Visibility.Visible;
        var trimmed = IsTrimmed(parts);
        steps.Add(new JsonObject
        {
            ["caption"] = caption, ["stable"] = stable, ["visible"] = visible, ["chevron"] = shown,
            ["trimmed"] = trimmed, ["natural"] = parts.Strip.NaturalWidth
        });
        return stable && visible && shown == overflows && trimmed == overflows;
    }

    /// <summary>
    ///     Changes the help text in place at 420 x 420 in English, the strip shown throughout: a text too long for the
    ///     line (chevron, trimmed), a prefix of it whose natural width lies between T + 2 and F - 2 (no chevron,
    ///     nothing trimmed), then the bound help again (as the rulers say for it).
    /// </summary>
    /// <returns>Completion with the bound help text shown again.</returns>
    /// <remarks>
    ///     The prefix's trimmed rendering at the old width matches the long text's, so a strip without its text
    ///     callbacks keeps the chevron and the trimming; only the strip's own measure lets the prefix fit.
    /// </remarks>
    private async Task CheckChevronFollowsHelpTextAsync()
    {
        _language.SetLanguage(Languages[0]);
        var help = Help();
        var text = _preview.Overlay.ControlsHelpText;
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(help);
        var original = text.Text;
        var width = _preview.Overlay.ActualWidth;
        var expect = Expect(help);
        var free = FreeWidth(width);
        var trimmedWidth = expect.Trimmed(width);
        var longText = string.Join(' ', Enumerable.Repeat(original, LongHelpRepeats));
        var longNatural = CaptionNatural(help, expect, longText);
        var cut = CutCaption(help, expect, longText, trimmedWidth + TextMargin, free - TextMargin);
        var steps = new JsonArray();
        var passed = sized && longNatural > free && cut is not null;
        passed &= await HelpStepAsync(help, longText, true, steps);
        if (cut is not null)
        {
            passed &= await HelpStepAsync(help, cut, false, steps);
        }

        passed &= await HelpStepAsync(help, original, expect.Overflows(width), steps);
        CheckOverlay("chevron-follows-text-at-fixed-width-help", passed, new JsonObject
        {
            ["width"] = width, ["rulerFree"] = free, ["rulerTrimmed"] = trimmedWidth, ["longNatural"] = longNatural,
            ["cutText"] = cut, ["cutNatural"] = cut is null ? null : CaptionNatural(help, expect, cut),
            ["sized"] = sized, ["steps"] = steps
        });
    }

    /// <summary>Shows another help text in place and reads the strip once stable.</summary>
    /// <param name="parts">The help strip.</param>
    /// <param name="value">The text.</param>
    /// <param name="overflows">Whether the chevron and trimming are expected.</param>
    /// <param name="steps">Receives the step's record.</param>
    /// <returns>Whether the strip stayed shown and the chevron and trimming are as expected.</returns>
    private async Task<bool> HelpStepAsync(StripParts parts, string value, bool overflows, JsonArray steps)
    {
        parts.Lead.Text = value;
        var stable = await StabilizeAsync(parts);
        var visible = parts.Strip.Visibility == Visibility.Visible;
        var shown = parts.Strip.Chevron.Visibility == Visibility.Visible;
        var trimmed = IsTrimmed(parts);
        steps.Add(new JsonObject
        {
            ["textLength"] = value.Length, ["stable"] = stable, ["visible"] = visible, ["chevron"] = shown,
            ["trimmed"] = trimmed, ["natural"] = parts.Strip.NaturalWidth
        });
        return stable && visible && shown == overflows && trimmed == overflows;
    }

    /// <summary>
    ///     Expands and collapses the help at 420 x 420 and the Statistics strip at 240 x 240, in English, through each
    ///     chevron's Invoke pattern, then checks that neither expansion moved the viewport.
    /// </summary>
    /// <returns>Completion at 420 x 420 with both strips collapsed.</returns>
    private async Task CheckExpansionsAsync()
    {
        _language.SetLanguage(Languages[0]);
        var (helpKept, help) = await CheckExpansionAsync(Help(), LargeSide);
        var (statisticsKept, statistics) = await CheckExpansionAsync(Statistics(), NarrowSide);
        CheckOverlay("expanding-keeps-viewport-size", helpKept && statisticsKept,
            new JsonObject { ["help"] = help, ["statistics"] = statistics });
        await SetStageSizeAsync(LargeSide, LargeSide);
    }

    /// <summary>
    ///     Expands one strip and collapses it again: the collapsed glyph and name, then every line the rulers find at
    ///     the trimmed width within the 40% cap, nothing trimmed, the glyph and name flipped, the chevron as far from
    ///     the strip's fixed edge as before and the view's size and native frame unchanged, then one line again.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <param name="side">The viewport's side.</param>
    /// <returns>Whether the rulers confirm the overflow and the viewport kept its size, with that record.</returns>
    private async Task<(bool ViewKept, JsonObject Detail)> CheckExpansionAsync(StripParts parts, double side)
    {
        var sized = await SetStageSizeAsync(side, side);
        await StabilizeAsync(parts);
        var strings = Strings();
        var expect = Expect(parts);
        var stage = _preview.Overlay;
        var width = stage.ActualWidth;
        var limit = ExpandedShare * stage.ActualHeight;
        var overflows = expect.Overflows(width);
        var collapsedGlyph = parts.BottomEdge ? ChevronUp : ChevronDown;
        var expandedGlyph = parts.BottomEdge ? ChevronDown : ChevronUp;
        var before = ReadExpansion(parts);
        var beforeShown = IsShown(parts.Strip.Chevron);
        var (beforePlaced, beforeChevron) = ReadChevron(parts, expect, beforeShown);
        var frameBefore = await CaptureFrameAsync();
        var opened = Invoke(parts.Strip.Chevron);
        var openStable = await StabilizeAsync(parts);
        var open = ReadExpansion(parts);
        var openShown = IsShown(parts.Strip.Chevron);
        var (openPlaced, openChevron) = ReadChevron(parts, expect, openShown);
        var frameOpen = await CaptureFrameAsync();
        var full = FullExpandedHeight(parts, expect, width);
        var closed = Invoke(parts.Strip.Chevron);
        var closeStable = await StabilizeAsync(parts);
        var after = ReadExpansion(parts);
        // Only a real expansion can show that the viewport kept its size while a strip grew over it.
        var viewKept = overflows && opened is null && open.IsExpanded && open.Height > before.Height + Tolerance &&
                       Near(open.View.Width, before.View.Width) && Near(open.View.Height, before.View.Height);
        var beforeHolds = sized && overflows && !before.IsExpanded && before.Glyph == collapsedGlyph &&
                          before.Name == strings.GetString(parts.ExpandKey) && beforeShown && beforePlaced;
        var openHolds = opened is null && openStable && open.IsExpanded && Near(open.Height, full) &&
                        open.Height <= limit + Tolerance && !open.Trimmed && open.Glyph == expandedGlyph &&
                        open.Name == strings.GetString(parts.CollapseKey) && Near(open.Edge, before.Edge) && viewKept &&
                        openShown && openPlaced && FramesEqual(frameBefore, frameOpen);
        var afterHolds = closed is null && closeStable && !after.IsExpanded && Near(after.Height, expect.OneLine) &&
                         after.Glyph == collapsedGlyph && after.Name == strings.GetString(parts.ExpandKey);
        CheckOverlay("chevron-expands-and-collapses-" + parts.Name, beforeHolds && openHolds && afterHolds,
            new JsonObject
            {
                ["side"] = side, ["sized"] = sized, ["rulerOverflows"] = overflows, ["limit"] = limit,
                ["expectedHeight"] = full, ["lines"] = FullLines(parts, expect, width),
                ["before"] = DescribeExpansion(before), ["beforeChevron"] = beforeChevron,
                ["open"] = DescribeExpansion(open), ["openChevron"] = openChevron, ["after"] = DescribeExpansion(after),
                ["openFailure"] = opened, ["closeFailure"] = closed,
                ["frameEqual"] = FramesEqual(frameBefore, frameOpen)
            });
        return (viewKept, new JsonObject
        {
            ["side"] = side, ["rulerOverflows"] = overflows, ["viewWidth"] = before.View.Width,
            ["viewHeight"] = before.View.Height, ["expandedViewWidth"] = open.View.Width,
            ["expandedViewHeight"] = open.View.Height
        });
    }

    /// <summary>Reads one strip's expansion state, chevron, height and the view's size.</summary>
    /// <param name="parts">The strip.</param>
    /// <returns>The state.</returns>
    private ExpansionState ReadExpansion(StripParts parts)
    {
        var chevron = parts.Strip.Chevron;
        return new ExpansionState(parts.Strip.IsExpanded, (chevron.Content as FontIcon)?.Glyph ?? "",
            AutomationProperties.GetName(chevron), parts.Strip.ActualHeight, ChevronEdgeDistance(parts),
            IsTrimmed(parts), new Size(_preview.View.ActualWidth, _preview.View.ActualHeight));
    }

    /// <summary>
    ///     Expands each strip eight DIPs below its threshold in English, widens the viewport to eight DIPs above it and
    ///     narrows it again: above the threshold the strip stays expanded but shows one line without a chevron and
    ///     nothing trimmed; below it the chevron returns with the collapse glyph and name over every line the rulers
    ///     find.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English with both strips collapsed.</returns>
    private async Task CheckExpandedFollowsWidthAsync()
    {
        _language.SetLanguage(Languages[0]);
        foreach (var parts in new[] { Statistics(), Help() })
        {
            await SetStageSizeAsync(LargeSide, LargeSide);
            await StabilizeAsync(parts);
            var threshold = Expect(parts).Threshold;
            var narrowed = await SetStageSizeAsync(threshold - ThresholdBeyond, LargeSide);
            await StabilizeAsync(parts);
            var expanded = await SetExpandedAsync(parts, true);
            var widened = await SetStageSizeAsync(threshold + ThresholdBeyond, LargeSide);
            var wideStable = await StabilizeAsync(parts);
            var fits = ReadExpansion(parts);
            var wideChevron = IsShown(parts.Strip.Chevron);
            var fitsHolds = widened && wideStable && fits.IsExpanded && !wideChevron &&
                            Near(fits.Height, Expect(parts).OneLine) && !fits.Trimmed;
            var back = await SetStageSizeAsync(threshold - ThresholdBeyond, LargeSide);
            var backStable = await StabilizeAsync(parts);
            var expect = Expect(parts);
            var again = ReadExpansion(parts);
            var full = FullExpandedHeight(parts, expect, _preview.Overlay.ActualWidth);
            var collapseGlyph = parts.BottomEdge ? ChevronDown : ChevronUp;
            var againHolds = back && backStable && again.IsExpanded && IsShown(parts.Strip.Chevron) &&
                             again.Glyph == collapseGlyph && again.Name == Strings().GetString(parts.CollapseKey) &&
                             Near(again.Height, full) && !again.Trimmed;
            var collapsed = await SetExpandedAsync(parts, false);
            CheckOverlay("expanded-strip-follows-width-" + parts.Name,
                narrowed && expanded is null && fitsHolds && againHolds && collapsed is null,
                new JsonObject
                {
                    ["threshold"] = threshold, ["narrowed"] = narrowed, [FailureKey] = expanded ?? collapsed,
                    ["fits"] = DescribeExpansion(fits), ["chevronAboveThreshold"] = wideChevron,
                    ["again"] = DescribeExpansion(again), ["expectedHeight"] = full
                });
        }

        await SetStageSizeAsync(LargeSide, LargeSide);
    }

    /// <summary>
    ///     Expands the help at 240 x 100 in English, where 40% of the viewport leaves room for one line only: the strip
    ///     keeps one line, trimmed, with its chevron shown pointing back and named for collapsing.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English with the help collapsed.</returns>
    private async Task CheckOneLineCapAsync()
    {
        _language.SetLanguage(Languages[0]);
        var help = Help();
        var sized = await SetStageSizeAsync(NarrowSide, OneLineCapHeight);
        await StabilizeAsync(help);
        var expect = Expect(help);
        var stage = _preview.Overlay;
        var limit = ExpandedShare * stage.ActualHeight;
        var allowed = AllowedLines(limit, expect.LineHeight);
        var overflows = expect.Overflows(stage.ActualWidth);
        var expanded = await SetExpandedAsync(help, true);
        var state = ReadExpansion(help);
        var shown = IsShown(help.Strip.Chevron);
        var holds = sized && overflows && allowed == 1 && expanded is null && state.IsExpanded &&
                    Near(state.Height, expect.OneLine) && state.Trimmed && shown && state.Glyph == ChevronDown &&
                    state.Name == Strings().GetString(help.CollapseKey);
        await SetExpandedAsync(help, false);
        await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("expanded-strip-one-line-under-small-cap", holds, new JsonObject
        {
            ["sized"] = sized, ["limit"] = limit, ["allowedLines"] = allowed, ["rulerOverflows"] = overflows,
            [FailureKey] = allowed == 1 ? expanded : "The sample does not bind: the cap allows more than one line.",
            ["state"] = DescribeExpansion(state), ["chevronShown"] = shown
        });
    }

    /// <summary>
    ///     Forces samples whose full text needs more lines than the 40% cap allows: the help at 240 x 160 in both
    ///     languages and the Statistics strip at 200 x 160 in English must stay within the cap with the last allowed
    ///     line trimmed and the caption keeping its line, and both strips expanded at 240 x 160 must leave a fifth of
    ///     the viewport uncovered. Every overflowing strip expanded at 320 x 240 is recorded in both languages.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English with both strips collapsed.</returns>
    private async Task CheckExpandedCapAsync()
    {
        var samples = new JsonArray();
        var passed = true;
        foreach (var language in Languages)
        {
            _language.SetLanguage(language);
            var (help, helpSample) = await CappedSampleAsync(Help(), NarrowSide);
            helpSample["language"] = language;
            passed &= help;
            samples.Add(helpSample);
        }

        _language.SetLanguage(Languages[0]);
        var (statistics, statisticsSample) = await CappedSampleAsync(Statistics(), NarrowestWidth);
        var (both, bothSample) = await BothExpandedAsync();
        samples.Add(statisticsSample);
        CheckOverlay("expanded-strips-capped", passed && statistics && both,
            new JsonObject { ["samples"] = samples, ["bothExpanded"] = bothSample });
        foreach (var language in Languages)
        {
            _language.SetLanguage(language);
            Record("expanded-strips-320x240-" + language, await RecordExpandedAsync());
        }

        _language.SetLanguage(Languages[0]);
        await SetStageSizeAsync(LargeSide, LargeSide);
    }

    /// <summary>
    ///     Expands one strip at a width and a 160 DIP viewport, where its text needs more lines than the cap allows.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <param name="width">The viewport's width.</param>
    /// <returns>Whether the sample binds and the strip keeps to the cap, with the record.</returns>
    private async Task<(bool Passed, JsonObject Detail)> CappedSampleAsync(StripParts parts, double width)
    {
        var sized = await SetStageSizeAsync(width, CapHeight);
        await StabilizeAsync(parts);
        var expect = Expect(parts);
        var stage = _preview.Overlay;
        var limit = ExpandedShare * stage.ActualHeight;
        var allowed = AllowedLines(limit, expect.LineHeight);
        var needed = FullLines(parts, expect, stage.ActualWidth);
        var binds = needed > allowed;
        var expanded = await SetExpandedAsync(parts, true);
        var height = parts.Strip.ActualHeight;
        var trimmed = IsTrimmed(parts);
        var captionLine = parts.Trail is null || parts.Lead.ActualHeight >= expect.LineHeight - Tolerance;
        var withinCap = height <= Math.Max(expect.OneLine, limit) + Tolerance;
        await SetExpandedAsync(parts, false);
        return (sized && binds && expanded is null && withinCap && trimmed && captionLine, new JsonObject
        {
            ["strip"] = parts.Name, ["width"] = width, ["sized"] = sized, ["limit"] = limit, ["allowedLines"] = allowed,
            ["neededLines"] = needed, ["height"] = height, ["trimmed"] = trimmed, ["captionKeepsLine"] = captionLine,
            [FailureKey] = binds ? expanded : "The sample does not bind: its text fits the cap."
        });
    }

    /// <summary>
    ///     Expands both strips at 240 x 160 in English: together they must leave a fifth of the viewport uncovered.
    /// </summary>
    /// <returns>Whether they do, with the record.</returns>
    private async Task<(bool Passed, JsonObject Detail)> BothExpandedAsync()
    {
        var statistics = Statistics();
        var help = Help();
        var sized = await SetStageSizeAsync(NarrowSide, CapHeight);
        await StabilizeAsync(statistics);
        await StabilizeAsync(help);
        var statisticsExpanded = await SetExpandedAsync(statistics, true);
        var helpExpanded = await SetExpandedAsync(help, true);
        var viewport = _preview.Overlay.ActualHeight;
        var covered = statistics.Strip.ActualHeight + help.Strip.ActualHeight;
        await SetExpandedAsync(statistics, false);
        await SetExpandedAsync(help, false);
        return (sized && statisticsExpanded is null && helpExpanded is null &&
                covered <= (1 - UncoveredShare) * viewport + Tolerance, new JsonObject
        {
            ["sized"] = sized, ["viewport"] = viewport, ["covered"] = covered,
            ["statisticsFailure"] = statisticsExpanded, ["helpFailure"] = helpExpanded
        });
    }

    /// <summary>Expands every overflowing strip at 320 x 240 in the current language and records its height.</summary>
    /// <returns>The record.</returns>
    private async Task<JsonObject> RecordExpandedAsync()
    {
        var sized = await SetStageSizeAsync(SmallWidth, SmallHeight);
        var strips = new JsonArray();
        foreach (var parts in new[] { Statistics(), Help() })
        {
            await StabilizeAsync(parts);
            var overflows = IsShown(parts.Strip.Chevron);
            var expanded = overflows ? await SetExpandedAsync(parts, true) : null;
            var height = parts.Strip.ActualHeight;
            await SetExpandedAsync(parts, false);
            strips.Add(new JsonObject
            {
                ["strip"] = parts.Name, ["overflows"] = overflows, ["expandedHeight"] = height,
                ["share"] = Finite(Math.Round(height / _preview.Overlay.ActualHeight, 4)), [FailureKey] = expanded
            });
        }

        return new JsonObject { ["sized"] = sized, ["strips"] = strips };
    }

    /// <summary>
    ///     Keeps each strip expanded at a fixed width (Statistics 200, help 240) while the viewport's height goes from
    ///     160 to 420 and back to 160, in English: the cap follows the height every time.
    /// </summary>
    /// <returns>Completion at 420 x 420 with both strips collapsed.</returns>
    private async Task CheckCapFollowsHeightAsync()
    {
        _language.SetLanguage(Languages[0]);
        await CheckStripCapFollowsHeightAsync(Statistics(), NarrowestWidth);
        await CheckStripCapFollowsHeightAsync(Help(), NarrowSide);
        await SetStageSizeAsync(LargeSide, LargeSide);
    }

    /// <summary>Checks one strip's cap at 160, 420 and 160 DIP high.</summary>
    /// <param name="parts">The strip.</param>
    /// <param name="width">The viewport's fixed width.</param>
    /// <returns>Completion with the strip collapsed.</returns>
    private async Task CheckStripCapFollowsHeightAsync(StripParts parts, double width)
    {
        var sized = await SetStageSizeAsync(width, CapHeight);
        await StabilizeAsync(parts);
        var expanded = await SetExpandedAsync(parts, true);
        var samples = new JsonArray();
        var passed = sized && expanded is null;
        foreach (var height in CapHeights)
        {
            var (sample, detail) = await CapSampleAsync(parts, width, height);
            passed &= sample;
            samples.Add(detail);
        }

        await SetExpandedAsync(parts, false);
        CheckOverlay("expanded-cap-follows-height-" + parts.Name, passed,
            new JsonObject { [FailureKey] = expanded, ["samples"] = samples });
    }

    /// <summary>
    ///     Reads an expanded strip at one viewport size: within the cap; at 420 every line the rulers find and nothing
    ///     trimmed; at 160 the lines the cap allows, trimmed.
    /// </summary>
    /// <param name="parts">The expanded strip.</param>
    /// <param name="width">The viewport's width.</param>
    /// <param name="height">The viewport's height.</param>
    /// <returns>Whether the sample holds, with its record.</returns>
    private async Task<(bool Passed, JsonObject Detail)> CapSampleAsync(StripParts parts, double width, double height)
    {
        var sized = await SetStageSizeAsync(width, height);
        var stable = await StabilizeAsync(parts);
        var expect = Expect(parts);
        var stage = _preview.Overlay;
        var limit = ExpandedShare * stage.ActualHeight;
        var full = FullExpandedHeight(parts, expect, stage.ActualWidth);
        var capped = CappedExpandedHeight(parts, expect, stage.ActualWidth, limit);
        var actual = parts.Strip.ActualHeight;
        var trimmed = IsTrimmed(parts);
        var tall = height > CapHeight + Tolerance;
        var shape = tall ? Near(actual, full) && !trimmed : Near(actual, capped) && trimmed;
        var withinCap = actual <= Math.Max(expect.OneLine, limit) + Tolerance;
        return (sized && stable && parts.Strip.IsExpanded && withinCap && shape, new JsonObject
        {
            ["height"] = height, ["sized"] = sized, ["stable"] = stable, ["limit"] = limit, ["stripHeight"] = actual,
            ["fullHeight"] = full, ["cappedHeight"] = capped, ["trimmed"] = trimmed,
            ["binds"] = full > capped + Tolerance
        });
    }

    /// <summary>
    ///     Hosts the preview as AWE's Recovery tab does (a scroll viewer, vertical bar Auto and content stretched, 700
    ///     DIP high), 240 wide with the viewport's minimum height 160 and the help expanded: the stage measures 160
    ///     without a height limit and is arranged taller, and the help shows every line under 40% of the arranged
    ///     height. The host is then made shorter than the preview, so the stage is arranged at 160 again: the help is
    ///     capped at 40% of that, trimmed.
    /// </summary>
    /// <returns>Completion with the host disabled again and the stage at 420 x 420.</returns>
    /// <remarks>
    ///     The stage was last arranged 160 high, so a cap held from that size or from the unbounded measure's 160 DIP
    ///     basis allows two lines, fewer than the rulers' count, and only the correction from the arranged height shows
    ///     them all. Shrinking back needs the correction in the other direction: a rule that corrects only a stage
    ///     arranged taller than its basis would keep the tall cap.
    /// </remarks>
    private async Task CheckCapInScrollViewerAsync()
    {
        _language.SetLanguage(Languages[0]);
        var help = Help();
        var overlay = _preview.Overlay;
        var narrowed = await SetStageSizeAsync(NarrowSide, CapHeight);
        await StabilizeAsync(help);
        var expanded = await SetExpandedAsync(help, true);
        UseRecoveryHost();
        _preview.Height = double.NaN;
        _preview.Width = NarrowSide;
        _preview.View.MinHeight = ViewportMinimum;
        await SettleAsync();
        var stable = await StabilizeAsync(help);
        var expect = Expect(help);
        var width = overlay.ActualWidth;
        var arranged = overlay.ActualHeight;
        var desired = overlay.DesiredSize.Height;
        var full = FullExpandedHeight(help, expect, width);
        var lines = FullLines(help, expect, width);
        var smallCap = AllowedLines(ExpandedShare * ViewportMinimum, expect.LineHeight);
        var discriminates = lines > smallCap;
        var height = help.Strip.ActualHeight;
        var trimmed = IsTrimmed(help);
        _host.Height = ViewportMinimum;
        await SettleAsync();
        var shrunkStable = await StabilizeAsync(help);
        var shrunkArranged = overlay.ActualHeight;
        var shrunkHeight = help.Strip.ActualHeight;
        var shrunkTrimmed = IsTrimmed(help);
        var shrunk = shrunkStable && Near(shrunkArranged, ViewportMinimum) &&
                     shrunkHeight <= ExpandedShare * shrunkArranged + Tolerance && shrunkTrimmed;
        await SetExpandedAsync(help, false);
        UseFixedHost();
        _preview.View.MinHeight = 0;
        var restored = await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("expanded-cap-follows-arranged-height-in-scroll-viewer",
            narrowed && expanded is null && stable && discriminates && Near(desired, ViewportMinimum) &&
            arranged > ViewportMinimum + Tolerance && Near(height, full) && !trimmed &&
            height <= ExpandedShare * arranged + Tolerance && shrunk && restored,
            new JsonObject
            {
                ["narrowed"] = narrowed, [FailureKey] = expanded, ["stable"] = stable, ["stageDesiredHeight"] = desired,
                ["stageArrangedHeight"] = arranged, ["width"] = width, ["helpHeight"] = height,
                ["expectedHeight"] = full,
                ["lines"] = lines, ["linesAt160"] = smallCap, ["discriminates"] = discriminates, ["trimmed"] = trimmed,
                ["shrunkStageArrangedHeight"] = shrunkArranged, ["shrunkHelpHeight"] = shrunkHeight,
                ["shrunkTrimmed"] = shrunkTrimmed, ["shrunk"] = shrunk, ["restored"] = restored
            });
    }

    /// <summary>
    ///     After a 240 DIP stage in English, hosts the preview in a scroll viewer that scrolls horizontally, 640 wide,
    ///     which measures it without a width limit and arranges it at least as wide as the host: the help strip must be
    ///     as wide as the arranged stage and follow the rule for that width, as the rulers say, where at 240 it
    ///     overflows.
    /// </summary>
    /// <returns>Completion with the host disabled again and the stage at 420 x 420.</returns>
    /// <remarks>
    ///     A width basis taken from the last arranged 240 DIPs, or from the viewport's desired width, without the
    ///     correction from the arranged width would keep the help's chevron and trimming at 640 or more.
    /// </remarks>
    private async Task CheckWidthInScrollViewerAsync()
    {
        _language.SetLanguage(Languages[0]);
        var help = Help();
        var strip = help.Strip;
        var overlay = _preview.Overlay;
        var narrowed = await SetStageSizeAsync(NarrowSide, LargeSide);
        await StabilizeAsync(help);
        UseWideHost();
        _preview.Width = double.NaN;
        await SettleAsync();
        var stable = await StabilizeAsync(help);
        var expect = Expect(help);
        var width = overlay.ActualWidth;
        var overflows = expect.Overflows(width);
        var discriminates = width > NarrowSide + Tolerance && expect.Overflows(NarrowSide) && !overflows;
        var shown = IsShown(strip.Chevron);
        var trimmed = IsTrimmed(help);
        var follows = Near(strip.ActualWidth, width) &&
                      Near(strip.TextWidth, overflows ? expect.Trimmed(width) : FreeWidth(width)) &&
                      shown == overflows && trimmed == overflows;
        UseFixedHost();
        var restored = await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("strip-width-follows-arranged-width-in-scroll-viewer",
            narrowed && stable && discriminates && follows && restored,
            new JsonObject
            {
                [FailureKey] = discriminates
                    ? null
                    : "The sample does not discriminate: the help overflows the arranged width, or fits 240.",
                ["stageWidth"] = width, ["stripWidth"] = strip.ActualWidth, ["textWidth"] = strip.TextWidth,
                ["rulerNatural"] = expect.Natural, ["chevron"] = shown, ["trimmed"] = trimmed, ["stable"] = stable,
                ["restored"] = narrowed && restored
            });
    }

    /// <summary>
    ///     Hit-tests in window coordinates at 420 x 420 in English: the centers of the help text's first line and of
    ///     the Statistics caption reach the viewport and no element of either strip, the help chevron's center reaches
    ///     the chevron; at 240 x 240 the Statistics chevron's center reaches that chevron, though the strip precedes
    ///     the view among the stage's children.
    /// </summary>
    /// <returns>Completion at 420 x 420.</returns>
    private async Task CheckHitTestingAsync()
    {
        _language.SetLanguage(Languages[0]);
        var overlay = _preview.Overlay;
        var large = await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(Statistics());
        await StabilizeAsync(Help());
        var lineHeight = Expect(Help()).LineHeight;
        var (helpTextPasses, helpText) = TextHitReachesViewport(overlay.ControlsHelpText, lineHeight);
        var (captionPasses, caption) = TextHitReachesViewport(overlay.StatisticsCaption, lineHeight);
        var (helpChevronTaken, helpChevron) = ChevronTakesHit(overlay.ControlsHelpStrip.Chevron);
        var narrow = await SetStageSizeAsync(NarrowSide, NarrowSide);
        await StabilizeAsync(Statistics());
        var (statisticsChevronTaken, statisticsChevron) = ChevronTakesHit(overlay.StatisticsStrip.Chevron);
        await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("strip-hit-testing-passes-to-viewport",
            large && narrow && helpTextPasses && captionPasses && helpChevronTaken && statisticsChevronTaken,
            new JsonObject
            {
                ["helpText"] = helpText, ["statisticsCaption"] = caption, ["helpChevron"] = helpChevron,
                ["statisticsChevron"] = statisticsChevron, ["sizedLarge"] = large, ["sizedNarrow"] = narrow
            });
    }

    /// <summary>Hit-tests the center of a strip text's first line.</summary>
    /// <param name="text">The strip text.</param>
    /// <param name="lineHeight">The height of one line.</param>
    /// <returns>Whether no strip element is hit and the first hit lies in the view, with the hits.</returns>
    private (bool Passes, JsonObject Detail) TextHitReachesViewport(TextBlock text, double lineHeight)
    {
        var overlay = _preview.Overlay;
        var hits = HitsAt(text, text.ActualWidth / 2, lineHeight / 2);
        var onStrip = hits.Exists(hit =>
            IsWithin(hit, overlay.StatisticsStrip) || IsWithin(hit, overlay.ControlsHelpStrip));
        var passes = !onStrip && hits.Count > 0 && IsWithin(hits[0], _preview.View);
        return (passes, new JsonObject { ["onStrip"] = onStrip, ["hits"] = DescribeHits(hits), ["passes"] = passes });
    }

    /// <summary>Hit-tests the center of a chevron.</summary>
    /// <param name="chevron">The chevron.</param>
    /// <returns>Whether it is shown and the first hit lies in it, with the hits.</returns>
    private (bool Taken, JsonObject Detail) ChevronTakesHit(Button chevron)
    {
        if (!IsShown(chevron))
        {
            return (false, new JsonObject { [FailureKey] = "The chevron is not shown." });
        }

        var hits = HitsAt(chevron, chevron.ActualWidth / 2, chevron.ActualHeight / 2);
        var taken = hits.Count > 0 && IsWithin(hits[0], chevron);
        return (taken, new JsonObject { ["hits"] = DescribeHits(hits), ["taken"] = taken });
    }

    /// <summary>Lists the elements at a point of an element, topmost first, in window coordinates.</summary>
    /// <param name="element">The element the point is relative to.</param>
    /// <param name="x">The point's x within the element.</param>
    /// <param name="y">The point's y within the element.</param>
    /// <returns>The hit-testable elements of the preview at the point, by inverse z-order.</returns>
    private List<UIElement> HitsAt(FrameworkElement element, double x, double y)
    {
        var point = element.TransformToVisual(null).TransformPoint(new Point(x, y));
        return [.. VisualTreeHelper.FindElementsInHostCoordinates(point, _preview)];
    }

    /// <summary>Formats the first hits for the report.</summary>
    /// <param name="hits">The hits, topmost first.</param>
    /// <returns>Each of the first eight hits' type and automation identity.</returns>
    private static JsonArray DescribeHits(List<UIElement> hits)
    {
        var entries = new JsonArray();
        foreach (var hit in hits.Take(8))
        {
            entries.Add(new JsonObject
            {
                ["type"] = hit.GetType().Name, ["id"] = AutomationProperties.GetAutomationId(hit)
            });
        }

        return entries;
    }

    /// <summary>
    ///     Opens and closes the Mode, View, Save image and Overlays popups through their expand/collapse patterns at
    ///     420 x 420 in English, where the help's chevron shows, and the Overlays menu once more with keyboard focus
    ///     on the help's chevron: the viewport, both strips, both chevrons and the host scroll viewer's offset must
    ///     stay where they were while each popup is open and after it closed.
    /// </summary>
    /// <returns>Completion at 420 x 420 in English.</returns>
    /// <remarks>
    ///     Near misses: a strip laid out again when a menu opens, and a flyout that returns keyboard focus to a strip
    ///     control and brings it into view in a scrolling container, which moved S1's controls strip under the camera
    ///     mode's popup.
    /// </remarks>
    private async Task CheckPopupsAsync()
    {
        _language.SetLanguage(Languages[0]);
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(Help());
        var samples = new JsonArray();
        var passed = sized && _preview.XamlRoot is not null;
        if (_preview.XamlRoot is { } root)
        {
            foreach (var (id, focusHelpChevron) in PopupOwners)
            {
                var (kept, sample) = await PopupSampleAsync(root, id, focusHelpChevron);
                passed &= kept;
                samples.Add(sample);
            }
        }

        CheckOverlay("popups-keep-strips-in-place", passed, new JsonObject { ["sized"] = sized, ["popups"] = samples });
    }

    /// <summary>Opens and closes one popup and compares where the overlay lies before, during and after it.</summary>
    /// <param name="root">The window's root.</param>
    /// <param name="id">The popup owner's automation identity.</param>
    /// <param name="focusHelpChevron">Whether the help's chevron holds keyboard focus as the popup opens.</param>
    /// <returns>Whether the popup opened, closed and moved nothing, with the record.</returns>
    private async Task<(bool Kept, JsonObject Detail)> PopupSampleAsync(XamlRoot root, string id,
        bool focusHelpChevron)
    {
        var chevron = _preview.Overlay.ControlsHelpStrip.Chevron;
        var seeded = !focusHelpChevron || (IsShown(chevron) && chevron.Focus(FocusState.Keyboard));
        await SettleAsync();
        var before = ReadPlaces();
        var popups = VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count;
        var owner = FindById<Control>(_preview, id);
        string? failure;
        var opened = false;
        var closed = false;
        OverlayPlaces? open = null;
        if (owner is null || FrameworkElementAutomationPeer.CreatePeerForElement(owner)
                ?.GetPattern(PatternInterface.ExpandCollapse) is not IExpandCollapseProvider expander)
        {
            failure = "The owner or its expand/collapse pattern is missing.";
        }
        else
        {
            failure = Attempt(expander.Expand);
            opened = failure is null &&
                     await WaitUntilAsync(() => VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > popups);
            await SettleAsync();
            open = ReadPlaces();
            failure ??= Attempt(expander.Collapse);
            closed = await WaitUntilAsync(() => VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count <= popups);
        }

        await CloseOpenPopupsAsync(root);
        await SettleAsync();
        var after = ReadPlaces();
        var kept = seeded && failure is null && opened && closed && open is not null && SamePlaces(before, open) &&
                   SamePlaces(before, after);
        return (kept, new JsonObject
        {
            ["id"] = id, ["focusedHelpChevron"] = focusHelpChevron, ["seeded"] = seeded, [FailureKey] = failure,
            ["opened"] = opened, ["closed"] = closed, ["before"] = DescribePlaces(before),
            ["open"] = open is null ? null : DescribePlaces(open), ["after"] = DescribePlaces(after), ["kept"] = kept
        });
    }

    /// <summary>Reads where the overlay lies in the window.</summary>
    /// <returns>The host's offset and the window bounds of the viewport, both strips and both chevrons.</returns>
    private OverlayPlaces ReadPlaces()
    {
        var overlay = _preview.Overlay;
        FrameworkElement[] elements =
        [
            _preview.View, overlay.StatisticsStrip, overlay.ControlsHelpStrip, overlay.StatisticsStrip.Chevron,
            overlay.ControlsHelpStrip.Chevron
        ];
        return new OverlayPlaces(_host.VerticalOffset, Array.ConvertAll(elements, WindowBounds));
    }

    /// <summary>Gets an element's bounds in the window's coordinates.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The bounds, or an empty rectangle at the origin while the element is not shown.</returns>
    private static Rect WindowBounds(FrameworkElement element)
    {
        return IsShown(element)
            ? element.TransformToVisual(null)
                .TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight))
            : default;
    }

    /// <summary>Tests whether the overlay lies at the same places twice, within half a DIP.</summary>
    /// <param name="first">The first reading.</param>
    /// <param name="second">The second reading.</param>
    /// <returns>True when the offsets and every bound agree.</returns>
    private static bool SamePlaces(OverlayPlaces first, OverlayPlaces second)
    {
        return Near(first.Offset, second.Offset) && first.Bounds.Length == second.Bounds.Length &&
               first.Bounds.Zip(second.Bounds).All(static pair => Near(pair.First.X, pair.Second.X) &&
                   Near(pair.First.Y, pair.Second.Y) && Near(pair.First.Width, pair.Second.Width) &&
                   Near(pair.First.Height, pair.Second.Height));
    }

    /// <summary>Formats where the overlay lies for the report.</summary>
    /// <param name="places">The reading.</param>
    /// <returns>The offset and each bound as left, top, width and height.</returns>
    private static JsonObject DescribePlaces(OverlayPlaces places)
    {
        var bounds = new JsonArray();
        foreach (var rect in places.Bounds)
        {
            bounds.Add(new JsonArray(rect.X, rect.Y, rect.Width, rect.Height));
        }

        return new JsonObject { ["offset"] = places.Offset, ["bounds"] = bounds };
    }

    /// <summary>
    ///     At 240 x 240 in English: focuses each strip's chevron and widens the viewport to that strip's rulers'
    ///     W* + 8, where the chevron goes: the chevron must hand focus to the viewport while it is still shown (the
    ///     strip's own hand-off), not leave it to WinUI once collapsed; then focuses the help chevron and hides the
    ///     help through its menu item, which must leave focus on the viewport too (the stage's hand-off).
    /// </summary>
    /// <returns>Completion at 420 x 420 with both strips shown.</returns>
    /// <remarks>
    ///     The viewport follows the Statistics chevron in tab order, so WinUI's own recovery could land there too;
    ///     the chevron's visibility at the moment it loses focus tells the two apart. After the help chevron come the
    ///     rows below, so there a recovery would not reach the viewport at all.
    /// </remarks>
    private async Task CheckChevronFocusAsync()
    {
        _language.SetLanguage(Languages[0]);
        var help = Help();
        var (statisticsHandedOver, statisticsSample) = await HandOffSampleAsync(Statistics());
        var (helpHandedOver, helpSample) = await HandOffSampleAsync(help);
        var sized = await SetStageSizeAsync(NarrowSide, NarrowSide);
        await StabilizeAsync(help);
        var helpShown = IsShown(help.Strip.Chevron);
        var helpFocused = helpShown && help.Strip.Chevron.Focus(FocusState.Programmatic);
        var path = ToggleItem(_preview.Overlay.ControlsHelpItem);
        await SettleAsync();
        var hidden = help.Strip.Visibility == Visibility.Collapsed;
        var afterHiding = FocusOnViewport();
        _preview.ShowControlsHelp = true;
        await SetStageSizeAsync(LargeSide, LargeSide);
        CheckOverlay("chevron-focus-moves-to-viewport",
            statisticsHandedOver && helpHandedOver && sized && helpFocused && hidden && afterHiding,
            new JsonObject
            {
                ["statistics"] = statisticsSample, ["help"] = helpSample, ["sized"] = sized,
                ["helpChevronShown"] = helpShown, ["helpChevronFocused"] = helpFocused, ["hidePath"] = path,
                ["helpHidden"] = hidden, ["viewportFocusedAfterHiding"] = afterHiding
            });
    }

    /// <summary>
    ///     Focuses one strip's chevron at 240 x 240 and widens the viewport past the strip's threshold, recording the
    ///     chevron's visibility and the new focus when the chevron loses focus.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <returns>
    ///     Whether the chevron handed focus to the viewport while still shown and then collapsed, with the record.
    /// </returns>
    private async Task<(bool HandedOver, JsonObject Detail)> HandOffSampleAsync(StripParts parts)
    {
        var chevron = parts.Strip.Chevron;
        var sized = await SetStageSizeAsync(NarrowSide, NarrowSide);
        await StabilizeAsync(parts);
        var shown = IsShown(chevron);
        Visibility? visibilityAtLoss = null;
        DependencyObject? focusAfterLoss = null;
        TypedEventHandler<UIElement, LosingFocusEventArgs> losing = (sender, args) =>
        {
            visibilityAtLoss ??= sender.Visibility;
            focusAfterLoss ??= args.NewFocusedElement;
        };
        chevron.LosingFocus += losing;
        try
        {
            var focused = shown && chevron.Focus(FocusState.Programmatic);
            var wide = Expect(parts).Threshold + ThresholdBeyond;
            var widened = await SetStageSizeAsync(wide, NarrowSide);
            var collapsed = await WaitUntilAsync(() => chevron.Visibility == Visibility.Collapsed);
            await SettleAsync();
            var onViewport = FocusOnViewport();
            var whileShown = visibilityAtLoss == Visibility.Visible && focusAfterLoss is not null &&
                             IsWithin(focusAfterLoss, _preview.View);
            return (sized && focused && widened && collapsed && onViewport && whileShown, new JsonObject
            {
                ["sized"] = sized, ["chevronShown"] = shown, ["chevronFocused"] = focused, ["widenedTo"] = wide,
                ["widened"] = widened, ["chevronCollapsed"] = collapsed, ["viewportFocused"] = onViewport,
                ["visibilityWhenFocusLeft"] = visibilityAtLoss?.ToString(),
                ["focusLeftToViewport"] = focusAfterLoss is not null && IsWithin(focusAfterLoss, _preview.View),
                ["handedOverWhileShown"] = whileShown
            });
        }
        finally
        {
            chevron.LosingFocus -= losing;
        }
    }

    /// <summary>Gets whether keyboard focus rests on the mounted viewport.</summary>
    /// <returns>True when the focused element lies within the mounted viewport.</returns>
    private bool FocusOnViewport()
    {
        return _preview.XamlRoot is { } root && _preview.View.Content is NativeViewport viewport &&
               FocusManager.GetFocusedElement(root) is DependencyObject focused && IsWithin(focused, viewport);
    }

    /// <summary>
    ///     Walks keyboard focus from the first shown command with in-process focus calls, forward and back, and forward
    ///     again with both strips hidden: the commands in row order ending with the Overlays button, the Statistics
    ///     chevron where shown, the viewport, the help chevron where shown, the rows below, then the end.
    /// </summary>
    /// <param name="state">
    ///     The state: typical at 240 x 240 (both chevrons shown), selected or animated at 420 x 420.
    /// </param>
    /// <returns>Completion at 420 x 420 with both strips shown.</returns>
    private async Task CheckTabOrderAsync(string state)
    {
        var name = "overlay-tab-order-" + state;
        _language.SetLanguage(Languages[0]);
        var side = state == Typical ? NarrowSide : LargeSide;
        var sized = await SetStageSizeAsync(side, side);
        await StabilizeAsync(Statistics());
        await StabilizeAsync(Help());
        if (_preview.XamlRoot is not { } root || FirstCommand() is not { } start)
        {
            CheckOverlay(name, false, new JsonObject { [FailureKey] = "The preview has no root or no shown command." });
            return;
        }

        var expected = ExpectedFocus(state);
        var forward = await WalkFocusAsync(root, start, FocusNavigationDirection.Next);
        var stops = forward.ConvertAll(Classify).ToArray();
        var forwardPassed = forward[0] is not null && ForwardOrderHolds(stops, expected) && CommandsInRowOrder(forward);
        var (backwardPassed, backward) = await WalkBackAsync(root, forward);
        _preview.ShowStatistics = false;
        _preview.ShowControlsHelp = false;
        await SettleAsync();
        var hidden = await WalkFocusAsync(root, start, FocusNavigationDirection.Next);
        var hiddenStops = hidden.ConvertAll(Classify).ToArray();
        var stripsHidden = expected with { StatisticsChevron = false, HelpChevron = false };
        var hiddenPassed = hidden[0] is not null && ForwardOrderHolds(hiddenStops, stripsHidden);
        _preview.ShowStatistics = true;
        _preview.ShowControlsHelp = true;
        await SetStageSizeAsync(LargeSide, LargeSide);
        var chevronsShown = state != Typical || (expected.StatisticsChevron && expected.HelpChevron);
        CheckOverlay(name, sized && chevronsShown && forwardPassed && backwardPassed && hiddenPassed,
            new JsonObject
            {
                ["sized"] = sized, ["statisticsChevron"] = expected.StatisticsChevron,
                ["helpChevron"] = expected.HelpChevron, ["forward"] = DescribeStops(stops),
                ["forwardPassed"] = forwardPassed, ["backward"] = backward, ["backwardPassed"] = backwardPassed,
                ["stripsHidden"] = DescribeStops(hiddenStops), ["stripsHiddenPassed"] = hiddenPassed
            });
    }

    /// <summary>Gets the first shown command: the view mode, else the scene selector, else the camera mode.</summary>
    /// <returns>The command, or null when none is shown.</returns>
    private Control? FirstCommand()
    {
        Control?[] candidates =
        [
            _preview.ViewMode, _preview.SceneSelector, FindById<Control>(_preview.CameraControls, "SceneCamera.Mode")
        ];
        return Array.Find(candidates, static candidate => candidate is not null && IsShown(candidate));
    }

    /// <summary>Gets the stops a forward walk must reach in a state.</summary>
    /// <param name="state">The state.</param>
    /// <returns>Which chevrons are shown and which rows follow the viewport.</returns>
    private FocusExpectation ExpectedFocus(string state)
    {
        var overlay = _preview.Overlay;
        return new FocusExpectation(IsShown(overlay.StatisticsStrip.Chevron),
            IsShown(overlay.ControlsHelpStrip.Chevron), state == Animated, state == Selected);
    }

    /// <summary>Checks a forward walk against the expected order.</summary>
    /// <param name="stops">The classified stops, the start first.</param>
    /// <param name="expected">The stops expected after the commands.</param>
    /// <returns>
    ///     Whether the walk starts on a command, runs through the commands to the Overlays button, then reaches the
    ///     expected chevrons, the viewport and rows in order and then ends, never stopping on strip text or, unless a
    ///     part is selected, on the details button.
    /// </returns>
    private static bool ForwardOrderHolds(FocusEntry[] stops, FocusExpectation expected)
    {
        var index = 1;
        while (index < stops.Length && stops[index].Kind == FocusStop.Command)
        {
            index++;
        }

        var passed = stops.Length > 1 && stops[0].Kind == FocusStop.Command &&
                     stops[index - 1].Id == Prefix + ".Overlays";
        if (expected.StatisticsChevron)
        {
            passed &= StopIs(stops, index, FocusStop.Chevron, Prefix + ".Statistics.Expand");
            index++;
        }

        passed &= StopIs(stops, index, FocusStop.Viewport, null);
        index++;
        if (expected.HelpChevron)
        {
            passed &= StopIs(stops, index, FocusStop.Chevron, Prefix + ".ControlsHelp.Expand");
            index++;
        }

        if (expected.Animation)
        {
            var first = index;
            while (index < stops.Length && stops[index].Id.StartsWith(AnimationIdPrefix, StringComparison.Ordinal))
            {
                index++;
            }

            passed &= index > first;
        }

        if (expected.Details)
        {
            passed &= StopIs(stops, index, FocusStop.Row, DetailsId);
            index++;
        }

        passed &= index >= stops.Length || stops[index].Kind is FocusStop.Outside or FocusStop.None;
        return passed && Array.TrueForAll(stops, static stop => stop.Kind != FocusStop.StripText) &&
               (expected.Details || Array.TrueForAll(stops, static stop => stop.Id != DetailsId));
    }

    /// <summary>Tests one stop's kind and, when given, its automation identity.</summary>
    /// <param name="stops">The stops.</param>
    /// <param name="index">The stop's index.</param>
    /// <param name="kind">The expected kind.</param>
    /// <param name="id">The expected identity, or null for any.</param>
    /// <returns>Whether the stop exists and matches.</returns>
    private static bool StopIs(FocusEntry[] stops, int index, FocusStop kind, string? id)
    {
        return index < stops.Length && stops[index].Kind == kind && (id is null || stops[index].Id == id);
    }

    /// <summary>Checks that the walk's command stops follow the command row's order.</summary>
    /// <param name="elements">The walk's stops.</param>
    /// <returns>Whether each command stop's row child comes at or after the previous one's.</returns>
    private bool CommandsInRowOrder(List<DependencyObject?> elements)
    {
        if (CommandRow() is not { } commands)
        {
            return false;
        }

        var last = -1;
        foreach (var element in elements)
        {
            var index = element is null ? -1 : ChildIndexWithin(commands, element);
            if (index >= 0 && index < last)
            {
                return false;
            }

            last = Math.Max(last, index);
        }

        return true;
    }

    /// <summary>Finds the child of a panel that holds an element.</summary>
    /// <param name="panel">The panel.</param>
    /// <param name="element">The element.</param>
    /// <returns>The child's index, or -1 when the element is not in the panel.</returns>
    private static int ChildIndexWithin(Panel panel, DependencyObject element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement child && ReferenceEquals(VisualTreeHelper.GetParent(current), panel))
            {
                return panel.Children.IndexOf(child);
            }
        }

        return -1;
    }

    /// <summary>Walks focus back from the forward walk's last stop inside the preview.</summary>
    /// <param name="root">The window's root.</param>
    /// <param name="forward">The forward walk.</param>
    /// <returns>Whether the backward walk is the forward walk reversed, with its stops.</returns>
    private async Task<(bool Passed, JsonArray Stops)> WalkBackAsync(XamlRoot root, List<DependencyObject?> forward)
    {
        var inside = forward.FindIndex(stop => stop is null || !IsWithin(stop, _preview));
        if (inside < 0)
        {
            inside = forward.Count;
        }

        if (inside < 2 || (forward[inside - 1] as Control ?? _preview.View.Content as Control) is not { } start)
        {
            return (false, []);
        }

        var backward = await WalkFocusAsync(root, start, FocusNavigationDirection.Previous);
        var expected = forward.Take(inside - 1).Select(StopIdentity).Reverse().ToArray();
        var passed = backward.Count > expected.Length &&
                     backward.Skip(1).Take(expected.Length).Select(StopIdentity).SequenceEqual(expected);
        return (passed, DescribeStops(backward.ConvertAll(Classify).ToArray()));
    }

    /// <summary>
    ///     Follows the fixture's authored camera through the View menu's Authored camera submenu (expand, expand,
    ///     toggle) and back to the free camera: the help is the authored-camera prompt while it is followed, and the
    ///     prompt again after; the inspection row stays empty.
    /// </summary>
    /// <returns>Completion with the free camera.</returns>
    private async Task CheckAuthoredCameraHelpAsync()
    {
        _language.SetLanguage(Languages[0]);
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        var strings = Strings();
        var authoredPrompt = strings.GetString("SceneInspection.AuthoredCameraPrompt");
        var prompt = strings.GetString("SceneInspection.Prompt");
        var (toAuthored, authoredSteps) =
            await InvokeMenuRowAsync("SceneCamera.Views", "SceneCamera.Authored", "SceneCamera.Authored.Node.2");
        var following = toAuthored && await WaitUntilAsync(() => _preview.View.Snapshot.AuthoredCameraNodeIndex == 2);
        var helpFollowed = following &&
                           await WaitUntilAsync(() => _preview.Overlay.ControlsHelpText.Text == authoredPrompt);
        var (authoredHelp, authored) = ReadHelp(authoredPrompt);
        var rowEmpty = _preview.InspectionText.Text.Length == 0;
        var (toFree, freeSteps) =
            await InvokeMenuRowAsync("SceneCamera.Views", "SceneCamera.Authored", "SceneCamera.Free");
        var free = toFree && await WaitUntilAsync(() => !_preview.View.Snapshot.AuthoredCameraNodeIndex.HasValue);
        var helpBack = free && await WaitUntilAsync(() => _preview.Overlay.ControlsHelpText.Text == prompt);
        var (freeHelp, back) = ReadHelp(prompt);
        CheckOverlay("help-follows-authored-camera",
            sized && helpFollowed && authoredHelp && rowEmpty && helpBack && freeHelp,
            new JsonObject
            {
                ["sized"] = sized, ["toAuthored"] = authoredSteps, ["following"] = following, ["authored"] = authored,
                ["rowEmpty"] = rowEmpty, ["toFree"] = freeSteps, ["free"] = free, ["back"] = back
            });
    }

    /// <summary>
    ///     With the controls help hidden, follows the fixture's authored camera through the View menu and back: while
    ///     it is followed the inspection row shows the authored-camera prompt, its details button stays reserved and
    ///     the viewport keeps its size; with the free camera the row is empty again.
    /// </summary>
    /// <returns>Completion with the free camera and the help shown again.</returns>
    /// <remarks>
    ///     Near miss: a row that never shows the prompt while the help is hidden (drags would do nothing with no
    ///     reason on screen); the help-shown check above fails the opposite one, a row that always shows it.
    /// </remarks>
    private async Task CheckAuthoredCameraRowAsync()
    {
        _language.SetLanguage(Languages[0]);
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        var view = _preview.View;
        var idle = new Size(view.ActualWidth, view.ActualHeight);
        var authoredPrompt = Strings().GetString("SceneInspection.AuthoredCameraPrompt");
        _preview.ShowControlsHelp = false;
        await SettleAsync();
        var (toAuthored, authoredSteps) =
            await InvokeMenuRowAsync("SceneCamera.Views", "SceneCamera.Authored", "SceneCamera.Authored.Node.2");
        var following = toAuthored && await WaitUntilAsync(() => view.Snapshot.AuthoredCameraNodeIndex == 2);
        var rowShown = following && await WaitUntilAsync(() => _preview.InspectionText.Text == authoredPrompt);
        await SettleAsync();
        var details = DetailsButton();
        var reserved = details is not null && IsReserved(details);
        var kept = Near(view.ActualWidth, idle.Width) && Near(view.ActualHeight, idle.Height);
        var rowText = _preview.InspectionText.Text;
        var (toFree, freeSteps) =
            await InvokeMenuRowAsync("SceneCamera.Views", "SceneCamera.Authored", "SceneCamera.Free");
        var free = toFree && await WaitUntilAsync(() => !view.Snapshot.AuthoredCameraNodeIndex.HasValue);
        var rowEmpty = free && await WaitUntilAsync(() => _preview.InspectionText.Text.Length == 0);
        _preview.ShowControlsHelp = true;
        await SettleAsync();
        CheckOverlay("help-follows-authored-camera-help-hidden",
            sized && rowShown && reserved && kept && rowEmpty,
            new JsonObject
            {
                ["sized"] = sized, ["toAuthored"] = authoredSteps, ["following"] = following, ["rowText"] = rowText,
                ["expectedRowText"] = authoredPrompt, ["details"] = DescribeDetails(details), ["viewKept"] = kept,
                ["toFree"] = freeSteps, ["free"] = free, ["rowEmpty"] = rowEmpty
            });
    }

    /// <summary>
    ///     Opens a drop-down button's menu through its ExpandCollapse pattern, expands one submenu the same way and
    ///     toggles one row through its Toggle pattern, which acts on the row as a click does; then closes the menus.
    /// </summary>
    /// <param name="buttonId">The drop-down button's automation identity.</param>
    /// <param name="submenuId">The submenu's automation identity.</param>
    /// <param name="rowId">The row's automation identity.</param>
    /// <returns>Whether every step succeeded, with each step's record.</returns>
    private async Task<(bool Done, JsonArray Steps)> InvokeMenuRowAsync(string buttonId, string submenuId, string rowId)
    {
        var steps = new JsonArray();
        if (_preview.XamlRoot is not { } root ||
            FindById<Button>(_preview, buttonId) is not { Flyout: MenuFlyout menu } button)
        {
            steps.Add(Step("menu", "The button or its menu is missing."));
            return (false, steps);
        }

        try
        {
            var refused = Expand(button);
            var opened = refused is null && await WaitUntilAsync(() => menu.IsOpen);
            steps.Add(Step("open " + buttonId, opened ? null : refused ?? "The menu did not open."));
            return (opened && await ToggleSubmenuRowAsync(menu, submenuId, rowId, steps), steps);
        }
        finally
        {
            await CloseOpenPopupsAsync(root);
        }
    }

    /// <summary>Expands a submenu of an open menu and toggles one of its rows.</summary>
    /// <param name="menu">The open menu.</param>
    /// <param name="submenuId">The submenu's automation identity.</param>
    /// <param name="rowId">The row's automation identity.</param>
    /// <param name="steps">Receives each step's record.</param>
    /// <returns>Whether the submenu opened and the row was toggled.</returns>
    private static async Task<bool> ToggleSubmenuRowAsync(MenuFlyout menu, string submenuId, string rowId,
        JsonArray steps)
    {
        var submenu = menu.Items.OfType<MenuFlyoutSubItem>()
            .FirstOrDefault(item => AutomationProperties.GetAutomationId(item) == submenuId);
        if (submenu is null || FrameworkElementAutomationPeer.CreatePeerForElement(submenu)
                ?.GetPattern(PatternInterface.ExpandCollapse) is not IExpandCollapseProvider expander)
        {
            steps.Add(Step("open " + submenuId, "The submenu or its expand/collapse pattern is missing."));
            return false;
        }

        var refused = Attempt(expander.Expand);
        var opened = refused is null &&
                     await WaitUntilAsync(() => expander.ExpandCollapseState == ExpandCollapseState.Expanded);
        steps.Add(Step("open " + submenuId, opened ? null : refused ?? "The submenu did not open."));
        if (!opened)
        {
            return false;
        }

        var row = submenu.Items.OfType<ToggleMenuFlyoutItem>()
            .FirstOrDefault(item => AutomationProperties.GetAutomationId(item) == rowId);
        if (row is null || FrameworkElementAutomationPeer.CreatePeerForElement(row)
                ?.GetPattern(PatternInterface.Toggle) is not IToggleProvider toggle)
        {
            steps.Add(Step("toggle " + rowId, "The row or its toggle pattern is missing."));
            return false;
        }

        var toggled = Attempt(toggle.Toggle);
        steps.Add(Step("toggle " + rowId, toggled));
        return toggled is null;
    }

    /// <summary>Formats one menu step for the report.</summary>
    /// <param name="name">The step.</param>
    /// <param name="failure">Why it failed, or null when it succeeded.</param>
    /// <returns>The record.</returns>
    private static JsonObject Step(string name, string? failure)
    {
        return new JsonObject { ["step"] = name, ["passed"] = failure is null, [FailureKey] = failure };
    }

    /// <summary>
    ///     Expands the help at 420 x 420, switches to the derived map and checks that neither strip nor the Overlays
    ///     button shows and that nothing of the stage but the map covers its toolbar, coordinates or legend; back in
    ///     the 3D view the strips return with their expansion as before.
    /// </summary>
    /// <returns>Completion after the scene presents again, with the help collapsed.</returns>
    private async Task CheckMapModeAsync()
    {
        _language.SetLanguage(Languages[0]);
        var overlay = _preview.Overlay;
        var help = Help();
        var sized = await SetStageSizeAsync(LargeSide, LargeSide);
        await StabilizeAsync(help);
        var expanded = await SetExpandedAsync(help, true);
        var statisticsExpanded = overlay.StatisticsStrip.IsExpanded;
        _preview.ViewMode.SelectedIndex = 1;
        var entered = await WaitUntilAsync(() => _preview.Map.Visibility == Visibility.Visible &&
                                                 _preview.View.Visibility == Visibility.Collapsed);
        await SettleAsync();
        var (inMap, map) = ReadMapMode();
        _preview.ViewMode.SelectedIndex = 0;
        var returned = await WaitUntilAsync(() => _preview.View.Visibility == Visibility.Visible &&
                                                  _preview.Map.Visibility == Visibility.Collapsed) &&
                       await WaitUntilAsync(() =>
                           _preview.View.Snapshot is { State: NativeSceneViewState.Presented, CanCapture: true });
        await SettleAsync();
        var restored = overlay.StatisticsStrip.Visibility == Visibility.Visible &&
                       overlay.ControlsHelpStrip.Visibility == Visibility.Visible &&
                       overlay.OptionsButton.Visibility == Visibility.Visible && help.Strip.IsExpanded &&
                       overlay.StatisticsStrip.IsExpanded == statisticsExpanded;
        await SetExpandedAsync(help, false);
        CheckOverlay("map-mode-keeps-map-chrome-uncovered",
            sized && expanded is null && entered && inMap && returned && restored,
            new JsonObject
            {
                ["sized"] = sized, [FailureKey] = expanded, ["entered"] = entered, ["map"] = map,
                ["returned"] = returned, ["restored"] = restored
            });
    }

    /// <summary>Reads map mode: the strips and the Overlays button hidden and the map's chrome uncovered.</summary>
    /// <returns>Whether it holds, with the record.</returns>
    private (bool Holds, JsonObject Detail) ReadMapMode()
    {
        var overlay = _preview.Overlay;
        var stripsHidden = overlay.StatisticsStrip.Visibility == Visibility.Collapsed &&
                           overlay.ControlsHelpStrip.Visibility == Visibility.Collapsed;
        var buttonHidden = overlay.OptionsButton.Visibility == Visibility.Collapsed;
        var toolbar = MapToolbarIds.Select(id => FindById<FrameworkElement>(_preview.Map, id))
            .OfType<FrameworkElement>().Where(IsShown).Select(BoundsInPreview).ToArray();
        var lower = new[]
            {
                FindById<FrameworkElement>(_preview.Map, "Map.Coordinates"),
                FindById<FrameworkElement>(_preview.Map, "Map.Legend")
            }.OfType<FrameworkElement>().Where(IsShown).Select(BoundsInPreview).ToArray();
        var covers = overlay.Children.OfType<FrameworkElement>()
            .Where(child => !ReferenceEquals(child, _preview.Map) && IsShown(child)).Select(BoundsInPreview).ToArray();
        Rect[] chrome = [.. toolbar, .. lower];
        var clear = toolbar.Length > 0 &&
                    !Array.Exists(chrome, area => Array.Exists(covers, cover => Intersects(area, cover)));
        return (stripsHidden && buttonHidden && clear, new JsonObject
        {
            ["stripsHidden"] = stripsHidden, ["overlaysButtonHidden"] = buttonHidden,
            ["toolbarElements"] = toolbar.Length, ["lowerElements"] = lower.Length,
            ["coveringElements"] = covers.Length,
            ["chromeClear"] = clear, ["mapHeight"] = _preview.Map.ActualHeight
        });
    }

    /// <summary>
    ///     Selects the first part at 420 x 420 and at 320 x 240, checking that the viewport, the inspection row's
    ///     height and the help stay as they were idle; then, with the part selected again, records the selected state's
    ///     controls, strip heights, unbounded measure and tab order, and clears the selection through the details
    ///     flyout. A selection the view refuses or the row does not show fails the selection check with its reason
    ///     and the samples taken; only then are the checks that need the selected state skipped, with that reason.
    /// </summary>
    /// <returns>Completion with nothing selected.</returns>
    private async Task CheckSelectedStateAsync()
    {
        _language.SetLanguage(Languages[0]);
        var samples = new JsonArray();
        var passed = true;
        string? refused = null;
        foreach (var (width, height) in Sizes)
        {
            var (reason, samplePassed, sample) = await SelectionSampleAsync(width, height);
            passed &= samplePassed;
            samples.Add(sample);
            if (reason is not null)
            {
                refused = reason;
                break;
            }
        }

        await SetStageSizeAsync(LargeSide, LargeSide);
        var unreached = refused ?? await SelectFirstPartAsync();
        CheckOverlay("selection-keeps-viewport-and-help", passed && unreached is null,
            new JsonObject { [FailureKey] = unreached, ["samples"] = samples });
        if (unreached is not null)
        {
            SkipSelectedChecks(unreached);
            return;
        }

        await CheckControlsOutsideAsync(Selected);
        await CheckStripsOneLineAsync(Selected);
        await CheckUnboundedMeasureAsync(Selected);
        await CheckTabOrderAsync(Selected);
        await CheckDetailsClearAsync();
        if (_preview.InspectionText.Text.Length > 0)
        {
            _preview.View.ClearInspection();
        }

        await WaitUntilAsync(() => _preview.InspectionText.Text.Length == 0);
        await SettleAsync();
    }

    /// <summary>
    ///     Records every check that needs the selected state as skipped, after the selection check failed for the
    ///     same reason.
    /// </summary>
    /// <param name="reason">Why the selected state was not reached.</param>
    private void SkipSelectedChecks(string reason)
    {
        Skip("controls-outside-viewport-" + Selected, reason);
        foreach (var language in Languages)
        {
            Skip("strips-one-line-420x420-" + Selected + "-" + language, reason);
            Skip("strips-one-line-320x240-" + Selected + "-" + language, reason);
        }

        Skip("unbounded-measure-ignores-strips-" + Selected, reason);
        Skip("overlay-tab-order-" + Selected, reason);
        Skip("details-clear-keeps-focus-in-preview", reason);
    }

    /// <summary>
    ///     With a part selected at 420 x 420, focuses the details button, opens its flyout through the button's Invoke
    ///     pattern and clears the selection with the flyout's Clear command: the button stays presented while the
    ///     flyout is open; once the flyout is closed the button is reserved again and keyboard focus rests on the
    ///     viewport, inside the preview.
    /// </summary>
    /// <returns>Completion with the flyout closed.</returns>
    /// <remarks>
    ///     Near miss: a button reserved while its flyout is open, which leaves the closing flyout no enabled element
    ///     to give focus back to, so focus leaves the preview.
    /// </remarks>
    private async Task CheckDetailsClearAsync()
    {
        if (DetailsButton() is not { } details || _preview.XamlRoot is not { } root)
        {
            CheckOverlay("details-clear-keeps-focus-in-preview", false,
                new JsonObject { [FailureKey] = "The details button or the window's root is missing." });
            return;
        }

        var focused = details.Focus(FocusState.Programmatic);
        var invoked = Invoke(details);
        var opened = invoked is null &&
                     await WaitUntilAsync(() => OpenPopupElement<Button>(root, "SceneInspection.Clear") is not null);
        var clear = OpenPopupElement<Button>(root, "SceneInspection.Clear");
        var clearFailure = clear is null ? "The flyout's Clear command is missing." : Invoke(clear);
        var cleared = clearFailure is null && await WaitUntilAsync(() => _preview.InspectionText.Text.Length == 0);
        await SettleAsync();
        var openAfterClear = VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0;
        var presentedWhileOpen = IsPresented(details);
        await CloseOpenPopupsAsync(root);
        var reserved = await WaitUntilAsync(() => IsReserved(details));
        await SettleAsync();
        var onViewport = FocusOnViewport();
        var focusAfter = FocusManager.GetFocusedElement(root) as DependencyObject;
        CheckOverlay("details-clear-keeps-focus-in-preview",
            focused && opened && cleared && openAfterClear && presentedWhileOpen && reserved && onViewport,
            new JsonObject
            {
                ["focused"] = focused, ["openFailure"] = invoked, ["opened"] = opened, ["clearFailure"] = clearFailure,
                ["cleared"] = cleared, ["flyoutOpenAfterClear"] = openAfterClear,
                ["presentedWhileOpen"] = presentedWhileOpen, ["reservedAfterClose"] = reserved,
                ["details"] = DescribeDetails(details), ["viewportFocused"] = onViewport,
                ["focusAfterClose"] = focusAfter is null
                    ? null
                    : focusAfter.GetType().Name + " " + AutomationProperties.GetAutomationId(focusAfter)
            });
    }

    /// <summary>Finds an element by automation identity inside the window's open popups.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="root">The window's root.</param>
    /// <param name="automationId">The identity.</param>
    /// <returns>The first match, or null.</returns>
    private static T? OpenPopupElement<T>(XamlRoot root, string automationId) where T : DependencyObject
    {
        return VisualTreeHelper.GetOpenPopupsForXamlRoot(root)
            .Select(popup => popup.Child is { } child ? FindById<T>(child, automationId) : null)
            .FirstOrDefault(static match => match is not null);
    }

    /// <summary>
    ///     Selects the first part at one size and clears it again: the row shows the part's name and presents its
    ///     details button, the help and both help texts stay the prompt, the view and the row keep their idle sizes,
    ///     and after the clear the row is empty with its button reserved.
    /// </summary>
    /// <param name="width">The viewport's width.</param>
    /// <param name="height">The viewport's height.</param>
    /// <returns>
    ///     Whether the sample holds and its record, with null, or the reason the view refused the selection or the
    ///     row did not show it (the sample then fails).
    /// </returns>
    private async Task<(string? Refused, bool Passed, JsonObject Detail)> SelectionSampleAsync(double width,
        double height)
    {
        var sized = await SetStageSizeAsync(width, height);
        var view = _preview.View;
        var row = _preview.InspectionControls;
        var idle = new Size(view.ActualWidth, view.ActualHeight);
        var idleRow = row.ActualHeight;
        var prompt = Strings().GetString("SceneInspection.Prompt");
        if (await SelectFirstPartAsync() is { } refused)
        {
            return (refused, false, new JsonObject
            {
                ["width"] = width, ["height"] = height, ["sized"] = sized, [FailureKey] = refused,
                ["rowText"] = _preview.InspectionText.Text, ["details"] = DescribeDetails(DetailsButton())
            });
        }

        await SettleAsync();
        var details = DetailsButton();
        var text = _preview.InspectionText.Text;
        var (helpKept, help) = ReadHelp(prompt);
        var presented = details is not null && IsPresented(details);
        var kept = Near(view.ActualWidth, idle.Width) && Near(view.ActualHeight, idle.Height) &&
                   Near(row.ActualHeight, idleRow);
        var selected = new JsonObject
        {
            ["text"] = text, ["details"] = DescribeDetails(details), ["help"] = help, ["viewWidth"] = view.ActualWidth,
            ["viewHeight"] = view.ActualHeight, ["rowHeight"] = row.ActualHeight
        };
        view.ClearInspection();
        var cleared = await WaitUntilAsync(() => _preview.InspectionText.Text.Length == 0);
        await SettleAsync();
        var reserved = details is not null && IsReserved(details);
        return (null, sized && text == SelectedPartName && presented && helpKept && kept && cleared && reserved,
            new JsonObject
            {
                ["width"] = width, ["height"] = height, ["sized"] = sized, ["idleViewWidth"] = idle.Width,
                ["idleViewHeight"] = idle.Height, ["idleRowHeight"] = idleRow, ["selected"] = selected,
                ["cleared"] = cleared, ["reservedAgain"] = reserved
            });
    }

    /// <summary>
    ///     Shows a failed scene choice and records the controls outside the viewport and the strips' heights.
    /// </summary>
    /// <returns>Completion with the failure message shown and the scene unchanged.</returns>
    private async Task CheckErrorStateAsync()
    {
        await SetStageSizeAsync(LargeSide, LargeSide);
        _preview.SceneSelector.SelectedIndex = 2;
        await WaitForAsync(() => _preview.SceneSelector.IsEnabled && _preview.SceneSelector.SelectedIndex == 1 &&
            _preview.SceneSelectionMessage.Visibility == Visibility.Visible, "Visible overlay empty-scene failure");
        await CheckControlsOutsideAsync(Failed);
        await CheckStripsOneLineAsync(Failed);
    }

    /// <summary>
    ///     Shows the animated fixture and checks its unbounded measure, tab order, controls and strip heights.
    /// </summary>
    /// <param name="animated">The animated fixture.</param>
    /// <returns>Completion with the animated fixture shown.</returns>
    private async Task CheckAnimatedStateAsync(ModelDocument animated)
    {
        await ShowAsync(animated);
        await WaitForShownAsync(animated, 0);
        await WaitForAsync(() => _preview.AnimationControls.Visibility == Visibility.Visible, "Animation controls");
        await CheckUnboundedMeasureAsync(Animated);
        await CheckTabOrderAsync(Animated);
        await CheckControlsOutsideAsync(Animated);
        await CheckStripsOneLineAsync(Animated);
    }

    /// <summary>
    ///     Restores the strips, the message, the host, the theme, the language and the preview's size after the overlay
    ///     stage.
    /// </summary>
    /// <param name="width">The preview's width before the stage.</param>
    /// <param name="height">The preview's height before the stage.</param>
    private void RestoreOverlayDefaults(double width, double height)
    {
        _preview.SetMessage(null);
        var overlay = _preview.Overlay;
        overlay.StatisticsStrip.IsExpanded = false;
        overlay.ControlsHelpStrip.IsExpanded = false;
        _preview.ShowStatistics = true;
        _preview.ShowControlsHelp = true;
        _preview.View.MinHeight = 0;
        UseFixedHost();
        _root.RequestedTheme = ElementTheme.Default;
        _language.SetLanguage(DisplayLanguage.PseudoLanguage);
        _preview.Width = width;
        _preview.Height = height;
    }

    /// <summary>Gets the Statistics strip with its segments.</summary>
    /// <returns>The strip's parts.</returns>
    private StripParts Statistics()
    {
        var overlay = _preview.Overlay;
        return new StripParts("statistics", overlay.StatisticsStrip, overlay.StatisticsCaption,
            overlay.StatisticsValues, false, "SceneOverlay.ExpandStatistics", "SceneOverlay.CollapseStatistics");
    }

    /// <summary>Gets the controls help strip with its text.</summary>
    /// <returns>The strip's parts.</returns>
    private StripParts Help()
    {
        var overlay = _preview.Overlay;
        return new StripParts("help", overlay.ControlsHelpStrip, overlay.ControlsHelpText, null, true,
            "SceneOverlay.ExpandControlsHelp", "SceneOverlay.CollapseControlsHelp");
    }

    /// <summary>
    ///     Disables the host scroll viewer in both directions, so the preview is measured within its viewport.
    /// </summary>
    private void UseFixedHost()
    {
        _host.HorizontalScrollMode = ScrollMode.Disabled;
        _host.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _host.VerticalScrollMode = ScrollMode.Disabled;
        _host.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _host.Width = double.NaN;
        _host.Height = double.NaN;
    }

    /// <summary>
    ///     Lets the host scroll viewer scroll horizontally, 640 DIP wide, vertical scrolling disabled: it measures the
    ///     preview without a width limit and arranges it at least as wide as itself.
    /// </summary>
    private void UseWideHost()
    {
        _host.HorizontalScrollMode = ScrollMode.Enabled;
        _host.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        _host.VerticalScrollMode = ScrollMode.Disabled;
        _host.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _host.Width = WideHostWidth;
        _host.Height = double.NaN;
    }

    /// <summary>
    ///     Gives the host scroll viewer AWE Recovery's settings: vertical scrolling with the bar Auto, horizontal
    ///     disabled, content stretched, a fixed height; it measures the preview without a height limit.
    /// </summary>
    private void UseRecoveryHost()
    {
        _host.HorizontalScrollMode = ScrollMode.Disabled;
        _host.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _host.VerticalScrollMode = ScrollMode.Enabled;
        _host.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _host.Height = ScrollHostHeight;
    }

    /// <summary>
    ///     Gives the stage an exact size: sets the preview's width, then after each settle corrects the preview's
    ///     height by what the stage lacks, at most four rounds, because the commands and the rows share the preview's
    ///     height.
    /// </summary>
    /// <param name="width">The stage's width.</param>
    /// <param name="height">The stage's height.</param>
    /// <returns>Whether the stage reached the size within half a DIP.</returns>
    private async Task<bool> SetStageSizeAsync(double width, double height)
    {
        _preview.Width = width;
        if (double.IsNaN(_preview.Height))
        {
            _preview.Height = height;
        }

        var stage = _preview.Overlay;
        for (var round = 0; round < StageSizeRounds; round++)
        {
            await SettleAsync();
            var missing = height - stage.ActualHeight;
            if (Near(stage.ActualWidth, width) && Math.Abs(missing) < Tolerance)
            {
                return true;
            }

            _preview.Height = Math.Max(0, _preview.Height + missing);
        }

        await SettleAsync();
        return Near(stage.ActualWidth, width) && Near(stage.ActualHeight, height);
    }

    /// <summary>
    ///     Measures the preview at a width without a height limit and reads the preview's and the stage's desired
    ///     heights, then restores a stage of that width, 420 high.
    /// </summary>
    /// <param name="width">The preview's and the restored stage's width.</param>
    /// <returns>The preview's and the stage's desired heights and whether the stage size was restored.</returns>
    private async Task<(double Preview, double Stage, bool Restored)> MeasureUnboundedAsync(double width)
    {
        _preview.Height = double.NaN;
        _preview.Measure(new Size(width, double.PositiveInfinity));
        var preview = _preview.DesiredSize.Height;
        var stage = _preview.Overlay.DesiredSize.Height;
        var restored = await SetStageSizeAsync(width, LargeSide);
        return (preview, stage, restored);
    }

    /// <summary>
    ///     Runs layout, then polls on the dispatcher until the strip's chevron visibility and its segments' trimming
    ///     read the same on two consecutive turns, since nothing documents when IsTextTrimmed updates.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <returns>Whether the strip was stable within five seconds.</returns>
    private async Task<bool> StabilizeAsync(StripParts parts)
    {
        _root.UpdateLayout();
        var previous = StripFlags(parts);
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < StabilityLimit)
        {
            await Task.Delay(StabilityDelay, _shutdown.Token);
            _root.UpdateLayout();
            var current = StripFlags(parts);
            if (current == previous)
            {
                return true;
            }

            previous = current;
        }

        return false;
    }

    /// <summary>Reads a strip's chevron visibility and trimming.</summary>
    /// <param name="parts">The strip.</param>
    /// <returns>Whether the chevron is visible and whether a segment is trimmed.</returns>
    private static (bool Chevron, bool Trimmed) StripFlags(StripParts parts)
    {
        return (parts.Strip.Chevron.Visibility == Visibility.Visible, IsTrimmed(parts));
    }

    /// <summary>Gets whether a strip's text is cut: a segment reports trimmed text, or the lead is left out.</summary>
    /// <param name="parts">The strip.</param>
    /// <returns>True when the lead or the trail is trimmed or the lead has text but no width.</returns>
    private static bool IsTrimmed(StripParts parts)
    {
        return parts.Lead.IsTextTrimmed || parts.Trail is { IsTextTrimmed: true } || LeadLeftOut(parts);
    }

    /// <summary>Gets whether a strip leaves its lead out: the lead has text but was laid out without width.</summary>
    /// <param name="parts">The strip.</param>
    /// <returns>True when the lead's text is not shown at all: its room is narrower than half a DIP.</returns>
    /// <remarks>
    ///     Read on the lead's room (<see cref="Room" />), not its own width: a lead measured and arranged at zero width
    ///     still reports a positive ActualWidth, though nothing of it shows.
    /// </remarks>
    private static bool LeadLeftOut(StripParts parts)
    {
        return parts.Lead.Text.Length > 0 && Room(parts.Lead).Width < Tolerance;
    }

    /// <summary>Expands or collapses a strip through its chevron's Invoke pattern.</summary>
    /// <param name="parts">The strip.</param>
    /// <param name="expanded">The state wanted.</param>
    /// <returns>Null once the strip has the state, else why not.</returns>
    /// <remarks>A strip that now fits has no chevron; it is collapsed directly, which only cleanup needs.</remarks>
    private async Task<string?> SetExpandedAsync(StripParts parts, bool expanded)
    {
        var strip = parts.Strip;
        if (strip.IsExpanded == expanded)
        {
            return null;
        }

        if (strip.Chevron.Visibility != Visibility.Visible)
        {
            if (expanded)
            {
                return "The chevron is not shown, so the strip cannot be expanded.";
            }

            strip.IsExpanded = false;
            await StabilizeAsync(parts);
            return null;
        }

        var refused = Invoke(strip.Chevron);
        await StabilizeAsync(parts);
        if (refused is not null)
        {
            return refused;
        }

        return strip.IsExpanded == expanded ? null : "The chevron's Invoke pattern did not change the expansion.";
    }

    /// <summary>Invokes a button through its automation Invoke pattern.</summary>
    /// <param name="button">The button.</param>
    /// <returns>Null when invoked, else why not.</returns>
    private static string? Invoke(Button button)
    {
        return FrameworkElementAutomationPeer.CreatePeerForElement(button)?.GetPattern(PatternInterface.Invoke) is
            IInvokeProvider invoker
            ? Attempt(invoker.Invoke)
            : "No invoke pattern.";
    }

    /// <summary>Expands an element through its automation ExpandCollapse pattern.</summary>
    /// <param name="element">The element.</param>
    /// <returns>Null when expanded, else why not.</returns>
    private static string? Expand(UIElement element)
    {
        return FrameworkElementAutomationPeer.CreatePeerForElement(element)
            ?.GetPattern(PatternInterface.ExpandCollapse) is IExpandCollapseProvider expander
            ? Attempt(expander.Expand)
            : "No expand/collapse pattern.";
    }

    /// <summary>Runs one automation call and reports a refusal.</summary>
    /// <param name="action">The call.</param>
    /// <returns>Null when it succeeded, else the refusal's message.</returns>
    private static string? Attempt(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception failure) when (failure is InvalidOperationException or ArgumentException or COMException)
        {
            return failure.Message;
        }
    }

    /// <summary>Measures a text with a strip segment's text properties on the probe's own ruler.</summary>
    /// <param name="segment">The segment whose font, spacing, line, scale, language and direction are copied.</param>
    /// <param name="text">The text.</param>
    /// <param name="width">The width constraint; positive infinity for the natural width.</param>
    /// <param name="wrapping">The wrapping.</param>
    /// <param name="maxLines">The line limit; zero for none.</param>
    /// <returns>The ruler's desired size.</returns>
    private Size RulerSize(TextBlock segment, string text, double width, TextWrapping wrapping, int maxLines)
    {
        _ruler.FontFamily = segment.FontFamily;
        _ruler.FontSize = segment.FontSize;
        _ruler.FontWeight = segment.FontWeight;
        _ruler.FontStyle = segment.FontStyle;
        _ruler.FontStretch = segment.FontStretch;
        _ruler.CharacterSpacing = segment.CharacterSpacing;
        _ruler.LineHeight = segment.LineHeight;
        _ruler.LineStackingStrategy = segment.LineStackingStrategy;
        _ruler.TextLineBounds = segment.TextLineBounds;
        _ruler.OpticalMarginAlignment = segment.OpticalMarginAlignment;
        _ruler.IsTextScaleFactorEnabled = segment.IsTextScaleFactorEnabled;
        if (!string.IsNullOrEmpty(segment.Language))
        {
            _ruler.Language = segment.Language;
        }

        _ruler.FlowDirection = segment.FlowDirection;
        _ruler.TextWrapping = wrapping;
        _ruler.MaxLines = maxLines;
        _ruler.Text = text;
        _ruler.Measure(new Size(width, double.PositiveInfinity));
        return _ruler.DesiredSize;
    }

    /// <summary>Reads one strip's text with the rulers.</summary>
    /// <param name="parts">The strip.</param>
    /// <returns>Each segment's natural one-line width and the taller line.</returns>
    private StripExpectation Expect(StripParts parts)
    {
        var lead = RulerSize(parts.Lead, parts.Lead.Text, double.PositiveInfinity, TextWrapping.NoWrap, 0);
        var trail = parts.Trail is { } segment
            ? RulerSize(segment, segment.Text, double.PositiveInfinity, TextWrapping.NoWrap, 0)
            : default;
        return new StripExpectation(lead.Width, trail.Width, Math.Max(lead.Height, trail.Height));
    }

    /// <summary>Gets the rulers' height of a strip that shows every line of its text beside the chevron.</summary>
    /// <param name="parts">The strip.</param>
    /// <param name="expect">The rulers' reading of its text.</param>
    /// <param name="width">The strip's width.</param>
    /// <returns>The padding and every wrapped line of both segments, at least one line.</returns>
    private double FullExpandedHeight(StripParts parts, StripExpectation expect, double width)
    {
        var text = expect.Trimmed(width);
        var trail = parts.Trail is { } segment && expect.TrailWidth > 0
            ? RulerSize(segment, segment.Text, text, TextWrapping.Wrap, 0).Height
            : 0;
        var lead = RulerSize(parts.Lead, parts.Lead.Text, text, TextWrapping.Wrap, 0).Height;
        return Math.Max(expect.OneLine, 2 * StripVerticalPadding + lead + trail);
    }

    /// <summary>
    ///     Gets the rulers' height of an expanded strip under a height limit: the trail at most all but one of the
    ///     lines the limit allows, the lead what the trail leaves, one line when the limit allows only one.
    /// </summary>
    /// <param name="parts">The strip.</param>
    /// <param name="expect">The rulers' reading of its text.</param>
    /// <param name="width">The strip's width.</param>
    /// <param name="limit">The height limit.</param>
    /// <returns>The capped height.</returns>
    private double CappedExpandedHeight(StripParts parts, StripExpectation expect, double width, double limit)
    {
        var allowed = AllowedLines(limit, expect.LineHeight);
        if (allowed == 1)
        {
            return expect.OneLine;
        }

        var text = expect.Trimmed(width);
        var trail = parts.Trail is { } segment && expect.TrailWidth > 0
            ? RulerSize(segment, segment.Text, text, TextWrapping.Wrap, allowed - 1).Height
            : 0;
        var leadLines = AllowedLines(limit - trail, expect.LineHeight);
        var lead = RulerSize(parts.Lead, parts.Lead.Text, text, TextWrapping.Wrap, leadLines).Height;
        return Math.Max(expect.OneLine, 2 * StripVerticalPadding + lead + trail);
    }

    /// <summary>Counts the rulers' lines of a strip's text beside the chevron.</summary>
    /// <param name="parts">The strip.</param>
    /// <param name="expect">The rulers' reading of its text.</param>
    /// <param name="width">The strip's width.</param>
    /// <returns>The lead's and the trail's lines together.</returns>
    private int FullLines(StripParts parts, StripExpectation expect, double width)
    {
        var text = expect.Trimmed(width);
        var lines = Lines(RulerSize(parts.Lead, parts.Lead.Text, text, TextWrapping.Wrap, 0).Height, expect.LineHeight);
        if (parts.Trail is { } segment && expect.TrailWidth > 0)
        {
            lines += Lines(RulerSize(segment, segment.Text, text, TextWrapping.Wrap, 0).Height, expect.LineHeight);
        }

        return lines;
    }

    /// <summary>Counts the whole lines a height limit allows inside the strip's padding, at least one.</summary>
    /// <param name="limit">The height limit.</param>
    /// <param name="lineHeight">The height of one line.</param>
    /// <returns>The line count.</returns>
    private static int AllowedLines(double limit, double lineHeight)
    {
        return lineHeight > 0 ? Math.Max(1, (int)Math.Floor((limit - 2 * StripVerticalPadding) / lineHeight)) : 1;
    }

    /// <summary>Counts the lines of a wrapped text's height.</summary>
    /// <param name="height">The text's height.</param>
    /// <param name="lineHeight">The height of one line.</param>
    /// <returns>The nearest whole line count.</returns>
    private static int Lines(double height, double lineHeight)
    {
        return lineHeight > 0 ? (int)Math.Round(height / lineHeight) : 0;
    }

    /// <summary>
    ///     Gets the natural width of a line, with the segment spacing only between two non-empty segments.
    /// </summary>
    /// <param name="lead">The lead's natural width.</param>
    /// <param name="trail">The trail's natural width; zero without a trail.</param>
    /// <returns>The natural width.</returns>
    private static double NaturalWidth(double lead, double trail)
    {
        return lead > 0 && trail > 0 ? lead + SegmentGap + trail : lead + trail;
    }

    /// <summary>Gets the width a strip's text may take while it fits: the strip's width less its padding.</summary>
    /// <param name="width">The strip's width.</param>
    /// <returns>F = W - 16, at least zero.</returns>
    private static double FreeWidth(double width)
    {
        return Math.Max(0, width - 2 * StripPadding);
    }

    /// <summary>Gets the room a strip arranged one of its segments in, in the strip's coordinates.</summary>
    /// <param name="segment">The lead or the trail, a child of the strip.</param>
    /// <returns>The segment's layout slot: the rectangle the strip arranged it in.</returns>
    /// <remarks>
    ///     Not the segment's bounds: a text block arranged wider than its text reports the text's own width as its
    ///     ActualWidth, from the room's start, and draws end-aligned text flush with the room's end, past those
    ///     bounds.
    /// </remarks>
    private static Rect Room(FrameworkElement segment)
    {
        return LayoutInformation.GetLayoutSlot(segment);
    }

    /// <summary>Gets a chevron's distance from the viewport's edge along which its strip lies.</summary>
    /// <param name="parts">The strip.</param>
    /// <returns>The distance from the stage's top for the top strip, from its bottom for the bottom strip.</returns>
    private double ChevronEdgeDistance(StripParts parts)
    {
        var stage = _preview.Overlay;
        var chevron = parts.Strip.Chevron;
        var bounds = chevron.TransformToVisual(stage)
            .TransformBounds(new Rect(0, 0, chevron.ActualWidth, chevron.ActualHeight));
        return parts.BottomEdge ? stage.ActualHeight - (bounds.Y + bounds.Height) : bounds.Y;
    }

    /// <summary>Gets the system's text scale factor.</summary>
    /// <returns>The factor, or null when it cannot be read.</returns>
    private static double? TextScale()
    {
        try
        {
            return new Windows.UI.ViewManagement.UISettings().TextScaleFactor;
        }
        catch (Exception failure) when (failure is InvalidOperationException or COMException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Gets the inspection row's details button.</summary>
    /// <returns>The button, or null when it is absent.</returns>
    private Button? DetailsButton()
    {
        return FindById<Button>(_preview.InspectionControls, DetailsId);
    }

    /// <summary>
    ///     Gets whether the details button is reserved: in layout but invisible, disabled and outside the control view.
    /// </summary>
    /// <param name="button">The details button.</param>
    /// <returns>True when reserved.</returns>
    private static bool IsReserved(Button button)
    {
        return button.Visibility == Visibility.Visible && button.Opacity < 0.01 && !button.IsEnabled &&
               !button.IsHitTestVisible && AutomationProperties.GetAccessibilityView(button) == AccessibilityView.Raw;
    }

    /// <summary>
    ///     Gets whether the details button is presented: visible, enabled, hit-testable and in the control view.
    /// </summary>
    /// <param name="button">The details button.</param>
    /// <returns>True when presented.</returns>
    private static bool IsPresented(Button button)
    {
        return button.Visibility == Visibility.Visible && button.Opacity > 0.99 && button.IsEnabled &&
               button.IsHitTestVisible && AutomationProperties.GetAccessibilityView(button) != AccessibilityView.Raw;
    }

    /// <summary>Formats the details button's presentation for the report.</summary>
    /// <param name="button">The details button, or null.</param>
    /// <returns>The record, or null without a button.</returns>
    private static JsonObject? DescribeDetails(Button? button)
    {
        return button is null
            ? null
            : new JsonObject
            {
                ["visibility"] = button.Visibility.ToString(), ["opacity"] = button.Opacity,
                ["enabled"] = button.IsEnabled, ["hitTestVisible"] = button.IsHitTestVisible,
                ["accessibilityView"] = AutomationProperties.GetAccessibilityView(button).ToString()
            };
    }

    /// <summary>Formats a strip's expansion state for the report.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The record.</returns>
    private static JsonObject DescribeExpansion(ExpansionState state)
    {
        return new JsonObject
        {
            ["expanded"] = state.IsExpanded, ["glyph"] = state.Glyph == ChevronDown ? "down" : "up",
            ["name"] = state.Name,
            ["height"] = state.Height, ["edge"] = state.Edge, ["trimmed"] = state.Trimmed,
            ["viewWidth"] = state.View.Width, ["viewHeight"] = state.View.Height
        };
    }

    /// <summary>Reads the help text and the help texts of the mounted viewport and of the view.</summary>
    /// <param name="expected">The text all three should hold.</param>
    /// <returns>Whether all three equal it, with the record.</returns>
    private (bool Holds, JsonObject Detail) ReadHelp(string expected)
    {
        var text = _preview.Overlay.ControlsHelpText.Text;
        var viewport = _preview.View.Content as NativeViewport;
        var viewportHelp = viewport is null ? null : AutomationProperties.GetHelpText(viewport);
        var viewHelp = AutomationProperties.GetHelpText(_preview.View);
        return (text == expected && viewportHelp == expected && viewHelp == expected, new JsonObject
        {
            ["text"] = text, ["expected"] = expected, ["viewportMounted"] = viewport is not null,
            ["viewportHelp"] = viewportHelp, ["viewHelp"] = viewHelp
        });
    }

    /// <summary>Tests whether an element carries an identity under the preview's prefix.</summary>
    /// <param name="suffix">The identity after the prefix.</param>
    /// <param name="expected">The element that should carry it.</param>
    /// <returns>True when the first element with the identity is the expected one.</returns>
    private bool Identified(string suffix, DependencyObject expected)
    {
        return ReferenceEquals(FindById<DependencyObject>(_preview, Prefix + suffix), expected);
    }

    /// <summary>Tests whether an element's automation peer is a group with a name.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The expected name in the current language.</param>
    /// <returns>True for a group peer named so.</returns>
    private static bool IsNamedGroup(UIElement element, string name)
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(element);
        return peer is not null && peer.GetAutomationControlType() == AutomationControlType.Group &&
               !string.IsNullOrWhiteSpace(name) && peer.GetName() == name;
    }

    /// <summary>
    ///     Tests whether an element ends the preview's commands: the last child of the command row, or, once the host
    ///     moved the commands onto the picture, the last child of the panel over the viewport's corner.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>True when it is the last command of the row or of the corner.</returns>
    private bool IsLastCommand(UIElement element)
    {
        var commands = _preview.CommandsOnPicture ? FindById<Panel>(_preview, Prefix + ".Corner") : CommandRow();
        return commands is not null && commands.Children.Count > 0 &&
               ReferenceEquals(commands.Children[commands.Children.Count - 1], element);
    }

    /// <summary>Gets the command row above the viewport.</summary>
    /// <returns>
    ///     The panel that holds the scene selector, which no host takes out of the row, or null before the preview is
    ///     mounted.
    /// </returns>
    private Panel? CommandRow()
    {
        return VisualTreeHelper.GetParent(_preview.SceneSelector) as Panel;
    }

    /// <summary>Tests whether a strip is hidden: collapsed, its chevron not shown.</summary>
    /// <param name="strip">The strip.</param>
    /// <returns>True when hidden.</returns>
    private static bool IsHiddenStrip(NativeSceneOverlayStrip strip)
    {
        return strip.Visibility == Visibility.Collapsed && !IsShown(strip.Chevron);
    }

    /// <summary>Classifies one focus stop by where it lies.</summary>
    /// <param name="stop">The focused element, or null.</param>
    /// <returns>The stop's kind and its automation identity.</returns>
    private FocusEntry Classify(DependencyObject? stop)
    {
        return stop is null
            ? new FocusEntry(FocusStop.None, "")
            : new FocusEntry(KindOf(stop), AutomationProperties.GetAutomationId(stop));
    }

    /// <summary>Finds where a focused element lies.</summary>
    /// <param name="stop">The focused element.</param>
    /// <returns>
    ///     Its kind: the viewport, a chevron, strip text, a command, another stage element, a row or outside.
    /// </returns>
    private FocusStop KindOf(DependencyObject stop)
    {
        var overlay = _preview.Overlay;
        if (IsWithin(stop, _preview.View))
        {
            return FocusStop.Viewport;
        }

        if (IsWithin(stop, overlay.StatisticsStrip.Chevron) || IsWithin(stop, overlay.ControlsHelpStrip.Chevron))
        {
            return FocusStop.Chevron;
        }

        if (IsWithin(stop, overlay.StatisticsStrip) || IsWithin(stop, overlay.ControlsHelpStrip))
        {
            return FocusStop.StripText;
        }

        if (CommandRow() is { } commands && IsWithin(stop, commands))
        {
            return FocusStop.Command;
        }

        if (IsWithin(stop, overlay))
        {
            return FocusStop.Preview;
        }

        return IsWithin(stop, _preview) ? FocusStop.Row : FocusStop.Outside;
    }

    /// <summary>Formats classified focus stops for the report.</summary>
    /// <param name="stops">The stops.</param>
    /// <returns>One entry per stop.</returns>
    private static JsonArray DescribeStops(FocusEntry[] stops)
    {
        var entries = new JsonArray();
        foreach (var stop in stops)
        {
            entries.Add(new JsonObject { ["kind"] = stop.Kind.ToString(), ["id"] = stop.Id });
        }

        return entries;
    }

    /// <summary>Tests whether two captured native frames hold the same pixels.</summary>
    /// <param name="first">The first frame, or null when none was captured.</param>
    /// <param name="second">The second frame, or null when none was captured.</param>
    /// <returns>True when both were captured with the same size and pixels.</returns>
    private static bool FramesEqual(DecodedImage? first, DecodedImage? second)
    {
        return first is not null && second is not null && first.Width == second.Width &&
               first.Height == second.Height && first.Pixels.Span.SequenceEqual(second.Pixels.Span);
    }

    /// <summary>Tests whether two layout values agree within half a DIP.</summary>
    /// <param name="first">The first value.</param>
    /// <param name="second">The second value.</param>
    /// <returns>True when they differ by less than half a DIP.</returns>
    private static bool Near(double first, double second)
    {
        return Math.Abs(first - second) < Tolerance;
    }

    /// <summary>
    ///     Whether a laid-out position is the expected one up to layout rounding: centering a 24-pixel chevron on a
    ///     27-pixel line asks for 1.5, which rounds to a whole pixel, so exactly half a pixel off still holds.
    /// </summary>
    /// <param name="actual">The laid-out position.</param>
    /// <param name="expected">The exact position the rule asks for.</param>
    /// <returns>Whether they differ by at most half a pixel.</returns>
    private static bool WithinLayoutRounding(double actual, double expected)
    {
        return Math.Abs(actual - expected) <= Tolerance;
    }

    /// <summary>Keeps a finite number for the report; JSON has no NaN or infinity.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The number, or null when it is not finite.</returns>
    private static double? Finite(double value)
    {
        return double.IsFinite(value) ? value : null;
    }

    /// <summary>Formats texts as a JSON array.</summary>
    /// <param name="values">The texts.</param>
    /// <returns>The array.</returns>
    private static JsonArray TextArray(string[] values)
    {
        var array = new JsonArray();
        foreach (var value in values)
        {
            array.Add(value);
        }

        return array;
    }

    /// <summary>Lists a visual subtree in document order, its root first.</summary>
    /// <param name="root">The subtree's root.</param>
    /// <returns>Every element of the subtree, each before its children.</returns>
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            yield return current;
            for (var index = VisualTreeHelper.GetChildrenCount(current) - 1; index >= 0; index--)
            {
                pending.Push(VisualTreeHelper.GetChild(current, index));
            }
        }
    }

    /// <summary>
    ///     Selects the first part through the view's own plan map and waits until the inspection row shows it.
    /// </summary>
    /// <returns>Null when selected, else the reason the view refused or the row stayed empty.</returns>
    private async Task<string?> SelectFirstPartAsync()
    {
        try
        {
            var plan = _preview.View.CreatePlanMap(OverlayCoordinates, _shutdown.Token);
            if (plan.Domain.TargetCount == 0) return "The view's plan map has no occurrence to select.";
            if (!_preview.View.TryRestoreInspection(plan.Domain, new InspectionTarget(plan.Domain, 0)))
                return "The view refused occurrence 0 of its plan map.";
        }
        catch (InvalidOperationException failure)
        {
            return "The view could not select a part: " + failure.Message;
        }

        return await WaitUntilAsync(() => _preview.InspectionText.Text.Length > 0)
            ? null
            : "The inspection row did not show the selected part.";
    }

    /// <summary>Walks focus from an element in one direction until it leaves the preview or returns to its start.</summary>
    /// <param name="root">The window's root.</param>
    /// <param name="start">The element focused first; focus may land on an element inside it, such as the viewport's panel.</param>
    /// <param name="direction">Next or previous.</param>
    /// <param name="limit">The most steps after the start.</param>
    /// <returns>The start (null when it could not be focused), then every stop in order.</returns>
    private async Task<List<DependencyObject?>> WalkFocusAsync(XamlRoot root, Control start,
        FocusNavigationDirection direction, int limit = 64)
    {
        List<DependencyObject?> stops = [start];
        if (!start.Focus(FocusState.Programmatic) ||
            !await WaitUntilAsync(() => FocusManager.GetFocusedElement(root) is DependencyObject focused &&
                                        IsWithin(focused, start)))
        {
            stops[0] = null;
            return stops;
        }

        for (var step = 0; step < limit; step++)
        {
            var moved = await FocusManager.TryMoveFocusAsync(direction,
                new FindNextElementOptions { SearchRoot = root.Content });
            if (!moved.Succeeded) break;
            var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
            stops.Add(focused);
            if (focused is null || IsWithin(focused, start) || !IsWithin(focused, _preview)) break;
        }

        return stops;
    }

    /// <summary>Identifies a focus stop for comparing walks: any element of the viewport stands for the viewport.</summary>
    /// <param name="stop">The focused element, or null.</param>
    /// <returns>The viewport for a stop inside it, else the stop.</returns>
    private DependencyObject? StopIdentity(DependencyObject? stop)
    {
        return stop is not null && IsWithin(stop, _preview.View) ? _preview.View : stop;
    }

    /// <summary>Toggles a menu item through its automation peer, or its checked state when the peer offers no toggle.</summary>
    /// <param name="item">The item.</param>
    /// <returns>Which path toggled it.</returns>
    private static string ToggleItem(ToggleMenuFlyoutItem item)
    {
        var before = item.IsChecked;
        if (FrameworkElementAutomationPeer.CreatePeerForElement(item)?.GetPattern(PatternInterface.Toggle) is
            IToggleProvider toggle)
        {
            try
            {
                toggle.Toggle();
                return "automation";
            }
            catch (Exception failure) when (failure is InvalidOperationException or COMException)
            {
                // A closed menu may refuse the pattern; the checked state is the same public member it changes.
                if (item.IsChecked == before) item.IsChecked = !before;
                return "property after automation refused: " + failure.Message;
            }
        }

        item.IsChecked = !before;
        return "property";
    }

    /// <summary>Captures the native frame, retrying while the view is busy.</summary>
    /// <returns>The frame, or null when no capture succeeded in time.</returns>
    private async Task<DecodedImage?> CaptureFrameAsync()
    {
        DecodedImage? frame = null;
        await WaitUntilAsync(() =>
        {
            try
            {
                frame = _preview.View.CaptureFrame(_shutdown.Token);
                return true;
            }
            catch (InvalidOperationException)
            {
                // Busy or not yet acknowledged; the next poll retries.
                return false;
            }
        });
        return frame;
    }

    /// <summary>Renders the preview's XAML, which includes the strips but not the native frame.</summary>
    /// <returns>The BGRA pixels, or null when the render failed.</returns>
    private async Task<byte[]?> RenderPreviewAsync()
    {
        try
        {
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(_preview);
            return (await bitmap.GetPixelsAsync()).ToArray();
        }
        catch (Exception failure) when (failure is ArgumentException or COMException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Closes every open popup of the window and waits for them to leave.</summary>
    /// <param name="root">The window's root.</param>
    /// <returns>Completion once none remains or the deadline passes.</returns>
    private static async Task CloseOpenPopupsAsync(XamlRoot root)
    {
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(root)) popup.IsOpen = false;
        await WaitUntilAsync(() => VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count == 0);
    }

    /// <summary>Runs layout, yields for deferred work such as scroll extents and text bindings, and runs layout again.</summary>
    /// <returns>Completion after the second layout pass.</returns>
    private async Task SettleAsync()
    {
        _root.UpdateLayout();
        await Task.Delay(80, _shutdown.Token);
        _root.UpdateLayout();
    }

    /// <summary>Gets the shared catalog of the window's display language.</summary>
    /// <returns>The catalog.</returns>
    private IStringCatalog Strings()
    {
        return SharedStrings.Create(_language.Culture, _language.IsPseudoLocalized);
    }

    /// <summary>Gets an element's bounds in the preview's coordinates.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The bounds.</returns>
    private Rect BoundsInPreview(FrameworkElement element)
    {
        return element.TransformToVisual(_preview)
            .TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    }

    /// <summary>Tests whether two rectangles with area overlap.</summary>
    /// <param name="first">The first rectangle.</param>
    /// <param name="second">The second rectangle.</param>
    /// <returns>True when they share area.</returns>
    internal static bool Intersects(Rect first, Rect second)
    {
        return first.Width > 0 && first.Height > 0 && second.Width > 0 && second.Height > 0 &&
               first.X < second.X + second.Width && second.X < first.X + first.Width &&
               first.Y < second.Y + second.Height && second.Y < first.Y + first.Height;
    }

    /// <summary>Tests whether an element and its visual ancestors are visible and it has a size.</summary>
    /// <param name="element">The element.</param>
    /// <returns>True when it is shown.</returns>
    internal static bool IsShown(FrameworkElement element)
    {
        if (element.ActualWidth <= 0 || element.ActualHeight <= 0) return false;
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: Visibility.Collapsed }) return false;
        }

        return true;
    }

    /// <summary>Tests whether an element lies in a visual subtree.</summary>
    /// <param name="element">The element.</param>
    /// <param name="ancestor">The subtree's root.</param>
    /// <returns>True when the element is the root or below it.</returns>
    internal static bool IsWithin(DependencyObject element, DependencyObject ancestor)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, ancestor)) return true;
        }

        return false;
    }

    /// <summary>Gets the name an element's automation peer reports.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The name, or an empty string without a peer.</returns>
    private static string PeerName(UIElement element)
    {
        return FrameworkElementAutomationPeer.CreatePeerForElement(element)?.GetName() ?? "";
    }

    /// <summary>Composites a translucent color over an opaque one.</summary>
    /// <param name="under">The opaque color's channels, 0 to 255.</param>
    /// <param name="over">The color laid over it, with its alpha.</param>
    /// <returns>The resulting opaque channels.</returns>
    private static (double R, double G, double B) Composite((double R, double G, double B) under,
        Windows.UI.Color over)
    {
        var alpha = over.A / 255d;
        return (alpha * over.R + (1 - alpha) * under.R, alpha * over.G + (1 - alpha) * under.G,
            alpha * over.B + (1 - alpha) * under.B);
    }

    /// <summary>The WCAG contrast ratio of opaque text over an opaque surface.</summary>
    /// <param name="text">The text color.</param>
    /// <param name="surface">The surface's channels, 0 to 255.</param>
    /// <returns>The ratio, from 1 to 21.</returns>
    private static double Contrast(Windows.UI.Color text, (double R, double G, double B) surface)
    {
        var under = Luminance(surface.R, surface.G, surface.B);
        var over = Luminance(text.R, text.G, text.B);
        return (Math.Max(over, under) + 0.05) / (Math.Min(over, under) + 0.05);
    }

    /// <summary>The relative luminance of an sRGB color with 8-bit channels.</summary>
    /// <param name="red">The red channel, 0 to 255.</param>
    /// <param name="green">The green channel.</param>
    /// <param name="blue">The blue channel.</param>
    /// <returns>The luminance, from 0 to 1.</returns>
    private static double Luminance(double red, double green, double blue)
    {
        return 0.2126 * Linear(red) + 0.7152 * Linear(green) + 0.0722 * Linear(blue);
    }

    /// <summary>Linearizes one sRGB channel.</summary>
    /// <param name="channel">The channel, 0 to 255.</param>
    /// <returns>The linear value, from 0 to 1.</returns>
    private static double Linear(double channel)
    {
        var value = channel / 255;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    /// <summary>Formats a color as #AARRGGBB.</summary>
    /// <param name="color">The color.</param>
    /// <returns>The text.</returns>
    private static string Hex(Windows.UI.Color color)
    {
        return string.Create(CultureInfo.InvariantCulture, $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}");
    }

    /// <summary>Formats two viewport sizes for a report detail.</summary>
    /// <param name="width">The width before.</param>
    /// <param name="height">The height before.</param>
    /// <param name="afterWidth">The width after.</param>
    /// <param name="afterHeight">The height after.</param>
    /// <returns>The detail.</returns>
    private static JsonObject SizeDetail(double width, double height, double afterWidth, double afterHeight)
    {
        return new JsonObject
        {
            ["width"] = width, ["height"] = height, ["afterWidth"] = afterWidth, ["afterHeight"] = afterHeight
        };
    }

    /// <summary>Counts elements under a root whose automation identity starts with a prefix.</summary>
    /// <param name="root">The subtree's root.</param>
    /// <param name="prefix">The identity prefix.</param>
    /// <returns>The count.</returns>
    private static int CountIdsStartingWith(DependencyObject root, string prefix)
    {
        var count = 0;
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            if (AutomationProperties.GetAutomationId(current).StartsWith(prefix, StringComparison.Ordinal)) count++;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(current); index++)
                pending.Push(VisualTreeHelper.GetChild(current, index));
        }

        return count;
    }

    /// <summary>Finds an element by automation identity in a visual subtree.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="root">The subtree's root.</param>
    /// <param name="automationId">The identity.</param>
    /// <returns>The element, or null.</returns>
    internal static T? FindById<T>(DependencyObject root, string automationId) where T : DependencyObject
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            if (current is T match && AutomationProperties.GetAutomationId(current) == automationId) return match;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(current); index++)
                pending.Push(VisualTreeHelper.GetChild(current, index));
        }

        return null;
    }

    /// <summary>Polls a condition on the UI thread for at most ten seconds.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>Whether it held in time.</returns>
    internal static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < TimeSpan.FromSeconds(10))
        {
            if (condition()) return true;
            await Task.Delay(20);
        }

        return condition();
    }

    /// <summary>Adopts a source through the real native presenter and existing browser snapshot.</summary>
    /// <param name="document">The exact immutable fixture document to retain through rendering.</param>
    /// <param name="coordinates">An optional map frame, which offers the derived map.</param>
    /// <returns>Completion of native adoption, independently of final frame acknowledgement.</returns>
    private async Task ShowAsync(ModelDocument document, MapCoordinateSpace? coordinates = null)
    {
        if (!await _presenter.TryShowAsync(_ => Task.FromResult<NativeScenePresentation?>(
                    Prepare(document, document.DefaultSceneIndex, coordinates)),
                _browser.Current, cancellationToken: _shutdown.Token))
            throw new InvalidOperationException("The real native presenter rejected the fixture source.");
    }

    /// <summary>Resizes a cleared composition through normal layout before revealing the retained native viewport.</summary>
    /// <param name="document">The same owned fixture to present after both a reveal and a visible replacement.</param>
    /// <returns>Completion after both requests frame the measured viewport and present an acknowledged frame.</returns>
    private async Task CheckRevealFramingAsync(ModelDocument document)
    {
        var wideWidth = _preview.View.ActualWidth;
        var narrowWidth = wideWidth / 2;
        await _presenter.ClearAsync();
        var resized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> layoutUpdated = (_, _) =>
        {
            if (_preview.IsLoaded && Math.Abs(_preview.ActualWidth - narrowWidth) < 1 &&
                _preview.View.Visibility == Visibility.Collapsed)
            {
                resized.TrySetResult();
            }
        };
        _preview.LayoutUpdated += layoutUpdated;
        try
        {
            _preview.Width = narrowWidth;
            await resized.Task.WaitAsync(_shutdown.Token);
        }
        finally
        {
            _preview.LayoutUpdated -= layoutUpdated;
        }

        await ShowAsync(document);
        await WaitForPresentedAsync(document, 1);
        Check("reveal-after-collapsed-parent-resize-frames-current-layout", narrowWidth > 0 &&
            Math.Abs(_framedViewport.Width - narrowWidth) < 1 && _framedViewport.Height > 0 &&
            Math.Abs(_framedViewport.Aspect - _framedViewport.Width / _framedViewport.Height) < 0.0001);

        var revealedRequest = _preview.View.Snapshot.RequestIdentity;
        await ShowAsync(document);
        await WaitForPresentedAsync(document, 1);
        Check("already-visible-same-size-replacement-completes", _preview.View.Snapshot.RequestIdentity != revealedRequest &&
            Math.Abs(_framedViewport.Width - narrowWidth) < 1 && _framedViewport.Height > 0);
    }

    /// <summary>Defers admission and framing to the actual renderer sample without replacing the source document.</summary>
    /// <param name="document">The retained complete source.</param>
    /// <param name="sceneIndex">Its requested original scene ordinal.</param>
    /// <param name="coordinates">An optional map frame retained by every scene of the document.</param>
    /// <returns>One scene-specific presentation with the same source callback and identity.</returns>
    private NativeScenePresentation Prepare(ModelDocument document, int sceneIndex,
        MapCoordinateSpace? coordinates = null)
    {
        return new NativeScenePresentation(document, document, Frame, sceneIndex)
        {
            PrepareSceneAsync = (index, token) => PrepareAlternateAsync(document, index, coordinates, token),
            CreateCaptureCommand = state => "fixture-scene=" + state.SceneIndex,
            MapCoordinates = coordinates
        };
    }

    /// <summary>Holds only an explicitly armed callback, retaining the real cancellation token until its completion.</summary>
    /// <param name="document">The exact document captured before any source replacement.</param>
    /// <param name="sceneIndex">The native selector's original ordinal.</param>
    /// <param name="coordinates">The document's optional map frame.</param>
    /// <param name="token">The actual shared scene-selection lifetime.</param>
    /// <returns>The admitted selected roots, or cancellation after a held stale callback is released.</returns>
    private async Task<NativeScenePresentation> PrepareAlternateAsync(ModelDocument document, int sceneIndex,
        MapCoordinateSpace? coordinates, CancellationToken token)
    {
        _preparations++;
        if (_holdNext)
        {
            _holdNext = false;
            _heldToken = token;
            var release = _holdRelease!.Task;
            _holdEntered!.TrySetResult();
            try { await release; token.ThrowIfCancellationRequested(); }
            finally { _completedHolds++; }
        }
        token.ThrowIfCancellationRequested();
        return Prepare(document, sceneIndex, coordinates);
    }

    /// <summary>Arms one small managed admission latch without altering production scheduling or cancellation.</summary>
    private void HoldNextPreparation()
    {
        _holdEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _holdRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _holdNext = true;
    }

    /// <summary>Finds the real shared diagnostic text by its public automation identity after native mount.</summary>
    /// <returns>The retained text control that displays alternate-scene admission failure.</returns>
    private TextBlock FindSelectionMessage()
    {
        return FindById<TextBlock>(_preview, Prefix + ".SceneSelectionMessage") ??
               throw new InvalidOperationException("The native scene-selection diagnostic control is absent.");
    }

    /// <summary>Waits for exact source roots to produce a current acknowledged native frame and capturable state.</summary>
    /// <param name="document">The required document reference.</param>
    /// <param name="sceneIndex">The exact requested scene ordinal.</param>
    /// <returns>Completion only when native presentation and selector binding agree.</returns>
    private Task WaitForPresentedAsync(ModelDocument document, int sceneIndex) => WaitForAsync(() =>
        _preview.View.Snapshot is { State: NativeSceneViewState.Presented, CanCapture: true, IsSourceCurrent: true } state &&
        ReferenceEquals(state.Document, document) && state.SceneIndex == sceneIndex &&
        _preview.SceneSelector.SelectedIndex == sceneIndex && _preview.SceneSelector.IsEnabled, "Presented requested scene " + sceneIndex);

    /// <summary>Waits for a fixture's scene to present with its statistics bound, whatever its scene choices.</summary>
    /// <param name="document">The required document reference.</param>
    /// <param name="sceneIndex">The exact requested scene ordinal.</param>
    /// <returns>Completion when the frame is current and the statistics strip shows the document.</returns>
    private Task WaitForShownAsync(ModelDocument document, int sceneIndex) => WaitForAsync(() =>
        _preview.View.Snapshot is { State: NativeSceneViewState.Presented, CanCapture: true, IsSourceCurrent: true } state &&
        ReferenceEquals(state.Document, document) && state.SceneIndex == sceneIndex &&
        _preview.Overlay.Statistics.HasStatistics && _preview.Overlay.StatisticsCaption.Text == document.Name,
        "Presented overlay fixture " + document.Name);

    /// <summary>Observes native state with bounded waits while preserving the exact failed condition.</summary>
    /// <param name="ready">A read-only condition on the owning dispatcher.</param>
    /// <param name="description">The condition recorded on timeout.</param>
    /// <returns>Completion when the condition holds.</returns>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (_failures.Count != 0) throw new InvalidOperationException(_failures[^1]);
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException(description + "; native state=" + _preview.View.Snapshot.State);
            await Task.Delay(20, _shutdown.Token);
        }
    }

    /// <summary>Creates two distinct triangle placements and one empty scene with duplicate labels and a nonzero default.</summary>
    /// <param name="identity">The source identity retained in each replacement document.</param>
    /// <returns>Small owned geometry requiring no corpus, image or filesystem input.</returns>
    private static ModelDocument CreateDocument(string identity)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("scene-selection-probe", "duplicate",
            [new SceneDefinition("duplicate", [0]), new SceneDefinition("duplicate", [1]), new SceneDefinition("empty", [])],
            [new SceneNode("duplicate", Matrix4x4.CreateTranslation(-4, 0, 0), meshIndex: 0),
             new SceneNode("duplicate", Matrix4x4.CreateTranslation(4, 0, 0), meshIndex: 0)],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2], materialIndex: 0)])],
            [new SceneMaterial("unlit", Vector4.One, doubleSided: true)], defaultSceneIndex: 1, sourceIdentity: identity);
    }

    /// <summary>
    ///     Creates the overlay fixture: the selection fixture named like a model file, with one information note and an
    ///     authored camera, node 2, among scene 1's roots, looking along its local negative Z at node 1's triangle.
    /// </summary>
    /// <returns>
    ///     Small owned geometry; scene 1 draws one node and one triangle, since only nodes with a mesh count.
    /// </returns>
    private static ModelDocument CreateOverlayDocument()
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("scene-selection-probe", OverlayName,
            [
                new SceneDefinition("duplicate", [0]), new SceneDefinition("duplicate", [1, 2]),
                new SceneDefinition("empty", [])
            ],
            [new SceneNode("duplicate", Matrix4x4.CreateTranslation(-4, 0, 0), meshIndex: 0),
             new SceneNode("duplicate", Matrix4x4.CreateTranslation(4, 0, 0), meshIndex: 0),
             new SceneNode("probe camera", Matrix4x4.CreateTranslation(4, 0, 6), cameraIndex: 0)],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2], materialIndex: 0)])],
            [new SceneMaterial("unlit", Vector4.One, doubleSided: true)], defaultSceneIndex: 1,
            sourceIdentity: "overlay",
            diagnostics:
            [
                new SceneDiagnostic("scene-selection-probe.note", DocumentText.Raw("A synthetic information note."),
                    SceneDiagnosticSeverity.Information)
            ],
            cameras: [new SceneCamera("probe camera", new ScenePerspectiveCamera(Math.PI / 3, 0.01, 1000))]);
    }

    /// <summary>Creates one triangle on a component-transform node with one clip, so the animation row is shown.</summary>
    /// <returns>Small owned geometry and one translation track.</returns>
    private static ModelDocument CreateAnimatedDocument()
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("scene-selection-probe", "probe-animated.nif", [new SceneDefinition("drift", [0])],
            [new SceneNode("drift", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2], materialIndex: 0)])],
            [new SceneMaterial("unlit", Vector4.One, doubleSided: true)],
            animations:
            [
                new SceneAnimation("drift", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, .25f, 0, 0])],
                    durationSeconds: 1)
            ],
            sourceIdentity: Animated);
    }

    /// <summary>Frames the measured roots using shared camera mathematics and finite navigation limits.</summary>
    /// <param name="bounds">Only the selected scene's measured geometry.</param>
    /// <param name="aspect">The real native viewport aspect.</param>
    /// <returns>An orbit camera whose pivot proves the selected roots were framed.</returns>
    private CameraNavigationState Frame(Bounds3 bounds, float aspect)
    {
        _framedViewport = (aspect, _preview.View.ActualWidth, _preview.View.ActualHeight);
        var camera = CameraFraming.Perspective(bounds, Vector3.UnitZ, Vector3.UnitY, MathF.PI / 3, aspect, minimumRadius: 0.01);
        return new CameraNavigationState(camera.Pose.Position, bounds.Center, Vector3.UnitY, camera.Lens,
            new CameraNavigationLimits(0.01, 1000, 0.01f, 1000));
    }

    /// <summary>Separates deliberate empty-scene admission failure from unexpected production diagnostics.</summary>
    /// <param name="workflow">The existing diagnostic source identifier.</param>
    /// <param name="failure">The exact producer or native failure.</param>
    private void OnWorkflowFailure(string workflow, Exception failure)
    {
        if (failure is NotSupportedException && failure.Message == EmptySceneFailure) _expectedDiagnostics.Add(failure.Message);
        else ReportFailure(new InvalidOperationException(workflow, failure));
    }

    /// <summary>Records one observed invariant alongside its actual native request and scene index.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">The observed result.</param>
    private void Check(string name, bool passed)
    {
        var entry = Observed(name, passed);
        entry["framingAspect"] = _framedViewport.Aspect;
        entry["framingWidth"] = _framedViewport.Width;
        entry["framingHeight"] = _framedViewport.Height;
        _checks.Add(entry);
        if (!passed) throw new InvalidOperationException("Native scene-selection probe failed: " + name);
    }

    /// <summary>
    ///     Records one overlay invariant with its measured details; a failure is collected and reported after the probe's
    ///     last stage, so one run records every overlay check.
    /// </summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">The observed result.</param>
    /// <param name="detail">The measured values behind the result.</param>
    private void CheckOverlay(string name, bool passed, JsonObject detail)
    {
        var entry = Observed(name, passed);
        entry["detail"] = detail;
        _checks.Add(entry);
        if (!passed) _overlayFailures.Add(name);
    }

    /// <summary>Records a measurement without a gate.</summary>
    /// <param name="name">Stable identifier.</param>
    /// <param name="detail">The measured values.</param>
    private void Record(string name, JsonObject detail)
    {
        var entry = Named(name);
        entry["recorded"] = true;
        entry["detail"] = detail;
        _checks.Add(entry);
    }

    /// <summary>Records a check this run could not make, with its reason; a skip is neither a pass nor a failure.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="reason">Why the check was not made.</param>
    private void Skip(string name, string reason)
    {
        var entry = Named(name);
        entry["skipped"] = true;
        entry["reason"] = reason;
        _checks.Add(entry);
    }

    /// <summary>Starts one report entry with the observed result and the native request it was observed under.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">The observed result.</param>
    /// <returns>The entry.</returns>
    private JsonObject Observed(string name, bool passed)
    {
        var state = _preview.View.Snapshot;
        var entry = Named(name);
        entry["passed"] = passed;
        entry["requestIdentity"] = state.RequestIdentity;
        entry["sceneIndex"] = state.SceneIndex;
        entry["state"] = state.State.ToString();
        return entry;
    }

    /// <summary>Starts one report entry.</summary>
    /// <param name="name">Stable identifier.</param>
    /// <returns>The entry with its name.</returns>
    private static JsonObject Named(string name)
    {
        return new JsonObject { ["name"] = name };
    }

    /// <summary>Retains actual observation or retirement failures without treating cancellation as successful coverage.</summary>
    /// <param name="failure">The original unexpected failure.</param>
    private void ReportFailure(Exception failure) => _failures.Add(failure.ToString());

    /// <summary>Cancels held preparation and drains the presenter before retiring the browser, localization and graphics owner.</summary>
    /// <returns>Complete mounted native retirement, without substituting a timeout for successful cleanup.</returns>
    private async Task ReleaseOwnersAsync()
    {
        var disposal = _presenter.DisposeAsync().AsTask();
        var cancellationObserved = _heldToken.IsCancellationRequested;
        _shutdown.Cancel();
        _holdRelease?.TrySetResult();
        if (_run is not null) await _run;
        await disposal;
        try
        {
            // The picture-layout route holds no preparation; only the full run arms one before the window closes.
            if (_completed && !_pictureLayoutOnly)
            {
                Check("window-disposal-cancels-and-drains-held-preparation", cancellationObserved && _completedHolds == 2);
            }
            Check("native-leases-retire-before-graphics", _preview.View.Snapshot.State == NativeSceneViewState.Disposed && _graphics.LeaseCount == 0);
        }
        catch (Exception failure) { ReportFailure(failure); }
        await _browser.DisposeAsync();
        _graphics.Dispose();
        _graphicsReleased = true;
        _localization.Dispose();
        _shutdown.Dispose();
        _released = true;
    }

    /// <summary>Writes the final actual window-closure and cleanup result into the reserved JSON report.</summary>
    /// <param name="sender">The closed native window.</param>
    /// <param name="args">Its real Closed notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        File.WriteAllText(_reportPath, JsonSerializer.Serialize(new
        {
            probe = "native-scene-selection", route = _pictureLayoutOnly ? "picture-layout" : "full",
            completed = _completed, released = _released,
            graphicsReleased = _graphicsReleased, windowClosed = true,
            passed = _completed && _released && _failures.Count == 0,
            checks = _checks, preparations = _preparations, completedHolds = _completedHolds,
            expectedDiagnostics = _expectedDiagnostics, failures = _failures,
            remainingGaps = RemainingGaps
        }, ReportOptions));
    }

    /// <summary>Uses the same idempotent production window lifetime for explicit application retirement.</summary>
    /// <returns>The complete mounted cleanup operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
