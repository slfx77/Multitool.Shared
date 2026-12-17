// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Shared outward arithmetic for finite stored Float32 TRS interpolation and construction.</summary>
public static class SceneTrsBoundArithmetic
{
    /// <summary>Binary32 nearest-even unit roundoff with gradual underflow.</summary>
    public const double UnitRoundoff = 1d / 16_777_216;

    /// <summary>Bounds a stored binary32 time fraction at finite Float32 playback seconds within the shared SLERP premise.</summary>
    /// <param name="first">Stored first second.</param>
    /// <param name="last">Stored later second.</param>
    /// <returns>Maximum absolute fraction error relative to exact stored-key seconds.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exact adjacency proves there is no representable interior playback second.")]
    public static double FractionError(float first, float last)
    {
        if (!float.IsFinite(first) || !float.IsFinite(last) || !(first < last))
        {
            throw new NotSupportedException("A stored-time sampler requires finite increasing stored seconds.");
        }

        // The admitted sampler selects an exact stored key before forming the fraction. Adjacent binary32 keys have
        // no representable interior playback second: the first uses 0 / delta, while the last selects its own
        // key (or the following interval with amount zero). Both are exact endpoint interpolation, even for
        // 0 and float.Epsilon. This says nothing about an imagined binary64 playback time between these keys.
        if (MathF.BitIncrement(first) == last)
        {
            return 0;
        }

        var duration = Bound.Exact(last) - Bound.Exact(first);
        // With gradual underflow, every binary32 number is an integer multiple of float.Epsilon. A positive
        // difference below the minimum normal value is exactly representable, as are all interior numerators.
        // For a nonzero numerator the quotient is >= 2^-23, hence normal; only its final division rounds.
        if (duration.High < MathF.ScaleB(1, -126))
        {
            return UnitRoundoff;
        }

        // Both native subtractions have this absolute error. The numerator lies in [0, duration].
        var differenceError = Round(duration.High);
        var lower = (Bound.Exact(duration.Low) - Bound.Exact(differenceError)).Low;
        if (!(lower > 0))
        {
            throw new NotSupportedException("A stored-time sampler divisor can round to zero.");
        }

        var quotientMagnitude = Divide(Add(duration.High, differenceError), lower);
        var error = Add(Divide(Add(differenceError, differenceError), lower), Round(quotientMagnitude));
        if (error > 4 * UnitRoundoff)
        {
            throw new NotSupportedException("A stored-time fraction exceeds the qualified four-unit-roundoff domain.");
        }

        return error;
    }

    /// <summary>Bounds one correctly rounded binary32 result with gradual underflow.</summary>
    /// <param name="magnitude">Finite nonnegative bound on the operation result.</param>
    /// <returns>Absolute rounding error.</returns>
    public static double Round(double magnitude)
    {
        RequireFloat(magnitude);
        return Float32RoundingBound.MaximumRoundoff(-magnitude, magnitude);
    }

    /// <summary>Adds nonnegative bounds outward, preserving exact zero.</summary>
    /// <param name="first">First bound.</param>
    /// <param name="last">Second bound.</param>
    /// <returns>Outward sum.</returns>
    public static double Add(double first, double last)
    {
        if (first == 0)
        {
            return last;
        }

        return last == 0 ? first : (Bound.Exact(first) + Bound.Exact(last)).High;
    }

    /// <summary>Multiplies nonnegative bounds outward, preserving exact zero.</summary>
    /// <param name="first">First bound.</param>
    /// <param name="last">Second bound.</param>
    /// <returns>Outward product.</returns>
    public static double Multiply(double first, double last)
    {
        return first == 0 || last == 0 ? 0 : (Bound.Exact(first) * Bound.Exact(last)).High;
    }

    /// <summary>Divides by a proved positive bound.</summary>
    /// <param name="value">Nonnegative numerator.</param>
    /// <param name="divisor">Positive lower bound.</param>
    /// <returns>Outward quotient.</returns>
    private static double Divide(double value, double divisor)
    {
        return value == 0 ? 0 : (Bound.Exact(value) / Bound.Exact(divisor)).High;
    }

    /// <summary>Refuses possible runtime overflow before returning a certificate.</summary>
    /// <param name="magnitude">Outward bound on an actual binary32 intermediate.</param>
    private static void RequireFloat(double magnitude)
    {
        if (!double.IsFinite(magnitude) || magnitude > float.MaxValue)
        {
            throw new NotSupportedException("Stored TRS arithmetic may overflow binary32.");
        }
    }
}
