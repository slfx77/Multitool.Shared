namespace Slfx77.Multitool.Core.Media;

/// <summary>Identifies a successfully aligned session seek and its sample generation.</summary>
/// <param name="Position">Actual timestamp on the common media timeline.</param>
/// <param name="Selection">The selected aligned tracks.</param>
/// <param name="Generation">Session generation identifying subsequent samples.</param>
public sealed record DecodedMediaSeekResult(TimeSpan Position, DecodedMediaTrackSelection Selection, long Generation);
