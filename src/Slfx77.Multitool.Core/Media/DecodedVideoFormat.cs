namespace Slfx77.Multitool.Core.Media;

/// <summary>Describes the decoded pixel canvas separately from its display geometry.</summary>
/// <param name="StoredWidth">Positive width of each normalized decoded pixel buffer.</param>
/// <param name="StoredHeight">Positive height of each normalized decoded pixel buffer.</param>
/// <param name="DisplayWidth">Positive intended display width before viewport fitting.</param>
/// <param name="DisplayHeight">Positive intended display height before viewport fitting.</param>
/// <param name="PixelAspect">
///     Known positive pixel aspect ratio, or null when unknown. When provided it must agree
///     with display width times stored height divided by display height times stored width; display scaling is not applied
///     twice.
/// </param>
/// <param name="NominalFrameRate">Optional rate hint; per-frame timestamps and durations remain authoritative.</param>
public sealed record DecodedVideoFormat(
    int StoredWidth,
    int StoredHeight,
    int DisplayWidth,
    int DisplayHeight,
    (int Numerator, int Denominator)? PixelAspect = null,
    (int Numerator, int Denominator)? NominalFrameRate = null);
