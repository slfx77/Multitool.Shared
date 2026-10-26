using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Supplies bounded synthetic audio/video through the production decoded-session contract.</summary>
internal sealed class DecodedMediaProbeDecoder : IDecodedMediaDecoder
{
    private static readonly int[] FrameMilliseconds = [0, 100, 250, 500, 600, 750, 1000, 1100, 1250,
        1500, 1600, 1750, 2000, 2100, 2250, 2500, 2600, 2750, 3000];
    private readonly byte[] _pixels = new byte[64 * 48 * 4];
    private readonly ConcurrentQueue<(long Requested, long Actual, int VideoReads, int AudioReads)> _seeks = new();
    private readonly ConcurrentQueue<(long Start, int Count)> _firstAudioReads = new();
    private readonly bool _shortFirstAudioRead;
    private long _audioFrame;
    private int _videoFrame;
    private int _videoReads;
    private int _audioReads;
    private int _disposeCalls;
    private int _lateCalls;

    /// <summary>Creates two implemented synthetic tracks on a nonzero timeline with variable video frame durations.</summary>
    /// <param name="sampleRate">The PCM frame rate used for the startup comparison.</param>
    /// <param name="channels">The interleaved PCM channel count.</param>
    /// <param name="shortFirstAudioRead">Whether the first PCM packet after seeking to zero contains one frame.</param>
    public DecodedMediaProbeDecoder(int sampleRate = 48000, int channels = 1, bool shortFirstAudioRead = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        SampleRate = sampleRate;
        Channels = channels;
        _shortFirstAudioRead = shortFirstAudioRead;
        Description = new DecodedMediaDescription(
            [new DecodedMediaTrack("video", DecodedMediaKind.Video, "probe.rgba", true,
                Video: new DecodedVideoFormat(64, 48, 64, 48, (1, 1), (6, 1))),
             new DecodedMediaTrack("audio", DecodedMediaKind.Audio, "probe.f32", true,
                Audio: new DecodedAudioFormat(sampleRate, channels))],
            TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(3), DecodedMediaSeekKind.Indexed);
    }

    /// <summary>The immutable synthetic track metadata; the native player owns presentation scheduling.</summary>
    public DecodedMediaDescription Description { get; }
    /// <summary>The PCM frame rate used for exact sample timing.</summary>
    public int SampleRate { get; }
    /// <summary>The number of interleaved PCM channels.</summary>
    public int Channels { get; }
    /// <summary>The two selected tracks aligned together by every explicit seek.</summary>
    public DecodedMediaTrackSelection Selection { get; } = new("video", "audio");
    /// <summary>The number of decoded video requests, including EOF.</summary>
    public int VideoReads => Volatile.Read(ref _videoReads);
    /// <summary>The number of decoded PCM requests, including EOF.</summary>
    public int AudioReads => Volatile.Read(ref _audioReads);
    /// <summary>The number of coordinated decoder seeks observed from native playback.</summary>
    public int SeekCalls => _seeks.Count;
    /// <summary>The number of actual decoder retirement calls.</summary>
    public int DisposeCalls => Volatile.Read(ref _disposeCalls);
    /// <summary>The number of illegal decoder calls after retirement.</summary>
    public int LateCalls => Volatile.Read(ref _lateCalls);

    /// <summary>Reuses one RGBA array with changing colors and independently authored variable frame timing.</summary>
    /// <param name="cancellationToken">Cancels before decoding a bounded frame.</param>
    /// <returns>Borrowed pixels invalidated by any subsequent decoder call, or null at EOF.</returns>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        VerifyActive(cancellationToken);
        Interlocked.Increment(ref _videoReads);
        if (_videoFrame == FrameMilliseconds.Length - 1) return ValueTask.FromResult<VideoFrame?>(null);
        for (var index = 0; index < _pixels.Length; index += 4)
        {
            _pixels[index] = (byte)(_videoFrame % 3 == 0 ? 240 : 24);
            _pixels[index + 1] = (byte)(_videoFrame % 3 == 1 ? 240 : 24);
            _pixels[index + 2] = (byte)(_videoFrame % 3 == 2 ? 240 : 24);
            _pixels[index + 3] = 255;
        }
        var start = FrameMilliseconds[_videoFrame];
        var duration = FrameMilliseconds[_videoFrame + 1] - start;
        _videoFrame++;
        return ValueTask.FromResult<VideoFrame?>(new VideoFrame(new DecodedImage(64, 48, _pixels),
            Description.TimelineOrigin + TimeSpan.FromMilliseconds(start), TimeSpan.FromMilliseconds(duration)));
    }

    /// <summary>Writes bounded PCM and invalidates the previous borrowed video buffer to exercise session ownership.</summary>
    /// <param name="samples">The destination supplied by the production session.</param>
    /// <param name="cancellationToken">Cancels before generating samples.</param>
    /// <returns>Exact integer frame identity and timestamp, with zero count at EOF.</returns>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        VerifyActive(cancellationToken);
        Interlocked.Increment(ref _audioReads);
        Array.Fill(_pixels, (byte)0xA7);
        var start = _audioFrame;
        var count = (int)Math.Min((long)SampleRate * 3 - start, samples.Length / Channels);
        if (_shortFirstAudioRead && start == 0) count = Math.Min(count, 1);
        for (var index = 0; index < count; index++)
        {
            var value = 0.125f * (float)Math.Sin((start + index) * (2 * Math.PI * 440 / SampleRate));
            samples.Span.Slice(index * Channels, Channels).Fill(value);
        }
        if (AudioReads <= 8) _firstAudioReads.Enqueue((start, count));
        _audioFrame += count;
        return ValueTask.FromResult(new DecodedAudioReadResult(start, count,
            Description.TimelineOrigin + MediaSampleTime.FromFrames(start, SampleRate)));
    }

    /// <summary>Aligns both tracks to the video boundary preceding a native seek and records the actual result.</summary>
    /// <param name="request">The selected tracks and source-timeline position requested by the shared bridge.</param>
    /// <param name="cancellationToken">Cancels before changing either cursor.</param>
    /// <returns>The shared actual source position after both cursors have moved.</returns>
    public ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request, CancellationToken cancellationToken = default)
    {
        VerifyActive(cancellationToken);
        if (request.Selection != Selection) throw new NotSupportedException("The probe retains both synthetic tracks.");
        var elapsed = request.Position - Description.TimelineOrigin;
        if (elapsed < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(request));
        _videoFrame = 0;
        while (_videoFrame + 1 < FrameMilliseconds.Length &&
               TimeSpan.FromMilliseconds(FrameMilliseconds[_videoFrame + 1]) <= elapsed) _videoFrame++;
        var actual = TimeSpan.FromMilliseconds(FrameMilliseconds[_videoFrame]);
        _audioFrame = MediaSampleTime.ToFrame(actual, SampleRate);
        Array.Fill(_pixels, (byte)0xA7);
        _seeks.Enqueue((request.Position.Ticks, (Description.TimelineOrigin + actual).Ticks, VideoReads, AudioReads));
        return ValueTask.FromResult(new DecodedMediaPosition(Description.TimelineOrigin + actual, Selection));
    }

    /// <summary>Rejects future calls and invalidates the borrowed buffer when the production bridge releases its decoder.</summary>
    public ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _disposeCalls);
        Array.Fill(_pixels, (byte)0xDE);
        return ValueTask.CompletedTask;
    }

    /// <summary>Returns thread-safe observations without invoking any decoder or playback operation.</summary>
    /// <returns>Counts and exact requested/actual seek ticks for the evidence file.</returns>
    public JsonObject Snapshot()
    {
        var seeks = new JsonArray();
        foreach (var (requested, actual, videoReads, audioReads) in _seeks)
            seeks.Add(new JsonObject { ["requestedTicks"] = requested, ["actualTicks"] = actual,
                ["videoReadsBeforeSeek"] = videoReads, ["audioReadsBeforeSeek"] = audioReads });
        var firstAudioReads = new JsonArray();
        foreach (var (start, count) in _firstAudioReads)
            firstAudioReads.Add(new JsonObject { ["startFrame"] = start, ["frameCount"] = count,
                ["durationTicks"] = (MediaSampleTime.FromFrames(start + count, SampleRate) -
                    MediaSampleTime.FromFrames(start, SampleRate)).Ticks });
        return new JsonObject
        {
            ["sampleRate"] = SampleRate, ["channels"] = Channels,
            ["shortFirstAudioRead"] = _shortFirstAudioRead, ["firstAudioReads"] = firstAudioReads,
            ["videoReads"] = VideoReads, ["audioReads"] = AudioReads, ["disposeCalls"] = DisposeCalls,
            ["callsAfterDisposal"] = LateCalls, ["timelineOriginTicks"] = Description.TimelineOrigin.Ticks,
            ["durationTicks"] = Description.Duration!.Value.Ticks, ["seeks"] = seeks,
            ["borrowedVideoBufferBytes"] = _pixels.Length
        };
    }

    /// <summary>Checks the caller's cancellation and records any use after decoder retirement.</summary>
    /// <param name="cancellationToken">Cancellation supplied by the shared session.</param>
    private void VerifyActive(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (DisposeCalls == 0) return;
        Interlocked.Increment(ref _lateCalls);
        throw new ObjectDisposedException(nameof(DecodedMediaProbeDecoder));
    }
}
