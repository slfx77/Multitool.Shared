using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks independent raw-pipe association and exact rational endpoint conversion.</summary>
public sealed class FfmpegFrameHashPacketTests
{
    /// <summary>
    ///     Adjacent 44.1 kHz intervals share the same rounded boundary rather than summing independently rounded
    ///     durations.
    /// </summary>
    [Fact]
    public void AudioIntervalsUseRationalEndpointsWithoutCumulativeDrift()
    {
        var header = new FfmpegFrameHashHeader(1, 44100, "audio", "pcm_f32le", null, null, 44100, "mono", null, null);
        var first = new FfmpegFrameHashPacket(header, 0, 0, 1024, 4096, FfmpegFrameHashFixture.RedHash);
        var second = new FfmpegFrameHashPacket(header, 1024, 1024, 1024, 4096, FfmpegFrameHashFixture.RedHash);
        Assert.Equal(TimeSpan.FromTicks(232199), first.GetDuration());
        Assert.Equal(first.GetEndTime(), second.GetPresentationTime());
        Assert.Equal(TimeSpan.FromTicks(232200), second.GetDuration());
        Assert.Equal(TimeSpan.FromTicks(464399), second.GetEndTime());
    }

    /// <summary>Integer timestamps beyond binary64 precision and negative preroll retain their actual values.</summary>
    [Fact]
    public void LargeAndNegativeTimestampsRemainExact()
    {
        var header = new FfmpegFrameHashHeader(1, 10000000, "video", "rawvideo", 4, 4, null, null, 1, 1);
        const long position = 9007199254740993;
        var large = new FfmpegFrameHashPacket(header, position, position, 7, 64, FfmpegFrameHashFixture.RedHash);
        Assert.Equal(position, large.GetPresentationTime().Ticks);
        Assert.Equal(position + 7, large.GetEndTime().Ticks);
        var negative = new FfmpegFrameHashPacket(header, -10, -10, 15, 64, FfmpegFrameHashFixture.RedHash);
        Assert.Equal(-10, negative.GetPresentationTime().Ticks);
        Assert.Equal(5, negative.GetEndTime().Ticks);
        Assert.Equal(15, negative.GetDuration().Ticks);
    }

    /// <summary>Out-of-domain TimeSpan conversion fails instead of wrapping or silently saturating exact source times.</summary>
    [Fact]
    public void TimeSpanOverflowIsExplicit()
    {
        var header = new FfmpegFrameHashHeader(1, 1, "video", "rawvideo", 4, 4, null, null, 1, 1);
        var packet =
            new FfmpegFrameHashPacket(header, long.MaxValue, long.MaxValue, 1, 64, FfmpegFrameHashFixture.RedHash);
        Assert.Throws<OverflowException>(() => { _ = packet.GetPresentationTime(); });
        Assert.Throws<OverflowException>(() => { _ = packet.GetEndTime(); });
    }

    /// <summary>Length and content mismatches cannot be paired with otherwise valid timing metadata.</summary>
    [Fact]
    public void ChecksumAndExactLengthRejectMismatchedRawPipeData()
    {
        var header = new FfmpegFrameHashHeader(1, 100, "video", "rawvideo", 4, 4, null, null, 0, 1);
        var packet = new FfmpegFrameHashPacket(header, 0, 0, 10, 64, FfmpegFrameHashFixture.RedHash);
        packet.VerifyPayload(FfmpegFrameHashFixture.Pixels(true));
        Assert.Throws<InvalidDataException>(() => packet.VerifyPayload(FfmpegFrameHashFixture.Pixels(false)));
        Assert.Throws<InvalidDataException>(() => packet.VerifyPayload(new byte[63]));
    }
}
