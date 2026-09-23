namespace Slfx77.Multitool.Media.Playback;

/// <summary>Preserves a positive probe ratio without reducing its source numerator or denominator.</summary>
/// <param name="Numerator">The positive source numerator.</param>
/// <param name="Denominator">The positive source denominator.</param>
public readonly record struct FfmpegMediaProbeRational(long Numerator, long Denominator);
