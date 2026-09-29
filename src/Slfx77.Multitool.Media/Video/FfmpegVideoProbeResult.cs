namespace Slfx77.Multitool.Media.Video;

/// <summary>Describes the first selected video stream without importing application record or decoder types.</summary>
public sealed class FfmpegVideoProbeResult
{
    /// <summary>Retains metadata already validated by the bounded probe reader.</summary>
    /// <param name="streamIndex">The absolute input-stream index, used for explicit output mapping.</param>
    /// <param name="width">The positive coded width before display transforms.</param>
    /// <param name="height">The positive coded height before display transforms.</param>
    /// <param name="duration">Known stream duration, container fallback, or null when both are unknown.</param>
    internal FfmpegVideoProbeResult(int streamIndex, int width, int height, TimeSpan? duration)
    {
        StreamIndex = streamIndex;
        Width = width;
        Height = height;
        Duration = duration;
    }

    /// <summary>The absolute stream index; it is not an ordinal within the selected-video subset.</summary>
    public int StreamIndex { get; }

    /// <summary>The coded width. FFmpeg retains responsibility for sample aspect and display transforms.</summary>
    public int Width { get; }

    /// <summary>The coded height before sample-aspect normalization and automatic display transformation.</summary>
    public int Height { get; }

    /// <summary>The known duration; an unavailable duration remains null rather than a fabricated zero.</summary>
    public TimeSpan? Duration { get; }
}
