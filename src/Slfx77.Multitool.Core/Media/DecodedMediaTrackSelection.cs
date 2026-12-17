namespace Slfx77.Multitool.Core.Media;

/// <summary>Selects at most one supported video and audio occurrence.</summary>
/// <param name="VideoTrackId">Selected stable video identity, or null for no video.</param>
/// <param name="AudioTrackId">Selected stable audio identity, or null for no audio.</param>
public sealed record DecodedMediaTrackSelection(string? VideoTrackId, string? AudioTrackId);
