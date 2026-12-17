using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>A mutable-buffer adapter with controllable operations and observable serialized lifetime.</summary>
internal sealed class DecodedMediaTestDecoder : IDecodedMediaDecoder
{
    private readonly byte[] _pixels = [0, 2, 3, 255];
    private int _active;
    private long _audioFrame = 101;

    /// <summary>Creates supported video and stereo PCM on a nonzero source timeline.</summary>
    internal DecodedMediaTestDecoder()
    {
        Description = new DecodedMediaDescription(
            [
                new DecodedMediaTrack("video", DecodedMediaKind.Video, "fixture-rgba", true,
                    Video: new DecodedVideoFormat(1, 1, 1, 1)),
                new DecodedMediaTrack("audio", DecodedMediaKind.Audio, "fixture-pcm", true,
                    Audio: new DecodedAudioFormat(44100, 2))
            ],
            TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10), DecodedMediaSeekKind.Replay);
        Selection = new DecodedMediaTrackSelection("video", "audio");
    }

    /// <summary>Optional deliberately delayed or malformed borrowed-video producer.</summary>
    internal Func<CancellationToken, ValueTask<VideoFrame?>>? VideoRead { get; set; }

    /// <summary>Optional deliberately malformed PCM producer.</summary>
    internal Func<Memory<float>, CancellationToken, ValueTask<DecodedAudioReadResult>>? AudioRead { get; set; }

    /// <summary>Optional controllable coordinated seek implementation.</summary>
    internal Func<DecodedMediaSeekRequest, CancellationToken, ValueTask<DecodedMediaPosition>>? Seek { get; set; }

    /// <summary>The number of decoder video calls.</summary>
    internal int VideoReads { get; private set; }

    /// <summary>The number of decoder audio calls.</summary>
    internal int AudioReads { get; private set; }

    /// <summary>The number of decoder disposal calls.</summary>
    internal int Disposals { get; private set; }

    /// <summary>The maximum observed simultaneous adapter operations.</summary>
    internal int MaximumConcurrentCalls { get; private set; }

    /// <summary>Whether decoder disposal raced an operation.</summary>
    internal bool DisposedDuringOperation { get; private set; }

    /// <summary>Metadata optionally replaced before the shared session is constructed.</summary>
    public DecodedMediaDescription Description { get; set; }

    /// <summary>Current adapter selection.</summary>
    public DecodedMediaTrackSelection Selection { get; set; }

    /// <summary>Returns the same mutable pixel storage on every default invocation.</summary>
    public async ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        Enter();
        try
        {
            VideoReads++;
            if (VideoRead is not null)
            {
                return await VideoRead(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            _pixels[0] = checked((byte)VideoReads);
            return new VideoFrame(new DecodedImage(1, 1, _pixels),
                Description.TimelineOrigin + TimeSpan.FromMilliseconds(VideoReads * 75), TimeSpan.FromMilliseconds(75));
        }
        finally
        {
            Interlocked.Decrement(ref _active);
        }
    }

    /// <summary>Fills only caller-owned storage and advances by the exact requested complete-frame count.</summary>
    public async ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        Enter();
        try
        {
            AudioReads++;
            if (AudioRead is not null)
            {
                return await AudioRead(samples, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            samples.Span.Fill(AudioReads / 10f);
            var start = _audioFrame;
            var count = samples.Length / 2;
            _audioFrame += count;
            return new DecodedAudioReadResult(start, count,
                Description.TimelineOrigin + MediaSampleTime.FromFrames(start, 44100));
        }
        finally
        {
            Interlocked.Decrement(ref _active);
        }
    }

    /// <summary>Returns controllable actual alignment and records successful selection.</summary>
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        Enter();
        try
        {
            var actual = Seek is null
                ? new DecodedMediaPosition(request.Position, request.Selection)
                : await Seek(request, cancellationToken);
            Selection = actual.Selection;
            return actual;
        }
        finally
        {
            Interlocked.Decrement(ref _active);
        }
    }

    /// <summary>Records exactly when retained decoder input would be released.</summary>
    public ValueTask DisposeAsync()
    {
        DisposedDuringOperation |= Volatile.Read(ref _active) != 0;
        Disposals++;
        return ValueTask.CompletedTask;
    }

    /// <summary>Observes concurrency without adding serialization to the adapter.</summary>
    private void Enter()
    {
        var active = Interlocked.Increment(ref _active);
        MaximumConcurrentCalls = Math.Max(MaximumConcurrentCalls, active);
    }
}
