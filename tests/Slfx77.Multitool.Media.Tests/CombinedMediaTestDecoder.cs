using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Provides one independently positioned media kind with controllable seek and retirement outcomes.</summary>
internal sealed class CombinedMediaTestDecoder : IDecodedMediaDecoder
{
    /// <summary>Creates one supported occurrence on an explicit source timeline.</summary>
    internal CombinedMediaTestDecoder(DecodedMediaKind kind, string id, TimeSpan origin, TimeSpan? duration,
        DecodedMediaSeekKind seekKind = DecodedMediaSeekKind.Indexed)
    {
        Description = new DecodedMediaDescription(
            [
                new DecodedMediaTrack(id, kind, "fixture", true,
                    Video: kind == DecodedMediaKind.Video ? new DecodedVideoFormat(1, 1, 1, 1) : null,
                    Audio: kind == DecodedMediaKind.Audio ? new DecodedAudioFormat(48000, 1) : null)
            ],
            origin, duration, seekKind);
        Selection = kind == DecodedMediaKind.Video
            ? new DecodedMediaTrackSelection(id, null)
            : new DecodedMediaTrackSelection(null, id);
        Position = origin;
    }

    /// <summary>The most recently aligned child source timestamp.</summary>
    internal TimeSpan Position { get; private set; }

    /// <summary>Every child seek request, including requests that subsequently fail.</summary>
    internal List<DecodedMediaSeekRequest> Seeks { get; } = [];

    /// <summary>Optional actual seek, failure or cancellation behavior.</summary>
    internal Func<DecodedMediaSeekRequest, CancellationToken, ValueTask<DecodedMediaPosition>>? Seek { get; set; }

    /// <summary>Optional source-frame producer for variable-duration and borrowed-buffer checks.</summary>
    internal Func<CancellationToken, ValueTask<VideoFrame?>>? Video { get; set; }

    /// <summary>Optional retryable retirement failure or event recorder.</summary>
    internal Action<int>? Retire { get; set; }

    /// <summary>The number of attempted video reads.</summary>
    internal int VideoReads { get; private set; }

    /// <summary>The number of attempted audio reads.</summary>
    internal int AudioReads { get; private set; }

    /// <summary>The number of explicit retirement attempts.</summary>
    internal int Retirements { get; private set; }

    /// <summary>Metadata can be made invalid before constructor-admission tests.</summary>
    public DecodedMediaDescription Description { get; set; }

    /// <summary>The last child selection successfully returned by its controllable seek.</summary>
    public DecodedMediaTrackSelection Selection { get; private set; }

    /// <summary>Returns a borrowed pixel with its current actual source position.</summary>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        VideoReads++;
        return Video is null
            ? ValueTask.FromResult<VideoFrame?>(new VideoFrame(new DecodedImage(1, 1, new byte[] { 1, 2, 3, 255 }),
                Position, TimeSpan.FromMilliseconds(75)))
            : Video(cancellationToken);
    }

    /// <summary>Fills one bounded caller buffer at the child's current source position.</summary>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AudioReads++;
        samples.Span.Fill(0.25f);
        return ValueTask.FromResult(new DecodedAudioReadResult(0, samples.Length, Position));
    }

    /// <summary>Records a request and commits only the controllable successful result.</summary>
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        Seeks.Add(request);
        var actual = Seek is null
            ? new DecodedMediaPosition(request.Position, request.Selection)
            : await Seek(request, cancellationToken);
        Position = actual.Position;
        Selection = actual.Selection;
        return actual;
    }

    /// <summary>Runs observable retryable retirement without hiding an injected failure.</summary>
    public ValueTask DisposeAsync()
    {
        Retirements++;
        Retire?.Invoke(Retirements);
        return ValueTask.CompletedTask;
    }
}
