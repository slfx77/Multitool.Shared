using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns one decoded session across the native bridges that present it at successive whole scales.</summary>
/// <remarks>
/// Created by <see cref="NativeMediaSession.PresentDecodedAsync" /> as soon as the consumer's factory returns, which is
/// where session ownership transfers. Disposed on Clear, Replace, Dispose, source cancellation and any later failure,
/// never on a re-presentation. Disposal first waits for the retirements of the bridges that read from the session, so no
/// native request is still draining when the decoder is released, then disposes the session exactly once. Mutate on the
/// owning preview's dispatcher. Newly authored shared code under the repository root 0BSD license.
/// </remarks>
internal sealed class NativeDecodedPresentation : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly List<Task> _retirements = [];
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
    /// <param name="retirement">The bridge's input release; its failure is reported by the native session's retirements, not here.</param>
    internal void TrackRetirement(Task retirement)
    {
        ArgumentNullException.ThrowIfNull(retirement);
        lock (_gate)
        {
            _retirements.RemoveAll(task => task.IsCompletedSuccessfully);
            _retirements.Add(retirement);
        }
    }

    /// <summary>Disposes the session exactly once, after every tracked bridge retirement has settled.</summary>
    /// <returns>The same disposal for repeated calls, carrying only the session's own disposal failure.</returns>
    public ValueTask DisposeAsync()
    {
        Task[] retirements;
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_disposal is not null) return new ValueTask(_disposal);
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposal = completion.Task;
            retirements = [.. _retirements];
        }
        _ = DisposeCoreAsync(retirements, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Waits for the bridges, whatever their outcome, before releasing the decoder they read from.</summary>
    /// <param name="retirements">The tracked bridge retirements at the moment disposal began.</param>
    /// <param name="completion">The shared result registered before any retirement can complete.</param>
    private async Task DisposeCoreAsync(Task[] retirements, TaskCompletionSource completion)
    {
        try
        {
            foreach (var retirement in retirements)
            {
                try { await retirement.ConfigureAwait(false); }
                catch (Exception) { /* Reported by the native session's retirements on its next Clear or Dispose. */ }
            }
            await Session.DisposeAsync().ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (Exception error) { completion.TrySetException(error); }
    }
}
