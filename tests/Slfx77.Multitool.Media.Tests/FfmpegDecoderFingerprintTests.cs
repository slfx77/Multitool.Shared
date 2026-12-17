using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks optional application-codec fingerprint admission without requiring installed media tools.</summary>
public sealed class FfmpegDecoderFingerprintTests
{
    /// <summary>Unavailable and PATH-resolved executables never acquire persistent identity from another binary.</summary>
    [Fact]
    public async Task UnqualifiedExecutableLeavesCachingOptional()
    {
        var relative = new FfmpegDecoderFingerprint("ffmpeg", "custom-pcm-v1", ["libavcodec"]);
        var missingPath = Path.Combine(Path.GetTempPath(), "missing-codec-" + Guid.NewGuid().ToString("N"));
        var missing = new FfmpegDecoderFingerprint(missingPath, "custom-pcm-v1", ["libavcodec"]);
        Assert.Null(await relative.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Null(await missing.ReadAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Caller cancellation remains observable even when executable evidence is already unavailable.</summary>
    [Fact]
    public async Task MissingExecutableDoesNotHideCancellation()
    {
        var fingerprint = new FfmpegDecoderFingerprint("ffmpeg", "custom-pcm-v1", ["libavcodec"]);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fingerprint.ReadAsync(canceled.Token).AsTask());
        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>Application configuration is bounded before it can reach the common process or identity builder.</summary>
    [Fact]
    public void RejectsUnboundedOrMalformedRecipeRequirements()
    {
        Assert.Throws<ArgumentException>(() => new FfmpegDecoderFingerprint("ffmpeg", " ", ["libavcodec"]));
        Assert.Throws<ArgumentException>(() =>
            new FfmpegDecoderFingerprint("ffmpeg", new string('x', 4097), ["libavcodec"]));
        Assert.Throws<ArgumentException>(() => new FfmpegDecoderFingerprint("ffmpeg", "pcm-v1", []));
        Assert.Throws<ArgumentException>(() => new FfmpegDecoderFingerprint("ffmpeg", "pcm-v1", new string[33]));
        Assert.Throws<ArgumentException>(() =>
            new FfmpegDecoderFingerprint("ffmpeg", "pcm-v1", ["libavcodec\nconfiguration:"]));
        Assert.Throws<ArgumentException>(() => new FfmpegDecoderFingerprint("ffmpeg", "pcm-v1", [new string('x', 65)]));
    }
}
