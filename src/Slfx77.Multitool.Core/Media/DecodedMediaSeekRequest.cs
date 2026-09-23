namespace Slfx77.Multitool.Core.Media;

/// <summary>Changes selected tracks and their position as one coordinated decoder operation.</summary>
/// <param name="Position">Requested timestamp on the description's common timeline.</param>
/// <param name="Selection">Tracks that must be aligned before seeking completes.</param>
public sealed record DecodedMediaSeekRequest(TimeSpan Position, DecodedMediaTrackSelection Selection);
