using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Provides the explicit fallback for external playback backends that cannot attach to MediaPlayerElement.</summary>
/// <remarks>
///     The source owner disposes sessions. Leaving the visible pane stops its backend; localization preserves the
///     displayed state.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class ExternalPlaybackTransport : UserControl, IDisposable
{
    private readonly TextBox _absolutePosition = new()
        { MaxLength = PlaybackPositionParser.MaximumTextLength, MinWidth = 100 };

    private readonly Grid _absolutePositionPanel = new() { ColumnSpacing = 8 };
    private readonly PresentationActivity _activity;
    private readonly PlaybackController _controller = new();

    private readonly TextBlock _duration = new()
        { Text = "0:00", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right };

    private readonly TextBlock _elapsed = new() { Text = "0:00", FontSize = 11 };
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly FontIcon _playIcon = new() { Glyph = "\uE768", FontSize = 16 };
    private readonly Button _playPause = new() { MinWidth = 40, Padding = new Thickness(8) };
    private readonly Slider _position = new() { Minimum = 0, Maximum = 1000, IsThumbToolTipEnabled = false };
    private readonly Button _seekAbsolute = new();

    private readonly Button _stop = new()
        { MinWidth = 40, Padding = new Thickness(8), Content = new FontIcon { Glyph = "\uE71A", FontSize = 14 } };

    private readonly PlaybackTimelinePresentation _timeline;

    private readonly Slider _volume = new()
        { Minimum = 0, Maximum = 100, Width = 100, Value = 100, IsThumbToolTipEnabled = false };

    private string _automationPrefix = "Playback";
    private string? _commandError;
    private TimeSpan? _displayDuration;
    private bool _disposed;
    private TimeSpan? _dragDuration;
    private IPlaybackSession? _dragSession;
    private long _dragVersion;
    private LocalizationController? _localization;
    private CancellationTokenSource _playCancellation = new();
    private bool _positionInputInvalid;
    private IPlaybackSession? _session;
    private long _sessionVersion;
    private bool _showFractionalSeconds;
    private IStringCatalog _strings = PlaybackStrings.Create();
    private bool _updating;

    /// <summary>Creates the external-backend fallback; native audio and video use stock MediaPlayerElement controls.</summary>
    public ExternalPlaybackTransport()
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(_position);
        _absolutePositionPanel.ColumnDefinitions.Add(new ColumnDefinition
            { Width = new GridLength(1, GridUnitType.Star) });
        _absolutePositionPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _absolutePositionPanel.Children.Add(_absolutePosition);
        Grid.SetColumn(_seekAbsolute, 1);
        _absolutePositionPanel.Children.Add(_seekAbsolute);
        panel.Children.Add(_absolutePositionPanel);
        var times = new Grid();
        times.Children.Add(_elapsed);
        times.Children.Add(_duration);
        panel.Children.Add(times);
        var actions = new StackPanel
            { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        _playPause.Content = _playIcon;
        actions.Children.Add(_stop);
        actions.Children.Add(_playPause);
        actions.Children.Add(_volume);
        panel.Children.Add(actions);
        panel.Children.Add(_error);
        AutomationProperties.SetLiveSetting(_error, AutomationLiveSetting.Polite);
        Content = panel;
        _playPause.Click += OnPlayPause;
        _stop.Click += OnStop;
        _position.ValueChanged += OnSeek;
        _absolutePosition.KeyDown += OnAbsolutePositionKeyDown;
        _absolutePosition.TextChanged += OnAbsolutePositionTextChanged;
        _seekAbsolute.Click += OnSeekAbsolute;
        _volume.ValueChanged += OnVolume;
        _controller.Changed += OnPlaybackChanged;
        Loaded += OnLoaded;
        _timeline = new PlaybackTimelinePresentation(_position, FormatPosition, CanShowTimeline,
            _automationPrefix + ".PositionToolTip");
        _timeline.DragStarted += OnTimelineDragStarted;
        _timeline.DragCompleted += OnTimelineDragCompleted;
        _activity = new PresentationActivity(this, OnPresentationDeactivated);
        UpdateAutomationIds();
        Refresh();
    }

    /// <summary>The borrowed source; assigning another source cancels this control's obsolete commands.</summary>
    public IPlaybackSession? Session
    {
        get => _session;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_session, value))
            {
                return;
            }

            var version = ++_sessionVersion;
            _session = value;
            _commandError = null;
            _positionInputInvalid = false;
            _absolutePosition.Text = "";
            try
            {
                _timeline.CancelDrag();
            }
            finally
            {
                if (IsCurrentSession(version, value))
                {
                    _controller.SetSession(value);
                }
            }
        }
    }

    /// <summary>Whether timestamps append three millisecond digits; the native 0..1000 seek range remains unchanged.</summary>
    /// <remarks>The default is false. Extra display precision does not add frame stepping or finer native seek steps.</remarks>
    public bool ShowFractionalSeconds
    {
        get => _showFractionalSeconds;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_showFractionalSeconds == value)
            {
                return;
            }

            _showFractionalSeconds = value;
            Refresh();
            _timeline.RefreshFormat();
        }
    }

    /// <summary>
    ///     An invariant prefix for child automation IDs, including AbsolutePosition and SeekAbsolute for unknown-duration
    ///     sources.
    /// </summary>
    public string AutomationPrefix
    {
        get => _automationPrefix;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            _automationPrefix = value;
            UpdateAutomationIds();
        }
    }

    /// <summary>The displayed linear volume; set before attaching a source to apply an application's stored preference.</summary>
    public double Volume
    {
        get => _volume.Value / 100;
        set
        {
            if (!double.IsFinite(value) || value is < 0 or > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _updating = true;
            try
            {
                _volume.Value = value * 100;
            }
            finally
            {
                _updating = false;
            }
        }
    }

    /// <summary>Removes this control's subscriptions without stopping or disposing its borrowed source.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _sessionVersion++;
        _activity.Dispose();
        try
        {
            try
            {
                _timeline.CancelDrag();
            }
            finally
            {
                _playCancellation.Cancel();
            }
        }
        finally
        {
            _playCancellation.Dispose();
            Loaded -= OnLoaded;
            _absolutePosition.KeyDown -= OnAbsolutePositionKeyDown;
            _absolutePosition.TextChanged -= OnAbsolutePositionTextChanged;
            _seekAbsolute.Click -= OnSeekAbsolute;
            if (_localization is not null)
            {
                _localization.Language.Changed -= OnLanguageChanged;
            }

            _localization = null;
            _controller.Changed -= OnPlaybackChanged;
            try
            {
                _controller.Dispose();
            }
            finally
            {
                _session = null;
                _dragSession = null;
                _timeline.Dispose();
            }
        }
    }

    /// <summary>Raised only after an explicit volume gesture completes for the current source.</summary>
    public event EventHandler<double>? VolumeChanged;

    /// <summary>Connects the window-owned display language without changing playback or source identity.</summary>
    public void SetLocalization(LocalizationController? localization)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(_localization, localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = localization;
        if (localization is not null)
        {
            localization.Language.Changed += OnLanguageChanged;
        }

        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Refreshes retained captions from a playback catalog while preserving transport state.</summary>
    public void RefreshLocalization(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        _strings = strings;
        if (!_disposed)
        {
            Refresh();
        }
    }

    /// <summary>Discovers the nearest window's localization context after the control is mounted.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            SetLocalization(Localization.Localization.GetContext(this));
        }
    }

    /// <summary>Composes shared playback strings using the owning window's selected display language.</summary>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_localization is not null)
        {
            RefreshLocalization(PlaybackStrings.Create(_localization.Language.Culture,
                _localization.Language.IsPseudoLocalized));
        }
    }

    /// <summary>Marshals immutable playback notifications to this control's dispatcher.</summary>
    private void OnPlaybackChanged(object? sender, EventArgs args)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            Refresh();
        }
        else
        {
            DispatcherQueue.TryEnqueue(Refresh);
        }
    }

    /// <summary>Renders source state without invoking seek, volume or playback commands.</summary>
    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var version = _sessionVersion;
        var session = _session;
        var state = _controller.Snapshot;
        var canSeek = state.Capabilities.HasFlag(PlaybackCapabilities.Seek) && state.Duration is { Ticks: > 0 };
        if (!canSeek || (_timeline.IsDragging && (!ReferenceEquals(_dragSession, session) ||
                                                  _dragVersion != version ||
                                                  _dragDuration != state.Duration)))
        {
            _timeline.CancelDrag();
        }

        if (!IsCurrentSession(version, session))
        {
            return;
        }

        var playing = state.State == PlaybackState.Playing;
        var action = playing ? PlaybackCapabilities.Pause : PlaybackCapabilities.Play;
        _playIcon.Glyph = playing ? "\uE769" : "\uE768";
        SetCommand(_playPause, state.Capabilities.HasFlag(action), playing ? "Playback.Pause" : "Playback.Play");
        SetCommand(_stop, state.Capabilities.HasFlag(PlaybackCapabilities.Stop), "Playback.Stop");
        SetCommand(_position, canSeek, "Playback.Position");
        var canSeekAbsolute = state.Capabilities.HasFlag(PlaybackCapabilities.Seek) && state.Duration is null;
        if (!canSeekAbsolute)
        {
            _positionInputInvalid = false;
        }

        _absolutePositionPanel.Visibility = canSeekAbsolute ? Visibility.Visible : Visibility.Collapsed;
        SetCommand(_absolutePosition, canSeekAbsolute, "Playback.AbsolutePosition");
        SetCommand(_seekAbsolute, canSeekAbsolute, "Playback.SeekAbsolute");
        _absolutePosition.PlaceholderText = _strings.GetString("Playback.PositionFormat");
        AutomationProperties.SetHelpText(_absolutePosition, _strings.GetString("Playback.PositionFormat"));
        _seekAbsolute.Content = _strings.GetString("Playback.SeekAbsolute");
        SetCommand(_volume, state.Capabilities.HasFlag(PlaybackCapabilities.Volume), "Playback.Volume");
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            if (!_timeline.IsDragging)
            {
                _position.Value = state.Duration is { Ticks: > 0 } duration
                    ? Math.Clamp(state.Position.Ticks / (double)duration.Ticks * 1000, 0, 1000)
                    : 0;
            }

            if (state.Capabilities.HasFlag(PlaybackCapabilities.Volume))
            {
                _volume.Value = double.IsFinite(state.Volume) ? Math.Clamp(state.Volume, 0, 1) * 100 : 100;
            }
        }
        finally
        {
            _updating = wasUpdating;
        }

        _elapsed.Text = _timeline.IsDragging
            ? FormatPosition(_position.Value)
            : PlaybackTimelinePresentation.FormatTime(state.Position, _showFractionalSeconds);
        _duration.Text = state.Duration is { } total
            ? PlaybackTimelinePresentation.FormatTime(total, _showFractionalSeconds)
            : "";
        if (_displayDuration != state.Duration)
        {
            _displayDuration = state.Duration;
            _timeline.RefreshFormat();
        }

        AutomationProperties.SetName(_duration,
            state.Duration is null ? _strings.GetString("Playback.UnknownDuration") : _duration.Text);
        var error = _positionInputInvalid
            ? _strings.GetString("Playback.InvalidPosition")
            : _commandError ?? state.ErrorMessage;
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
        ToolTipService.SetToolTip(control, ReferenceEquals(control, _position) ? null : text);
    }

    /// <summary>Assigns stable automation identities independently of current language.</summary>
    private void UpdateAutomationIds()
    {
        AutomationProperties.SetAutomationId(_playPause, _automationPrefix + ".PlayPause");
        AutomationProperties.SetAutomationId(_stop, _automationPrefix + ".Stop");
        AutomationProperties.SetAutomationId(_position, _automationPrefix + ".Position");
        AutomationProperties.SetAutomationId(_absolutePosition, _automationPrefix + ".AbsolutePosition");
        AutomationProperties.SetAutomationId(_seekAbsolute, _automationPrefix + ".SeekAbsolute");
        AutomationProperties.SetAutomationId(_volume, _automationPrefix + ".Volume");
        AutomationProperties.SetAutomationId(_elapsed, _automationPrefix + ".Elapsed");
        AutomationProperties.SetAutomationId(_duration, _automationPrefix + ".Duration");
        AutomationProperties.SetAutomationId(_error, _automationPrefix + ".Error");
        _timeline.AutomationId = _automationPrefix + ".PositionToolTip";
    }

    /// <summary>Dispatches the current play/pause action through the shared controller.</summary>
    private async void OnPlayPause(object sender, RoutedEventArgs args)
    {
        if (!_activity.IsActive || _timeline.IsCancelingDrag)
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
        var version = _sessionVersion;
        var session = _session;
        _playCancellation = new CancellationTokenSource();
        try
        {
            await RunCommandAsync(() =>
            {
                try
                {
                    _timeline.CancelDrag();
                }
                finally
                {
                    previous.Cancel();
                }

                return ValueTask.FromResult(true);
            });
        }
        finally
        {
            previous.Dispose();
            if (IsCurrentSession(version, session))
            {
                await RunCommandAsync(() => _controller.StopAsync());
            }
        }
    }

    /// <summary>Dispatches stop through the shared controller.</summary>
    private async void OnStop(object sender, RoutedEventArgs args)
    {
        if (_disposed || _timeline.IsCancelingDrag)
        {
            return;
        }

        var version = _sessionVersion;
        var session = _session;
        await RunCommandAsync(async () =>
        {
            bool stopped;
            try
            {
                _timeline.CancelDrag();
            }
            finally
            {
                stopped = IsCurrentSession(version, session) && await _controller.StopAsync();
            }

            return stopped;
        });
    }

    /// <summary>Converts a user timeline gesture to source time without feeding state refreshes back into the backend.</summary>
    private async void OnSeek(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_updating || _disposed || _timeline.IsCancelingDrag || !_activity.IsActive ||
            !double.IsFinite(args.NewValue))
        {
            return;
        }

        var version = _sessionVersion;
        var session = _session;
        var state = _controller.Snapshot;
        if (!state.Capabilities.HasFlag(PlaybackCapabilities.Seek) ||
            state.Duration is not { Ticks: > 0 } duration)
        {
            return;
        }

        if (_timeline.IsDragging && (!ReferenceEquals(_dragSession, _session) ||
                                     _dragVersion != _sessionVersion || _dragDuration != duration))
        {
            return;
        }

        var position = GetTimelinePosition(args.NewValue, duration);
        _elapsed.Text = PlaybackTimelinePresentation.FormatTime(position, _showFractionalSeconds);
        if (!IsCurrentSession(version, session) || !_activity.IsActive || _timeline.IsCancelingDrag)
        {
            return;
        }

        var token = _playCancellation.Token;
        await RunCommandAsync(() => _controller.SeekAsync(position, token), token);
    }

    /// <summary>Seeks an unbounded timeline after an explicit button gesture.</summary>
    /// <param name="sender">The retained seek button.</param>
    /// <param name="args">The native click event.</param>
    private async void OnSeekAbsolute(object sender, RoutedEventArgs args)
    {
        await SeekAbsoluteAsync();
    }

    /// <summary>Commits an absolute position with Enter without submitting another pane's default command.</summary>
    /// <param name="sender">The retained position entry.</param>
    /// <param name="args">The native key event, handled only for Enter.</param>
    private async void OnAbsolutePositionKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.Enter)
        {
            return;
        }

        args.Handled = true;
        await SeekAbsoluteAsync();
    }

    /// <summary>Clears validation feedback when the user revises the position without issuing a seek.</summary>
    /// <param name="sender">The retained position entry.</param>
    /// <param name="args">The native text change event.</param>
    private void OnAbsolutePositionTextChanged(object sender, TextChangedEventArgs args)
    {
        if (!_positionInputInvalid)
        {
            return;
        }

        _positionInputInvalid = false;
        Refresh();
    }

    /// <summary>Validates one explicit absolute timestamp and routes it through the existing cancellable command owner.</summary>
    /// <returns>A task completing when validation or the current source's seek has finished.</returns>
    private async Task SeekAbsoluteAsync()
    {
        if (_disposed || !_activity.IsActive || _timeline.IsCancelingDrag)
        {
            return;
        }

        var version = _sessionVersion;
        var session = _session;
        var state = _controller.Snapshot;
        if (state.Duration is not null || !state.Capabilities.HasFlag(PlaybackCapabilities.Seek))
        {
            return;
        }

        if (!PlaybackPositionParser.TryParse(_absolutePosition.Text, out var position))
        {
            _positionInputInvalid = true;
            Refresh();
            return;
        }

        _positionInputInvalid = false;
        if (!IsCurrentSession(version, session) || !_activity.IsActive)
        {
            return;
        }

        var token = _playCancellation.Token;
        await RunCommandAsync(() => _controller.SeekAsync(position, token), token);
    }

    /// <summary>Applies an explicit user volume gesture and notifies preference owners after successful completion.</summary>
    private async void OnVolume(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_updating || _disposed || _timeline.IsCancelingDrag)
        {
            return;
        }

        var volume = args.NewValue / 100;
        if (await RunCommandAsync(() => _controller.SetVolumeAsync(volume)))
        {
            VolumeChanged?.Invoke(this, volume);
        }
    }

    /// <summary>
    ///     Reports current-source command failures in the shared control; obsolete failures are discarded by the
    ///     controller.
    /// </summary>
    private async ValueTask<bool> RunCommandAsync(Func<ValueTask<bool>> command,
        CancellationToken expectedCancellation = default)
    {
        var version = _sessionVersion;
        var session = _session;
        try
        {
            _commandError = null;
            var completed = await command();
            if (!IsCurrentSession(version, session))
            {
                return false;
            }

            Refresh();
            return completed;
        }
        catch (OperationCanceledException) when (expectedCancellation.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            if (IsCurrentSession(version, session))
            {
                _commandError = ex.Message;
                Refresh();
            }

            return false;
        }
    }

    /// <summary>Rejects an obsolete presentation continuation after a native callback changes or retires the borrowed source.</summary>
    /// <param name="version">The generation captured before invoking native callbacks.</param>
    /// <param name="session">The exact borrowed session in that generation.</param>
    /// <returns>Whether the same undisposed source binding still owns presentation and commands.</returns>
    private bool IsCurrentSession(long version, IPlaybackSession? session)
    {
        return !_disposed && version == _sessionVersion && ReferenceEquals(session, _session);
    }

    /// <summary>Reports whether an actual current source can display timeline hover at this presentation.</summary>
    /// <returns>True only for a mounted active source with a positive seekable duration.</returns>
    private bool CanShowTimeline()
    {
        return !_disposed && _activity.IsActive &&
               _controller.Snapshot is { Duration.Ticks: > 0 } state &&
               state.Capabilities.HasFlag(PlaybackCapabilities.Seek);
    }

    /// <summary>Formats the actual normalized native slider value using the current source duration.</summary>
    /// <param name="value">The native 0..1000 range position.</param>
    /// <returns>A source timestamp, or the existing unknown-time marker.</returns>
    private string FormatPosition(double value)
    {
        return double.IsFinite(value) && _controller.Snapshot.Duration is { Ticks: > 0 } duration
            ? PlaybackTimelinePresentation.FormatTime(GetTimelinePosition(value, duration), _showFractionalSeconds)
            : "--:--";
    }

    /// <summary>Maps the unchanged normalized slider range to bounded source ticks without overflowing the inclusive endpoint.</summary>
    /// <param name="value">A finite native range position.</param>
    /// <param name="duration">The positive current source duration.</param>
    /// <returns>The inclusive source time represented by that native value.</returns>
    private static TimeSpan GetTimelinePosition(double value, TimeSpan duration)
    {
        return TimeSpan.FromTicks((long)((decimal)Math.Clamp(value / 1000, 0, 1) * duration.Ticks));
    }

    /// <summary>Binds an actual thumb gesture to the current borrowed source and duration.</summary>
    /// <param name="sender">The retained native timeline presenter.</param>
    /// <param name="args">The actual thumb drag start.</param>
    private void OnTimelineDragStarted(object? sender, EventArgs args)
    {
        _dragSession = _session;
        _dragVersion = _sessionVersion;
        _dragDuration = _controller.Snapshot.Duration;
        if (!CanShowTimeline())
        {
            _timeline.CancelDrag();
        }
    }

    /// <summary>Releases gesture-only identity and restores the latest observed backend position without another seek.</summary>
    /// <param name="sender">The retained native timeline presenter.</param>
    /// <param name="args">The actual thumb completion or cancellation.</param>
    private void OnTimelineDragCompleted(object? sender, EventArgs args)
    {
        _dragSession = null;
        _dragDuration = null;
        Refresh();
        // Native IsDragging may settle after DragCompleted handlers; re-read current state after that callback returns.
        DispatcherQueue.TryEnqueue(Refresh);
    }
}
