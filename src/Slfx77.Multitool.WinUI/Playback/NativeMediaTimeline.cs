using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Playback;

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
    private ToolTip? _thumbToolTip;
    private readonly Border _captionHost;
    private readonly NativeMediaTimeConverter _converter;
    private MediaPlaybackSession? _session;
    private Slider? _slider;
    private CommandBar? _commands;
    private Thumb? _thumb;
    private bool _disposed;

    /// <summary>Creates retained presentation objects whose displayed position comes from the native slider.</summary>
    internal NativeMediaTimeline()
    {
        _converter = new NativeMediaTimeConverter(this);
        _captionHost = new Border { Child = _caption, Height = 40 };
        AutomationProperties.SetAutomationId(_caption, "Playback.ElapsedAndDuration");

    }

    /// <summary>Moves duration observation to the current borrowed player without changing its playback state.</summary>
    /// <param name="session">The current player's session, or null before that player is disposed.</param>
    internal void SetSession(MediaPlaybackSession? session)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(_session, session)) return;
        if (_session is not null) _session.NaturalDurationChanged -= OnDurationChanged;
        _session = session;
        if (_session is not null) _session.NaturalDurationChanged += OnDurationChanged;
        DismissTransientUi();
        Refresh();
        RefreshTooltipBinding();
    }

    /// <summary>Configures existing native parts after their SDK template has initialized.</summary>
    /// <param name="slider">The SDK seek slider, whose current value and range remain native-owned.</param>
    /// <param name="commands">The SDK command bar, whose supported Content slot hosts the time caption.</param>
    internal void Attach(Slider slider, CommandBar commands)
    {
        if (_disposed) return;
        DetachTemplate();
        _slider = slider;
        _commands = commands;
        commands.Content = _captionHost;
        slider.ThumbToolTipValueConverter = _converter;
        slider.IsThumbToolTipEnabled = true;
        slider.ValueChanged += OnSliderValueChanged;
        slider.Loaded += OnSliderLoaded;
        // Keep the SDK's accessible seek name; the marker itself receives the timestamp tooltip.
        ToolTipService.SetToolTip(slider, null);
        if (slider.IsLoaded) AttachThumb();
        Refresh();
    }

    /// <summary>Removes observers from retired template parts without releasing the borrowed session.</summary>
    internal void DetachTemplate()
    {
        DismissTransientUi();
        DetachThumb();
        if (_slider is not null)
        {
            _slider.ValueChanged -= OnSliderValueChanged;
            _slider.Loaded -= OnSliderLoaded;
            _slider.ThumbToolTipValueConverter = null;
            _slider.IsThumbToolTipEnabled = false;
        }
        if (_commands is not null && ReferenceEquals(_commands.Content, _captionHost)) _commands.Content = null;
        _slider = null;
        _commands = null;
    }

    /// <summary>Closes the actual SDK marker tooltip before navigation, source replacement or retemplating.</summary>
    internal void DismissTransientUi()
    {
        if (_thumbToolTip is not null) _thumbToolTip.IsOpen = false;
    }

    /// <summary>Retires the session and all native-part observers without disposing or stopping the borrowed player.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        SetSession(null);
        DetachTemplate();
        _disposed = true;
    }

    /// <summary>Converts a native range position to a duration-bound timestamp without writing to the slider or player.</summary>
    /// <param name="value">A current native slider value.</param>
    /// <returns>The formatted position, or a visible unknown-time marker when no finite duration is available.</returns>
    internal string FormatPosition(double value)
    {
        var duration = _session?.NaturalDuration ?? TimeSpan.Zero;
        if (_slider is null || duration <= TimeSpan.Zero || !double.IsFinite(value)
            || !double.IsFinite(_slider.Minimum) || !double.IsFinite(_slider.Maximum)
            || _slider.Maximum <= _slider.Minimum) return "--:--";
        var fraction = Math.Clamp((value - _slider.Minimum) / (_slider.Maximum - _slider.Minimum), 0, 1);
        return FormatTime(TimeSpan.FromTicks((long)((decimal)fraction * duration.Ticks)));
    }

    /// <summary>Formats elapsed time in minutes and seconds, adding hours when the duration reaches one hour.</summary>
    /// <param name="time">A nonnegative media position or duration.</param>
    /// <returns>A culture-invariant timestamp suitable for native timeline values.</returns>
    internal static string FormatTime(TimeSpan time)
    {
        var seconds = Math.Max(0, time.Ticks / TimeSpan.TicksPerSecond);
        return seconds >= 3600
            ? string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    /// <summary>Updates existing display objects from the actual native range and current source duration.</summary>
    private void Refresh()
    {
        var duration = _session?.NaturalDuration ?? TimeSpan.Zero;
        var position = _session is null || _slider is null ? "0:00" : FormatPosition(_slider.Value);
        _caption.Text = position + " / " + (duration > TimeSpan.Zero ? FormatTime(duration) : "--:--");
        if (_session is null || duration <= TimeSpan.Zero) DismissTransientUi();
    }

    /// <summary>Refreshes both ordinary playback and in-progress native scrubbing without starting a second clock.</summary>
    /// <param name="sender">The retained SDK slider.</param>
    /// <param name="args">The native range update, including pending pointer or keyboard seeks.</param>
    private void OnSliderValueChanged(object sender, RangeBaseValueChangedEventArgs args) => Refresh();

    /// <summary>Rechecks duration on the UI thread and rejects notifications from a replaced source.</summary>
    /// <param name="sender">The native session whose duration changed.</param>
    /// <param name="args">The native duration notification.</param>
    private void OnDurationChanged(MediaPlaybackSession sender, object args) => _caption.DispatcherQueue.TryEnqueue(() =>
    {
        if (!_disposed && ReferenceEquals(sender, _session))
        {
            Refresh();
            RefreshTooltipBinding();
        }
    });

    /// <summary>Attaches stationary hover presentation after the SDK has created the actual slider thumb.</summary>
    /// <param name="sender">The existing SDK slider.</param>
    /// <param name="args">The native loaded notification.</param>
    private void OnSliderLoaded(object sender, RoutedEventArgs args) => AttachThumb();

    /// <summary>Opens the existing SDK timestamp tooltip when a pointer rests on the native marker.</summary>
    /// <param name="sender">The current native horizontal thumb.</param>
    /// <param name="args">The pointer entering the marker.</param>
    private void OnThumbPointerEntered(object sender, PointerRoutedEventArgs args)
    {
        if (_disposed || _thumbToolTip is null || (_session?.NaturalDuration ?? TimeSpan.Zero) <= TimeSpan.Zero) return;
        RefreshTooltipBinding();
        _thumbToolTip.IsOpen = true;
    }

    /// <summary>Closes stationary hover while leaving live drag popup lifetime to the native slider.</summary>
    /// <param name="sender">The current native horizontal thumb.</param>
    /// <param name="args">The pointer leaving the marker.</param>
    private void OnThumbPointerExited(object sender, PointerRoutedEventArgs args)
    {
        if (_thumb?.IsDragging != true) DismissTransientUi();
    }

    /// <summary>Finds the verified marker and borrows its existing converter-backed SDK tooltip.</summary>
    private void AttachThumb()
    {
        if (_slider is null) return;
        _slider.ApplyTemplate();
        DetachThumb();
        _thumb = FindThumb(_slider);
        if (_thumb is null) return;
        _thumbToolTip = ToolTipService.GetToolTip(_thumb) as ToolTip;
        _thumb.PointerEntered += OnThumbPointerEntered;
        _thumb.PointerExited += OnThumbPointerExited;
        if (_thumbToolTip is not null)
        {
            _thumbToolTip.Placement = PlacementMode.Bottom;
            AutomationProperties.SetAutomationId(_thumbToolTip, "Playback.PositionToolTip");
        }
        RefreshTooltipBinding();
    }

    /// <summary>Retires hover observers without replacing or removing the SDK's attached tooltip.</summary>
    private void DetachThumb()
    {
        DismissTransientUi();
        if (_thumb is not null)
        {
            _thumb.PointerEntered -= OnThumbPointerEntered;
            _thumb.PointerExited -= OnThumbPointerExited;
        }
        _thumb = null;
        _thumbToolTip = null;
    }

    /// <summary>Refreshes the native tooltip's existing text when duration changes but its range value does not.</summary>
    private void RefreshTooltipBinding()
    {
        if (_slider is null || _thumbToolTip?.Content is not TextBlock text) return;
        text.SetBinding(TextBlock.TextProperty, new Binding
        {
            Source = _slider,
            Path = new PropertyPath(nameof(Slider.Value)),
            Mode = BindingMode.OneWay,
            Converter = _converter
        });
    }

    /// <summary>Locates the SDK horizontal thumb without modifying its template, gestures or automation peer.</summary>
    /// <param name="parent">The current native slider subtree.</param>
    /// <returns>The existing horizontal thumb, or null while its template has not been applied.</returns>
    private static Thumb? FindThumb(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is Thumb { Name: "HorizontalThumb" } thumb) return thumb;
            if (FindThumb(child) is { } descendant) return descendant;
        }
        return null;
    }
}
