using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Provides the explicit fallback for external playback backends that cannot attach to MediaPlayerElement.</summary>
/// <remarks>The source owner disposes sessions. Leaving the visible pane stops its backend; localization preserves the displayed state.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class ExternalPlaybackTransport : UserControl, IDisposable
{
    private readonly PlaybackController _controller = new();
    private readonly PresentationActivity _activity;
    private CancellationTokenSource _playCancellation = new();
    private readonly Button _playPause = new() { MinWidth = 40, Padding = new Thickness(8) };
    private readonly Button _stop = new() { MinWidth = 40, Padding = new Thickness(8), Content = new FontIcon { Glyph = "\uE71A", FontSize = 14 } };
    private readonly FontIcon _playIcon = new() { Glyph = "\uE768", FontSize = 16 };
    private readonly Slider _position = new() { Minimum = 0, Maximum = 1000, IsThumbToolTipEnabled = false };
    private readonly Slider _volume = new() { Minimum = 0, Maximum = 100, Width = 100, Value = 100, IsThumbToolTipEnabled = false };
    private readonly TextBlock _elapsed = new() { Text = "0:00", FontSize = 11 };
    private readonly TextBlock _duration = new() { Text = "0:00", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private IStringCatalog _strings = PlaybackStrings.Create();
    private IPlaybackSession? _session;
    private LocalizationController? _localization;
    private string _automationPrefix = "Playback";
    private string? _commandError;
    private bool _updating;
    private bool _disposed;

    /// <summary>Creates the external-backend fallback; native audio and video use stock MediaPlayerElement controls.</summary>
    public ExternalPlaybackTransport()
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(_position);
        var times = new Grid();
        times.Children.Add(_elapsed);
        times.Children.Add(_duration);
        panel.Children.Add(times);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        _playPause.Content = _playIcon;
        actions.Children.Add(_stop);
        actions.Children.Add(_playPause);
        actions.Children.Add(_volume);
        panel.Children.Add(actions);
        panel.Children.Add(_error);
        Content = panel;
        _playPause.Click += OnPlayPause;
        _stop.Click += OnStop;
        _position.ValueChanged += OnSeek;
        _volume.ValueChanged += OnVolume;
        _controller.Changed += OnPlaybackChanged;
        Loaded += OnLoaded;
        UpdateAutomationIds();
        Refresh();
        _activity = new PresentationActivity(this, OnPresentationDeactivated);
    }

    /// <summary>The borrowed source; assigning another source cancels this control's obsolete commands.</summary>
    public IPlaybackSession? Session
    {
        get => _session;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_session, value)) return;
            _session = value;
            _commandError = null;
            _controller.SetSession(value);
        }
    }

    /// <summary>An invariant prefix for the child automation IDs PlayPause, Stop, Position and Volume.</summary>
    public string AutomationPrefix
    {
        get => _automationPrefix;
        set { ArgumentException.ThrowIfNullOrWhiteSpace(value); _automationPrefix = value; UpdateAutomationIds(); }
    }

    /// <summary>The displayed linear volume; set before attaching a source to apply an application's stored preference.</summary>
    public double Volume
    {
        get => _volume.Value / 100;
        set
        {
            if (!double.IsFinite(value) || value is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(value));
            _updating = true;
            try { _volume.Value = value * 100; }
            finally { _updating = false; }
        }
    }

    /// <summary>Raised only after an explicit volume gesture completes for the current source.</summary>
    public event EventHandler<double>? VolumeChanged;

    /// <summary>Connects the window-owned display language without changing playback or source identity.</summary>
    public void SetLocalization(LocalizationController? localization)
    {
        if (ReferenceEquals(_localization, localization)) return;
        if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
        _localization = localization;
        if (localization is not null) localization.Language.Changed += OnLanguageChanged;
        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Refreshes retained captions from a playback catalog while preserving transport state.</summary>
    public void RefreshLocalization(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        _strings = strings;
        if (!_disposed) Refresh();
    }

    /// <summary>Removes this control's subscriptions without stopping or disposing its borrowed source.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _activity.Dispose();
        try
        {
            _playCancellation.Cancel();
        }
        finally
        {
            _playCancellation.Dispose();
            Loaded -= OnLoaded;
            if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
            _localization = null;
            _controller.Changed -= OnPlaybackChanged;
            try { _controller.Dispose(); }
            finally { _session = null; }
        }
    }

    /// <summary>Discovers the nearest window's localization context after the control is mounted.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args) => SetLocalization(Slfx77.Multitool.WinUI.Localization.Localization.GetContext(this));

    /// <summary>Composes shared playback strings using the owning window's selected display language.</summary>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_localization is not null)
            RefreshLocalization(PlaybackStrings.Create(_localization.Language.Culture, _localization.Language.IsPseudoLocalized));
    }

    /// <summary>Marshals immutable playback notifications to this control's dispatcher.</summary>
    private void OnPlaybackChanged(object? sender, EventArgs args)
    {
        if (DispatcherQueue.HasThreadAccess) Refresh();
        else DispatcherQueue.TryEnqueue(Refresh);
    }

    /// <summary>Renders source state without invoking seek, volume or playback commands.</summary>
    private void Refresh()
    {
        if (_disposed) return;
        var state = _controller.Snapshot;
        var playing = state.State == PlaybackState.Playing;
        var action = playing ? PlaybackCapabilities.Pause : PlaybackCapabilities.Play;
        _playIcon.Glyph = playing ? "\uE769" : "\uE768";
        SetCommand(_playPause, state.Capabilities.HasFlag(action), playing ? "Playback.Pause" : "Playback.Play");
        SetCommand(_stop, state.Capabilities.HasFlag(PlaybackCapabilities.Stop), "Playback.Stop");
        var canSeek = state.Capabilities.HasFlag(PlaybackCapabilities.Seek) && state.Duration is { Ticks: > 0 };
        SetCommand(_position, canSeek, "Playback.Position");
        SetCommand(_volume, state.Capabilities.HasFlag(PlaybackCapabilities.Volume), "Playback.Volume");
        _updating = true;
        try
        {
            _position.Value = state.Duration is { Ticks: > 0 } duration
                ? Math.Clamp(state.Position.Ticks / (double)duration.Ticks * 1000, 0, 1000) : 0;
            if (state.Capabilities.HasFlag(PlaybackCapabilities.Volume))
                _volume.Value = double.IsFinite(state.Volume) ? Math.Clamp(state.Volume, 0, 1) * 100 : 100;
        }
        finally { _updating = false; }
        _elapsed.Text = FormatTime(state.Position);
        _duration.Text = state.Duration is { } total ? FormatTime(total) : "";
        AutomationProperties.SetName(_duration, state.Duration is null ? _strings.GetString("Playback.UnknownDuration") : _duration.Text);
        var error = _commandError ?? state.ErrorMessage;
        _error.Text = error is null ? "" : _strings.Format("Playback.Error", error);
        _error.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Applies a supported command's visibility, accessible name and tooltip together.</summary>
    private void SetCommand(Control control, bool available, string key)
    {
        control.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        control.IsEnabled = available;
        var text = _strings.GetString(key);
        AutomationProperties.SetName(control, text);
        ToolTipService.SetToolTip(control, text);
    }

    /// <summary>Assigns stable automation identities independently of current language.</summary>
    private void UpdateAutomationIds()
    {
        AutomationProperties.SetAutomationId(_playPause, _automationPrefix + ".PlayPause");
        AutomationProperties.SetAutomationId(_stop, _automationPrefix + ".Stop");
        AutomationProperties.SetAutomationId(_position, _automationPrefix + ".Position");
        AutomationProperties.SetAutomationId(_volume, _automationPrefix + ".Volume");
        AutomationProperties.SetAutomationId(_elapsed, _automationPrefix + ".Elapsed");
        AutomationProperties.SetAutomationId(_duration, _automationPrefix + ".Duration");
        AutomationProperties.SetAutomationId(_error, _automationPrefix + ".Error");
    }

    /// <summary>Dispatches the current play/pause action through the shared controller.</summary>
    private async void OnPlayPause(object sender, RoutedEventArgs args)
    {
        if (!_activity.IsActive)
        {
            return;
        }

        var token = _playCancellation.Token;
        await RunCommandAsync(() => _controller.TogglePlayPauseAsync(token), token);
    }

    /// <summary>Cancels an obsolete pending play and dispatches the backend's existing stop/reset command on pane departure.</summary>
    private async void OnPresentationDeactivated()
    {
        if (_disposed)
        {
            return;
        }

        var previous = _playCancellation;
        _playCancellation = new CancellationTokenSource();
        try
        {
            await RunCommandAsync(() =>
            {
                previous.Cancel();
                return ValueTask.FromResult(true);
            });
        }
        finally
        {
            previous.Dispose();
            await RunCommandAsync(() => _controller.StopAsync());
        }
    }

    /// <summary>Dispatches stop through the shared controller.</summary>
    private async void OnStop(object sender, RoutedEventArgs args) => await RunCommandAsync(() => _controller.StopAsync());

    /// <summary>Converts a user timeline gesture to source time without feeding state refreshes back into the backend.</summary>
    private async void OnSeek(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_updating || _disposed || _controller.Snapshot.Duration is not { Ticks: > 0 } duration) return;
        var position = TimeSpan.FromTicks((long)(duration.Ticks * (args.NewValue / 1000)));
        await RunCommandAsync(() => _controller.SeekAsync(position));
    }

    /// <summary>Applies an explicit user volume gesture and notifies preference owners after successful completion.</summary>
    private async void OnVolume(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_updating || _disposed) return;
        var volume = args.NewValue / 100;
        if (await RunCommandAsync(() => _controller.SetVolumeAsync(volume))) VolumeChanged?.Invoke(this, volume);
    }

    /// <summary>Reports current-source command failures in the shared control; obsolete failures are discarded by the controller.</summary>
    private async ValueTask<bool> RunCommandAsync(Func<ValueTask<bool>> command, CancellationToken expectedCancellation = default)
    {
        try
        {
            _commandError = null;
            var completed = await command();
            Refresh();
            return completed;
        }
        catch (OperationCanceledException) when (expectedCancellation.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            if (!_disposed) { _commandError = ex.Message; Refresh(); }
            return false;
        }
    }

    /// <summary>Formats source time as invariant clock notation without truncating recordings longer than one hour.</summary>
    private static string FormatTime(TimeSpan time)
    {
        if (time < TimeSpan.Zero) time = TimeSpan.Zero;
        return time.TotalHours >= 1
            ? string.Create(CultureInfo.InvariantCulture, $"{(long)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{time.Minutes}:{time.Seconds:00}");
    }
}
