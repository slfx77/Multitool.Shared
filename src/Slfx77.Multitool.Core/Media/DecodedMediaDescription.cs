namespace Slfx77.Multitool.Core.Media;

/// <summary>Describes all source tracks on one common presentation timeline.</summary>
/// <param name="Tracks">Supported and unsupported track occurrences; callers must not mutate this collection.</param>
/// <param name="TimelineOrigin">Timestamp corresponding to elapsed playback position zero.</param>
/// <param name="Duration">Known presentation length, or null when unknown.</param>
/// <param name="SeekKind">Implemented coordinated seek capability.</param>
public sealed record DecodedMediaDescription(
    IReadOnlyList<DecodedMediaTrack> Tracks,
    TimeSpan TimelineOrigin,
    TimeSpan? Duration,
    DecodedMediaSeekKind SeekKind);
