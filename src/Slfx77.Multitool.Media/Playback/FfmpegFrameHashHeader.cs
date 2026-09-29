namespace Slfx77.Multitool.Media.Playback;

/// <summary>The admitted format of one FFmpeg framehash version-two stream, without inferred frame timing.</summary>
/// <param name="TimeBaseNumerator">Positive numerator of the exact timestamp unit.</param>
/// <param name="TimeBaseDenominator">Positive denominator of the exact timestamp unit.</param>
/// <param name="MediaType">Exactly video or audio.</param>
/// <param name="CodecId">Exactly rawvideo or pcm_f32le.</param>
/// <param name="Width">Stored video width, or null for audio.</param>
/// <param name="Height">Stored video height, or null for audio.</param>
/// <param name="SampleRate">PCM samples per second, or null for video.</param>
/// <param name="ChannelLayout">The authored FFmpeg layout text; this is not an inferred channel count.</param>
/// <param name="SampleAspectNumerator">Optional video sample-aspect numerator, including zero when unspecified.</param>
/// <param name="SampleAspectDenominator">Optional positive video sample-aspect denominator.</param>
internal sealed record FfmpegFrameHashHeader(
    int TimeBaseNumerator,
    int TimeBaseDenominator,
    string MediaType,
    string CodecId,
    int? Width,
    int? Height,
    int? SampleRate,
    string? ChannelLayout,
    int? SampleAspectNumerator,
    int? SampleAspectDenominator);
