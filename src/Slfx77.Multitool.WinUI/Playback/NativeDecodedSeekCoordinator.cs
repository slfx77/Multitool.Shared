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
    private bool _overlapping;
    private bool _completionObserved;
    private bool _disposed;
    private (long Version, TimeSpan Target)? _earlyCompletion;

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
        if (!HoldPlay()) _player.Play();
    }

    /// <summary>Cancels retained Play even when native Starting has not yet announced a programmatic seek.</summary>
    public void Pause()
    {
        CancelIntent();
        _player.Pause();
    }

    /// <summary>Registers a programmatic seek before changing native position, optionally resuming after its actual completion.</summary>
    public void Seek(TimeSpan position, bool resumePlayback)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(position, TimeSpan.Zero);
        if (!_session.CanSeek) throw new NotSupportedException("The native media source does not support seeking.");
        if (_source.Description.Duration is { } duration && position > duration) position = duration;
        var currentPosition = _session.Position;
        var version = _source.StartingState?.Version ?? 0;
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
                _overlapping = _seekPending;
                _seekPending = true;
                _completionObserved = false;
                _commandTarget = position;
                _minimumVersion = version + 1;
                _intent = resumePlayback && _preview.IsPresentationActive
                    ? new NativeDecodedPlayIntent(command, _preview.PresentationVersion, position) : null;
            }
        }
        if (command == 0)
        {
            if (resumePlayback) Play();
            return;
        }
        try { _session.Position = position; }
        catch
        {
            lock (_gate)
            {
                if (_serial == command)
                {
                    _intent = null;
                    _commandTarget = null;
                    _seekPending = false;
                }
            }
            throw;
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
        lock (_gate)
        {
            if (_disposed) return;
            var first = !_hasStarted;
            _hasStarted = true;
            var ownCommand = _commandTarget == state.RequestedPosition && state.Version >= _minimumVersion;
            if (!ownCommand) _overlapping = _seekPending;
            if (ownCommand) _commandTarget = null;
            if (_commandTarget is null && _intent?.Target != state.RequestedPosition) _intent = null;
            _sourceVersion = state.Version;
            _target = state.RequestedPosition;
            _completionObserved = !_overlapping && _earlyCompletion is { } early &&
                early.Version == state.Version && early.Target == state.RequestedPosition;
            _earlyCompletion = null;
            _seekPending = !first || ownCommand || _commandTarget is not null;
        }
    }

    /// <summary>Suppresses only a received stock Play whose native seek is incomplete; SDK deferrals cannot preserve that intent.</summary>
    private void OnPlayReceived(MediaPlaybackCommandManager sender, MediaPlaybackCommandManagerPlayReceivedEventArgs args)
    {
        try
        {
            if (_preview.IsPresentationActive && HoldPlay()) args.Handled = true;
        }
        catch (ObjectDisposedException) { args.Handled = true; }
    }

    /// <summary>Preserves the SDK Pause action while retiring any earlier retained Play.</summary>
    private void OnPauseReceived(MediaPlaybackCommandManager sender, MediaPlaybackCommandManagerPauseReceivedEventArgs args) => CancelIntent();

    /// <summary>Matches native completion to the current source target and rejects completions from an overlapping older seek.</summary>
    private void OnSeekCompleted(MediaPlaybackSession sender, object args)
    {
        var state = _source.StartingState;
        if (state is null) return;
        long serial;
        lock (_gate)
        {
            if (_disposed || _commandTarget is not null) return;
            if (state.Version != _sourceVersion)
            {
                if (!_seekPending) _earlyCompletion = (state.Version, state.RequestedPosition);
                return;
            }
            if (!state.IsReady)
            {
                _completionObserved = !_overlapping;
                return;
            }
            _completionObserved = true;
            _seekPending = false;
            serial = _serial;
        }
        QueuePlay(serial);
    }

    /// <summary>Joins an early standalone native completion with the exact target sample becoming ready.</summary>
    private void OnReady(DecodedMediaStreamSource sender, NativeDecodedStartingState state)
    {
        long serial;
        lock (_gate)
        {
            if (_disposed || state.Version != _sourceVersion || _commandTarget is not null ||
                !_completionObserved || _overlapping) return;
            _seekPending = false;
            serial = _serial;
        }
        QueuePlay(serial);
    }

    /// <summary>Returns playback to the owning dispatcher without invoking native methods under a state lock.</summary>
    private void QueuePlay(long serial)
    {
        if (!_preview.DispatcherQueue.TryEnqueue(() => ReleasePlay(serial))) CancelIntent();
    }

    /// <summary>Executes one still-current received intent after source readiness, native completion and pane checks.</summary>
    private void ReleasePlay(long serial)
    {
        NativeDecodedPlayIntent? intent;
        long version;
        lock (_gate)
        {
            if (_disposed || serial != _serial || _seekPending || !_completionObserved || _commandTarget is not null) return;
            intent = _intent;
            version = _sourceVersion;
            if (intent is null || intent.Serial != serial || intent.Target != _target) return;
            _intent = null;
        }
        if (!_source.IsStartingReady(version) || !_preview.IsPresentationActive ||
            intent.PresentationVersion != _preview.PresentationVersion) return;
        try { _player.Play(); }
        catch (Exception error) { _reportFailure(error); }
    }

    /// <summary>Invalidates queued and retained Play without pretending the native seek itself has completed.</summary>
    private void CancelIntent()
    {
        lock (_gate)
        {
            _serial++;
            _intent = null;
        }
    }

    /// <summary>Cancels intent on explicit stock Stop or actual pane departure.</summary>
    private void OnCancelIntent(object? sender, EventArgs args) => CancelIntent();

    /// <summary>Prevents a late seek completion from restarting a failed player.</summary>
    private void OnMediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args) => CancelIntent();

    /// <summary>Retires completed playback intent without letting an older end notification cancel a new pending seek.</summary>
    private void OnMediaEnded(MediaPlayer sender, object args)
    {
        lock (_gate)
        {
            if (!_seekPending && _commandTarget is null) CancelIntent();
        }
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
        TryDetach(() => _source.StartingRequested -= OnStarting, ref failures);
        TryDetach(() => _source.StartingReady -= OnReady, ref failures);
        TryDetach(() => _session.SeekCompleted -= OnSeekCompleted, ref failures);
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
}
