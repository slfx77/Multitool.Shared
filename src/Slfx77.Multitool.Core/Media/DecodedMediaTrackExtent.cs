namespace Slfx77.Multitool.Core.Media;

/// <summary>Records observed source-timeline coverage separately from whether a track reached verified EOF.</summary>
/// <param name="TrackId">Stable occurrence identity within the original source.</param>
/// <param name="EndExclusive">Latest observed sample end, or null when no sample was observed.</param>
/// <param name="IsComplete">Whether this occurrence was read through actual EOF.</param>
/// <param name="UnavailableReason">Why complete coverage is unavailable, if known.</param>
/// <remarks>A complete extent with no end represents an empty track, not an unknown duration.</remarks>
public sealed record DecodedMediaTrackExtent(
    string TrackId,
    TimeSpan? EndExclusive,
    bool IsComplete,
    string? UnavailableReason = null);
