using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Windows.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Remembers native position and received playback intent for a codec fallback without running another clock.</summary>
internal sealed class NativeMediaRecoveryState : IDisposable
{
    private readonly MediaPlaybackCommandManager _commands;
    private readonly object _gate = new();
    private readonly MediaPlayer _player;
    private readonly NativeMediaPreview _preview;
    private readonly MediaPlaybackSession _session;
    private bool _disposed;
    private bool _failed;
    private bool _play;
    private bool _playRequested;
    private TimeSpan _position;

    /// <summary>Observes the borrowed player's native clock before its source is assigned.</summary>
    /// <param name="player">The current native player, retained by its session.</param>
    /// <param name="preview">The persistent preview whose departure and Stop cancel restoration.</param>
    internal NativeMediaRecoveryState(MediaPlayer player, NativeMediaPreview preview)
    {
        _player = player;
        _session = player.PlaybackSession;
        _commands = player.CommandManager;
        _preview = preview;
        try
        {
            _session.PositionChanged += OnPositionChanged;
            _session.PlaybackStateChanged += OnStateChanged;
            _commands.PlayReceived += OnPlayReceived;
            _commands.PauseReceived += OnPauseReceived;
            player.MediaFailed += OnFailed;
            player.MediaEnded += OnEnded;
            preview.PresentationDeactivated += OnStop;
            preview.NativeStopRequested += OnStop;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Removes all observers before the borrowed native player retires.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        Exception? failure = null;
        Release(() => _session.PositionChanged -= OnPositionChanged, ref failure);
        Release(() => _session.PlaybackStateChanged -= OnStateChanged, ref failure);
        Release(() => _commands.PlayReceived -= OnPlayReceived, ref failure);
        Release(() => _commands.PauseReceived -= OnPauseReceived, ref failure);
        Release(() => _player.MediaFailed -= OnFailed, ref failure);
        Release(() => _player.MediaEnded -= OnEnded, ref failure);
        _preview.PresentationDeactivated -= OnStop;
        _preview.NativeStopRequested -= OnStop;
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>Records an explicit programmatic Play or Pause without manipulating native playback.</summary>
    /// <param name="play">True for Play, false for Pause.</param>
    internal void SetPlayIntent(bool play)
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                _play = play;
                _playRequested = play;
            }
        }
    }

    /// <summary>Snapshots the native clock and intent before retiring its failed source.</summary>
    /// <returns>The last native elapsed position and whether playback should resume in the same active pane epoch.</returns>
    internal (TimeSpan Position, bool Resume) Capture()
    {
        OnPositionChanged(_session, EventArgs.Empty);
        lock (_gate)
        {
            return (_position, !_disposed && _play);
        }
    }

    /// <summary>Copies actual native elapsed time while the source is usable, ignoring failure-induced resets.</summary>
    private void OnPositionChanged(MediaPlaybackSession sender, object args)
    {
        lock (_gate)
        {
            if (_disposed || _failed)
            {
                return;
            }
        }

        TimeSpan position;
        try
        {
            position = sender.Position;
            if (position == TimeSpan.Zero &&
                sender.PlaybackState is MediaPlaybackState.None or MediaPlaybackState.Opening)
            {
                return;
            }
        }
        catch (Exception error) when (error is COMException or ObjectDisposedException or InvalidOperationException)
        {
            return;
        }

        lock (_gate)
        {
            if (!_disposed && !_failed)
            {
                _position = position < TimeSpan.Zero ? TimeSpan.Zero : position;
            }
        }
    }

    /// <summary>Observes settled Play/Pause while preserving explicit intent through Opening, Buffering and failed states.</summary>
    private void OnStateChanged(MediaPlaybackSession sender, object args)
    {
        MediaPlaybackState state;
        try
        {
            state = sender.PlaybackState;
        }
        catch (Exception error) when (error is COMException or ObjectDisposedException or InvalidOperationException)
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed || _failed)
            {
                return;
            }

            if (state == MediaPlaybackState.Playing)
            {
                _play = true;
                _playRequested = false;
            }
            else if (state == MediaPlaybackState.Paused && !_playRequested)
            {
                _play = false;
            }
        }
    }

    /// <summary>Records stock Play without intercepting the command.</summary>
    private void OnPlayReceived(MediaPlaybackCommandManager sender,
        MediaPlaybackCommandManagerPlayReceivedEventArgs args)
    {
        SetPlayIntent(true);
    }

    /// <summary>Records stock Pause without intercepting the command.</summary>
    private void OnPauseReceived(MediaPlaybackCommandManager sender,
        MediaPlaybackCommandManagerPauseReceivedEventArgs args)
    {
        SetPlayIntent(false);
    }

    /// <summary>Freezes the last useful position before Windows resets its failed source.</summary>
    private void OnFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
    {
        lock (_gate)
        {
            _failed = true;
        }
    }

    /// <summary>Prevents completed media from restarting during an unrelated support notification.</summary>
    private void OnEnded(MediaPlayer sender, object args)
    {
        SetPlayIntent(false);
    }

    /// <summary>Resets restoration on departure or Stop even if failure has already frozen native observation.</summary>
    private void OnStop(object? sender, EventArgs args)
    {
        lock (_gate)
        {
            _position = TimeSpan.Zero;
            _play = false;
            _playRequested = false;
        }
    }

    /// <summary>Attempts each native unsubscription while preserving the first actual cleanup error.</summary>
    private static void Release(Action release, ref Exception? failure)
    {
        try
        {
            release();
        }
        catch (Exception error)
        {
            failure ??= error;
        }
    }
}
