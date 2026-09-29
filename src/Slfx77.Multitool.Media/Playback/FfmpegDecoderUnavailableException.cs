namespace Slfx77.Multitool.Media.Playback;

/// <summary>
///     The selected decoder or a required raw transport capability is explicitly absent from the invoked FFmpeg
///     build.
/// </summary>
internal sealed class FfmpegDecoderUnavailableException : NotSupportedException
{
    /// <summary>
    ///     Retains the exact selected stream and underlying process failure without classifying corrupt media as
    ///     unavailable.
    /// </summary>
    /// <param name="streamIndex">The original absolute source stream index.</param>
    /// <param name="codecName">The exact recognized codec identifier, or null for an explicitly unknown source codec.</param>
    /// <param name="innerException">The original failed decoder operation.</param>
    /// <param name="transportCapability">The proven unavailable encoder, muxer or option, or null for source decoder absence.</param>
    /// <param name="standardError">The streaming owner's bounded exact diagnostic snapshot, when available.</param>
    internal FfmpegDecoderUnavailableException(int streamIndex, string? codecName, Exception innerException,
        string? transportCapability = null, string? standardError = null)
        : base(transportCapability is null
                ? $"FFmpeg has no available decoder for source stream {streamIndex} ({codecName ?? "unknown"})."
                : $"FFmpeg lacks required transport capability '{transportCapability}' for source stream {streamIndex}.",
            innerException)
    {
        TransportCapability = transportCapability;
        StandardError = standardError ?? string.Empty;
    }

    /// <summary>The invariant missing transport requirement, or null when only this source decoder is unavailable.</summary>
    internal string? TransportCapability { get; }

    /// <summary>The original bounded FFmpeg diagnostic text; no message is synthesized in place of this evidence.</summary>
    internal string StandardError { get; }
}
