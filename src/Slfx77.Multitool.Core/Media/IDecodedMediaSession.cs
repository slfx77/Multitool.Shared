namespace Slfx77.Multitool.Core.Media;

/// <summary>Owns serialized decoding, selected tracks and bounded retained samples for native playback.</summary>
/// <remarks>
///     Callers dispose every returned sample. Disposal cancels and drains reads, seeks and outstanding
///     samples before releasing the decoder. Newer seeks invalidate samples from every older generation.
/// </remarks>
public interface IDecodedMediaSession : IAsyncDisposable
{
    /// <summary>The immutable source and track description.</summary>
    DecodedMediaDescription Description { get; }

    /// <summary>The last successfully aligned track selection.</summary>
    DecodedMediaTrackSelection Selection { get; }

    /// <summary>Current request generation, changed immediately when a new seek is accepted.</summary>
    long Generation { get; }

    /// <summary>Reads one independently retained frame, or null for no selected video or end of stream.</summary>
    /// <param name="cancellationToken">Cancels this read.</param>
    /// <returns>A caller-owned frame whose memory remains valid until its disposal.</returns>
    ValueTask<DecodedVideoSample?> ReadVideoAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads a bounded number of independently retained audio frames.</summary>
    /// <param name="maximumFrames">Positive maximum complete frames to decode.</param>
    /// <param name="cancellationToken">Cancels this read.</param>
    /// <returns>A caller-owned sample, or null for no selected audio or end of stream.</returns>
    ValueTask<DecodedAudioSample?> ReadAudioAsync(int maximumFrames, CancellationToken cancellationToken = default);

    /// <summary>Cancels older work and aligns selected tracks before publishing a new sample generation.</summary>
    /// <param name="request">Requested tracks and timestamp.</param>
    /// <param name="cancellationToken">Cancels repositioning.</param>
    /// <returns>The decoder's actual aligned position and successful generation.</returns>
    ValueTask<DecodedMediaSeekResult> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default);
}
