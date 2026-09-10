using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Rendering;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Shell;
using Vortice.Mathematics;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Opt-in real two-panel native presentation fixture; its generated colors make no scene-fidelity claim.</summary>
internal sealed class NativeViewportProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly NativeViewportProbeGraphics _graphics;
    private readonly NativeViewport _left = new();
    private readonly NativeViewport _right = new();
    private readonly NativeViewportProbeRenderer _leftRenderer;
    private readonly NativeViewportProbeRenderer _rightRenderer;
    private readonly ContentControl _leftSlot = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly ContentControl _root = new();
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, Height = 130 };
    private readonly WindowLifetime _lifetime;
    private readonly RetiredResourceDisposal _cleanup = new();
    private int _failures;
    private bool _leftDisposed;
    private readonly bool _removalProbe;
    private bool _removalRequested;
    private int _leftExpectedFailures;
    private int _rightExpectedFailures;

    /// <summary>Creates two actual NativeViewport controls sharing one explicitly supplied hardware device owner.</summary>
    /// <param name="tracePath">New local JSON-lines receipt written through native closure.</param>
    /// <param name="removalProbe">Enables only the separate explicit owned-device removal case.</param>
    internal NativeViewportProbeWindow(string tracePath, bool removalProbe = false)
    {
        _removalProbe = removalProbe;
        _trace = new NativeViewportProbeTrace(tracePath);
        _graphics = new NativeViewportProbeGraphics(_trace);
        _leftRenderer = new NativeViewportProbeRenderer("left", new Color4(0.08f, 0.2f, 0.55f, 1f), _trace);
        _rightRenderer = new NativeViewportProbeRenderer("right", new Color4(0.5f, 0.12f, 0.08f, 1f), _trace);
        Configure(_left, _leftRenderer, "Left");
        Configure(_right, _rightRenderer, "Right");
        _leftSlot.Content = _left;
        var hosts = new Grid { ColumnSpacing = 16, MinHeight = 160 };
        hosts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hosts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hosts.Children.Add(_leftSlot);
        Grid.SetColumn(_right, 1);
        hosts.Children.Add(_right);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (_removalProbe)
        {
            AddCommand(buttons, "Remove owned device", "RemoveDevice", RemoveOwnedDevice);
        }
        else
        {
            AddCommand(buttons, "Remove left", "RemoveLeft", RemoveLeft);
            AddCommand(buttons, "Restore left", "RestoreLeft", RestoreLeft);
            AddCommand(buttons, "Dispose left", "DisposeLeft", DisposeLeft);
        }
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
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _root;
        Title = "Native viewport presentation and lifetime probe";
        AppWindow.Resize(new SizeInt32(1100, 700));
        _cleanup.Add(_left, "left native viewport");
        _cleanup.Add(_right, "right native viewport");
        _cleanup.Add(_graphics, "shared native device owner", 1);
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Configures a native host before it mounts without replacing any shared rendering implementation.</summary>
    /// <param name="viewport">Actual shared host.</param>
    /// <param name="renderer">Owned generated-color renderer.</param>
    /// <param name="host">Stable display and automation label.</param>
    private void Configure(NativeViewport viewport, NativeViewportProbeRenderer renderer, string host)
    {
        AutomationProperties.SetAutomationId(viewport, "NativeViewportProbe." + host);
        AutomationProperties.SetName(viewport, "Native viewport " + host);
        viewport.Failed += OnViewportFailed;
        viewport.Configure(_graphics.ForPanel(viewport.Panel, host.ToLowerInvariant()), renderer);
    }

    /// <summary>Builds a native button that reports command failures without losing the owner being retired.</summary>
    /// <param name="panel">Fixture command row.</param>
    /// <param name="caption">Visible native label.</param>
    /// <param name="id">Stable command suffix.</param>
    /// <param name="execute">Explicit fixture operation.</param>
    private void AddCommand(Panel panel, string caption, string id, Action execute)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "NativeViewportProbe." + id);
        button.Click += (_, _) =>
        {
            try { execute(); }
            catch (Exception exception) { ReportFailure(exception); }
        };
        panel.Children.Add(button);
    }

    /// <summary>Removes the left host from the actual visual tree while keeping its renderer and lease.</summary>
    private void RemoveLeft()
    {
        _leftSlot.Content = null;
        _trace.Write("remove-left-requested");
    }

    /// <summary>Remounts the exact retained left control; a disposed host cannot be resurrected.</summary>
    private void RestoreLeft()
    {
        if (_leftDisposed) throw new InvalidOperationException("The left host was finally disposed.");
        _leftSlot.Content = _left;
        _trace.Write("restore-left-requested");
    }

    /// <summary>Finally retires the left host while its right sibling continues using the same device.</summary>
    private void DisposeLeft()
    {
        _left.Dispose();
        _leftDisposed = true;
        _leftSlot.Content = null;
        ReadState();
    }

    /// <summary>Requests coordinated mounted cleanup before closing the actual native window.</summary>
    private void RequestClose() => _ = _lifetime.CloseAsync();

    /// <summary>Admits one actual removal only after both current native hosts have successfully presented.</summary>
    private void RemoveOwnedDevice()
    {
        if (!_removalProbe || _removalRequested || !_left.HasPresentedFrame || !_right.HasPresentedFrame ||
            !_left.IsMounted || !_right.IsMounted || _leftRenderer.PresentedFrames < 3 || _rightRenderer.PresentedFrames < 3)
            throw new InvalidOperationException("The separate removal probe requires two currently presented native hosts.");
        _removalRequested = true;
        _trace.Write("removal-hosts-admitted", new JsonObject
        {
            ["device"] = _graphics.DeviceIdentity, ["leftFrames"] = _leftRenderer.PresentedFrames,
            ["rightFrames"] = _rightRenderer.PresentedFrames, ["leases"] = _graphics.LeaseCount
        });
        if (!_graphics.RemoveOwnedDevice())
            _trace.Write("removal-unavailable", new JsonObject { ["device"] = _graphics.DeviceIdentity });
        ReadState();
    }

    /// <summary>Publishes current ownership and actual native presentation observations on demand.</summary>
    private void ReadState()
    {
        var state = new JsonObject
        {
            ["device"] = _graphics.DeviceIdentity, ["leases"] = _graphics.LeaseCount,
            ["fenceTarget"] = _graphics.LastSignaledFence, ["fenceCompleted"] = _graphics.LastCompletedFence,
            ["left"] = HostState(_left, _leftRenderer), ["right"] = HostState(_right, _rightRenderer),
            ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount,
            ["mountedRoot"] = _root.XamlRoot is not null
        };
        if (_removalProbe)
        {
            state["removal"] = new JsonObject
            {
                ["requested"] = _removalRequested, ["supported"] = _graphics.RemovalInterfaceSupported,
                ["calls"] = _graphics.RemovalCallCount, ["reason"] = _graphics.NativeRemovedReason,
                ["fence"] = _graphics.NativeRemovalFence, ["terminal"] = _graphics.IsRemovalProven,
                ["leftFailures"] = _leftExpectedFailures, ["rightFailures"] = _rightExpectedFailures
            };
        }
        _state.Text = state.ToJsonString();
        _trace.Write("state", state);
    }

    /// <summary>Reads one exact host/session/backend without manufacturing readiness or fence evidence.</summary>
    /// <param name="viewport">Actual shared native control.</param>
    /// <param name="renderer">Its original generated-color adapter.</param>
    /// <returns>Owned authoritative identity and readiness fields.</returns>
    private static JsonObject HostState(NativeViewport viewport, NativeViewportProbeRenderer renderer) => new()
    {
        ["mounted"] = viewport.IsMounted, ["presented"] = viewport.HasPresentedFrame,
        ["frames"] = renderer.PresentedFrames, ["generation"] = viewport.Session?.Generation,
        ["surface"] = (viewport.Session?.Surface as Direct3D12Surface)?.Identity,
        ["width"] = viewport.Session?.Surface?.PixelWidth, ["height"] = viewport.Session?.Surface?.PixelHeight,
        ["retired"] = viewport.Session?.IsRetired, ["cleanupPending"] = viewport.Session?.CleanupPending
    };

    /// <summary>Records that native content is mounted; presentation still requires real subsequent frames.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">Actual native Loaded notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        ReadState();
    }

    /// <summary>Records an actual failure reported by one of the shared native controls.</summary>
    /// <param name="sender">Failing host.</param>
    /// <param name="args">Native operation and retained exception.</param>
    private void OnViewportFailed(object? sender, NativeViewportFailureEventArgs args)
    {
        if (_removalProbe && _removalRequested && _graphics.IsRemovalProven && args.Operation == "render native frame" &&
            (ReferenceEquals(sender, _left) || ReferenceEquals(sender, _right)))
        {
            var left = ReferenceEquals(sender, _left);
            if (left) _leftExpectedFailures++;
            else _rightExpectedFailures++;
            _trace.Write("expected-render-failure", new JsonObject
            {
                ["host"] = left ? "left" : "right", ["operation"] = args.Operation,
                ["count"] = left ? _leftExpectedFailures : _rightExpectedFailures,
                ["exception"] = args.Exception.ToString(), ["device"] = _graphics.DeviceIdentity,
                ["reason"] = _graphics.NativeRemovedReason, ["fence"] = _graphics.NativeRemovalFence,
                ["frames"] = left ? _leftRenderer.PresentedFrames : _rightRenderer.PresentedFrames
            });
            ReadState();
            return;
        }
        ReportFailure(args.Exception);
    }

    /// <summary>Keeps a native or command failure visible without treating it as successful retirement.</summary>
    /// <param name="exception">The observed failure.</param>
    private void ReportFailure(Exception exception)
    {
        _failures++;
        _state.Text = exception.ToString();
        _trace.Write("failure", new JsonObject { ["exception"] = exception.ToString(), ["failures"] = _failures });
    }

    /// <summary>Attempts both host retirements before shared graphics, with the actual XAML tree still mounted.</summary>
    /// <returns>Completed cleanup; actual retained failures propagate to WindowLifetime's diagnostic sink.</returns>
    private Task ReleaseOwnersAsync()
    {
        _trace.Write("shutdown-begin", new JsonObject { ["mountedRoot"] = _root.XamlRoot is not null });
        _cleanup.Dispose();
        _left.Failed -= OnViewportFailed;
        _right.Failed -= OnViewportFailed;
        _trace.Write("shutdown-released", new JsonObject { ["leases"] = _graphics.LeaseCount, ["device"] = _graphics.DeviceIdentity });
        return Task.CompletedTask;
    }

    /// <summary>Records final native closure after the pre-close owner cleanup.</summary>
    /// <param name="sender">The closed native window.</param>
    /// <param name="args">Actual native close event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject
        {
            ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount,
            ["expectedLeftFailures"] = _leftExpectedFailures, ["expectedRightFailures"] = _rightExpectedFailures
        });
        _trace.Dispose();
    }

    /// <summary>Awaits the same mounted owner shutdown when the development application is explicitly disposed.</summary>
    /// <returns>The shared window owner's cleanup task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
