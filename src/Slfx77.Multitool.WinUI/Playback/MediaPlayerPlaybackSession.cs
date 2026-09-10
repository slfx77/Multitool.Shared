using Windows.Media.Playback;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Adapts an application-owned Windows MediaPlayer to the common playback contract.</summary>
/// <remarks>Construct, command and dispose on the owning dispatcher. Disposing removes observation only; the caller owns player, source and streams.</remarks>
public sealed class MediaPlayerPlaybackSession : IPlaybackSession, IDisposable
{
    private readonly MediaPlayer _player;
    private readonly DispatcherQueue _dispatcher;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private PlaybackSnapshot _snapshot = PlaybackSnapshot.Empty;
    private bool _disposed;
    private bool _ended;
    private bool _stopped = true;
    private string? _error;

    /// <summary>Observes one existing player without changing its playback or volume.</summary>
    public MediaPlayerPlaybackSession(MediaPlayer player, DispatcherQueue dispatcher)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(dispatcher);
        if (!dispatcher.HasThreadAccess) throw new InvalidOperationException("Playback observation requires the owning dispatcher.");
        _player = player;
        _dispatcher = dispatcher;
        player.MediaEnded += OnEnded;
        player.MediaFailed += OnFailed;
        player.PlaybackSession.PlaybackStateChanged += OnStateChanged;
        _timer.Tick += OnTick;
        _timer.Start();
        Refresh();
    }

    /// <inheritdoc />
    public PlaybackSnapshot Snapshot => _snapshot;

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <summary>Starts or resumes the borrowed player on its owner thread.</summary>
    public ValueTask PlayAsync(CancellationToken cancellationToken = default)
    {
        VerifyCommand(cancellationToken);
        _ended = false;
        _stopped = false;
        _player.Play();
        Refresh();
        return ValueTask.CompletedTask;
    }

    /// <summary>Pauses without changing source position.</summary>
    public ValueTask PauseAsync(CancellationToken cancellationToken = default)
    {
        VerifyCommand(cancellationToken);
        if (!_player.PlaybackSession.CanPause) throw new NotSupportedException("This playback source cannot pause.");
        _player.Pause();
        Refresh();
        return ValueTask.CompletedTask;
    }

    /// <summary>Pauses and returns to the start; advertised only when both pause and seek are supported.</summary>
    public ValueTask StopAsync(CancellationToken cancellationToken = default)
    {
        VerifyCommand(cancellationToken);
        if (!_player.PlaybackSession.CanPause || !_player.PlaybackSession.CanSeek)
            throw new NotSupportedException("This playback source cannot stop and reset.");
        _player.Pause();
        _player.PlaybackSession.Position = TimeSpan.Zero;
        _stopped = true;
        _ended = false;
        Refresh();
        return ValueTask.CompletedTask;
    }

    /// <summary>Seeks a supported source while retaining its native playback state.</summary>
    public ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        VerifyCommand(cancellationToken);
        var session = _player.PlaybackSession;
        if (!session.CanSeek) throw new NotSupportedException("This playback source cannot seek.");
        session.Position = TimeSpan.FromTicks(Math.Clamp(position.Ticks, 0, Math.Max(0, session.NaturalDuration.Ticks)));
        _ended = false;
        Refresh();
        return ValueTask.CompletedTask;
    }

    /// <summary>Sets the borrowed player's volume without persisting application preferences.</summary>
    public ValueTask SetVolumeAsync(double volume, CancellationToken cancellationToken = default)
    {
        VerifyCommand(cancellationToken);
        if (!double.IsFinite(volume) || volume is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(volume));
        _player.Volume = volume;
        Refresh();
        return ValueTask.CompletedTask;
    }

    /// <summary>Detaches events and the bounded observation timer; it never disposes or stops the borrowed player.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTick;
        _player.MediaEnded -= OnEnded;
        _player.MediaFailed -= OnFailed;
        _player.PlaybackSession.PlaybackStateChanged -= OnStateChanged;
    }

    /// <summary>Rejects canceled, disposed or wrong-thread commands before modifying native state.</summary>
    private void VerifyCommand(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_dispatcher.HasThreadAccess) throw new InvalidOperationException("Playback commands require the owning dispatcher.");
    }

    /// <summary>Samples elapsed source time at a fixed interval without buffering media data.</summary>
    private void OnTick(object? sender, object args) => Refresh();

    /// <summary>Marshals native state notifications to the owner dispatcher.</summary>
    private void OnStateChanged(MediaPlaybackSession sender, object args) => _dispatcher.TryEnqueue(Refresh);

    /// <summary>Retains the completed state until a subsequent source command changes it.</summary>
    private void OnEnded(MediaPlayer sender, object args) => _dispatcher.TryEnqueue(() =>
    {
        if (_disposed) return;
        _ended = true;
        Refresh();
    });

    /// <summary>Captures a source failure without publishing capabilities that no longer work.</summary>
    private void OnFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args) => _dispatcher.TryEnqueue(() =>
    {
        if (_disposed) return;
        _error = string.IsNullOrWhiteSpace(args.ErrorMessage) ? args.ExtendedErrorCode.Message : args.ErrorMessage;
        Refresh();
    });

    /// <summary>Publishes changed immutable observations and the active source's native command capabilities.</summary>
    private void Refresh()
    {
        if (_disposed) return;
        var session = _player.PlaybackSession;
        if (session.PlaybackState == MediaPlaybackState.Playing) _stopped = false;
        var duration = session.NaturalDuration > TimeSpan.Zero ? session.NaturalDuration : (TimeSpan?)null;
        var state = _error is not null ? PlaybackState.Failed : _ended ? PlaybackState.Ended : session.PlaybackState switch
        {
            MediaPlaybackState.Playing => PlaybackState.Playing,
            MediaPlaybackState.Buffering or MediaPlaybackState.Opening => PlaybackState.Buffering,
            MediaPlaybackState.Paused => _stopped ? PlaybackState.Stopped : PlaybackState.Paused,
            _ => PlaybackState.Stopped
        };
        var capabilities = _error is null && _player.Source is not null
            ? PlaybackCapabilities.Play | PlaybackCapabilities.Volume : PlaybackCapabilities.None;
        if (capabilities != PlaybackCapabilities.None)
        {
            if (session.CanPause) capabilities |= PlaybackCapabilities.Pause;
            if (session.CanSeek && duration is not null) capabilities |= PlaybackCapabilities.Seek;
            if (session.CanPause && session.CanSeek) capabilities |= PlaybackCapabilities.Stop;
        }
        var snapshot = new PlaybackSnapshot(state, capabilities,
            _ended && duration is { } end ? end : session.Position, duration, _player.Volume, _error);
        if (snapshot == _snapshot) return;
        _snapshot = snapshot;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
