// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds one round-to-nearest, ties-to-even binary32 conversion over a closed real input interval.</summary>
/// <remarks>
///     This bound requires gradual underflow. It does not cover FTZ/DAZ, another rounding mode, or arithmetic
///     preceding the conversion. Callers must include all preceding uncertainty in the supplied input interval.
///     Work and auxiliary storage are constant; no sampled residual is used to establish the bound.
/// </remarks>
public static class Float32RoundingBound
{
    /// <summary>Returns a conservative absolute rounding radius, or infinity when a finite conversion is not proved.</summary>
    /// <param name="low">Inclusive input lower bound, including every preceding arithmetic and source error.</param>
    /// <param name="high">Inclusive input upper bound, including every preceding arithmetic and source error.</param>
    /// <returns>
    ///     Half the largest relevant binary32 spacing, exactly representable in binary64. Returns positive infinity
    ///     for unordered or nonfinite inputs, or an endpoint that rounds to infinity.
    /// </returns>
    /// <remarks>
    ///     Round-to-nearest is monotone and symmetric in magnitude. Binary32 spacings are nondecreasing with magnitude.
    ///     If the largest magnitude rounds upward or exactly to a Float32 endpoint, only its preceding spacing is
    ///     required. In particular, an interval ending exactly at a power of two does not reach the larger spacing
    ///     above it. Otherwise the following spacing bounds the partial rounding cell. The finite maximum's virtual
    ///     successor has the same spacing as its predecessor; finite endpoint casts prove that the overflow midpoint
    ///     is not reached. Adjacent Float32 differences and their halves are exact binary64 powers of two, including
    ///     half the minimum Float32 subnormal. The result may exceed the attained error for a partial cell or an exact
    ///     singleton, but never omits input uncertainty. Signed zero is treated as the same numeric value.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "The exact finite maximum selects its virtual same-spacing successor; approximate equality could use the wrong binade.")]
    public static double MaximumRoundoff(double low, double high)
    {
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high ||
            !float.IsFinite((float)low) || !float.IsFinite((float)high))
        {
            return double.PositiveInfinity;
        }

        var magnitude = Math.Max(Math.Abs(low), Math.Abs(high));
        var rounded = (float)magnitude;
        var spacing = magnitude <= rounded || rounded == float.MaxValue
            ? (double)rounded - MathF.BitDecrement(rounded)
            : (double)MathF.BitIncrement(rounded) - rounded;
        return spacing * .5;
    }

    /// <summary>Returns the maximum absolute binary32 conversion error over a complete closed input interval.</summary>
    /// <param name="low">Inclusive finite lower input bound, including all preceding arithmetic uncertainty.</param>
    /// <param name="high">Inclusive finite upper input bound, including all preceding arithmetic uncertainty.</param>
    /// <returns>The attained error radius, or positive infinity for an unordered, nonfinite or overflowing interval.</returns>
    /// <remarks>
    ///     Requires nearest-even rounding with gradual underflow, as does <see cref="MaximumRoundoff" />. This
    ///     neither removes incoming error nor identifies separate conversions. Equal rounded endpoints prove one
    ///     rounding cell, whose error is largest at an input endpoint. Otherwise the interval crosses the midpoint
    ///     immediately inward from its largest rounded endpoint magnitude. That midpoint attains half its spacing;
    ///     every other crossed gap is no larger. Partial outer cells are covered by the original endpoint errors,
    ///     including the larger spacing immediately above a power of two. Sign symmetry covers negative and
    ///     zero-crossing intervals. Endpoint differences are exact by Sterbenz's lemma or subtraction from zero;
    ///     adjacent binary32 spacing and its half are exact binary64 values. Signed zeros are numerically identical.
    ///     Work and auxiliary storage are constant, with no sampling or enumeration of representable inputs.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only identical rounded endpoints prove one conversion cell; approximate equality could omit a crossed midpoint.")]
    public static double MaximumError(double low, double high)
    {
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high ||
            !float.IsFinite((float)low) || !float.IsFinite((float)high))
        {
            return double.PositiveInfinity;
        }

        var first = (float)low;
        var last = (float)high;
        var endpoints = Math.Max(Math.Abs(first - low), Math.Abs(last - high));
        if (first.Equals(last))
        {
            return endpoints;
        }

        var largest = MathF.Max(MathF.Abs(first), MathF.Abs(last));
        var spacing = (double)largest - MathF.BitDecrement(largest);
        return Math.Max(endpoints, spacing * .5);
    }
}
