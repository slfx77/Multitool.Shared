namespace Slfx77.Multitool.Media.Playback;

/// <summary>Retains one source occurrence's actual decoded admission without keeping its process or packet alive.</summary>
/// <param name="Source">The original bounded probe metadata, including the absolute stream identity.</param>
/// <param name="Header">Verified output format, or null when the decoder explicitly reports unsupported content.</param>
/// <param name="FirstTimestamp">Actual first packet time, or null for an empty or unsupported occurrence.</param>
/// <param name="UnsupportedReason">The explicit unsupported diagnostic, or null for verified content.</param>
internal sealed record FfmpegAdmittedTrack(
    FfmpegMediaProbeTrack Source,
    FfmpegFrameHashHeader? Header,
    TimeSpan? FirstTimestamp,
    string? UnsupportedReason);
