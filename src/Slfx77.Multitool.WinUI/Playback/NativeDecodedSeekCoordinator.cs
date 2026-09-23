using System.Diagnostics;
using System.Globalization;
using Windows.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains received Play intent while a custom source completes an asynchronous native seek.</summary>
/// <remarks>The stock transport remains the command source. No callback starts a clock or infers Play from a position change.</remarks>
internal sealed class NativeDecodedSeekCoordinator : IDisposable
{
    private readonly object _gate = new();
    private readonly DecodedMediaStreamSource _source;
    private readonly MediaPlayer _player;
    private readonly MediaPlaybackSession _session;
    private readonly MediaPlaybackCommandManager _commands;
    private readonly NativeMediaPreview _preview;
    private readonly Action<Exception> _reportFailure;
    private NativeDecodedPlayIntent? _intent;
    private TimeSpan _target;
    private TimeSpan? _commandTarget;
    private long _minimumVersion;
    private long _sourceVersion;
    private long _serial;
    private bool _hasStarted;
    private bool _seekPending;
    private bool _completionObserved;
    private TimeSpan? _completionActual;
    private long _issuedCommand;
    private TimeSpan _issuedTarget;
    private bool _issuedStandalone;
    private bool _provisionalCompletion;
    private long _playIssuedSerial;
    private long _pausedRetrySerial;
    private int _playAttempts;
    private bool _playRequested;
    private NativeDecodedPreroll? _preroll;
    private long _prerollPresentation;
    private bool _prerollSeeking;
    private bool _issuingPrimedSeek;
    private bool _disposed;

    /// <summary>Whether playback is running, a Play has been requested but not yet answered, or a received Play is retained across an unfinished seek.</summary>
    /// <remarks>A re-presentation reads this before retiring the player so it can restore the intent, not only the native
    /// state, on the replacement. A Play issued while the source is still Opening or Buffering is intent the native state
    /// cannot show yet; it is remembered until Pause, Stop, departure, failure, end, or a settled Paused clears it. The
    /// native state is read outside the gate like every other native call here.</remarks>
    internal bool IsPlayIntended
    {
        get
        {
            lock (_gate)
            {
                if (_disposed) return false;
                if (_intent is not null || _playRequested) return true;
                if (_preroll is not null) return false;
            }
            return _session.PlaybackState == MediaPlaybackState.Playing;
        }
    }

    /// <summary>Attaches command and source observation before a player receives its source.</summary>
    public NativeDecodedSeekCoordinator(DecodedMediaStreamSource source, MediaPlayer player,
        NativeMediaPreview preview, Action<Exception> reportFailure)
    {
        _source = source;
        _player = player;
        _session = player.PlaybackSession;
        _commands = player.CommandManager;
        _preview = preview;
        _reportFailure = reportFailure;
        try
        {
            source.StartingRequested += OnStarting;
            source.StartingReady += OnReady;
            _session.SeekCompleted += OnSeekCompleted;
            _session.PlaybackStateChanged += OnPlaybackStateChanged;
            _commands.PlayReceived += OnPlayReceived;
            _commands.PauseReceived += OnPauseReceived;
            player.MediaFailed += OnMediaFailed;
            player.MediaEnded += OnMediaEnded;
            preview.PresentationDeactivated += OnCancelIntent;
            preview.NativeStopRequested += OnCancelIntent;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Plays now or retains programmatic intent for the current incomplete seek.</summary>
    public void Play()
    {
        if (!_preview.IsPresentationActive) return;
        lock (_gate) _playRequested = true;
        if (!HoldPlay()) _player.Play();
    }

    /// <summary>Cancels retained Play even when native Starting has not yet announced a programmatic seek.</summary>
    public void Pause()
    {
        TraceState("Pause-request");
        CancelIntent();
        TraceState("Pause-recorded");
        _player.Pause();
    }

    /// <summary>Registers a programmatic seek before changing native position, optionally resuming after its actual completion.</summary>
    public void Seek(TimeSpan position, bool resumePlayback)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(position, TimeSpan.Zero);
        if (!_session.CanSeek) throw new NotSupportedException("The native media source does not support seeking.");
        if (_source.Description.Duration is { } duration && position > duration) position = duration;
        var currentPosition = _session.Position;
        var starting = _source.StartingState;
        if (!_issuingPrimedSeek) CancelPreroll();
        var version = starting?.Version ?? 0;
        TraceState("Seek-request", currentPosition, starting, $"requested={position.Ticks}; resume={resumePlayback}");
        long command;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_seekPending && position == currentPosition)
            {
                command = 0;
            }
            else
            {
                command = ++_serial;
                _issuedCommand = command;
                _issuedTarget = position;
                _issuedStandalone = !_seekPending && _commandTarget is null;
                _provisionalCompletion = false;
                _seekPending = true;
                _completionObserved = false;
                _completionActual = null;
                _commandTarget = position;
                _minimumVersion = version + 1;
                _intent = resumePlayback && _preview.IsPresentationActive
                    ? new NativeDecodedPlayIntent(command, _preview.PresentationVersion, position) : null;
            }
        }
        TraceState("Seek-recorded", currentPosition, starting, $"command={command}; requested={position.Ticks}");
        if (command == 0)
        {
            if (_issuingPrimedSeek && _preroll is { } primed)
            {
                primed.Complete();
                lock (_gate) { _preroll = null; _prerollSeeking = false; }
            }
            if (resumePlayback) Play();
            return;
        }
        try
        {
            if (starting is null && !_issuingPrimedSeek)
            {
                _prerollPresentation = _preview.PresentationVersion;
                var preroll = new NativeDecodedPreroll(_source, _player, _preview, OnPrerollReady, OnPrerollFailed);
                lock (_gate) _preroll = preroll;
                preroll.Start();
                return;
            }
            _session.Position = position;
            TraceState("Seek-assigned", source: _source.StartingState, detail: $"command={command}; requested={position.Ticks}");
        }
        catch
        {
            CancelPreroll();
            lock (_gate)
            {
                if (_serial == command)
                {
                    _intent = null;
                    _commandTarget = null;
                    _seekPending = false;
                    _issuedStandalone = false;
                    _provisionalCompletion = false;
                }
            }
            throw;
        }
    }

    /// <summary>Initializes Windows once, then uses its ordinary paused seek with the original untrimmed timeline.</summary>
    private void OnPrerollReady(NativeDecodedPreroll preroll)
    {
        TimeSpan target;
        bool resume;
        lock (_gate)
        {
            if (_disposed || !ReferenceEquals(_preroll, preroll) || _commandTarget is not { } requested) return;
            target = requested;
            resume = _intent is not null || _playRequested;
            _commandTarget = null;
            _seekPending = false;
            _prerollSeeking = true;
        }
        if (!_preview.IsPresentationActive || _preview.PresentationVersion != _prerollPresentation)
        {
            CancelPreroll();
            return;
        }
        _player.Pause();
        _issuingPrimedSeek = true;
        try { Seek(target, resume); }
        finally { _issuingPrimedSeek = false; }
    }

    /// <summary>Retires failed native initialization without converting its temporary playback into user Play intent.</summary>
    private void OnPrerollFailed(NativeDecodedPreroll preroll, Exception error)
    {
        lock (_gate) { if (_disposed || !ReferenceEquals(_preroll, preroll)) return; }
        CancelIntent();
        try { CancelPreroll(); }
        catch (Exception cleanup) { error = new AggregateException(error, cleanup); }
        _reportFailure(error);
    }

    /// <summary>Stops internal initialization before restoring the user's mute state or exposing intermediate frames.</summary>
    private void CancelPreroll()
    {
        NativeDecodedPreroll? preroll;
        lock (_gate) preroll = _preroll;
        if (preroll is null) return;
        preroll.Dispose();
        lock (_gate)
        {
            if (ReferenceEquals(_preroll, preroll)) { _preroll = null; _prerollSeeking = false; }
        }
    }

    /// <summary>Unmutes and reveals an initialized source only after the original target completes on the native clock.</summary>
    private void CompletePreroll(long serial)
    {
        NativeDecodedPreroll? preroll;
        lock (_gate)
        {
            if (_disposed || serial != _serial || !_prerollSeeking || _seekPending || !_completionObserved ||
                _commandTarget is not null) return;
            preroll = _preroll;
        }
        if (preroll is null) return;
        preroll.Complete();
        lock (_gate)
        {
            if (ReferenceEquals(_preroll, preroll)) { _preroll = null; _prerollSeeking = false; }
        }
    }

    /// <summary>Retains at most one explicit Play; returning false leaves ordinary native processing untouched.</summary>
    private bool HoldPlay()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_seekPending) return false;
            _intent = new NativeDecodedPlayIntent(++_serial, _preview.PresentationVersion, _commandTarget ?? _target);
            return true;
        }
    }

    /// <summary>Associates received commands with the exact source request while preserving a newer programmatic target.</summary>
    private void OnStarting(DecodedMediaStreamSource sender, NativeDecodedStartingState state)
    {
        TraceState("Starting-enter", source: state);
        lock (_gate)
        {
            if (_disposed || state.Version <= _sourceVersion) return;
            var first = !_hasStarted;
            _hasStarted = true;
            var ownCommand = _commandTarget == state.RequestedPosition && state.Version >= _minimumVersion;
            if (ownCommand) _commandTarget = null;
            if (state.Version >= _minimumVersion &&
                (state.Version != _minimumVersion || state.RequestedPosition != _issuedTarget))
            {
                _issuedStandalone = false;
                _provisionalCompletion = false;
            }
            if (_commandTarget is null && _intent?.Target != state.RequestedPosition) _intent = null;
            _sourceVersion = state.Version;
            _target = state.RequestedPosition;
            _completionObserved = false;
            _completionActual = null;
            _seekPending = !first || ownCommand || _commandTarget is not null;
        }
        TraceState("Starting-recorded", source: state);
    }

    /// <summary>Suppresses only a received stock Play whose native seek is incomplete; SDK deferrals cannot preserve that intent.</summary>
    private void OnPlayReceived(MediaPlaybackCommandManager sender, MediaPlaybackCommandManagerPlayReceivedEventArgs args)
    {
        TraceState("StockPlay-enter");
        try
        {
            lock (_gate) _playRequested = true;
            if (_preview.IsPresentationActive && HoldPlay()) args.Handled = true;
        }
        catch (ObjectDisposedException) { args.Handled = true; }
        finally { TraceState("StockPlay-result"); }
    }

    /// <summary>Preserves the SDK Pause action while retiring any earlier retained Play.</summary>
    private void OnPauseReceived(MediaPlaybackCommandManager sender, MediaPlaybackCommandManagerPauseReceivedEventArgs args)
    {
        TraceState("StockPause-enter");
        CancelIntent();
        TraceState("StockPause-result");
    }

    /// <summary>Matches native completion to the current source target and rejects completions from an overlapping older seek.</summary>
    private void OnSeekCompleted(MediaPlaybackSession sender, object args)
    {
        var before = _source.StartingState;
        TraceState("Completion-enter", source: before);
        TimeSpan position;
        try { position = _session.Position; }
        catch (Exception error)
        {
            lock (_gate) { if (_disposed) return; }
            _reportFailure(error);
            return;
        }
        var state = _source.StartingState;
        var provisional = RecordProvisionalCompletion(position, state);
        var decision = provisional ? "standalone-command-completion" : "incoherent-source";
        try
        {
            if (provisional && _source.StartingState is { IsReady: true } ready) OnReady(_source, ready);
            if (before is null || state is null || state.ActualPosition is not { } actual ||
                before.Version != state.Version || before.RequestedPosition != state.RequestedPosition ||
                before.ActualPosition != actual)
                return;
            long serial;
            lock (_gate)
            {
                decision = provisional ? "owner-waiting-standalone-marker" : "owner-mismatch";
                if (_disposed || _commandTarget is not null || state.Version != _sourceVersion ||
                    state.RequestedPosition != _target) return;
                // Windows can finish a seek before asking for its target sample, including after another
                // seek was superseded. Retain only completion observed at this already aligned target.
                decision = provisional ? "standalone-command-completion" : "native-position-mismatch";
                if (!state.IsReady && position != actual)
                    return;
                _completionObserved = true;
                _completionActual = actual;
                _provisionalCompletion = false;
                decision = "waiting-target-sample";
                if (!state.IsReady) return;
                _seekPending = false;
                serial = _serial;
            }
            decision = "queue-play";
            QueuePlay(serial);
        }
        finally { TraceState("Completion-result", position, state, decision); }
    }

    /// <summary>Joins an early completion at the aligned target with that exact source version's target sample.</summary>
    private void OnReady(DecodedMediaStreamSource sender, NativeDecodedStartingState state)
    {
        var decision = "waiting-or-stale";
        try
        {
            long serial;
            lock (_gate)
            {
                if (_disposed || state.Version != _sourceVersion || _commandTarget is not null ||
                    state.RequestedPosition != _target || !state.IsReady) return;
                if (!_completionObserved && _provisionalCompletion && _issuedStandalone &&
                    state.Version == _minimumVersion && state.RequestedPosition == _issuedTarget)
                {
                    _completionObserved = true;
                    _completionActual = state.ActualPosition;
                    _provisionalCompletion = false;
                }
                if (!_completionObserved || _completionActual != state.ActualPosition) return;
                _seekPending = false;
                serial = _serial;
            }
            decision = "queue-play";
            QueuePlay(serial);
        }
        finally { TraceState("Ready", source: state, detail: decision); }
    }

    /// <summary>Retains a completion preceding source alignment only for one standalone, explicitly issued native command.</summary>
    /// <remarks>Windows does not identify completed source generations. An overlapping command cannot use this inference.
    /// Pause invalidates Play intent separately; the observed operation completion still allows that paused seek to retire.</remarks>
    private bool RecordProvisionalCompletion(TimeSpan position, NativeDecodedStartingState? state)
    {
        lock (_gate)
        {
            if (_disposed || !_seekPending || !_issuedStandalone || _issuedCommand == 0 || position != _issuedTarget ||
                state is { } current && (current.Version > _minimumVersion ||
                    current.Version == _minimumVersion && current.RequestedPosition != _issuedTarget)) return false;
            if (_commandTarget != _issuedTarget &&
                (_sourceVersion != _minimumVersion || _target != _issuedTarget)) return false;
            _provisionalCompletion = true;
            return true;
        }
    }

    /// <summary>Returns playback to the owning dispatcher without invoking native methods under a state lock.</summary>
    private void QueuePlay(long serial)
    {
        if (!_preview.DispatcherQueue.TryEnqueue(() =>
        {
            try { CompletePreroll(serial); ReleasePlay(serial); }
            catch (Exception error) { _reportFailure(error); }
        })) CancelIntent();
    }

    /// <summary>Requests still-current playback after readiness without consuming intent before native Playing confirmation.</summary>
    private void ReleasePlay(long serial)
    {
        var decision = "owner-mismatch";
        NativeDecodedStartingState? state = null;
        TimeSpan? observedPosition = null;
        MediaPlaybackState? observedState = null;
        try
        {
            NativeDecodedPlayIntent? intent;
            long version;
            TimeSpan? actual;
            lock (_gate)
            {
                if (_disposed || serial != _serial || _seekPending || !_completionObserved || _commandTarget is not null) return;
                intent = _intent;
                version = _sourceVersion;
                actual = _completionActual;
                decision = "intent-mismatch";
                if (intent is null || intent.Serial != serial || intent.Target != _target) return;
            }
            state = _source.StartingState;
            decision = "source-or-presentation-mismatch";
            if (state is null || state.Version != version || state.RequestedPosition != intent.Target ||
                state.ActualPosition != actual || !_source.IsStartingReady(version) || !_preview.IsPresentationActive ||
                intent.PresentationVersion != _preview.PresentationVersion) return;
            observedState = _session.PlaybackState;
            var playing = observedState == MediaPlaybackState.Playing;
            if (!playing) observedPosition = _session.Position;
            decision = "native-position-mismatch";
            if (!playing && observedPosition != actual) return;
            lock (_gate)
            {
                decision = "superseded-before-play";
                if (_disposed || serial != _serial || _intent != intent || _seekPending ||
                    _sourceVersion != version || _completionActual != actual) return;
                if (playing) _intent = null;
                else
                {
                    if (_playIssuedSerial != serial)
                    {
                        _playIssuedSerial = serial;
                        _pausedRetrySerial = 0;
                        _playAttempts = 0;
                    }
                    _playAttempts++;
                }
            }
            decision = playing ? "already-playing" : "invoke-play";
            if (!playing) _player.Play();
        }
        catch (Exception error) { decision = "exception:" + error.GetType().Name; _reportFailure(error); }
        finally { TraceState("ReleasePlay", observedPosition, state, $"serial={serial}; state={observedState}; decision={decision}"); }
    }

    /// <summary>Confirms received Play only at native Playing, or retries it once when a later Paused notification settles the seek.</summary>
    /// <remarks>Retries require an existing issued intent and matching target; a Paused event cannot create Play intent.
    /// Only one state-driven retry is allowed per command, so ignored commands cannot produce a callback loop.</remarks>
    private void OnPlaybackStateChanged(MediaPlaybackSession sender, object args)
    {
        MediaPlaybackState playback;
        TimeSpan position;
        try
        {
            playback = sender.PlaybackState;
            position = sender.Position;
        }
        catch (Exception error)
        {
            lock (_gate) { if (_disposed) return; }
            _reportFailure(error);
            return;
        }
        var source = _source.StartingState;
        var decision = "observe";
        long retry = 0;
        lock (_gate)
        {
            // A Paused that no seek or retained intent explains is the native answer to the last Play request.
            if (!_disposed && playback == MediaPlaybackState.Paused && !_seekPending && _intent is null) _playRequested = false;
            if (!_disposed && _intent is { } intent && intent.Serial == _playIssuedSerial &&
                !_seekPending && _completionObserved && _commandTarget is null &&
                source is { IsReady: true } && source.Version == _sourceVersion &&
                source.RequestedPosition == intent.Target && source.ActualPosition == _completionActual &&
                _preview.IsPresentationActive && intent.PresentationVersion == _preview.PresentationVersion)
            {
                if (playback == MediaPlaybackState.Playing)
                {
                    _intent = null;
                    decision = "confirmed-playing";
                }
                else if (playback == MediaPlaybackState.Paused && position == _completionActual &&
                    _pausedRetrySerial != intent.Serial)
                {
                    retry = _pausedRetrySerial = intent.Serial;
                    decision = "retry-settled-paused-once";
                }
            }
        }
        TraceState("PlaybackStateChanged", position, source, $"state={playback}; decision={decision}");
        if (retry != 0) QueuePlay(retry);
    }

    /// <summary>Invalidates queued, retained and requested Play without pretending the native seek itself has completed.</summary>
    /// <remarks>Pause, stock Pause, Stop, departure and failure all arrive here, so each of them also clears the request.</remarks>
    private void CancelIntent()
    {
        lock (_gate)
        {
            _serial++;
            _intent = null;
            _playRequested = false;
            _playIssuedSerial = 0;
            _pausedRetrySerial = 0;
            _playAttempts = 0;
        }
    }

    /// <summary>Cancels intent on explicit stock Stop or actual pane departure.</summary>
    private void OnCancelIntent(object? sender, EventArgs args)
    {
        TraceState("Stop-or-departure-enter");
        CancelIntent();
        CancelPreroll();
        lock (_gate)
        {
            _commandTarget = null;
            _issuedStandalone = false;
            _provisionalCompletion = false;
        }
        TraceState("Stop-or-departure-result");
    }

    /// <summary>Prevents a late seek completion from restarting a failed player.</summary>
    private void OnMediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
    {
        TraceState("MediaFailed-enter");
        CancelIntent();
        _preview.DispatcherQueue.TryEnqueue(CancelPreroll);
        TraceState("MediaFailed-result");
    }

    /// <summary>Retires completed playback intent without letting an older end notification cancel a new pending seek.</summary>
    private void OnMediaEnded(MediaPlayer sender, object args)
    {
        TraceState("MediaEnded-enter");
        lock (_gate)
        {
            _playRequested = false;
            if (!_seekPending && _commandTarget is null) CancelIntent();
        }
        TraceState("MediaEnded-result");
    }

    /// <summary>Rejects queued callbacks before detaching all borrowed source, player and pane events.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _serial++;
            _intent = null;
        }
        List<Exception>? failures = null;
        TryDetach(CancelPreroll, ref failures);
        TryDetach(() => _source.StartingRequested -= OnStarting, ref failures);
        TryDetach(() => _source.StartingReady -= OnReady, ref failures);
        TryDetach(() => _session.SeekCompleted -= OnSeekCompleted, ref failures);
        TryDetach(() => _session.PlaybackStateChanged -= OnPlaybackStateChanged, ref failures);
        TryDetach(() => _commands.PlayReceived -= OnPlayReceived, ref failures);
        TryDetach(() => _commands.PauseReceived -= OnPauseReceived, ref failures);
        TryDetach(() => _player.MediaFailed -= OnMediaFailed, ref failures);
        TryDetach(() => _player.MediaEnded -= OnMediaEnded, ref failures);
        _preview.PresentationDeactivated -= OnCancelIntent;
        _preview.NativeStopRequested -= OnCancelIntent;
        if (failures is not null) throw new AggregateException(failures);
    }

    /// <summary>Attempts every native subscription retirement while retaining original failures.</summary>
    private static void TryDetach(Action detach, ref List<Exception>? failures)
    {
        try { detach(); }
        catch (Exception error) { (failures ??= []).Add(error); }
    }

    /// <summary>Records finite command state without reading native properties or holding the state lock during listener I/O.</summary>
    private void TraceState(string name, TimeSpan? position = null,
        NativeDecodedStartingState? source = null, string? detail = null)
    {
        string entry;
        lock (_gate)
        {
            entry = string.Create(CultureInfo.InvariantCulture,
                $"DecodedSeek ticks={Stopwatch.GetTimestamp()} thread={Environment.CurrentManagedThreadId} event={name} " +
                $"version={_sourceVersion} target={_target.Ticks} commandTarget={_commandTarget?.Ticks} minimumVersion={_minimumVersion} " +
                $"serial={_serial} pending={_seekPending} completed={_completionObserved} completionActual={_completionActual?.Ticks} " +
                $"issuedCommand={_issuedCommand} issuedTarget={_issuedTarget.Ticks} standalone={_issuedStandalone} provisional={_provisionalCompletion} " +
                $"playIssuedSerial={_playIssuedSerial} pausedRetrySerial={_pausedRetrySerial} playAttempts={_playAttempts} playRequested={_playRequested} " +
                $"intentSerial={_intent?.Serial} intentTarget={_intent?.Target.Ticks} intentPresentation={_intent?.PresentationVersion} " +
                $"disposed={_disposed} nativePosition={position?.Ticks} sourceVersion={source?.Version} " +
                $"sourceRequested={source?.RequestedPosition.Ticks} sourceActual={source?.ActualPosition?.Ticks} " +
                $"sourceReady={source?.IsReady} detail={detail}");
        }
        Trace.WriteLine(entry);
    }
}
