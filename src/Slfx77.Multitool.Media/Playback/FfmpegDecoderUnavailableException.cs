namespace Slfx77.Multitool.Media.Playback;

/// <summary>The selected stream's decoder is explicitly absent from the invoked FFmpeg build.</summary>
internal sealed class FfmpegDecoderUnavailableException : NotSupportedException
{
    /// <summary>Retains the exact selected stream and underlying process failure without classifying corrupt media as unavailable.</summary>
    /// <param name="streamIndex">The original absolute source stream index.</param>
    /// <param name="codecName">The exact recognized codec identifier.</param>
    /// <param name="innerException">The original failed decoder operation.</param>
    internal FfmpegDecoderUnavailableException(int streamIndex, string? codecName, Exception innerException)
        : base($"FFmpeg has no available decoder for source stream {streamIndex} ({codecName ?? "unknown"}).", innerException)
    {
    }
}
