using Windows.Media.Playback;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using WinRT;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Uses the platform MediaPlayerElement template and stock transport controls for a borrowed native player.</summary>
/// <remarks>
///     The application owns its player, media source and streams. Detach this view before disposing those resources.
///     A code-built toolbar above the video surface carries optional filtering and track choices; with filtering off the
///     owning native session
///     presents decoded video pixel-perfect at the largest whole scale that fits the pane, and re-presents after a resize.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class NativeMediaPreview : UserControl, IDisposable
{
    /// <summary>Identifies presentation that has no video surface above the transport.</summary>
    public static readonly DependencyProperty IsAudioOnlyProperty = DependencyProperty.Register(
        nameof(IsAudioOnly), typeof(bool), typeof(NativeMediaPreview), new PropertyMetadata(false, OnAudioOnlyChanged));

    /// <summary>Identifies hosts that reserve space for the optional shared waveform above audio transport.</summary>
    public static readonly DependencyProperty ShowAudioWaveformProperty = DependencyProperty.Register(
        nameof(ShowAudioWaveform), typeof(bool), typeof(NativeMediaPreview),
        new PropertyMetadata(false, OnAudioOnlyChanged));

    /// <summary>Identifies the video surface height, excluding the measured native transport row.</summary>
    public static readonly DependencyProperty VideoContentHeightProperty = DependencyProperty.Register(
        nameof(VideoContentHeight), typeof(double), typeof(NativeMediaPreview),
        new PropertyMetadata(double.NaN, OnVideoContentHeightChanged));

    /// <summary>Identifies whether decoded video is smoothly resampled (true) or shown pixel-perfect at a whole scale (false).</summary>
    public static readonly DependencyProperty FilteringEnabledProperty = DependencyProperty.Register(
        nameof(FilteringEnabled), typeof(bool), typeof(NativeMediaPreview),
        new PropertyMetadata(false, OnFilteringEnabledChanged));

    /// <summary>Identifies hosts whose native session presents decoded video and therefore offer the Filtering toggle.</summary>
    public static readonly DependencyProperty ShowFilteringToggleProperty = DependencyProperty.Register(
        nameof(ShowFilteringToggle), typeof(bool), typeof(NativeMediaPreview),
        new PropertyMetadata(false, OnAudioOnlyChanged));

    private readonly PresentationActivity _activity;

    private readonly CheckBox _filtering = new() { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };

    private readonly StackPanel _toolbar = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 4,
        Margin = new Thickness(12, 0, 12, 0),
        Visibility = Visibility.Collapsed
    };

    private readonly NativeMediaTrackSelector _trackSelector = new();
    private readonly NativeVideoLayout _videoLayout;
    private bool _boxApplied;
    private bool _disposed;
    private Stretch _hostStretch;
    private LocalizationController? _localization;
    private bool _nativeSeekBarVisibleBeforeWaveform;
    private XamlRoot? _observedRoot;
    private MediaPlaybackSession? _playbackSession;
    private MediaPlayer? _player;
    private bool _presentationPending;
    private ApplicationShell? _shell;
    private Action? _stopAndReset;
    private IStringCatalog _strings = SharedStrings.Create();
    private double _volume = 1;
    private bool _waveformSeekSuppressed;
    private readonly PanelTransport? _panel;

    /// <summary>
    ///     Configures stock inline controls without copying their template, commands, clock or accessibility
    ///     implementation.
    /// </summary>
    public NativeMediaPreview()
    {
        NativeElement.AutoPlay = false;
        NativeElement.AreTransportControlsEnabled = true;
        NativeElement.TransportControls = new PreviewMediaTransportControls
        {
            IsEnabled = false,
            IsCompact = true,
            IsStopButtonVisible = true,
            IsStopEnabled = true,
            IsZoomButtonVisible = false,
            IsZoomEnabled = false,
            ShowAndHideAutomatically = false
        };
        ((PreviewMediaTransportControls)NativeElement.TransportControls).NativeStopRequested += OnNativeStopRequested;
        ((PreviewMediaTransportControls)NativeElement.TransportControls).NativeSeekRequested += OnNativeSeekRequested;
        _hostStretch = NativeElement.Stretch;
        _videoLayout = new NativeVideoLayout(NativeElement);
        _videoLayout.TemplateArranged += OnTemplateArranged;
        AudioWaveform = new NativeAudioWaveform(() => IsPresentationActive) { Visibility = Visibility.Collapsed };
        AudioWaveform.SeekOverlayAvailabilityChanged += OnWaveformSeekOverlayAvailabilityChanged;
        AudioWaveform.SeekRequested += OnNativeSeekRequested;
        _filtering.IsChecked = FilteringEnabled;
        _filtering.Checked += OnFilteringToggled;
        _filtering.Unchecked += OnFilteringToggled;
        AutomationProperties.SetAutomationId(_filtering, "Playback.Filtering");
        _toolbar.Children.Add(_filtering);
        _toolbar.Children.Add(_trackSelector);
        _toolbar.SizeChanged += OnToolbarSizeChanged;
        _trackSelector.TrackSelectionRequested += OnTrackSelectionRequested;
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_toolbar, 0);
        layout.Children.Add(_toolbar);
        Grid.SetRow(AudioWaveform, 1);
        layout.Children.Add(AudioWaveform);
        Grid.SetRow(NativeElement, 2);
        layout.Children.Add(NativeElement);
        Content = layout;
        RefreshFilteringText();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnSizeChanged;
        // Reactivation re-plans, so a size or scale change made while the pane was collapsed is applied on its return.
        _activity = new PresentationActivity(this, OnPresentationDeactivated, QueuePresentationChanged);
    }

    /// <summary>The native media element, whose existing transport is arranged below its video surface.</summary>
    public MediaPlayerElement NativeElement { get; } = new();

    /// <summary>The stock transport configuration for an application's supported native capabilities.</summary>
    public MediaTransportControls TransportControls => NativeElement.TransportControls;

    /// <summary>The retained native waveform, using this preview's borrowed session rather than another player.</summary>
    public NativeAudioWaveform AudioWaveform { get; }

    /// <summary>Whether the native view is currently presented in its owning pane.</summary>
    public bool IsPresentationActive => _activity.IsActive;

    /// <summary>Changes on actual pane departure so asynchronous source preparation can reject an obsolete autoplay request.</summary>
    public long PresentationVersion { get; private set; }

    /// <summary>Reserves the stock compact panel's full height and margins for an audio-only strip.</summary>
    /// <remarks>The 72-pixel minimum prevents a shorter host from clipping the SDK's rounded top corners.</remarks>
    public bool IsAudioOnly
    {
        get => (bool)GetValue(IsAudioOnlyProperty);
        set => SetValue(IsAudioOnlyProperty, value);
    }

    /// <summary>Whether an audio preview shows a low waveform with Play, the position and Loop below it, as a side panel has room for.</summary>
    /// <remarks>Set it before the first player. The stock transport stays the default.</remarks>
    public bool FitsPanel
    {
        get => _panel is not null;
        init
        {
            if (!value || _panel is not null)
            {
                return;
            }
            _panel = new PanelTransport { Margin = new Thickness(0, 6, 0, 0) };
            Grid.SetRow(_panel, 2);
            ((Grid)Content).Children.Add(_panel);
            ArrangePanel();
        }
    }

    /// <summary>Whether the panel layout of <see cref="FitsPanel" /> has a volume slider and a higher waveform, as a file preview does.</summary>
    /// <remarks>Set it before the first player.</remarks>
    public bool ShowsVolume
    {
        get;
        init
        {
            field = value;
            ArrangePanel();
        }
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

    /// <summary>Whether decoded video is smoothly resampled by the compositor; false, the default, is pixel-perfect.</summary>
    /// <remarks>
    ///     Pixel-perfect presentation enlarges each stored frame by the largest whole scale that fits the pane and
    ///     sizes the native presenter to exactly that many device pixels. Movies too large for one whole scale still shrink
    ///     smoothly.
    /// </remarks>
    public bool FilteringEnabled
    {
        get => (bool)GetValue(FilteringEnabledProperty);
        set => SetValue(FilteringEnabledProperty, value);
    }

    /// <summary>Shows Filtering above the video surface; false hides it while preserving any available track choices.</summary>
    /// <remarks>
    ///     Set it in a host whose <see cref="NativeMediaSession" /> presents decoded video through
    ///     <see cref="NativeMediaSession.PresentDecodedAsync" />, the only path that scales. A source played through
    ///     <see cref="NativeMediaSession.ReplaceAsync" /> never scales, so the toggle would mislead there and cost video
    ///     height. An audio-only host never shows it. Changing it re-plans the presentation with the real toolbar height.
    /// </remarks>
    public bool ShowFilteringToggle
    {
        get => (bool)GetValue(ShowFilteringToggleProperty);
        set => SetValue(ShowFilteringToggleProperty, value);
    }

    /// <summary>Preserves source-specific fit or actual-size video presentation inside the native element.</summary>
    /// <remarks>
    ///     While a pixel-perfect presenter box is applied the element itself is held at Uniform (None would draw the
    ///     enlarged frame at its DIP size); the host's choice is retained here and restored when the box is cleared.
    /// </remarks>
    public Stretch Stretch
    {
        get => _boxApplied ? _hostStretch : NativeElement.Stretch;
        set
        {
            _hostStretch = value;
            if (!_boxApplied)
            {
                NativeElement.Stretch = value;
            }
        }
    }

    /// <summary>The latest native volume, or the preference supplied before the first player is attached.</summary>
    /// <remarks>Assign before creating a player, then use this value when initializing that player's volume.</remarks>
    public double Volume
    {
        get => _player?.Volume ?? _volume;
        set
        {
            if (!double.IsFinite(value) || value is < 0 or > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _volume = value;
            if (_player is not null)
            {
                _player.Volume = value;
            }
        }
    }

    /// <summary>
    ///     Whether the video row's height can be known: audio-only hosts have none, video hosts need the transport
    ///     measured.
    /// </summary>
    internal bool IsTransportMeasured => IsAudioOnly || _videoLayout.TransportHeight > 0;

    /// <summary>Device pixels per DIP, so whole scales land on real pixels.</summary>
    /// <remarks>
    ///     Taken from the <see cref="XamlRoot" /> rather than <see cref="UIElement.RasterizationScale" />, which reads
    ///     zero until the element has been through a layout pass.
    /// </remarks>
    private double DeviceScale => XamlRoot is { RasterizationScale: > 0 } root ? root.RasterizationScale : 1;

    /// <summary>Detaches the view and its observers without disposing or stopping the borrowed player.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _trackSelector.DismissTransientUi();
        SetPlayer(null);
        if (NativeElement.TransportControls is PreviewMediaTransportControls controls)
        {
            controls.NativeStopRequested -= OnNativeStopRequested;
            controls.NativeSeekRequested -= OnNativeSeekRequested;
            controls.Dispose();
        }

        _disposed = true;
        _activity.Dispose();
        AudioWaveform.SeekOverlayAvailabilityChanged -= OnWaveformSeekOverlayAvailabilityChanged;
        AudioWaveform.SeekRequested -= OnNativeSeekRequested;
        AudioWaveform.Dispose();
        _videoLayout.TemplateArranged -= OnTemplateArranged;
        _videoLayout.Dispose();
        _filtering.Checked -= OnFilteringToggled;
        _filtering.Unchecked -= OnFilteringToggled;
        _trackSelector.TrackSelectionRequested -= OnTrackSelectionRequested;
        _toolbar.SizeChanged -= OnToolbarSizeChanged;
        SizeChanged -= OnSizeChanged;
        if (_observedRoot is not null)
        {
            _observedRoot.Changed -= OnXamlRootChanged;
        }

        _observedRoot = null;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        SetShell(null);
        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = null;
        GC.SuppressFinalize(this);
    }

    /// <summary>Lets source owners cancel pending intent before departure stops and resets the attached player.</summary>
    public event EventHandler? PresentationDeactivated;

    /// <summary>Lets the current source owner retire pending intent after an explicit stock Stop activation.</summary>
    /// <remarks>The SDK performs Stop; this event does not replace the action or infer it from a zero seek.</remarks>
    public event EventHandler? NativeStopRequested;

    /// <summary>Reports an explicit current waveform seek or completed native timeline gesture.</summary>
    /// <remarks>Includes same-value pointer/key seeks; excludes passive clock updates and playback restoration.</remarks>
    public event EventHandler? NativeSeekRequested;

    /// <summary>
    ///     Requests an explicit supported track change; the owning session confirms state through
    ///     <see cref="SetTracks" />.
    /// </summary>
    public event EventHandler<DecodedMediaTrackSelection>? TrackSelectionRequested;

    /// <summary>Updates borrowed track choices without changing the player, clock, or selected source.</summary>
    /// <param name="tracks">Actual source track descriptions, including unsupported occurrences.</param>
    /// <param name="selection">The source owner's confirmed selection.</param>
    /// <param name="canChange">Whether this playback path supports explicit track changes.</param>
    /// <param name="isBusy">Whether a selection operation is preparing and further requests must wait.</param>
    /// <param name="canDisableVideo">Whether this backend supports omitting an already selected video track.</param>
    public void SetTracks(IReadOnlyList<DecodedMediaTrack> tracks, DecodedMediaTrackSelection selection,
        bool canChange, bool isBusy = false, bool canDisableVideo = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _trackSelector.SetTracks(tracks, selection, canChange, isBusy, canDisableVideo);
        RefreshAudioLayout();
    }

    /// <summary>
    ///     Raised once per coalesced batch of changes that can move the whole-scale fit: pane size, display scale, the
    ///     Filtering toggle and a newly arranged native template.
    /// </summary>
    /// <remarks>
    ///     Delivered at low dispatcher priority on the UI thread. The owning native session re-plans on it and
    ///     re-presents the decoded session only when the whole scale actually changes.
    /// </remarks>
    internal event EventHandler? VideoPresentationChanged;

    /// <summary>Exposes a stable accessible group around the stock controls without replacing their native peers.</summary>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NativeMediaPreviewAutomationPeer(this);
    }

    /// <summary>Reports actual volume changes of the current player after attachment, suitable for debounced preferences.</summary>
    public event EventHandler<double>? VolumeChanged;

    /// <summary>Plans a decoded presentation against the video row that remains after the toolbar and the stock transport.</summary>
    /// <param name="format">The selected video track's geometry.</param>
    /// <param name="options">The consumer's buffering, enlargement and looping policy.</param>
    /// <returns>The scale, presenter box and buffer budget for the pane's current size, display scale and Filtering state.</returns>
    /// <remarks>Plan only once <see cref="IsTransportMeasured" /> is true; before that the row height is overestimated.</remarks>
    internal VideoPresentationPlan PlanVideoPresentation(DecodedVideoFormat format, VideoPresentationOptions options)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(options);
        var toolbar = _toolbar.Visibility == Visibility.Visible ? _toolbar.ActualHeight : 0;
        var height = Math.Max(0, ActualHeight - toolbar - _videoLayout.TransportHeight);
        return VideoPresentationPlanner.Plan(format, ActualWidth, height, DeviceScale, FilteringEnabled, options);
    }

    /// <summary>Applies or clears the pixel-perfect presenter box for the current decoded presentation.</summary>
    /// <param name="plan">The plan whose box, if any, sizes the presenter; null clears the box.</param>
    /// <remarks>A box forces Uniform on the native element for its duration; the host's Stretch is restored when cleared.</remarks>
    internal void ApplyVideoPresentation(VideoPresentationPlan? plan)
    {
        if (plan is { PresenterWidthDips: { } width, PresenterHeightDips: { } height })
        {
            if (!_boxApplied)
            {
                _boxApplied = true;
                _hostStretch = NativeElement.Stretch;
            }

            NativeElement.Stretch = Stretch.Uniform;
            _videoLayout.PresenterSize = (width, height);
            return;
        }

        _videoLayout.PresenterSize = null;
        if (!_boxApplied)
        {
            return;
        }

        _boxApplied = false;
        NativeElement.Stretch = _hostStretch;
    }

    /// <summary>
    ///     Attaches a borrowed player and enables stock commands without starting playback, changing its source or taking
    ///     ownership.
    /// </summary>
    /// <param name="player">The selected source's player, or null to detach before disposing it.</param>
    public void SetPlayer(MediaPlayer? player)
    {
        SetPlayer(player, null);
    }

    /// <summary>Attaches a borrowed player with its owner's coordinated departure reset.</summary>
    /// <param name="player">The selected source's player, or null to detach before disposing it.</param>
    /// <param name="stopAndReset">
    ///     Stops and resets this exact player on the preview dispatcher without releasing its source.
    ///     Null preserves ordinary native pause and position assignment. Detachment retires the callback.
    /// </param>
    internal void SetPlayer(MediaPlayer? player, Action? stopAndReset)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(_player, player))
        {
            return;
        }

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

        if (_playbackSession is not null)
        {
            _playbackSession.PlaybackStateChanged -= OnPlaybackStateChanged;
        }

        _player = player;
        _stopAndReset = player is not null ? stopAndReset : null;
        _playbackSession = player?.PlaybackSession;
        AudioWaveform.SetSession(_playbackSession);
        NativeElement.SetMediaPlayer(player);
        _panel?.SetPlayer(player);
        if (NativeElement.TransportControls is PreviewMediaTransportControls controls)
        {
            controls.SetTimelineSession(_playbackSession);
        }

        NativeElement.TransportControls.IsEnabled = player is not null;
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

    /// <summary>Detaches only the retired player, preserving any replacement adopted while its requests drained.</summary>
    /// <param name="expected">The borrowed player whose owning session has finished draining decoded requests.</param>
    /// <remarks>Call on the preview dispatcher before disposing the retired player.</remarks>
    internal void DetachPlayer(MediaPlayer expected)
    {
        if (ReferenceEquals(_player, expected))
        {
            SetPlayer(null);
        }
    }

    /// <summary>Propagates the window's language to the native element while retaining its player and stock controls.</summary>
    /// <remarks>SDK-owned resource captions follow platform localization; a custom application catalog does not replace them.</remarks>
    public void SetLocalization(LocalizationController? localization)
    {
        if (ReferenceEquals(_localization, localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = localization;
        AudioWaveform.SetLocalization(localization);
        if (_localization is not null)
        {
            _localization.Language.Changed += OnLanguageChanged;
        }

        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Forwards only the currently mounted stock transport's explicit Stop activation.</summary>
    /// <param name="sender">The transport which owns the activated template button.</param>
    /// <param name="args">The observation notification; native playback behavior remains unchanged.</param>
    private void OnNativeStopRequested(object? sender, EventArgs args)
    {
        if (!_disposed && _player is not null && ReferenceEquals(sender, NativeElement.TransportControls))
        {
            AudioWaveform.CancelGesture();
            NativeStopRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Forwards only the mounted timeline's explicit seek while its current player remains active.</summary>
    private void OnNativeSeekRequested(object? sender, EventArgs args)
    {
        if (!_disposed && _player is not null && IsPresentationActive &&
            (ReferenceEquals(sender, AudioWaveform) || ReferenceEquals(sender, NativeElement.TransportControls)))
        {
            NativeSeekRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Finds the retained window-owned display service and display scale after the view is mounted.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        if (!ReferenceEquals(_observedRoot, XamlRoot))
        {
            if (_observedRoot is not null)
            {
                _observedRoot.Changed -= OnXamlRootChanged;
            }

            _observedRoot = XamlRoot;
            if (_observedRoot is not null)
            {
                _observedRoot.Changed += OnXamlRootChanged;
            }
        }

        SetShell(FindShell());
        if (_localization is null)
        {
            SetLocalization(Localization.Localization.GetContext(this));
        }

        // SDK Enter only resubscribes. Enable also refreshes captions from the retained player's state.
        NativeElement.AreTransportControlsEnabled = true;
        RefreshAudioLayout();
        QueuePresentationChanged();
    }

    /// <summary>Retires detached UI, or refreshes its current mount when an earlier notification arrives late.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        // Virtualized owners can remount before the previous Unloaded notification arrives.
        if (IsLoaded)
        {
            OnLoaded(sender, args);
            return;
        }

        if (_observedRoot is not null)
        {
            _observedRoot.Changed -= OnXamlRootChanged;
        }

        _observedRoot = null;
        DismissTransientUi();
        SetShell(null);
        // Native playback events can be missed after the stock transport leaves the visual tree.
        NativeElement.AreTransportControlsEnabled = false;
    }

    /// <summary>Re-plans when the window moves to a display with a different scale.</summary>
    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        QueuePresentationChanged();
    }

    /// <summary>Re-plans when the pane changes size; bursts of layout passes coalesce into one notification.</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        QueuePresentationChanged();
    }

    /// <summary>Re-plans once a native template has been arranged and its transport row can be measured.</summary>
    private void OnTemplateArranged()
    {
        QueuePresentationChanged();
    }

    /// <summary>Retains the checkbox state as the dependency property, whose change callback re-plans.</summary>
    private void OnFilteringToggled(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        SetValue(FilteringEnabledProperty, _filtering.IsChecked == true);
    }

    /// <summary>Forwards a borrowed selector's explicit request without applying it to the native player.</summary>
    /// <param name="sender">The retained shared track selector.</param>
    /// <param name="selection">The requested supported combination, with at least one kind selected.</param>
    private void OnTrackSelectionRequested(object? sender, DecodedMediaTrackSelection selection)
    {
        if (!_disposed && IsPresentationActive)
        {
            TrackSelectionRequested?.Invoke(this, selection);
        }
    }

    /// <summary>Replans video and audio space when localized toolbar captions or track visibility change its height.</summary>
    /// <param name="sender">The retained optional toolbar.</param>
    /// <param name="args">The actual measured toolbar dimensions.</param>
    private void OnToolbarSizeChanged(object sender, SizeChangedEventArgs args)
    {
        RefreshAudioLayout();
        QueuePresentationChanged();
    }

    /// <summary>Raises <see cref="VideoPresentationChanged" /> at most once per dispatcher turn, at low priority.</summary>
    private void QueuePresentationChanged()
    {
        if (_disposed || _presentationPending)
        {
            return;
        }

        _presentationPending = true;
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                _presentationPending = false;
                if (!_disposed)
                {
                    VideoPresentationChanged?.Invoke(this, EventArgs.Empty);
                }
            }))
        {
            _presentationPending = false;
        }
    }

    /// <summary>Stops and resets the borrowed native source, then invalidates pending autoplay from the departed pane.</summary>
    private void OnPresentationDeactivated()
    {
        if (_disposed)
        {
            return;
        }

        PresentationVersion++;
        try
        {
            PresentationDeactivated?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            StopForDeparture();
        }
    }

    /// <summary>Stops the media clock and resets a seekable source without changing its volume or ownership.</summary>
    private void StopForDeparture()
    {
        AudioWaveform.CancelGesture();
        DismissTransientUi();
        if (_player is null)
        {
            return;
        }

        if (_stopAndReset is { } stopAndReset)
        {
            stopAndReset();
            return;
        }

        _player.Pause();
        if (_playbackSession?.CanSeek == true)
        {
            _playbackSession.Position = TimeSpan.Zero;
        }
    }

    /// <summary>Rejects late playback from asynchronous native preparation or system media commands while the pane is hidden.</summary>
    private void OnPlaybackStateChanged(MediaPlaybackSession sender, object args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && ReferenceEquals(sender, _playbackSession) && !_activity.IsActive
                && sender.PlaybackState == MediaPlaybackState.Playing)
            {
                StopForDeparture();
            }
        });
    }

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
    private void OnDismissTransientUiRequested(object? sender, EventArgs args)
    {
        DismissTransientUi();
    }

    /// <summary>Closes only this native transport's stock flyout while leaving playback state and ownership intact.</summary>
    private void DismissTransientUi()
    {
        AudioWaveform.CancelGesture();
        _trackSelector.DismissTransientUi();
        if (NativeElement.TransportControls is PreviewMediaTransportControls controls)
        {
            controls.DismissTransientUi();
        }
    }

    /// <summary>Updates only the audio host's minimum height when its owning view changes the media layout.</summary>
    private static void OnAudioOnlyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((NativeMediaPreview)sender).RefreshAudioLayout();
    }

    /// <summary>Applies exact video sizing without guessing transport height or altering the borrowed player.</summary>
    private static void OnVideoContentHeightChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var height = (double)args.NewValue;
        if (!double.IsNaN(height) && (!double.IsFinite(height) || height <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(args), height,
                "The video content height must be positive, finite or NaN.");
        }

        ((NativeMediaPreview)sender)._videoLayout.VideoContentHeight = height;
    }

    /// <summary>Mirrors a host's filtering preference onto the existing checkbox and re-plans the presentation.</summary>
    private static void OnFilteringEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var preview = (NativeMediaPreview)sender;
        var enabled = (bool)args.NewValue;
        if (preview._filtering.IsChecked != enabled)
        {
            preview._filtering.IsChecked = enabled;
        }

        preview.QueuePresentationChanged();
    }

    /// <summary>Reserves the pinned SDK's 48-pixel compact panel and two 12-pixel margins without clipping its native corners.</summary>
    /// <remarks>
    ///     Single-track audio hosts retain their 72-pixel minimum. Track alternatives reserve the measured toolbar
    ///     above transport, and a toolbar change replans the remaining video row.
    /// </remarks>
    private void RefreshAudioLayout()
    {
        if (_disposed)
        {
            return;
        }

        bool panel = IsAudioOnly && FitsPanel;
        NativeElement.Visibility = panel ? Visibility.Collapsed : Visibility.Visible;
        NativeElement.MinHeight = IsAudioOnly && !panel ? 72 : 0;
        if (_panel is not null)
        {
            _panel.Visibility = panel ? Visibility.Visible : Visibility.Collapsed;
        }
        _filtering.Visibility = !IsAudioOnly && ShowFilteringToggle ? Visibility.Visible : Visibility.Collapsed;
        var toolbar = _filtering.Visibility == Visibility.Visible || _trackSelector.HasChoices
            ? Visibility.Visible
            : Visibility.Collapsed;
        MinHeight = IsAudioOnly ? (panel ? 0 : 72) + (toolbar == Visibility.Visible ? Math.Max(32, _toolbar.ActualHeight) : 0) : 0;
        if (_toolbar.Visibility != toolbar)
        {
            _toolbar.Visibility = toolbar;
            QueuePresentationChanged();
        }

        AudioWaveform.Visibility = IsAudioOnly && ShowAudioWaveform && _player is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
        RefreshSeekBarVisibility();
        _videoLayout.IsAudioOnly = IsAudioOnly;
    }

    /// <summary>Switches seek presentation when the current waveform becomes usable or requires native fallback.</summary>
    private void OnWaveformSeekOverlayAvailabilityChanged(object? sender, EventArgs args)
    {
        if (!_disposed)
        {
            RefreshSeekBarVisibility();
        }
    }

    /// <summary>Uses one seek bar while preserving the consumer's native setting across waveform fallback.</summary>
    private void RefreshSeekBarVisibility()
    {
        var suppress = IsAudioOnly && ShowAudioWaveform && _player is not null &&
                       AudioWaveform.IsSeekOverlayAvailable;
        if (suppress == _waveformSeekSuppressed)
        {
            return;
        }

        if (suppress)
        {
            _nativeSeekBarVisibleBeforeWaveform = TransportControls.IsSeekBarVisible;
            TransportControls.IsSeekBarVisible = false;
        }
        else
        {
            TransportControls.IsSeekBarVisible = _nativeSeekBarVisibleBeforeWaveform;
        }

        _waveformSeekSuppressed = suppress;
    }

    private void ArrangePanel()
    {
        if (_panel is null)
        {
            return;
        }
        AudioWaveform.UsePanelLayout(ShowsVolume ? NativeWaveformDrawing.FileHeight : NativeWaveformDrawing.LowHeight);
        if (ShowsVolume)
        {
            _panel.AddVolume(this);
        }
    }

    /// <summary>Updates language metadata without replacing the source or the platform transport template.</summary>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        RefreshFilteringText();
        _trackSelector.SetStrings(_strings);
        _panel?.SetStrings(_strings);
        if (_localization is null)
        {
            return;
        }

        var display = _localization.Language;
        Language = display.IsPseudoLocalized ? "qps-ploc" : display.Culture.Name;
        NativeElement.Language = Language;
        TransportControls.Language = Language;
    }

    /// <summary>Applies the shared caption, accessible name and help text of the Filtering toggle from the current catalog.</summary>
    private void RefreshFilteringText()
    {
        var caption = _strings.GetString("Image.Filtering");
        _filtering.Content = caption;
        AutomationProperties.SetName(_filtering, caption);
        ToolTipService.SetToolTip(_filtering, _strings.GetString("Playback.FilteringHelp"));
    }

    /// <summary>Marshals a current-player volume change and rejects notifications queued before source replacement.</summary>
    private void OnVolumeChanged(MediaPlayer sender, object args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_disposed || !ReferenceEquals(sender, _player))
            {
                return;
            }

            var volume = sender.Volume;
            if (volume == _volume)
            {
                return;
            }

            _volume = volume;
            VolumeChanged?.Invoke(this, volume);
        });
    }
}
