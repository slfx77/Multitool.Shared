using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Rendering;
using Slfx77.Multitool.WinUI.Shell;
using Vortice.Mathematics;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Exercises real recorder abandonment and reuse of one retained device after all initial leases retire.</summary>
internal sealed class NativeViewportLifecycleProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly NativeViewportProbeGraphics _graphics;
    private readonly NativeViewport _left = new();
    private readonly NativeViewport _right = new();
    private readonly NativeViewportProbeRenderer _leftRenderer;
    private readonly NativeViewportProbeRenderer _rightRenderer;
    private readonly ContentControl _leftSlot = CreateSlot();
    private readonly ContentControl _rightSlot = CreateSlot();
    private readonly ContentControl _root = CreateSlot();
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, Height = 160 };
    private readonly RetiredResourceDisposal _originalCleanup = new();
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly WindowLifetime _lifetime;
    private NativeViewport? _replacement;
    private NativeViewportProbeRenderer? _replacementRenderer;
    private long _initialDevice;
    private long _leftFramesBeforeAbandon;
    private long _rightFramesAtFailure;
    private bool _abandonRequested;
    private bool _originalsRetired;
    private int _expectedAbandons;
    private int _failures;

    /// <summary>Creates two real native hosts and retains their common graphics owner through a later replacement host.</summary>
    /// <param name="tracePath">New local native JSON-lines evidence file, retained through ordinary closure.</param>
    internal NativeViewportLifecycleProbeWindow(string tracePath)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _graphics = new NativeViewportProbeGraphics(_trace);
        _leftRenderer = new NativeViewportProbeRenderer("left", new Color4(0.08f, 0.2f, 0.55f, 1f), _trace);
        _rightRenderer = new NativeViewportProbeRenderer("right", new Color4(0.5f, 0.12f, 0.08f, 1f), _trace);
        _originalCleanup.Add(_left, "initial left viewport");
        _originalCleanup.Add(_right, "initial right viewport");
        _cleanup.Add(_originalCleanup, "original viewports");
        _cleanup.Add(() => _replacement?.Dispose(), "replacement viewport");
        _cleanup.Add(_graphics, "retained native graphics owner", 1);
        Configure(_left, _leftRenderer, "Left");
        Configure(_right, _rightRenderer, "Right");
        _leftSlot.Content = _left;
        _rightSlot.Content = _right;
        var hosts = new Grid { ColumnSpacing = 16, MinHeight = 160 };
        hosts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hosts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hosts.Children.Add(_leftSlot);
        Grid.SetColumn(_rightSlot, 1);
        hosts.Children.Add(_rightSlot);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(buttons, "Abandon left frame", "Abandon", AbandonLeftFrame);
        AddCommand(buttons, "Retire originals", "RetireOriginals", RetireOriginals);
        AddCommand(buttons, "Reacquire device", "Reacquire", ReacquireDevice);
        AddCommand(buttons, "Read state", "Read", ReadState);
        AddCommand(buttons, "Close probe", "Close", RequestClose);
        var layout = new Grid { Padding = new Thickness(16), RowSpacing = 12 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(buttons);
        Grid.SetRow(hosts, 1); layout.Children.Add(hosts);
        Grid.SetRow(_state, 2); layout.Children.Add(_state);
        AutomationProperties.SetAutomationId(_state, "NativeViewportProbe.State");
        _root.Content = layout;
        Content = _root;
        Title = "Native viewport abandonment and retained-device probe";
        AppWindow.Resize(new SizeInt32(1100, 740));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Creates a stretched native host slot without introducing an additional renderer.</summary>
    /// <returns>A content host whose child receives the actual allocated dimensions.</returns>
    private static ContentControl CreateSlot() => new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };

    /// <summary>Transfers the real renderer to its native host using this window's one graphics owner.</summary>
    /// <param name="viewport">Actual shared native control, already retained by a cleanup owner.</param>
    /// <param name="renderer">The generated-color backend to transfer.</param>
    /// <param name="identity">Stable host identity used only for evidence and automation.</param>
    private void Configure(NativeViewport viewport, NativeViewportProbeRenderer renderer, string identity)
    {
        AutomationProperties.SetAutomationId(viewport, "NativeViewportProbe." + identity);
        AutomationProperties.SetName(viewport, "Native viewport " + identity);
        viewport.Failed += OnViewportFailed;
        viewport.Configure(_graphics.ForPanel(viewport.Panel, identity.ToLowerInvariant()), renderer);
    }

    /// <summary>Adds an explicit native command whose failure remains visible in the acceptance state.</summary>
    /// <param name="panel">Native command row.</param>
    /// <param name="caption">Visible button label.</param>
    /// <param name="identity">Stable command suffix.</param>
    /// <param name="execute">Synchronous owner-thread operation.</param>
    private void AddCommand(Panel panel, string caption, string identity, Action execute)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "NativeViewportProbe." + identity);
        button.Click += (_, _) =>
        {
            try { execute(); }
            catch (Exception exception) { ReportFailure(exception); }
        };
        panel.Children.Add(button);
    }

    /// <summary>Arms one failure only after both exact hosts have completed real native presentations.</summary>
    private void AbandonLeftFrame()
    {
        if (_abandonRequested || !_left.HasPresentedFrame || !_right.HasPresentedFrame ||
            !_left.IsMounted || !_right.IsMounted || _leftRenderer.PresentedFrames < 3 ||
            _rightRenderer.PresentedFrames < 3 || _graphics.LeaseCount != 2)
            throw new InvalidOperationException("Abandonment requires both original native hosts to be actively presented.");
        _initialDevice = _graphics.DeviceIdentity;
        _leftFramesBeforeAbandon = _leftRenderer.PresentedFrames;
        _leftRenderer.AbandonNextFrame();
        _abandonRequested = true;
        _trace.Write("abandon-requested", new JsonObject
        {
            ["device"] = _initialDevice, ["leftFrames"] = _leftFramesBeforeAbandon,
            ["rightFrames"] = _rightRenderer.PresentedFrames, ["leases"] = _graphics.LeaseCount
        });
    }

    /// <summary>Retires both original hosts independently while retaining the healthy zero-lease graphics owner.</summary>
    private void RetireOriginals()
    {
        if (_originalsRetired || _expectedAbandons != 1 || _rightRenderer.PresentedFrames < _rightFramesAtFailure + 3)
            throw new InvalidOperationException("The surviving host must present after the one expected abandonment before original retirement.");
        _originalCleanup.Dispose();
        _leftSlot.Content = null;
        _rightSlot.Content = null;
        _originalsRetired = true;
        _trace.Write("originals-retired", new JsonObject
        {
            ["device"] = _graphics.DeviceIdentity, ["leases"] = _graphics.LeaseCount,
            ["native"] = _graphics.ReadCurrentDeviceState(),
            ["leftFrames"] = _leftRenderer.PresentedFrames, ["rightFrames"] = _rightRenderer.PresentedFrames
        });
        ReadState();
    }

    /// <summary>Creates a new actual host after both original leases retire, using the retained graphics owner.</summary>
    private void ReacquireDevice()
    {
        if (!_originalsRetired || _graphics.LeaseCount != 0 || _graphics.DeviceIdentity != _initialDevice || _replacement is not null)
            throw new InvalidOperationException("Reacquisition requires the exact retained device with zero original leases and no prior replacement.");
        _replacementRenderer = new NativeViewportProbeRenderer("replacement", new Color4(0.5f, 0.12f, 0.08f, 1f), _trace);
        _replacement = new NativeViewport();
        Configure(_replacement, _replacementRenderer, "Replacement");
        _leftSlot.Content = _replacement;
        _trace.Write("replacement-mounted", new JsonObject { ["device"] = _graphics.DeviceIdentity });
    }

    /// <summary>Reads actual host/session and native device state; expected failure counts never imply presentation.</summary>
    private void ReadState()
    {
        var state = new JsonObject
        {
            ["device"] = _graphics.DeviceIdentity, ["leases"] = _graphics.LeaseCount,
            ["native"] = _graphics.ReadCurrentDeviceState(),
            ["fenceTarget"] = _graphics.LastSignaledFence, ["fenceCompleted"] = _graphics.LastCompletedFence,
            ["left"] = HostState(_left, _leftRenderer), ["right"] = HostState(_right, _rightRenderer),
            ["replacement"] = _replacement is null || _replacementRenderer is null ? null : HostState(_replacement, _replacementRenderer),
            ["abandonRequested"] = _abandonRequested, ["expectedAbandons"] = _expectedAbandons,
            ["leftFramesBeforeAbandon"] = _leftFramesBeforeAbandon, ["rightFramesAtFailure"] = _rightFramesAtFailure,
            ["originalsRetired"] = _originalsRetired, ["failures"] = _failures,
            ["traceFailures"] = _trace.FailureCount, ["mountedRoot"] = _root.XamlRoot is not null
        };
        _state.Text = state.ToJsonString();
        _trace.Write("state", state);
    }

    /// <summary>Captures one exact native host's actual successful presentations and retained cleanup state.</summary>
    /// <param name="viewport">Original or replacement control.</param>
    /// <param name="renderer">Its exclusively owned generated-color renderer.</param>
    /// <returns>Owned fields read from current native ownership and presentation state.</returns>
    private static JsonObject HostState(NativeViewport viewport, NativeViewportProbeRenderer renderer) => new()
    {
        ["mounted"] = viewport.IsMounted, ["presented"] = viewport.HasPresentedFrame,
        ["frames"] = renderer.PresentedFrames, ["generation"] = viewport.Session?.Generation,
        ["surface"] = (viewport.Session?.Surface as Direct3D12Surface)?.Identity,
        ["retired"] = viewport.Session?.IsRetired, ["cleanupPending"] = viewport.Session?.CleanupPending,
        ["retirementPending"] = viewport.Session?.RetirementPending
    };

    /// <summary>Accepts only the exact deliberately thrown renderer exception after successful surface retirement.</summary>
    /// <param name="sender">Actual shared native control reporting failure.</param>
    /// <param name="args">Original render failure, or an aggregate when cleanup itself failed.</param>
    private void OnViewportFailed(object? sender, NativeViewportFailureEventArgs args)
    {
        if (_abandonRequested && _expectedAbandons == 0 && ReferenceEquals(sender, _left) &&
            args.Operation == "render native frame" && ReferenceEquals(args.Exception, _leftRenderer.AbandonedFrameFailure))
        {
            _expectedAbandons++;
            _rightFramesAtFailure = _rightRenderer.PresentedFrames;
            _trace.Write("expected-abandonment", new JsonObject
            {
                ["device"] = _graphics.DeviceIdentity, ["operation"] = args.Operation,
                ["leftFrames"] = _leftRenderer.PresentedFrames, ["rightFrames"] = _rightFramesAtFailure,
                ["count"] = _expectedAbandons, ["native"] = _graphics.ReadCurrentDeviceState(),
                ["exception"] = args.Exception.ToString()
            });
            ReadState();
            return;
        }
        ReportFailure(args.Exception);
    }

    /// <summary>Records the mounted native tree without manufacturing readiness.</summary>
    /// <param name="sender">Actual loaded root.</param>
    /// <param name="args">Native Loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        ReadState();
    }

    /// <summary>Keeps every unexpected command, native or cleanup failure visible to the gate.</summary>
    /// <param name="exception">Observed unexpected failure.</param>
    private void ReportFailure(Exception exception)
    {
        _failures++;
        _state.Text = exception.ToString();
        _trace.Write("failure", new JsonObject { ["exception"] = exception.ToString(), ["failures"] = _failures });
    }

    /// <summary>Requests ordinary coordinated closure while the native panels remain mounted.</summary>
    private void RequestClose() => _ = _lifetime.CloseAsync();

    /// <summary>Retires every initial/replacement host before disposing the window's retained native graphics owner.</summary>
    /// <returns>Completed cleanup, or retained owner failures observed by WindowLifetime.</returns>
    private Task ReleaseOwnersAsync()
    {
        _trace.Write("shutdown-begin", new JsonObject { ["mountedRoot"] = _root.XamlRoot is not null });
        _cleanup.Dispose();
        _left.Failed -= OnViewportFailed;
        _right.Failed -= OnViewportFailed;
        if (_replacement is not null) _replacement.Failed -= OnViewportFailed;
        _trace.Write("shutdown-released", new JsonObject { ["leases"] = _graphics.LeaseCount, ["device"] = _graphics.DeviceIdentity });
        return Task.CompletedTask;
    }

    /// <summary>Records actual native closure after mounted staged cleanup.</summary>
    /// <param name="sender">Actual closed window.</param>
    /// <param name="args">Native close notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject
        { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount, ["expectedAbandons"] = _expectedAbandons });
        _trace.Dispose();
    }

    /// <summary>Awaits the same retained pre-close cleanup when the development application is disposed.</summary>
    /// <returns>The shared window owner's cleanup task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
