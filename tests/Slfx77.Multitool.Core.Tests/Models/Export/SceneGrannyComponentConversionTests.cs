// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

using LoweredCurve = (int ComponentCount, float[] Times, float[] Values,
    Slfx77.Multitool.Core.Models.SceneInterpolation Interpolation,
    Slfx77.Multitool.Core.Models.SceneInterpolation[]? SegmentInterpolations,
    double MaximumNormalizedComponentError, double MaximumAbsoluteComponentError, double Magnitude,
    double MaximumBoundaryShiftSeconds);

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks numeric Granny lowering against source boundaries and independently evaluated exact polynomials.</summary>
public sealed class SceneGrannyComponentConversionTests
{
    /// <summary>A degree-two singleton stays constant over the export window without a fabricated terminal interval.</summary>
    [Fact]
    public void SingletonQuadraticLowersWithoutInventingDuration()
    {
        var curve = new SceneGrannyCurve(2, 3, [4], [7, -3, 2]);
        var result = Lower(curve, -2, 8);
        CompareSource(curve, result, [-2, 0, 4, 8]);
        Assert.Equal(2, curve.Degree);
        Assert.Equal(0, curve.CurveDurationSeconds);
    }

    /// <summary>Every supported scalar width retains independent raw amplitudes, source knots and sampling policies.</summary>
    /// <param name="degree">The retained next-key, linear or quadratic source degree.</param>
    /// <param name="width">The original scalar count, including raw nonunit four-component controls.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 2)]
    [InlineData(0, 3)]
    [InlineData(0, 4)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(1, 4)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    [InlineData(2, 3)]
    [InlineData(2, 4)]
    public void NumericWidthsPreserveSourcePayloadAndComponentOrder(int degree, int width)
    {
        float[] times = [.25f, .75f, 1.75f];
        var controls = new float[times.Length * width];
        for (var key = 0; key < times.Length; key++)
        {
            for (var component = 0; component < width; component++)
            {
                controls[key * width + component] = (component + 1) * (key * key + 2) * (component % 2 == 0 ? 1 : -1);
            }
        }

        var curve = new SceneGrannyCurve(degree, width, times, controls, degree == 2 ? 3.5f : 0);
        var result = Lower(curve, -.5f, 2.5f);
        Assert.Equal(width, result.ComponentCount);
        Assert.Equal(result.Times.Length * width * (degree == 2 ? 3 : 1), result.Values.Length);
        Assert.Equal(times, curve.Times);
        Assert.Equal(controls, curve.ControlPoints);
        Assert.Equal(degree == 2 ? 3.5f : 0, curve.CurveDurationSeconds);
        Assert.InRange(result.MaximumNormalizedComponentError, 0,
            SceneGrannyComponentConversion.MaximumNormalizedComponentError);
        Assert.Equal(0, result.MaximumBoundaryShiftSeconds);
        CompareSource(curve, result, [-.5f, .125f, .25f, .5f, MathF.BitDecrement(.75f), .75f, 1.125f, 1.75f, 2.5f]);
        var valueOffset = degree == 2 ? width : 0;
        var valueStride = degree == 2 ? width * 3 : width;
        var magnitude = 1d;
        for (var key = 0; key < result.Times.Length; key++)
        {
            for (var component = 0; component < width; component++)
            {
                magnitude = Math.Max(magnitude,
                    Math.Abs((double)result.Values[key * valueStride + valueOffset + component]));
            }
        }

        Assert.Equal(magnitude, result.Magnitude);
        // Export owns its derived arrays; modifying them never changes the retained source.
        result.Times[0] = 99;
        result.Values[valueOffset] = 99;
        Assert.Equal(times, curve.Times);
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>Repeated next-key knots switch at the exact boundary and consume the entire equal-knot run.</summary>
    [Fact]
    public void NextKeyBoundariesPreserveExactOwnership()
    {
        var curve = new SceneGrannyCurve(0, 1, [-4, -2, -2, 0, 3], [10, 20, 30, 50, 90]);
        var result = Lower(curve, -3, 1);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        Assert.Equal(20, Sample(result, MathF.BitDecrement(-2))[0]);
        Assert.Equal(50, Sample(result, -2)[0]);
        Assert.Equal(90, Sample(result, 0)[0]);
        Assert.Equal(90, Sample(result, 100)[0]);
        Assert.Equal(0, result.MaximumAbsoluteComponentError);
        Assert.Equal(0, result.MaximumNormalizedComponentError);
    }

    /// <summary>Inclusive degree zero keeps the first equal control and discloses delayed continuous-time transitions.</summary>
    [Fact]
    public void InclusiveRepeatedKnotsRetainExactFloatOwnershipAndReportTimeShift()
    {
        float[] times = [-2, -1, -1, 1, 1];
        float[] values = [10, -10, 20, -20, 30, -30, 40, -40, 50, -50];
        var curve = new SceneGrannyCurve(0, 2, times, values,
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var result = Lower(curve, -3, 2);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        foreach (var (time, expected) in new (float, double)[]
                 {
                     (-3, 10), (-2, 10), (MathF.BitIncrement(-2), 20), (-1, 20),
                     (MathF.BitIncrement(-1), 40), (1, 40), (MathF.BitIncrement(1), 50), (2, 50)
                 })
        {
            Assert.Equal(new[] { expected, -expected }, Sample(result, time));
        }

        Assert.DoesNotContain(-1, result.Times);
        Assert.Contains(MathF.BitIncrement(-1), result.Times);
        Assert.Contains(MathF.BitIncrement(1), result.Times);
        Assert.Equal(0, result.MaximumAbsoluteComponentError);
        var shift = (double)MathF.BitIncrement(1) - 1;
        Assert.InRange(result.MaximumBoundaryShiftSeconds, shift, Math.BitIncrement(shift));
        // Real-valued destination time between the knot and its successor still holds the old tuple.
        Assert.Equal(new double[] { 40, -40 }, Sample(result, 1 + shift / 2));
        Assert.Equal(times, curve.Times);
        Assert.Equal(values, curve.ControlPoints);
    }

    /// <summary>
    ///     All represented subnormal samples around signed zero retain first-equal ownership without losing raw knot
    ///     bits.
    /// </summary>
    [Fact]
    public void InclusiveSubnormalAndSignedZeroKnotsRemainExact()
    {
        float[] times = [-3 * float.Epsilon, -float.Epsilon, -0f, 0, float.Epsilon, 3 * float.Epsilon];
        var curve = new SceneGrannyCurve(0, 1, times, [10, 20, 30, 40, 50, 60],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var result = Lower(curve, -4 * float.Epsilon, 4 * float.Epsilon);
        double[] expected = [10, 10, 20, 20, 30, 50, 60, 60, 60];
        for (var sample = -4; sample <= 4; sample++)
        {
            Assert.Equal(expected[sample + 4], Sample(result, sample * float.Epsilon)[0]);
        }

        Assert.Equal(30, Sample(result, -0f)[0]);
        Assert.Equal(30, Sample(result, 0f)[0]);
        Assert.Equal(Math.BitIncrement(float.Epsilon), result.MaximumBoundaryShiftSeconds);
        Assert.Equal(times.Select(BitConverter.SingleToInt32Bits), curve.Times.Select(BitConverter.SingleToInt32Bits));
    }

    /// <summary>Maximum finite knots select their first equal control without infinity or reachable-control truncation.</summary>
    [Fact]
    public void InclusiveMaximumFiniteDuplicatesUseFirstEqualTerminalControl()
    {
        var previous = MathF.BitDecrement(float.MaxValue);
        var earlier = MathF.BitDecrement(previous);
        var curve = new SceneGrannyCurve(0, 1, [earlier, previous, float.MaxValue, float.MaxValue], [10, 20, 30, 40],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var result = Lower(curve, earlier, float.MaxValue);
        Assert.Equal(10, Sample(result, earlier)[0]);
        Assert.Equal(20, Sample(result, previous)[0]);
        Assert.Equal(30, Sample(result, float.MaxValue)[0]);
        Assert.All(result.Times, time => Assert.True(float.IsFinite(time)));
        var shift = (double)float.MaxValue - previous;
        Assert.InRange(result.MaximumBoundaryShiftSeconds, shift, Math.BitIncrement(shift));
        Assert.Equal(4, curve.ControlPointCount);
        Assert.Equal(new float[] { 10, 20, 30, 40 }, curve.ControlPoints);
        var point = Lower(curve, float.MaxValue, float.MaxValue);
        Assert.Equal(new float[] { 30 }, point.Values);
        Assert.Equal(0, point.MaximumBoundaryShiftSeconds);
        var constant = Lower(new SceneGrannyCurve(0, 1, [float.MaxValue, float.MaxValue], [7, 8],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter), -1, float.MaxValue);
        Assert.Equal(new float[] { 7 }, constant.Values);
        Assert.Equal(0, constant.MaximumBoundaryShiftSeconds);
    }

    /// <summary>Only inclusive transitions inside the selected window contribute a temporal displacement bound.</summary>
    [Fact]
    public void InclusiveWindowEndpointsDoNotChargeOutsideTransitions()
    {
        var curve = new SceneGrannyCurve(0, 1, [0, 1, 2], [10, 20, 30],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var before = Lower(curve, -1, 0);
        Assert.Equal(10, Sample(before, 0)[0]);
        Assert.Equal(0, before.MaximumBoundaryShiftSeconds);
        var point = Lower(curve, 1, 1);
        Assert.Equal(new float[] { 20 }, point.Values);
        Assert.Equal(0, point.MaximumBoundaryShiftSeconds);
        var after = Lower(curve, MathF.BitIncrement(1), 1.5f);
        Assert.Equal(30, Sample(after, MathF.BitIncrement(1))[0]);
        Assert.Equal(0, after.MaximumBoundaryShiftSeconds);
        var tail = Lower(curve, 2, 3);
        Assert.Equal(30, Sample(tail, 3)[0]);
        Assert.Equal(0, tail.MaximumBoundaryShiftSeconds);
    }

    /// <summary>
    ///     A repeated terminal linear pair selects its preceding control rather than dividing by zero or holding the
    ///     last.
    /// </summary>
    [Fact]
    public void LinearRepeatedTerminalPairAndPrerollRemainExplicit()
    {
        var curve = new SceneGrannyCurve(1, 1, [2, 3, 3], [10, 20, 50]);
        var result = Lower(curve, 1, 5);
        Assert.Equal(10, Sample(result, 1)[0]);
        Assert.InRange(Math.Abs(Sample(result, 2.5f)[0] - 15), 0, result.MaximumAbsoluteComponentError + 1e-12);
        Assert.Equal(20, Sample(result, 3)[0]);
        Assert.Equal(20, Sample(result, 5)[0]);
        var extrapolated = Lower(new SceneGrannyCurve(1, 1, [2, 3], [10, 20]), 1, 5);
        Assert.Equal(40, Sample(extrapolated, 5)[0]);
    }

    /// <summary>
    ///     The reported bound encloses errors from exact source polynomials, rather than errors inferred from sample
    ///     spacing.
    /// </summary>
    [Fact]
    public void QuadraticCertificateCoversIndependentPolynomialsAndTerminalDuration()
    {
        var curve = new SceneGrannyCurve(2, 1, [-2, 0, 0, 2], [10, 20, 30, 50], 4);
        var result = Lower(curve, -3, 4);
        Assert.Equal(SceneInterpolation.CubicSpline, result.Interpolation);
        Assert.True(result.MaximumAbsoluteComponentError > 0);
        foreach (var seconds in new[]
                     { -3f, -2, -1.875f, -1.125f, -.25f, 0, .125f, .875f, 1.625f, 2, 2.75f, 3.875f, 4 })
        {
            double time = seconds;
            var exact = time switch
            {
                < -2 => 10,
                < 0 => 10 + 2.5 * (time + 2) * (time + 2),
                _ => 20 + 10 * time + 2.5 * time * time
            };
            Assert.InRange(Math.Abs(Sample(result, seconds)[0] - exact), 0,
                result.MaximumAbsoluteComponentError + 1e-11);
        }

        Assert.Equal(100, Sample(result, 4)[0]);
        Assert.Equal(100, Sample(result, 100)[0]);
        Assert.Equal(4, curve.CurveDurationSeconds);
    }

    /// <summary>A discontinuous quadratic selector retains exact endpoint samples and an explicit one-ULP linear bridge.</summary>
    [Fact]
    public void RepeatedQuadraticKnotsRetainBridgePolicy()
    {
        var curve = new SceneGrannyCurve(2, 1, [-2, -1, -1, -1, 0], [10, 20, 30, 40, 50], 4);
        var result = Lower(curve, -2, 1);
        var preceding = MathF.BitDecrement(-1);
        var key = Array.IndexOf(result.Times, preceding);
        Assert.True(key >= 0);
        Assert.Equal(-1, result.Times[key + 1]);
        Assert.NotNull(result.SegmentInterpolations);
        Assert.Equal(SceneInterpolation.Linear, result.SegmentInterpolations[key]);
        Assert.True(Math.Abs(Sample(result, -1)[0] - Sample(result, preceding)[0]) > 9);
        CompareSource(curve, result, [preceding, -1, MathF.BitIncrement(-1), -.5f, 0, .5f, 1]);
    }

    /// <summary>Adjacent Float32 keys have no interior sample requiring an unrepresentable derivative.</summary>
    [Fact]
    public void AdjacentTimesUseBridgesWithoutInventingTangents()
    {
        var curve = new SceneGrannyCurve(2, 1, [0, float.Epsilon, 2 * float.Epsilon], [10, 20, 30], 4 * float.Epsilon);
        var result = Lower(curve, 0, 2 * float.Epsilon);
        Assert.NotNull(result.SegmentInterpolations);
        Assert.All(result.SegmentInterpolations, policy => Assert.Equal(SceneInterpolation.Linear, policy));
        CompareSource(curve, result, [0, float.Epsilon, 2 * float.Epsilon]);
    }

    /// <summary>Constant or zero-width intervals return one held raw tuple without quaternion normalization.</summary>
    [Fact]
    public void SingletonAndZeroWindowPreserveRawControls()
    {
        var singleton = new SceneGrannyCurve(2, 4, [-7], [2, -3, 4, -5], 1);
        var result = Lower(singleton, -9, 5);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        Assert.Equal(new float[] { -9 }, result.Times);
        Assert.Equal(new float[] { 2, -3, 4, -5 }, result.Values);
        Assert.Equal(0, result.MaximumAbsoluteComponentError);
        var curve = new SceneGrannyCurve(1, 1, [-2, 0, 2], [10, 20, 50]);
        var point = Lower(curve, -.5f, -.5f);
        Assert.Single(point.Times);
        Assert.Equal(-.5f, point.Times[0]);
        Assert.Equal(SceneInterpolation.Step, point.Interpolation);
        Assert.Equal(17.5f, point.Values[0]);
        var window = Lower(curve, 0, 1);
        var duration = SceneGrannyComponentConversion.Lower(curve, 1, TestContext.Current.CancellationToken);
        Assert.Equal(window.Times, duration.Times);
        Assert.Equal(window.Values, duration.Values);
    }

    /// <summary>Malformed intervals and cancellation refuse before exposing derived arrays.</summary>
    [Fact]
    public void IntervalValidationAndCancellationRemainAtomic()
    {
        var curve = new SceneGrannyCurve(0, 1, [0], [1]);
        Assert.Throws<ArgumentNullException>(() => Lower(null!, 0, 1));
        foreach (var invalid in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Lower(curve, invalid, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Lower(curve, 0, invalid));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => Lower(curve, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGrannyComponentConversion.Lower(curve, -1,
            TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() => SceneGrannyComponentConversion.LowerWindow(null!, 0, 1,
            new CancellationToken(true)));
    }

    /// <summary>
    ///     Oversized source and expanded schedules, overflowing samples and unrepresentable derivatives refuse
    ///     completely.
    /// </summary>
    [Fact]
    public void SourceAndOutputBudgetsAndPrecisionAreNotWeakened()
    {
        var tooMany = SceneGrannyComponentConversion.MaximumKeys + 1;
        var oversized = new SceneGrannyCurve(0, 1, Enumerable.Repeat(0f, tooMany), Enumerable.Repeat(1f, tooMany));
        Assert.Throws<NotSupportedException>(() => Lower(oversized, 0, 0));
        var unreachable = new SceneGrannyCurve(0, 1, Enumerable.Repeat(float.MaxValue, tooMany),
            Enumerable.Repeat(1f, tooMany), knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        Assert.Throws<NotSupportedException>(() => Lower(unreachable, float.MaxValue, float.MaxValue));
        var times = Enumerable.Range(0, 32_769).Select(static index => (float)index).ToArray();
        var expanded = new SceneGrannyCurve(1, 1, times, Enumerable.Repeat(1f, times.Length));
        Assert.Throws<NotSupportedException>(() => Lower(expanded, 0, times[^1]));
        var huge = new SceneGrannyCurve(2, 1, [0, 1, 2], [0, 0, float.MaxValue], 4);
        Assert.Throws<NotSupportedException>(() => Lower(huge, 0, 10));
        var steep = new SceneGrannyCurve(2, 1, [0, 1e-30f, 2e-30f], [0, 1e20f, 2e20f], 4e-30f);
        Assert.Throws<NotSupportedException>(() => Lower(steep, 0, 2e-30f));
        Assert.Equal(new[] { 0, 0, float.MaxValue }, huge.ControlPoints);
    }

    /// <summary>Invokes production conversion with the current test's cancellation token.</summary>
    /// <param name="curve">The retained numeric source.</param>
    /// <param name="start">The inclusive source-time start.</param>
    /// <param name="stop">The inclusive source-time stop.</param>
    /// <returns>The complete admitted keys and certificate.</returns>
    private static LoweredCurve Lower(SceneGrannyCurve curve, float start, float stop)
    {
        return SceneGrannyComponentConversion.LowerWindow(curve, start, stop, TestContext.Current.CancellationToken);
    }

    /// <summary>Compares source playback while allowing Float32 sampler arithmetic outside the polynomial-storage certificate.</summary>
    /// <param name="curve">The original sampler, unchanged by lowering.</param>
    /// <param name="result">The emitted scalar keys and interpolation policies.</param>
    /// <param name="times">Explicit boundary and interior source times.</param>
    private static void CompareSource(SceneGrannyCurve curve, LoweredCurve result, float[] times)
    {
        Span<float> expected = stackalloc float[4];
        foreach (var time in times)
        {
            curve.Sample(time, expected, TestContext.Current.CancellationToken);
            var actual = Sample(result, time);
            for (var component = 0; component < curve.ComponentCount; component++)
            {
                Assert.InRange(Math.Abs(actual[component] - expected[component]), 0,
                    1e-5 * Math.Max(1, Math.Abs((double)expected[component])));
            }
        }
    }

    /// <summary>Evaluates emitted scalar polynomials independently while respecting bridge overrides and endpoint holds.</summary>
    /// <param name="curve">The admitted scalar output and segment policies.</param>
    /// <param name="time">The finite evaluation time.</param>
    /// <returns>Each scalar value evaluated in double precision.</returns>
    private static double[] Sample(LoweredCurve curve, double time)
    {
        var upper = Array.FindIndex(curve.Times, key => key > time);
        var lower = upper < 0 ? curve.Times.Length - 1 : Math.Max(0, upper - 1);
        var width = curve.ComponentCount;
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? width * 3 : width;
        var offset = cubic ? width : 0;
        var result = new double[width];
        for (var component = 0; component < width; component++)
        {
            result[component] = curve.Values[lower * stride + offset + component];
        }

        if (upper <= 0)
        {
            return result;
        }

        var policy = curve.SegmentInterpolations?[lower] ?? curve.Interpolation;
        if (policy == SceneInterpolation.Step)
        {
            return result;
        }

        var duration = (double)curve.Times[upper] - curve.Times[lower];
        var amount = (time - curve.Times[lower]) / duration;
        for (var component = 0; component < width; component++)
        {
            var first = result[component];
            var last = curve.Values[upper * stride + offset + component];
            if (policy == SceneInterpolation.Linear)
            {
                result[component] = first + (last - first) * amount;
            }
            else
            {
                var squared = amount * amount;
                var cubed = squared * amount;
                result[component] = (2 * cubed - 3 * squared + 1) * first + (-2 * cubed + 3 * squared) * last +
                                    (cubed - 2 * squared + amount) * duration *
                                    curve.Values[lower * stride + width * 2 + component] +
                                    (cubed - squared) * duration * curve.Values[upper * stride + component];
            }
        }

        return result;
    }
}
