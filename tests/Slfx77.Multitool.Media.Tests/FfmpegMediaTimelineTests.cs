using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Distinguishes source-time endpoints from elapsed playback duration without scanning media payloads.</summary>
public sealed class FfmpegMediaTimelineTests
{
    /// <summary>
    ///     Uses complete rational track extents, leaves ambiguous offsets unknown, and preserves zero-origin container
    ///     lengths.
    /// </summary>
    [Fact]
    public void DurationUsesTrustworthyEndpointsInsteadOfOffsetContainerEnd()
    {
        var probe = FfmpegMediaProbe.Parse("""
                                           {"streams":[
                                             {"index":0,"codec_type":"video","codec_name":"ffv1","width":4,"height":4,
                                              "time_base":"1/1000","start_pts":2000,"duration_ts":500,"start_time":"2.000"},
                                             {"index":1,"codec_type":"audio","codec_name":"pcm_s16le","sample_rate":"8000","channels":1,
                                              "time_base":"1/8000","start_pts":20000,"duration_ts":2000,"start_time":"2.500"}],
                                            "format":{"start_time":"2.000","duration":"2.750"}}
                                           """u8.ToArray(), TestContext.Current.CancellationToken);
        var video = new FfmpegAdmittedTrack(probe.Tracks[0],
            new FfmpegFrameHashHeader(1, 1000, "video", "rawvideo", 4, 4, null, null, null, null),
            TimeSpan.FromSeconds(2), null);
        var audio = new FfmpegAdmittedTrack(probe.Tracks[1],
            new FfmpegFrameHashHeader(1, 8000, "audio", "pcm_f32le", null, null, 8000, "mono", null, null),
            TimeSpan.FromMilliseconds(2500), null);
        Assert.Equal(TimeSpan.FromMilliseconds(750),
            FfmpegMediaTimeline.Duration(probe, [video, audio], TimeSpan.FromSeconds(2)));
        var missingExtent = audio with { Source = audio.Source with { DurationTimestamp = null } };
        Assert.Null(FfmpegMediaTimeline.Duration(probe, [video, missingExtent], TimeSpan.FromSeconds(2)));
        var zeroProbe = new FfmpegMediaProbeResult([probe.Tracks[0]], null, TimeSpan.FromMilliseconds(800));
        var zeroTrack = video with
        {
            FirstTimestamp = TimeSpan.Zero, Source = video.Source with { DurationTimestamp = null }
        };
        Assert.Equal(TimeSpan.FromMilliseconds(800),
            FfmpegMediaTimeline.Duration(zeroProbe, [zeroTrack], TimeSpan.Zero));
        var emptyTrack = video with { FirstTimestamp = null, Source = video.Source with { StartTime = TimeSpan.Zero } };
        Assert.Equal(TimeSpan.FromSeconds(2), FfmpegMediaTimeline.Start(emptyTrack, TimeSpan.Zero));
    }
}
