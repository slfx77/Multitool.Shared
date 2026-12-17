// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>
///     Checks a scene preview whose host moved its commands onto the picture, as BethesdaMultitool lays its preview
///     out: the wireframe toggle and the Overlays button over the viewport's top right corner below the Statistics
///     strip, the Save image and camera commands in a render pane, and no row above the picture while that row would
///     be empty.
/// </summary>
/// <remarks>
///     The scene-selection probe window owns the preview, the pane, the fixtures and the report; this class makes the
///     host's opt-in calls and reads the layout. Every expectation is worked from the rule (8 DIP inside the
///     viewport's right edge, 8 DIP below the Statistics strip, 8 DIP above the controls help strip), never by calling
///     Shared's layout helper. Positions are compared within one DIP, which admits layout rounding. Use on the
///     window's UI thread.
/// </remarks>
internal sealed class ScenePictureLayoutChecks
{
    private const double Margin = 8;
    private const double Rounding = 1;
    private const string English = "en-US";
    private const string RowWireframeId = "SceneRender.Wireframe";
    private const string PaneId = "SceneRender.Pane";
    private static readonly (double Width, double Height)[] Sizes = [(420, 420), (320, 240)];
    private static readonly string[] SectionNames = ["Capture", "Camera", "Output"];

    private readonly Action<string, bool, JsonObject> _check;
    private readonly DisplayLanguage _language;
    private readonly SceneRenderPane _pane;
    private readonly string _prefix;
    private readonly NativeScenePreview _preview;
    private readonly Func<double, double, Task<bool>> _setStageSize;
    private readonly Func<Task> _settle;
    private readonly ScenePictureWireframeCheck _wireframe;
    private Panel? _corner;

    /// <summary>Borrows the probe window's preview, pane, language and report.</summary>
    /// <param name="preview">The mounted preview.</param>
    /// <param name="pane">The mounted render pane, with the default automation prefix.</param>
    /// <param name="prefix">The preview's automation prefix.</param>
    /// <param name="language">The window's display language.</param>
    /// <param name="check">Records one gated check: its name, the result and the measured details.</param>
    /// <param name="settle">Runs layout and yields for deferred work.</param>
    /// <param name="setStageSize">Gives the preview's stage an exact size and says whether it was reached.</param>
    internal ScenePictureLayoutChecks(NativeScenePreview preview, SceneRenderPane pane, string prefix,
        DisplayLanguage language, Action<string, bool, JsonObject> check, Func<Task> settle,
        Func<double, double, Task<bool>> setStageSize)
    {
        _preview = preview;
        _pane = pane;
        _prefix = prefix;
        _language = language;
        _check = check;
        _settle = settle;
        _setStageSize = setStageSize;
        _wireframe = new ScenePictureWireframeCheck(preview, check, settle);
    }

    /// <summary>
    ///     Checks, before the host opts in, that the preview is laid out as it always was: every command in the row
    ///     above the viewport, the Overlays button last, the wireframe toggle under its row identity and nothing of
    ///     the picture layout present.
    /// </summary>
    internal void CheckDefaultLayout()
    {
        var overlay = _preview.Overlay;
        var row = Row();
        var toggle = SceneSelectionProbeWindow.FindById<ToggleButton>(_preview, RowWireframeId);
        var toggleInRow = toggle is not null && row is not null &&
                          SceneSelectionProbeWindow.IsWithin(toggle, _preview.RenderControls) &&
                          SceneSelectionProbeWindow.IsWithin(_preview.RenderControls, row);
        var cameraInRow = row is not null && ReferenceEquals(VisualTreeHelper.GetParent(_preview.CameraControls), row);
        var overlaysLast = row is not null && row.Children.Count > 0 &&
                           ReferenceEquals(row.Children[row.Children.Count - 1], overlay.OptionsButton);
        var noCorner = SceneSelectionProbeWindow.FindById<DependencyObject>(_preview, _prefix + ".Corner") is null &&
                       SceneSelectionProbeWindow.FindById<DependencyObject>(_preview, _prefix + ".Wireframe") is null;
        var strangers = overlay.Children.Count(child =>
            !ReferenceEquals(child, overlay.StatisticsStrip) && !ReferenceEquals(child, overlay.ControlsHelpStrip) &&
            !ReferenceEquals(child, _preview.View) && !ReferenceEquals(child, _preview.Map));
        var rowShown = row is { Visibility: Visibility.Visible };
        _check("picture-layout-absent-without-opt-in",
            !_preview.CommandsOnPicture && toggleInRow && cameraInRow && overlaysLast && noCorner && strangers == 0 &&
            rowShown && _preview.RenderControls.HoldsCommands,
            new JsonObject
            {
                ["commandsOnPicture"] = _preview.CommandsOnPicture, ["wireframeInRow"] = toggleInRow,
                ["cameraInRow"] = cameraInRow, ["overlaysLastInRow"] = overlaysLast, ["noCornerIdentity"] = noCorner,
                ["otherStageChildren"] = strangers, ["rowShown"] = rowShown,
                ["renderControlsHoldCommands"] = _preview.RenderControls.HoldsCommands
            });
    }

    /// <summary>Makes the host's opt-in calls, the ones an application makes, in order.</summary>
    internal void MoveOntoPicture()
    {
        _preview.MoveCommandsOntoPicture();
        _pane.Capture = _preview.RenderControls.DetachCaptureCommand();
        _pane.Camera = _preview.DetachCameraControls();
        _wireframe.Attach();
    }

    /// <summary>
    ///     Checks the commands' new places and identities, and that repeating every opt-in call changes nothing.
    /// </summary>
    internal void CheckCommands()
    {
        var overlay = _preview.Overlay;
        var corner = Corner();
        var row = Row();
        var first = corner is { Children.Count: 2 } ? corner.Children[0] : null;
        var toggleIdentified = first is ToggleButton &&
                               AutomationProperties.GetAutomationId(first) == _prefix + ".Wireframe" &&
                               !string.IsNullOrWhiteSpace(AutomationProperties.GetName(first));
        var overlaysLast = corner is { Children.Count: 2 } &&
                           ReferenceEquals(corner.Children[1], overlay.OptionsButton) &&
                           AutomationProperties.GetAutomationId(overlay.OptionsButton) == _prefix + ".Overlays";
        var rowIdentityGone =
            SceneSelectionProbeWindow.FindById<DependencyObject>(_preview, RowWireframeId) is null;
        // Tab order and the automation tree follow the stage's children: Statistics strip, commands, viewport.
        var cornerIndex = corner is null ? -1 : overlay.Children.IndexOf(corner);
        var order = overlay.Children.IndexOf(overlay.StatisticsStrip) == 0 && cornerIndex == 1 &&
                    overlay.Children.IndexOf(_preview.View) == 2;
        var rowKeeps = row is { Children.Count: 3 } && ReferenceEquals(row.Children[0], _preview.ViewMode) &&
                       ReferenceEquals(row.Children[1], _preview.SceneSelector) &&
                       ReferenceEquals(row.Children[2], _preview.RenderControls);
        var renderEmpty = !_preview.RenderControls.HoldsCommands &&
                          _preview.RenderControls.Visibility == Visibility.Collapsed;
        _preview.MoveCommandsOntoPicture();
        var repeated = ReferenceEquals(Find<Panel>(_preview, _prefix + ".Corner"), corner) &&
                       corner is { Children.Count: 2 } &&
                       ReferenceEquals(_preview.DetachCameraControls(), _preview.CameraControls) &&
                       ReferenceEquals(_preview.RenderControls.DetachCaptureCommand(), _pane.Capture) &&
                       ReferenceEquals(_preview.RenderControls.DetachWireframeToggle(), first);
        _check("picture-layout-commands-on-picture",
            _preview.CommandsOnPicture && toggleIdentified && overlaysLast && rowIdentityGone && order && rowKeeps &&
            renderEmpty && repeated,
            new JsonObject
            {
                ["commandsOnPicture"] = _preview.CommandsOnPicture, ["cornerFound"] = corner is not null,
                ["wireframeIdentified"] = toggleIdentified, ["overlaysLastInCorner"] = overlaysLast,
                ["rowWireframeIdentityGone"] = rowIdentityGone, ["cornerStageIndex"] = cornerIndex,
                ["stageChildOrder"] = order, ["rowKeepsSelectorsAndRenderControls"] = rowKeeps,
                ["renderControlsEmptyAndCollapsed"] = renderEmpty, ["repeatedCallsChangeNothing"] = repeated
            });
    }

    /// <summary>
    ///     Checks the render pane: the Save image command under Capture, the camera commands under Camera, no Output
    ///     section without output content, and headings that follow the window's language.
    /// </summary>
    /// <returns>Completion in English.</returns>
    internal async Task CheckPaneAsync()
    {
        var capture = Section(SectionNames[0]);
        var camera = Section(SectionNames[1]);
        var output = Section(SectionNames[2]);
        var captureHolds = capture is not null && SceneSelectionProbeWindow.IsShown(capture) &&
                           SceneSelectionProbeWindow.FindById<SplitButton>(capture, "SceneRender.SaveImage") is not null;
        var cameraHolds = camera is not null && SceneSelectionProbeWindow.IsShown(camera) &&
                          SceneSelectionProbeWindow.IsWithin(_preview.CameraControls, camera);
        var outputCollapsed = output is { Visibility: Visibility.Collapsed };
        var reasonHidden = Find<TextBlock>(_pane, "SceneRender.Unavailable") is { Visibility: Visibility.Collapsed };
        var identified = AutomationProperties.GetAutomationId(_pane) == PaneId;
        var headings = new JsonArray();
        var named = true;
        foreach (var language in new[] { DisplayLanguage.PseudoLanguage, English })
        {
            _language.SetLanguage(language);
            await _settle();
            var strings = SharedStrings.Create(_language.Culture, _language.IsPseudoLocalized);
            foreach (var name in SectionNames)
            {
                var expected = strings.GetString("SceneRender.Section." + name);
                var shown = Find<TextBlock>(_pane, PaneId + "." + name + ".Heading")?.Text;
                named &= !string.IsNullOrWhiteSpace(expected) && shown == expected;
                headings.Add(new JsonObject
                {
                    ["language"] = language, ["section"] = name, ["expected"] = expected, ["shown"] = shown
                });
            }
        }

        _pane.UnavailableReason = "probe reason";
        await _settle();
        var reason = Find<TextBlock>(_pane, "SceneRender.Unavailable");
        var replaced = reason is { Visibility: Visibility.Visible, Text: "probe reason" } &&
                       capture is { Visibility: Visibility.Visible } &&
                       SceneSelectionProbeWindow.FindById<SplitButton>(_pane, "SceneRender.SaveImage") is { } save &&
                       !SceneSelectionProbeWindow.IsShown(save) && camera is { Visibility: Visibility.Visible };
        _pane.UnavailableReason = null;
        await _settle();
        var restored = capture is not null &&
                       SceneSelectionProbeWindow.FindById<SplitButton>(capture, "SceneRender.SaveImage") is { } shownSave &&
                       SceneSelectionProbeWindow.IsShown(shownSave);
        _check("picture-layout-pane-holds-capture-and-camera",
            identified && captureHolds && cameraHolds && outputCollapsed && reasonHidden && named && replaced &&
            restored,
            new JsonObject
            {
                ["paneIdentified"] = identified, ["captureHoldsSaveImage"] = captureHolds,
                ["cameraHoldsCameraControls"] = cameraHolds, ["outputCollapsed"] = outputCollapsed,
                ["reasonHiddenWithoutReason"] = reasonHidden, ["headings"] = headings,
                ["reasonReplacesCapture"] = replaced, ["captureRestored"] = restored
            });
    }

    /// <summary>
    ///     Checks at 420 x 420 and 320 x 240 that the commands lie below the Statistics strip, 8 DIP inside the
    ///     viewport's right edge and apart from both strips: with the strip shown, expanded and hidden.
    /// </summary>
    /// <returns>Completion at 420 x 420 with the Statistics strip shown and collapsed.</returns>
    internal async Task CheckCornerAsync()
    {
        var overlay = _preview.Overlay;
        var samples = new JsonArray();
        var passed = true;
        foreach (var (width, height) in Sizes)
        {
            var sized = await _setStageSize(width, height);
            foreach (var state in new[] { "shown", "expanded", "hidden" })
            {
                overlay.StatisticsStrip.IsExpanded = state == "expanded";
                _preview.ShowStatistics = state != "hidden";
                await _settle();
                var (holds, sample) = ReadCorner();
                sample["state"] = state;
                sample["sized"] = sized;
                passed &= sized && holds;
                samples.Add(sample);
            }

            overlay.StatisticsStrip.IsExpanded = false;
            _preview.ShowStatistics = true;
        }

        await _setStageSize(Sizes[0].Width, Sizes[0].Height);
        _check("picture-layout-corner-below-statistics", passed, new JsonObject { ["samples"] = samples });
    }

    /// <summary>
    ///     Checks the row above the viewport for the fixture shown: it takes room exactly while one of the commands
    ///     left in it is shown, and without it the picture starts at the preview's top edge.
    /// </summary>
    /// <param name="selectorsShown">Whether the fixture shows a scene or view mode selector.</param>
    /// <param name="state">The fixture's name in the check's name.</param>
    /// <returns>Completion after one settle.</returns>
    internal async Task CheckRowAsync(bool selectorsShown, string state)
    {
        await _settle();
        var row = Row();
        var anyShown = row is not null && row.Children.Any(static child => child.Visibility == Visibility.Visible);
        var rowVisible = row is { Visibility: Visibility.Visible };
        var stageTop = Bounds(_preview.Overlay).Y;
        var rowHeight = rowVisible ? row!.ActualHeight : 0;
        // The row keeps 8 DIP between itself and the picture; a collapsed row takes neither height nor margin.
        var expectedTop = rowVisible ? rowHeight + Margin : 0;
        _check("picture-layout-row-" + state,
            row is not null && anyShown == selectorsShown && rowVisible == anyShown &&
            Close(stageTop, expectedTop) && (!rowVisible || rowHeight > 0),
            new JsonObject
            {
                ["selectorsExpected"] = selectorsShown, ["commandShownInRow"] = anyShown, ["rowVisible"] = rowVisible,
                ["rowHeight"] = rowHeight, ["stageTop"] = stageTop, ["expectedStageTop"] = expectedTop
            });
    }

    /// <summary>
    ///     Switches to the derived map and back, checking that the on-picture commands hide with the camera commands,
    ///     that the pane's Camera section hides with them and that nothing but the map shows in the stage.
    /// </summary>
    /// <returns>Completion after the scene presents again.</returns>
    internal async Task CheckMapAsync()
    {
        var overlay = _preview.Overlay;
        var corner = Corner();
        var offered = _preview.ViewMode.Visibility == Visibility.Visible;
        _preview.ViewMode.SelectedIndex = 1;
        var entered = await SceneSelectionProbeWindow.WaitUntilAsync(() =>
            _preview.Map.Visibility == Visibility.Visible && _preview.View.Visibility == Visibility.Collapsed);
        await _settle();
        var cornerHidden = corner is { Visibility: Visibility.Collapsed };
        var covers = overlay.Children.OfType<FrameworkElement>().Count(child =>
            !ReferenceEquals(child, _preview.Map) && SceneSelectionProbeWindow.IsShown(child));
        var cameraSectionHidden = Section(SectionNames[1]) is { Visibility: Visibility.Collapsed };
        _preview.ViewMode.SelectedIndex = 0;
        var returned = await SceneSelectionProbeWindow.WaitUntilAsync(() =>
                           _preview.View.Visibility == Visibility.Visible &&
                           _preview.Map.Visibility == Visibility.Collapsed) &&
                       await SceneSelectionProbeWindow.WaitUntilAsync(() =>
                           _preview.View.Snapshot is { State: NativeSceneViewState.Presented, CanCapture: true });
        await _settle();
        var restored = corner is not null && SceneSelectionProbeWindow.IsShown(corner) &&
                       Section(SectionNames[1]) is { Visibility: Visibility.Visible };
        _check("picture-layout-map-hides-commands",
            offered && entered && cornerHidden && covers == 0 && cameraSectionHidden && returned && restored,
            new JsonObject
            {
                ["mapOffered"] = offered, ["entered"] = entered, ["cornerHidden"] = cornerHidden,
                ["shownStageChildrenBesideMap"] = covers, ["cameraSectionHidden"] = cameraSectionHidden,
                ["returned"] = returned, ["restored"] = restored
            });
    }

    /// <summary>Checks that the render controls report a changed wireframe setting once per change.</summary>
    /// <returns>Completion with the wireframe setting as it was.</returns>
    internal Task CheckWireframeChangedAsync() => _wireframe.CheckAsync(
        Corner() is { Children.Count: > 0 } corner ? corner.Children[0] as ToggleButton : null);

    /// <summary>Tests whether a control is one of the commands the preview placed on the picture.</summary>
    /// <param name="control">The control.</param>
    /// <returns>True when the commands are on the picture and the control lies in their panel.</returns>
    internal bool IsOnPictureCommand(DependencyObject control)
    {
        return _preview.CommandsOnPicture && Corner() is { } corner &&
               SceneSelectionProbeWindow.IsWithin(control, corner);
    }

    /// <summary>Reads where the on-picture commands lie against the rule.</summary>
    /// <returns>
    ///     Whether the rule holds, with the record. Before the opt-in the rule is that no such panel exists; after
    ///     it, the shown panel lies 8 DIP below the Statistics strip (8 DIP below the viewport's top edge while that
    ///     strip is hidden), 8 DIP inside the viewport's right edge, inside the viewport, off the Statistics strip
    ///     and at least 8 DIP above the controls help strip, with both its commands shown inside it.
    /// </returns>
    internal (bool Holds, JsonObject Detail) ReadCorner()
    {
        var overlay = _preview.Overlay;
        var corner = Corner();
        if (!_preview.CommandsOnPicture)
        {
            return (corner is null,
                new JsonObject { ["commandsOnPicture"] = false, ["cornerFound"] = corner is not null });
        }

        if (corner is null || !SceneSelectionProbeWindow.IsShown(corner))
        {
            return (false, new JsonObject { ["commandsOnPicture"] = true, ["cornerShown"] = false });
        }

        var stage = Bounds(overlay);
        var bounds = Bounds(corner);
        var statistics = ShownBounds(overlay.StatisticsStrip);
        var help = ShownBounds(overlay.ControlsHelpStrip);
        var expectedTop = stage.Y + (statistics?.Height ?? 0) + Margin;
        var expectedRight = stage.X + stage.Width - Margin;
        var bottom = bounds.Y + bounds.Height;
        var top = Close(bounds.Y, expectedTop);
        var right = Close(bounds.X + bounds.Width, expectedRight);
        var inside = bounds.X >= stage.X - Rounding && bottom <= stage.Y + stage.Height + Rounding;
        var offStatistics = statistics is not { } upper || !SceneSelectionProbeWindow.Intersects(bounds, upper);
        var aboveHelp = help is not { } lower || bottom <= lower.Y - Margin + Rounding;
        var commands = corner.Children.OfType<FrameworkElement>().ToArray();
        var commandsShown = commands.Length == 2 && Array.TrueForAll(commands, command =>
            SceneSelectionProbeWindow.IsShown(command) && Within(Bounds(command), bounds));
        return (top && right && inside && offStatistics && aboveHelp && commandsShown, new JsonObject
        {
            ["commandsOnPicture"] = true, ["cornerShown"] = true, ["x"] = bounds.X, ["y"] = bounds.Y,
            ["width"] = bounds.Width, ["height"] = bounds.Height, ["expectedTop"] = expectedTop,
            ["expectedRight"] = expectedRight, ["statisticsHeight"] = statistics?.Height,
            ["controlsHelpTop"] = help?.Y, ["topHolds"] = top, ["rightHolds"] = right, ["insideStage"] = inside,
            ["offStatistics"] = offStatistics, ["aboveControlsHelp"] = aboveHelp, ["commandsShown"] = commandsShown
        });
    }

    /// <summary>Tests whether two positions agree within one DIP.</summary>
    /// <param name="first">The first position.</param>
    /// <param name="second">The second position.</param>
    /// <returns>True when they differ by at most one DIP.</returns>
    private static bool Close(double first, double second)
    {
        return Math.Abs(first - second) <= Rounding;
    }

    /// <summary>Tests whether one rectangle lies inside another, within one DIP.</summary>
    /// <param name="inner">The inner rectangle.</param>
    /// <param name="outer">The outer rectangle.</param>
    /// <returns>True when no edge of the inner one lies more than one DIP outside the outer one.</returns>
    private static bool Within(Rect inner, Rect outer)
    {
        return inner.X >= outer.X - Rounding && inner.Y >= outer.Y - Rounding &&
               inner.X + inner.Width <= outer.X + outer.Width + Rounding &&
               inner.Y + inner.Height <= outer.Y + outer.Height + Rounding;
    }

    /// <summary>Finds an element by automation identity, also when the element is not shown.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="root">The subtree's root.</param>
    /// <param name="automationId">The identity.</param>
    /// <returns>The element, or null.</returns>
    private static T? Find<T>(DependencyObject root, string automationId) where T : DependencyObject
    {
        return SceneSelectionProbeWindow.FindById<T>(root, automationId);
    }

    /// <summary>Gets the row above the viewport, which always holds the scene selector.</summary>
    /// <returns>The row, or null before the preview is mounted.</returns>
    private Panel? Row()
    {
        return VisualTreeHelper.GetParent(_preview.SceneSelector) as Panel;
    }

    /// <summary>Gets the panel that holds the on-picture commands, by its automation identity.</summary>
    /// <returns>The panel, or null before the opt-in.</returns>
    private Panel? Corner()
    {
        return _corner ??= Find<Panel>(_preview, _prefix + ".Corner");
    }

    /// <summary>Gets one section of the render pane by its automation identity.</summary>
    /// <param name="name">Capture, Camera or Output.</param>
    /// <returns>The section's panel, or null.</returns>
    private StackPanel? Section(string name)
    {
        return Find<StackPanel>(_pane, PaneId + "." + name);
    }

    /// <summary>Gets an element's bounds in the preview's coordinates.</summary>
    /// <param name="element">A shown element.</param>
    /// <returns>The bounds.</returns>
    private Rect Bounds(FrameworkElement element)
    {
        return element.TransformToVisual(_preview)
            .TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    }

    /// <summary>Gets a shown element's bounds in the preview's coordinates.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The bounds, or null while the element is not shown.</returns>
    private Rect? ShownBounds(FrameworkElement element)
    {
        return SceneSelectionProbeWindow.IsShown(element) ? Bounds(element) : null;
    }
}
