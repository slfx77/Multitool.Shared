using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Retains one detected stream's identity and metadata without asserting decoder availability.</summary>
/// <param name="StreamIndex">The absolute stream index, including intervening non-audio/video streams.</param>
/// <param name="CodecType">The reported media category, or null when unknown.</param>
/// <param name="CodecName">The recognized codec name, or null when unknown; recognition does not prove decoding support.</param>
/// <param name="SampleRate">Positive audio samples per second, or null when unknown.</param>
/// <param name="Channels">Positive audio channel count, or null when unknown.</param>
/// <param name="Width">Stored video width before aspect correction, or null when unknown.</param>
/// <param name="Height">Stored video height before aspect correction, or null when unknown.</param>
/// <param name="CodedWidth">Codec-reported coded width, or null when unknown.</param>
/// <param name="CodedHeight">Codec-reported coded height, or null when unknown.</param>
/// <param name="SampleAspectRatio">Pixel aspect ratio, or null when unknown; no square-pixel assumption is added.</param>
/// <param name="TimeBase">Exact seconds per timestamp unit, or null when unknown.</param>
/// <param name="StartTimestamp">Signed source start timestamp in TimeBase units, or null when unknown.</param>
/// <param name="DurationTimestamp">Nonnegative source duration in TimeBase units, or null when unknown.</param>
/// <param name="StartTime">
///     Reported decimal start seconds truncated toward zero to ticks, independently of authoritative
///     timestamp fields.
/// </param>
/// <param name="Duration">Reported decimal duration floored to ticks; container duration is not substituted.</param>
/// <param name="NominalFrameRate">The reported r_frame_rate hint, never an instruction to synthesize frame timestamps.</param>
/// <param name="AverageFrameRate">The reported average frame-rate hint, or null when unknown.</param>
/// <param name="IsDefault">Reported default disposition, or null when absent.</param>
/// <param name="NativeId">
///     Original container stream ID exactly as reported, or null when unavailable. This metadata
///     may repeat and does not replace the absolute stream occurrence index or establish a Windows ID namespace.
/// </param>
/// <param name="Language">Original language tag, or null when unavailable; no culture or label is substituted.</param>
public sealed record FfmpegMediaProbeTrack(
    int StreamIndex,
    string? CodecType,
    string? CodecName,
    int? SampleRate,
    int? Channels,
    int? Width,
    int? Height,
    int? CodedWidth,
    int? CodedHeight,
    FfmpegMediaProbeRational? SampleAspectRatio,
    FfmpegMediaProbeRational? TimeBase,
    long? StartTimestamp,
    long? DurationTimestamp,
    TimeSpan? StartTime,
    TimeSpan? Duration,
    FfmpegMediaProbeRational? NominalFrameRate,
    FfmpegMediaProbeRational? AverageFrameRate,
    bool? IsDefault,
    string? NativeId = null,
    string? Language = null)
{
    /// <summary>The known audio/video category, or null for other or unrecognized stream categories.</summary>
    public DecodedMediaKind? Kind => CodecType switch
    {
        "audio" => DecodedMediaKind.Audio,
        "video" => DecodedMediaKind.Video,
        _ => null
    };
}
