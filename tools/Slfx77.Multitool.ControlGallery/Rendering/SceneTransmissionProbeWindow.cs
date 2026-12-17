using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Runs the actual GPU transmission suite once and closes through mounted native owner retirement.</summary>
internal sealed class SceneTransmissionProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneTransmissionProbe _probe;
    private readonly ContentControl _root = new();
    private readonly SwapChainPanel _panel = new();
    private readonly WindowLifetime _lifetime;
    private int _failures;

    /// <summary>Mounts a real native surface without replacing the production scene renderer.</summary>
    internal SceneTransmissionProbeWindow(string tracePath)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _probe = new SceneTransmissionProbe(_trace, Path.GetDirectoryName(Path.GetFullPath(tracePath))!);
        AutomationProperties.SetAutomationId(_panel, "SceneTransmissionProbe.Gpu");
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        _root.Content = _panel;
        Content = _root;
        Title = "Native scene transmission pixel probe";
        AppWindow.Resize(new SizeInt32(640, 360));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Runs once after mounting and self-closes only after the complete observed operation.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        try { await _probe.RunAsync(_panel); }
        catch (Exception error) { ReportFailure(error); }
        finally
        {
            try { await _lifetime.CloseAsync(); }
            catch (Exception error) { ReportFailure(error); }
        }
    }

    /// <summary>Records preparation, GPU, assertion and retirement failures with their original stack.</summary>
    private void ReportFailure(Exception error)
    {
        _failures++;
        _trace.Write("failure", new JsonObject { ["exception"] = error.ToString(), ["state"] = _probe.State });
    }

    /// <summary>Drains all native users while the surface is still mounted.</summary>
    private async Task ReleaseOwnersAsync()
    {
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _root.XamlRoot is not null });
        await _probe.DisposeAsync();
        _trace.Write("shutdown-released", _probe.State);
    }

    /// <summary>Records actual closure and exposes suite failures through the process exit code.</summary>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount });
        if (_failures != 0 || _trace.FailureCount != 0) Environment.ExitCode = 1;
        _trace.Dispose();
    }

    /// <summary>Awaits the same application-owned mounted cleanup task.</summary>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
