using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks all-stream identity and timing without an installed media decoder or process invocation.</summary>
public sealed class FfmpegMediaProbeTests
{
    private static readonly int[] OriginalStreamIndices = [1, 9, 12, 14, 16, 18];

    /// <summary>Retains exact optional demuxer evidence without inventing it from a codec, filename or alias.</summary>
    [Fact]
    public void ContainerEvidenceRemainsExactAndOptional()
    {
        Assert.Equal("wav", Parse("{\"streams\":[],\"format\":{\"format_name\":\"wav\"}}").FormatName);
        Assert.Equal("mov,mp4,m4a,3gp,3g2,mj2",
            Parse("{\"streams\":[],\"format\":{\"format_name\":\"mov,mp4,m4a,3gp,3g2,mj2\"}}").FormatName);
        Assert.Null(Parse("{\"streams\":[]}").FormatName);
        Assert.Null(Parse("{\"streams\":[],\"format\":{\"format_name\":\"N/A\"}}").FormatName);
        Assert.Throws<InvalidDataException>(() => Parse("{\"streams\":[],\"format\":{\"format_name\":true}}"));
        Assert.Throws<InvalidDataException>(() =>
            Parse("{\"streams\":[],\"format\":{\"format_name\":\"wav\",\"format_name\":\"hls\"}}"));
    }

    /// <summary>
    ///     Retains absolute indices, codec names, aspect and unreduced source clock metadata independently of container
    ///     duration.
    /// </summary>
    [Fact]
    public void MixedStreamsPreserveSourceIdentityAndExactClocks()
    {
        var result = Parse("""
                           {"streams":[
                             {"index":4,"id":"0x17","tags":{"language":"eng"},"codec_type":"video","codec_name":"h264","width":720,"height":480,
                              "coded_width":736,"coded_height":480,"sample_aspect_ratio":"8:9","time_base":"2/180000",
                              "start_pts":-3003,"start_time":"-0.0333666667","duration_ts":9007199254740993,
                              "duration":"1.23456789","r_frame_rate":"30000/1001","avg_frame_rate":"24000/1001",
                              "disposition":{"default":1}},
                             {"index":8,"codec_type":"subtitle","codec_name":"subrip","time_base":"1/1000"},
                             {"index":12,"id":"0x32","tags":{"language":"fr-CA"},"codec_type":"audio","codec_name":"unavailable_custom_codec",
                              "sample_rate":"48000","channels":6,"time_base":"1/48000","start_pts":-1024,
                              "duration_ts":96000,"disposition":{"default":0}}],
                            "format":{"start_time":"-0.0333666667","duration":"20"}}
                           """);
        Assert.Equal(3, result.Tracks.Count);
        var video = result.Tracks[0];
        Assert.Equal(4, video.StreamIndex);
        Assert.Equal("0x17", video.NativeId);
        Assert.Equal("eng", video.Language);
        Assert.Equal(DecodedMediaKind.Video, video.Kind);
        Assert.Equal("h264", video.CodecName);
        Assert.Equal(720, video.Width);
        Assert.Equal(480, video.Height);
        Assert.Equal(736, video.CodedWidth);
        Assert.Equal(480, video.CodedHeight);
        Assert.Equal(new FfmpegMediaProbeRational(8, 9), video.SampleAspectRatio);
        Assert.Equal(new FfmpegMediaProbeRational(2, 180000), video.TimeBase);
        Assert.Equal(-3003, video.StartTimestamp);
        Assert.Equal(9007199254740993L, video.DurationTimestamp);
        Assert.Equal(TimeSpan.FromTicks(-333666), video.StartTime);
        Assert.Equal(TimeSpan.FromTicks(12345678), video.Duration);
        Assert.Equal(new FfmpegMediaProbeRational(30000, 1001), video.NominalFrameRate);
        Assert.Equal(new FfmpegMediaProbeRational(24000, 1001), video.AverageFrameRate);
        Assert.True(video.IsDefault);
        Assert.Equal(8, result.Tracks[1].StreamIndex);
        Assert.Null(result.Tracks[1].Kind);
        Assert.Equal("subtitle", result.Tracks[1].CodecType);
        var audio = result.Tracks[2];
        Assert.Equal(12, audio.StreamIndex);
        Assert.Equal("0x32", audio.NativeId);
        Assert.Equal("fr-CA", audio.Language);
        Assert.Equal(DecodedMediaKind.Audio, audio.Kind);
        Assert.Equal("unavailable_custom_codec", audio.CodecName);
        Assert.Equal(48000, audio.SampleRate);
        Assert.Equal(6, audio.Channels);
        Assert.Equal(-1024, audio.StartTimestamp);
        Assert.Equal(96000, audio.DurationTimestamp);
        Assert.Null(audio.Duration);
        Assert.False(audio.IsDefault);
        Assert.Equal(TimeSpan.FromTicks(-333666), result.StartTime);
        Assert.Equal(TimeSpan.FromSeconds(20), result.Duration);
    }

    /// <summary>Container IDs may repeat without merging distinct absolute stream occurrences or inventing missing metadata.</summary>
    [Fact]
    public void ContainerIdsRemainOptionalMetadataRatherThanOccurrenceIdentity()
    {
        var tracks = Parse("""
                           {"streams":[
                             {"index":1,"id":"0x1","tags":{"language":"eng"}},
                             {"index":9,"id":"0x1","tags":{"language":"fra"}},
                             {"index":12},
                             {"index":14,"id":null,"tags":{}},
                             {"index":16,"id":"N/A","tags":{"language":"N/A"}},
                             {"index":18,"tags":{"language":null}}]}
                           """).Tracks;
        Assert.Equal(OriginalStreamIndices, tracks.Select(track => track.StreamIndex));
        Assert.Equal("0x1", tracks[0].NativeId);
        Assert.Equal("0x1", tracks[1].NativeId);
        Assert.Equal("eng", tracks[0].Language);
        Assert.Equal("fra", tracks[1].Language);
        Assert.All(tracks.Skip(2), track =>
        {
            Assert.Null(track.NativeId);
            Assert.Null(track.Language);
        });
        var empty = Parse("""{"streams":[{"index":0,"id":"","tags":{"language":""}}]}""").Tracks[0];
        Assert.Equal("", empty.NativeId);
        Assert.Equal("", empty.Language);
    }

    /// <summary>
    ///     Missing and explicitly unknown geometry and timing stay unknown rather than becoming square pixels, silence or
    ///     zero duration.
    /// </summary>
    [Fact]
    public void UnknownFieldsRemainExplicit()
    {
        var track = Parse("""
                          {"streams":[{"index":0,"codec_type":"video","codec_name":"N/A","width":0,"height":null,
                            "sample_rate":"0","channels":0,"sample_aspect_ratio":"0:1","time_base":"0/0",
                            "r_frame_rate":"0/0","avg_frame_rate":"N/A","start_pts":"N/A","duration_ts":null,
                            "start_time":"N/A","duration":null}],"format":{"duration":20}}
                          """).Tracks[0];
        Assert.Null(track.CodecName);
        Assert.Null(track.Width);
        Assert.Null(track.Height);
        Assert.Null(track.SampleRate);
        Assert.Null(track.Channels);
        Assert.Null(track.SampleAspectRatio);
        Assert.Null(track.TimeBase);
        Assert.Null(track.NominalFrameRate);
        Assert.Null(track.AverageFrameRate);
        Assert.Null(track.StartTimestamp);
        Assert.Null(track.DurationTimestamp);
        Assert.Null(track.StartTime);
        Assert.Null(track.Duration);
        Assert.Null(track.IsDefault);
    }

    /// <summary>Known zero timing remains distinct from missing timing, and audio-only media does not gain a video track.</summary>
    [Fact]
    public void AudioOnlyKnownZeroIsRetained()
    {
        var result = Parse("""
                           {"streams":[{"index":2,"codec_type":"audio","start_pts":0,"duration_ts":0,
                             "start_time":0,"duration":"0","disposition":{"default":0}}],"format":{"duration":0}}
                           """);
        var audio = Assert.Single(result.Tracks);
        Assert.Equal(DecodedMediaKind.Audio, audio.Kind);
        Assert.Equal(0, audio.StartTimestamp);
        Assert.Equal(0, audio.DurationTimestamp);
        Assert.Equal(TimeSpan.Zero, audio.StartTime);
        Assert.Equal(TimeSpan.Zero, audio.Duration);
        Assert.Equal(TimeSpan.Zero, result.Duration);
        Assert.Empty(Parse("{\"streams\":[]}").Tracks);
    }

    /// <summary>
    ///     Decimal starts truncate toward zero while exact integer PTS remains unchanged, including negative sub-tick
    ///     starts.
    /// </summary>
    /// <param name="seconds">Independent signed decimal source text.</param>
    /// <param name="expectedTicks">Expected toward-zero tick result.</param>
    [Theory]
    [InlineData("-0.00000019", -1L)]
    [InlineData("-1e-100", 0L)]
    [InlineData("+1.23456789", 12345678L)]
    [InlineData("-922337203685.4775807", -long.MaxValue)]
    public void SignedDecimalRoundingIsExplicit(string seconds, long expectedTicks)
    {
        var result = Parse("{\"streams\":[{\"index\":0,\"start_pts\":-1,\"start_time\":\"" + seconds + "\"}]}");
        Assert.Equal(TimeSpan.FromTicks(expectedTicks), result.Tracks[0].StartTime);
        Assert.Equal(-1, result.Tracks[0].StartTimestamp);
    }

    /// <summary>Rejects malformed or duplicate stream identities without silently dropping or renumbering entries.</summary>
    /// <param name="json">An independently malformed response.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"streams\":[],\"streams\":[]}")]
    [InlineData("{\"streams\":[{}]}")]
    [InlineData("{\"streams\":[{\"index\":\"0\"}]}")]
    [InlineData("{\"streams\":[{\"index\":-1}]}")]
    [InlineData("{\"streams\":[{\"index\":0},{\"index\":0}]}")]
    [InlineData("{\"streams\":[{\"index\":0,\"index\":1}]}")]
    public void InvalidIdentityIsRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => Parse(json));
    }

    /// <summary>Known malformed fields cannot masquerade as unknown metadata, including signed timing and rational edge cases.</summary>
    /// <param name="field">Malformed fields in an otherwise valid stream.</param>
    [Theory]
    [InlineData("\"codec_name\":true")]
    [InlineData("\"id\":1")]
    [InlineData("\"id\":\"0x1\",\"id\":\"0x2\"")]
    [InlineData("\"tags\":[]")]
    [InlineData("\"tags\":{},\"tags\":{}")]
    [InlineData("\"tags\":{\"language\":true}")]
    [InlineData("\"tags\":{\"language\":\"eng\",\"language\":\"fra\"}")]
    [InlineData("\"codec_type\":\"audio\",\"codec_type\":\"video\"")]
    [InlineData("\"sample_rate\":\"48e3\"")]
    [InlineData("\"channels\":-1")]
    [InlineData("\"width\":1.5")]
    [InlineData("\"time_base\":\"1/0\"")]
    [InlineData("\"sample_aspect_ratio\":\"1/1\"")]
    [InlineData("\"r_frame_rate\":\"-1/1000\"")]
    [InlineData("\"avg_frame_rate\":\"1/2/3\"")]
    [InlineData("\"duration_ts\":-1")]
    [InlineData("\"start_pts\":9223372036854775808")]
    [InlineData("\"duration\":\"-1e-100\"")]
    [InlineData("\"start_time\":\"-+1\"")]
    [InlineData("\"start_time\":\"NaN\"")]
    [InlineData("\"start_time\":\"1e100\"")]
    [InlineData("\"disposition\":[]")]
    [InlineData("\"disposition\":{\"default\":2}")]
    [InlineData("\"disposition\":{\"default\":0,\"default\":1}")]
    public void MalformedFieldsAreRejected(string field)
    {
        Assert.Throws<InvalidDataException>(() => Parse("{\"streams\":[{\"index\":0," + field + "}]}"));
    }

    /// <summary>Container metadata receives validation even when no stream needs a duration fallback.</summary>
    [Fact]
    public void ContainerValidationDoesNotDependOnTrackTiming()
    {
        Assert.Throws<InvalidDataException>(() => Parse("{\"streams\":[],\"format\":null}"));
        Assert.Throws<InvalidDataException>(() => Parse("{\"streams\":[],\"format\":{\"duration\":-1}}"));
        Assert.Throws<InvalidDataException>(() =>
            Parse("{\"streams\":[],\"format\":{\"start_time\":0,\"start_time\":1}}"));
    }

    /// <summary>Enforces inclusive JSON and stream budgets and a separate bounded metadata-string limit.</summary>
    [Fact]
    public void MetadataBudgetsRejectExcessWithoutTruncation()
    {
        Assert.Empty(Parse("{\"streams\":[]}".PadRight(FfmpegMediaProbe.MaximumJsonBytes)).Tracks);
        Assert.Throws<InvalidDataException>(() =>
            FfmpegMediaProbe.Parse(new byte[FfmpegMediaProbe.MaximumJsonBytes + 1],
                TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            FfmpegMediaProbe.Parse(ReadOnlyMemory<byte>.Empty, TestContext.Current.CancellationToken));
        var streams = string.Join(',', Enumerable.Range(0, FfmpegMediaProbe.MaximumStreams)
            .Select(index => "{\"index\":" + index.ToString(CultureInfo.InvariantCulture) + "}"));
        Assert.Equal(FfmpegMediaProbe.MaximumStreams, Parse("{\"streams\":[" + streams + "]}").Tracks.Count);
        Assert.Throws<InvalidDataException>(() => Parse("{\"streams\":[" + streams + ",{\"index\":256}]}"));
        var text = new string('a', FfmpegMediaProbe.MaximumMetadataTextCharacters);
        Assert.Equal(text, Parse("{\"streams\":[{\"index\":0,\"codec_name\":\"" + text + "\"}]}").Tracks[0].CodecName);
        Assert.Throws<InvalidDataException>(() =>
            Parse("{\"streams\":[{\"index\":0,\"codec_name\":\"" + text + "a\"}]}"));
        Assert.Equal(text, Parse("{\"streams\":[{\"index\":0,\"id\":\"" + text + "\"}]}").Tracks[0].NativeId);
        Assert.Throws<InvalidDataException>(() => Parse("{\"streams\":[{\"index\":0,\"id\":\"" + text + "a\"}]}"));
        Assert.Equal(text,
            Parse("{\"streams\":[{\"index\":0,\"tags\":{\"language\":\"" + text + "\"}}]}").Tracks[0].Language);
        Assert.Throws<InvalidDataException>(() =>
            Parse("{\"streams\":[{\"index\":0,\"tags\":{\"language\":\"" + text + "a\"}}]}"));
        Assert.Throws<InvalidDataException>(() =>
            Parse("{\"streams\":[],\"extra\":" + new string('[', 8) + "0" + new string(']', 8) + "}"));
    }

    /// <summary>Result strings and collections remain independent of the mutable borrowed JSON buffer.</summary>
    [Fact]
    public void ResultOwnsItsMetadataSnapshot()
    {
        var bytes = Encoding.UTF8.GetBytes("{\"streams\":[{\"index\":3,\"codec_name\":\"h264\"}]}");
        var result = FfmpegMediaProbe.Parse(bytes, TestContext.Current.CancellationToken);
        Array.Clear(bytes);
        Assert.Equal("h264", Assert.Single(result.Tracks).CodecName);
        var list = Assert.IsAssignableFrom<IList<FfmpegMediaProbeTrack>>(result.Tracks);
        Assert.True(list.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => list.Clear());
    }

    /// <summary>Literal arguments and invariant parsing do not depend on UI culture or shell quoting.</summary>
    [Fact]
    public void CommandAndParsingRemainCultureIndependent()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var executable = Path.GetFullPath("tools/ffprobe.exe");
            var path = Path.GetFullPath("inputs/$clip;[1]&'` (take).mov");
            var start = FfmpegMediaProbe.CreateStartInfo(executable, path);
            Assert.Equal(executable, start.FileName);
            Assert.Equal(path, start.ArgumentList[^1]);
            Assert.Equal("-i", start.ArgumentList[^2]);
            Assert.DoesNotContain("-select_streams", start.ArgumentList);
            var entries =
                start.ArgumentList.Single(argument => argument.StartsWith("stream=", StringComparison.Ordinal));
            Assert.Contains("id", entries.Split(':')[0].Split(','));
            Assert.Contains("stream_tags=language", entries.Split(':'));
            Assert.False(start.UseShellExecute);
            Assert.True(start.CreateNoWindow);
            Assert.True(start.RedirectStandardOutput);
            Assert.True(start.RedirectStandardError);
            Assert.Equal("", start.Arguments);
            Assert.Equal(TimeSpan.FromTicks(12500000),
                Parse("{\"streams\":[],\"format\":{\"duration\":\"1.25\"}}").Duration);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Throws<ArgumentException>(() => FfmpegMediaProbe.CreateStartInfo("ffprobe", Path.GetFullPath("input")));
        Assert.Throws<ArgumentException>(() => FfmpegMediaProbe.CreateStartInfo(Path.GetFullPath("ffprobe"), "input"));
    }

    /// <summary>Pre-cancellation retains caller identity and avoids executable or input-path access.</summary>
    [Fact]
    public async Task CancellationPrecedesProcessPreparation()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var parsed = Assert.ThrowsAny<OperationCanceledException>(() =>
            FfmpegMediaProbe.Parse(ReadOnlyMemory<byte>.Empty, canceled.Token));
        Assert.Equal(canceled.Token, parsed.CancellationToken);
        var prepared = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FfmpegMediaProbe.ReadAsync("", "", canceled.Token).AsTask());
        Assert.Equal(canceled.Token, prepared.CancellationToken);
        var optional = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FfmpegMediaProbe.TryReadAsync("", "", canceled.Token).AsTask());
        Assert.Equal(canceled.Token, optional.CancellationToken);
    }

    /// <summary>Only valid no-stream JSON and the exact unrecognized-format diagnostic permit provider fallback.</summary>
    [Fact]
    public void UnrecognizedEnvelopeAllowsFallbackWithoutClaimingValidMedia()
    {
        var measured = new MediaProcessResult(1, "clip.vid: Invalid data found when processing input\r\n",
            Encoding.UTF8.GetBytes("{\r\n\r\n}\r\n"));
        Assert.Null(FfmpegMediaProbe.InterpretResult(measured, true, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            FfmpegMediaProbe.InterpretResult(measured, false, TestContext.Current.CancellationToken));
        var emptyStreams = new MediaProcessResult(1, "Invalid data found when processing input",
            Encoding.UTF8.GetBytes("{\"streams\":[]}"));
        Assert.Null(FfmpegMediaProbe.InterpretResult(emptyStreams, true, TestContext.Current.CancellationToken));
        var success = new MediaProcessResult(0, "", Encoding.UTF8.GetBytes("{\"streams\":[]}"));
        Assert.Empty(Assert
            .IsType<FfmpegMediaProbeResult>(
                FfmpegMediaProbe.InterpretResult(success, true, TestContext.Current.CancellationToken)).Tracks);
    }

    /// <summary>Recognized streams, malformed JSON and independent diagnostics remain errors rather than codec misses.</summary>
    /// <param name="json">The simulated completed stdout.</param>
    /// <param name="diagnostic">The independently authored stderr.</param>
    [Theory]
    [InlineData("{\"streams\":[{\"index\":0,\"codec_type\":\"video\"}]}",
        "clip: Invalid data found when processing input")]
    [InlineData("{\"streams\":[{}]}", "clip: Invalid data found when processing input")]
    [InlineData("not JSON", "clip: Invalid data found when processing input")]
    [InlineData("[]", "clip: Invalid data found when processing input")]
    [InlineData("{\"streams\":null}", "clip: Invalid data found when processing input")]
    [InlineData("{\"streams\":[],\"streams\":[]}", "clip: Invalid data found when processing input")]
    [InlineData("{\"format\":{\"duration\":-1}}", "clip: Invalid data found when processing input")]
    [InlineData("{}", "clip: Permission denied")]
    [InlineData("{}", "clip: Invalid data found when processing input (extra detail)")]
    [InlineData("{}", "Permission denied\nclip: Invalid data found when processing input")]
    public void FailedRecognitionEvidenceIsNotSilentlyAccepted(string json, string diagnostic)
    {
        var result = new MediaProcessResult(1, diagnostic, Encoding.UTF8.GetBytes(json));
        Assert.Throws<InvalidDataException>(() =>
            FfmpegMediaProbe.InterpretResult(result, true, TestContext.Current.CancellationToken));
    }

    /// <summary>Input access is checked before process creation, so a missing file cannot become a provider miss.</summary>
    [Fact]
    public async Task OptionalProbePreservesMissingInputFailure()
    {
        var missing = Path.Combine(Path.GetTempPath(), "multitool-absent-probe-" + Guid.NewGuid().ToString("N"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => FfmpegMediaProbe.TryReadAsync(
            Path.GetFullPath("not-an-installed-ffprobe"), missing, TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>Parses an independently authored synthetic response without reflection-based serialization.</summary>
    /// <param name="json">The complete response text.</param>
    /// <returns>The owned parse result.</returns>
    private static FfmpegMediaProbeResult Parse(string json)
    {
        return FfmpegMediaProbe.Parse(Encoding.UTF8.GetBytes(json), TestContext.Current.CancellationToken);
    }
}
