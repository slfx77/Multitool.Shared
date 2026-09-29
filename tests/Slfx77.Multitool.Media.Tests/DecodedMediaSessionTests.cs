using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises sample ownership, cancellation, coordinated alignment and bounded decoding.</summary>
public sealed class DecodedMediaSessionTests
{
    /// <summary>Returning another borrowed frame cannot overwrite a previously retained native-playback sample.</summary>
    [Fact]
    public async Task VideoSamplesRetainIndependentPixelsAndActualDurations()
    {
        var decoder = new DecodedMediaTestDecoder();
        await using var session = new DecodedMediaSession(decoder);
        await using var first =
            Assert.IsType<DecodedVideoSample>(await session.ReadVideoAsync(TestContext.Current.CancellationToken));
        await using var second =
            Assert.IsType<DecodedVideoSample>(await session.ReadVideoAsync(TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 1, 2, 3, 255 }, first.Image.Pixels.ToArray());
        Assert.Equal(new byte[] { 2, 2, 3, 255 }, second.Image.Pixels.ToArray());
        Assert.Equal(TimeSpan.FromMilliseconds(75), first.Duration);
        Assert.Equal(TimeSpan.FromMilliseconds(3075), first.Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(3150), second.Timestamp);
        Assert.Equal(1, decoder.MaximumConcurrentCalls);
    }

    /// <summary>Full retained capacity waits without decoding and an explicit seek cancels the obsolete waiter.</summary>
    [Fact]
    public async Task SeekCancelsCapacityWaitWithoutReusingHeldSamples()
    {
        var decoder = new DecodedMediaTestDecoder();
        await using var session = new DecodedMediaSession(decoder,
            new DecodedMediaSessionLimits { MaximumRetainedVideoSamples = 1 });
        await using var held =
            Assert.IsType<DecodedVideoSample>(await session.ReadVideoAsync(TestContext.Current.CancellationToken));
        var waiting = session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask();
        Assert.False(waiting.IsCompleted);
        Assert.Equal(1, decoder.VideoReads);
        var actual = await session.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(5), session.Selection),
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Assert.Equal(1, actual.Generation);
        Assert.Equal(0, held.Generation);
        Assert.Equal((byte)1, held.Image.Pixels.Span[0]);
        await held.DisposeAsync();
        await using var next =
            Assert.IsType<DecodedVideoSample>(await session.ReadVideoAsync(TestContext.Current.CancellationToken));
        Assert.Equal(actual.Generation, next.Generation);
    }

    /// <summary>Shutdown cancels waiters but retains input ownership until the native caller releases its sample.</summary>
    [Fact]
    public async Task RetirementWaitsForLastCopiedSampleAndIsRepeatable()
    {
        var decoder = new DecodedMediaTestDecoder();
        var session = new DecodedMediaSession(decoder,
            new DecodedMediaSessionLimits { MaximumRetainedVideoSamples = 1 });
        var held = Assert.IsType<DecodedVideoSample>(
            await session.ReadVideoAsync(TestContext.Current.CancellationToken));
        try
        {
            var waiting = session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask();
            var retirement = session.DisposeAsync().AsTask();
            Assert.Same(retirement, session.DisposeAsync().AsTask());
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            Assert.False(retirement.IsCompleted);
            Assert.Equal(0, decoder.Disposals);
            Assert.Equal((byte)1, held.Image.Pixels.Span[0]);
            await held.DisposeAsync();
            await retirement.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(1, decoder.Disposals);
            Assert.False(decoder.DisposedDuringOperation);
        }
        finally
        {
            await held.DisposeAsync();
            await session.DisposeAsync();
        }
    }

    /// <summary>A decoder ignoring cancellation cannot publish the first seek after a newer target is accepted.</summary>
    [Fact]
    public async Task OverlappingSeeksSerializeAndRejectObsoleteAlignment()
    {
        var started = NewSignal();
        var release = NewSignal();
        var decoder = new DecodedMediaTestDecoder
        {
            Seek = async (request, _) =>
            {
                if (request.Position == TimeSpan.FromSeconds(4))
                {
                    started.TrySetResult();
                    await release.Task;
                }

                return new DecodedMediaPosition(request.Position, request.Selection);
            }
        };
        await using var session = new DecodedMediaSession(decoder);
        var first = session.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(4), session.Selection),
            TestContext.Current.CancellationToken).AsTask();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var second = session.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(8), session.Selection),
                TestContext.Current.CancellationToken).AsTask();
            Assert.False(second.IsCompleted);
            Assert.Equal(2, session.Generation);
            release.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
            var result = await second;
            Assert.Equal(TimeSpan.FromSeconds(8), result.Position);
            Assert.Equal(2, result.Generation);
            Assert.Equal(1, decoder.MaximumConcurrentCalls);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    /// <summary>A borrowed frame completed after seek cancellation never becomes a retained sample.</summary>
    [Fact]
    public async Task SeekDiscardsDecodeCompletedByAnObsoleteGeneration()
    {
        var started = NewSignal();
        var release = NewSignal();
        var decoder = new DecodedMediaTestDecoder
        {
            VideoRead = async _ =>
            {
                started.TrySetResult();
                await release.Task;
                return new VideoFrame(new DecodedImage(1, 1, new byte[] { 9, 8, 7, 255 }),
                    TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(80));
            }
        };
        await using var session = new DecodedMediaSession(decoder);
        var stale = session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var seek = session.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(7), session.Selection),
                TestContext.Current.CancellationToken).AsTask();
            Assert.False(seek.IsCompleted);
            release.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stale);
            Assert.Equal(TimeSpan.FromSeconds(7), (await seek).Position);
            Assert.Equal(1, decoder.MaximumConcurrentCalls);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    /// <summary>Audio timing uses complete frame endpoints and retained samples survive subsequent reads.</summary>
    [Fact]
    public async Task AudioSamplesPreserveIntegerPositionsAndNonzeroTimelineOrigin()
    {
        var decoder = new DecodedMediaTestDecoder();
        await using var session = new DecodedMediaSession(decoder);
        await using var first =
            Assert.IsType<DecodedAudioSample>(await session.ReadAudioAsync(3, TestContext.Current.CancellationToken));
        await using var second =
            Assert.IsType<DecodedAudioSample>(await session.ReadAudioAsync(2, TestContext.Current.CancellationToken));
        Assert.Equal(101, first.StartFrame);
        Assert.Equal(104, second.StartFrame);
        Assert.Equal(3, first.FrameCount);
        Assert.Equal(6, first.Samples.Length);
        Assert.Equal(2, first.Channels);
        Assert.Equal(44100, first.SampleRate);
        Assert.Equal(TimeSpan.FromSeconds(3) + MediaSampleTime.FromFrames(101, 44100), first.Timestamp);
        Assert.Equal(MediaSampleTime.FromFrames(104, 44100) - MediaSampleTime.FromFrames(101, 44100), first.Duration);
        Assert.Equal(first.Timestamp + first.Duration, second.Timestamp);
        Assert.All(first.Samples.ToArray(), sample => Assert.Equal(0.1f, sample));
        Assert.All(second.Samples.ToArray(), sample => Assert.Equal(0.2f, sample));
    }

    /// <summary>A failed coordinated seek cannot expose mismatched track state and a subsequent seek repairs alignment.</summary>
    [Fact]
    public async Task FailedSeekRejectsReadsUntilSuccessfulRealignment()
    {
        var decoder = new DecodedMediaTestDecoder
        {
            Seek = (request, _) => request.Position == TimeSpan.FromSeconds(4)
                ? ValueTask.FromException<DecodedMediaPosition>(new InvalidDataException("Failed preroll."))
                : ValueTask.FromResult(new DecodedMediaPosition(request.Position, request.Selection))
        };
        await using var session = new DecodedMediaSession(decoder);
        await Assert.ThrowsAsync<InvalidDataException>(() => session.SeekAsync(
            new DecodedMediaSeekRequest(TimeSpan.FromSeconds(4), session.Selection),
            TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            session.ReadAudioAsync(3, TestContext.Current.CancellationToken).AsTask());
        var result = await session.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(5), session.Selection),
            TestContext.Current.CancellationToken);
        await using var sample =
            Assert.IsType<DecodedVideoSample>(await session.ReadVideoAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, result.Generation);
        Assert.Equal(result.Generation, sample.Generation);
    }

    /// <summary>Malformed video and PCM results fail explicitly without consuming retained capacity.</summary>
    [Fact]
    public async Task InvalidSampleShapesReleaseCapacityAndRemainErrors()
    {
        var decoder = new DecodedMediaTestDecoder
        {
            VideoRead = _ => ValueTask.FromResult<VideoFrame?>(new VideoFrame(new DecodedImage(2, 1, new byte[8]),
                TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(1))),
            AudioRead = (_, _) => ValueTask.FromResult(new DecodedAudioReadResult(0, 4, TimeSpan.FromSeconds(3)))
        };
        await using var session = new DecodedMediaSession(decoder,
            new DecodedMediaSessionLimits { MaximumRetainedAudioSamples = 1, MaximumRetainedVideoSamples = 1 });
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            session.ReadAudioAsync(3, TestContext.Current.CancellationToken).AsTask());
        decoder.VideoRead = null;
        decoder.AudioRead = null;
        await using var video =
            Assert.IsType<DecodedVideoSample>(await session.ReadVideoAsync(TestContext.Current.CancellationToken));
        await using var audio =
            Assert.IsType<DecodedAudioSample>(await session.ReadAudioAsync(3, TestContext.Current.CancellationToken));
    }

    /// <summary>Unsupported audio retains its identity and reason without being mistaken for a decodable selected stream.</summary>
    [Fact]
    public async Task UnsupportedTrackMetadataSurvivesAndCannotBeSelected()
    {
        var decoder = new DecodedMediaTestDecoder();
        decoder.Description = decoder.Description with
        {
            Tracks =
            [
                decoder.Description.Tracks[0], decoder.Description.Tracks[1] with
                {
                    IsSupported = false, UnsupportedReason = "Revision has no audio decoder.", Audio = null
                }
            ]
        };
        decoder.Selection = new DecodedMediaTrackSelection("video", null);
        await using var session = new DecodedMediaSession(decoder);
        Assert.False(session.Description.Tracks[1].IsSupported);
        Assert.Equal("Revision has no audio decoder.", session.Description.Tracks[1].UnsupportedReason);
        Assert.Null(await session.ReadAudioAsync(3, TestContext.Current.CancellationToken));
        Assert.Equal(0, decoder.AudioReads);
        await Assert.ThrowsAsync<ArgumentException>(() => session.SeekAsync(new DecodedMediaSeekRequest(
                TimeSpan.FromSeconds(3), new DecodedMediaTrackSelection("video", "audio")),
            TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, session.Generation);
    }

    /// <summary>Admission rejects ambiguous occurrence identities before taking decoder ownership.</summary>
    [Fact]
    public async Task DuplicateTrackIdentityDoesNotTransferDecoderOwnership()
    {
        await using var decoder = new DecodedMediaTestDecoder();
        decoder.Description = decoder.Description with
        {
            Tracks = [decoder.Description.Tracks[0], decoder.Description.Tracks[0]]
        };
        Assert.Throws<ArgumentException>(() => new DecodedMediaSession(decoder));
        Assert.Equal(0, decoder.Disposals);
    }

    /// <summary>Contradictory display scaling cannot silently stretch the same decoded canvas twice.</summary>
    [Fact]
    public async Task ConflictingPixelAspectDoesNotTransferDecoderOwnership()
    {
        await using var decoder = new DecodedMediaTestDecoder();
        decoder.Description = decoder.Description with
        {
            Tracks =
            [
                decoder.Description.Tracks[0] with
                {
                    Video = new DecodedVideoFormat(1, 1, 2, 1, (1, 1))
                },
                decoder.Description.Tracks[1]
            ]
        };
        Assert.Throws<ArgumentException>(() => new DecodedMediaSession(decoder));
        Assert.Equal(0, decoder.Disposals);
    }

    /// <summary>Known unsupported seeking and oversized sample requests fail before decoder work starts.</summary>
    [Fact]
    public async Task CapabilityAndSizeLimitsAreEnforcedBeforeDecoding()
    {
        var decoder = new DecodedMediaTestDecoder();
        decoder.Description = decoder.Description with { SeekKind = DecodedMediaSeekKind.None };
        await using var session = new DecodedMediaSession(decoder,
            new DecodedMediaSessionLimits { MaximumAudioFrames = 8, MaximumAudioSampleBytes = 16 });
        await Assert.ThrowsAsync<NotSupportedException>(() => session.SeekAsync(
            new DecodedMediaSeekRequest(TimeSpan.FromSeconds(3), session.Selection),
            TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            session.ReadAudioAsync(9, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            session.ReadAudioAsync(3, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, decoder.AudioReads);
        await using var admitted =
            Assert.IsType<DecodedAudioSample>(await session.ReadAudioAsync(2, TestContext.Current.CancellationToken));
    }

    /// <summary>Source disposal waits even when an obsolete decoder read ignores its cancellation token.</summary>
    [Fact]
    public async Task RetirementDrainsDecoderCallBeforeReleasingInput()
    {
        var started = NewSignal();
        var release = NewSignal();
        var decoder = new DecodedMediaTestDecoder
        {
            VideoRead = async _ =>
            {
                started.TrySetResult();
                await release.Task;
                return null;
            }
        };
        var session = new DecodedMediaSession(decoder);
        var read = session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var retirement = session.DisposeAsync().AsTask();
            Assert.False(retirement.IsCompleted);
            Assert.Equal(0, decoder.Disposals);
            release.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
            await retirement.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(1, decoder.Disposals);
            Assert.False(decoder.DisposedDuringOperation);
        }
        finally
        {
            release.TrySetResult();
            await session.DisposeAsync();
        }
    }

    /// <summary>Creates a deterministic asynchronous test barrier without sleeping or polling.</summary>
    private static TaskCompletionSource NewSignal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
