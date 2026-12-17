// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Records forwarded coordinated seeks without adding a second gate or a native playback dependency.</summary>
internal sealed class MediaTrackSelectionProbeTestDecoder : IDecodedMediaDecoder
{
    private readonly List<DecodedMediaSeekRequest> _seeks = [];

    /// <summary>The original seek objects forwarded to this decoder, in call order.</summary>
    internal IReadOnlyList<DecodedMediaSeekRequest> Seeks => _seeks;

    /// <summary>The original cancellation token supplied with the most recent forwarded seek.</summary>
    internal CancellationToken LastSeekToken { get; private set; }

    /// <summary>Counts actual ownership releases independently of probe seek cancellation.</summary>
    internal int DisposeCalls { get; private set; }

    /// <inheritdoc />
    public DecodedMediaDescription Description { get; } = new(
        [
            new DecodedMediaTrack("video-original", DecodedMediaKind.Video, "fixture-rgba", true,
                Video: new DecodedVideoFormat(16, 16, 16, 16)),
            new DecodedMediaTrack("video-alternate", DecodedMediaKind.Video, "fixture-rgba", true,
                Video: new DecodedVideoFormat(32, 16, 32, 16)),
            new DecodedMediaTrack("audio-original", DecodedMediaKind.Audio, "fixture-pcm", true,
                Audio: new DecodedAudioFormat(8000, 1)),
            new DecodedMediaTrack("audio-alternate", DecodedMediaKind.Audio, "fixture-pcm", true,
                Audio: new DecodedAudioFormat(16000, 2))
        ],
        TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3), DecodedMediaSeekKind.Replay);

    /// <inheritdoc />
    public DecodedMediaTrackSelection Selection { get; private set; } = new("video-original", "audio-original");

    /// <inheritdoc />
    /// <summary>
    ///     Validates a live, uncanceled seek selecting at least one declared same-kind track, then records the request
    ///     and token and adopts its selection.
    /// </summary>
    /// <param name="request">The original coordinated seek request to retain without copying.</param>
    /// <param name="cancellationToken">The token checked before recording the seek.</param>
    /// <returns>The requested position with the adopted selection.</returns>
    public ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(DisposeCalls != 0, this);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var (id, kind) in new[]
                 {
                     (request.Selection.VideoTrackId, DecodedMediaKind.Video),
                     (request.Selection.AudioTrackId, DecodedMediaKind.Audio)
                 })
        {
            if (id is not null && !Description.Tracks.Any(track => track.Id == id && track.Kind == kind))
            {
                throw new ArgumentException("The seek does not identify a declared same-kind track.", nameof(request));
            }
        }

        if (request.Selection.VideoTrackId is null && request.Selection.AudioTrackId is null)
        {
            throw new ArgumentException("A selected track is required.", nameof(request));
        }

        _seeks.Add(request);
        LastSeekToken = cancellationToken;
        Selection = request.Selection;
        return ValueTask.FromResult(new DecodedMediaPosition(request.Position, Selection));
    }

    /// <inheritdoc />
    /// <summary>Rejects video reads because this fixture observes seeks without producing samples.</summary>
    /// <param name="cancellationToken">The unused sample-request token.</param>
    /// <returns>No frame; the method throws synchronously.</returns>
    /// <exception cref="NotSupportedException">The fixture cannot produce video.</exception>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The seek fixture does not produce video samples.");
    }

    /// <inheritdoc />
    /// <summary>Rejects audio reads without writing samples because this fixture only observes seeks.</summary>
    /// <param name="samples">The unused output buffer.</param>
    /// <param name="cancellationToken">The unused sample-request token.</param>
    /// <returns>No read result; the method throws synchronously.</returns>
    /// <exception cref="NotSupportedException">The fixture cannot produce audio.</exception>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The seek fixture does not produce audio samples.");
    }

    /// <inheritdoc />
    /// <summary>Counts every disposal call so later seeks reject the retired fixture and tests can observe duplicate releases.</summary>
    /// <returns>An already completed disposal operation.</returns>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        return ValueTask.CompletedTask;
    }
}
