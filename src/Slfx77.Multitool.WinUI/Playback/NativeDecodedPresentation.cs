using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns one decoded session across native bridges with successive track selections or whole scales.</summary>
/// <remarks>
///     Created by <c>NativeMediaSession.PresentDecodedAsync</c> when the consumer's factory returns, or retained by
///     a prepared decoded input until native-session adoption transfers this owner. Disposed on Clear, Replace,
///     Dispose, source cancellation and any later failure,
///     never on a re-presentation. Disposal first waits for the retirements of the bridges that read from the session, so
///     no
///     native request is still draining when the decoder is released, then disposes the session exactly once. Failed
///     retirement preserves the decoder because its native reader may still own it. Mutate on the
///     owning preview's dispatcher. Newly authored shared code under the repository root 0BSD license.
/// </remarks>
internal sealed class NativeDecodedPresentation : IAsyncDisposable
{
    private readonly List<Func<Task?>> _deferredRetirements = [];
    private readonly int _fixedPresentationScale;
    private readonly object _gate = new();
    private readonly List<Task> _retirements = [];
    private Task? _disposal;
    private bool _sourceLifetimeBound;

    /// <summary>Takes ownership of a session the consumer has just handed over.</summary>
    /// <param name="session">The exclusively owned session, aligned at its TimelineOrigin with no samples consumed.</param>
    /// <param name="options">The consumer's buffering, enlargement and looping policy.</param>
    /// <param name="format">The selected video track's geometry, or null when the session presents audio alone.</param>
    /// <param name="sourceLifetime">The consumer's selected-source lifetime.</param>
    internal NativeDecodedPresentation(IDecodedMediaSession session, VideoPresentationOptions options,
        DecodedVideoFormat? format, CancellationToken sourceLifetime)
        : this(session, options, format, null, 1, sourceLifetime)
    {
    }

    /// <summary>Retains exact prepared-input bridge limits separately from adaptive video fitting.</summary>
    /// <param name="session">The exclusively owned decoded session.</param>
    /// <param name="options">Presentation preferences for the retained session.</param>
    /// <param name="format">The selected video geometry, or null for audio alone.</param>
    /// <param name="fixedBridgeBudget">Exact combined bridge limits, or null for adaptive video fitting.</param>
    /// <param name="fixedPresentationScale">Original whole enlargement retained when fixed limits are supplied.</param>
    /// <param name="sourceLifetime">Selected-source lifetime; prepared inputs bind it when ownership transfers.</param>
    internal NativeDecodedPresentation(IDecodedMediaSession session, VideoPresentationOptions options,
        DecodedVideoFormat? format, (int Samples, long Bytes)? fixedBridgeBudget, int fixedPresentationScale,
        CancellationToken sourceLifetime)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(options);
        if (fixedBridgeBudget is { } budget)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budget.Samples);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budget.Bytes);
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fixedPresentationScale);
        Session = session;
        Options = options;
        Format = format;
        SourceLifetime = sourceLifetime;
        FixedBridgeBudget = fixedBridgeBudget;
        _fixedPresentationScale = fixedPresentationScale;
        _sourceLifetimeBound = fixedBridgeBudget is null;
    }

    /// <summary>The owned decoder session, seeked back to its TimelineOrigin before every re-presentation.</summary>
    internal IDecodedMediaSession Session { get; }

    /// <summary>The buffering, enlargement and looping policy this presentation was requested with.</summary>
    internal VideoPresentationOptions Options { get; }

    /// <summary>The selected video track's geometry, or null when the session presents audio alone.</summary>
    internal DecodedVideoFormat? Format { get; private set; }

    /// <summary>Exact combined sample and byte limits supplied by FromDecoded, or null for adaptive video fitting.</summary>
    /// <remarks>Track changes reuse these limits; they do not silently enlarge the caller's memory allowance.</remarks>
    internal (int Samples, long Bytes)? FixedBridgeBudget { get; }

    /// <summary>The plan the live bridge was created from, or null before the first bridge and for audio alone.</summary>
    internal VideoPresentationPlan? Plan { get; set; }

    /// <summary>The prepared input's fixed enlargement, or the adaptive plan's scale with a default of one.</summary>
    internal int Scale => FixedBridgeBudget is not null ? _fixedPresentationScale : Plan?.Scale ?? 1;

    /// <summary>The consumer's selected-source lifetime, re-registered by every bridge that presents the session.</summary>
    internal CancellationToken SourceLifetime { get; private set; }

    /// <summary>Closes retirement registration and disposes the session only after all tracked bridges retire successfully.</summary>
    /// <returns>The same disposal for repeated calls, carrying bridge or session retirement failures without retrying them.</returns>
    public ValueTask DisposeAsync()
    {
        Task[] retirements;
        Func<Task?>[] deferredRetirements;
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_disposal is not null)
            {
                return new ValueTask(_disposal);
            }

            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposal = completion.Task;
            retirements = [.. _retirements];
            deferredRetirements = [.. _deferredRetirements];
        }

        _ = DisposeCoreAsync(retirements, deferredRetirements, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Binds a prepared input's selected-source lifetime exactly once when the native session takes ownership.</summary>
    /// <param name="sourceLifetime">The owning preview's existing source cancellation token, without a new source owner.</param>
    /// <exception cref="InvalidOperationException">The lifetime was already bound, including for an adaptive presentation.</exception>
    internal void BindSourceLifetime(CancellationToken sourceLifetime)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            if (_sourceLifetimeBound)
            {
                throw new InvalidOperationException("The decoded presentation lifetime is already bound.");
            }

            SourceLifetime = sourceLifetime;
            _sourceLifetimeBound = true;
        }
    }

    /// <summary>Refreshes selected video geometry after the old bridge drains and a coordinated track seek succeeds.</summary>
    /// <remarks>
    ///     This does not seek or read the decoder. The native owner serializes those operations and creates the
    ///     replacement bridge before resuming playback. A prior adaptive plan cannot describe a different track.
    /// </remarks>
    /// <exception cref="InvalidDataException">The selected video occurrence lacks supported video geometry.</exception>
    internal void UpdateSelectedVideoFormat()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            DecodedVideoFormat? format = null;
            if (Session.Selection.VideoTrackId is { } id)
            {
                var track = Session.Description.Tracks.SingleOrDefault(track =>
                    track.Id == id && track.Kind == DecodedMediaKind.Video);
                if (track is not { IsSupported: true, Video: { } selected })
                {
                    throw new InvalidDataException(
                        "The selected decoded video track has no supported presentation geometry.");
                }

                format = selected;
            }

            Format = format;
            Plan = null;
        }
    }

    /// <summary>Rejects decoder reuse until every previously registered native reader has retired successfully.</summary>
    /// <remarks>
    ///     Call before any replacement seek, including rollback after a failed bridge change. A missing,
    ///     pending, canceled or failed retirement can still own a reader and must never admit concurrent decoder reuse.
    /// </remarks>
    /// <exception cref="InvalidOperationException">At least one reader lacks successful retirement evidence.</exception>
    internal void RequireRetiredReaders()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            foreach (var retirement in _retirements)
            {
                RequireSuccessfulRetirement(retirement);
            }

            foreach (var getRetirement in _deferredRetirements)
            {
                RequireSuccessfulRetirement(getRetirement());
            }
        }
    }

    /// <summary>Checks retirement without waiting or interpreting canceled cleanup as successful detachment.</summary>
    /// <param name="retirement">Observed disposal, or null when the reader has not begun retiring.</param>
    private static void RequireSuccessfulRetirement(Task? retirement)
    {
        if (retirement?.IsCompletedSuccessfully != true)
        {
            throw new InvalidOperationException("A decoded reader has not retired successfully.",
                retirement?.Exception);
        }
    }

    /// <summary>Records the retirement of a bridge that read from the session so disposal can wait for it to drain.</summary>
    /// <param name="retirement">The bridge's input release; failure prevents disposal of its decoder prerequisite.</param>
    /// <exception cref="ObjectDisposedException">Disposal has already closed retirement registration.</exception>
    internal void TrackRetirement(Task retirement)
    {
        ArgumentNullException.ThrowIfNull(retirement);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            _retirements.RemoveAll(task => task.IsCompletedSuccessfully);
            _retirements.Add(retirement);
        }
    }

    /// <summary>Registers an input before adoption so its eventual disposal remains a prerequisite of decoder release.</summary>
    /// <param name="getRetirement">
    ///     Observes the input's disposal task, returning null until disposal starts. This getter
    ///     must neither initiate disposal nor reenter this owner.
    /// </param>
    /// <exception cref="ObjectDisposedException">Disposal has already closed retirement registration.</exception>
    /// <remarks>A missing task during owner disposal is an unretired dependency, not permission to release its decoder.</remarks>
    internal void TrackRetirement(Func<Task?> getRetirement)
    {
        ArgumentNullException.ThrowIfNull(getRetirement);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            _deferredRetirements.RemoveAll(IsRetirementSuccessful);
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            _deferredRetirements.Add(getRetirement);
        }
    }

    /// <summary>Drains every bridge, preserving the decoder when any retirement failed or was canceled.</summary>
    /// <param name="retirements">The tracked bridge retirements at the moment disposal began.</param>
    /// <param name="deferredRetirements">Input disposal observers registered before their bridge was adopted.</param>
    /// <param name="completion">The shared result registered before any retirement can complete.</param>
    private async Task DisposeCoreAsync(Task[] retirements, Func<Task?>[] deferredRetirements,
        TaskCompletionSource completion)
    {
        try
        {
            List<Exception>? failures = null;
            List<Task> started = [.. retirements];
            foreach (var getRetirement in deferredRetirements)
            {
                try
                {
                    if (getRetirement() is { } retirement)
                    {
                        started.Add(retirement);
                    }
                    else
                    {
                        (failures ??= []).Add(
                            new InvalidOperationException("A decoded input has not started retirement."));
                    }
                }
                catch (Exception error)
                {
                    (failures ??= []).Add(error);
                }
            }

            foreach (var retirement in started)
            {
                try
                {
                    await retirement.ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    (failures ??= []).Add(error);
                }
            }

            if (failures is not null)
            {
                completion.TrySetException(failures.Count == 1 ? failures[0] : new AggregateException(failures));
                return;
            }

            await Session.DisposeAsync().ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Identifies observers that can be pruned without losing a pending or failed input prerequisite.</summary>
    /// <param name="getRetirement">Observes disposal without starting it or mutating this owner.</param>
    /// <returns>True only after successful disposal; getter failures remain registered for shutdown reporting.</returns>
    private static bool IsRetirementSuccessful(Func<Task?> getRetirement)
    {
        try
        {
            return getRetirement()?.IsCompletedSuccessfully == true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
