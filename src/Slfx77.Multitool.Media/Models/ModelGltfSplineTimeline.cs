// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Converts implicit rational spline boundaries to Float32 seconds with explicit rounding evidence.</summary>
internal static class ModelGltfSplineTimeline
{
    /// <summary>Accepts a signed spline domain, which only a clocked channel can present here.</summary>
    /// <remarks>A clock-free channel with a negative spline start is refused by <see cref="ModelGltfTransformChannels"/>
    /// before conversion; a clocked one is converted in its signed source time and then retimed into nonnegative output
    /// time by <see cref="ModelGltfClockLowering"/>. The endpoints are already validated finite and increasing.</remarks>
    internal static void RequireDomain(SceneBSplineCurve curve)
    {
        if (!float.IsFinite(curve.StartSeconds) || !(curve.StopSeconds > curve.StartSeconds))
            throw new NotSupportedException("A spline timeline requires a finite increasing domain.");
    }

    /// <summary>Returns one rounded boundary without accumulating successive interval additions.</summary>
    internal static float Time(SceneBSplineCurve curve, int numerator, int denominator) => numerator == 0
        ? curve.StartSeconds : numerator == denominator ? curve.StopSeconds
        : (float)(curve.StartSeconds + ((double)curve.StopSeconds - curve.StartSeconds) * numerator / denominator);

    /// <summary>Proves whether a Float32 boundary equals the exact rational source knot, including widely separated exponents.</summary>
    internal static bool IsExact(SceneBSplineCurve curve, float time, int numerator, int denominator) =>
        Difference(curve, time, numerator, denominator).IsZero;

    /// <summary>Bounds boundary displacement against exact dyadic endpoints, not a second rounded time calculation.</summary>
    internal static double ErrorBound(SceneBSplineCurve curve, int numerator, int denominator)
    {
        var difference = Difference(curve, Time(curve, numerator, denominator), numerator, denominator);
        if (difference.IsZero) return 0;
        // BigInteger-to-double, division and final scaling each receive an outward step. The integer
        // difference, rather than a subtraction of rounded knot calculations, is the exact numerator.
        var magnitude = Math.BitIncrement((double)BigInteger.Abs(difference));
        return Math.BitIncrement(Math.ScaleB(Math.BitIncrement(magnitude / denominator), -149));
    }

    /// <summary>Forms the exact signed error numerator in units of the smallest positive Float32 value.</summary>
    private static BigInteger Difference(SceneBSplineCurve curve, float time, int numerator, int denominator) =>
        Units(time) * denominator - Units(curve.StartSeconds) * (denominator - numerator) - Units(curve.StopSeconds) * numerator;

    /// <summary>Expands a finite binary32 number to an integer multiple of 2^-149 without decimal conversion.</summary>
    private static BigInteger Units(float value)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        var exponent = (int)((bits >> 23) & 255);
        var significand = bits & 0x7fffff;
        BigInteger result = exponent == 0 ? significand : new BigInteger(significand | 0x800000) << (exponent - 1);
        return (bits & 0x80000000) == 0 ? result : -result;
    }
}
