using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks video dependency evidence, unchanged audio keys and retirement through real session ownership gates.</summary>
public sealed class VideoAnalysisIdentityTests
{
    private const string StaticVersion = "ffmpeg version fixture\n" +
                                         "configuration: --enable-static --disable-shared\n" +
                                         "libavutil 60.1.0 / 60.1.0\n" +
                                         "libavcodec 62.1.0 / 62.1.0\n" +
                                         "libavformat 62.1.0 / 62.1.0\n" +
                                         "libavfilter 11.1.0 / 11.1.0\n" +
                                         "libswresample 6.1.0 / 6.1.0\n" +
                                         "libswscale 9.1.0 / 9.1.0";

    /// <summary>Audio keeps its pre-extraction canonical digest; pixels require scaler evidence and a different recipe.</summary>
    [Fact]
    public void VideoRequiresScalerEvidenceWhileAudioCanonicalBytesStayCompatible()
    {
        var binary = new byte[32];
        var version = Encoding.UTF8.GetBytes(StaticVersion);
        var audio = Assert.IsType<AudioWaveformCacheKey>(
            FfmpegAudioAnalysisIdentity.CreateKey(binary, version, "X64", "X64", "Test OS 1"));
        Assert.Equal("01fa2e67f5bb2814c65c0384ef5e3bc7f4aaaf06bfd721a67cc0f069d6728b7d", audio.Digest);
        var video = Assert.IsType<ThumbnailCacheKey>(
            FfmpegVideoAnalysisIdentity.CreateKey(binary, version, "X64", "X64", "Test OS 1"));
        Assert.NotEqual(audio.Digest, video.Digest);
        Assert.Null(VideoKey(StaticVersion.Replace("libswscale", "missing-scaler", StringComparison.Ordinal)));
        Assert.Null(VideoKey(StaticVersion.Replace("9.1.0 / 9.1.0", "9.1.0 / ?", StringComparison.Ordinal)));
        Assert.Null(VideoKey(StaticVersion + "\nlibswscale 9.1.0 / 9.1.0"));
        Assert.Null(VideoKey(StaticVersion.Replace("--disable-shared", "--enable-shared", StringComparison.Ordinal)));
        Assert.NotEqual(video.Digest, Assert.IsType<ThumbnailCacheKey>(VideoKey(
            StaticVersion.Replace("9.1.0 / 9.1.0", "9.1.0 / 9.2.0", StringComparison.Ordinal))).Digest);
    }

    /// <summary>Unreviewed video containers cannot acquire persistence from native binary or codec recognition alone.</summary>
    /// <param name="format">Exact demuxer metadata that has not received self-contained video admission.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("NUT")]
    [InlineData("mov,mp4,m4a,3gp,3g2,mj2")]
    [InlineData("matroska,webm")]
    [InlineData("avi")]
    [InlineData("hls")]
    public async Task UnreviewedVideoContainersReturnNoIdentity(string? format)
    {
        Assert.True(FfmpegVideoAnalysisIdentity.IsSelfContained("nut"));
        Assert.False(FfmpegVideoAnalysisIdentity.IsSelfContained(format));
        Assert.Null(await FfmpegVideoAnalysisIdentity.ReadAsync("not-an-executable", format, (64, 1),
            TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Blocked pixel identity prevents decoder reads and retains its input until canceled, noncooperative work
    ///     drains.
    /// </summary>
    [Fact]
    public async Task VideoIdentityUsesTheSessionGateAndRetainsItsInputThroughCancellation()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new ThumbnailCacheKey([7, 8, 9]);
        var calls = 0;
        var decoder = new DecodedMediaIdentityTestDecoder
        {
            Identity = _ => ValueTask.FromResult<AudioWaveformCacheKey?>(null),
            VideoIdentity = async _ =>
            {
                if (++calls == 1)
                {
                    return expected;
                }

                entered.TrySetResult();
                await release.Task.ConfigureAwait(false);
                return expected;
            }
        };
        var input = new PcmDecodedTestOwner("input", []);
        var session = new DecodedMediaSession(new OwnedMediaDecoder(decoder, input));
        try
        {
            var selection = session.Selection;
            Assert.Same(expected, await session.GetVideoAnalysisIdentityAsync(TestContext.Current.CancellationToken));
            Assert.Equal(selection, session.Selection);
            Assert.Equal(0, session.Generation);
            var pending = session.GetVideoAnalysisIdentityAsync(TestContext.Current.CancellationToken).AsTask();
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            var read = session.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask();
            Assert.False(read.IsCompleted);
            Assert.Equal(0, decoder.VideoReads);
            var retirement = session.DisposeAsync().AsTask();
            Assert.True(decoder.VideoIdentityToken.IsCancellationRequested);
            Assert.False(retirement.IsCompleted);
            Assert.Equal(0, decoder.Disposals);
            Assert.Equal(0, input.DisposeCalls);
            release.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
            await retirement.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, decoder.VideoIdentityCalls);
            Assert.Equal(0, decoder.IdentityCalls);
            Assert.Equal(0, decoder.VideoReads);
            Assert.Equal(0, decoder.AudioReads);
            Assert.Equal(1, decoder.Disposals);
            Assert.Equal(1, input.DisposeCalls);
            Assert.False(decoder.DisposedDuringIdentity);
        }
        finally
        {
            release.TrySetResult();
            await session.DisposeAsync();
        }
    }

    /// <summary>Unsupported providers produce an uncached result without borrowing samples or changing source selection.</summary>
    [Fact]
    public async Task MissingVideoIdentityProviderRemainsUncachedAndHonorsCancellation()
    {
        var decoder = new DecodedMediaTestDecoder();
        var input = new PcmDecodedTestOwner("input", []);
        await using var session = new DecodedMediaSession(new OwnedMediaDecoder(decoder, input));
        Assert.Null(await session.GetVideoAnalysisIdentityAsync(TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            session.GetVideoAnalysisIdentityAsync(cancellation.Token).AsTask());
        Assert.Equal(0, decoder.VideoReads);
        Assert.Equal(0, decoder.AudioReads);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>Creates video identity from explicit bounded static-build evidence without launching FFmpeg.</summary>
    private static ThumbnailCacheKey? VideoKey(string version)
    {
        return FfmpegVideoAnalysisIdentity.CreateKey(new byte[32], Encoding.UTF8.GetBytes(version), "X64", "X64",
            "Test OS 1");
    }
}
