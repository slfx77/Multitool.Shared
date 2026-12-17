using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks real alternate-track admission and coordinated replay using a small independently authored source.</summary>
public sealed class FfmpegMediaDecoderSelectionTests
{
    /// <summary>
    ///     The actual independently decoded FFmpeg components align through Shared composition on audio's retained sample
    ///     boundary.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task ActualFfmpegComponentsUseTheAudioAnchorForCombinedSeek()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = await CreateFileAsync(null, deadline.Token);
        IDecodedMediaDecoder? video = null;
        IDecodedMediaDecoder? audio = null;
        try
        {
            var provider = Provider();
            var input = new MediaDecoderInput(path, Path.GetFileName(path));
            video = await provider.TryOpenAsync(input, DecodedMediaKind.Video, deadline.Token)
                    ?? throw new InvalidOperationException("The actual video component was not admitted.");
            audio = await provider.TryOpenAsync(input, DecodedMediaKind.Audio, deadline.Token)
                    ?? throw new InvalidOperationException("The actual audio component was not admitted.");
            var combined = new CombinedDecodedMediaDecoder(video, audio);
            video = null;
            audio = null;
            await using (combined)
            {
                var selected = new DecodedMediaTrackSelection("stream:0", "stream:1");

                var actual = await combined.SeekAsync(new DecodedMediaSeekRequest(
                    TimeSpan.FromTicks(22499999), selected), deadline.Token);

                Assert.Equal(TimeSpan.FromTicks(22500000), actual.Position);
                Assert.Equal(selected, actual.Selection);
                AssertFrame(Assert.IsType<VideoFrame>(await combined.ReadVideoAsync(deadline.Token)),
                    4, 2250, 0, 255, 0);
                var samples = new float[1];
                var read = await combined.ReadAudioAsync(samples, deadline.Token);
                Assert.Equal(new DecodedAudioReadResult(1000, 1, actual.Position), read);
                Assert.Equal(0.25f, samples[0]);
            }
        }
        finally
        {
            try
            {
                if (audio is not null)
                {
                    await audio.DisposeAsync();
                }
            }
            finally
            {
                try
                {
                    if (video is not null)
                    {
                        await video.DisposeAsync();
                    }
                }
                finally
                {
                    File.Delete(path);
                }
            }
        }
    }

    /// <summary>Ceiling PCM alignment reports its actual boundary and advances video past any frame ending at that new anchor.</summary>
    /// <param name="requestedTicks">The original source-clock request between complete PCM frames.</param>
    /// <param name="actualTicks">The first retained complete sample boundary on the original source clock.</param>
    /// <param name="audioFrame">The independently expected source PCM frame index.</param>
    [Theory(Explicit = true)]
    [InlineData(22499999L, 22500000L, 1000L)]
    [InlineData(23000001L, 23001250L, 1401L)]
    public async Task NonAlignedAudioAnchorPreservesItsCoveringVideo(long requestedTicks, long actualTicks,
        long audioFrame)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = await CreateFileAsync(null, deadline.Token);
        try
        {
            await using var decoder = await OpenRequiredAsync(path, deadline.Token);
            var selected = new DecodedMediaTrackSelection("stream:0", "stream:1");

            var actual = await decoder.SeekAsync(
                new DecodedMediaSeekRequest(TimeSpan.FromTicks(requestedTicks), selected),
                deadline.Token);

            Assert.Equal(TimeSpan.FromTicks(actualTicks), actual.Position);
            Assert.Equal(selected, actual.Selection);
            Assert.Equal(selected, decoder.Selection);
            AssertFrame(Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token)), 4, 2250, 0, 255, 0);
            var samples = new float[1];
            var read = await decoder.ReadAudioAsync(samples, deadline.Token);
            Assert.Equal(new DecodedAudioReadResult(audioFrame, 1, actual.Position), read);
            Assert.Equal(0.25f, samples[0]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Leading audio gaps and exact or trailing audio EOF retain the common requested video clock.</summary>
    /// <param name="milliseconds">The original common source position.</param>
    /// <param name="leadingGap">Whether the selected audio starts later rather than ending earlier.</param>
    [Theory(Explicit = true)]
    [InlineData(2300, true)]
    [InlineData(2500, false)]
    [InlineData(2600, false)]
    public async Task AudioGapsAndEofDoNotMoveTheCommonVideoClock(int milliseconds, bool leadingGap)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = await CreateFileAsync(null, deadline.Token);
        try
        {
            await using var decoder = await OpenRequiredAsync(path, deadline.Token);
            var selected = new DecodedMediaTrackSelection("stream:2", leadingGap ? "stream:3" : "stream:1");
            var requested = TimeSpan.FromMilliseconds(milliseconds);

            var actual = await decoder.SeekAsync(new DecodedMediaSeekRequest(requested, selected), deadline.Token);

            Assert.Equal(requested, actual.Position);
            Assert.Equal(selected, actual.Selection);
            var frame = Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token));
            if (leadingGap)
            {
                AssertFrame(frame, 6, 2250, 0, 0, 255);
            }
            else
            {
                AssertFrame(frame, 6, 2500, 255, 255, 0);
            }

            var samples = new float[16];
            var audio = await decoder.ReadAudioAsync(samples, deadline.Token);
            if (leadingGap)
            {
                Assert.Equal(new DecodedAudioReadResult(0, 8, TimeSpan.FromMilliseconds(2500)), audio);
                Assert.Equal(new[] { -0.5f, 0.5f }, samples[..2]);
            }
            else
            {
                Assert.Equal(3000, audio.StartFrame);
                Assert.Equal(0, audio.FrameCount);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Verifies every occurrence, then switches sizes and PCM layouts without rebasing source timestamps or
    ///     shortening final frames.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task AlternateSelectionsPreserveOffsetsFormatsAndFinalDurations()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var path = await CreateFileAsync(null, deadline.Token);
        try
        {
            await using (var decoder = await OpenRequiredAsync(path, deadline.Token))
            {
                Assert.Equal(new DecodedMediaTrackSelection("stream:2", "stream:3"), decoder.Selection);
                Assert.Equal(4, decoder.Description.Tracks.Count);
                Assert.All(decoder.Description.Tracks,
                    track => Assert.True(track.IsSupported, track.UnsupportedReason));
                Assert.Equal(TimeSpan.FromSeconds(2), decoder.Description.TimelineOrigin);
                // This container reports 2.750 as duration although its actual extent is [2.000,2.750].
                // Incomplete per-track extent metadata remains unknown instead of becoming a false playback span.
                Assert.Null(decoder.Description.Duration);
                var description = decoder.Description;
                Assert.Equal(4, description.Tracks.Single(track => track.Id == "stream:0").Video!.StoredWidth);
                Assert.Equal(6, description.Tracks.Single(track => track.Id == "stream:2").Video!.StoredWidth);
                Assert.Equal(1, description.Tracks.Single(track => track.Id == "stream:1").Audio!.Channels);
                Assert.Equal(2, description.Tracks.Single(track => track.Id == "stream:3").Audio!.Channels);
                var initialVideo = Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token));
                AssertFrame(initialVideo, 6, 2250, 0, 0, 255);
                var stereo = new float[16];
                var initialAudio = await decoder.ReadAudioAsync(stereo, deadline.Token);
                Assert.Equal(TimeSpan.FromMilliseconds(2500), initialAudio.Timestamp);
                Assert.Equal(0, initialAudio.StartFrame);
                Assert.Equal(new[] { -0.5f, 0.5f }, stereo[..2]);

                var alternate = new DecodedMediaTrackSelection("stream:0", "stream:1");
                var switched =
                    await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromMilliseconds(2300), alternate),
                        deadline.Token);
                Assert.Equal(alternate, decoder.Selection);
                Assert.Equal(alternate, switched.Selection);
                Assert.Equal(TimeSpan.FromMilliseconds(2300), switched.Position);
                Assert.Same(description, decoder.Description);
                AssertFrame(Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token)), 4, 2250, 0, 255,
                    0);
                Assert.Null(await decoder.ReadVideoAsync(deadline.Token));
                var mono = new float[173];
                long total = 1400;
                while (true)
                {
                    var read = await decoder.ReadAudioAsync(mono, deadline.Token);
                    if (read.FrameCount == 0)
                    {
                        break;
                    }

                    Assert.Equal(total, read.StartFrame);
                    Assert.Equal(
                        TimeSpan.FromMilliseconds(2125) + TimeSpan.FromTicks(total * TimeSpan.TicksPerSecond / 8000),
                        read.Timestamp);
                    Assert.All(mono[..read.FrameCount], sample => Assert.Equal(0.25f, sample));
                    total += read.FrameCount;
                }

                Assert.Equal(3000, total);

                var defaults = new DecodedMediaTrackSelection("stream:2", "stream:3");
                await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromMilliseconds(2600), defaults),
                    deadline.Token);
                AssertFrame(Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token)), 6, 2500, 255, 255,
                    0);
                Assert.Null(await decoder.ReadVideoAsync(deadline.Token));
                var finalAudio = await decoder.ReadAudioAsync(stereo, deadline.Token);
                Assert.Equal(TimeSpan.FromMilliseconds(2600), finalAudio.Timestamp);
                Assert.Equal(800, finalAudio.StartFrame);
                Assert.Equal(new[] { -0.5f, 0.5f }, stereo[..2]);
                Assert.Equal(TimeSpan.FromSeconds(2), decoder.Description.TimelineOrigin);
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Rejects invalid kinds before mutation, retires a canceled selection, and recovers through an explicit
    ///     successful seek.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task CanceledSelectionRequiresRecoveryAndKindsCanBeDisabled()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var path = await CreateFileAsync(null, deadline.Token);
        try
        {
            await using (var decoder = await OpenRequiredAsync(path, deadline.Token))
            {
                var initial = decoder.Selection;
                await Assert.ThrowsAsync<ArgumentException>(async () =>
                {
                    _ = await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(2),
                        new DecodedMediaTrackSelection("stream:1", "stream:0")), deadline.Token);
                });
                Assert.Equal(initial, decoder.Selection);
                Assert.NotNull(await decoder.ReadVideoAsync(deadline.Token));
                using var canceled = new CancellationTokenSource();
                canceled.Cancel();
                var audioOnly = new DecodedMediaTrackSelection(null, "stream:1");
                var failure = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                {
                    _ = await decoder.SeekAsync(
                        new DecodedMediaSeekRequest(TimeSpan.FromMilliseconds(2300), audioOnly), canceled.Token);
                });
                Assert.Equal(canceled.Token, failure.CancellationToken);
                Assert.Equal(initial, decoder.Selection);
                await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                {
                    _ = await decoder.ReadVideoAsync(deadline.Token);
                });
                await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                {
                    _ = await decoder.ReadAudioAsync(new float[16], deadline.Token);
                });

                await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromMilliseconds(2300), audioOnly),
                    deadline.Token);
                Assert.Equal(audioOnly, decoder.Selection);
                Assert.Null(await decoder.ReadVideoAsync(deadline.Token));
                var audio = await decoder.ReadAudioAsync(new float[16], deadline.Token);
                Assert.Equal(TimeSpan.FromMilliseconds(2300), audio.Timestamp);
                Assert.Equal(1400, audio.StartFrame);

                var videoOnly = new DecodedMediaTrackSelection("stream:2", null);
                await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromMilliseconds(2600), videoOnly),
                    deadline.Token);
                Assert.Equal(videoOnly, decoder.Selection);
                AssertFrame(Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token)), 6, 2500, 255, 255,
                    0);
                Assert.Equal(0, (await decoder.ReadAudioAsync(new float[16], deadline.Token)).FrameCount);
                Assert.Equal(TimeSpan.FromSeconds(2), decoder.Description.TimelineOrigin);
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A recognized container with an unknown alternate codec retains that occurrence and rejects selecting it.</summary>
    [Fact(Explicit = true)]
    public async Task UnsupportedAlternateKeepsItsIdentityAndReason()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var path = await CreateFileAsync(1, deadline.Token);
        try
        {
            await using (var decoder = await OpenRequiredAsync(path, deadline.Token))
            {
                Assert.Equal(4, decoder.Description.Tracks.Count);
                var unsupported = decoder.Description.Tracks.Single(track => track.Id == "stream:1");
                Assert.Equal(DecodedMediaKind.Audio, unsupported.Kind);
                Assert.Equal(1, unsupported.NativeIndex);
                Assert.False(unsupported.IsSupported);
                Assert.False(string.IsNullOrWhiteSpace(unsupported.UnsupportedReason));
                Assert.Null(unsupported.Audio);
                Assert.All(decoder.Description.Tracks.Where(track => track.Id != unsupported.Id),
                    track => Assert.True(track.IsSupported));
                Assert.Equal("stream:3", decoder.Selection.AudioTrackId);
                await Assert.ThrowsAsync<ArgumentException>(async () =>
                {
                    _ = await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(2),
                        new DecodedMediaTrackSelection("stream:0", unsupported.Id)), deadline.Token);
                });
                Assert.NotNull(await decoder.ReadVideoAsync(deadline.Token));
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     An unavailable required default soundtrack permits application fallback instead of substituting another audio
    ///     track.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task UnsupportedRequiredDefaultPermitsWholeSourceFallback()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var path = await CreateFileAsync(3, deadline.Token);
        try
        {
            var decoder = await Provider()
                .TryOpenAsync(new MediaDecoderInput(path, Path.GetFileName(path)), deadline.Token);
            if (decoder is not null)
            {
                await decoder.DisposeAsync();
            }

            Assert.Null(decoder);
            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Writes only the independently authored bounded fixture to a unique temporary path.</summary>
    /// <param name="unsupportedAudioIndex">Optional source occurrence whose codec is intentionally absent.</param>
    /// <param name="cancellationToken">The test's overall execution deadline.</param>
    /// <returns>The owned file path that the test deletes after all decoders retire.</returns>
    private static async Task<string> CreateFileAsync(int? unsupportedAudioIndex, CancellationToken cancellationToken)
    {
        var path = Path.Combine(Path.GetTempPath(),
            "multitool-ffmpeg-selection-" + Guid.NewGuid().ToString("N") + ".mkv");
        await File.WriteAllBytesAsync(path, FfmpegMultitrackFixture.Create(unsupportedAudioIndex), cancellationToken);
        return path;
    }

    /// <summary>Requires actual admission by the explicit installed FFmpeg provider.</summary>
    /// <param name="path">The retained fixture path.</param>
    /// <param name="cancellationToken">The test deadline.</param>
    /// <returns>The admitted owning decoder.</returns>
    private static async Task<IDecodedMediaDecoder> OpenRequiredAsync(string path, CancellationToken cancellationToken)
    {
        return await Provider().TryOpenAsync(new MediaDecoderInput(path, Path.GetFileName(path)), cancellationToken)
               ?? throw new InvalidOperationException(
                   "FFmpeg did not admit the independently authored multitrack fixture.");
    }

    /// <summary>Uses explicitly supplied tools so absent dependencies cannot count as passing native decoder checks.</summary>
    /// <returns>A provider for exactly the selected installed executables.</returns>
    private static FfmpegDecoderProvider Provider()
    {
        return new FfmpegDecoderProvider(
            Environment.GetEnvironmentVariable("MULTITOOL_FFMPEG") ??
            throw new InvalidOperationException("Set MULTITOOL_FFMPEG for explicit decoder checks."),
            Environment.GetEnvironmentVariable("MULTITOOL_FFPROBE") ??
            throw new InvalidOperationException("Set MULTITOOL_FFPROBE for explicit decoder checks."));
    }

    /// <summary>
    ///     Checks independently specified geometry, full opaque color and exact packet timestamps including the last
    ///     frame.
    /// </summary>
    /// <param name="frame">The actual decoded frame.</param>
    /// <param name="width">Expected stored width.</param>
    /// <param name="milliseconds">Expected absolute presentation timestamp.</param>
    /// <param name="red">Expected red channel.</param>
    /// <param name="green">Expected green channel.</param>
    /// <param name="blue">Expected blue channel.</param>
    private static void AssertFrame(VideoFrame frame, int width, int milliseconds, byte red, byte green, byte blue)
    {
        Assert.Equal(width, frame.Image.Width);
        Assert.Equal(4, frame.Image.Height);
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), frame.Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(250), frame.Duration);
        for (var pixel = 0; pixel < width * 4; pixel++)
        {
            Assert.Equal(new byte[] { red, green, blue, 255 }, frame.Image.Pixels.Span.Slice(pixel * 4, 4).ToArray());
        }
    }
}
