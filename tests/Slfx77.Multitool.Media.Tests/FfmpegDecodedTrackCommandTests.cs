using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks exact selected-stream commands and narrowly classified decoder absence without launching a process.</summary>
public sealed class FfmpegDecodedTrackCommandTests
{
    /// <summary>
    ///     The metadata-first tee admits large raw packets without extra buffering and preserves the original timestamp
    ///     domain.
    /// </summary>
    [Fact]
    public void VideoCommandRetainsOriginalTimeAndMetadataFirstOrdering()
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "source folder", "name [4].mp4"));
        var command = FfmpegDecodedTrackCommand.Create("owned-ffmpeg", path, Video(), 64);
        var arguments = command.ArgumentList.ToArray();
        Assert.False(command.UseShellExecute);
        Assert.True(command.CreateNoWindow);
        Assert.True(command.RedirectStandardOutput);
        Assert.True(command.RedirectStandardError);
        Assert.False(command.RedirectStandardInput);
        Assert.Empty(command.Arguments);
        Assert.Equal(path, Value(arguments, "-i"));
        Assert.Equal("0:4", Value(arguments, "-map"));
        Assert.Equal("passthrough", Value(arguments, "-fps_mode"));
        Assert.Equal("demux", Value(arguments, "-enc_time_base"));
        Assert.Equal("rgba", Value(arguments, "-pix_fmt"));
        Assert.Equal("disabled", Value(arguments, "-avoid_negative_ts"));
        Assert.Contains("-copyts", arguments);
        Assert.Equal("[f=framehash:hash=sha256]pipe:2|[f=rawvideo]pipe:1", arguments[^1]);
        Assert.DoesNotContain("-ss", arguments);
        Assert.DoesNotContain("-r", arguments);
        Assert.DoesNotContain("-start_at_zero", arguments);
        Assert.DoesNotContain("-noautorotate", arguments);
    }

    /// <summary>PCM output preserves the declared rate and channel count with one stream and one bounded encoder thread.</summary>
    [Fact]
    public void AudioCommandPreservesDeclaredPcmLayout()
    {
        var track = Video() with
        {
            CodecType = "audio", CodecName = "pcm_s16le", SampleRate = 48000, Channels = 2, Width = null,
            Height = null
        };
        var command = FfmpegDecodedTrackCommand.Create("owned-ffmpeg", Path.GetFullPath("source.wav"), track, 65536);
        var arguments = command.ArgumentList.ToArray();
        Assert.Equal("pcm_f32le", Value(arguments, "-c:a"));
        Assert.Equal("48000", Value(arguments, "-ar"));
        Assert.Equal("2", Value(arguments, "-ac"));
        Assert.Equal("1", Value(arguments, "-threads:a"));
        Assert.Equal("[f=framehash:hash=sha256]pipe:2|[f=f32le]pipe:1", arguments[^1]);
        Assert.DoesNotContain("-fps_mode", arguments);
    }

    /// <summary>Source admission rejects oversized geometry and unknown audio layout before creating a decoder.</summary>
    [Fact]
    public void SourceBoundsAndSelectedLayoutAreRequired()
    {
        var path = Path.GetFullPath("source.media");
        Assert.Throws<InvalidDataException>(() => FfmpegDecodedTrackCommand.Create("ffmpeg", path, Video(), 63));
        Assert.Throws<InvalidDataException>(() => FfmpegDecodedTrackCommand.Create("ffmpeg", path,
            Video() with { Width = int.MaxValue, Height = int.MaxValue }, int.MaxValue));
        Assert.Throws<NotSupportedException>(() => FfmpegDecodedTrackCommand.Create("ffmpeg", path,
            Video() with { CodecType = "audio", SampleRate = 48000, Channels = null }, 1024));
        Assert.Throws<NotSupportedException>(() => FfmpegDecodedTrackCommand.Create("ffmpeg", path,
            Video() with { CodecType = "subtitle" }, 1024));
        Assert.Throws<ArgumentException>(() =>
            FfmpegDecodedTrackCommand.Create("ffmpeg", "relative.mp4", Video(), 1024));
    }

    /// <summary>
    ///     Only complete known messages naming the selected codec or stream permit the unavailable-decoder
    ///     classification.
    /// </summary>
    /// <param name="diagnostic">A bounded process diagnostic.</param>
    /// <param name="expected">Whether it explicitly reports the selected decoder absent.</param>
    [Theory]
    [InlineData("Decoding requested, but no decoder found for: rawvideo", true)]
    [InlineData("[vist#0:4/rawvideo @ 123] Decoding requested, but no decoder found for: rawvideo", true)]
    [InlineData("[vist#0:5/rawvideo @ 123] Decoding requested, but no decoder found for: rawvideo", false)]
    [InlineData("Decoder (codec rawvideo) not found for input stream #0:4", true)]
    [InlineData("Decoder (codec rawvideo) not found for input stream #0:5", false)]
    [InlineData("Decoding requested, but no decoder found for: h264", false)]
    [InlineData("[rawvideo @ 123] Invalid buffer size, packet size 1 < expected frame_size 64", false)]
    [InlineData("Error while decoding stream #0:4: Invalid data found when processing input", false)]
    [InlineData("Input file named Decoding requested, but no decoder found for: rawvideo", false)]
    [InlineData("Unknown decoder 'rawvideo'", false)]
    public void DecoderAbsenceRequiresExactEvidence(string diagnostic, bool expected)
    {
        Assert.Equal(expected, FfmpegDecodedTrackCommand.IsDecoderUnavailable(diagnostic, Video()));
    }

    /// <summary>
    ///     Unknown codec metadata permits fallback only when an explicit absence diagnostic identifies this source
    ///     stream.
    /// </summary>
    /// <param name="codec">The original unknown probe identifier.</param>
    /// <param name="kind">Selected media category.</param>
    /// <param name="diagnostic">The complete reported absence or unrelated failure.</param>
    /// <param name="expected">Whether selected decoder absence is proven.</param>
    [Theory]
    [InlineData(null, "video", "[vist#0:4/none @ 000001e7e8beee80] Decoding requested, but no decoder found for: none",
        true)]
    [InlineData("none", "video", "[vist#0:4/none @ 123] Decoding requested, but no decoder found for: none", true)]
    [InlineData("unknown", "audio", "[aist#0:4/none @ 123] Decoding requested, but no decoder found for: none", true)]
    [InlineData(null, "audio", "Decoder (codec none) not found for input stream #0:4", true)]
    [InlineData(null, "video", "Decoder (codec unknown) not found for input stream #0:4", true)]
    [InlineData(null, "video", "[vist#0:3/none @ 123] Decoding requested, but no decoder found for: none", false)]
    [InlineData(null, "video", "[aist#0:4/none @ 123] Decoding requested, but no decoder found for: none", false)]
    [InlineData(null, "video", "Decoding requested, but no decoder found for: none", false)]
    [InlineData(null, "video", "Decoder (codec none) not found for input stream #0:3", false)]
    [InlineData(null, "video", "[vist#0:4/h264 @ 123] Decoding requested, but no decoder found for: h264", false)]
    [InlineData(null, "video", "[vist#0:4/none @ 123] Decoding requested, but no decoder found for: none while reading",
        false)]
    [InlineData(null, "video",
        "[vist#0:4/none @ 123] Error while decoding stream #0:4: Invalid data found when processing input", false)]
    public void UnknownCodecRequiresExactSelectedStreamEvidence(string? codec, string kind, string diagnostic,
        bool expected)
    {
        Assert.Equal(expected,
            FfmpegDecodedTrackCommand.IsDecoderUnavailable(diagnostic,
                Video() with { CodecName = codec, CodecType = kind }));
    }

    /// <summary>Transport fallback names only a required component explicitly missing from this FFmpeg command.</summary>
    /// <param name="kind">Selected media category.</param>
    /// <param name="diagnostic">Exact missing-component grammar or an ordinary failure.</param>
    /// <param name="capability">The expected missing requirement, or null when absence is not proven.</param>
    [Theory]
    [InlineData("video", "[vost#0:0 @ 123] Unknown encoder 'rawvideo'", "encoder:rawvideo")]
    [InlineData("audio", "Unknown encoder 'pcm_f32le'", "encoder:pcm_f32le")]
    [InlineData("video", "Unknown encoder 'pcm_f32le'", null)]
    [InlineData("video", "Unknown encoder 'h264'", null)]
    [InlineData("video", "Unknown decoder 'rawvideo'", null)]
    [InlineData("video", "Error opening output files: Encoder not found", null)]
    [InlineData("video", "[AVFormatContext @ 123] Requested output format 'framehash' is not known.",
        "muxer:framehash")]
    [InlineData("audio", "Requested output format 'tee' is not known.", "muxer:tee")]
    [InlineData("video", "Requested output format 'rawvideo' is not known.", "muxer:rawvideo")]
    [InlineData("audio", "Requested output format 'f32le' is not known.", "muxer:f32le")]
    [InlineData("audio", "Requested output format 'rawvideo' is not known.", null)]
    [InlineData("video", "Requested output format 'avi' is not known.", null)]
    [InlineData("video", "Input file named Unknown encoder 'rawvideo'", null)]
    [InlineData("video", "[out#0/tee @ 123] Could not write header (incorrect codec parameters ?): Invalid argument",
        null)]
    [InlineData("video", "Unrecognized option 'fps_mode'.\nError splitting the argument list: Option not found",
        "option:fps_mode")]
    [InlineData("audio", "Unrecognized option 'fps_mode'.\nError splitting the argument list: Option not found", null)]
    [InlineData("video", "Unrecognized option 'enc_time_base'.\nError splitting the argument list: Option not found",
        "option:enc_time_base")]
    [InlineData("video", "Unrecognized option 'fps_mode'.", null)]
    [InlineData("video", "Unrecognized option 'made_up'.\nError splitting the argument list: Option not found", null)]
    [InlineData("video", "Error setting option fps_mode to value passthrough", null)]
    [InlineData("video", "[vost#0:0/rawvideo @ 123] Invalid time base: demux", "option:enc_time_base=demux")]
    [InlineData("audio", "Invalid time base: demux", null)]
    [InlineData("video", "Invalid time base: 1/0", null)]
    public void TransportAbsenceRequiresAProvenRequiredComponent(string kind, string diagnostic, string? capability)
    {
        Assert.Equal(capability is not null,
            FfmpegDecodedTrackCommand.TryGetUnavailableTransport(diagnostic, Video() with { CodecType = kind },
                out var actual));
        Assert.Equal(capability, actual);
    }

    /// <summary>Structured absence retains both its transport distinction and the exact bounded diagnostic evidence.</summary>
    [Fact]
    public void UnavailableExceptionPreservesOriginalDiagnosticsAndCause()
    {
        const string diagnostic = "[vost#0:0 @ 123] Unknown encoder 'rawvideo'\nError selecting an encoder\n";
        var cause = new InvalidDataException("No framehash header.");
        var failure = new FfmpegDecoderUnavailableException(4, "h264", cause, "encoder:rawvideo", diagnostic);
        Assert.Same(cause, failure.InnerException);
        Assert.Equal("encoder:rawvideo", failure.TransportCapability);
        Assert.Equal(diagnostic, failure.StandardError);
    }

    /// <summary>Builds a tiny independently declared source stream with an absolute index distinct from its output index.</summary>
    /// <returns>Four-by-four source video with an 800 ms presentation.</returns>
    private static FfmpegMediaProbeTrack Video()
    {
        return new FfmpegMediaProbeTrack(4, "video", "rawvideo", null, null, 4, 4, null, null,
            new FfmpegMediaProbeRational(1, 1), new FfmpegMediaProbeRational(1, 100), 0, 80, TimeSpan.Zero,
            TimeSpan.FromMilliseconds(800), null, null, true);
    }

    /// <summary>Reads one option's adjacent value for assertions about argument-list boundaries.</summary>
    /// <param name="arguments">The exact generated argument sequence.</param>
    /// <param name="option">The required invariant option.</param>
    /// <returns>The following value, failing the test if the option is absent.</returns>
    private static string Value(string[] arguments, string option)
    {
        var index = Array.IndexOf(arguments, option);
        Assert.InRange(index, 0, arguments.Length - 2);
        return arguments[index + 1];
    }
}
