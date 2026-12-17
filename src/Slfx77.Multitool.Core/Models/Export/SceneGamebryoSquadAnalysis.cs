// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Reports Gamebryo Squad certificate admission without allocating emitted key arrays.</summary>
/// <param name="IsSupported">
///     Whether every accepted leaf was certified within
///     <see cref="SceneGamebryoSquadCertificate.AllowedRadians" />.
/// </param>
/// <param name="KeyCount">
///     The number of keys emission publishes: LINEAR keys, or one STEP key for a single source key;
///     zero when refused.
/// </param>
/// <param name="MaximumErrorRadians">
///     The largest outward SO(3) certificate over every accepted leaf, in radians; zero when
///     refused.
/// </param>
/// <param name="Reason">The explicit refusal reason, or null when supported.</param>
/// <param name="MaximumEstimateRadians">
///     The largest Xbox 360 hardware-estimate term over every accepted leaf, in radians, which
///     <paramref name="MaximumErrorRadians" /> already includes; zero for the PC Float32 policy and when refused.
/// </param>
public readonly record struct SceneGamebryoSquadAnalysis(
    bool IsSupported,
    int KeyCount,
    double MaximumErrorRadians,
    string? Reason,
    double MaximumEstimateRadians = 0)
{
    /// <summary>The angular certificate in degrees, rounded conservatively upward.</summary>
    public double MaximumErrorDegrees => Math.BitIncrement(
        Math.BitIncrement(MaximumErrorRadians * 180) / Math.BitDecrement(Math.PI));

    /// <summary>The largest Xbox 360 hardware-estimate term in degrees, rounded conservatively upward.</summary>
    public double MaximumEstimateDegrees => Math.BitIncrement(
        Math.BitIncrement(MaximumEstimateRadians * 180) / Math.BitDecrement(Math.PI));
}
