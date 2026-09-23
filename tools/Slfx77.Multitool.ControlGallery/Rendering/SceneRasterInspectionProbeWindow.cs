using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Runs one bounded raster-inspection suite in real native hosts and retires them through the normal window lifetime.</summary>
internal sealed class SceneRasterInspectionProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneRasterInspectionProbe _probe;
    private readonly ContentControl _root = new();
    private readonly SwapChainPanel _panel = new();
    private readonly NativeSceneView _view = new();
    private readonly WindowLifetime _lifetime;
    private int _failures;

    /// <summary>Mounts the fixed GPU host beside an actual retained native scene control.</summary>
    /// <param name="tracePath">Fresh trace path beside the suite's immutable evidence artifacts.</param>
    internal SceneRasterInspectionProbeWindow(string tracePath)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _probe = new SceneRasterInspectionProbe(_trace, Path.GetDirectoryName(Path.GetFullPath(tracePath))!);
        var layout = new Grid { Padding = new Thickness(16), ColumnSpacing = 12 };
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_view, 1);
        layout.Children.Add(_panel);
        layout.Children.Add(_view);
        AutomationProperties.SetAutomationId(_panel, "SceneRasterInspectionProbe.Gpu");
        AutomationProperties.SetAutomationId(_view, "SceneRasterInspectionProbe.View");
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        _root.Content = layout;
        Content = _root;
        Title = "Native scene raster inspection probe";
        AppWindow.Resize(new SizeInt32(900, 600));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Runs once after native mounting and closes only after the complete observed operation.</summary>
    /// <param name="sender">Owned native root.</param><param name="args">Actual Loaded event.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        try { await _probe.RunAsync(_panel, _view); }
        catch (Exception error) { ReportFailure(error); }
        finally
        {
            try { await _lifetime.CloseAsync(); }
            catch (Exception error) { ReportFailure(error); }
        }
    }

    /// <summary>Records a concrete preparation, native, assertion or retirement failure.</summary>
    /// <param name="error">Observed exception with original stack and source identity.</param>
    private void ReportFailure(Exception error)
    {
        _failures++;
        _trace.Write("failure", new JsonObject { ["exception"] = error.ToString(), ["state"] = _probe.State });
    }

    /// <summary>Retires scene owners and source leases while both native hosts remain mounted.</summary>
    /// <returns>The complete retained cleanup operation.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _root.XamlRoot is not null });
        await _probe.DisposeAsync();
        _trace.Write("shutdown-released", _probe.State);
    }

    /// <summary>Records actual closure after mounted cleanup and exposes failures through the process exit code.</summary>
    /// <param name="sender">Owned closed window.</param><param name="args">Actual native Closed event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount });
        if (_failures != 0 || _trace.FailureCount != 0) Environment.ExitCode = 1;
        _trace.Dispose();
    }

    /// <summary>Awaits the same normal window-owned cleanup if the app explicitly retires this route.</summary>
    /// <returns>The retained window lifetime task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
