// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks analytic span extraction independently of time sampling and output-format policies.</summary>
public sealed class SceneBSplineSegmentsTests
{
    private static readonly double[] ConstantControls = [6, 6, 6, 6];
    private static readonly double[] FirstLinearControls = [0, 2, 4, 6];
    private static readonly double[] SecondLinearControls = [6, 3, 0, -3];
    private static readonly double[] QuadraticControls = [0, 2, 2, 0];
    private static readonly double[] FirstClampedControls = [0, 0, 4, 4];
    private static readonly double[] LastClampedControls = [4, 4, 0, 0];
    private static readonly double[] InteriorControls = [3, 4, 8, 8];
    private static readonly double[] UnchangedDestination = [1, 2, 3, 4];

    /// <summary>Degree zero and linear spans elevate analytically while retaining each distinct source interval.</summary>
    [Fact]
    public void ConstantAndLinearSpansElevateToCubic()
    {
        var output = new double[4];
        var constant = new SceneBSplineCurve(0, 1, 10, 40, [0, 6, -3]);
        SceneBSplineSegments.GetCubicBezierSpan(constant, 1, output, TestContext.Current.CancellationToken);
        Assert.Equal(ConstantControls, output);
        var linear = new SceneBSplineCurve(1, 1, 10, 40, [0, 6, -3]);
        SceneBSplineSegments.GetCubicBezierSpan(linear, 0, output, TestContext.Current.CancellationToken);
        Assert.Equal(FirstLinearControls, output);
        SceneBSplineSegments.GetCubicBezierSpan(linear, 1, output, TestContext.Current.CancellationToken);
        Assert.Equal(SecondLinearControls, output);
    }

    /// <summary>A clamped quadratic Bézier segment uses the exact degree-elevation control weights.</summary>
    [Fact]
    public void QuadraticSpanUsesAnalyticDegreeElevation()
    {
        var curve = new SceneBSplineCurve(2, 1, -3, 7, [0, 3, 0]);
        var output = new double[4];
        SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output, TestContext.Current.CancellationToken);
        Assert.Equal(QuadraticControls, output);
    }

    /// <summary>
    ///     A four-control clamped cubic already is Bézier and retains control-major vector ordering and destination
    ///     tails.
    /// </summary>
    [Fact]
    public void ClampedCubicVectorRetainsControlOrdering()
    {
        float[] source = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
        var curve = new SceneBSplineCurve(3, 3, 0, 1, source);
        var output = new double[13];
        output[12] = 99;
        SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output, TestContext.Current.CancellationToken);
        for (var index = 0; index < source.Length; index++)
        {
            Assert.Equal(source[index], output[index]);
        }

        Assert.Equal(99, output[12]);
    }

    /// <summary>Five controls form two clamped cubic spans that meet with the expected endpoint values and derivatives.</summary>
    [Fact]
    public void MultipleClampedSpansRetainTheirAnalyticJoin()
    {
        var curve = new SceneBSplineCurve(3, 1, -1, 1, [0, 0, 8, 0, 0]);
        var first = new double[4];
        var last = new double[4];
        SceneBSplineSegments.GetCubicBezierSpan(curve, 0, first, TestContext.Current.CancellationToken);
        SceneBSplineSegments.GetCubicBezierSpan(curve, 1, last, TestContext.Current.CancellationToken);
        Assert.Equal(FirstClampedControls, first);
        Assert.Equal(LastClampedControls, last);
        Assert.Equal(3 * (first[3] - first[2]), 3 * (last[1] - last[0]));
    }

    /// <summary>
    ///     A fully interior uniform cubic span uses neighboring controls with sixth and third weights, independent of
    ///     endpoint repetition.
    /// </summary>
    [Fact]
    public void InteriorSpanUsesUniformCubicWeights()
    {
        var curve = new SceneBSplineCurve(3, 1, 0, 5, [0, 0, 6, 0, 12, 0, 0, 0]);
        var output = new double[4];
        SceneBSplineSegments.GetCubicBezierSpan(curve, 2, output, TestContext.Current.CancellationToken);
        for (var index = 0; index < output.Length; index++)
        {
            Assert.Equal(InteriorControls[index], output[index], 12);
        }
    }

    /// <summary>
    ///     Compact controls retain the original Float32 decode before any double basis conversion, including signed-short
    ///     minimum.
    /// </summary>
    [Fact]
    public void CompactControlsUseOriginalDecodeAndCompleteComponents()
    {
        short[] source = [short.MinValue, short.MaxValue, -32767, 0];
        var curve = new SceneBSplineCurve(1, 2, 0, 1, source, 10, 2);
        var output = new double[8];
        SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output, TestContext.Current.CancellationToken);
        for (var component = 0; component < 2; component++)
        {
            var start = (double)(10 + source[component] / 32767f * 2);
            var end = (double)(10 + source[2 + component] / 32767f * 2);
            Assert.Equal(start, output[component]);
            Assert.Equal(start + (end - start) / 3d, output[2 + component]);
            Assert.Equal(start + 2d * (end - start) / 3d, output[4 + component]);
            Assert.Equal(end, output[6 + component]);
        }
    }

    /// <summary>
    ///     Outward error bounds enclose exact rational elevated controls even when thirds cannot be represented by
    ///     double.
    /// </summary>
    [Fact]
    public void ErrorBoundsEncloseExactRationalControlsWithoutAnEpsilonAllowance()
    {
        var output = new double[4];
        var errors = new double[4];
        foreach (var magnitude in new[] { 1f, float.Epsilon, float.MaxValue })
        {
            var curve = new SceneBSplineCurve(1, 1, 0, 1, [0, magnitude]);
            SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output, errors, TestContext.Current.CancellationToken);
            var exact = BinaryFraction(magnitude);
            for (var control = 0; control < 4; control++)
            {
                AssertEnclosesFraction(output[control], errors[control], exact.Numerator * control,
                    exact.Denominator * 3);
            }
        }

        float[] controls = [float.MaxValue, -float.MaxValue, float.MaxValue, -float.MaxValue];
        var cancellation = new SceneBSplineCurve(3, 1, 0, 1, controls);
        SceneBSplineSegments.GetCubicBezierSpan(cancellation, 0, output, errors, TestContext.Current.CancellationToken);
        for (var control = 0; control < 4; control++)
        {
            var exact = BinaryFraction(controls[control]);
            AssertEnclosesFraction(output[control], errors[control], exact.Numerator, exact.Denominator);
        }
    }

    /// <summary>Requesting enclosures preserves center results, with no destination writes on cancellation or overlap.</summary>
    [Fact]
    public void BoundPublicationPreservesBothDestinationsOnFailure()
    {
        var curve = new SceneBSplineCurve(3, 1, 0, 2, [0, 0, 8, 0, 0]);
        var centerOnly = new double[4];
        double[] output = [1, 2, 3, 4];
        double[] errors = [1, 2, 3, 4];
        Assert.Throws<OperationCanceledException>(() => SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output,
            errors,
            new CancellationToken(true)));
        Assert.Equal(UnchangedDestination, output);
        Assert.Equal(UnchangedDestination, errors);
        Assert.Throws<ArgumentException>(() => SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output, output,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output,
            errors.AsSpan(0, 3),
            TestContext.Current.CancellationToken));
        Assert.Equal(UnchangedDestination, output);
        Assert.Equal(UnchangedDestination, errors);
        SceneBSplineSegments.GetCubicBezierSpan(curve, 0, centerOnly, TestContext.Current.CancellationToken);
        SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output, errors, TestContext.Current.CancellationToken);
        Assert.Equal(centerOnly, output);
        Assert.All(errors, static value => Assert.True(double.IsFinite(value) && value >= 0));
    }

    /// <summary>Canceled or invalid requests cannot partially publish controls or silently clamp a requested span.</summary>
    [Fact]
    public void CancellationAndInvalidSpanLeaveDestinationUnchanged()
    {
        var curve = new SceneBSplineCurve(3, 1, 0, 1, [0, 1, 2, 3]);
        double[] output = [1, 2, 3, 4];
        Assert.Throws<OperationCanceledException>(() => SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output,
            new CancellationToken(true)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneBSplineSegments.GetCubicBezierSpan(curve, -1, output,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneBSplineSegments.GetCubicBezierSpan(curve, 1, output,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneBSplineSegments.GetCubicBezierSpan(curve, 0, output.AsSpan(0, 3),
            TestContext.Current.CancellationToken));
        Assert.Equal(UnchangedDestination, output);
    }

    /// <summary>Checks the claimed enclosure using integer rational arithmetic rather than another floating-point comparison.</summary>
    /// <param name="center">The returned double center.</param>
    /// <param name="error">The claimed nonnegative absolute error.</param>
    /// <param name="numerator">The exact expected value's numerator.</param>
    /// <param name="denominator">The exact expected value's positive denominator.</param>
    private static void AssertEnclosesFraction(double center, double error, BigInteger numerator,
        BigInteger denominator)
    {
        Assert.True(double.IsFinite(center) && double.IsFinite(error) && error >= 0);
        var actual = BinaryFraction(center);
        var bound = BinaryFraction(error);
        var common = actual.Denominator * bound.Denominator;
        var scaledCenter = actual.Numerator * bound.Denominator;
        var scaledError = bound.Numerator * actual.Denominator;
        Assert.True((scaledCenter - scaledError) * denominator <= numerator * common);
        Assert.True((scaledCenter + scaledError) * denominator >= numerator * common);
    }

    /// <summary>Decodes the exact binary rational represented by a finite double, including subnormal error bounds.</summary>
    /// <param name="value">The finite stored value.</param>
    /// <returns>Its signed numerator and positive power-of-two denominator.</returns>
    private static (BigInteger Numerator, BigInteger Denominator) BinaryFraction(double value)
    {
        var bits = BitConverter.DoubleToUInt64Bits(value);
        var exponent = (int)((bits >> 52) & 0x7ff);
        var mantissa = bits & 0x000fffffffffffffUL;
        var power = -1074;
        if (exponent != 0)
        {
            mantissa |= 1UL << 52;
            power = exponent - 1023 - 52;
        }

        var numerator = new BigInteger(mantissa);
        if (bits >> 63 != 0)
        {
            numerator = -numerator;
        }

        return power >= 0 ? (numerator << power, BigInteger.One) : (numerator, BigInteger.One << -power);
    }
}
