using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Automation.Peers;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Slfx77.Multitool.WinUI.Layout;
using Windows.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Uses the platform MediaPlayerElement template and stock transport controls for a borrowed native player.</summary>
/// <remarks>The application owns its player, media source and streams. Detach this view before disposing those resources.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class NativeMediaPreview : UserControl, IDisposable
{
    /// <summary>Identifies presentation that has no video surface above the transport.</summary>
    public static readonly DependencyProperty IsAudioOnlyProperty = DependencyProperty.Register(
        nameof(IsAudioOnly), typeof(bool), typeof(NativeMediaPreview), new PropertyMetadata(false, OnAudioOnlyChanged));

    /// <summary>Identifies hosts that reserve space for the optional shared waveform above audio transport.</summary>
    public static readonly DependencyProperty ShowAudioWaveformProperty = DependencyProperty.Register(
        nameof(ShowAudioWaveform), typeof(bool), typeof(NativeMediaPreview), new PropertyMetadata(false, OnAudioOnlyChanged));

    /// <summary>Identifies the video surface height, excluding the measured native transport row.</summary>
    public static readonly DependencyProperty VideoContentHeightProperty = DependencyProperty.Register(
        nameof(VideoContentHeight), typeof(double), typeof(NativeMediaPreview), new PropertyMetadata(double.NaN, OnVideoContentHeightChanged));

    private readonly MediaPlayerElement _element = new();
    private readonly NativeVideoLayout _videoLayout;
    private readonly NativeAudioWaveform _waveform;
    private readonly PresentationActivity _activity;
    private MediaPlayer? _player;
    private MediaPlaybackSession? _playbackSession;
    private LocalizationController? _localization;
    private ApplicationShell? _shell;
    private double _volume = 1;
    private bool _disposed;

    /// <summary>Configures stock inline controls without copying their template, commands, clock or accessibility implementation.</summary>
    public NativeMediaPreview()
    {
        _element.AutoPlay = false;
        _element.AreTransportControlsEnabled = true;
        _element.TransportControls = new PreviewMediaTransportControls
        {
            IsEnabled = false,
            IsCompact = true,
            IsStopButtonVisible = true,
            IsStopEnabled = true,
            IsZoomButtonVisible = false,
            IsZoomEnabled = false,
            ShowAndHideAutomatically = false
        };
        ((PreviewMediaTransportControls)_element.TransportControls).NativeStopRequested += OnNativeStopRequested;
        _videoLayout = new NativeVideoLayout(_element);
        _waveform = new NativeAudioWaveform(() => IsPresentationActive) { Visibility = Visibility.Collapsed };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(_waveform);
        Grid.SetRow(_element, 1);
        layout.Children.Add(_element);
        Content = layout;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        _activity = new PresentationActivity(this, OnPresentationDeactivated);
    }

    /// <summary>The native media element, whose existing transport is arranged below its video surface.</summary>
    public MediaPlayerElement NativeElement => _element;

    /// <summary>The stock transport configuration for an application's supported native capabilities.</summary>
    public MediaTransportControls TransportControls => _element.TransportControls;

    /// <summary>The retained native waveform, using this preview's borrowed session rather than another player.</summary>
    public NativeAudioWaveform AudioWaveform => _waveform;

    /// <summary>Whether the native view is currently presented in its owning pane.</summary>
    public bool IsPresentationActive => _activity.IsActive;

    /// <summary>Changes on actual pane departure so asynchronous source preparation can reject an obsolete autoplay request.</summary>
    public long PresentationVersion { get; private set; }

    /// <summary>Lets application adapters cancel pending source preparation when the media pane is left.</summary>
    public event EventHandler? PresentationDeactivated;

    /// <summary>Lets the current source owner retire pending intent after an explicit stock Stop activation.</summary>
    /// <remarks>The SDK performs Stop; this event does not replace the action or infer it from a zero seek.</remarks>
    public event EventHandler? NativeStopRequested;

    /// <summary>Reserves the stock compact panel's full height and margins for an audio-only strip.</summary>
    /// <remarks>The 72-pixel minimum prevents a shorter host from clipping the SDK's rounded top corners.</remarks>
    public bool IsAudioOnly
    {
        get => (bool)GetValue(IsAudioOnlyProperty);
        set => SetValue(IsAudioOnlyProperty, value);
    }

    /// <summary>Enables waveform presentation in an audio host that allows its additional measured height.</summary>
    /// <remarks>The default preserves existing compact hosts. Unsupported decoding is displayed explicitly when enabled.</remarks>
    public bool ShowAudioWaveform
    {
        get => (bool)GetValue(ShowAudioWaveformProperty);
        set => SetValue(ShowAudioWaveformProperty, value);
    }

    /// <summary>Reserves a positive video-surface height, or NaN to fit the available space above the stock transport.</summary>
    /// <remarks>Actual-size hosts set this instead of outer Height so controls do not consume source-pixel space.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The height is neither NaN nor a finite positive number.</exception>
    public double VideoContentHeight
    {
        get => (double)GetValue(VideoContentHeightProperty);
        set => SetValue(VideoContentHeightProperty, value);
    }

    /// <summary>Exposes a stable accessible group around the stock controls without replacing their native peers.</summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new NativeMediaPreviewAutomationPeer(this);

    /// <summary>Preserves source-specific fit or actual-size video presentation inside the native element.</summary>
    public Stretch Stretch
    {
        get => _element.Stretch;
        set => _element.Stretch = value;
    }

    /// <summary>The latest native volume, or the preference supplied before the first player is attached.</summary>
    /// <remarks>Assign before creating a player, then use this value when initializing that player's volume.</remarks>
    public double Volume
    {
        get => _player?.Volume ?? _volume;
        set
        {
            if (!double.IsFinite(value) || value is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(value));
            _volume = value;
            if (_player is not null) _player.Volume = value;
        }
    }

    /// <summary>Reports actual volume changes of the current player after attachment, suitable for debounced preferences.</summary>
    public event EventHandler<double>? VolumeChanged;

    /// <summary>Attaches a borrowed player and enables stock commands without starting playback, changing its source or taking ownership.</summary>
    /// <param name="player">The selected source's player, or null to detach before disposing it.</param>
    public void SetPlayer(MediaPlayer? player)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(_player, player)) return;
        DismissTransientUi();
        if (_player is not null)
        {
            var departingVolume = _player.Volume;
            if (departingVolume != _volume)
            {
                _volume = departingVolume;
                VolumeChanged?.Invoke(this, departingVolume);
            }

            _player.VolumeChanged -= OnVolumeChanged;
        }
        if (_playbackSession is not null) _playbackSession.PlaybackStateChanged -= OnPlaybackStateChanged;
        _player = player;
        _playbackSession = player?.PlaybackSession;
        _waveform.SetSession(_playbackSession);
        _element.SetMediaPlayer(player);
        if (_element.TransportControls is PreviewMediaTransportControls controls)
            controls.SetTimelineSession(_playbackSession);
        _element.TransportControls.IsEnabled = player is not null;
        RefreshAudioLayout();
        if (player is not null)
        {
            _volume = player.Volume;
            player.VolumeChanged += OnVolumeChanged;
            _playbackSession!.PlaybackStateChanged += OnPlaybackStateChanged;
            if (!_activity.IsActive && _playbackSession.PlaybackState == MediaPlaybackState.Playing)
            {
                StopForDeparture();
            }
        }
    }

    /// <summary>Propagates the window's language to the native element while retaining its player and stock controls.</summary>
    /// <remarks>SDK-owned resource captions follow platform localization; a custom application catalog does not replace them.</remarks>
    public void SetLocalization(LocalizationController? localization)
    {
        if (ReferenceEquals(_localization, localization)) return;
        if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
        _localization = localization;
        _waveform.SetLocalization(localization);
        if (_localization is not null) _localization.Language.Changed += OnLanguageChanged;
        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Detaches the view and its observers without disposing or stopping the borrowed player.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        SetPlayer(null);
        if (_element.TransportControls is PreviewMediaTransportControls controls)
        {
            controls.NativeStopRequested -= OnNativeStopRequested;
            controls.Dispose();
        }
        _disposed = true;
        _activity.Dispose();
        _waveform.Dispose();
        _videoLayout.Dispose();
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        SetShell(null);
        if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
        _localization = null;
        GC.SuppressFinalize(this);
    }

    /// <summary>Forwards only the currently mounted stock transport's explicit Stop activation.</summary>
    /// <param name="sender">The transport which owns the activated template button.</param>
    /// <param name="args">The observation notification; native playback behavior remains unchanged.</param>
    private void OnNativeStopRequested(object? sender, EventArgs args)
    {
        if (!_disposed && _player is not null && ReferenceEquals(sender, _element.TransportControls))
        {
            _waveform.CancelGesture();
            NativeStopRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Finds the retained window-owned display service after the view is mounted.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed) return;
        SetShell(FindShell());
        if (_localization is null) SetLocalization(Localization.Localization.GetContext(this));
        // SDK Enter only resubscribes. Enable also refreshes captions from the retained player's state.
        _element.AreTransportControlsEnabled = true;
        RefreshAudioLayout();
    }

    /// <summary>Retires transient UI and suspends stock presentation until its next visual mount.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (_disposed) return;
        DismissTransientUi();
        SetShell(null);
        // Native playback events can be missed after the stock transport leaves the visual tree.
        _element.AreTransportControlsEnabled = false;
    }

    /// <summary>Stops and resets the borrowed native source, then invalidates pending autoplay from the departed pane.</summary>
    private void OnPresentationDeactivated()
    {
        if (_disposed)
        {
            return;
        }

        PresentationVersion++;
        try { StopForDeparture(); }
        finally { PresentationDeactivated?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>Stops the media clock and resets a seekable source without changing its volume or ownership.</summary>
    private void StopForDeparture()
    {
        _waveform.CancelGesture();
        DismissTransientUi();
        if (_player is null)
        {
            return;
        }

        _player.Pause();
        if (_playbackSession?.CanSeek == true)
        {
            _playbackSession.Position = TimeSpan.Zero;
        }
    }

    /// <summary>Rejects late playback from asynchronous native preparation or system media commands while the pane is hidden.</summary>
    private void OnPlaybackStateChanged(MediaPlaybackSession sender, object args) => DispatcherQueue.TryEnqueue(() =>
    {
        if (!_disposed && ReferenceEquals(sender, _playbackSession) && !_activity.IsActive
            && sender.PlaybackState == MediaPlaybackState.Playing)
        {
            StopForDeparture();
        }
    });

    /// <summary>Finds the nearest retained window shell without using an application-global window reference.</summary>
    private ApplicationShell? FindShell()
    {
        for (DependencyObject? ancestor = this; ancestor is not null; ancestor = VisualTreeHelper.GetParent(ancestor))
        {
            if (ancestor is ApplicationShell shell)
            {
                return shell;
            }
        }

        return null;
    }

    /// <summary>Moves the transient-UI subscription to this view's actual owning shell.</summary>
    private void SetShell(ApplicationShell? shell)
    {
        if (ReferenceEquals(_shell, shell))
        {
            return;
        }

        if (_shell is not null)
        {
            _shell.DismissTransientUiRequested -= OnDismissTransientUiRequested;
        }

        _shell = shell;
        if (_shell is not null)
        {
            _shell.DismissTransientUiRequested += OnDismissTransientUiRequested;
        }
    }

    /// <summary>Dismisses this view's popup before the shell's destination selection changes its visibility.</summary>
    private void OnDismissTransientUiRequested(object? sender, EventArgs args) => DismissTransientUi();

    /// <summary>Closes only this native transport's stock flyout while leaving playback state and ownership intact.</summary>
    private void DismissTransientUi()
    {
        _waveform.CancelGesture();
        if (_element.TransportControls is PreviewMediaTransportControls controls)
        {
            controls.DismissTransientUi();
        }
    }

    /// <summary>Updates only the audio host's minimum height when its owning view changes the media layout.</summary>
    private static void OnAudioOnlyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((NativeMediaPreview)sender).RefreshAudioLayout();

    /// <summary>Applies exact video sizing without guessing transport height or altering the borrowed player.</summary>
    private static void OnVideoContentHeightChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var height = (double)args.NewValue;
        if (!double.IsNaN(height) && (!double.IsFinite(height) || height <= 0))
            throw new ArgumentOutOfRangeException(nameof(args), height, "The video content height must be positive, finite or NaN.");
        ((NativeMediaPreview)sender)._videoLayout.VideoContentHeight = height;
    }

    /// <summary>Reserves the pinned SDK's 48-pixel compact panel and two 12-pixel margins without clipping its native corners.</summary>
    private void RefreshAudioLayout()
    {
        if (_disposed)
        {
            return;
        }

        MinHeight = IsAudioOnly ? 72 : 0;
        _element.MinHeight = IsAudioOnly ? 72 : 0;
        _waveform.Visibility = IsAudioOnly && ShowAudioWaveform && _player is not null ? Visibility.Visible : Visibility.Collapsed;
        _videoLayout.IsAudioOnly = IsAudioOnly;
    }

    /// <summary>Updates language metadata without replacing the source or the platform transport template.</summary>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed || _localization is null) return;
        var display = _localization.Language;
        Language = display.IsPseudoLocalized ? "qps-ploc" : display.Culture.Name;
        _element.Language = Language;
        TransportControls.Language = Language;
    }

    /// <summary>Marshals a current-player volume change and rejects notifications queued before source replacement.</summary>
    private void OnVolumeChanged(MediaPlayer sender, object args) => DispatcherQueue.TryEnqueue(() =>
    {
        if (_disposed || !ReferenceEquals(sender, _player)) return;
        var volume = sender.Volume;
        if (volume == _volume) return;
        _volume = volume;
        VolumeChanged?.Invoke(this, volume);
    });
}
