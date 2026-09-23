using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Browsing;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises actual gallery bindings and native automation toggles without application fixtures.</summary>
internal sealed class ThumbnailCheckProbeWindow : Window, IAsyncDisposable
{
    private readonly string _receipt;
    private readonly ThumbnailGallery _gallery = new();
    private readonly Grid _root = new();
    private readonly CheckProbeTile _item = new() { DisplayName = "Duplicate name" };
    private readonly CheckProbeTile _other = new() { DisplayName = "Duplicate name" };
    private readonly ThumbnailGroup _group;
    private int _checks;

    /// <summary>Reserves new evidence and mounts the production gallery with a mixed group.</summary>
    /// <param name="receipt">New JSON-lines output file in an existing directory.</param>
    public ThumbnailCheckProbeWindow(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _group = new ThumbnailGroup(new[] { _item, _other })
            { DisplayName = "Bank", CanCheck = true, IsChecked = null };
        _gallery.SetGroupedSource(new[] { _group });
        _root.Children.Add(_gallery);
        Content = _root;
        Title = "Gallery check feedback probe";
        AppWindow.Resize(new SizeInt32(600, 420));
        _root.Loaded += OnLoaded;
    }

    /// <summary>Starts the fixture after native realization and retains every failure before closure.</summary>
    /// <param name="sender">The mounted fixture root.</param>
    /// <param name="args">The initial native loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        var passed = false;
        try
        {
            foreach (var mode in new[] { BrowserViewMode.Thumbnails, BrowserViewMode.List })
                await CheckModeAsync(mode);

            var oldBox = FindCheck(_item) ?? throw new InvalidOperationException("Missing original tile.");
            var replacement = new CheckProbeTile { DisplayName = "Replacement" };
            _gallery.SetGroupedSource(new[] { new ThumbnailGroup(new[] { replacement }) { DisplayName = "New bank" } });
            await WaitForCheckAsync(replacement);
            var calls = _item.SetCalls;
            _item.Publish(!_item.IsChecked);
            Check("replacement-does-not-write-retired-source", calls == _item.SetCalls && replacement.SetCalls == 0);
            Toggle(oldBox);
            Check("retired-checkbox-cannot-command-old-source", calls == _item.SetCalls);
            var currentBox = FindCheck(replacement)!;
            _gallery.Dispose();
            Toggle(currentBox);
            Check("disposed-gallery-cannot-command-source", replacement.SetCalls == 0);
            passed = true;
        }
        catch (Exception error)
        {
            Record("failure", false, error.ToString());
        }
        finally
        {
            await DisposeAsync();
            Record("completed", passed, $"checks={_checks}");
            Close();
        }
    }

    /// <summary>Releases the mounted gallery from fixture completion or application shutdown.</summary>
    /// <returns>Completion after idempotent gallery retirement and removal of its native content.</returns>
    public ValueTask DisposeAsync()
    {
        _root.Loaded -= OnLoaded;
        _gallery.Dispose();
        _root.Children.Clear();
        return ValueTask.CompletedTask;
    }

    /// <summary>Checks display updates, accessible user toggles and rejected requests in each production template.</summary>
    /// <param name="mode">The list or thumbnail template to realize.</param>
    /// <returns>Completion after actual native controls and bindings settle.</returns>
    private async Task CheckModeAsync(BrowserViewMode mode)
    {
        _gallery.ViewMode = mode;
        var box = await WaitForCheckAsync(_item);
        var groupBox = await WaitForCheckAsync(_group);
        _gallery.ItemsView.SelectedItem = _other;
        var calls = _item.SetCalls;
        _item.Publish(true);
        Check($"{mode}-external-on-without-echo", box.IsChecked == true && _item.SetCalls == calls);
        _item.Publish(false);
        Check($"{mode}-external-off-without-echo", box.IsChecked == false && _item.SetCalls == calls);
        Check($"{mode}-initial-mixed-group", groupBox.IsChecked is null);
        _group.IsChecked = true;
        Check($"{mode}-group-on", groupBox.IsChecked == true);
        _group.IsChecked = null;
        Check($"{mode}-group-mixed", groupBox.IsChecked is null);
        Toggle(groupBox);
        Record($"{mode}-group-toggle-values", true, $"model={_group.IsChecked}; native={groupBox.IsChecked}");
        Check($"{mode}-group-activation", _group.IsChecked == true && groupBox.IsChecked == true);
        _group.IsChecked = null;
        Toggle(box);
        Check($"{mode}-one-accessible-request", _item.IsChecked && _item.SetCalls == calls + 1);
        Check($"{mode}-preview-focus-independent", ReferenceEquals(_gallery.ItemsView.SelectedItem, _other));
        _item.RejectChanges = true;
        Toggle(box);
        Check($"{mode}-rejected-request-restores-display", _item.IsChecked && box.IsChecked == true && _item.SetCalls == calls + 2);
        _item.RejectChanges = false;
    }

    /// <summary>Uses the native checkbox automation peer rather than invoking a private handler.</summary>
    /// <param name="box">The actual realized checkbox.</param>
    private static void Toggle(CheckBox box) =>
        ((IToggleProvider)new CheckBoxAutomationPeer(box).GetPattern(PatternInterface.Toggle)).Toggle();

    /// <summary>Waits a bounded interval for the actual template and its Loaded initialization.</summary>
    /// <param name="item">The exact source object whose checkbox is expected.</param>
    /// <returns>The realized native checkbox; throws if realization does not complete.</returns>
    private async Task<CheckBox> WaitForCheckAsync(object item)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(30);
            if (FindCheck(item) is { IsLoaded: true } box) return box;
        }
        throw new TimeoutException("Gallery check did not realize.");
    }

    /// <summary>Finds a realized checkbox by reference identity without relying on duplicate labels.</summary>
    /// <param name="item">The tile or group identity.</param>
    /// <returns>The matching native check or null while unrealized.</returns>
    private CheckBox? FindCheck(object item)
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(_gallery);
        while (pending.TryPop(out var node))
        {
            if (node is CheckBox box && ReferenceEquals(box.DataContext, item)) return box;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }
        return null;
    }

    /// <summary>Records an observed invariant and stops the fixture on its first failure.</summary>
    /// <param name="name">Stable assertion name.</param>
    /// <param name="passed">The observed result.</param>
    private void Check(string name, bool passed)
    {
        _checks++;
        Record(name, passed);
        if (!passed) throw new InvalidOperationException(name);
    }

    /// <summary>Appends bounded evidence without replacing an earlier run.</summary>
    /// <param name="name">Assertion or terminal stage.</param>
    /// <param name="passed">Whether the observation passed.</param>
    /// <param name="detail">Optional failure or final count.</param>
    private void Record(string name, bool passed, string? detail = null) =>
        File.AppendAllText(_receipt, JsonSerializer.Serialize(new { name, passed, detail }) + Environment.NewLine);
}
