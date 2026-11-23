using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.Media.Playback;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns prepared native playback while one existing stock preview borrows its current player.</summary>
/// <remarks>
///     Call public methods on the preview's dispatcher thread. The session does not own or dispose the preview.
///     A decoded session presented through <see cref="PresentDecodedAsync" /> is owned here and wrapped in a new bridge,
///     and therefore a new player, whenever the preview's whole-scale fit changes; observe <see cref="PlayerReplaced" />.
/// </remarks>
public sealed class NativeMediaSession : IAsyncDisposable
{
    private const long DefaultMaximumBufferedBytes = 128L * 1024 * 1024;
    private static readonly TimeSpan RepresentDebounce = TimeSpan.FromMilliseconds(150);
    private readonly OwnedPreparation<PreparedMediaInput> _preparation = new();
    private readonly NativeMediaPreview _preview;
    private readonly NativeMediaRetirements _retired = new();
    private Action? _cancelRestore;
    private NativeDecodedPresentation? _decoded;
    private bool _disposed;
    private PreparedMediaInput? _input;
    private Task? _inputCleanupRetry;
    private NativeMediaFallbackSelection? _nativeFallbackSelection;
    private Task _nativeRetirement = Task.CompletedTask;
    private bool _nativeTracksReady;
    private long _nativeWaveformRequest;
    private Task _preparationRetirement = Task.CompletedTask;
    private bool _presentationObserved;
    private NativeMediaRecoveryState? _recoveryState;
    private bool _replanOnArrange;
    private DispatcherQueueTimer? _representTimer;
    private bool _representing;
    private NativeDecodedSeekCoordinator? _seekCommands;
    private Task? _shutdown;
    private CancellationToken _sourceLifetime;
    private CancellationTokenRegistration _sourceRetirement;
    private NativeTimelinePreparation? _timeline;
    private NativeMediaTrackCatalog? _trackCatalog;
    private NativeMediaTrackCatalogSnapshot? _trackSnapshot;
    private NativeMediaTrackSupport? _trackSupport;
    private long _version;
    private NativeWaveformPreparation? _waveform;
    private long _waveformEpoch;
    private string? _waveformTrackId;

    /// <summary>Binds ownership to an existing native preview without creating another presentation surface.</summary>
    /// <param name="preview">The persistent stock preview borrowing this session's player.</param>
    public NativeMediaSession(NativeMediaPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        _preview = preview;
        _preview.TrackSelectionRequested += OnTrackSelectionRequested;
    }

    /// <summary>The borrowed current player, or null during preparation and after clearing.</summary>
    /// <remarks>
    ///     Re-read after <see cref="PlayerReplaced" />: a decoded presentation replaces its player without any call from
    ///     the consumer.
    /// </remarks>
    public MediaPlayer? Player { get; private set; }

    /// <summary>The whole factor at which the current decoded presentation enlarges stored frames, or 1 for any other source.</summary>
    public int PresentationScale => _decoded?.Scale ?? 1;

    /// <summary>Current decoded or native track occurrences, including unsupported alternatives and their reasons.</summary>
    /// <remarks>Read on the preview dispatcher. Native occurrence identities belong only to the current playback item.</remarks>
    public IReadOnlyList<DecodedMediaTrack> Tracks => _decoded?.Session.Description.Tracks ??
                                                      _input?.DecodedStream?.Description.Tracks ??
                                                      _trackSnapshot?.Tracks ?? Array.Empty<DecodedMediaTrack>();

    /// <summary>The actual selected track occurrences; both may be absent while a native item is opening.</summary>
    public DecodedMediaTrackSelection TrackSelection => _decoded?.Session.Selection ??
                                                        _input?.DecodedStream?.Selection ?? _trackSnapshot?.Selection ??
                                                        new DecodedMediaTrackSelection(null, null);

    /// <summary>Whether the current presentation has admitted track changes and no other bridge change is running.</summary>
    /// <remarks>
    ///     Read on the preview dispatcher. A native catalog can arrive before MediaOpened; its presence
    ///     alone does not admit selection. Decoded inputs retain their existing seek and ownership requirements.
    /// </remarks>
    public bool CanSelectTracks => !_disposed && !_representing && Player is not null &&
                                   (_trackCatalog is not null
                                       ? _nativeTracksReady
                                       : _decoded is not null && _input?.DecodedStream?.CanSeek == true);

    /// <summary>Whether the current waveform used a verified persistent envelope; null while no lookup has completed.</summary>
    public bool? WaveformCacheHit => _waveform?.CacheHit;

    /// <summary>The current independent waveform failure, kept separate from native playback availability.</summary>
    public Exception? WaveformFailure => _waveform?.Failure;

    /// <summary>Whether the current waveform job finished its source cleanup and optional cache write.</summary>
    public bool IsWaveformPreparationComplete => _waveform?.Completion.IsCompleted == true;

    /// <summary>Why optional waveform persistence was unavailable, separately from decoding and playback failures.</summary>
    public string? WaveformCacheUnavailableReason => _waveform?.CacheUnavailableReason;

    /// <summary>Rejects new work immediately, then drains decoded requests, detaches playback and releases all owners.</summary>
    /// <returns>The same shutdown operation for repeated calls.</returns>
    public ValueTask DisposeAsync()
    {
        VerifyAccess();
        if (_shutdown is not null)
        {
            return new ValueTask(_shutdown);
        }

        _disposed = true;
        _preview.TrackSelectionRequested -= OnTrackSelectionRequested;
        _version++;
        _sourceRetirement.Dispose();
        TrackRetirement();
        DisposeRepresentTimer();
        _shutdown = ShutdownAsync();
        return new ValueTask(_shutdown);
    }

    /// <summary>Retries only explicitly retained input prerequisites after the original shutdown has settled.</summary>
    /// <returns>A shared active attempt that succeeds only after every current shutdown prerequisite is safely retired.</returns>
    /// <remarks>
    ///     Call on the preview dispatcher after <see cref="DisposeAsync" /> has started. The original shutdown task
    ///     and its failure stay unchanged. This does not replay adopted playback, stop, detachment, native closure,
    ///     request draining, or failed adopted decoded/analysis teardown. Such failures remain blocking. Unadopted prepared
    ///     inputs retry through their preparation owner; adopted native-file prerequisites retry only after their
    ///     native source closed. Cleanup callbacks must not await their own retry pass.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Shutdown has not started or the caller is on another dispatcher.</exception>
    public Task RetryInputCleanupAsync()
    {
        VerifyAccess();
        if (_shutdown is not { } shutdown)
        {
            throw new InvalidOperationException("Native media shutdown has not started.");
        }

        if (_inputCleanupRetry is { IsCompleted: false })
        {
            return _inputCleanupRetry;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _inputCleanupRetry = completion.Task;
        _ = RetryInputCleanupCoreAsync(shutdown, completion);
        return completion.Task;
    }

    /// <summary>Observes original teardown once before retrying only registered input cleanup and retained preparation debt.</summary>
    /// <param name="shutdown">The exact original teardown task; observing it does not restart native work.</param>
    /// <param name="completion">The explicit retry attempt published before resource callbacks can reenter.</param>
    private async Task RetryInputCleanupCoreAsync(Task shutdown, TaskCompletionSource completion)
    {
        try
        {
            await shutdown.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext |
                                          ConfigureAwaitOptions.SuppressThrowing);
            await Task.WhenAll(_preparation.DisposeAsync().AsTask(), _retired.RetryInputCleanupAsync());
            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Selects supported occurrences through the existing native player or owning decoded session.</summary>
    /// <param name="selection">Current same-kind identities, keeping at least one audio or video track selected.</param>
    /// <returns>Completion after native selection or decoded bridge replacement. Source replacement cancels obsolete work.</returns>
    /// <exception cref="ArgumentException">
    ///     A requested identity is stale, unsupported, of the wrong kind, or both kinds are
    ///     absent.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Another bridge change is running, no player is active, or native opening is
    ///     incomplete.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The backend cannot disable selected video or preserve position across a
    ///     different selection.
    /// </exception>
    public async Task SelectTracksAsync(DecodedMediaTrackSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_representing || Player is null)
        {
            throw new InvalidOperationException("No idle playback presentation is available.");
        }

        if (_trackCatalog is not null && !_nativeTracksReady)
        {
            throw new InvalidOperationException("The native media source has not finished opening.");
        }

        ValidateTrackSelection(selection);
        if (selection == TrackSelection)
        {
            return;
        }

        if (_trackCatalog is not null && TrackSelection.VideoTrackId is not null && selection.VideoTrackId is null)
        {
            throw new NotSupportedException(
                "Disabling a selected native video track is not supported by this playback path.");
        }

        if (_decoded is { } decoded)
        {
            if (_input?.DecodedStream?.CanSeek != true)
            {
                throw new NotSupportedException(
                    "Changing decoded tracks requires native seeking and an established presentation duration.");
            }

            await RebuildDecodedAsync(decoded, selection, null);
            return;
        }

        if (_trackCatalog is not { } catalog)
        {
            throw new NotSupportedException("This borrowed decoded input cannot change tracks.");
        }

        var version = _version;
        var audio = TrackSelection.AudioTrackId;
        _representing = true;
        PublishTracks();
        try
        {
            if (audio != selection.AudioTrackId)
            {
                await StopWaveformAsync();
            }

            if (_disposed || version != _version || !ReferenceEquals(catalog, _trackCatalog))
            {
                return;
            }

            ApplyTrackSnapshot(catalog.ApplySelection(selection));
        }
        finally
        {
            _representing = false;
            if (!_disposed)
            {
                PublishTracks();
            }
        }
    }

    /// <summary>Rejects stale or unsupported choices before retiring a usable player.</summary>
    private void ValidateTrackSelection(DecodedMediaTrackSelection selection)
    {
        if (selection.VideoTrackId is null && selection.AudioTrackId is null)
        {
            throw new ArgumentException("At least one supported media track must remain selected.", nameof(selection));
        }

        foreach (var (id, kind) in new[]
                 {
                     (selection.VideoTrackId, DecodedMediaKind.Video), (selection.AudioTrackId, DecodedMediaKind.Audio)
                 })
        {
            if (id is not null && !Tracks.Any(track => track.Id == id && track.Kind == kind && track.IsSupported))
            {
                throw new ArgumentException("The selected track is stale, unsupported, or has the wrong media kind.",
                    nameof(selection));
            }
        }
    }

    /// <summary>Executes a shared control request without letting an asynchronous error escape the UI event.</summary>
    private async void OnTrackSelectionRequested(object? sender, DecodedMediaTrackSelection selection)
    {
        try
        {
            await SelectTracksAsync(selection);
        }
        catch (Exception error)
        {
            if (!_disposed)
            {
                ReportFailure(error);
            }
        }
    }

    /// <summary>Updates existing controls from actual track identities without replacing the playback session.</summary>
    private void PublishTracks()
    {
        var selection = TrackSelection;
        _preview.SetTracks(Tracks, selection, CanSelectTracks, _representing,
            _trackCatalog is null);
        if (selection.VideoTrackId is not null || selection.AudioTrackId is not null)
        {
            _preview.IsAudioOnly = selection.VideoTrackId is null;
        }
    }

    /// <summary>Rejects stale native item observations and retains monotonically newer actual selections.</summary>
    private void ApplyTrackSnapshot(NativeMediaTrackCatalogSnapshot snapshot)
    {
        if (_disposed || _trackCatalog?.Snapshot.ItemIdentity != snapshot.ItemIdentity ||
            (_trackSnapshot is { } previous && previous.Revision >= snapshot.Revision))
        {
            return;
        }

        var audioChanged = _trackSnapshot is { Selection.AudioTrackId: not null } prior &&
                           prior.Selection.AudioTrackId != snapshot.Selection.AudioTrackId;
        _trackSnapshot = snapshot;
        RememberNativeSelection(snapshot);
        if (_input?.HasNativeWaveformSource == true)
        {
            _ = RefreshNativeWaveformAsync();
        }
        else if (audioChanged && _waveform is not null)
        {
            _ = StopWaveformAsync();
        }

        PublishTracks();
    }

    /// <summary>Retains the last complete selection if a native failure later clears the failed item's track lists.</summary>
    /// <param name="snapshot">An observation from the current playback item; source retirement clears the retained choice.</param>
    private void RememberNativeSelection(NativeMediaTrackCatalogSnapshot snapshot)
    {
        if (snapshot.Error is null &&
            (snapshot.Selection.AudioTrackId is not null || snapshot.Selection.VideoTrackId is not null))
        {
            _nativeFallbackSelection = new NativeMediaFallbackSelection(snapshot.Tracks, snapshot.Selection);
        }
    }

    /// <summary>Retires optional audio scanning before changing its track, retaining failures for source shutdown.</summary>
    private async Task StopWaveformAsync()
    {
        _waveformEpoch++;
        var waveform = _waveform;
        _preview.AudioWaveform.SetSession(Player?.PlaybackSession);
        if (waveform is null)
        {
            return;
        }

        var retirement = waveform.DisposeAsync().AsTask();
        _retired.Add(retirement, waveform);
        try
        {
            await retirement;
            if (ReferenceEquals(_waveform, waveform))
            {
                _waveform = null;
            }
        }
        catch (Exception failure)
        {
            if (!_disposed)
            {
                ReportFailure(failure);
            }
        }
        finally
        {
            _retired.RemoveSuccessful(retirement);
        }
    }

    /// <summary>Reopens only the actual selected native audio cursor and rejects superseded asynchronous retirement.</summary>
    private async Task RefreshNativeWaveformAsync()
    {
        if (_disposed || _input is not { HasNativeWaveformSource: true } input || Player is null)
        {
            return;
        }

        var audioId = _trackSnapshot?.Selection.AudioTrackId;
        if (_waveformTrackId == audioId && (audioId is null || _waveform is not null))
        {
            return;
        }

        var request = ++_nativeWaveformRequest;
        var version = _version;
        await StopWaveformAsync();
        if (_disposed || version != _version || request != _nativeWaveformRequest ||
            !ReferenceEquals(input, _input) || _trackSnapshot?.Selection.AudioTrackId != audioId ||
            _waveform is not null)
        {
            return;
        }

        try
        {
            var selected = _trackSnapshot?.Tracks.SingleOrDefault(track => track.Id == audioId);
            input.SelectNativeWaveform(selected, _trackSnapshot!.Tracks);
            _waveformTrackId = audioId;
            StartWaveform(version, _sourceLifetime);
        }
        catch (Exception failure)
        {
            _preview.AudioWaveform.SetFailure(failure.Message);
        }
    }

    /// <summary>Reports native failure on the owning dispatcher only while the originating player is current.</summary>
    public event EventHandler<string>? Failed;

    /// <summary>Reports unrecovered native or fallback failures with their structured error and retained cleanup diagnostics.</summary>
    /// <remarks>The existing Failed text event follows this event. Successful codec fallback is not a terminal failure.</remarks>
    public event EventHandler<Exception>? FailureReported;

    /// <summary>
    ///     Raised on the dispatcher after a new player has been adopted, including a decoded session re-presented at
    ///     another scale.
    /// </summary>
    /// <remarks>
    ///     Raised for every adoption, so a plain <see cref="ReplaceAsync" /> caller sees it once per replacement. A
    ///     re-presentation raises it before restoring the captured position and Play intent on the new player.
    ///     Subscriber failures are reported without retiring the adopted player; remaining current subscribers still run.
    /// </remarks>
    public event EventHandler? PlayerReplaced;

    /// <summary>Requests playback, retaining that intent across a pending custom-codec seek.</summary>
    /// <remarks>Programmatic callers use this method instead of the borrowed player's Play when seek coordination is required.</remarks>
    public void Play()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_preview.IsPresentationActive)
        {
            return;
        }

        if (_seekCommands is { } commands)
        {
            commands.Play();
        }
        else
        {
            _recoveryState?.SetPlayIntent(true);
            Player?.Play();
        }
    }

    /// <summary>Pauses native playback and cancels any Play retained for an unfinished custom-codec seek.</summary>
    public void Pause()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_seekCommands is { } commands)
        {
            commands.Pause();
        }
        else
        {
            _recoveryState?.SetPlayIntent(false);
            Player?.Pause();
        }
    }

    /// <summary>Seeks the current native source and optionally resumes once its aligned custom-codec target is ready.</summary>
    /// <param name="position">
    ///     Nonnegative elapsed native position, relative to the source timeline origin.
    ///     Custom decoded sources require an established native duration and clamp the target to that range.
    ///     An unknown duration remains unknown and does not advertise native seeking.
    /// </param>
    /// <param name="resumePlayback">Retains explicit Play intent for this target; false preserves ordinary native seek state.</param>
    /// <exception cref="NotSupportedException">The current native source does not support seeking.</exception>
    public void Seek(TimeSpan position, bool resumePlayback = false)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfLessThan(position, TimeSpan.Zero);
        if (Player is not { } player)
        {
            return;
        }

        if (_seekCommands is { } commands)
        {
            commands.Seek(position, resumePlayback);
        }
        else
        {
            if (!player.PlaybackSession.CanSeek)
            {
                throw new NotSupportedException("The native media source does not support seeking.");
            }

            player.PlaybackSession.Position = position;
            if (resumePlayback && _preview.IsPresentationActive)
            {
                Play();
            }
        }
    }

    /// <summary>Clears the old source, prepares a replacement, and disposes any canceled or superseded result.</summary>
    /// <param name="prepare">Returns an independently owned input. Failed factories must release their partial resources.</param>
    /// <param name="autoPlay">Starts only if the same presentation has remained active throughout preparation.</param>
    /// <param name="cancellationToken">The exact selected-source lifetime.</param>
    /// <returns>Completes after adoption or after canceled/stale result disposal; cancellation alone is not an error.</returns>
    /// <remarks>
    ///     A same-selection preparation may finish paused after departure. Returning never restores autoplay.
    ///     Any decoded session presented through <see cref="PresentDecodedAsync" /> is disposed by this replacement.
    /// </remarks>
    public async Task ReplaceAsync(Func<CancellationToken, Task<PreparedMediaInput>> prepare, bool autoPlay = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        await ReplaceCoreAsync(prepare, autoPlay, false, cancellationToken);
    }

    /// <summary>
    ///     Presents an owned decoded session, enlarging its frames to the preview's whole-pixel fit and re-presenting
    ///     after a resize.
    /// </summary>
    /// <param name="prepare">
    ///     Returns the exclusively owned session, aligned at its TimelineOrigin with no samples consumed.
    ///     Ownership transfers to this owner as soon as the factory returns; a failed factory keeps its own resources.
    /// </param>
    /// <param name="options">Buffering, enlargement and looping policy for this presentation.</param>
    /// <param name="autoPlay">Starts only if the same presentation has remained active throughout preparation.</param>
    /// <param name="cancellationToken">The exact selected-source lifetime; cancellation retires the session.</param>
    /// <returns>Completes after adoption or after canceled/stale result disposal; cancellation alone is not an error.</returns>
    /// <remarks>
    ///     The session is disposed on Clear, Replace, Dispose, cancellation and any failure after the factory returns, never
    ///     on a re-presentation. A re-presentation, debounced 150 ms after the pane size, display scale or Filtering toggle
    ///     changes the whole scale, seeks the same session back to its origin, wraps it in a new bridge and player, raises
    ///     <see cref="PlayerReplaced" />, then restores the captured position and Play intent once the new source has opened.
    ///     A session whose <see cref="DecodedMediaDescription.SeekKind" /> is None cannot be realigned and keeps its first
    ///     bridge for good. Looping follows <see cref="VideoPresentationOptions.Loop" /> on every player this presentation
    ///     creates. The host sets <see cref="NativeMediaPreview.ShowFilteringToggle" /> so the preview offers the Filtering
    ///     toggle; nothing else in the preview knows that decoded video is being presented.
    /// </remarks>
    public async Task PresentDecodedAsync(Func<CancellationToken, Task<IDecodedMediaSession>> prepare,
        VideoPresentationOptions options, bool autoPlay = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(options);
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        options.Validate();
        NativeDecodedPresentation? presentation = null;
        try
        {
            await ReplaceCoreAsync(async token =>
            {
                var session = await prepare(token)
                              ?? throw new InvalidOperationException("Decoded preparation returned a null session.");
                // Ownership transfers here: every exit below either presents the session or disposes it.
                if (token.IsCancellationRequested || _disposed)
                {
                    await ReleaseUnadoptedSessionAsync(session);
                    throw new OperationCanceledException(token);
                }

                try
                {
                    presentation = new NativeDecodedPresentation(session, options, SelectedVideoFormat(session),
                        cancellationToken);
                }
                catch (Exception failure)
                {
                    try
                    {
                        await ReleaseUnadoptedSessionAsync(session);
                    }
                    catch (Exception retirement)
                    {
                        throw new AggregateException(failure, retirement);
                    }

                    throw;
                }

                _decoded = presentation;
                try
                {
                    var plan = presentation.Plan = PlanInitial(presentation);
                    var (samples, bytes) = BridgeBudget(session, plan, options.MaximumBufferedSamples);
                    return await CreateDecodedInputAsync(presentation, samples, bytes, plan?.Scale ?? 1);
                }
                catch (Exception failure)
                {
                    try
                    {
                        await RetireFailedPresentationAsync(presentation);
                    }
                    catch (Exception retirement)
                    {
                        throw new AggregateException(failure, retirement);
                    }

                    throw;
                }
            }, autoPlay, false, cancellationToken);
        }
        catch (Exception failure)
        {
            Exception? retirement = null;
            try
            {
                await RetireFailedPresentationAsync(presentation);
            }
            catch (Exception error)
            {
                retirement = error;
            }

            if (retirement is null)
            {
                throw;
            }

            throw new AggregateException(failure, retirement);
        }

        EvaluatePresentation();
    }

    /// <summary>Cancels pending preparation and detaches playback before releasing its input and source owners.</summary>
    /// <returns>The current resource-release operation.</returns>
    public ValueTask ClearAsync()
    {
        VerifyAccess();
        _version++;
        _sourceRetirement.Dispose();
        try
        {
            _preparation.Cancel();
        }
        finally
        {
            TrackRetirement();
        }

        return new ValueTask(DrainRetirementsAsync());
    }

    /// <summary>Retires the current source, prepares the next input and adopts it while its request is still current.</summary>
    /// <param name="prepare">Returns an independently owned input on the preview's dispatcher context.</param>
    /// <param name="autoPlay">Starts only if the same presentation has remained active throughout preparation.</param>
    /// <param name="retainDecoded">
    ///     True keeps the owned decoded presentation alive for the next bridge; false disposes it
    ///     after the current bridge has drained.
    /// </param>
    /// <param name="cancellationToken">The selected-source lifetime this input belongs to.</param>
    /// <returns>True when the input was adopted and is still current, after <see cref="PlayerReplaced" /> was raised.</returns>
    private async Task<bool> ReplaceCoreAsync(Func<CancellationToken, Task<PreparedMediaInput>> prepare, bool autoPlay,
        bool retainDecoded, CancellationToken cancellationToken)
    {
        var version = ++_version;
        _sourceLifetime = cancellationToken;
        _sourceRetirement.Dispose();
        _sourceRetirement = cancellationToken.Register(() => _preview.DispatcherQueue.TryEnqueue(() =>
            _ = ClearCancelledSourceAsync(version)));
        var presentationVersion = _preview.PresentationVersion;
        var wasActive = _preview.IsPresentationActive;
        Exception? failure = null;
        Task retirement;
        try
        {
            _preparation.Cancel();
        }
        catch (Exception ex)
        {
            failure = ex;
        }
        finally
        {
            retirement = RetireCurrentAsync(retainDecoded);
        }

        try
        {
            await retirement;
        }
        catch (Exception ex)
        {
            failure = Combine(failure, ex);
        }
        finally
        {
            _retired.RemoveSuccessful(retirement);
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        if (_disposed || version != _version || cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        Exception? activationFailure = null;
        Task? activationRetirement = null;
        var adopted = await _preparation.RunAsync(async token =>
        {
            try
            {
                return await prepare(token);
            }
            catch (Exception failure)
            {
                // Keep unsafe partial owners before OwnedPreparation suppresses an obsolete factory error.
                RetainPreparationFailure(failure);
                throw;
            }
        }, input =>
        {
            // A failed activation transfers its input to asynchronous retirement before this callback returns.
            // Preparation must not dispose a source while native sample deferrals are still draining.
            activationFailure = Activate(input, autoPlay && wasActive && _preview.IsPresentationActive &&
                                                presentationVersion == _preview.PresentationVersion,
                out activationRetirement);
        }, cancellationToken);
        if (activationFailure is not null)
        {
            try
            {
                if (activationRetirement is not null)
                {
                    await activationRetirement;
                }
            }
            catch (Exception retirementFailure)
            {
                throw new AggregateException(activationFailure, retirementFailure);
            }
            finally
            {
                if (activationRetirement is not null)
                {
                    _retired.RemoveSuccessful(activationRetirement);
                }
            }

            ExceptionDispatchInfo.Capture(activationFailure).Throw();
        }

        if (!adopted || _disposed || version != _version || cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        PublishTracks();
        StartTimeline(version, cancellationToken);
        if (_input?.HasNativeWaveformSource == true)
        {
            await RefreshNativeWaveformAsync();
        }
        else
        {
            StartWaveform(version, cancellationToken);
        }

        NativePlayerReplacementNotification.Publish(PlayerReplaced, this,
            () => !_disposed && version == _version && !cancellationToken.IsCancellationRequested,
            error => Failed?.Invoke(this, error.Message));
        return !_disposed && version == _version && !cancellationToken.IsCancellationRequested;
    }

    /// <summary>Registers input ownership before a new bridge can be adopted or retired as a stale preparation.</summary>
    /// <param name="presentation">The retained decoded parent.</param>
    /// <param name="samples">The bridge's bounded sample count.</param>
    /// <param name="bytes">Its combined decoded/native byte budget.</param>
    /// <param name="scale">The positive whole video enlargement.</param>
    /// <returns>A prepared input whose actual disposal is observed by its decoded parent.</returns>
    private static async Task<PreparedMediaInput> CreateDecodedInputAsync(NativeDecodedPresentation presentation,
        int samples, long bytes, int scale)
    {
        var input = PreparedMediaInput.FromDecoded(presentation.Session, samples, bytes, scale, false);
        try
        {
            presentation.TrackRetirement(() => input.Retirement);
            return input;
        }
        catch (Exception failure)
        {
            try
            {
                await input.DisposeAsync();
            }
            catch (Exception retirement)
            {
                throw new AggregateException(failure, retirement);
            }

            throw;
        }
    }

    /// <summary>Retains an unadopted decoder when its own cleanup fails, including cancellation and invalid metadata.</summary>
    /// <param name="session">The session transferred by the consumer factory before a presentation could be established.</param>
    /// <returns>Completion after safe release, or the retained disposal failure.</returns>
    private async Task ReleaseUnadoptedSessionAsync(IDecodedMediaSession session)
    {
        try
        {
            await session.DisposeAsync();
        }
        catch (Exception failure)
        {
            _retired.AddFailed(failure, session);
            throw;
        }
    }

    /// <summary>Creates a native player or transfers failed activation ownership into asynchronous retirement.</summary>
    /// <param name="input">The prepared input transferred on success or to retained cleanup after failure.</param>
    /// <param name="autoPlay">Whether the unchanged active presentation requested playback.</param>
    /// <param name="retirement">Pending cleanup on failure, preserving native deferrals before releasing input.</param>
    /// <returns>The original activation error, or null when the player is ready for opening.</returns>
    private Exception? Activate(PreparedMediaInput input, bool autoPlay, out Task? retirement)
    {
        retirement = null;
        var player = new MediaPlayer();
        var presentation = input.DecodedStream is not null ? _decoded : null;
        try
        {
            player.AutoPlay = false;
            // Reduce native startup buffering for bounded application-decoded sources.
            player.RealTimePlayback = input.DecodedStream is not null;
            player.Volume = _preview.Volume;
            player.IsLoopingEnabled = presentation?.Options.Loop ?? false;
            Player = player;
            if (input.DecodedStream is null)
            {
                _recoveryState = new NativeMediaRecoveryState(player, _preview);
            }

            player.MediaFailed += OnMediaFailed;
            player.MediaOpened += OnMediaOpened;
            if (input.DecodedStream is { } decoded)
            {
                _seekCommands = new NativeDecodedSeekCoordinator(decoded, player, _preview,
                    error => ReportSeekFailure(player, error));
                decoded.AttachPresentation(player.PlaybackSession);
            }

            if (input.DecodedStream is null)
            {
                var item = new MediaPlaybackItem(input.Source);
                _trackSupport = new NativeMediaTrackSupport(item, error => QueueMediaFailure(player, error));
                _trackCatalog = new NativeMediaTrackCatalog(item, snapshot => _preview.DispatcherQueue.TryEnqueue(() =>
                {
                    if (ReferenceEquals(player, Player))
                    {
                        ApplyTrackSnapshot(snapshot);
                    }
                }));
                _trackSnapshot = _trackCatalog.Snapshot;
                RememberNativeSelection(_trackSnapshot);
                player.Source = item;
            }
            else
            {
                player.Source = input.Source;
            }

            _preview.SetPlayer(player, _seekCommands is { } commands
                ? () =>
                {
                    if (!ReferenceEquals(player, Player) || !ReferenceEquals(commands, _seekCommands))
                    {
                        // The retired player can remain attached while its native requests drain.
                        // Pause that clock without asking its retired coordinator or decoder to seek.
                        player.Pause();
                        return;
                    }

                    commands.Pause();
                    if (player.PlaybackSession.CanSeek)
                    {
                        commands.Seek(TimeSpan.Zero, false);
                    }
                }
                : null);
            _preview.ApplyVideoPresentation(presentation?.Plan);
            if (presentation is { Format: not null })
            {
                ObservePresentation();
            }

            if (autoPlay)
            {
                Play();
            }

            // Transfer last: all native activation steps succeeded, and the parent observes this input's retirement.
            if (presentation is null && input.TakeDecodedPresentation(_sourceLifetime) is { } transferred)
            {
                _decoded = transferred;
            }

            _input = input;
            return null;
        }
        catch (Exception activationFailure)
        {
            // Source assignment can already have requested decoded samples. Retire through the same
            // drain-before-detach path as source replacement, even when view activation did not finish.
            Player = player;
            _input = input;
            var partialCleanupFailure = activationFailure.Data["NativeMediaTrackCatalog.CleanupFailure"] as Exception;
            if (WindowsFirstMediaInput.HasPendingRetirement(activationFailure))
            {
                partialCleanupFailure = Combine(partialCleanupFailure,
                    activationFailure.Data[WindowsFirstMediaInput.CleanupFailureDataKey] as Exception ??
                    activationFailure);
            }

            retirement = RetireCurrentAsync(false, partialCleanupFailure);
            // A failed observer constructor never assigned its field. Its exception retains that partial owner.
            if (partialCleanupFailure is not null)
            {
                _retired.Add(retirement, activationFailure);
            }

            return activationFailure;
        }
    }

    /// <summary>Starts optional scanning only after input ownership transfers and native playback can proceed independently.</summary>
    private void StartWaveform(long version, CancellationToken sourceLifetime)
    {
        if (_waveform is not null || Player is not { } player ||
            _input?.OpenWaveformSource is not { } openWaveform)
        {
            return;
        }

        var epoch = ++_waveformEpoch;
        _preview.AudioWaveform.SetAvailable(true);
        try
        {
            var waveform = new NativeWaveformPreparation(openWaveform,
                (envelope, token) => PublishWaveformAsync(player, version, epoch, envelope, token), sourceLifetime,
                _input.WaveformCache, _input.WaveformSourceCache);
            _waveform = waveform;
            _ = ObserveWaveformAsync(waveform, player, version, epoch);
        }
        catch (Exception error)
        {
            _preview.AudioWaveform.SetFailure(error.Message);
        }
    }

    /// <summary>Starts missing-duration analysis after native activation, with its own bounded decoder and input lease.</summary>
    private void StartTimeline(long version, CancellationToken sourceLifetime)
    {
        if (Player is not { } player ||
            _input is not { DecodedStream: { } bridge, OpenTimelineSource: { } open } input ||
            bridge.PresentationDuration is not null || input.Timeline is not null)
        {
            return;
        }

        var preparation = new NativeTimelinePreparation(open, bridge.Description,
            (timeline, token) => PublishCurrentAsync(player, version, () =>
            {
                if (!ReferenceEquals(_input, input))
                {
                    return;
                }

                input.ApplyTimeline(timeline);
                PublishTracks();
                EvaluatePresentation();
            }, token), sourceLifetime);
        _timeline = preparation;
        _ = ObserveTimelineAsync(preparation, player, version);
    }

    /// <summary>Reports optional scan failure independently of playback while retaining any unsafe preparation cleanup.</summary>
    private async Task ObserveTimelineAsync(NativeTimelinePreparation preparation, MediaPlayer player, long version)
    {
        await preparation.Completion;
        if (preparation.Failure is not { } failure)
        {
            return;
        }

        if (!_disposed && version == _version && ReferenceEquals(player, Player))
        {
            RetainPreparationFailure(failure);
            Failed?.Invoke(this, failure.Message);
        }
    }

    /// <summary>The selected video track's geometry, or null for a session that presents audio alone.</summary>
    private static DecodedVideoFormat? SelectedVideoFormat(IDecodedMediaSession session)
    {
        if (session.Selection.VideoTrackId is not { } id)
        {
            return null;
        }

        return session.Description.Tracks
            .SingleOrDefault(track => track.Id == id && track.Kind == DecodedMediaKind.Video)?.Video;
    }

    /// <summary>The selected audio track's format, or null for a session that presents video alone.</summary>
    private static DecodedAudioFormat? SelectedAudioFormat(IDecodedMediaSession session)
    {
        if (session.Selection.AudioTrackId is not { } id)
        {
            return null;
        }

        return session.Description.Tracks
            .SingleOrDefault(track => track.Id == id && track.Kind == DecodedMediaKind.Audio)?.Audio;
    }

    /// <summary>The bridge budget that keeps the video track at its planned samples and bytes beside any selected audio.</summary>
    /// <param name="session">The session the bridge will present.</param>
    /// <param name="plan">The video plan, or null for audio alone.</param>
    /// <param name="videoSamples">The consumer's sample count, which the plan's budget was computed for.</param>
    /// <returns>The sample count and byte budget to hand <see cref="PreparedMediaInput.FromDecoded" />.</returns>
    /// <remarks>
    ///     The bridge carves a selected audio track's reservations out of one combined budget, so the planned
    ///     zero-slack budget alone would leave the video track short of its samples and, for a tiny frame, unable to hold one.
    /// </remarks>
    private static (int Samples, long Bytes) BridgeBudget(IDecodedMediaSession session, VideoPresentationPlan? plan,
        int videoSamples)
    {
        var bytes = plan?.MaximumBufferedBytes ?? DefaultMaximumBufferedBytes;
        if (plan is null || SelectedAudioFormat(session) is not { } audio)
        {
            return (videoSamples, bytes);
        }

        var (audioSamples, audioBytes) = DecodedMediaStreamSource.AudioAllowance(audio, videoSamples);
        return (checked(videoSamples + audioSamples), checked(bytes + audioBytes));
    }

    /// <summary>Plans the first bridge, staying at the stored scale until the stock transport has been measured.</summary>
    /// <remarks>
    ///     Before the transport has a height the video row is overestimated; a guessed whole scale would only be
    ///     re-presented, so the first bridge is planned as if filtering were on and <see cref="EvaluatePresentation" />
    ///     re-presents once, without the debounce, when the arranged template reports the real row.
    /// </remarks>
    private VideoPresentationPlan? PlanInitial(NativeDecodedPresentation presentation)
    {
        _replanOnArrange = false;
        if (presentation.Format is not { } format)
        {
            return null;
        }

        if (_preview.IsTransportMeasured)
        {
            return _preview.PlanVideoPresentation(format, presentation.Options);
        }

        _replanOnArrange = true;
        // Planned as if filtering were on: scale 1, no presenter box, the zero-slack budget for one stored copy.
        return VideoPresentationPlanner.Plan(format, 0, 0, 1, true, presentation.Options);
    }

    /// <summary>Subscribes once to the preview's coalesced fit notifications for the current decoded presentation.</summary>
    private void ObservePresentation()
    {
        if (_presentationObserved)
        {
            return;
        }

        _presentationObserved = true;
        _preview.VideoPresentationChanged += OnVideoPresentationChanged;
    }

    /// <summary>Stops the pending re-presentation and unsubscribes from fit notifications.</summary>
    private void StopObservingPresentation()
    {
        _replanOnArrange = false;
        _representTimer?.Stop();
        if (!_presentationObserved)
        {
            return;
        }

        _presentationObserved = false;
        _preview.VideoPresentationChanged -= OnVideoPresentationChanged;
    }

    /// <summary>Re-plans on the preview's coalesced notification.</summary>
    private void OnVideoPresentationChanged(object? sender, EventArgs args)
    {
        EvaluatePresentation();
    }

    /// <summary>Re-plans against the preview's latest size and scale, re-presenting only when the whole scale changes.</summary>
    /// <remarks>
    ///     An unchanged scale keeps the bridge: only the presenter box follows the plan, so a resize that merely
    ///     re-centers the video, or a display-scale move at the same factor, never touches the player. A departed pane is
    ///     left alone; its reactivation raises the notification that re-plans it. A session that cannot seek keeps its
    ///     first bridge, because a re-presentation must realign it to the origin and that seek would be refused.
    /// </remarks>
    private void EvaluatePresentation()
    {
        if (_disposed || _representing || Player is null || _decoded is not { Format: { } format } decoded)
        {
            return;
        }

        if (decoded.FixedBridgeBudget is not null)
        {
            return;
        }

        if (!_preview.IsTransportMeasured || !_preview.IsPresentationActive)
        {
            return;
        }

        if (_input?.DecodedStream?.CanSeek != true)
        {
            return;
        }

        var plan = _preview.PlanVideoPresentation(format, decoded.Options);
        if (plan.Scale == decoded.Scale)
        {
            if (plan != decoded.Plan)
            {
                decoded.Plan = plan;
                _preview.ApplyVideoPresentation(plan);
            }

            _replanOnArrange = false;
            return;
        }

        if (_replanOnArrange)
        {
            // The first measured layout is not a resize burst: present at the fit now.
            _replanOnArrange = false;
            _representTimer?.Stop();
            _ = RepresentAsync();
            return;
        }

        var timer = _representTimer ??= CreateRepresentTimer();
        timer.Stop();
        timer.Start();
    }

    /// <summary>Creates the single-shot debounce that turns a burst of resizes into one re-presentation.</summary>
    private DispatcherQueueTimer CreateRepresentTimer()
    {
        var timer = _preview.DispatcherQueue.CreateTimer();
        timer.Interval = RepresentDebounce;
        timer.IsRepeating = false;
        timer.Tick += OnRepresentDue;
        return timer;
    }

    /// <summary>Re-presents once the debounce elapses, ignoring a timer this session no longer owns.</summary>
    private void OnRepresentDue(DispatcherQueueTimer sender, object args)
    {
        if (_disposed || !ReferenceEquals(sender, _representTimer))
        {
            return;
        }

        _ = RepresentAsync();
    }

    /// <summary>Stops and detaches the debounce timer for good.</summary>
    private void DisposeRepresentTimer()
    {
        if (_representTimer is not { } timer)
        {
            return;
        }

        _representTimer = null;
        timer.Stop();
        timer.Tick -= OnRepresentDue;
    }

    /// <summary>Wraps the retained session in a new bridge at the latest whole-scale fit, restoring position and Play intent.</summary>
    /// <remarks>
    ///     The old bridge drains before the origin seek: ReplaceCoreAsync awaits its retirement before the factory runs,
    ///     so the new bridge's first zero Starting, which skips the seek, finds the session exactly at its origin.
    /// </remarks>
    private async Task RepresentAsync()
    {
        if (_disposed || _representing || Player is null || _decoded is not { Format: { } format } decoded)
        {
            return;
        }

        if (decoded.FixedBridgeBudget is not null)
        {
            return;
        }

        if (!_preview.IsTransportMeasured || !_preview.IsPresentationActive)
        {
            return;
        }

        if (_input?.DecodedStream?.CanSeek != true)
        {
            return;
        }

        var plan = _preview.PlanVideoPresentation(format, decoded.Options);
        if (plan.Scale == decoded.Scale)
        {
            EvaluatePresentation();
            return;
        }

        try
        {
            await RebuildDecodedAsync(decoded, decoded.Session.Selection, plan);
        }
        catch (Exception error)
        {
            if (!_disposed)
            {
                ReportFailure(error);
            }
        }
    }

    /// <summary>Drains a bridge, changes its coordinated decoder selection, and restores the native elapsed position.</summary>
    /// <param name="decoded">The retained decoder owner, never released while a bridge still reads it.</param>
    /// <param name="selection">The validated supported pair to present.</param>
    /// <param name="plan">The requested resize plan, or null to plan the newly selected geometry.</param>
    /// <remarks>
    ///     A failed selection is rolled back through the same replacement path when the source remains current.
    ///     Navigation can leave the replacement paused; it cannot restore playback after pane departure.
    /// </remarks>
    private async Task RebuildDecodedAsync(NativeDecodedPresentation decoded, DecodedMediaTrackSelection selection,
        VideoPresentationPlan? plan)
    {
        if (Player is not { } player)
        {
            return;
        }

        var previousInput = _input;
        var previousSelection = decoded.Session.Selection;
        var presentationVersion = _preview.PresentationVersion;
        TimeSpan position;
        bool resume;
        try
        {
            position = player.PlaybackSession.Position;
            resume = _seekCommands?.IsPlayIntended == true;
        }
        catch (Exception error) when (error is COMException or ObjectDisposedException or InvalidOperationException)
        {
            position = TimeSpan.Zero;
            resume = false;
        }

        if (position < TimeSpan.Zero)
        {
            position = TimeSpan.Zero;
        }

        if (previousInput?.DecodedStream?.PresentationDuration is { } duration && position > duration)
        {
            position = duration;
        }

        _representing = true;
        PublishTracks();
        try
        {
            var adopted = await ReplaceDecodedTracksAsync(decoded, selection, plan, previousInput);
            if (!adopted || _disposed || !ReferenceEquals(_decoded, decoded) || Player is not { } replacement)
            {
                return;
            }

            RestoreWhenOpened(replacement, position, resume, presentationVersion);
        }
        catch (OperationCanceledException) when (_disposed || decoded.SourceLifetime.IsCancellationRequested ||
                                                 !ReferenceEquals(_decoded, decoded))
        {
        }
        catch (Exception failure)
        {
            if (_disposed || decoded.SourceLifetime.IsCancellationRequested ||
                !ReferenceEquals(_decoded, decoded))
            {
                return;
            }

            try
            {
                if (await ReplaceDecodedTracksAsync(decoded, previousSelection, null, previousInput) &&
                    Player is { } restored)
                {
                    RestoreWhenOpened(restored, position, resume, presentationVersion);
                }
            }
            catch (Exception rollback)
            {
                try
                {
                    await RetireFailedPresentationAsync(decoded);
                }
                catch (Exception retirement)
                {
                    throw new AggregateException(failure, rollback, retirement);
                }

                throw new AggregateException(failure, rollback);
            }

            throw;
        }
        finally
        {
            _representing = false;
            if (!_disposed)
            {
                PublishTracks();
            }

            EvaluatePresentation();
        }
    }

    /// <summary>Prepares one bridge only after its predecessor's native requests and waveform have drained.</summary>
    private Task<bool> ReplaceDecodedTracksAsync(NativeDecodedPresentation decoded,
        DecodedMediaTrackSelection selection,
        VideoPresentationPlan? requestedPlan, PreparedMediaInput? previousInput)
    {
        return ReplaceCoreAsync(async token =>
        {
            var session = decoded.Session;
            decoded.RequireRetiredReaders();
            await session.SeekAsync(new DecodedMediaSeekRequest(session.Description.TimelineOrigin, selection), token);
            decoded.UpdateSelectedVideoFormat();
            decoded.Plan = decoded.FixedBridgeBudget is not null ? null : requestedPlan ?? PlanInitial(decoded);
            var budget = decoded.FixedBridgeBudget ??
                         BridgeBudget(session, decoded.Plan, decoded.Options.MaximumBufferedSamples);
            var input = await CreateDecodedInputAsync(decoded, budget.Samples, budget.Bytes, decoded.Scale);
            try
            {
                previousInput?.CopyAnalysisTo(input);
                return input;
            }
            catch (Exception failure)
            {
                try
                {
                    await input.DisposeAsync();
                }
                catch (Exception retirement)
                {
                    throw new AggregateException(failure, retirement);
                }

                throw;
            }
        }, false, true, decoded.SourceLifetime);
    }

    /// <summary>Restores the captured position and Play intent once the replacement player has opened its source.</summary>
    /// <param name="player">The adopted replacement player.</param>
    /// <param name="position">The elapsed position captured from the retired player, already clamped.</param>
    /// <param name="resume">Whether playback was running or Play was retained when the old player retired.</param>
    /// <param name="presentationVersion">The active pane epoch captured before retiring the old player.</param>
    /// <remarks>
    ///     A seek is refused until the source has opened (CanSeek reads false before MediaOpened), while Play alone is
    ///     accepted early. The restore therefore waits for MediaOpened, or for the first playback state past Opening, and
    ///     re-checks both after subscribing so an opening that completed in between is not missed.
    ///     The local Detach function removes opening handlers once. The local Restore function detaches them
    ///     before checking the current presentation epoch and restoring playback.
    /// </remarks>
    private void RestoreWhenOpened(MediaPlayer player, TimeSpan position, bool resume, long presentationVersion)
    {
        if (!CanRestorePresentation(player, presentationVersion))
        {
            return;
        }

        if (position <= TimeSpan.Zero)
        {
            if (resume)
            {
                Play();
            }

            return;
        }

        var session = player.PlaybackSession;
        var restored = false;
        Action? cleanup = null;
        TypedEventHandler<MediaPlayer, object>? opened = null;
        TypedEventHandler<MediaPlaybackSession, object>? stateChanged = null;

        // Detach this exact pending restore from native opening events once.
        // <summary>Marks this pending restore retired and attempts to remove its captured opening handlers once.</summary>
        // <remarks>Clears the shared cancellation slot only when it still holds this restore. Native disconnection, disposal
        // and invalid-state failures during handler removal are ignored; the player itself is not disposed here.</remarks>
        void Detach()
        {
            if (restored)
            {
                return;
            }

            restored = true;
            if (ReferenceEquals(_cancelRestore, cleanup))
            {
                _cancelRestore = null;
            }

            try
            {
                if (opened is not null)
                {
                    player.MediaOpened -= opened;
                }

                if (stateChanged is not null)
                {
                    session.PlaybackStateChanged -= stateChanged;
                }
            }
            catch (Exception error) when (error is COMException or ObjectDisposedException or InvalidOperationException)
            {
            }
        }

        // Restore playback only after event retirement and a fresh presentation-epoch check.
        // <summary>Retires opening callbacks and restores the captured seek and Play intent only for the current presentation.</summary>
        // <remarks>Rechecks the exact player and presentation epoch after detachment. Seek failures are reported through Failed;
        // an already retired restore does nothing.</remarks>
        void Restore()
        {
            if (restored)
            {
                return;
            }

            Detach();
            if (!CanRestorePresentation(player, presentationVersion))
            {
                return;
            }

            try
            {
                Seek(position, resume);
            }
            catch (Exception error)
            {
                Failed?.Invoke(this, error.Message);
            }
        }

        opened = (sender, args) => _preview.DispatcherQueue.TryEnqueue(Restore);
        stateChanged = (sender, args) =>
        {
            if (IsOpened(sender))
            {
                _preview.DispatcherQueue.TryEnqueue(Restore);
            }
        };
        CancelPendingRestore();
        cleanup = Detach;
        _cancelRestore = cleanup;
        player.MediaOpened += opened;
        session.PlaybackStateChanged += stateChanged;
        // Re-check after subscribing: an opening that completed before either subscription raises nothing further.
        if (IsOpened(session))
        {
            Restore();
        }
    }

    /// <summary>Detaches a pending opening callback before its player is released or replaced.</summary>
    private void CancelPendingRestore()
    {
        var cancel = _cancelRestore;
        _cancelRestore = null;
        cancel?.Invoke();
    }

    /// <summary>Rejects captured playback restoration after retirement or any departure, including departure and return.</summary>
    /// <param name="player">The exact replacement player that owns the pending restore.</param>
    /// <param name="presentationVersion">The pane epoch captured before asynchronous re-presentation.</param>
    /// <returns>Whether this same player and uninterrupted active presentation still own the restore.</returns>
    private bool CanRestorePresentation(MediaPlayer player, long presentationVersion)
    {
        return !_disposed && !_sourceLifetime.IsCancellationRequested && ReferenceEquals(player, Player) &&
               _preview.IsPresentationActive
               && _preview.PresentationVersion == presentationVersion;
    }

    /// <summary>Whether a playback session has opened its source, by either signal Windows exposes for it.</summary>
    private static bool IsOpened(MediaPlaybackSession session)
    {
        try
        {
            return session.CanSeek ||
                   session.PlaybackState is not (MediaPlaybackState.None or MediaPlaybackState.Opening);
        }
        catch (Exception error) when (error is COMException or ObjectDisposedException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Disposes a presentation whose bridge never reached the player or failed after it; a retained failure keeps its
    ///     own.
    /// </summary>
    /// <param name="presentation">The presentation created by the failed operation, or null when it never got that far.</param>
    private async Task RetireFailedPresentationAsync(NativeDecodedPresentation? presentation)
    {
        if (presentation is null || !ReferenceEquals(_decoded, presentation))
        {
            return;
        }

        // Includes partially or fully adopted player/input ownership, and retains every owner if cleanup fails.
        var retirement = RetireCurrentAsync(false);
        try
        {
            await retirement;
        }
        finally
        {
            _retired.RemoveSuccessful(retirement);
        }
    }

    /// <summary>Activates selected-track support checks on the same player that actually presents the source.</summary>
    private void OnMediaOpened(MediaPlayer sender, object args)
    {
        _preview.DispatcherQueue.TryEnqueue(() =>
        {
            if (_disposed || !ReferenceEquals(sender, Player) || _sourceLifetime.IsCancellationRequested)
            {
                return;
            }

            try
            {
                _trackSupport?.Activate();
                _nativeTracksReady = _trackCatalog is not null;
                if (_trackCatalog is { } catalog)
                {
                    ApplyTrackSnapshot(catalog.Refresh());
                }
            }
            catch (Exception failure)
            {
                HandleMediaFailure(sender, failure);
            }
        });
    }

    /// <summary>Captures the original native category and HRESULT before dispatching a current-source decision.</summary>
    private void OnMediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
    {
        var message = args.ErrorMessage;
        var error = args.Error;
        var extended = args.ExtendedErrorCode;
        _preview.DispatcherQueue.TryEnqueue(() =>
        {
            if (_disposed || !ReferenceEquals(sender, Player) || _sourceLifetime.IsCancellationRequested)
            {
                return;
            }

            var description = DescribeFailure(message, extended?.Message, error, extended?.HResult);
            var failure = NativeMediaUnsupportedException.TryCreate((int)error, extended, description)
                          ?? (Exception)new NativeMediaPlaybackException((int)error, extended, description);
            HandleMediaFailure(sender, failure);
        });
    }

    /// <summary>Rejects late track failures after source replacement before attempting any fallback work.</summary>
    private void QueueMediaFailure(MediaPlayer player, Exception failure)
    {
        _preview.DispatcherQueue.TryEnqueue(() => HandleMediaFailure(player, failure));
    }

    /// <summary>Claims at most one decoded fallback while native input ownership is still retained.</summary>
    private void HandleMediaFailure(MediaPlayer player, Exception failure)
    {
        if (_disposed || !ReferenceEquals(player, Player) || _sourceLifetime.IsCancellationRequested)
        {
            return;
        }

        PreparedMediaFallbackRequest? request = null;
        try
        {
            if (failure is NativeMediaUnsupportedException)
            {
                var observed = _trackCatalog?.Refresh();
                if (observed is not null)
                {
                    RememberNativeSelection(observed);
                }

                if (_nativeFallbackSelection is null && observed?.Error is { } observationFailure)
                {
                    throw observationFailure;
                }

                request = _input?.TryCreateFallbackRequest(_nativeFallbackSelection);
            }
        }
        catch (Exception preparationFailure)
        {
            ReportFailure(new AggregateException(failure, preparationFailure));
            return;
        }

        if (request is null)
        {
            ReportFailure(failure);
            return;
        }

        var state = _recoveryState?.Capture() ?? (TimeSpan.Zero, false);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // This task owns even an unused fallback lease; Clear and shutdown must drain it.
        _retired.Add(completion.Task, request);
        _ = RecoverCodecAsync(request, state.Item1, state.Item2, _preview.PresentationVersion,
            failure, completion, _sourceLifetime);
    }

    /// <summary>Drains the native source before opening decoded fallback, preserving the current pane's position and intent.</summary>
    /// <param name="request">A pre-acquired input lease, released here if replacement never invokes its factory.</param>
    /// <param name="position">The previous native elapsed position.</param>
    /// <param name="resume">Whether playback was requested before the failure.</param>
    /// <param name="presentationVersion">The uninterrupted active pane epoch.</param>
    /// <param name="sourceLifetime">The original source cancellation token.</param>
    /// <param name="nativeFailure">The original unsupported error retained if all fallback providers fail.</param>
    /// <param name="completion">The pending lifecycle operation already tracked by this session.</param>
    private async Task RecoverCodecAsync(PreparedMediaFallbackRequest request, TimeSpan position, bool resume,
        long presentationVersion, Exception nativeFailure, TaskCompletionSource completion,
        CancellationToken sourceLifetime)
    {
        var replacementVersion = _version + 1;
        Exception? failure = null;
        try
        {
            var adopted =
                await ReplaceCoreAsync(token => request.PrepareAsync(token), false,
                    false, sourceLifetime);
            if (adopted && replacementVersion == _version && Player is { } replacement)
            {
                if (_input?.MediaMetadata?.Duration is { } duration && position > duration)
                {
                    position = duration;
                }

                RestoreWhenOpened(replacement, position, resume, presentationVersion);
            }
        }
        catch (OperationCanceledException) when (_disposed || sourceLifetime.IsCancellationRequested ||
                                                 replacementVersion != _version)
        {
        }
        catch (Exception error)
        {
            failure = new AggregateException(nativeFailure, error);
        }
        finally
        {
            // OwnedPreparation exclusively retains any returned result whose stale cleanup failed.
            // Adding that input here would duplicate its owner and permanently cache the initial failure.
            try
            {
                await request.DisposeAsync();
            }
            catch (Exception error)
            {
                _retired.AddFailed(error, request);
                failure = Combine(failure, error);
            }

            completion.TrySetResult();
            _retired.RemoveSuccessful(completion.Task);
        }

        if (failure is not null && !_disposed && replacementVersion == _version &&
            !sourceLifetime.IsCancellationRequested)
        {
            ReportFailure(failure);
        }
    }

    /// <summary>Retains failed decoder cleanup even when its obsolete factory exception will not be presented.</summary>
    /// <param name="failure">A preparation error that may own still-draining native or decoded prerequisites.</param>
    private void RetainPreparationFailure(Exception failure)
    {
        foreach (var key in new[]
                 {
                     "WindowsFirstMediaInput.Retirement", "DecodedMediaProviderChain.Retirement",
                     DecodedMediaAudioSource.RetainedSessionDataKey, "NativeFilePcmSource.Retirement"
                 })
        {
            if (failure.Data[key] is IAsyncDisposable owner)
            {
                _retired.AddFailed(failure, owner);
            }
        }
    }

    /// <summary>
    ///     Reports the structured error and the compatible current-language text without treating a recovered source as
    ///     failed.
    /// </summary>
    private void ReportFailure(Exception failure)
    {
        FailureReported?.Invoke(this, failure);
        Failed?.Invoke(this, failure.Message);
    }

    /// <summary>Reports an asynchronous retained command failure only while its originating player remains current.</summary>
    private void ReportSeekFailure(MediaPlayer player, Exception error)
    {
        _preview.DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && ReferenceEquals(player, Player))
            {
                Failed?.Invoke(this, error.Message);
            }
        });
    }

    /// <summary>Preserves native error text or supplies a localized fallback with the actual native error identity.</summary>
    /// <param name="message">The platform's preferred description, which can be blank for malformed media.</param>
    /// <param name="extendedMessage">The optional platform exception's detail.</param>
    /// <param name="error">The native category, retained as an invariant identifier.</param>
    /// <param name="extendedCode">The optional original HRESULT, displayed as eight invariant hexadecimal digits.</param>
    /// <returns>A nonblank current-language description without changing native category or error-code identity.</returns>
    private string DescribeFailure(string? message, string? extendedMessage, MediaPlayerError error, int? extendedCode)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            return message;
        }

        var identity = extendedCode is { } code
            ? string.Create(CultureInfo.InvariantCulture, $"{error} (0x{unchecked((uint)code):X8})")
            : error.ToString();
        var detail = string.IsNullOrWhiteSpace(extendedMessage) ? identity : $"{identity}: {extendedMessage}";
        var language = Localization.Localization.GetContext(_preview)?.Language;
        return SharedStrings.Create(language?.Culture, language?.IsPseudoLocalized ?? false)
            .Format("Playback.Error", detail);
    }

    /// <summary>Retires only the source whose cancellation callback reached the owning dispatcher.</summary>
    private async Task ClearCancelledSourceAsync(long version)
    {
        if (_disposed || version != _version)
        {
            return;
        }

        try
        {
            await ClearAsync();
        }
        catch (Exception ex)
        {
            if (!_disposed && _version == version + 1)
            {
                Failed?.Invoke(this, ex.Message);
            }
        }
    }

    /// <summary>Retires logical ownership immediately, then drains requests before detaching and releasing the player.</summary>
    /// <param name="retainDecoded">
    ///     True keeps the owned decoded presentation for the next bridge; false disposes it once
    ///     the current bridge's input release has completed, so the decoder is never released under a draining bridge.
    /// </param>
    /// <param name="initialFailure">An earlier partial observer cleanup failure that must prevent native and input release.</param>
    private Task RetireCurrentAsync(bool retainDecoded, Exception? initialFailure = null)
    {
        var player = Player;
        var input = _input;
        var waveform = _waveform;
        var timeline = _timeline;
        var commands = _seekCommands;
        var tracks = _trackSupport;
        var catalog = _trackCatalog;
        var recovery = _recoveryState;
        var presentation = _decoded;
        var decoded = retainDecoded ? null : presentation;
        Player = null;
        _input = null;
        _waveform = null;
        _waveformTrackId = null;
        _nativeWaveformRequest++;
        _timeline = null;
        _waveformEpoch++;
        _seekCommands = null;
        _trackSupport = null;
        _trackCatalog = null;
        _trackSnapshot = null;
        _nativeTracksReady = false;
        _nativeFallbackSelection = null;
        _recoveryState = null;
        Exception? failure = null;
        var observerFailure = initialFailure;
        try
        {
            tracks?.Dispose();
        }
        catch (Exception error)
        {
            observerFailure = Combine(observerFailure, error);
        }

        try
        {
            catalog?.Dispose();
        }
        catch (Exception error)
        {
            observerFailure = Combine(observerFailure, error);
        }

        try
        {
            recovery?.Dispose();
        }
        catch (Exception error)
        {
            failure = Combine(failure, error);
        }

        try
        {
            CancelPendingRestore();
        }
        catch (Exception error)
        {
            failure = Combine(failure, error);
        }

        try
        {
            input?.DecodedStream?.AttachPresentation(null);
        }
        catch (Exception ex)
        {
            failure = Combine(failure, ex);
        }

        try
        {
            commands?.Dispose();
        }
        catch (Exception ex)
        {
            failure = Combine(failure, ex);
        }

        try
        {
            _preview.SetTracks(Array.Empty<DecodedMediaTrack>(), new DecodedMediaTrackSelection(null, null), false);
        }
        catch (Exception ex)
        {
            failure = Combine(failure, ex);
        }

        if (decoded is not null)
        {
            _decoded = null;
            StopObservingPresentation();
            try
            {
                _preview.ApplyVideoPresentation(null);
            }
            catch (Exception ex)
            {
                failure = Combine(failure, ex);
            }
        }

        var nativeRetirement =
            _nativeRetirement =
                RetireNativePlayerAsync(player, input?.DecodedStream, _nativeRetirement, observerFailure);
        var inputRetirementFailed = false;
        var cleanup = NativeMediaInputRetirement.ReleaseAsync(input, waveform, failure, timeline, nativeRetirement,
            () => inputRetirementFailed = true);
        if (presentation is not null && input?.DecodedStream is not null)
        {
            presentation.TrackRetirement(cleanup);
        }

        if (decoded is not null)
        {
            cleanup = ReleaseDecodedAsync(cleanup, decoded);
        }

        Func<Task>? retryInputCleanup = null;
        if (input is not null && input.DecodedStream is null && decoded is null)
        {
            retryInputCleanup = () => inputRetirementFailed ? input.RetryRetainedOwnersAsync().AsTask() : cleanup;
        }

        _retired.Add(cleanup, (player, input, waveform, timeline, commands, tracks, catalog, recovery, decoded),
            retryInputCleanup);
        return cleanup;
    }

    /// <summary>Completes outstanding sample deferrals before native detachment can wait on those requests.</summary>
    /// <param name="player">The logically retired native player, or null after a preparation-only cancellation.</param>
    /// <param name="bridge">The borrowed decoded bridge whose source and buffers remain owned until native closure.</param>
    /// <param name="previous">Native retirement already started by a superseded replacement or clear operation.</param>
    /// <param name="observerFailure">Failed observer removal that keeps the borrowed native player and source retained.</param>
    /// <remarks>
    ///     A failed drain or observer removal leaves native/source owners retained by the retirement record.
    ///     The dispatcher resumes after draining to detach only this player; a concurrently adopted replacement
    ///     is never detached here. Existing failed-retirement reporting does not blindly retry native closure.
    /// </remarks>
    private async Task RetireNativePlayerAsync(MediaPlayer? player, DecodedMediaStreamSource? bridge, Task previous,
        Exception? observerFailure)
    {
        if (observerFailure is not null && player is not null)
        {
            try
            {
                // A retained failed owner must not keep playing after logical source retirement.
                player.Pause();
            }
            catch (Exception failure)
            {
                observerFailure = new AggregateException(observerFailure, failure);
            }
        }

        try
        {
            var quiescence = bridge?.QuiesceAsync() ?? Task.CompletedTask;
            await Task.WhenAll(previous, quiescence);
        }
        catch (Exception failure) when (observerFailure is not null)
        {
            throw new AggregateException(observerFailure, failure);
        }

        if (observerFailure is not null)
        {
            ExceptionDispatchInfo.Throw(observerFailure);
        }

        if (player is null)
        {
            return;
        }

        _preview.DetachPlayer(player);
        // MediaPlayer is agile. Keep the dispatcher available while native topology shutdown finishes.
        await Task.Run(() => ReleasePlayer(player, bridge is not null));
    }

    /// <summary>Disposes the owned decoded session only after the bridge that read from it has released its input.</summary>
    /// <param name="inputRelease">The bridge's input release, whose failure is preserved.</param>
    /// <param name="decoded">The presentation that owns the session.</param>
    private static async Task ReleaseDecodedAsync(Task inputRelease, NativeDecodedPresentation decoded)
    {
        await inputRelease;
        await decoded.DisposeAsync();
    }

    /// <summary>Starts cleanup before a public method returns, retaining its task for shutdown.</summary>
    private void TrackRetirement()
    {
        _ = RetireCurrentAsync(false);
    }

    /// <summary>Releases the player before any prepared file can be deleted.</summary>
    /// <param name="player">The detached native player whose source owners remain retained.</param>
    /// <param name="detachDecodedSource">
    ///     Whether decoded requests have drained and a pending native seek must be detached
    ///     before closure.
    /// </param>
    private void ReleasePlayer(MediaPlayer player, bool detachDecodedSource)
    {
        Exception? failure = null;
        try
        {
            player.MediaFailed -= OnMediaFailed;
        }
        catch (Exception error)
        {
            failure = error;
        }

        try
        {
            player.MediaOpened -= OnMediaOpened;
        }
        catch (Exception error)
        {
            failure = Combine(failure, error);
        }

        if (detachDecodedSource)
        {
            // Retiring an opening decoded seek requires detaching its source before closing the player.
            // Every custom deferral has drained; input disposal still waits for native closure below.
            Trace.WriteLine("NativeMedia retirement: detaching drained decoded source");
            try
            {
                player.Source = null;
            }
            catch (Exception error)
            {
                failure = Combine(failure, error);
            }
        }

        // File-backed topology remains on the direct-close path; no decoded deferrals belong to it.
        Trace.WriteLine("NativeMedia retirement: closing detached player");
        try
        {
            player.Dispose();
        }
        catch (Exception error)
        {
            failure = Combine(failure, error);
        }

        Trace.WriteLine("NativeMedia retirement: player closure returned");
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>Applies backpressure to one dispatcher publication and rejects every canceled or replaced source.</summary>
    private ValueTask PublishWaveformAsync(MediaPlayer player, long version, long epoch,
        AudioWaveformEnvelope envelope, CancellationToken cancellationToken)
    {
        return PublishCurrentAsync(player, version, () =>
        {
            if (epoch == _waveformEpoch)
            {
                _preview.AudioWaveform.SetEnvelope(envelope);
            }
        }, cancellationToken);
    }

    /// <summary>Awaits one analysis publication and rejects canceled or replaced inputs without queuing snapshot histories.</summary>
    private async ValueTask PublishCurrentAsync(MediaPlayer player, long version, Action publish,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
        if (!_preview.DispatcherQueue.TryEnqueue(() =>
            {
                if (!cancellationToken.IsCancellationRequested && !_disposed && version == _version &&
                    ReferenceEquals(player, Player))
                {
                    try
                    {
                        publish();
                    }
                    catch (Exception error)
                    {
                        completion.TrySetException(error);
                        return;
                    }
                }

                completion.TrySetResult();
            }))
        {
            completion.TrySetCanceled(CancellationToken.None);
        }

        await completion.Task.ConfigureAwait(false);
    }

    /// <summary>Reports optional decoder failure only on the matching player, leaving native playback usable.</summary>
    private async Task ObserveWaveformAsync(NativeWaveformPreparation waveform, MediaPlayer player, long version,
        long epoch)
    {
        await waveform.Completion;
        if (!_disposed && version == _version && epoch == _waveformEpoch && ReferenceEquals(player, Player) &&
            waveform.Failure is { } failure)
        {
            _preview.AudioWaveform.SetFailure(failure.Message);
        }
    }

    /// <summary>Waits for the currently retained cleanup tasks before removing successfully observed entries.</summary>
    private Task DrainRetirementsAsync()
    {
        return _retired.DrainAsync();
    }

    /// <summary>Drains pending preparation and existing player/input releases without skipping either on failure.</summary>
    private async Task ShutdownAsync()
    {
        _preparationRetirement = _preparation.DisposeAsync().AsTask();
        var retirement = DrainRetirementsAsync();
        await Task.WhenAll(_preparationRetirement, retirement);
    }

    /// <summary>Preserves both failures when independent retirement steps fail.</summary>
    private static Exception Combine(Exception? previous, Exception next)
    {
        return previous is null ? next : new AggregateException(previous, next);
    }

    /// <summary>Rejects calls that would mutate retained native controls from a foreign thread.</summary>
    private void VerifyAccess()
    {
        if (!_preview.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Native media ownership must be changed on its preview dispatcher.");
        }
    }
}
