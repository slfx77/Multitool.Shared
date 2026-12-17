// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Maps implicit rational B-spline boundaries to Float32 seconds with exact displacement evidence.</summary>
/// <remarks>
///     Signed source domains remain valid. A destination is responsible for its playback-clock and nonnegative-time
///     policy.
/// </remarks>
public static class SceneBSplineTimeline
{
    /// <summary>Requires a finite increasing source domain without imposing a destination time origin.</summary>
    /// <param name="curve">The immutable source curve with already validated finite endpoints.</param>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="NotSupportedException">The source domain is not finite and increasing.</exception>
    public static void RequireDomain(SceneBSplineCurve curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        if (!float.IsFinite(curve.StartSeconds) || !(curve.StopSeconds > curve.StartSeconds))
        {
            throw new NotSupportedException("A spline timeline requires a finite increasing domain.");
        }
    }

    /// <summary>Returns one rounded source boundary without accumulating successive interval additions.</summary>
    /// <param name="curve">The immutable source curve.</param>
    /// <param name="numerator">The boundary ordinal, inclusively between zero and denominator.</param>
    /// <param name="denominator">The positive number of equal source intervals.</param>
    /// <returns>The nearest Float32 representation of the computed boundary, retaining exact source endpoints.</returns>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interval count or boundary ordinal is invalid.</exception>
    public static float Time(SceneBSplineCurve curve, int numerator, int denominator)
    {
        RequireBoundary(curve, numerator, denominator);
        return numerator == 0 ? curve.StartSeconds
            : numerator == denominator ? curve.StopSeconds
            : (float)(curve.StartSeconds + ((double)curve.StopSeconds - curve.StartSeconds) * numerator / denominator);
    }

    /// <summary>Proves whether a Float32 boundary equals the exact rational source knot across all source exponents.</summary>
    /// <param name="curve">The immutable source curve.</param>
    /// <param name="time">The finite candidate Float32 boundary.</param>
    /// <param name="numerator">The boundary ordinal, inclusively between zero and denominator.</param>
    /// <param name="denominator">The positive number of equal source intervals.</param>
    /// <returns>Whether the candidate has exactly zero displacement from the rational knot.</returns>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The candidate, interval count or boundary ordinal is invalid.</exception>
    public static bool IsExact(SceneBSplineCurve curve, float time, int numerator, int denominator)
    {
        RequireBoundary(curve, numerator, denominator);
        if (!float.IsFinite(time))
        {
            throw new ArgumentOutOfRangeException(nameof(time));
        }

        return Difference(curve, time, numerator, denominator).IsZero;
    }

    /// <summary>Bounds rounded boundary displacement against exact dyadic endpoints, not a second rounded calculation.</summary>
    /// <param name="curve">The immutable source curve.</param>
    /// <param name="numerator">The boundary ordinal, inclusively between zero and denominator.</param>
    /// <param name="denominator">The positive number of equal source intervals.</param>
    /// <returns>A conservative nonnegative absolute displacement in source seconds; exact knots return zero.</returns>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interval count or boundary ordinal is invalid.</exception>
    public static double ErrorBound(SceneBSplineCurve curve, int numerator, int denominator)
    {
        var difference = Difference(curve, Time(curve, numerator, denominator), numerator, denominator);
        if (difference.IsZero)
        {
            return 0;
        }

        // BigInteger-to-double, division and final scaling each receive an outward step. The integer
        // difference, rather than a subtraction of rounded knot calculations, is the exact numerator.
        var magnitude = Math.BitIncrement((double)BigInteger.Abs(difference));
        return Math.BitIncrement(Math.ScaleB(Math.BitIncrement(magnitude / denominator), -149));
    }

    /// <summary>Validates public boundary coordinates without changing their rational arithmetic.</summary>
    /// <param name="curve">The nonnull immutable source.</param>
    /// <param name="numerator">The requested inclusive boundary ordinal.</param>
    /// <param name="denominator">The positive interval count.</param>
    private static void RequireBoundary(SceneBSplineCurve curve, int numerator, int denominator)
    {
        ArgumentNullException.ThrowIfNull(curve);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(denominator);
        if (numerator < 0 || numerator > denominator)
        {
            throw new ArgumentOutOfRangeException(nameof(numerator));
        }
    }

    /// <summary>Forms the exact signed error numerator in units of the smallest positive Float32 value.</summary>
    /// <param name="curve">The immutable source endpoints.</param>
    /// <param name="time">The finite candidate boundary.</param>
    /// <param name="numerator">The source boundary ordinal.</param>
    /// <param name="denominator">The positive interval count.</param>
    /// <returns>An exact signed numerator whose denominator is denominator times 2^149.</returns>
    private static BigInteger Difference(SceneBSplineCurve curve, float time, int numerator, int denominator)
    {
        return Units(time) * denominator - Units(curve.StartSeconds) * (denominator - numerator) -
               Units(curve.StopSeconds) * numerator;
    }

    /// <summary>Expands a finite binary32 value to an integer multiple of 2^-149 without decimal conversion.</summary>
    /// <param name="value">The finite source value or rounded boundary.</param>
    /// <returns>The exact signed integer coefficient of 2^-149.</returns>
    private static BigInteger Units(float value)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        var exponent = (int)((bits >> 23) & 255);
        var significand = bits & 0x7fffff;
        var result = exponent == 0 ? significand : new BigInteger(significand | 0x800000) << (exponent - 1);
        return (bits & 0x80000000) == 0 ? result : -result;
    }
}
