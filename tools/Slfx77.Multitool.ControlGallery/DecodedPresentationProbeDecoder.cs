using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Delegates existing synthetic media while holding one requested origin seek for a deterministic departure race.</summary>
/// <param name="decoder">The existing synthetic adapter owned through the production decoded session.</param>
internal sealed class DecodedPresentationProbeDecoder(IDecodedMediaDecoder decoder) : IDecodedMediaDecoder
{
    private readonly object _gate = new();
    private TaskCompletionSource? _entered;
    private TaskCompletionSource? _released;
    private bool _armed;

    /// <inheritdoc />
    /// <summary>Returns the wrapped decoder description without changing its media formats or timeline.</summary>
    public DecodedMediaDescription Description => decoder.Description;

    /// <inheritdoc />
    /// <summary>Returns the wrapped decoder current track selection.</summary>
    public DecodedMediaTrackSelection Selection => decoder.Selection;

    /// <summary>Arms a single origin seek and returns the observation completed when that seek reaches the gate.</summary>
    /// <returns>The entered observation; awaiting it does not release decoder work.</returns>
    /// <exception cref="InvalidOperationException">An earlier gated seek has not finished.</exception>
    internal Task HoldNextOriginSeek()
    {
        lock (_gate)
        {
            if (_released is not null) throw new InvalidOperationException("An origin seek is already gated.");
            _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _armed = true;
            return _entered.Task;
        }
    }

    /// <summary>Releases the controlled seek, also allowing failed probe cleanup to drain the real session.</summary>
    internal void ReleaseHeldSeek()
    {
        lock (_gate) _released?.TrySetResult();
    }

    /// <inheritdoc />
    /// <summary>Forwards the video read and cancellation token directly to the owned decoder.</summary>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default) =>
        decoder.ReadVideoAsync(cancellationToken);

    /// <inheritdoc />
    /// <summary>Forwards the borrowed sample buffer and cancellation token directly to the owned decoder.</summary>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples, CancellationToken cancellationToken = default) =>
        decoder.ReadAudioAsync(samples, cancellationToken);

    /// <summary>Holds only the armed origin seek, retaining production cancellation and the original decoder's alignment.</summary>
    /// <param name="request">The production session's selected tracks and source timestamp.</param>
    /// <param name="cancellationToken">Cancels obsolete or shutdown decoder work.</param>
    /// <returns>The delegated decoder's actual aligned position.</returns>
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request, CancellationToken cancellationToken = default)
    {
        TaskCompletionSource? release = null;
        lock (_gate)
        {
            if (_armed && request.Position == Description.TimelineOrigin)
            {
                _armed = false;
                release = _released;
                _entered!.TrySetResult();
            }
        }
        if (release is not null)
        {
            try { await release.Task.WaitAsync(cancellationToken).ConfigureAwait(false); }
            finally
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_released, release)) _released = null;
                    _entered = null;
                }
            }
        }
        return await decoder.SeekAsync(request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Delegates retirement after the production session has canceled and drained its decoder calls.</summary>
    /// <returns>The existing decoder's cleanup operation.</returns>
    public ValueTask DisposeAsync() => decoder.DisposeAsync();
}
