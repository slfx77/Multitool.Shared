namespace Slfx77.Multitool.Core.Media;

/// <summary>Extends normalized PCM reading with explicit sample-frame positioning.</summary>
/// <remarks>
///     Frame indices count complete interleaved frames, not individual channel samples. Callers serialize reads and
///     seeks; a media session coordinates this cursor with its selected video track.
/// </remarks>
public interface ISeekableAudioSource : IAudioSource
{
    /// <summary>The actual repositioning mechanism; forward-only sources report None.</summary>
    DecodedMediaSeekKind SeekKind { get; }

    /// <summary>The next frame to read after the last successfully completed read or seek.</summary>
    long FramePosition { get; }

    /// <summary>Repositions to a complete sample frame and reports the actual new cursor.</summary>
    /// <param name="frameIndex">The requested zero-based frame index, including the exclusive end position.</param>
    /// <param name="cancellationToken">Cancels admission and repositioning where the source supports it.</param>
    /// <returns>The actual next frame index; adapters may align requests to their supported boundaries.</returns>
    /// <exception cref="NotSupportedException">The source cannot seek.</exception>
    ValueTask<long> SeekAsync(long frameIndex, CancellationToken cancellationToken = default);
}
