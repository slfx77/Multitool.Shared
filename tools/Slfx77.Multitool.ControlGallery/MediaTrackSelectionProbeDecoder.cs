using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>
///     Observes a real decoder's ownership and defers one public seek to exercise cancellation during native bridge
///     replacement.
/// </summary>
internal sealed class MediaTrackSelectionProbeDecoder : IDecodedMediaDecoder
{
    private readonly object _gate = new();
    private readonly IDecodedMediaDecoder _inner;
    private TaskCompletionSource? _activeSeekRelease;
    private int _audioReads;
    private int _canceledSeeks;
    private int _disposeCalls;
    private DecodedMediaTrackSelection? _expectedSeekSelection;
    private int _lateCalls;
    private TaskCompletionSource? _nextSeekEntered;
    private TaskCompletionSource? _nextSeekRelease;
    private Task? _retirement;
    private int _videoReads;

    /// <summary>Takes ownership of an already admitted actual decoder without changing its formats or initial selection.</summary>
    /// <param name="inner">The real FFmpeg decoder over the retained tiny fixture.</param>
    internal MediaTrackSelectionProbeDecoder(IDecodedMediaDecoder inner)
    {
        _inner = inner;
    }

    /// <summary>Actual video-read requests forwarded through the native bridge.</summary>
    internal int VideoReads => Volatile.Read(ref _videoReads);

    /// <summary>Actual audio-read requests forwarded through the native bridge.</summary>
    internal int AudioReads => Volatile.Read(ref _audioReads);

    /// <summary>Owning decoder retirement attempts; successful presentation changes must leave this at zero.</summary>
    internal int DisposeCalls => Volatile.Read(ref _disposeCalls);

    /// <summary>Calls incorrectly reaching the adapter after retirement begins.</summary>
    internal int LateCalls => Volatile.Read(ref _lateCalls);

    /// <summary>Deferred seeks actually canceled through their existing public cancellation token.</summary>
    internal int CanceledSeeks => Volatile.Read(ref _canceledSeeks);

    /// <inheritdoc />
    /// <summary>Returns the original decoder description without replacing its capabilities.</summary>
    public DecodedMediaDescription Description => _inner.Description;

    /// <inheritdoc />
    /// <summary>Returns the original decoder current track selection.</summary>
    public DecodedMediaTrackSelection Selection => _inner.Selection;

    /// <inheritdoc />
    /// <summary>Rejects calls after retirement, counts the video read and forwards its token unchanged.</summary>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        VerifyLive();
        Interlocked.Increment(ref _videoReads);
        return _inner.ReadVideoAsync(cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Rejects calls after retirement, counts the audio read and forwards the borrowed buffer and token.</summary>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        VerifyLive();
        Interlocked.Increment(ref _audioReads);
        return _inner.ReadAudioAsync(samples, cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>
    ///     Holds only the armed selection seek, counts cancellation while held and otherwise returns the decoder aligned
    ///     position.
    /// </summary>
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        VerifyLive();
        TaskCompletionSource? entered;
        TaskCompletionSource? release;
        lock (_gate)
        {
            var matches = request.Selection == _expectedSeekSelection;
            entered = matches ? _nextSeekEntered : null;
            release = matches ? _nextSeekRelease : null;
            if (matches)
            {
                _nextSeekEntered = null;
                _nextSeekRelease = null;
                _expectedSeekSelection = null;
                _activeSeekRelease = release;
            }
        }

        if (release is not null)
        {
            entered!.TrySetResult();
            try
            {
                await release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref _canceledSeeks);
                throw;
            }
            finally
            {
                lock (_gate)
                {
                    _activeSeekRelease = null;
                }
            }
        }

        return await _inner.SeekAsync(request, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <summary>Starts the owned decoder retirement once and returns the same cleanup task on later calls.</summary>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_retirement is null)
            {
                Interlocked.Increment(ref _disposeCalls);
                _retirement = _inner.DisposeAsync().AsTask();
            }

            return new ValueTask(_retirement);
        }
    }

    /// <summary>Defers the intended replacement's seek, leaving a predecessor's pending restoration free to finish.</summary>
    /// <param name="expectedSelection">The replacement selection whose coordinated seek is being observed.</param>
    /// <returns>Completion when a seek for that exact selection reaches the decoder.</returns>
    internal Task BlockNextSeek(DecodedMediaTrackSelection expectedSelection)
    {
        ArgumentNullException.ThrowIfNull(expectedSelection);
        lock (_gate)
        {
            if (_nextSeekEntered is not null || _activeSeekRelease is not null)
            {
                throw new InvalidOperationException("A probe seek is already deferred.");
            }

            _nextSeekEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _nextSeekRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _expectedSeekSelection = expectedSelection;
            return _nextSeekEntered.Task;
        }
    }

    /// <summary>Allows a deferred seek to continue after an actual pane-visibility transition.</summary>
    internal void ReleaseBlockedSeek()
    {
        lock (_gate)
        {
            _activeSeekRelease?.TrySetResult();
            _nextSeekRelease?.TrySetResult();
        }
    }

    /// <summary>Detects a late bridge request without permitting it to touch the retired real decoder.</summary>
    private void VerifyLive()
    {
        if (DisposeCalls == 0)
        {
            return;
        }

        Interlocked.Increment(ref _lateCalls);
        throw new ObjectDisposedException(nameof(MediaTrackSelectionProbeDecoder));
    }
}
