// SPDX-License-Identifier: 0BSD
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Mounts native panels for the external-renderer probe and closes after ordered GPU retirement.</summary>
internal sealed class Direct3D12RecordingProbeWindow : Window, IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly Direct3D12RecordingProbe _probe;
    private readonly ContentControl _root = new();
    private readonly SwapChainPanel _primary = new();
    private readonly SwapChainPanel _sibling = new();
    private readonly SwapChainPanel _foreign = new();
    private readonly WindowLifetime _lifetime;
    private int _failures;

    /// <summary>Creates three real canvas slots without adding a replacement navigation shell.</summary>
    /// <param name="tracePath">A fresh trace file beneath an existing evidence directory.</param>
    internal Direct3D12RecordingProbeWindow(string tracePath)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _probe = new Direct3D12RecordingProbe(_trace, Path.GetDirectoryName(Path.GetFullPath(tracePath))!);
        var layout = new Grid();
        AddPanel(layout, _primary, 0, "Primary", "External application renderer");
        AddPanel(layout, _sibling, 1, "Sibling", "Sibling renderer sharing the native device");
        AddPanel(layout, _foreign, 2, "Foreign", "Independent native graphics owner");
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        _root.Content = layout;
        Content = _root;
        Title = "Public native rendering integration probe";
        AppWindow.Resize(new SizeInt32(640, 360));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Adds a labeled automation surface in an equal diagnostic canvas slot.</summary>
    /// <param name="layout">The mounted native canvas container.</param><param name="panel">The exact native panel.</param>
    /// <param name="column">Its zero-based presentation slot.</param><param name="id">The stable automation suffix.</param>
    /// <param name="name">Its accessible purpose.</param>
    private static void AddPanel(Grid layout, SwapChainPanel panel, int column, string id, string name)
    {
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AutomationProperties.SetAutomationId(panel, "Direct3D12RecordingProbe." + id);
        AutomationProperties.SetName(panel, name);
        Grid.SetColumn(panel, column);
        layout.Children.Add(panel);
    }

    /// <summary>Runs once after native panels are mounted and closes after observing the complete result.</summary>
    /// <param name="sender">The loaded root.</param><param name="args">The framework's loaded event.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        try { await _probe.RunAsync(_primary, _sibling, _foreign); }
        catch (Exception error) { ReportFailure(error); }
        finally
        {
            try { await _lifetime.CloseAsync(); }
            catch (Exception error) { ReportFailure(error); }
        }
    }

    /// <summary>Records the original assertion or native failure without weakening its acceptance result.</summary>
    /// <param name="error">The original failure and stack.</param>
    private void ReportFailure(Exception error)
    {
        _failures++;
        _trace.Write("failure", new JsonObject { ["exception"] = error.ToString(), ["state"] = _probe.State });
    }

    /// <summary>Retires all native resource owners while their panels remain mounted.</summary>
    /// <returns>The complete shared-device cleanup task.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _root.XamlRoot is not null });
        await _probe.DisposeAsync();
        _trace.Write("shutdown-released", _probe.State);
    }

    /// <summary>Reports process failure if any assertion, cleanup or trace failed.</summary>
    /// <param name="sender">The closing native window.</param><param name="args">The framework's closed event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures, ["traceFailures"] = _trace.FailureCount });
        if (_failures != 0 || _trace.FailureCount != 0) Environment.ExitCode = 1;
        _trace.Dispose();
    }

    /// <summary>Awaits the same application-owned retirement operation before releasing the window.</summary>
    /// <returns>The shared native window lifetime task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
