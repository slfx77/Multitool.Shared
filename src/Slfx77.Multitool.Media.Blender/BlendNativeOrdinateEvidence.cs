// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Reports the cubic handle ordinates <see cref="BlendAnimationNativeOrdinates" /> wrote as zero derivatives on
///     one curve.
/// </summary>
/// <param name="Count">The number of zeroed derivatives; zero when the curve's buffers were returned unchanged.</param>
/// <param name="MaximumSpacingRatio">
///     An outward bound on the largest removed Bezier control displacement divided by the Float32
///     spacing of its key in the displacement's direction; never above
///     <see cref="BlendAnimationNativeOrdinates.MaximumSpacingRatio" />.
/// </param>
/// <param name="MaximumDisplacement">
///     An outward bound on the largest removed control displacement, the derivative times one third
///     of the exact Float32 key interval, in the curve's component units.
/// </param>
/// <param name="WorstSeconds">The key time, in seconds, of the ordinate with the largest removed displacement.</param>
internal readonly record struct BlendNativeOrdinateEvidence(
    int Count,
    double MaximumSpacingRatio,
    double MaximumDisplacement,
    float WorstSeconds);
