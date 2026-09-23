using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises the native browser cache action against a tiny, independently owned disk cache.</summary>
/// <remarks>No settings or application caches are opened. The caller must impose an external process timeout.</remarks>
internal sealed class ThumbnailCacheProbeWindow : Window, IAsyncDisposable
{
    private readonly string _receipt;
    private readonly string _cachePath;
    private readonly ApplicationThumbnailCache _cache;
    private readonly ThumbnailCacheControl _action = new();
    private readonly BrowserFilterToolbar _toolbar = new();
    private readonly ThumbnailGallery _gallery = new();
    private readonly CheckProbeTile _tile = new() { DisplayName = "Retained artwork" };
    private readonly LocalizationController _localization = new(new DisplayLanguage(SharedStrings.Create, language: "en-US"));
    private readonly Grid _root = new() { Padding = new Thickness(12), RowSpacing = 8 };
    private readonly WindowLifetime _lifetime;
    private readonly TaskCompletionSource _activated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? _run;
    private FileStream? _heldLease;
    private int _checks;
    private bool _failed;

    /// <summary>Reserves fresh evidence and creates retained controls without initializing thumbnail storage.</summary>
    /// <param name="receipt">A new JSON-lines file beneath an existing output directory.</param>
    /// <exception cref="IOException">The evidence file cannot be exclusively created.</exception>
    public ThumbnailCacheProbeWindow(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _cachePath = Path.Combine(Path.GetDirectoryName(_receipt)!, "thumbnail-cache-probe-" + Guid.NewGuid().ToString("N"));
        _cache = new ApplicationThumbnailCache("ControlGallery", _cachePath);
        _action.Initialize(_cache, _localization, "ThumbnailCacheProbe.Clear");
        _toolbar.Actions = _action;
        _gallery.ItemsView.ItemsSource = new[] { _tile };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.Children.Add(_toolbar);
        Grid.SetRow(_gallery, 1);
        _root.Children.Add(_gallery);
        var content = new ContentControl
        {
            Content = _root, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        Content = content;
        Title = "Browser thumbnail cache probe";
        AppWindow.Resize(new SizeInt32(640, 420));
        _lifetime = new WindowLifetime(this, content, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Activated += OnActivated;
    }

    /// <summary>Observes native activation before the fixture requests a popup.</summary>
    /// <param name="sender">This fixture window.</param>
    /// <param name="args">The actual native activation state.</param>
    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated) _activated.TrySetResult();
    }

    /// <summary>Runs the bounded fixture after native mounting and requests ordinary coordinated closure.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The initial native loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Checks actual native presentation and cache operations, retaining any failure before owner cleanup.</summary>
    /// <returns>Completion after the assertions or first observed failure.</returns>
    private async Task RunAsync()
    {
        try
        {
            await _activated.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await _toolbar.InitializeAsync(_gallery, _localization);
            Check("initialize-does-not-open-storage", !Directory.Exists(_cachePath));
            _toolbar.Query = "retained query";
            _gallery.ViewMode = BrowserViewMode.List;
            _gallery.ItemsView.SelectedItem = _tile;
            _tile.Publish(true);
            var button = (DropDownButton)_toolbar.FindName("ActionsButton");
            var flyout = (Flyout)button.Flyout;
            var heading = (TextBlock)((StackPanel)flyout.Content).Children[0];
            var clear = (Button)((StackPanel)_action.Content).Children[0];
            var initialCaption = clear.Content as string;
            _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
            Check("unopened-actions-follow-language", !_action.IsLoaded && !flyout.IsOpen &&
                clear.Content as string != initialCaption &&
                clear.Content as string == _localization.Language.GetString("ThumbnailCache.Clear") &&
                AutomationProperties.GetName(button) == _localization.Language.GetString("Browser.Actions") &&
                ToolTipService.GetToolTip(button) as string == heading.Text &&
                heading.Text == _localization.Language.GetString("Browser.Actions"));

            var disk = await Task.Run(() => _cache.TryOpen())
                ?? throw new IOException(_cache.LastError ?? "Fixture cache did not open.");
            var key = new ThumbnailCacheKey("native-cache-action"u8.ToArray());
            var pixels = new DecodedImage(1, 1, new byte[] { 23, 47, 71, 255 });
            Check("fixture-stores-real-thumbnail", await Task.Run(() => disk.TryStore(key, pixels)));
            var retained = await Task.Run(() => disk.TryRead(key))
                ?? throw new IOException("Stored fixture thumbnail was not readable.");
            HoldFirstShard();
            var clearing = _action.ClearAsync();
            Check("concurrent-clear-shares-admitted-task", !clearing.IsCompleted &&
                ReferenceEquals(clearing, _action.ClearAsync()));
            ReleaseLease();
            await clearing.WaitAsync(TimeSpan.FromSeconds(5));
            Check("clear-removes-storage-retains-owned-pixels", await Task.Run(() => disk.TryRead(key)) is null &&
                retained.Pixels.Span.SequenceEqual(pixels.Pixels.Span) && _cache.LastError is null);
            Check("clear-retains-browser-state", BrowserStateRetained());

            await OpenActionsAsync(flyout, button);
            Check("native-actions-flyout-opens", flyout.IsOpen && _action.IsLoaded && button.Visibility == Visibility.Visible);
            await CloseActionsAsync(flyout, () => _toolbar.Visibility = Visibility.Collapsed);
            Check("deactivation-dismisses-detached-actions", !flyout.IsOpen && BrowserStateRetained());
            _toolbar.Visibility = Visibility.Visible;
            await WaitForLayoutAsync();
            await OpenActionsAsync(flyout, button);
            await CloseActionsAsync(flyout, () => _toolbar.Actions = null);
            Check("replacement-dismisses-and-hides-actions", !flyout.IsOpen && button.Visibility == Visibility.Collapsed);
            await CheckRetirementAsync();
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
    }

    /// <summary>Waits for actual popup opening and content mounting instead of assuming one dispatcher turn is sufficient.</summary>
    /// <param name="flyout">The existing borrowed action popup.</param>
    /// <param name="target">Its native toolbar command.</param>
    /// <returns>Completion after both native events, with a bounded timeout and detached observers on every exit.</returns>
    private async Task OpenActionsAsync(Flyout flyout, FrameworkElement target)
    {
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> onOpened = (_, _) => opened.TrySetResult();
        RoutedEventHandler onLoaded = (_, _) => loaded.TrySetResult();
        flyout.Opened += onOpened;
        _action.Loaded += onLoaded;
        if (_action.IsLoaded) loaded.TrySetResult();
        try
        {
            _root.UpdateLayout();
            flyout.ShowAt(target);
            await Task.WhenAll(opened.Task, loaded.Task).WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            Record("actions-open-timeout", false,
                $"opened={opened.Task.IsCompleted}; loaded={_action.IsLoaded}; isOpen={flyout.IsOpen}; " +
                $"toolbarLoaded={_toolbar.IsLoaded}; toolbarVisibility={_toolbar.Visibility}");
            throw;
        }
        finally
        {
            flyout.Opened -= onOpened;
            _action.Loaded -= onLoaded;
        }
    }

    /// <summary>Waits for the native close transition before reopening or reparenting borrowed flyout content.</summary>
    /// <param name="flyout">The open action popup whose owner is being changed.</param>
    /// <param name="deactivate">The actual toolbar visibility or content change under test.</param>
    /// <returns>Completion after the native Closed event, with a bounded timeout.</returns>
    private static async Task CloseActionsAsync(Flyout flyout, Action deactivate)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> onClosed = (_, _) => closed.TrySetResult();
        flyout.Closed += onClosed;
        try
        {
            deactivate();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { flyout.Closed -= onClosed; }
    }

    /// <summary>Remounts the borrowed action and reenters disposal from its enabled native property while storage work remains pending.</summary>
    /// <returns>Completion after the single retirement operation has drained the canceled worker.</returns>
    private async Task CheckRetirementAsync()
    {
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_action, 2);
        _root.Children.Add(_action);
        await WaitForLayoutAsync();
        HoldFirstShard();
        var pending = _action.ClearAsync();
        Check("replaced-action-remains-caller-owned", _action.IsLoaded && _action.IsEnabled && !pending.IsCompleted);
        var nested = new List<Task>();
        var registration = _action.RegisterPropertyChangedCallback(Control.IsEnabledProperty, (_, _) =>
        {
            if (_action.IsEnabled) return;
            nested.Add(_action.DisposeAsync().AsTask());
        });
        try
        {
            var retirement = _action.DisposeAsync().AsTask();
            var sameNestedTask = nested.Count > 0 && nested.All(task => ReferenceEquals(task, retirement));
            var sameRepeatedTask = ReferenceEquals(retirement, _action.DisposeAsync().AsTask());
            if (!sameNestedTask || !sameRepeatedTask)
                Record("reentrant-disposal-observation", false,
                    $"callbacks={nested.Count}; sameNestedTask={sameNestedTask}; " +
                    $"sameRepeatedTask={sameRepeatedTask}; loaded={_action.IsLoaded}; enabled={_action.IsEnabled}");
            Check("reentrant-disposal-shares-one-task", sameNestedTask && sameRepeatedTask);
            await retirement.WaitAsync(TimeSpan.FromSeconds(5));
            Check("disposal-drains-canceled-clear", pending.IsCompletedSuccessfully && !_action.IsEnabled &&
                _cache.LastError is null && BrowserStateRetained());
        }
        finally
        {
            _action.UnregisterPropertyChangedCallback(Control.IsEnabledProperty, registration);
            ReleaseLease();
        }
    }

    /// <summary>Reads retained native selection and query without enumerating or replacing its source.</summary>
    /// <returns>Whether every authored browser-state invariant remains intact.</returns>
    private bool BrowserStateRetained() => _toolbar.Query == "retained query" &&
        _gallery.ViewMode == BrowserViewMode.List && _tile.IsChecked &&
        ReferenceEquals(_gallery.ItemsView.SelectedItem, _tile);

    /// <summary>Holds the real first-shard file lease so clear cannot finish before repeated admission is checked.</summary>
    /// <remarks>The lease uses the existing cache storage contract; no worker timing or production test seam is required.</remarks>
    private void HoldFirstShard()
    {
        var shard = Path.Combine(_cachePath, "00");
        Directory.CreateDirectory(shard);
        _heldLease = new FileStream(Path.Combine(shard, ".lease"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    /// <summary>Releases only the fixture's exclusive storage lease, including on assertion failure.</summary>
    private void ReleaseLease()
    {
        _heldLease?.Dispose();
        _heldLease = null;
    }

    /// <summary>Waits for a real layout frame after restoring or reparenting native controls.</summary>
    /// <returns>A bounded frame completion without sleeping the UI thread.</returns>
    private async Task WaitForLayoutAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> onRendering = (_, _) => completion.TrySetResult();
        CompositionTarget.Rendering += onRendering;
        try
        {
            _root.UpdateLayout();
            await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { CompositionTarget.Rendering -= onRendering; }
    }

    /// <summary>Records a distinct observed invariant and stops on its first failure.</summary>
    /// <param name="name">The stable assertion identifier.</param>
    /// <param name="passed">The actual native or storage observation.</param>
    private void Check(string name, bool passed)
    {
        _checks++;
        Record(name, passed);
        if (!passed) throw new InvalidOperationException(name);
    }

    /// <summary>Retains failures from fixture execution or coordinated cleanup and sets the process failure result.</summary>
    /// <param name="error">The actual assertion, storage or disposal failure.</param>
    private void ReportFailure(Exception error)
    {
        _failed = true;
        Environment.ExitCode = 1;
        Record("failure", false, error.ToString());
    }

    /// <summary>Appends bounded JSON-line evidence without replacing any prior run.</summary>
    /// <param name="name">The invariant observation or terminal stage.</param>
    /// <param name="passed">The observed result.</param>
    /// <param name="detail">Optional actual failure or final assertion count.</param>
    private void Record(string name, bool passed, string? detail = null) =>
        File.AppendAllText(_receipt, JsonSerializer.Serialize(new { name, passed, detail }) + Environment.NewLine);

    /// <summary>Drains action work before removing the fixture's verified private storage and native owners.</summary>
    /// <returns>Completion of ordinary window cleanup, retaining a terminal evidence record.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _root.Loaded -= OnLoaded;
        Activated -= OnActivated;
        if (_run is not null) await _run;
        ReleaseLease();
        await _action.DisposeAsync();
        await _toolbar.DisposeAsync();
        _gallery.Dispose();
        _localization.Dispose();
        var expectedParent = Path.GetDirectoryName(_receipt)! + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(_cachePath).StartsWith(expectedParent, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(_cachePath).StartsWith("thumbnail-cache-probe-", StringComparison.Ordinal))
            throw new InvalidOperationException("The cache probe storage escaped its output directory.");
        if (Directory.Exists(_cachePath)) Directory.Delete(_cachePath, recursive: true);
        Record("completed", !_failed, $"checks={_checks}");
    }

    /// <summary>Uses the same retained cleanup operation as normal native window closure.</summary>
    /// <returns>The shared window lifetime's retirement completion.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
