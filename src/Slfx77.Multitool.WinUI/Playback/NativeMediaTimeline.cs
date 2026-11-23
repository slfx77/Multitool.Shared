using Windows.Media.Playback;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Formats the native timeline without supplying a clock, changing its range or issuing seek commands.</summary>
/// <remarks>The application retains player ownership. Template-part names are verified against WinUI 2.3.6.</remarks>
internal sealed class NativeMediaTimeline : IDisposable
{
    private readonly TextBlock _caption = new()
    {
        FontSize = 12,
        MaxWidth = 60,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(2, 0, 4, 0),
        Text = "0:00 / --:--"
    };

    private readonly Border _captionHost;
    private CommandBar? _commands;
    private bool _disposed;
    private PlaybackTimelinePresentation? _presentation;
    private MediaPlaybackSession? _session;
    private Slider? _slider;

    /// <summary>Creates retained presentation objects whose displayed position comes from the native slider.</summary>
    internal NativeMediaTimeline()
    {
        _captionHost = new Border { Child = _caption, Height = 40 };
        AutomationProperties.SetAutomationId(_caption, "Playback.ElapsedAndDuration");
    }

    /// <summary>Reports explicit SDK seek gestures, including same-value pointer and keyboard intent.</summary>
    internal event EventHandler? SeekRequested;

    /// <summary>Retires the session and all native-part observers without disposing or stopping the borrowed player.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        SetSession(null);
        DetachTemplate();
        _disposed = true;
        SeekRequested = null;
    }

    /// <summary>Moves duration observation to the current borrowed player without changing its playback state.</summary>
    /// <param name="session">The current player's session, or null before that player is disposed.</param>
    internal void SetSession(MediaPlaybackSession? session)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(_session, session))
        {
            return;
        }

        _presentation?.CancelDrag();
        if (_session is not null)
        {
            _session.NaturalDurationChanged -= OnDurationChanged;
        }

        _session = session;
        if (_session is not null)
        {
            _session.NaturalDurationChanged += OnDurationChanged;
        }

        DismissTransientUi();
        Refresh();
        _presentation?.RefreshFormat();
    }

    /// <summary>Configures existing native parts after their SDK template has initialized.</summary>
    /// <param name="slider">The SDK seek slider, whose current value and range remain native-owned.</param>
    /// <param name="commands">The SDK command bar, whose supported Content slot hosts the time caption.</param>
    internal void Attach(Slider slider, CommandBar commands)
    {
        if (_disposed)
        {
            return;
        }

        DetachTemplate();
        _slider = slider;
        _commands = commands;
        commands.Content = _captionHost;
        _presentation = new PlaybackTimelinePresentation(slider, FormatPosition,
            () => (_session?.NaturalDuration ?? TimeSpan.Zero) > TimeSpan.Zero, "Playback.PositionToolTip");
        _presentation.SeekGestureCompleted += OnSeekGestureCompleted;
        slider.ValueChanged += OnSliderValueChanged;
        Refresh();
    }

    /// <summary>Removes observers from retired template parts without releasing the borrowed session.</summary>
    internal void DetachTemplate()
    {
        DismissTransientUi();
        _presentation?.Dispose();
        _presentation = null;
        if (_slider is not null)
        {
            _slider.ValueChanged -= OnSliderValueChanged;
        }

        if (_commands is not null && ReferenceEquals(_commands.Content, _captionHost))
        {
            _commands.Content = null;
        }

        _slider = null;
        _commands = null;
    }

    /// <summary>Closes the actual SDK marker tooltip before navigation, source replacement or retemplating.</summary>
    internal void DismissTransientUi()
    {
        _presentation?.DismissTransientUi();
    }

    /// <summary>Retires pending pointer/key seek intent before a stock Stop resets the current source.</summary>
    internal void CancelSeekGesture()
    {
        _presentation?.CancelDrag();
    }

    /// <summary>Converts a native range position to a duration-bound timestamp without writing to the slider or player.</summary>
    /// <param name="value">A current native slider value.</param>
    /// <returns>The formatted position, or a visible unknown-time marker when no finite duration is available.</returns>
    internal string FormatPosition(double value)
    {
        var duration = _session?.NaturalDuration ?? TimeSpan.Zero;
        if (_slider is null || duration <= TimeSpan.Zero || !double.IsFinite(value)
            || !double.IsFinite(_slider.Minimum) || !double.IsFinite(_slider.Maximum)
            || _slider.Maximum <= _slider.Minimum)
        {
            return "--:--";
        }

        var fraction = Math.Clamp((value - _slider.Minimum) / (_slider.Maximum - _slider.Minimum), 0, 1);
        var ticks = decimal.Round((decimal)fraction * duration.Ticks, 0, MidpointRounding.ToEven);
        return FormatTime(TimeSpan.FromTicks((long)Math.Clamp(ticks, 0, duration.Ticks)));
    }

    /// <summary>Formats elapsed time in minutes and seconds, adding hours when the duration reaches one hour.</summary>
    /// <param name="time">A nonnegative media position or duration.</param>
    /// <returns>A culture-invariant timestamp suitable for native timeline values.</returns>
    internal static string FormatTime(TimeSpan time)
    {
        return PlaybackTimelinePresentation.FormatTime(time);
    }

    /// <summary>Updates existing display objects from the actual native range and current source duration.</summary>
    private void Refresh()
    {
        var duration = _session?.NaturalDuration ?? TimeSpan.Zero;
        var position = _session is null || _slider is null ? "0:00" : FormatPosition(_slider.Value);
        _caption.Text = position + " / " + (duration > TimeSpan.Zero ? FormatTime(duration) : "--:--");
        if (_session is null || duration <= TimeSpan.Zero)
        {
            DismissTransientUi();
        }
    }

    /// <summary>Refreshes both ordinary playback and in-progress native scrubbing without starting a second clock.</summary>
    /// <param name="sender">The retained SDK slider.</param>
    /// <param name="args">The native range update, including pending pointer or keyboard seeks.</param>
    private void OnSliderValueChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        Refresh();
    }

    /// <summary>Observes native seek intent without writing a position or substituting for the SDK command.</summary>
    private void OnSeekGestureCompleted(object? sender, EventArgs args)
    {
        if (!_disposed && _session is { CanSeek: true, NaturalDuration.Ticks: > 0 } &&
            ReferenceEquals(sender, _presentation))
        {
            SeekRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Rechecks duration on the UI thread and rejects notifications from a replaced source.</summary>
    /// <param name="sender">The native session whose duration changed.</param>
    /// <param name="args">The native duration notification.</param>
    private void OnDurationChanged(MediaPlaybackSession sender, object args)
    {
        _caption.DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && ReferenceEquals(sender, _session))
            {
                Refresh();
                _presentation?.RefreshFormat();
            }
        });
    }
}
