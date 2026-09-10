using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Hosts an opt-in native buffer gate, separate from scene rendering and ordinary gallery modes.</summary>
internal sealed class SceneBufferProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneBufferProbe _probe;
    private readonly ContentControl _root = new();
    private readonly SwapChainPanel _left = new();
    private readonly SwapChainPanel _right = new();
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, MaxHeight = 210 };
    private readonly WindowLifetime _lifetime;
    private bool _finished;
    private int _failures;

    /// <summary>Publishes the complete probe owner before any actual surface or scene resource can be allocated.</summary>
    /// <param name="tracePath">Fresh JSON-lines evidence path; adjacent byte artifacts must also be new.</param>
    internal SceneBufferProbeWindow(string tracePath)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _probe = new SceneBufferProbe(_trace, Path.GetDirectoryName(Path.GetFullPath(tracePath))!);
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(commands, "Run buffer checks", "Run", Run);
        AddCommand(commands, "Read state", "Read", ReadState);
        AddCommand(commands, "Close probe", "Close", RequestClose);
        var hosts = new Grid { ColumnSpacing = 12, MinHeight = 256 };
        hosts.ColumnDefinitions.Add(new ColumnDefinition());
        hosts.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_right, 1);
        hosts.Children.Add(_left); hosts.Children.Add(_right);
        AutomationProperties.SetAutomationId(_left, "SceneBufferProbe.Left");
        AutomationProperties.SetAutomationId(_right, "SceneBufferProbe.Right");
        AutomationProperties.SetAutomationId(_state, "SceneBufferProbe.State");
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
        Title = "Native scene buffer byte probe";
        AppWindow.Resize(new SizeInt32(1000, 750));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Creates an exact native InvokePattern command that contains and records observed failure.</summary>
    /// <param name="panel">Owned command row.</param>
    /// <param name="caption">Visible native caption.</param>
    /// <param name="id">Stable automation suffix.</param>
    /// <param name="action">Synchronous bounded probe operation.</param>
    private void AddCommand(Panel panel, string caption, string id, Action action)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "SceneBufferProbe." + id);
        button.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception exception) { ReportFailure(exception); }
        };
        panel.Children.Add(button);
    }

    /// <summary>Requires the actual mounted XAML root before allocating and exercising native panel resources.</summary>
    private void Run()
    {
        if (_root.XamlRoot is null) throw new InvalidOperationException("The native probe must be mounted.");
        _probe.Run(_left, _right);
        _finished = true;
        ReadState();
    }

    /// <summary>Publishes complete actual state without changing the graphics owner or scheduling extra frames.</summary>
    private void ReadState()
    {
        var state = _probe.State;
        state["finished"] = _finished;
        state["failures"] = _failures;
        state["traceFailures"] = _trace.FailureCount;
        state["mounted"] = _root.XamlRoot is not null;
        _state.Text = state.ToJsonString();
        _trace.Write("state", state);
    }

    /// <summary>Starts the existing mounted pre-close cleanup coordinator.</summary>
    private void RequestClose() => _ = _lifetime.CloseAsync();

    /// <summary>Keeps any assertion, native or evidence-writing failure visible and unaccepted.</summary>
    /// <param name="exception">Actual failure retained through the trace.</param>
    private void ReportFailure(Exception exception)
    {
        _failures++;
        _trace.Write("failure", new JsonObject { ["exception"] = exception.ToString() });
        ReadState();
    }

    /// <summary>Records readiness only after the real native tree has mounted.</summary>
    /// <param name="sender">Actual owned root.</param>
    /// <param name="args">Actual Loaded notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        ReadState();
    }

    /// <summary>Retires all GPU users before staged native resources while both panels remain mounted.</summary>
    /// <returns>Completed cleanup or the actual retained failure for WindowLifetime to report.</returns>
    private Task ReleaseOwnersAsync()
    {
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _root.XamlRoot is not null });
        _probe.Dispose();
        _trace.Write("shutdown-released", _probe.State);
        return Task.CompletedTask;
    }

    /// <summary>Records actual native closure and closes only this probe's evidence file.</summary>
    /// <param name="sender">Owned closed window.</param>
    /// <param name="args">Actual native close notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount });
        _trace.Dispose();
    }

    /// <summary>Awaits the same window-owned mounted cleanup when the application explicitly retires the probe.</summary>
    /// <returns>The existing window lifetime's retained cleanup task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
