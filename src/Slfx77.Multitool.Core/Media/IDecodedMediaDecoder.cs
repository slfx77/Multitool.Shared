namespace Slfx77.Multitool.Core.Media;

/// <summary>Adapts format-specific cursors to one coordinated timeline without owning a player.</summary>
/// <remarks>
///     The shared session serializes these calls and owns this decoder. The adapter owns its input leases.
///     Cancellation must finish decoder work before a call returns. Disposal drains and releases retained inputs.
/// </remarks>
public interface IDecodedMediaDecoder : IAsyncDisposable
{
    /// <summary>All detected tracks, their implemented support, and common timing metadata.</summary>
    DecodedMediaDescription Description { get; }

    /// <summary>The initially selected tracks, updated only by a successful coordinated seek.</summary>
    DecodedMediaTrackSelection Selection { get; }

    /// <summary>Reads one presentation frame using the existing borrowed pixel lifetime.</summary>
    /// <param name="cancellationToken">Cancels decoding or preroll.</param>
    /// <returns>A borrowed frame valid until the next decoder call, or null at end of stream.</returns>
    ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads bounded complete audio frames into caller-owned memory.</summary>
    /// <param name="samples">Writable interleaved PCM buffer, aligned to the selected channel count.</param>
    /// <param name="cancellationToken">Cancels decoding.</param>
    /// <returns>The actual frame position, count and timestamp; zero count denotes end of stream.</returns>
    ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default);

    /// <summary>Aligns the requested selected tracks through one cancellable repositioning operation.</summary>
    /// <param name="request">Requested tracks and common timestamp.</param>
    /// <param name="cancellationToken">Cancels obsolete replay or index work.</param>
    /// <returns>The actual aligned position and selection.</returns>
    ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default);
}
