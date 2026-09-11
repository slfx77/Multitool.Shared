using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Composes two actual native camera views with measured input evidence and mounted window-owned cleanup.</summary>
internal sealed class SceneCameraGalleryWindow : Window, IAsyncDisposable
{
    private readonly ApplicationShell _shell = new();
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, Height = 108, FontSize = 10 };
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneCameraGalleryObservation _observations = new();
    private readonly Direct3D12Graphics _graphics;
    private readonly WindowChrome _chrome;
    private readonly WindowLifetime _lifetime;
    private readonly SceneCameraGallerySlot _a;
    private readonly SceneCameraGallerySlot _b;
    private readonly SceneInspectionGalleryFixture? _inspection;
    private readonly List<Exception> _failures = [];
    private Dictionary<string, object>? _aBaseline;
    private Dictionary<string, object>? _bBaseline;
    private string? _caseSlot;
    private bool _allowSampling;
    private bool _closing;
    private bool _nativeReleased;
    private int _invariantChecks;

    /// <summary>Registers pre-close retirement before either source factory or native renderer starts.</summary>
    /// <param name="tracePath">Fresh actual evidence file, never an existing result.</param>
    internal SceneCameraGalleryWindow(string tracePath) : this(tracePath, inspection: false) { }

    /// <summary>Optionally composes the fixed inspection fixture around the same source, panel and window owners.</summary>
    /// <param name="tracePath">Fresh actual evidence file.</param>
    /// <param name="inspection">Whether to expose the separately opted-in inspection scenarios.</param>
    internal SceneCameraGalleryWindow(string tracePath, bool inspection)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(_trace.Write))
        {
            // Records the fence-wait and swap-chain reallocation boundaries that are otherwise untraced
            // between a layout callback and surface-resized. Off for acceptance runs.
            VerboseTrace = App.IsEnabled("MULTITOOL_GALLERY_VERBOSE_TRACE"),
        };
        _shell.Title = inspection ? "Native scene inspection gallery" : "Native scene camera gallery";
        Content = _shell;
        _chrome = new WindowChrome(this, _shell);
        _lifetime = new WindowLifetime(this, _shell, ReleaseOwnersAsync, ReportFailure);
        Title = _shell.Title;
        AppWindow.Resize(new SizeInt32(1220, 930));
        _a = new SceneCameraGallerySlot("A", !inspection, _graphics, _trace, _observations, ReportFailure, OnObserved);
        _b = new SceneCameraGallerySlot("B", false, _graphics, _trace, _observations, ReportFailure, OnObserved);
        if (inspection) _inspection = new SceneInspectionGalleryFixture(_a, _b, _trace, _observations, ReportFailure);
        BuildWorkspace();
        _shell.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Places independent real panels side by side, with commands and read/close outside hide/unmount targets.</summary>
    private void BuildWorkspace()
    {
        var panels = new Grid { ColumnSpacing = 16 };
        panels.ColumnDefinitions.Add(new ColumnDefinition()); panels.ColumnDefinitions.Add(new ColumnDefinition());
        panels.Children.Add(BuildSlot(_a));
        var second = BuildSlot(_b); Grid.SetColumn(second, 1); panels.Children.Add(second);
        var root = new Grid { Padding = new Thickness(16), RowSpacing = 10 };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(new ScrollViewer { Content = panels, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
        var footer = new StackPanel { Spacing = 8 };
        if (_inspection is not null)
        {
            var scenarios = new StackPanel { Spacing = 4 };
            StackPanel? row = null;
            var index = 0;
            foreach (var command in _inspection.Commands)
            {
                if (index++ % 7 == 0)
                {
                    row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                    scenarios.Children.Add(row);
                }
                AddCommand(row!, command.Key, "Inspection." + command.Key, command.Value);
            }
            footer.Children.Add(new Expander { Header = "Inspection scenarios", Content = scenarios, IsExpanded = true });
        }
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(commands, "Read actual state", "Read", ReadState);
        AddCommand(commands, "End invariant case", "EndCase", EndCase);
        AddCommand(commands, "Close while mounted", "Close", () => _ = _lifetime.CloseAsync());
        footer.Children.Add(commands); footer.Children.Add(_state);
        AutomationProperties.SetAutomationId(_state, "SceneCameraGallery.State");
        Grid.SetRow(footer, 1); root.Children.Add(footer);
        _shell.Workspace = root;
    }

    /// <summary>Adds fixed-ID explicit camera/lifecycle controls beneath one actual panel.</summary>
    /// <param name="slot">The independently owned addressed source/view.</param>
    /// <returns>Shared-styled native controls for this slot.</returns>
    private Border BuildSlot(SceneCameraGallerySlot slot)
    {
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new TextBlock { Text = slot.Name + (slot.Perspective ? " — Perspective" : " — Orthographic"), FontSize = 18 });
        content.Children.Add(slot.Host);
        var camera = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddSlotCommand(camera, slot, "Reset", "Reset", slot.ResetCamera);
        AddSlotCommand(camera, slot, "Bind", "Bind", slot.Bind);
        AddSlotCommand(camera, slot, "External camera", "External", slot.ExternalCamera);
        var playback = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddSlotCommand(playback, slot, "Play 9s clip", "Play", () =>
        {
            if (!slot.View.Play(0, 9, true)) throw new InvalidOperationException("The actual view rejected Play.");
        });
        AddSlotCommand(playback, slot, "Pause", "Pause", slot.View.Pause);
        AddSlotCommand(playback, slot, "Stop", "Stop", () =>
        {
            if (!slot.View.Stop()) throw new InvalidOperationException("The actual view rejected Stop.");
        });
        AddSlotCommand(playback, slot, "Rest", "Rest", () =>
        {
            if (!slot.View.SampleRest()) throw new InvalidOperationException("The actual view rejected rest sampling.");
        });
        var cases = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddCommand(cases, "Begin camera case", slot.Name + ".CameraCase", () => BeginCase(slot, false));
        AddCommand(cases, "Begin playing case", slot.Name + ".PlaybackCase", () => BeginCase(slot, true));
        content.Children.Add(camera); content.Children.Add(playback); content.Children.Add(cases);
        var lifecycle = new StackPanel { Spacing = 6 };
        var source = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddSlotCommand(source, slot, "Replace", "Replace", slot.Replace);
        AddSlotCommand(source, slot, "Cancel source", "CancelSource", slot.CancelSource);
        AddSlotCommand(source, slot, "Queued cancel/rebind", "QueuedCancel", slot.RebindAfterQueuedCancellation);
        var layout = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddSlotCommand(layout, slot, "Hide/show", "Hide", slot.ToggleVisibility);
        AddSlotCommand(layout, slot, "Leave/return", "Active", slot.ToggleActivity);
        AddSlotCommand(layout, slot, "Resize", "Size", slot.ToggleSize);
        AddSlotCommand(layout, slot, "Unmount/remount", "Mount", slot.ToggleMount);
        var capture = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddSlotCommand(capture, slot, "Cancel capture", "CaptureCancel", slot.ReleaseCapture);
        AddSlotCommand(capture, slot, "Dispose input", "DisposeInput", () => slot.Input.Dispose());
        var callbacks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddSlotCommand(callbacks, slot, "On loss: appearance", "ReenterAppearance", () => slot.ArmCaptureAction("appearance"));
        AddSlotCommand(callbacks, slot, "On loss: replace", "ReenterReplace", () => slot.ArmCaptureAction("replace"));
        AddSlotCommand(callbacks, slot, "On loss: throw", "ThrowCapture", () => slot.ArmCaptureAction("throw"));
        lifecycle.Children.Add(source); lifecycle.Children.Add(layout); lifecycle.Children.Add(capture); lifecycle.Children.Add(callbacks);
        var expander = new Expander { Header = "Source / capture diagnostics", Content = lifecycle, IsExpanded = true };
        AutomationProperties.SetAutomationId(expander, "SceneCameraGallery." + slot.Name + ".Diagnostics");
        content.Children.Add(expander);
        return new Border { Child = content, Style = (Style)Application.Current.Resources["MultitoolCardBorderStyle"], Padding = new Thickness(10) };
    }

    /// <summary>Ends explicit camera-only invariants before a command intentionally changes its source or policy.</summary>
    /// <param name="panel">Native command row.</param>
    /// <param name="slot">Addressed view owner.</param>
    /// <param name="caption">Development label.</param>
    /// <param name="id">Stable per-slot suffix.</param>
    /// <param name="action">Actual public command or explicitly tracked source operation starter.</param>
    private void AddSlotCommand(Panel panel, SceneCameraGallerySlot slot, string caption, string id, Action action) =>
        AddCommand(panel, caption, slot.Name + "." + id, () => { EndCase(); action(); });

    /// <summary>Retains actual command errors in the fixture ledger instead of relying on swallowed callback assertions.</summary>
    /// <param name="panel">Native command row.</param>
    /// <param name="caption">Development button label.</param>
    /// <param name="id">Stable automation suffix.</param>
    /// <param name="action">Actual operation.</param>
    private void AddCommand(Panel panel, string caption, string id, Action action)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "SceneCameraGallery." + id);
        button.Click += (_, _) =>
        {
            if (_closing) return;
            try
            {
                _trace.Write("command-entered", new JsonObject { ["command"] = id });
                action();
                _trace.Write("command-returned", new JsonObject { ["command"] = id });
                ReadState();
            }
            catch (Exception failure) { ReportFailure(failure); }
        };
        panel.Children.Add(button);
    }

    /// <summary>Captures actual references for independent addressed-view and untouched-sibling invariants.</summary>
    /// <param name="slot">View whose actual mouse input may change camera.</param>
    /// <param name="allowSampling">Whether the existing production playback clock may advance the addressed view.</param>
    private void BeginCase(SceneCameraGallerySlot slot, bool allowSampling)
    {
        EndCase();
        if (_a.View.Snapshot.State != Slfx77.Multitool.WinUI.Direct3D12.Scenes.NativeSceneViewState.Presented ||
            _b.View.Snapshot.State != Slfx77.Multitool.WinUI.Direct3D12.Scenes.NativeSceneViewState.Presented)
            throw new InvalidOperationException("Both actual native views must have acknowledged a frame before the case.");
        var sibling = ReferenceEquals(slot, _a) ? _b : _a;
        if (sibling.View.Snapshot.IsPlaying || slot.View.Snapshot.IsPlaying != allowSampling)
            throw new InvalidOperationException("The camera case requires its declared actual play state and a paused sibling.");
        _caseSlot = slot.Name; _allowSampling = allowSampling;
        _aBaseline = SceneCameraGalleryObservation.Invariants(_a.View, slot != _a, slot != _a || !allowSampling);
        _bBaseline = SceneCameraGalleryObservation.Invariants(_b.View, slot != _b, slot != _b || !allowSampling);
        _trace.Write("invariant-case-begin", new JsonObject { ["slot"] = slot.Name, ["allowSampling"] = allowSampling,
            ["A"] = _a.State(), ["B"] = _b.State(), ["comparison"] = "Retained actual references and exact scalar values in-process." });
    }

    /// <summary>Checks the same retained references after actual mouse processing or queued native presentation.</summary>
    private void CheckInvariants()
    {
        if (_caseSlot is null || _aBaseline is null || _bBaseline is null) return;
        SceneCameraGalleryObservation.RequireSame(_aBaseline,
            SceneCameraGalleryObservation.Invariants(_a.View, _caseSlot != "A", _caseSlot != "A" || !_allowSampling));
        SceneCameraGalleryObservation.RequireSame(_bBaseline,
            SceneCameraGalleryObservation.Invariants(_b.View, _caseSlot != "B", _caseSlot != "B" || !_allowSampling));
        _invariantChecks++;
    }

    /// <summary>Completes a declared camera invariant interval before intentional lifecycle or source changes.</summary>
    private void EndCase()
    {
        CheckInvariants();
        if (_caseSlot is not null) _trace.Write("invariant-case-end", new JsonObject { ["slot"] = _caseSlot, ["checks"] = _invariantChecks });
        _caseSlot = null; _aBaseline = null; _bBaseline = null;
    }

    /// <summary>Runs decisive checks outside contained production notifications and retains failures in the owned ledger.</summary>
    private void OnObserved()
    {
        if (_closing) return;
        try { CheckInvariants(); }
        catch (Exception failure) { _caseSlot = null; _aBaseline = null; _bBaseline = null; ReportFailure(failure); }
    }

    /// <summary>Publishes fresh actual state through an always-visible native automation peer and trace record.</summary>
    private void ReadState()
    {
        CheckInvariants();
        var state = new JsonObject { ["protocol"] = _inspection is null ? "native-camera-gallery-v1" : "native-inspection-gallery-v1", ["A"] = _a.State(), ["B"] = _b.State(),
            ["caseSlot"] = _caseSlot, ["allowSampling"] = _allowSampling, ["invariantChecks"] = _invariantChecks,
            ["failures"] = _failures.Count, ["traceFailures"] = _trace.FailureCount, ["leases"] = _graphics.LeaseCount,
            ["nativeReleased"] = _nativeReleased, ["closing"] = _closing };
        if (_inspection is not null) state["inspection"] = _inspection.State();
        state["geometry"] = new JsonObject { ["A"] = PanelGeometry(_a), ["B"] = PanelGeometry(_b) };
        _state.Text = state.ToJsonString();
        _trace.Write("state", state);
    }

    /// <summary>Reports one slot's actual swap-chain panel rectangle in physical screen pixels.</summary>
    /// <param name="slot">Slot whose mounted native panel is measured.</param>
    /// <returns>Screen rectangle and scale, or explicit nulls when no panel is currently mounted.</returns>
    /// <remarks>A SwapChainPanel exposes no automation element, so a driver cannot locate it through UI
    /// Automation. Reporting it here lets an external runner convert the frozen profile's world-space click
    /// points into exact pixels instead of guessing from neighbouring controls. Development diagnostics only.</remarks>
    private JsonObject PanelGeometry(SceneCameraGallerySlot slot)
    {
        var empty = new JsonObject { ["mounted"] = false };
        if (slot.Host.Child is not Slfx77.Multitool.WinUI.Direct3D12.Scenes.NativeSceneView view
            || view.Content is not Slfx77.Multitool.WinUI.Rendering.NativeViewport viewport) return empty;
        var panel = viewport.Panel;
        if (panel.XamlRoot is null || panel.ActualWidth <= 0 || panel.ActualHeight <= 0) return empty;
        var scale = panel.XamlRoot.RasterizationScale;
        var origin = panel.TransformToVisual(null).TransformPoint(new Windows.Foundation.Point(0, 0));
        var client = new NativeGalleryPoint { X = 0, Y = 0 };
        if (!NativeGalleryWindow.ClientToScreen(
                WinRT.Interop.WindowNative.GetWindowHandle(this), ref client)) return empty;
        return new JsonObject
        {
            ["mounted"] = true, ["scale"] = scale,
            ["widthDip"] = panel.ActualWidth, ["heightDip"] = panel.ActualHeight,
            ["x"] = client.X + (origin.X * scale), ["y"] = client.Y + (origin.Y * scale),
            ["width"] = panel.ActualWidth * scale, ["height"] = panel.ActualHeight * scale,
        };
    }

    /// <summary>Retains actual evidence failures without making an assertion inside a swallowed subscriber decisive.</summary>
    /// <param name="failure">Observed real exception.</param>
    private void ReportFailure(Exception failure)
    {
        _failures.Add(failure);
        _trace.Write("failure", new JsonObject { ["exception"] = failure.ToString() });
    }

    /// <summary>Starts both independently owned real sources after the native shell is mounted.</summary>
    /// <param name="sender">Owned shell.</param>
    /// <param name="args">Actual Loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _shell.Loaded -= OnLoaded;
        try { _a.Replace(); _b.Replace(); }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Drains both views independently while mounted and retains graphics if either native prerequisite remains uncertain.</summary>
    /// <returns>Completion of all actual source/input/native owner retirement.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _caseSlot = null; _aBaseline = null; _bBaseline = null;
        var failures = new List<Exception>();
        try { _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _shell.XamlRoot is not null,
            ["A"] = _a.State(), ["B"] = _b.State() }); }
        catch (Exception failure) { failures.Add(failure); }
        _shell.Loaded -= OnLoaded;
        try { _inspection?.PrepareClose(); } catch (Exception failure) { failures.Add(failure); }
        Task first;
        try { first = _a.DisposeAsync().AsTask(); } catch (Exception failure) { first = Task.FromException(failure); }
        Task second;
        try { second = _b.DisposeAsync().AsTask(); } catch (Exception failure) { second = Task.FromException(failure); }
        try { await first; } catch (Exception failure) { failures.Add(failure); }
        try { await second; } catch (Exception failure) { failures.Add(failure); }
        if (_a.ViewRetired && _b.ViewRetired)
            try { _graphics.Dispose(); _nativeReleased = true; } catch (Exception failure) { failures.Add(failure); }
        _inspection?.RecordClosed(_nativeReleased);
        try { _chrome.Dispose(); } catch (Exception failure) { failures.Add(failure); }
        try { ReadState(); } catch (Exception failure) { failures.Add(failure); }
        _trace.Write("shutdown-drained", new JsonObject { ["nativeReleased"] = _nativeReleased, ["leases"] = _graphics.LeaseCount,
            ["failures"] = failures.Count, ["pendingOperations"] = _a.PendingOperations + _b.PendingOperations,
            ["allSourcesReleased"] = _a.AllSourcesReleased && _b.AllSourcesReleased });
        if (failures.Count != 0) throw new AggregateException("Native camera gallery cleanup was incomplete.", failures);
    }

    /// <summary>Records actual closure only after the shared pre-close lifetime completes.</summary>
    /// <param name="sender">Owned window.</param>
    /// <param name="args">Actual native close event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["nativeReleased"] = _nativeReleased, ["failures"] = _failures.Count,
            ["traceFailures"] = _trace.FailureCount });
        _trace.Dispose();
    }

    /// <summary>Reuses the same mounted pre-close lifetime for explicit application retirement.</summary>
    /// <returns>The actual retained window shutdown task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
