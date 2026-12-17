using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks composition of independently owned same-clock video and PCM without another playback clock.</summary>
public sealed class CombinedDecodedMediaDecoderTests
{
    /// <summary>Different nonzero source starts retain their complete extents, geometry and actual sample times.</summary>
    [Fact]
    public async Task NonzeroOriginsPreserveOffsetsAndCompleteExtent()
    {
        var video = Video(TimeSpan.FromMilliseconds(3938), TimeSpan.FromSeconds(1));
        var audio = Audio(TimeSpan.FromMilliseconds(3990), TimeSpan.FromMilliseconds(1050));
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        Assert.Equal(TimeSpan.FromMilliseconds(3938), decoder.Description.TimelineOrigin);
        Assert.Equal(TimeSpan.FromMilliseconds(1102), decoder.Description.Duration);
        Assert.Equal(new[] { "video", "audio" }, decoder.Description.Tracks.Select(track => track.Id));
        Assert.Equal(TimeSpan.FromMilliseconds(3938),
            (await decoder.ReadVideoAsync(TestContext.Current.CancellationToken))!.Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(3990),
            (await decoder.ReadAudioAsync(new float[2], TestContext.Current.CancellationToken)).Timestamp);
    }

    /// <summary>An unknown sibling endpoint cannot become a fabricated complete presentation duration.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnknownEndpointRemainsUnknown(bool audioUnknown)
    {
        var video = Video(TimeSpan.FromSeconds(-2), audioUnknown ? TimeSpan.FromSeconds(7) : null);
        var audio = Audio(TimeSpan.FromSeconds(1), audioUnknown ? null : TimeSpan.FromSeconds(3));
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        Assert.Equal(TimeSpan.FromSeconds(-2), decoder.Description.TimelineOrigin);
        Assert.Null(decoder.Description.Duration);
    }

    /// <summary>The combined advertised seek method never exceeds the weaker child implementation.</summary>
    [Theory]
    [InlineData(DecodedMediaSeekKind.Indexed, DecodedMediaSeekKind.Indexed, DecodedMediaSeekKind.Indexed)]
    [InlineData(DecodedMediaSeekKind.Replay, DecodedMediaSeekKind.Indexed, DecodedMediaSeekKind.Replay)]
    [InlineData(DecodedMediaSeekKind.Indexed, DecodedMediaSeekKind.Replay, DecodedMediaSeekKind.Replay)]
    [InlineData(DecodedMediaSeekKind.None, DecodedMediaSeekKind.Indexed, DecodedMediaSeekKind.None)]
    public async Task SeekCapabilityIsConservative(DecodedMediaSeekKind videoKind, DecodedMediaSeekKind audioKind,
        DecodedMediaSeekKind expected)
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(2), videoKind);
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(2), audioKind);
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        Assert.Equal(expected, decoder.Description.SeekKind);
        if (expected == DecodedMediaSeekKind.None)
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => decoder.SeekAsync(
                new DecodedMediaSeekRequest(TimeSpan.Zero, decoder.Selection),
                TestContext.Current.CancellationToken).AsTask());
            Assert.Empty(video.Seeks);
            Assert.Empty(audio.Seeks);
        }
    }

    /// <summary>Real 48 kHz PCM frame rounding anchors video once and preserves its covering variable-duration frame.</summary>
    [Fact]
    public async Task PcmActualFrameAnchorsCoveringVideoWithoutRepeatedRounding()
    {
        var origin = TimeSpan.FromMilliseconds(3938);
        using var stream = new PcmWaveTestStream(new byte[] { 0, 64, 128, 192, 255, 128 });
        var source = new PcmStreamAudioSource(stream, 48000, 1, PcmSampleEncoding.Unsigned8, 6, true);
        var audio = new PcmDecodedMediaDecoder(source, "audio", "pcm.u8", origin);
        var image = new DecodedImage(1, 1, new byte[] { 10, 20, 30, 255 });
        var video = Video(origin, TimeSpan.FromSeconds(1));
        video.Video = _ => ValueTask.FromResult<VideoFrame?>(
            new VideoFrame(image, origin, TimeSpan.FromTicks(700)));
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        var result = await decoder.SeekAsync(
            new DecodedMediaSeekRequest(origin + TimeSpan.FromTicks(417), decoder.Selection),
            TestContext.Current.CancellationToken);
        Assert.Equal(origin + TimeSpan.FromTicks(416), result.Position);
        Assert.Equal(result.Position, Assert.Single(video.Seeks).Position);
        var frame = Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
        Assert.Same(image, frame.Image);
        Assert.Equal(origin, frame.Timestamp);
        Assert.Equal(TimeSpan.FromTicks(700), frame.Duration);
        var samples = new float[1];
        var read = await decoder.ReadAudioAsync(samples, TestContext.Current.CancellationToken);
        Assert.Equal(new DecodedAudioReadResult(2, 1, result.Position), read);
        Assert.Equal(0f, samples[0]);
    }

    /// <summary>Audio's later start and earlier EOF do not skip a video's leading or trailing presentation.</summary>
    [Theory]
    [InlineData(2, 3)]
    [InlineData(6, 5)]
    [InlineData(7, 5)]
    public async Task AudioExtentClampingPreservesVideoTimeline(int targetSeconds, int audioSeconds)
    {
        var video = Video(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(7));
        var audio = Audio(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(2));
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        var target = TimeSpan.FromSeconds(targetSeconds);
        var actual = await decoder.SeekAsync(new DecodedMediaSeekRequest(target, decoder.Selection),
            TestContext.Current.CancellationToken);
        Assert.Equal(target, actual.Position);
        Assert.Equal(target, Assert.Single(video.Seeks).Position);
        Assert.Equal(TimeSpan.FromSeconds(audioSeconds), Assert.Single(audio.Seeks).Position);
    }

    /// <summary>A later video start can retain its future first frame while earlier audio remains the common anchor.</summary>
    [Fact]
    public async Task VideoLeadingGapDoesNotDiscardEarlierAudio()
    {
        var video = Video(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(2));
        var audio = Audio(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5));
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        var target = TimeSpan.FromSeconds(4);
        Assert.Equal(target, (await decoder.SeekAsync(new DecodedMediaSeekRequest(target, decoder.Selection),
            TestContext.Current.CancellationToken)).Position);
        Assert.Equal(TimeSpan.FromSeconds(5), Assert.Single(video.Seeks).Position);
        Assert.Equal(target, Assert.Single(audio.Seeks).Position);
    }

    /// <summary>Disabling a kind leaves its fixed-selection child untouched and re-enabling it performs alignment.</summary>
    [Fact]
    public async Task DisabledKindsDoNotReadOrSeekTheirChild()
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        var initial = decoder.Selection;
        await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(1),
            new DecodedMediaTrackSelection("video", null)), TestContext.Current.CancellationToken);
        Assert.Equal(0, (await decoder.ReadAudioAsync(new float[2],
            TestContext.Current.CancellationToken)).FrameCount);
        Assert.Empty(audio.Seeks);
        Assert.Equal(0, audio.AudioReads);
        await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(2),
            new DecodedMediaTrackSelection(null, "audio")), TestContext.Current.CancellationToken);
        Assert.Null(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
        Assert.Single(video.Seeks);
        Assert.Equal(0, video.VideoReads);
        await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(3), initial),
            TestContext.Current.CancellationToken);
        Assert.Equal(initial, decoder.Selection);
        Assert.Equal(2, video.Seeks.Count);
        Assert.Equal(2, audio.Seeks.Count);
    }

    /// <summary>Invalid occurrence IDs and kinds fail before either child cursor or the committed selection changes.</summary>
    [Fact]
    public async Task InvalidSelectionDoesNotMutateChildren()
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(2));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(2));
        audio.Description = audio.Description with
        {
            Tracks = audio.Description.Tracks.Concat(
            [
                new DecodedMediaTrack("unsupported", DecodedMediaKind.Audio, "unknown-revision", false,
                    "This revision is not implemented.", 7, Language: "en-US")
            ]).ToArray()
        };
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        Assert.False(decoder.Description.Tracks.Single(track => track.Id == "unsupported").IsSupported);
        Assert.Equal(7, decoder.Description.Tracks.Single(track => track.Id == "unsupported").NativeIndex);
        var initial = decoder.Selection;
        foreach (var selection in new[]
                 {
                     new DecodedMediaTrackSelection(null, null),
                     new DecodedMediaTrackSelection("audio", "video"),
                     new DecodedMediaTrackSelection("missing", "audio"),
                     new DecodedMediaTrackSelection("video", "unsupported")
                 })
        {
            await Assert.ThrowsAsync<ArgumentException>(() => decoder.SeekAsync(
                new DecodedMediaSeekRequest(TimeSpan.FromSeconds(1), selection),
                TestContext.Current.CancellationToken).AsTask());
        }

        Assert.Equal(initial, decoder.Selection);
        Assert.Empty(video.Seeks);
        Assert.Empty(audio.Seeks);
        Assert.NotNull(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A second-child failure retains the previous selection and prevents exposing half-repositioned samples.</summary>
    [Fact]
    public async Task PartialSeekFailureRequiresCompleteRecovery()
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        video.Description = video.Description with
        {
            Tracks = video.Description.Tracks.Concat(
                [video.Description.Tracks[0] with { Id = "alternate-video" }]).ToArray()
        };
        var failure = new IOException("Expected video preroll failure.");
        video.Seek = (_, _) => ValueTask.FromException<DecodedMediaPosition>(failure);
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        var initial = decoder.Selection;
        var actualFailure = await Assert.ThrowsAsync<IOException>(() => decoder.SeekAsync(
            new DecodedMediaSeekRequest(TimeSpan.FromSeconds(2),
                new DecodedMediaTrackSelection("alternate-video", "audio")),
            TestContext.Current.CancellationToken).AsTask());
        Assert.Same(failure, actualFailure);
        Assert.Equal(TimeSpan.FromSeconds(2), audio.Position);
        Assert.Equal(initial, decoder.Selection);
        await AssertReadsBlockedAsync(decoder);
        video.Seek = null;
        await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(3), initial),
            TestContext.Current.CancellationToken);
        Assert.NotNull(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
        Assert.Equal(TimeSpan.FromSeconds(3), audio.Position);
    }

    /// <summary>A child that cannot reach the established anchor fails explicitly instead of applying a hidden tolerance.</summary>
    [Fact]
    public async Task UnexpectedActualPositionFailsClosed()
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        video.Seek = (request, _) => ValueTask.FromResult(
            new DecodedMediaPosition(request.Position - TimeSpan.FromTicks(1), request.Selection));
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.SeekAsync(
            new DecodedMediaSeekRequest(TimeSpan.FromSeconds(2), decoder.Selection),
            TestContext.Current.CancellationToken).AsTask());
        await AssertReadsBlockedAsync(decoder);
    }

    /// <summary>Cancellation observed after a mutating child returns cannot publish a new selection or permit reads.</summary>
    [Fact]
    public async Task CancellationAfterChildMutationRequiresRecovery()
    {
        using var cancellation = new CancellationTokenSource();
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        audio.Seek = (request, _) =>
        {
            cancellation.Cancel();
            return ValueTask.FromResult(new DecodedMediaPosition(request.Position, request.Selection));
        };
        await using var decoder = new CombinedDecodedMediaDecoder(video, audio);
        var initial = decoder.Selection;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => decoder.SeekAsync(
            new DecodedMediaSeekRequest(TimeSpan.FromSeconds(2), new DecodedMediaTrackSelection(null, "audio")),
            cancellation.Token).AsTask());
        Assert.Equal(initial, decoder.Selection);
        Assert.Empty(video.Seeks);
        await AssertReadsBlockedAsync(decoder);
        audio.Seek = null;
        await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(3), initial),
            TestContext.Current.CancellationToken);
        Assert.NotNull(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>The existing session drains a cancellation-ignoring child before aligning a replacement generation.</summary>
    [Fact]
    public async Task SessionCancelsObsoleteCompositionBeforePublishingReplacement()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        audio.Seek = async (request, _) =>
        {
            if (request.Position == TimeSpan.FromSeconds(1))
            {
                started.TrySetResult();
                await release.Task;
            }

            return new DecodedMediaPosition(request.Position, request.Selection);
        };
        await using var session = new DecodedMediaSession(new CombinedDecodedMediaDecoder(video, audio));
        var first = session.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(1), session.Selection),
            TestContext.Current.CancellationToken).AsTask();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var second = session.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(2), session.Selection),
                TestContext.Current.CancellationToken).AsTask();
            Assert.False(second.IsCompleted);
            Assert.Empty(video.Seeks);
            release.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
            Assert.Equal(TimeSpan.FromSeconds(2), (await second).Position);
            Assert.Equal(TimeSpan.FromSeconds(2), Assert.Single(video.Seeks).Position);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    /// <summary>Constructor rejection leaves exclusive source ownership with the caller for every invalid shape.</summary>
    [Fact]
    public async Task ConstructorRejectsAmbiguousMetadataAndOwnershipWithoutDisposal()
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var lease = new DecodedMediaProviderTestLifetime();
        Assert.Throws<ArgumentException>(() => new CombinedDecodedMediaDecoder(video, video));
        Assert.Throws<ArgumentException>(() => new CombinedDecodedMediaDecoder(video, audio, video));
        Assert.Throws<ArgumentException>(() => new CombinedDecodedMediaDecoder(video, audio, lease, lease));
        var duplicateAudio = new CombinedMediaTestDecoder(DecodedMediaKind.Audio, "video", TimeSpan.Zero,
            TimeSpan.FromSeconds(1));
        Assert.Throws<ArgumentException>(() => new CombinedDecodedMediaDecoder(video, duplicateAudio));
        audio.Description = audio.Description with
        {
            Tracks =
            [
                new DecodedMediaTrack("audio", DecodedMediaKind.Audio, "pcm", true,
                    Audio: new DecodedAudioFormat(0, 1))
            ]
        };
        Assert.Throws<ArgumentException>(() => new CombinedDecodedMediaDecoder(video, audio));
        video.Description = video.Description with
        {
            Tracks = video.Description.Tracks.Concat(
            [
                new DecodedMediaTrack("hidden-audio", DecodedMediaKind.Audio, "pcm", true,
                    Audio: new DecodedAudioFormat(48000, 1))
            ]).ToArray()
        };
        Assert.Throws<ArgumentException>(() => new CombinedDecodedMediaDecoder(video, audio));
        Assert.Equal(0, video.Retirements);
        Assert.Equal(0, audio.Retirements);
        Assert.Equal(0, duplicateAudio.Retirements);
        Assert.Equal(0, lease.Attempts);
        await video.DisposeAsync();
        await audio.DisposeAsync();
        await duplicateAudio.DisposeAsync();
        await lease.DisposeAsync();
    }

    /// <summary>A failed sibling drains neither common prerequisites nor an already retired sibling on retry.</summary>
    [Fact]
    public async Task RetirementFailureRetainsPrerequisitesAndRetriesOnlyUnfinishedSibling()
    {
        var events = new List<string>();
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var failure = new IOException("Expected video retirement failure.");
        video.Retire = attempt =>
        {
            events.Add("video-" + attempt);
            if (attempt == 1)
            {
                throw failure;
            }
        };
        audio.Retire = attempt => events.Add("audio-" + attempt);
        var firstOwner = new DecodedMediaProviderTestLifetime(_ => events.Add("input"));
        var secondOwner = new DecodedMediaProviderTestLifetime(_ => events.Add("source"));
        var decoder = new CombinedDecodedMediaDecoder(video, audio, firstOwner, secondOwner);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => decoder.DisposeAsync().AsTask()));
        Assert.Equal(new[] { "video-1", "audio-1" }, events);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            decoder.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
        await decoder.DisposeAsync();
        Assert.Equal(new[] { "video-1", "audio-1", "video-2", "input", "source" }, events);
        await decoder.DisposeAsync();
        Assert.Equal(2, video.Retirements);
        Assert.Equal(1, audio.Retirements);
        Assert.Equal(1, firstOwner.Attempts);
        Assert.Equal(1, secondOwner.Attempts);
    }

    /// <summary>A failed prerequisite retains later owners and does not repeat successful child retirement.</summary>
    [Fact]
    public async Task PrerequisiteRetirementRetryPreservesOrder()
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var failure = new IOException("Expected input retirement failure.");
        var first = new DecodedMediaProviderTestLifetime(attempt =>
        {
            Assert.Equal(1, video.Retirements);
            Assert.Equal(1, audio.Retirements);
            if (attempt == 1)
            {
                throw failure;
            }
        });
        var last = new DecodedMediaProviderTestLifetime();
        var decoder = new CombinedDecodedMediaDecoder(video, audio, first, last);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => decoder.DisposeAsync().AsTask()));
        Assert.Equal(0, last.Attempts);
        await decoder.DisposeAsync();
        Assert.Equal(2, first.Attempts);
        Assert.Equal(1, last.Attempts);
        Assert.Equal(1, video.Retirements);
        Assert.Equal(1, audio.Retirements);
    }

    /// <summary>The established outer session retains both inputs while a caller still owns a copied video sample.</summary>
    [Fact]
    public async Task SessionRetainsBothChildrenUntilOutstandingSampleRetires()
    {
        var video = Video(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var audio = Audio(TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var lease = new DecodedMediaProviderTestLifetime();
        var session = new DecodedMediaSession(new CombinedDecodedMediaDecoder(video, audio, lease));
        var sample = Assert.IsType<DecodedVideoSample>(await session.ReadVideoAsync(
            TestContext.Current.CancellationToken));
        var retirement = session.DisposeAsync().AsTask();
        try
        {
            Assert.False(retirement.IsCompleted);
            Assert.Equal(0, video.Retirements);
            Assert.Equal(0, audio.Retirements);
            Assert.Equal(0, lease.Attempts);
        }
        finally
        {
            await sample.DisposeAsync();
            await retirement.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        Assert.Equal(1, video.Retirements);
        Assert.Equal(1, audio.Retirements);
        Assert.Equal(1, lease.Attempts);
    }

    /// <summary>Creates a supported video-only decoder with explicit source timing and seek implementation.</summary>
    private static CombinedMediaTestDecoder Video(TimeSpan origin, TimeSpan? duration,
        DecodedMediaSeekKind seekKind = DecodedMediaSeekKind.Indexed)
    {
        return new CombinedMediaTestDecoder(DecodedMediaKind.Video, "video", origin, duration, seekKind);
    }

    /// <summary>Creates a supported audio-only decoder with explicit source timing and seek implementation.</summary>
    private static CombinedMediaTestDecoder Audio(TimeSpan origin, TimeSpan? duration,
        DecodedMediaSeekKind seekKind = DecodedMediaSeekKind.Indexed)
    {
        return new CombinedMediaTestDecoder(DecodedMediaKind.Audio, "audio", origin, duration, seekKind);
    }

    /// <summary>Verifies neither media kind can expose samples while coordinated child positions are incomplete.</summary>
    private static async Task AssertReadsBlockedAsync(CombinedDecodedMediaDecoder decoder)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            decoder.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            decoder.ReadAudioAsync(new float[2], TestContext.Current.CancellationToken).AsTask());
    }
}
