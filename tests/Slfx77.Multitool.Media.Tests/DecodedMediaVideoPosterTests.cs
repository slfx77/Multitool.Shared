using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks independent decoded-session poster positioning, bounded pixels and borrowed lifetime.</summary>
public sealed class DecodedMediaVideoPosterTests
{
    /// <summary>The default offset is relative to origin; video-only actual alignment governs preroll independently of audio.</summary>
    [Theory]
    [InlineData(4, 400)]
    [InlineData(20, 1000)]
    public async Task SelectedVideoUsesOriginAndActualSeekWithoutReadingAudio(int durationSeconds,
        int offsetMilliseconds)
    {
        var origin = TimeSpan.FromSeconds(5);
        var description = Description(origin, TimeSpan.FromSeconds(durationSeconds), DecodedMediaSeekKind.Indexed);
        await using var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("video", "audio"))
            {
                ActualSeekPosition = origin + TimeSpan.FromMilliseconds(200)
            };
        session.AddVideo("video", origin, TimeSpan.FromMilliseconds(200));
        session.AddVideo("video", origin + TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(100));
        session.AddAudio("audio", origin, 1);

        var image = Assert.IsType<DecodedImage>(await DecodedMediaVideoPoster.ReadAsync(session, 16, 16,
            TestContext.Current.CancellationToken));

        var seek = Assert.Single(session.Seeks);
        Assert.Equal(origin + TimeSpan.FromMilliseconds(offsetMilliseconds), seek.Position);
        Assert.Equal(new DecodedMediaTrackSelection("video", null), seek.Selection);
        Assert.Equal(seek.Selection, session.Selection);
        Assert.Equal(2, session.Reads["video"]);
        Assert.False(session.Reads.ContainsKey("audio"));
        Assert.Equal(2, image.Width);
        Assert.Equal(1, image.Height);
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(1, session.MaximumLiveSamples);
        Assert.Equal(0, session.DisposeCalls);
    }

    /// <summary>Unknown duration or nonseekability reads the first frame covering or following origin without a seek.</summary>
    [Theory]
    [InlineData(true, DecodedMediaSeekKind.Indexed)]
    [InlineData(false, DecodedMediaSeekKind.None)]
    public async Task FirstFrameFallbackPreservesNegativeOrigin(bool unknownDuration, DecodedMediaSeekKind seekKind)
    {
        var origin = TimeSpan.FromSeconds(-3);
        var description = Description(origin, unknownDuration ? null : TimeSpan.FromSeconds(30), seekKind);
        await using var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("video", null));
        session.AddVideo("video", origin - TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
        session.AddVideo("video", origin - TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100));

        Assert.NotNull(await DecodedMediaVideoPoster.ReadAsync(session, 16, 16, TestContext.Current.CancellationToken));

        Assert.Empty(session.Seeks);
        Assert.Equal(2, session.Reads["video"]);
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(0, session.DisposeCalls);
        Assert.Equal(unknownDuration ? null : TimeSpan.FromSeconds(30), description.Duration);
    }

    /// <summary>
    ///     Display aspect is applied once, sample capacity is returned, and copied pixels survive mutable decoder
    ///     storage.
    /// </summary>
    [Fact]
    public async Task DisplayAspectCopiesOwnedPixelsAndReleasesSessionSampleCapacity()
    {
        byte[] pixels = [255, 0, 0, 255, 0, 255, 0, 128, 0, 0, 255, 255, 255, 255, 255, 255];
        var format = new DecodedVideoFormat(2, 2, 4, 2, (2, 1));
        var decoder = new DecodedMediaTestDecoder
        {
            Description = new DecodedMediaDescription(
                [new DecodedMediaTrack("video", DecodedMediaKind.Video, "rgba", true, Video: format)],
                TimeSpan.Zero, null, DecodedMediaSeekKind.None),
            Selection = new DecodedMediaTrackSelection("video", null),
            VideoRead = _ =>
                ValueTask.FromResult<VideoFrame?>(new VideoFrame(new DecodedImage(2, 2, pixels), TimeSpan.Zero,
                    TimeSpan.FromSeconds(1)))
        };
        await using var session =
            new DecodedMediaSession(decoder, new DecodedMediaSessionLimits { MaximumRetainedVideoSamples = 1 });

        var image = Assert.IsType<DecodedImage>(await DecodedMediaVideoPoster.ReadAsync(session, 8, 8,
            TestContext.Current.CancellationToken));

        Assert.Equal(2, image.Width);
        Assert.Equal(1, image.Height);
        Assert.Equal<byte>([255, 0, 0, 255, 0, 255, 0, 128], image.Pixels.ToArray());
        pixels.AsSpan().Fill(99);
        await using var next = await session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.NotNull(next);
        Assert.Equal<byte>([255, 0, 0, 255, 0, 255, 0, 128], image.Pixels.ToArray());
        Assert.Equal(0, decoder.AudioReads);
        Assert.Equal(0, decoder.Disposals);
    }

    /// <summary>Cancellation after a frame is returned releases its memory before propagating without retiring the session.</summary>
    [Fact]
    public async Task CancellationAfterReadReleasesSampleAndPreCancellationDoesNoWork()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var session = new DecodedMediaTimelineTestSession(
            Description(TimeSpan.Zero, null, DecodedMediaSeekKind.None), new DecodedMediaTrackSelection("video", null));
        session.AddVideo("video", TimeSpan.Zero, TimeSpan.FromSeconds(1));
        session.AfterRead = cancellation.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            DecodedMediaVideoPoster.ReadAsync(session, 8, 8, cancellation.Token).AsTask());
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(0, session.DisposeCalls);
        Assert.Equal(1, session.Reads["video"]);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            DecodedMediaVideoPoster.ReadAsync(session, 8, 8, cancellation.Token).AsTask());
        Assert.Equal(1, session.Reads["video"]);
        Assert.Empty(session.Seeks);
    }

    /// <summary>A newer source generation cannot publish the pixels retained by an older read.</summary>
    [Fact]
    public async Task ConcurrentSeekRejectsStaleSampleAndReturnsItsOwnership()
    {
        await using var session = new DecodedMediaTimelineTestSession(
            Description(TimeSpan.Zero, null, DecodedMediaSeekKind.Indexed),
            new DecodedMediaTrackSelection("video", null));
        session.AddVideo("video", TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Task<DecodedMediaSeekResult>? seek = null;
        session.AfterRead = () =>
        {
            seek = session.SeekAsync(
                new DecodedMediaSeekRequest(TimeSpan.Zero, new DecodedMediaTrackSelection("video", "audio")),
                TestContext.Current.CancellationToken).AsTask();
            Assert.True(seek.IsCompletedSuccessfully);
        };

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            DecodedMediaVideoPoster.ReadAsync(session, 8, 8, TestContext.Current.CancellationToken).AsTask());
        Assert.NotNull(seek);
        await seek;

        Assert.Equal(1, session.Reads["video"]);
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(0, session.DisposeCalls);
    }

    /// <summary>Unbounded preroll and overflowing sample endpoints fail with no retained sample.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MalformedTimingCannotCauseUnboundedReads(bool overflow)
    {
        await using var session = new DecodedMediaTimelineTestSession(
            Description(TimeSpan.Zero, null, DecodedMediaSeekKind.None), new DecodedMediaTrackSelection("video", null));
        var frames = overflow ? 1 : DecodedMediaVideoPoster.MaximumPrerollFrames + 2;
        for (var i = 0; i < frames; i++)
        {
            session.AddVideo("video", overflow ? TimeSpan.MaxValue : TimeSpan.FromSeconds(-1), TimeSpan.FromTicks(1));
        }

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            DecodedMediaVideoPoster.ReadAsync(session, 8, 8, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(overflow ? 1 : DecodedMediaVideoPoster.MaximumPrerollFrames + 1, session.Reads["video"]);
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(1, session.MaximumLiveSamples);
        Assert.Equal(0, session.DisposeCalls);
    }

    /// <summary>Absent video is distinct from selected EOF, and oversized source metadata is rejected before frame allocation.</summary>
    [Fact]
    public async Task AbsentVideoEofAndSourceBoundsHaveExplicitReadBehavior()
    {
        var description = Description(TimeSpan.Zero, null, DecodedMediaSeekKind.None);
        await using var audio =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection(null, "audio"));
        Assert.Null(await DecodedMediaVideoPoster.ReadAsync(audio, 8, 8, TestContext.Current.CancellationToken));
        Assert.Empty(audio.Reads);
        await using var empty =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("video", null));
        Assert.Null(await DecodedMediaVideoPoster.ReadAsync(empty, 8, 8, TestContext.Current.CancellationToken));
        Assert.Equal(1, empty.Reads["video"]);
        var oversized = description with
        {
            Tracks =
            [
                new DecodedMediaTrack("video", DecodedMediaKind.Video, "rgba", true,
                    Video: new DecodedVideoFormat(VideoPoster.MaximumSourcePixels + 1, 1,
                        VideoPoster.MaximumSourcePixels + 1, 1))
            ]
        };
        await using var invalid =
            new DecodedMediaTimelineTestSession(oversized, new DecodedMediaTrackSelection("video", null));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            DecodedMediaVideoPoster.ReadAsync(invalid, 8, 8, TestContext.Current.CancellationToken).AsTask());
        Assert.Empty(invalid.Reads);
    }

    /// <summary>Creates two exact selected occurrences with source timing and tiny supported normalized formats.</summary>
    private static DecodedMediaDescription Description(TimeSpan origin, TimeSpan? duration,
        DecodedMediaSeekKind seekKind)
    {
        return new DecodedMediaDescription([
            new DecodedMediaTrack("video", DecodedMediaKind.Video, "rgba", true,
                Video: new DecodedVideoFormat(2, 1, 2, 1)),
            new DecodedMediaTrack("audio", DecodedMediaKind.Audio, "pcm", true, Audio: new DecodedAudioFormat(10, 1))
        ], origin, duration, seekKind);
    }
}
