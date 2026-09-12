namespace Slfx77.Multitool.Core.Media;

/// <summary>The minimum and maximum normalized amplitude of one channel in one time bin.</summary>
/// <param name="Minimum">The least amplitude, including negative peaks.</param>
/// <param name="Maximum">The greatest amplitude, including positive peaks.</param>
public readonly record struct AudioWaveformPeak(float Minimum, float Maximum);
