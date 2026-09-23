using Windows.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Starts a muted native clock once so an unopened decoded stream can accept its first paused seek.</summary>
/// <remarks>The coordinator retains source ownership and user intent. All public methods require its dispatcher.</remarks>
internal sealed class NativeDecodedPreroll : IDisposable
{
    private readonly DecodedMediaStreamSource _source;
    private readonly MediaPlayer _player;
    private readonly MediaPlaybackSession _session;
    private readonly NativeMediaPreview _preview;
    private readonly Action<NativeDecodedPreroll> _ready;
    private readonly Action<NativeDecodedPreroll, Exception> _failed;
    private readonly CancellationTokenSource _deadline = new();
    private bool _started;
    private bool _retiring;
    private bool _completed;
    private bool _readyNotified;
    private bool _failureNotified;
    private bool _sourceSubscribed;
    private bool _stateSubscribed;
    private bool _restoreMute;
    private bool _originalMute;
    private bool _coverApplied;
    private bool _playIssued;

    /// <summary>Borrows the exact source, player and preview, with owner callbacks dispatched only while this operation remains active.</summary>
    internal NativeDecodedPreroll(DecodedMediaStreamSource source, MediaPlayer player, NativeMediaPreview preview,
        Action<NativeDecodedPreroll> ready, Action<NativeDecodedPreroll, Exception> failed)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _preview = preview ?? throw new ArgumentNullException(nameof(preview));
        _ready = ready ?? throw new ArgumentNullException(nameof(ready));
        _failed = failed ?? throw new ArgumentNullException(nameof(failed));
        _session = player.PlaybackSession;
    }

    /// <summary>Covers and mutes the retained player before one internal Play, without creating user playback intent.</summary>
    internal void Start()
    {
        if (_started || _retiring || _completed) return;
        _started = true;
        try
        {
            _originalMute = _player.IsMuted;
            _restoreMute = true;
            _source.StartingReady += OnSourceReady;
            _sourceSubscribed = true;
            _session.PlaybackStateChanged += OnPlaybackStateChanged;
            _stateSubscribed = true;
            _ = WatchDeadlineAsync(_deadline.Token);
            _coverApplied = true;
            _preview.SetPreroll(_player, true);
            _player.IsMuted = true;
            _playIssued = true;
            _player.Play();
            ObserveReady();
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Queues observation after native target samples become available without calling the owner from a decoder thread.</summary>
    private void OnSourceReady(DecodedMediaStreamSource sender, NativeDecodedStartingState state) => QueueObservation();

    /// <summary>Checks readiness again when Windows answers Play, including when target samples arrived earlier.</summary>
    private void OnPlaybackStateChanged(MediaPlaybackSession sender, object args) => QueueObservation();

    /// <summary>Returns native callbacks to the owning dispatcher; shutdown may reject a callback that can no longer run safely.</summary>
    private void QueueObservation() => _preview.DispatcherQueue.TryEnqueue(ObserveReady);

    /// <summary>Notifies the owner once only when the same ready source state and actual native Playing are observed together.</summary>
    private void ObserveReady()
    {
        if (!_started || _retiring || _completed || _readyNotified || _failureNotified) return;
        try
        {
            var state = _source.StartingState;
            if (state is not { IsReady: true } || _session.PlaybackState != MediaPlaybackState.Playing ||
                !ReferenceEquals(state, _source.StartingState)) return;
            _readyNotified = true;
            _ready(this);
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Keeps one deadline active through initial readiness and the owner's subsequent paused seek.</summary>
    private async Task WatchDeadlineAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
            _preview.DispatcherQueue.TryEnqueue(() => ReportFailure(
                new TimeoutException("The decoded native preroll and paused seek did not complete within 15 seconds.")));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    /// <summary>Delivers the original failure once while leaving borrowed resources retained for owner-directed cancellation.</summary>
    private void ReportFailure(Exception error)
    {
        if (_retiring || _completed || _failureNotified) return;
        _failureNotified = true;
        _failed(this, error);
    }

    /// <summary>Retires observation and restores mute and preview presentation without issuing playback commands.</summary>
    /// <remarks>Each cleanup flag clears only after success, so a thrown native failure leaves unfinished cleanup retryable.</remarks>
    internal void Complete()
    {
        if (_completed) return;
        _retiring = true;
        _deadline.Cancel();
        if (_sourceSubscribed)
        {
            _source.StartingReady -= OnSourceReady;
            _sourceSubscribed = false;
        }
        if (_stateSubscribed)
        {
            _session.PlaybackStateChanged -= OnPlaybackStateChanged;
            _stateSubscribed = false;
        }
        if (_restoreMute)
        {
            _player.IsMuted = _originalMute;
            _restoreMute = false;
        }
        if (_coverApplied)
        {
            _preview.SetPreroll(_player, false);
            _coverApplied = false;
        }
        _deadline.Dispose();
        _completed = true;
    }

    /// <summary>Cancels internal playback before removing mute and cover; failed Pause preserves those protections for retry.</summary>
    public void Dispose()
    {
        if (_completed) return;
        _retiring = true;
        if (_playIssued) _player.Pause();
        Complete();
    }
}
