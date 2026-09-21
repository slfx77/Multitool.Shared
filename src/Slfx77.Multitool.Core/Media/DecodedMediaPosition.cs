namespace Slfx77.Multitool.Core.Media;

/// <summary>Reports the decoder's actual aligned position after preroll and track selection.</summary>
/// <param name="Position">Actual timestamp on the common media timeline.</param>
/// <param name="Selection">The selected aligned tracks.</param>
public sealed record DecodedMediaPosition(TimeSpan Position, DecodedMediaTrackSelection Selection);
