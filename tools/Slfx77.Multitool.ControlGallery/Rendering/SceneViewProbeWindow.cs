using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Hosts one opt-in actual public scene-control gate with mounted pre-close retirement.</summary>
internal sealed class SceneViewProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneViewProbe _probe;
    private readonly ContentControl _root = new();
    private readonly Border _main = new() { MinWidth = 520, MinHeight = 160 };
    private readonly Border _secondary = new() { MinWidth = 264, MinHeight = 160 };
    private readonly SwapChainPanel _copy = new() { Width = 64, Height = 64 };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, MaxHeight = 250 };
    private readonly WindowLifetime _lifetime;
    private readonly bool _runAndClose;
    private Task? _run;
    private bool _finished;
    private bool _closing;
    private int _failures;

    /// <summary>Publishes all owners before running source factories or allocating native resources.</summary>
    /// <param name="tracePath">Fresh evidence path beside immutable capture outputs.</param>
    /// <param name="mode">Explicit presentation, ownership, callbacks or preparation process mode.</param>
    /// <param name="runAndClose">Runs once after mount and closes only after verified native retirement; false retains manual commands.</param>
    internal SceneViewProbeWindow(string tracePath, string mode, bool runAndClose = false)
    {
        _runAndClose = runAndClose;
        if (runAndClose) Environment.ExitCode = 1;
        _trace = new NativeViewportProbeTrace(tracePath);
        _probe = new SceneViewProbe(_trace, Path.GetDirectoryName(Path.GetFullPath(tracePath))!, mode);
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(commands, "Run scene view checks", "Run", Run);
        AddCommand(commands, "Read state", "Read", ReadState);
        AddCommand(commands, "Close probe", "Close", RequestClose);
        var hosts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        hosts.Children.Add(_main); hosts.Children.Add(_secondary); hosts.Children.Add(_copy);
        AutomationProperties.SetAutomationId(_main, "SceneViewProbe.Main");
        AutomationProperties.SetAutomationId(_secondary, "SceneViewProbe.Secondary");
        AutomationProperties.SetAutomationId(_state, "SceneViewProbe.State");
        var layout = new Grid { Padding = new Thickness(16), RowSpacing = 12 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(commands);
        Grid.SetRow(hosts, 1); layout.Children.Add(hosts);
        Grid.SetRow(_state, 2); layout.Children.Add(_state);
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        _root.Content = layout;
        Content = _root;
        Title = "Native scene view probe: " + mode;
        AppWindow.Resize(new SizeInt32(1250, 760));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure, () => _probe.IsDisposed);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Creates a native InvokePattern command with visible synchronous failure reporting.</summary>
    /// <param name="panel">Owned command row.</param>
    /// <param name="caption">Visible native caption.</param>
    /// <param name="id">Stable automation suffix.</param>
    /// <param name="action">Owner-thread operation.</param>
    private void AddCommand(Panel panel, string caption, string id, Action action)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "SceneViewProbe." + id);
        button.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception exception) { ReportFailure(exception); }
        };
        panel.Children.Add(button);
    }

    /// <summary>Starts one complete observed run after actual mount without blocking the dispatcher.</summary>
    private void Run()
    {
        if (_run is not null) return;
        if (_root.XamlRoot is null || _closing) throw new InvalidOperationException("The native probe must be mounted and open.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        _ = RunObservedAsync(completion);
    }

    /// <summary>Preserves actual run failure separately from final native ownership cleanup.</summary>
    /// <param name="completion">Already published window run marker.</param>
    private async Task RunObservedAsync(TaskCompletionSource completion)
    {
        try
        {
            await _probe.RunAsync(_main, _secondary, _copy);
            _finished = true;
        }
        catch (Exception failure)
        {
            try { ReportFailure(failure); }
            catch (Exception reportingFailure)
            {
                completion.SetException(new AggregateException(failure, reportingFailure));
                return;
            }
        }
        try { if (!_closing) ReadState(); completion.SetResult(); }
        catch (Exception failure) { completion.SetException(failure); }
    }

    /// <summary>Publishes actual state while keeping independent external byte acceptance explicitly pending.</summary>
    private void ReadState()
    {
        var state = _probe.State;
        state["finished"] = _finished;
        state["failures"] = _failures;
        state["traceFailures"] = _trace.FailureCount;
        state["mounted"] = _root.XamlRoot is not null;
        state["externalByteValidation"] = "pending";
        if (!_closing) _state.Text = state.ToJsonString();
        _trace.Write("state", state);
    }

    /// <summary>Starts the existing window lifetime while every native visual remains mounted.</summary>
    private void RequestClose() => _ = _lifetime.CloseAsync();

    /// <summary>Retains any assertion, projection, native or evidence failure as an unaccepted observation.</summary>
    /// <param name="exception">Actual exception without translation into an expected result.</param>
    private void ReportFailure(Exception exception)
    {
        _failures++;
        _trace.Write("failure", new JsonObject { ["exception"] = exception.ToString() });
        ReadState();
    }

    /// <summary>Publishes native mount readiness only after the actual root Loaded event.</summary>
    /// <param name="sender">Owned native root.</param>
    /// <param name="args">Actual mount notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        ReadState();
        if (_runAndClose) _ = RunAndCloseAsync();
    }

    /// <summary>Runs the mounted suite from the explicit diagnostic command without using external UI automation.</summary>
    /// <returns>Completion after the existing close owner has drained resources or explicitly deferred closure.</returns>
    private async Task RunAndCloseAsync()
    {
        try
        {
            Run();
            await (_run ?? throw new InvalidOperationException("The automatic probe did not publish its run."));
        }
        catch (Exception failure)
        {
            _failures++;
            _trace.Write("automatic-run-failure", new JsonObject { ["exception"] = failure.ToString() });
        }
        try { await _lifetime.CloseAsync(); }
        catch (Exception failure)
        {
            _failures++;
            _trace.Write("automatic-close-failure", new JsonObject { ["exception"] = failure.ToString() });
        }
    }

    /// <summary>Drains source/native owners and the observed run before final window closure.</summary>
    /// <returns>The complete existing lifetime operation, including any actual failure.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _root.XamlRoot is not null });
        await _probe.DisposeAsync();
        if (_run is not null) await _run;
        _trace.Write("shutdown-released", _probe.State);
    }

    /// <summary>Records actual native close and then retires only this window's trace.</summary>
    /// <param name="sender">Owned native window.</param>
    /// <param name="args">Actual closure notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount });
        _trace.Dispose();
        if (_runAndClose)
            Environment.ExitCode = _finished && _probe.IsDisposed && _failures == 0 && _trace.FailureCount == 0 ? 0 : 1;
    }

    /// <summary>Awaits the same mounted cleanup when the application explicitly retires the window.</summary>
    /// <returns>The existing window lifetime task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
