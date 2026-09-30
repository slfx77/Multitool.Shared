// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds one round-to-nearest Float32 store over its complete independently enclosed runtime input box.</summary>
internal static class SceneGranny1SrtFloat32StoreBound
{
    /// <summary>Returns a conservative absolute rounding radius, or infinity when a finite store is not proved.</summary>
    /// <param name="low">Inclusive input lower bound, including every preceding arithmetic and source error.</param>
    /// <param name="high">Inclusive input upper bound, including every preceding arithmetic and source error.</param>
    /// <returns>Half the largest relevant binary32 spacing, exactly representable in binary64, or positive infinity.</returns>
    /// <remarks>
    /// Round-to-nearest is monotone and symmetric in magnitude. Binary32 spacings are nondecreasing with magnitude.
    /// If the largest magnitude rounds upward or exactly to a Float32 endpoint, only its preceding spacing is
    /// required. In particular, an interval ending exactly at a power of two does not reach the larger spacing
    /// above it. Otherwise the following spacing bounds the partial rounding cell. The finite maximum's virtual
    /// successor has the same spacing as its predecessor; finite endpoint casts prove that the overflow midpoint
    /// is not reached. Adjacent Float32 differences and their halves are exact binary64 powers of two, including
    /// half the minimum Float32 subnormal. This assumes round-to-nearest with gradual underflow, not FTZ/DAZ.
    /// The result can exceed the attained maximum for a partial cell, but never omits input uncertainty. Work and
    /// auxiliary storage are constant. No source value, derivative or engine arithmetic is changed.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "The exact finite maximum selects its virtual same-spacing successor; approximate equality could use the wrong binade.")]
    internal static double MaximumRoundoff(double low, double high)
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
