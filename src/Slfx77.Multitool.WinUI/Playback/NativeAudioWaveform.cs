using Windows.Media.Playback;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using WinRT;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Displays progressive channel envelopes and seeks through the same borrowed native playback session.</summary>
/// <remarks>The stock transport remains the player. This control owns neither a decoder nor a clock.</remarks>
[GeneratedWinRTExposedType]
public sealed partial class NativeAudioWaveform : UserControl, IDisposable
{
    /// <summary>The stock slider's track brushes for every visual state of the pinned SDK template.</summary>
    private static readonly string[] SeekTrackBrushKeys =
    [
        "SliderTrackFill", "SliderTrackFillPointerOver", "SliderTrackFillPressed", "SliderTrackFillDisabled",
        "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed",
        "SliderTrackValueFillDisabled"
    ];

    private readonly NativeWaveformDrawing _drawing;
    private readonly TextBlock _hoverTime = new() { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly Func<bool> _isActive;
    private readonly Grid _plot = new() { Visibility = Visibility.Collapsed };

    private readonly Slider _position = new()
    {
        Minimum = 0,
        Maximum = 1000,
        StepFrequency = 1,
        IsEnabled = false,
        Visibility = Visibility.Collapsed
    };

    private readonly TextBlock _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly PlaybackTimelinePresentation _timeline;
    private readonly Grid _captions = new() { ColumnSpacing = 8 };
    private readonly StackPanel _layout = new() { Spacing = 4, Margin = new Thickness(12, 0, 12, 0) };
    private bool _available;
    private bool _fitsPanel;
    private double _displayDuration;
    private bool _disposed;
    private TimeSpan _dragDuration;
    private MediaPlaybackSession? _dragSession;
    private string? _failure;
    private LocalizationController? _localization;
    private int _refreshQueued;
    private bool _seekFailed;
    private MediaPlaybackSession? _session;
    private IStringCatalog _strings = SharedStrings.Create();
    private bool _updating;

    /// <summary>Builds native range input above the existing transport, with independent per-channel geometry.</summary>
    /// <param name="isActive">The owning preview's existing pane-activity state.</param>
    internal NativeAudioWaveform(Func<bool> isActive)
    {
        _isActive = isActive;
        _drawing = new NativeWaveformDrawing(this);
        _plot.Children.Add(_drawing.View);
        _plot.Children.Add(_position);
        // Center the stock slider within the waveform, including taller multichannel plots.
        _position.VerticalAlignment = VerticalAlignment.Center;
        // The played layer and marker already show progress. An opaque track would cover a one-channel zero line,
        // where a quiet sound is drawn. The stock template, thumb, automation peer and gestures stay.
        foreach (var key in SeekTrackBrushKeys)
        {
            _position.Resources[key] = new SolidColorBrush(Colors.Transparent);
        }

        _layout.Children.Add(_plot);
        _captions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _captions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_hoverTime, 1);
        _captions.Children.Add(_status);
        _captions.Children.Add(_hoverTime);
        _layout.Children.Add(_captions);
        Content = _layout;
        AutomationProperties.SetAutomationId(this, "Playback.Waveform");
        AutomationProperties.SetAutomationId(_position, "Playback.Waveform.Position");
        AutomationProperties.SetAutomationId(_status, "Playback.Waveform.Status");
        AutomationProperties.SetAutomationId(_hoverTime, "Playback.Waveform.HoverTime");
        _timeline = new PlaybackTimelinePresentation(_position, FormatPosition, CanSeek,
            "Playback.Waveform.PositionToolTip");
        _timeline.DragStarted += OnDragStarted;
        _timeline.DragCompleted += OnDragCompleted;
        _timeline.SeekGestureCompleted += OnSeekGestureCompleted;
        _timeline.TrackLayoutChanged += OnTrackLayoutChanged;
        _position.ValueChanged += OnSeek;
        _position.PointerMoved += OnPointerMoved;
        _position.PointerExited += OnPointerExited;
        Unloaded += OnUnloaded;
        RefreshStatus();
    }

    /// <summary>The current immutable envelope, retained across language changes and ordinary navigation.</summary>
    public AudioWaveformEnvelope? Envelope { get; private set; }

    /// <summary>Whether the current waveform can replace the native transport's seek bar.</summary>
    internal bool IsSeekOverlayAvailable { get; private set; }

    /// <summary>Changes only when the current waveform gains or loses its usable seek overlay.</summary>
    internal event EventHandler? SeekOverlayAvailabilityChanged;

    /// <summary>Reports a successful explicit seek or a same-value gesture on the currently borrowed session.</summary>
    internal event EventHandler? SeekRequested;

    /// <summary>Detaches all borrowed-session and UI observers without changing or disposing the player.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        SetSession(null);
        _disposed = true;
        SetLocalization(null);
        _timeline.Dispose();
        _drawing.Dispose();
        _position.ValueChanged -= OnSeek;
        _position.PointerMoved -= OnPointerMoved;
        _position.PointerExited -= OnPointerExited;
        Unloaded -= OnUnloaded;
        SeekOverlayAvailabilityChanged = null;
        SeekRequested = null;
    }

    /// <summary>Draws the waveform in a low frame over the panel's width; its line of text shows only a failure.</summary>
    internal void UsePanelLayout(double height)
    {
        _fitsPanel = true;
        _layout.Margin = new Thickness(0);
        _drawing.PanelHeight = height;
        _plot.BorderThickness = new Thickness(1);
        _plot.Paint(Grid.BorderBrushProperty, "ExploreDividerBrush");
        _plot.Paint(Panel.BackgroundProperty, "ExploreSceneBrush");
        _plot.MinHeight = height;
        ArrangePanel();
    }

    /// <summary>Moves all native state observation to a new player before the old player can be disposed.</summary>
    internal void SetSession(MediaPlaybackSession? session)
    {
        CancelGesture();
        if (_session is not null)
        {
            _session.PositionChanged -= OnSessionChanged;
            _session.NaturalDurationChanged -= OnSessionChanged;
            _session.PlaybackStateChanged -= OnSessionChanged;
            _session.SeekableRangesChanged -= OnSessionChanged;
        }

        _session = session;
        _seekFailed = false;
        Envelope = null;
        _plot.Visibility = Visibility.Collapsed;
        _failure = null;
        _available = false;
        if (_session is not null)
        {
            _session.PositionChanged += OnSessionChanged;
            _session.NaturalDurationChanged += OnSessionChanged;
            _session.PlaybackStateChanged += OnSessionChanged;
            _session.SeekableRangesChanged += OnSessionChanged;
        }

        _drawing.SetEnvelope(null, 0);
        Refresh();
        RefreshStatus();
    }

    /// <summary>Records whether the current source supplies a waveform decoder without changing native playback.</summary>
    internal void SetAvailable(bool available)
    {
        _available = available;
        Refresh();
        RefreshStatus();
    }

    /// <summary>Publishes only after the owning session has checked source identity and cancellation.</summary>
    internal void SetEnvelope(AudioWaveformEnvelope envelope)
    {
        Envelope = envelope;
        _plot.Visibility = envelope.BinCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        _failure = null;
        _drawing.SetEnvelope(envelope, _session?.NaturalDuration.TotalSeconds ?? 0);
        Refresh();
        RefreshStatus();
    }

    /// <summary>Preserves native playback while exposing an unavailable or failed optional waveform.</summary>
    internal void SetFailure(string failure)
    {
        _failure = failure;
        Refresh();
        RefreshStatus();
    }

    /// <summary>Refreshes only localized metadata, retaining the same session and immutable envelope.</summary>
    internal void SetLocalization(LocalizationController? localization)
    {
        if (ReferenceEquals(localization, _localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = localization;
        if (_localization is not null)
        {
            _localization.Language.Changed += OnLanguageChanged;
        }

        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Cancels the native thumb gesture before source replacement, departure or Stop can reset position.</summary>
    internal void CancelGesture()
    {
        _timeline.CancelDrag();
        _dragSession = null;
        _hoverTime.Text = string.Empty;
    }

    /// <summary>Coalesces native notifications to at most one dispatcher refresh and rejects replaced sessions.</summary>
    private void OnSessionChanged(MediaPlaybackSession sender, object args)
    {
        if (Interlocked.Exchange(ref _refreshQueued, 1) != 0)
        {
            return;
        }

        if (!DispatcherQueue.TryEnqueue(() =>
            {
                Interlocked.Exchange(ref _refreshQueued, 0);
                if (!_disposed)
                {
                    Refresh();
                }
            }))
        {
            Interlocked.Exchange(ref _refreshQueued, 0);
        }
    }

    /// <summary>
    ///     Reads actual native position and seek capability without driving another clock or overwriting an active
    ///     gesture.
    /// </summary>
    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var duration = _session?.NaturalDuration ?? TimeSpan.Zero;
        var seekOverlayAvailable = _available && _failure is null && Envelope is { BinCount: > 0 } &&
                                   _session is { CanSeek: true, NaturalDuration.Ticks: > 0 };
        if (!seekOverlayAvailable || !CanSeek() || (_timeline.IsDragging &&
                                                    (!ReferenceEquals(_dragSession, _session) ||
                                                     _dragDuration != duration)))
        {
            CancelGesture();
        }

        _position.IsEnabled = seekOverlayAvailable;
        _position.Visibility = seekOverlayAvailable ? Visibility.Visible : Visibility.Collapsed;
        if (IsSeekOverlayAvailable != seekOverlayAvailable)
        {
            IsSeekOverlayAvailable = seekOverlayAvailable;
            SeekOverlayAvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_displayDuration != duration.TotalSeconds)
        {
            _displayDuration = duration.TotalSeconds;
            _drawing.SetEnvelope(Envelope, _displayDuration);
            _timeline.RefreshFormat();
        }

        if (_timeline.IsDragging)
        {
            return;
        }

        var position = _session?.Position ?? TimeSpan.Zero;
        var fraction = duration > TimeSpan.Zero ? position.Ticks / (double)duration.Ticks : 0;
        _updating = true;
        try
        {
            _position.Value = Math.Clamp(fraction, 0, 1) * 1000;
        }
        finally
        {
            _updating = false;
        }

        _drawing.SetPosition(fraction);
    }

    /// <summary>Writes only the current native session's position, preserving its existing play/pause intent.</summary>
    private void OnSeek(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_updating || _disposed || _timeline.IsCancelingDrag || !CanSeek())
        {
            return;
        }

        SeekToValue(args.NewValue);
    }

    /// <summary>Commits one explicit waveform position before notifying dependent preview owners.</summary>
    private void SeekToValue(double value)
    {
        var session = _session!;
        var duration = session.NaturalDuration;
        if (_timeline.IsDragging && (!ReferenceEquals(_dragSession, session) || _dragDuration != duration))
        {
            return;
        }

        var fraction = Math.Clamp(value / 1000, 0, 1);
        _hoverTime.Text = FormatPosition(value);
        _drawing.SetPosition(fraction);
        try
        {
            session.Position = TimeSpan.FromTicks((long)((decimal)fraction * duration.Ticks));
            _seekFailed = false;
        }
        catch (Exception error)
        {
            _seekFailed = true;
            if (ReferenceEquals(session, _session))
            {
                SetFailure(error.Message);
            }

            return;
        }

        if (ReferenceEquals(session, _session))
        {
            SeekRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Observes an explicit same-position gesture without issuing a duplicate native seek.</summary>
    private void OnSeekGestureCompleted(object? sender, EventArgs args)
    {
        if (_seekFailed || !CanSeek() || _timeline.IsCancelingDrag ||
            _session is not { PlaybackState: MediaPlaybackState.Paused } session)
        {
            return;
        }

        var fraction = Math.Clamp(_position.Value / 1000, 0, 1);
        var target = TimeSpan.FromTicks((long)((decimal)fraction * session.NaturalDuration.Ticks));
        if (session.Position == target)
        {
            SeekRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Shows live source time under a pointer; the native thumb keeps its existing scrubbing tooltip.</summary>
    private void OnPointerMoved(object sender, PointerRoutedEventArgs args)
    {
        if (!CanSeek() || _timeline.IsDragging || _position.ActualWidth <= 0)
        {
            return;
        }

        var width = _position.ActualWidth - _timeline.ThumbWidth;
        if (width <= 0)
        {
            return;
        }

        var fraction = (args.GetCurrentPoint(_position).Position.X - _timeline.ThumbWidth / 2) / width;
        _hoverTime.Text = FormatPosition(Math.Clamp(fraction, 0, 1) * 1000);
    }

    /// <summary>Retires hover text after pointer departure while keeping drag feedback live.</summary>
    private void OnPointerExited(object sender, PointerRoutedEventArgs args)
    {
        if (!_timeline.IsDragging)
        {
            _hoverTime.Text = string.Empty;
        }
    }

    /// <summary>Captures exact native source and duration identity at the beginning of a thumb gesture.</summary>
    private void OnDragStarted(object? sender, EventArgs args)
    {
        _dragSession = _session;
        _dragDuration = _session?.NaturalDuration ?? TimeSpan.Zero;
    }

    /// <summary>Refreshes from the native session after completion, without issuing an additional seek or Play.</summary>
    private void OnDragCompleted(object? sender, EventArgs args)
    {
        _dragSession = null;
        if (!_timeline.IsCancelingDrag)
        {
            Refresh();
        }
    }

    /// <summary>Aligns source-frame columns and hover coordinates to the SDK's measured thumb-center travel.</summary>
    private void OnTrackLayoutChanged(object? sender, EventArgs args)
    {
        _drawing.View.Margin = new Thickness(_timeline.ThumbWidth / 2, 0, _timeline.ThumbWidth / 2, 0);
    }

    /// <summary>Closes native transient feedback when the waveform leaves its visual owner.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        CancelGesture();
    }

    /// <summary>Allows seeks only through a current active native session with a positive usable duration.</summary>
    private bool CanSeek()
    {
        return !_disposed && IsSeekOverlayAvailable && _isActive() &&
               _session is { CanSeek: true, NaturalDuration.Ticks: > 0 };
    }

    /// <summary>Formats source ticks with the existing shared timeline formatter.</summary>
    private string FormatPosition(double value)
    {
        return _session?.NaturalDuration is { Ticks: > 0 } duration && double.IsFinite(value)
            ? PlaybackTimelinePresentation.FormatTime(
                TimeSpan.FromTicks((long)((decimal)Math.Clamp(value / 1000, 0, 1) * duration.Ticks)))
            : "--:--";
    }

    /// <summary>Changes captions without recreating the waveform, timeline, player or decoded source.</summary>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        RefreshStatus();
    }

    /// <summary>Shows complete, progressive and unavailable states explicitly, preserving unknown-duration semantics.</summary>
    private void RefreshStatus()
    {
        if (_disposed)
        {
            return;
        }

        AutomationProperties.SetName(_position, _strings.GetString("Playback.Waveform.Seek"));
        _status.Text = _failure is not null ? _strings.Format("Playback.Waveform.Failed", _failure)
            : !_available ? _strings.GetString("Playback.Waveform.Unavailable")
            : Envelope is null ? _strings.GetString("Playback.Waveform.Preparing")
            : Envelope.IsFinal ? _strings.Format("Playback.Waveform.Complete", Envelope.Channels)
            : _strings.Format("Playback.Waveform.Progress", Envelope.Channels);
        AutomationProperties.SetName(this, _status.Text);
        ArrangePanel();
    }

    // The frame stays while the waveform is prepared, so nothing below it moves.
    private void ArrangePanel()
    {
        if (!_fitsPanel)
        {
            return;
        }
        bool failed = _failure is not null || (!_available && _session is not null);
        _plot.Visibility = failed && Envelope is null ? Visibility.Collapsed : Visibility.Visible;
        _captions.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
    }
}
