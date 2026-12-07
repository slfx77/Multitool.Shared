using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Playback;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Adapts one exact selected native clip or concurrent timeline to the shared external playback transport.</summary>
/// <remarks>
///     This session borrows the view and its source; Dispose only detaches observations.
///     Construction, commands and disposal require the view's owning UI thread. Snapshot reads are cached
///     and do not access native state. Supply the same source-lifetime token used to open the view.
///     No timer, source lease, native renderer, implicit duration or independent playback clock is created.
/// </remarks>
public sealed class NativeScenePlaybackSession : IPlaybackSession, IDisposable
{
    private readonly NativeSceneAnimationClip? _clip;
    private readonly TimeSpan? _duration;
    private readonly bool _loop;
    private readonly CancellationToken _sourceCancellation;
    private readonly NativeSceneView _view;
    private bool _disposed;
    private bool _executing;
    private bool _invalidated;
    private PlaybackSnapshot _snapshot = PlaybackSnapshot.Empty;

    /// <summary>Borrows an already selected clip in one exact live source domain without sampling or playing it.</summary>
    /// <param name="view">Borrowed native scene view.</param>
    /// <param name="requestIdentity">Nonzero current request identity within this exact view.</param>
    /// <param name="document">Exact adopted immutable document reference, not a source lease.</param>
    /// <param name="sceneIndex">Exact original selected scene index.</param>
    /// <param name="clip">Original selected animation index and explicit positive interval.</param>
    /// <param name="loop">Immutable explicit loop policy for commands from this session.</param>
    /// <param name="sourceCancellation">The same source lifetime passed when opening the view.</param>
    /// <exception cref="ArgumentException">The source identity, selected clip or playback interval is invalid.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The view is unusable, has a conflicting interval, or is accessed off its UI
    ///     thread.
    /// </exception>
    /// <exception cref="OperationCanceledException">The source lifetime has ended.</exception>
    public NativeScenePlaybackSession(NativeSceneView view, long requestIdentity, ModelDocument document,
        int sceneIndex, NativeSceneAnimationClip clip, bool loop = false,
        CancellationToken sourceCancellation = default) : this(view, requestIdentity, document, sceneIndex,
        clip ?? throw new ArgumentNullException(nameof(clip)), null, loop, sourceCancellation)
    {
    }

    /// <summary>Borrows an already selected concurrent timeline without sampling, playing or inferring a total duration.</summary>
    /// <param name="view">Borrowed native scene view.</param>
    /// <param name="requestIdentity">Nonzero request identity within this exact view.</param>
    /// <param name="document">Exact adopted immutable document reference, not a source lease.</param>
    /// <param name="sceneIndex">Exact selected source scene.</param>
    /// <param name="timeline">The exact immutable policy currently selected by the native renderer.</param>
    /// <param name="sourceCancellation">The same source lifetime used to open the view.</param>
    /// <exception cref="ArgumentException">The policy belongs to another document or a source identity is invalid.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The source or selected timeline is unavailable, or the call is off the UI
    ///     thread.
    /// </exception>
    /// <exception cref="OperationCanceledException">The source lifetime has ended.</exception>
    /// <remarks>
    ///     The transport duration remains null even when individual clips have known durations.
    ///     Individual clamp and loop policies do not define a common timeline endpoint.
    /// </remarks>
    public NativeScenePlaybackSession(NativeSceneView view, long requestIdentity, ModelDocument document,
        int sceneIndex, SceneAnimationTimeline timeline, CancellationToken sourceCancellation = default) :
        this(view, requestIdentity, document, sceneIndex, null,
            timeline ?? throw new ArgumentNullException(nameof(timeline)), false, sourceCancellation)
    {
    }

    /// <summary>Attaches either validated selection to the same borrowed source observations and command owner.</summary>
    /// <param name="view">Exact borrowed view.</param>
    /// <param name="requestIdentity">Exact nonzero request generation.</param>
    /// <param name="document">Exact adopted document.</param>
    /// <param name="sceneIndex">Selected source scene.</param>
    /// <param name="clip">Selected bounded clip, or null for a timeline.</param>
    /// <param name="timeline">Selected concurrent policy, or null for a clip.</param>
    /// <param name="loop">Single-clip loop policy, unused by concurrent timelines.</param>
    /// <param name="sourceCancellation">Borrowed source lifetime.</param>
    private NativeScenePlaybackSession(NativeSceneView view, long requestIdentity, ModelDocument document,
        int sceneIndex, NativeSceneAnimationClip? clip, SceneAnimationTimeline? timeline, bool loop,
        CancellationToken sourceCancellation)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requestIdentity);
        if ((uint)sceneIndex >= (uint)document.Scenes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        }

        if (clip is not null && (uint)clip.ClipIndex >= (uint)document.Animations.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(clip));
        }

        if (timeline is not null && !ReferenceEquals(timeline.Document, document))
        {
            throw new ArgumentException("The timeline belongs to another scene document.", nameof(timeline));
        }

        _view = view;
        _sourceCancellation = sourceCancellation;
        RequestIdentity = requestIdentity;
        Document = document;
        SceneIndex = sceneIndex;
        _clip = clip;
        Timeline = timeline;
        _loop = loop;
        _duration = clip is null ? null : GetDuration(clip);
        VerifyAccess();
        sourceCancellation.ThrowIfCancellationRequested();
        var current = view.Snapshot;
        if (!MatchesDomain(current) || !IsUsable(current))
        {
            throw new InvalidOperationException(
                "The exact selected scene animation policy is not available for this session.");
        }

        _snapshot = ConvertSnapshot(current);
        _view.StateChanged += OnViewStateChanged;
    }

    /// <summary>Gets the exact request identity within the borrowed view.</summary>
    public long RequestIdentity { get; }

    /// <summary>Gets the exact borrowed document reference; this property does not acquire source ownership.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the original selected scene index.</summary>
    public int SceneIndex { get; }

    /// <summary>Gets the immutable original clip and explicit interval for a single-clip session.</summary>
    /// <exception cref="InvalidOperationException">This session selects a concurrent timeline.</exception>
    public NativeSceneAnimationClip Clip => _clip ??
                                            throw new InvalidOperationException(
                                                "Concurrent scene playback has no single selected clip.");

    /// <summary>Gets the selected concurrent policy, or null for an existing single-clip session.</summary>
    public SceneAnimationTimeline? Timeline { get; }

    /// <summary>Gets the immutable single-clip loop policy.</summary>
    /// <exception cref="InvalidOperationException">Concurrent clips have independent loop policies.</exception>
    public bool Loop => _clip is not null
        ? _loop
        : throw new InvalidOperationException("Concurrent scene playback has no aggregate loop policy.");

    /// <summary>Gets the positive single-clip duration, retaining the original Float32 endpoint for commands.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The concurrent timeline has no aggregate duration; Snapshot.Duration is
    ///     null.
    /// </exception>
    public TimeSpan Duration => _duration ??
                                throw new InvalidOperationException(
                                    "Concurrent scene playback has no aggregate duration.");

    /// <summary>Gets the latest immutable observation without reading WinUI or native state.</summary>
    public PlaybackSnapshot Snapshot => _sourceCancellation.IsCancellationRequested
        ? PlaybackSnapshot.Empty
        : Volatile.Read(ref _snapshot);

    /// <summary>Detaches this observer without stopping, clearing, disposing or otherwise mutating the borrowed view/source.</summary>
    public void Dispose()
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _view.StateChanged -= OnViewStateChanged;
        Volatile.Write(ref _snapshot, PlaybackSnapshot.Empty);
        NotifyChanged();
    }

    /// <summary>Reports cached observations on the UI thread; independent observer exceptions are contained.</summary>
    public event EventHandler? Changed;

    /// <summary>Starts or resumes the selected native policy; only a bounded clip endpoint replays from zero.</summary>
    /// <param name="cancellationToken">Command cancellation checked before playback mutation.</param>
    /// <returns>Synchronous completion after the existing native controller accepts the command.</returns>
    public ValueTask PlayAsync(CancellationToken cancellationToken = default)
    {
        return Execute(() =>
            Timeline is { } timeline
                ? _view.PlayTimeline(timeline)
                : _view.Play(Clip.ClipIndex, Clip.IntervalEndSeconds!.Value, Loop), cancellationToken, true);
    }

    /// <summary>Pauses the existing clock at its last complete source sample.</summary>
    /// <param name="cancellationToken">Command cancellation checked before playback mutation.</param>
    /// <returns>Synchronous completion after the current source is paused.</returns>
    public ValueTask PauseAsync(CancellationToken cancellationToken = default)
    {
        return Execute(() =>
        {
            _view.Pause();
            return true;
        }, cancellationToken);
    }

    /// <summary>Resets the selected clip or global timeline to zero after current-source checks.</summary>
    /// <param name="cancellationToken">Command cancellation checked even when no reset sample is necessary.</param>
    /// <returns>Synchronous completion after the complete reset sample, or the verified idempotent state.</returns>
    public ValueTask StopAsync(CancellationToken cancellationToken = default)
    {
        return Execute(() =>
        {
            var current = _view.Snapshot;
            var position = Timeline is null ? current.Position : current.PresentationTimeSeconds;
            return (!current.IsPlaying && position == 0 && current.Failure is null) ||
                   _view.Stop();
        }, cancellationToken);
    }

    /// <summary>Seeks source time without changing the same selection's successful play/pause intent.</summary>
    /// <param name="position">Absolute time, clamped below zero and to a single clip's end when applicable.</param>
    /// <param name="cancellationToken">Cancellation also observed by the paired synchronous sampler.</param>
    /// <returns>Synchronous completion after both pose and normals publish successfully.</returns>
    public ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        return Execute(() =>
            Timeline is { } timeline
                ? _view.SeekTimeline(timeline, Math.Max(0, position.TotalSeconds), cancellationToken)
                : _view.SeekPlayback(Clip.ClipIndex, Clip.ToSeconds(position, Duration), Clip.IntervalEndSeconds!.Value,
                    Loop, cancellationToken), cancellationToken);
    }

    /// <summary>Rejects volume because this scene session owns no audio output.</summary>
    /// <param name="volume">Unused requested audio volume.</param>
    /// <param name="cancellationToken">Cancellation checked before reporting unsupported capability.</param>
    /// <returns>No successful completion; volume is unsupported.</returns>
    /// <exception cref="NotSupportedException">Scene animation has no volume command.</exception>
    public ValueTask SetVolumeAsync(double volume, CancellationToken cancellationToken = default)
    {
        RequireCurrent(cancellationToken);
        throw new NotSupportedException("Native scene animation does not provide audio volume.");
    }

    /// <summary>Validates and converts an explicit playable interval before attaching a transport session.</summary>
    /// <param name="clip">Exact caller-supplied interval metadata.</param>
    /// <returns>A positive TimeSpan duration; this does not validate the index against a document.</returns>
    /// <exception cref="ArgumentException">The interval is absent, zero, too short, or outside TimeSpan's range.</exception>
    public static TimeSpan GetDuration(NativeSceneAnimationClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return clip.GetDuration();
    }

    /// <summary>Serializes borrowed commands and rejects stale, canceled or false results instead of reporting success.</summary>
    /// <param name="command">One synchronous operation on the existing scene controller.</param>
    /// <param name="cancellationToken">Caller command lifetime.</param>
    /// <param name="requirePlay">Whether the exact controller Play admission must currently be true.</param>
    /// <returns>Synchronous completion with an updated immutable observation.</returns>
    private ValueTask Execute(Func<bool> command, CancellationToken cancellationToken, bool requirePlay = false)
    {
        var current = RequireCurrent(cancellationToken);
        if (_executing)
        {
            throw new InvalidOperationException("A native scene transport command is already executing.");
        }

        if (requirePlay && !current.CanPlay)
        {
            throw new InvalidOperationException("The native scene presentation cannot currently play.");
        }

        _executing = true;
        try
        {
            var succeeded = command();
            current = RequireCurrent(cancellationToken);
            if (!succeeded)
            {
                if (current.Failure is { } failure)
                {
                    ExceptionDispatchInfo.Capture(failure).Throw();
                }

                throw new InvalidOperationException("The current native scene command was not accepted.");
            }
        }
        finally
        {
            _executing = false;
            Refresh();
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Checks actual current source state before every command, including idempotent and unsupported commands.</summary>
    /// <param name="cancellationToken">Caller command lifetime.</param>
    /// <returns>The current exact source observation.</returns>
    private NativeSceneViewSnapshot RequireCurrent(CancellationToken cancellationToken)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        _sourceCancellation.ThrowIfCancellationRequested();
        var current = _view.Snapshot;
        if (_invalidated || !MatchesDomain(current))
        {
            _invalidated = true;
            throw new OperationCanceledException(
                "The borrowed native scene request, clip or interval is no longer current.");
        }

        if (!IsUsable(current))
        {
            throw new InvalidOperationException("The native scene source is no longer usable.", current.Failure);
        }

        return current;
    }

    /// <summary>Matches source and selection identity without relying on names, paths or a common timeline duration.</summary>
    /// <param name="current">Actual UI-thread view observation.</param>
    /// <returns>Whether this session still describes that exact source and selected policy.</returns>
    private bool MatchesDomain(NativeSceneViewSnapshot current)
    {
        if (!current.IsSourceCurrent || current.RequestIdentity != RequestIdentity ||
            !ReferenceEquals(current.Document, Document) || current.SceneIndex != SceneIndex)
        {
            return false;
        }

        if (Timeline is { } timeline)
        {
            return ReferenceEquals(current.AnimationTimeline, timeline) && current.ClipIndex is null &&
                   double.IsFinite(current.PresentationTimeSeconds) && current.PresentationTimeSeconds >= 0 &&
                   current.PlaybackIntervalEndSeconds is null && current.PlaybackLoop is null;
        }

        return current.AnimationTimeline is null && current.ClipIndex == Clip.ClipIndex &&
               float.IsFinite(current.Position) && current.Position >= 0 &&
               current.Position <= Clip.IntervalEndSeconds!.Value &&
               ((current.PlaybackIntervalEndSeconds is null && current.PlaybackLoop is null) ||
                (current.PlaybackIntervalEndSeconds == Clip.IntervalEndSeconds && current.PlaybackLoop == Loop));
    }

    /// <summary>Separates recoverable sample failure from empty, preparing, disposed or terminal native state.</summary>
    /// <param name="current">Current exact source observation.</param>
    /// <returns>Whether source commands remain available.</returns>
    private static bool IsUsable(NativeSceneViewSnapshot current)
    {
        return current.State is NativeSceneViewState.Prepared or NativeSceneViewState.Presented;
    }

    /// <summary>Copies actual sampled position, admission and failure without introducing a clock.</summary>
    /// <param name="current">Current exact source observation.</param>
    /// <returns>Immutable transport metadata; stopped/ended labels derive only from actual position and play intent.</returns>
    private PlaybackSnapshot ConvertSnapshot(NativeSceneViewSnapshot current)
    {
        var position = ReadPosition(current);
        var seconds = Timeline is null ? current.Position : current.PresentationTimeSeconds;
        var state = PlaybackState.Paused;
        if (current.IsPlaying)
        {
            state = PlaybackState.Playing;
        }
        else if (seconds == 0)
        {
            state = PlaybackState.Stopped;
        }
        else if (_clip is not null && current.Position == _clip.IntervalEndSeconds)
        {
            state = PlaybackState.Ended;
        }

        // A timeline has no end, so a transport would offer a typed absolute position for it, and no host shows
        // that box. Only a clip, whose duration places the slider, declares seeking.
        var capabilities = PlaybackCapabilities.Pause | PlaybackCapabilities.Stop;
        if (_duration is not null)
        {
            capabilities |= PlaybackCapabilities.Seek;
        }

        if (current.CanPlay)
        {
            capabilities |= PlaybackCapabilities.Play;
        }

        return new PlaybackSnapshot(state, capabilities, position, _duration, ErrorMessage: current.Failure?.Message);
    }

    /// <summary>Converts the committed selected-domain time without allowing a large global value to overflow transport ticks.</summary>
    /// <param name="current">An observation that passed the exact source and finite-time checks.</param>
    /// <returns>The original bounded clip position or a timeline position saturated at TimeSpan.MaxValue.</returns>
    private TimeSpan ReadPosition(NativeSceneViewSnapshot current)
    {
        if (_clip is { } clip)
        {
            return clip.ToPosition(current.Position, Duration);
        }

        var ticks = Math.Round(current.PresentationTimeSeconds * TimeSpan.TicksPerSecond, MidpointRounding.ToEven);
        return ticks >= 9223372036854775808d ? TimeSpan.MaxValue : TimeSpan.FromTicks((long)ticks);
    }

    /// <summary>Refreshes only on the owning UI thread, invalidating an observed changed source or interval permanently.</summary>
    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var current = _view.Snapshot;
        PlaybackSnapshot next;
        if (_sourceCancellation.IsCancellationRequested || _invalidated || !MatchesDomain(current))
        {
            _invalidated = true;
            next = PlaybackSnapshot.Empty;
        }
        else if (!IsUsable(current))
        {
            next = new PlaybackSnapshot(PlaybackState.Failed, PlaybackCapabilities.None,
                ReadPosition(current), _duration, ErrorMessage: current.Failure?.Message);
        }
        else
        {
            next = ConvertSnapshot(current);
        }

        if (next == Volatile.Read(ref _snapshot))
        {
            return;
        }

        Volatile.Write(ref _snapshot, next);
        NotifyChanged();
    }

    /// <summary>Observes only notifications from the exact borrowed control.</summary>
    /// <param name="sender">Source view identity.</param>
    /// <param name="args">Queued current-state notification.</param>
    private void OnViewStateChanged(object? sender, EventArgs args)
    {
        if (ReferenceEquals(sender, _view))
        {
            Refresh();
        }
    }

    /// <summary>Contains independent observer failures after the immutable observation has been published.</summary>
    private void NotifyChanged()
    {
        if (Changed is not { } handlers)
        {
            return;
        }

        foreach (EventHandler handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, EventArgs.Empty);
            }
            catch (Exception)
            {
                /* A transport observer does not own the native view or source. */
            }
        }
    }

    /// <summary>Requires the borrowed view's owning UI thread for native reads and commands.</summary>
    private void VerifyAccess()
    {
        if (!_view.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Native scene playback commands require the view's owning UI thread.");
        }
    }
}
