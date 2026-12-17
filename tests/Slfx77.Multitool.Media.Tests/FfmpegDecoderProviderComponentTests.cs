using System.Diagnostics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks explicit FFmpeg components against independently authored real audio/video source occurrences.</summary>
public sealed class FfmpegDecoderProviderComponentTests
{
    private static readonly string[] VideoTrackIds = ["stream:0", "stream:2"];
    private static readonly string[] AudioTrackIds = ["stream:1", "stream:3"];

    /// <summary>Each explicit component retains native indices, defaults, source offsets and actual decoded samples.</summary>
    /// <param name="mediaKind">The component requested independently of the other actual source media kind.</param>
    [Theory(Explicit = true)]
    [InlineData(DecodedMediaKind.Video)]
    [InlineData(DecodedMediaKind.Audio)]
    public async Task ExplicitComponentRetainsOccurrencesAndActualSamples(DecodedMediaKind mediaKind)
    {
        var provider = RequiredProvider();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = await WriteFixtureAsync(FfmpegMultitrackFixture.Create(), ".mkv", deadline.Token);
        try
        {
            await using (var decoder = await provider.TryOpenAsync(Input(path), mediaKind, deadline.Token)
                                       ?? throw new InvalidOperationException(
                                           "The requested component was not admitted."))
            {
                Assert.Equal(2, decoder.Description.Tracks.Count);
                Assert.All(decoder.Description.Tracks, track => Assert.Equal(mediaKind, track.Kind));
                if (mediaKind == DecodedMediaKind.Video)
                {
                    Assert.Equal(new int?[] { 0, 2 }, decoder.Description.Tracks.Select(track => track.NativeIndex));
                    Assert.Equal(VideoTrackIds, decoder.Description.Tracks.Select(track => track.Id));
                    Assert.Equal(new DecodedMediaTrackSelection("stream:2", null), decoder.Selection);
                    Assert.Equal(TimeSpan.FromSeconds(2), decoder.Description.TimelineOrigin);
                    var frame = Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token));
                    Assert.Equal(TimeSpan.FromMilliseconds(2250), frame.Timestamp);
                    Assert.Equal(TimeSpan.FromMilliseconds(250), frame.Duration);
                    Assert.Equal(6, frame.Image.Width);
                    Assert.Equal(new byte[] { 0, 0, 255, 255 }, frame.Image.Pixels.Span[..4].ToArray());
                    Assert.Equal(0, (await decoder.ReadAudioAsync(new float[16], deadline.Token)).FrameCount);
                }
                else
                {
                    Assert.Equal(new int?[] { 1, 3 }, decoder.Description.Tracks.Select(track => track.NativeIndex));
                    Assert.Equal(AudioTrackIds, decoder.Description.Tracks.Select(track => track.Id));
                    Assert.Equal(new DecodedMediaTrackSelection(null, "stream:3"), decoder.Selection);
                    Assert.Equal(TimeSpan.FromMilliseconds(2125), decoder.Description.TimelineOrigin);
                    Assert.Null(await decoder.ReadVideoAsync(deadline.Token));
                    var samples = new float[16];
                    var first = await decoder.ReadAudioAsync(samples, deadline.Token);
                    Assert.Equal(TimeSpan.FromMilliseconds(2500), first.Timestamp);
                    Assert.Equal(0, first.StartFrame);
                    Assert.Equal(8, first.FrameCount);
                    Assert.Equal(new[] { -0.5f, 0.5f }, samples[..2]);
                }
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Ordinary admission still requires default audio while an explicit video component can replace its codec.</summary>
    [Fact(Explicit = true)]
    public async Task VideoComponentDoesNotChangeUnsupportedDefaultAudioAdmission()
    {
        var provider = RequiredProvider();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = await WriteFixtureAsync(FfmpegMultitrackFixture.Create(3), ".mkv", deadline.Token);
        try
        {
            Assert.Null(await provider.TryOpenAsync(Input(path), deadline.Token));
            Assert.Null(await provider.TryOpenAsync(Input(path), DecodedMediaKind.Audio, deadline.Token));
            await using (var video = await provider.TryOpenAsync(Input(path), DecodedMediaKind.Video, deadline.Token)
                                     ?? throw new InvalidOperationException("The supported video was not admitted."))
            {
                Assert.Equal(new DecodedMediaTrackSelection("stream:2", null), video.Selection);
                Assert.Equal(2, video.Description.Tracks.Count);
                Assert.All(video.Description.Tracks, track => Assert.Equal(DecodedMediaKind.Video, track.Kind));
                Assert.NotNull(await video.ReadVideoAsync(deadline.Token));
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Unavailable alternates of the requested kind remain described instead of disappearing during projection.</summary>
    [Fact(Explicit = true)]
    public async Task AudioComponentRetainsUnsupportedAlternateOccurrence()
    {
        var provider = RequiredProvider();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = await WriteFixtureAsync(FfmpegMultitrackFixture.Create(1), ".mkv", deadline.Token);
        Exception? failure = null;
        try
        {
            await using (var decoder = await provider.TryOpenAsync(Input(path), DecodedMediaKind.Audio, deadline.Token)
                                       ?? throw new InvalidOperationException(
                                           "The supported default audio was not admitted."))
            {
                Assert.Equal(2, decoder.Description.Tracks.Count);
                var unsupported = decoder.Description.Tracks.Single(track => track.Id == "stream:1");
                Assert.False(unsupported.IsSupported);
                Assert.Equal(1, unsupported.NativeIndex);
                Assert.False(string.IsNullOrWhiteSpace(unsupported.UnsupportedReason));
                Assert.Equal(new DecodedMediaTrackSelection(null, "stream:3"), decoder.Selection);
                Assert.Equal(TimeSpan.FromMilliseconds(2500),
                    (await decoder.ReadAudioAsync(new float[16], deadline.Token)).Timestamp);
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception primary)
        {
            failure = primary;
            throw;
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception cleanup) when (failure is not null)
            {
                failure.Data["FfmpegDecoderProviderComponentTests.FixtureCleanupFailure"] = cleanup;
            }
        }
    }

    /// <summary>A missing requested kind cleanly declines without turning actual audio into a fabricated video track.</summary>
    [Fact(Explicit = true)]
    public async Task MissingRequestedKindDeclinesWhileOrdinaryAudioStillOpens()
    {
        var provider = RequiredProvider();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var bytes = PcmWaveFixture.Container(
            PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(bits: 8, channels: 1, rate: 8000)),
            PcmWaveFixture.Chunk("data", [0, 64, 128, 192]));
        var path = await WriteFixtureAsync(bytes, ".wav", deadline.Token);
        try
        {
            Assert.Null(await provider.TryOpenAsync(Input(path), DecodedMediaKind.Video, deadline.Token));
            await using (var decoder = await provider.TryOpenAsync(Input(path), deadline.Token)
                                       ?? throw new InvalidOperationException(
                                           "The ordinary audio source was not admitted."))
            {
                Assert.Null(decoder.Selection.VideoTrackId);
                Assert.Equal(DecodedMediaKind.Audio, Assert.Single(decoder.Description.Tracks).Kind);
                var samples = new float[4];
                Assert.Equal(4, (await decoder.ReadAudioAsync(samples, deadline.Token)).FrameCount);
                Assert.Equal(new[] { -1f, -0.5f, 0f, 0.5f }, samples);
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A longer omitted audio tail cannot become the video's declared extent when stream durations are absent.</summary>
    [Fact(Explicit = true)]
    public async Task OmittedAudioTailDoesNotBecomeVideoComponentDuration()
    {
        var (ffmpeg, ffprobe) = RequiredTools();
        var provider = new FfmpegDecoderProvider(ffmpeg, ffprobe);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var original = await WriteFixtureAsync(FfmpegMultitrackFixture.Create(), ".mkv", deadline.Token);
        var path = Path.ChangeExtension(original, ".zero.mkv");
        try
        {
            // Lossless remuxing selects the independent fixture's 0.5-second video and later 0.25-second
            // soundtrack. Shifting the original 2-second source origin to zero exposes the duration fallback.
            var remux = new ProcessStartInfo(ffmpeg)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardError = true
            };
            foreach (var argument in new[]
                     {
                         "-nostdin", "-y", "-v", "error", "-copyts", "-start_at_zero", "-i", original,
                         "-map", "0:v:0", "-map", "0:a:1", "-c", "copy", path
                     })
            {
                remux.ArgumentList.Add(argument);
            }

            var remuxed = await MediaProcessRunner.RunOwnedAsync(remux,
                diagnosticName: "FFmpeg component extent fixture", cancellationToken: deadline.Token);
            Assert.True(remuxed.ExitCode == 0, remuxed.StandardError);
            var probe = await FfmpegMediaProbe.ReadAsync(ffprobe, path, deadline.Token);
            Assert.Equal(TimeSpan.Zero, probe.StartTime);
            Assert.Equal(TimeSpan.FromMilliseconds(750), probe.Duration);
            Assert.Null(Assert.Single(probe.Tracks, track => track.Kind == DecodedMediaKind.Video)
                .DurationTimestamp);
            await using (var ordinary = await provider.TryOpenAsync(Input(path), deadline.Token)
                                        ?? throw new InvalidOperationException("The complete remux was not admitted."))
            {
                Assert.Equal(TimeSpan.FromMilliseconds(750), ordinary.Description.Duration);
            }

            await using (var video = await provider.TryOpenAsync(Input(path), DecodedMediaKind.Video, deadline.Token)
                                     ?? throw new InvalidOperationException(
                                         "The remux's video component was not admitted."))
            {
                Assert.Equal(TimeSpan.Zero, video.Description.TimelineOrigin);
                Assert.Null(video.Description.Duration);
                var first = Assert.IsType<VideoFrame>(await video.ReadVideoAsync(deadline.Token));
                Assert.Equal(TimeSpan.Zero, first.Timestamp);
                var last = Assert.IsType<VideoFrame>(await video.ReadVideoAsync(deadline.Token));
                Assert.Equal(TimeSpan.FromMilliseconds(250), last.Timestamp);
                Assert.Equal(TimeSpan.FromMilliseconds(500), last.Timestamp + last.Duration);
                Assert.Null(await video.ReadVideoAsync(deadline.Token));
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
            File.Delete(original);
        }
    }

    /// <summary>Invalid component kinds fail before tool discovery, input reads or any process can start.</summary>
    [Fact]
    public async Task InvalidComponentKindIsRejectedBeforeDependencyAdmission()
    {
        var missingTool = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing-tool");
        var provider = new FfmpegDecoderProvider(missingTool, missingTool + "-probe");
        var input = new MediaDecoderInput(missingTool + ".source", "missing.source");
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => provider.TryOpenAsync(input,
            (DecodedMediaKind)(-1), TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>Uses only an explicitly supplied installed pair, with absent dependencies reported as skipped evidence.</summary>
    /// <returns>A provider for exactly the configured installed executables.</returns>
    private static FfmpegDecoderProvider RequiredProvider()
    {
        var (ffmpeg, ffprobe) = RequiredTools();
        return new FfmpegDecoderProvider(ffmpeg, ffprobe);
    }

    /// <summary>Captures one explicitly configured executable pair before any fixture or process is created.</summary>
    /// <returns>The installed executable paths, or a truthful dynamic skip when either dependency is absent.</returns>
    private static (string Ffmpeg, string Ffprobe) RequiredTools()
    {
        var ffmpeg = Environment.GetEnvironmentVariable("MULTITOOL_FFMPEG");
        var ffprobe = Environment.GetEnvironmentVariable("MULTITOOL_FFPROBE");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(ffmpeg) || string.IsNullOrWhiteSpace(ffprobe) ||
                        !File.Exists(ffmpeg) || !File.Exists(ffprobe),
            "Set MULTITOOL_FFMPEG and MULTITOOL_FFPROBE to an installed pair for explicit component checks.");
        return (ffmpeg, ffprobe);
    }

    /// <summary>Writes only small independently authored fixture bytes and never copies private corpus media.</summary>
    /// <param name="bytes">The owned bounded synthetic container.</param>
    /// <param name="extension">The original format suffix used by the fixture.</param>
    /// <param name="cancellationToken">The overall execution deadline.</param>
    /// <returns>The exact caller-owned file, deleted after every decoder has retired.</returns>
    private static async Task<string> WriteFixtureAsync(byte[] bytes, string extension,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(Path.GetTempPath(),
            "multitool-ffmpeg-component-" + Guid.NewGuid().ToString("N") + extension);
        await File.WriteAllBytesAsync(path, bytes, cancellationToken);
        return path;
    }

    /// <summary>Supplies the original fixture basename without inventing a source or track identity.</summary>
    /// <param name="path">The retained absolute fixture path.</param>
    /// <returns>The existing borrowed prepared-file context.</returns>
    private static MediaDecoderInput Input(string path)
    {
        return new MediaDecoderInput(path, Path.GetFileName(path));
    }
}
