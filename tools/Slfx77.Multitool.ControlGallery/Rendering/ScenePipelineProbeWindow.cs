using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Hosts an explicit native shader/target probe with mounted cleanup and no automatic rendering loop.</summary>
internal sealed class ScenePipelineProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly ScenePipelineProbe _probe;
    private readonly ContentControl _root = new();
    private readonly SwapChainPanel _left = new();
    private readonly SwapChainPanel _right = new();
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, MaxHeight = 210 };
    private readonly WindowLifetime _lifetime;
    private readonly bool _autoRun;
    private readonly bool _png16Only;
    private bool _finished;
    private bool _closing;
    private int _failures;

    /// <summary>Creates only managed owners before the real native panels mount.</summary>
    /// <param name="tracePath">Fresh trace path beside all immutable GPU evidence artifacts.</param>
    /// <param name="additiveOnly">Selects the focused additive profile without replaying retained suites.</param>
    /// <param name="textureCoordinatesOnly">Selects the bounded per-slot UV profile without replaying retained suites.</param>
    /// <param name="mipmapsOnly">Selects the generated-mip upload and sampling profile.</param>
    /// <param name="specularOnly">Selects the focused dielectric specular-color profile.</param>
    /// <param name="authoredMipmapsOnly">Selects exact authored lower-level upload and sampling checks.</param>
    /// <param name="emissiveOnly">Selects linear emission scaling and sRGB sampling checks.</param>
    /// <param name="derivativeOnly">Selects derivative-normal mapping and authored-basis comparison checks.</param>
    /// <param name="flatNormalsOnly">Selects posed face-normal lighting and unchanged source-identity checks.</param>
    /// <param name="textureTransformsOnly">Selects independently transformed material maps and normal-map basis comparisons.</param>
    /// <param name="iorOnly">Selects independent dielectric-index and oblique Fresnel pixel expectations.</param>
    /// <param name="png16Only">Selects actual high-precision Windows decoding, mixed-role mips and alpha-cutoff readbacks.</param>
    /// <param name="autoRun">Runs on mount and closes through the normal lifetime after recording the result.</param>
    internal ScenePipelineProbeWindow(string tracePath, bool additiveOnly = false, bool textureCoordinatesOnly = false,
        bool mipmapsOnly = false, bool specularOnly = false, bool authoredMipmapsOnly = false, bool emissiveOnly = false,
        bool derivativeOnly = false, bool autoRun = false, bool flatNormalsOnly = false, bool textureTransformsOnly = false, bool iorOnly = false,
        bool png16Only = false)
    {
        _autoRun = autoRun;
        _png16Only = png16Only;
        _trace = new NativeViewportProbeTrace(tracePath);
        _probe = new ScenePipelineProbe(_trace, Path.GetDirectoryName(Path.GetFullPath(tracePath))!,
            additiveOnly, textureCoordinatesOnly, mipmapsOnly, specularOnly, authoredMipmapsOnly, emissiveOnly, derivativeOnly,
            flatNormalsOnly, textureTransformsOnly, iorOnly, png16Only);
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(commands, "Run pipeline checks", "Run", RunAsync);
        AddCommand(commands, "Read state", "Read", ReadAsync);
        AddCommand(commands, "Close probe", "Close", RequestCloseAsync);
        var hosts = new Grid { ColumnSpacing = 12, MinHeight = 256 };
        hosts.ColumnDefinitions.Add(new ColumnDefinition());
        hosts.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_right, 1);
        hosts.Children.Add(_left);
        hosts.Children.Add(_right);
        AutomationProperties.SetAutomationId(_left, "ScenePipelineProbe.Left");
        AutomationProperties.SetAutomationId(_right, "ScenePipelineProbe.Right");
        AutomationProperties.SetAutomationId(_state, "ScenePipelineProbe.State");
        var layout = new Grid { Padding = new Thickness(16), RowSpacing = 12 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(commands);
        Grid.SetRow(hosts, 1);
        layout.Children.Add(hosts);
        Grid.SetRow(_state, 2);
        layout.Children.Add(_state);
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        _root.Content = layout;
        Content = _root;
        Title = "Native scene pipeline pixel probe";
        AppWindow.Resize(new SizeInt32(1000, 750));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Creates a real InvokePattern button and observes its entire asynchronous operation.</summary>
    /// <param name="panel">Owned command row.</param>
    /// <param name="caption">Visible command caption.</param>
    /// <param name="id">Stable exact automation suffix.</param>
    /// <param name="action">Owned operation; native work is separately drained by the probe.</param>
    private void AddCommand(Panel panel, string caption, string id, Func<Task> action)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "ScenePipelineProbe." + id);
        button.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception error) { ReportFailure(error); }
        };
        panel.Children.Add(button);
    }

    /// <summary>Runs once with real mounted panels; late completion cannot publish UI after close begins.</summary>
    /// <returns>The complete observed probe task.</returns>
    private async Task RunAsync()
    {
        if (_closing || _root.XamlRoot is null) throw new InvalidOperationException("The probe must be mounted and open.");
        await _probe.RunAsync(_left, _right);
        if (_closing) return;
        _finished = true;
        ReadState();
    }

    /// <summary>Reads actual progress without issuing native rendering or resource operations.</summary>
    /// <returns>A completed UI publication task.</returns>
    private Task ReadAsync()
    {
        if (!_closing) ReadState();
        return Task.CompletedTask;
    }

    /// <summary>Publishes actual progress with an explicit pending external pixel-validation boundary.</summary>
    private void ReadState()
    {
        var state = _probe.State;
        state["finished"] = _finished;
        state["failures"] = _failures;
        state["traceFailures"] = _trace.FailureCount;
        state["mounted"] = _root.XamlRoot is not null;
        state["pixelValidation"] = _png16Only
            ? (_finished ? "independent decoded-sample and GPU pixel oracles passed" : "independent decoded-sample and GPU pixel oracles pending")
            : "external frozen oracle pending";
        _state.Text = state.ToJsonString();
        _trace.Write("state", state);
    }

    /// <summary>Uses the existing mounted pre-close owner rather than disposing after XAML teardown.</summary>
    /// <returns>The retained shared close task.</returns>
    private Task RequestCloseAsync() => _lifetime.CloseAsync();

    /// <summary>Contains observed failures; a late close failure is traced without publishing to an unmounted tree.</summary>
    /// <param name="error">Actual native, preparation, assertion or cleanup failure.</param>
    private void ReportFailure(Exception error)
    {
        _failures++;
        _trace.Write("failure", new JsonObject { ["exception"] = error.ToString() });
        if (!_closing) ReadState();
    }

    /// <summary>Records mounted readiness and optionally runs and retires the probe without external UI automation.</summary>
    /// <param name="sender">Owned root.</param>
    /// <param name="args">Actual native Loaded event.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        ReadState();
        if (!_autoRun) return;
        try { await RunAsync(); }
        catch (Exception error) { ReportFailure(error); }
        finally
        {
            try { await RequestCloseAsync(); }
            catch (Exception error) { ReportFailure(error); }
        }
    }

    /// <summary>Cancels and drains pending image preparation, then releases proven-retired native users while panels remain mounted.</summary>
    /// <returns>The complete owner cleanup task, including retained native failure.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _root.XamlRoot is not null });
        await _probe.DisposeAsync();
        _trace.Write("shutdown-released", _probe.State);
    }

    /// <summary>Records actual window closure after mounted owner cleanup and closes the owned evidence sink.</summary>
    /// <param name="sender">Owned closed window.</param>
    /// <param name="args">Actual native close event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount });
        if (_autoRun && (_failures != 0 || _trace.FailureCount != 0)) Environment.ExitCode = 1;
        _trace.Dispose();
    }

    /// <summary>Awaits the same window-owned cleanup if the application explicitly retires this dev mode.</summary>
    /// <returns>The shared lifetime's retained cleanup task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
