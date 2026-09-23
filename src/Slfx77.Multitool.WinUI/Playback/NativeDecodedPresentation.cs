using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns one decoded session across the native bridges that present it at successive whole scales.</summary>
/// <remarks>
/// Created by <c>NativeMediaSession.PresentDecodedAsync</c> as soon as the consumer's factory returns, which is
/// where session ownership transfers. Disposed on Clear, Replace, Dispose, source cancellation and any later failure,
/// never on a re-presentation. Disposal first waits for the retirements of the bridges that read from the session, so no
/// native request is still draining when the decoder is released, then disposes the session exactly once. Failed
/// retirement preserves the decoder because its native reader may still own it. Mutate on the
/// owning preview's dispatcher. Newly authored shared code under the repository root 0BSD license.
/// </remarks>
internal sealed class NativeDecodedPresentation : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly List<Task> _retirements = [];
    private readonly List<Func<Task?>> _deferredRetirements = [];
    private Task? _disposal;

    /// <summary>Takes ownership of a session the consumer has just handed over.</summary>
    /// <param name="session">The exclusively owned session, aligned at its TimelineOrigin with no samples consumed.</param>
    /// <param name="options">The consumer's buffering, enlargement and looping policy.</param>
    /// <param name="format">The selected video track's geometry, or null when the session presents audio alone.</param>
    /// <param name="sourceLifetime">The consumer's selected-source lifetime.</param>
    internal NativeDecodedPresentation(IDecodedMediaSession session, VideoPresentationOptions options,
        DecodedVideoFormat? format, CancellationToken sourceLifetime)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(options);
        Session = session;
        Options = options;
        Format = format;
        SourceLifetime = sourceLifetime;
    }

    /// <summary>The owned decoder session, seeked back to its TimelineOrigin before every re-presentation.</summary>
    internal IDecodedMediaSession Session { get; }

    /// <summary>The buffering, enlargement and looping policy this presentation was requested with.</summary>
    internal VideoPresentationOptions Options { get; }

    /// <summary>The selected video track's geometry, or null when the session presents audio alone.</summary>
    internal DecodedVideoFormat? Format { get; }

    /// <summary>The plan the live bridge was created from, or null before the first bridge and for audio alone.</summary>
    internal VideoPresentationPlan? Plan { get; set; }

    /// <summary>The live bridge's whole enlargement factor; 1 before the first bridge and for audio alone.</summary>
    internal int Scale => Plan?.Scale ?? 1;

    /// <summary>The consumer's selected-source lifetime, re-registered by every bridge that presents the session.</summary>
    internal CancellationToken SourceLifetime { get; }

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
    /// <param name="getRetirement">Observes the input's disposal task, returning null until disposal starts. This getter
    /// must neither initiate disposal nor reenter this owner.</param>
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

    /// <summary>Closes retirement registration and disposes the session only after all tracked bridges retire successfully.</summary>
    /// <returns>The same disposal for repeated calls, carrying bridge or session retirement failures without retrying them.</returns>
    public ValueTask DisposeAsync()
    {
        Task[] retirements;
        Func<Task?>[] deferredRetirements;
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_disposal is not null) return new ValueTask(_disposal);
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposal = completion.Task;
            retirements = [.. _retirements];
            deferredRetirements = [.. _deferredRetirements];
        }
        _ = DisposeCoreAsync(retirements, deferredRetirements, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Drains every bridge, preserving the decoder when any retirement failed or was canceled.</summary>
    /// <param name="retirements">The tracked bridge retirements at the moment disposal began.</param>
    /// <param name="deferredRetirements">Input disposal observers registered before their bridge was adopted.</param>
    /// <param name="completion">The shared result registered before any retirement can complete.</param>
    private async Task DisposeCoreAsync(Task[] retirements, Func<Task?>[] deferredRetirements, TaskCompletionSource completion)
    {
        try
        {
            List<Exception>? failures = null;
            List<Task> started = [.. retirements];
            foreach (var getRetirement in deferredRetirements)
            {
                try
                {
                    if (getRetirement() is { } retirement) started.Add(retirement);
                    else (failures ??= []).Add(new InvalidOperationException("A decoded input has not started retirement."));
                }
                catch (Exception error) { (failures ??= []).Add(error); }
            }
            foreach (var retirement in started)
            {
                try { await retirement.ConfigureAwait(false); }
                catch (Exception error) { (failures ??= []).Add(error); }
            }
            if (failures is not null)
            {
                completion.TrySetException(failures.Count == 1 ? failures[0] : new AggregateException(failures));
                return;
            }
            await Session.DisposeAsync().ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (Exception error) { completion.TrySetException(error); }
    }

    /// <summary>Identifies observers that can be pruned without losing a pending or failed input prerequisite.</summary>
    /// <param name="getRetirement">Observes disposal without starting it or mutating this owner.</param>
    /// <returns>True only after successful disposal; getter failures remain registered for shutdown reporting.</returns>
    private static bool IsRetirementSuccessful(Func<Task?> getRetirement)
    {
        try { return getRetirement()?.IsCompletedSuccessfully == true; }
        catch (Exception) { return false; }
    }
}
