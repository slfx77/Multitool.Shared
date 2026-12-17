using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Runs GPU multisample pixel checks once and closes through mounted native owner retirement.</summary>
internal sealed class SceneMultisampleProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneMultisampleProbe _probe;
    private readonly ContentControl _root = new();
    private readonly SwapChainPanel _panel = new();
    private readonly WindowLifetime _lifetime;
    private int _failures;

    /// <summary>Mounts the real native surface and opens a fresh trace beside the capture evidence.</summary>
    /// <param name="tracePath">A new trace file within an existing evidence directory.</param>
    internal SceneMultisampleProbeWindow(string tracePath)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _probe = new SceneMultisampleProbe(_trace, Path.GetDirectoryName(Path.GetFullPath(tracePath))!);
        AutomationProperties.SetAutomationId(_panel, "SceneMultisampleProbe.Gpu");
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        _root.Content = _panel;
        Content = _root;
        Title = "Native scene multisample pixel probe";
        AppWindow.Resize(new SizeInt32(640, 360));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Runs once after mounting and closes only after observing the complete operation.</summary>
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

    /// <summary>Retains original preparation, GPU, assertion and retirement failure stacks.</summary>
    private void ReportFailure(Exception error)
    {
        _failures++;
        _trace.Write("failure", new JsonObject { ["exception"] = error.ToString(), ["state"] = _probe.State });
    }

    /// <summary>Drains the native owners while their panel remains mounted.</summary>
    private async Task ReleaseOwnersAsync()
    {
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _root.XamlRoot is not null });
        await _probe.DisposeAsync();
        _trace.Write("shutdown-released", _probe.State);
    }

    /// <summary>Records closure and reports assertion or trace failures through the process exit code.</summary>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount });
        if (_failures != 0 || _trace.FailureCount != 0) Environment.ExitCode = 1;
        _trace.Dispose();
    }

    /// <summary>Awaits the same application-owned cleanup task while the window remains mounted.</summary>
    /// <returns>The complete native-owner retirement operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
