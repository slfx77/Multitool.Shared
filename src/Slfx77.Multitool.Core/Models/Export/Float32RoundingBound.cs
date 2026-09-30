// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds one round-to-nearest, ties-to-even binary32 conversion over a closed real input interval.</summary>
/// <remarks>
/// This bound requires gradual underflow. It does not cover FTZ/DAZ, another rounding mode, or arithmetic
/// preceding the conversion. Callers must include all preceding uncertainty in the supplied input interval.
/// Work and auxiliary storage are constant; no sampled residual is used to establish the bound.
/// </remarks>
public static class Float32RoundingBound
{
    /// <summary>Returns a conservative absolute rounding radius, or infinity when a finite conversion is not proved.</summary>
    /// <param name="low">Inclusive input lower bound, including every preceding arithmetic and source error.</param>
    /// <param name="high">Inclusive input upper bound, including every preceding arithmetic and source error.</param>
    /// <returns>
    /// Half the largest relevant binary32 spacing, exactly representable in binary64. Returns positive infinity
    /// for unordered or nonfinite inputs, or an endpoint that rounds to infinity.
    /// </returns>
    /// <remarks>
    /// Round-to-nearest is monotone and symmetric in magnitude. Binary32 spacings are nondecreasing with magnitude.
    /// If the largest magnitude rounds upward or exactly to a Float32 endpoint, only its preceding spacing is
    /// required. In particular, an interval ending exactly at a power of two does not reach the larger spacing
    /// above it. Otherwise the following spacing bounds the partial rounding cell. The finite maximum's virtual
    /// successor has the same spacing as its predecessor; finite endpoint casts prove that the overflow midpoint
    /// is not reached. Adjacent Float32 differences and their halves are exact binary64 powers of two, including
    /// half the minimum Float32 subnormal. The result may exceed the attained error for a partial cell or an exact
    /// singleton, but never omits input uncertainty. Signed zero is treated as the same numeric value.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "The exact finite maximum selects its virtual same-spacing successor; approximate equality could use the wrong binade.")]
    public static double MaximumRoundoff(double low, double high)
    {
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high ||
            !float.IsFinite((float)low) || !float.IsFinite((float)high))
            return double.PositiveInfinity;
        var magnitude = Math.Max(Math.Abs(low), Math.Abs(high));
        var rounded = (float)magnitude;
        var spacing = magnitude <= rounded || rounded == float.MaxValue
            ? (double)rounded - MathF.BitDecrement(rounded)
            : (double)MathF.BitIncrement(rounded) - rounded;
        return spacing * .5;
    }
}
