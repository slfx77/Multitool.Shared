// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable matrix component lowering against the original native-policy sampler.</summary>
public sealed class SceneMatrixComponentConversionTests
{
    /// <summary>Strict-next and previous-key policies own their exact boundaries without changing authored keys.</summary>
    /// <param name="policy">The original held-value selector.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.NextKey)]
    [InlineData(SceneMatrixInterpolation.PreviousKey)]
    public void StepPoliciesPreserveBoundaryOwnership(SceneMatrixInterpolation policy)
    {
        var track = Track([1, 2, 4], [10, 20, 50], policy);
        var result = Lower(track, 5);
        var source = new SceneMatrixCurve(track);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        Assert.Null(result.SegmentInterpolations);
        foreach (var time in new[]
                 {
                     0, MathF.BitDecrement(1), 1, MathF.BitIncrement(1), 1.5f,
                     MathF.BitDecrement(2), 2, MathF.BitIncrement(2), 4, 5
                 })
        {
            Assert.Equal(Components(source.Sample(time, TestContext.Current.CancellationToken)), Sample(result, time));
        }

        Assert.Equal(new float[] { 1, 2, 4 }, track.Times);
        Assert.Equal(new float[] { 10, 20, 50 }, track.Matrices.Select(matrix => matrix.M41));
    }

    /// <summary>
    ///     Negative and repeated native knots remain source selectors even when only a positive playback window is
    ///     emitted.
    /// </summary>
    [Fact]
    public void NextKeyRetainsNegativeAndRepeatedSourceKnots()
    {
        var result = Lower(Track([-2, 0, 0, 2, 7], [10, 20, 30, 50, 90], SceneMatrixInterpolation.NextKey), 4);
        Assert.Equal(50, Sample(result, 0)[12]);
        Assert.Equal(50, Sample(result, MathF.BitDecrement(2))[12]);
        Assert.Equal(90, Sample(result, 2)[12]);
        Assert.Equal(90, Sample(result, 4)[12]);
        Assert.All(result.Times, time => Assert.InRange(time, 0, 4));
    }

    /// <summary>Clamped and extrapolated-end linear policies retain shear and their different finite-window endpoints.</summary>
    /// <param name="policy">The original linear endpoint policy.</param>
    /// <param name="expectedEnd">The independently calculated translation at the playback end.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.LinearClamped, 50)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, 80)]
    public void LinearPoliciesRetainTheirEndpointRules(SceneMatrixInterpolation policy, float expectedEnd)
    {
        var track = Track([1, 3, 5], [10, 20, 50], policy);
        var result = Lower(track, 7);
        Assert.Equal(SceneInterpolation.Linear, result.Interpolation);
        Assert.Equal(expectedEnd, Sample(result, 7)[12]);
        Assert.Equal(expectedEnd,
            Sample(result, 100)[12]); // The conversion explicitly holds outside its finite window.
        Compare(track, result, [0, .5f, 1, 1.25f, 2.75f, 3, 4.125f, 5, 5.75f, 7]);
    }

    /// <summary>
    ///     A repeated interior knot jumps at its exact Float32 boundary while an equal final pair holds its earlier
    ///     value.
    /// </summary>
    [Fact]
    public void LinearDuplicateKnotsKeepBothSidesAndFinalZeroInterval()
    {
        var track = Track([-2, 1, 1, 2, 2], [10, 20, 30, 50, 90], SceneMatrixInterpolation.LinearExtrapolatedEnd);
        var result = Lower(track, 4);
        Assert.Contains(MathF.BitDecrement(1), result.Times);
        Assert.Equal(30, Sample(result, 1)[12]);
        Assert.Equal(50, Sample(result, 2)[12]);
        Assert.Equal(50, Sample(result, 4)[12]);
        Compare(track, result, [0, .25f, MathF.BitDecrement(1), 1, MathF.BitIncrement(1), 1.5f, 2, 3, 4]);
    }

    /// <summary>Quadratic controls become analytic cubic derivatives while retaining the independent terminal duration.</summary>
    [Fact]
    public void QuadraticDurationAndSignedUnequalKnotsMatchSourcePolynomial()
    {
        var track = Track([-2, 0, 0, 2], [10, 20, 30, 50], SceneMatrixInterpolation.QuadraticGranny2, 4);
        var result = Lower(track, 4);
        Assert.Equal(SceneInterpolation.CubicSpline, result.Interpolation);
        Assert.Equal(48 * result.Times.Length, result.Values.Length);
        Assert.Equal(20, Sample(result, 0)[12]);
        Assert.InRange(Sample(result, 1)[12], 32.5f - .00001f, 32.5f + .00001f);
        Assert.InRange(Sample(result, 4)[12], 100 - .00001f, 100 + .00001f);
        Compare(track, result, [
            0, .125f, .3125f, 1, 1.875f, MathF.BitDecrement(2), 2,
            MathF.BitIncrement(2), 2.25f, 3.75f, 4
        ]);
        var longer = Track([0, 1, 2], [10, 20, 50], SceneMatrixInterpolation.QuadraticGranny2, 4);
        Assert.Equal(30, Sample(Lower(longer, 2), 2)[12]);
        var fallback = Track([0, 1, 2], [10, 20, 50], SceneMatrixInterpolation.QuadraticGranny2);
        Assert.Equal(50, Sample(Lower(fallback, 2), 2)[12]);
    }

    /// <summary>Repeated quadratic controls can jump; only an adjacent-Float32 LINEAR bridge spans that jump.</summary>
    [Fact]
    public void QuadraticJumpUsesLinearBridgeWithExactSourceEndpoints()
    {
        var track = Track([0, 1, 1, 1, 2], [10, 20, 30, 40, 50], SceneMatrixInterpolation.QuadraticGranny2, 4);
        var result = Lower(track, 3);
        var preceding = MathF.BitDecrement(1);
        var key = Array.IndexOf(result.Times, preceding);
        Assert.True(key >= 0);
        Assert.Equal(1, result.Times[key + 1]);
        Assert.NotNull(result.SegmentInterpolations);
        Assert.Equal(SceneInterpolation.Linear, result.SegmentInterpolations[key]);
        var source = new SceneMatrixCurve(track);
        Assert.Equal(Components(source.Sample(preceding, TestContext.Current.CancellationToken)),
            Sample(result, preceding));
        Assert.Equal(Components(source.Sample(1, TestContext.Current.CancellationToken)), Sample(result, 1));
        Assert.True(Math.Abs(Sample(result, 1)[12] - Sample(result, preceding)[12]) > 9);
        Compare(track, result, [0, .25f, .75f, preceding, 1, MathF.BitIncrement(1), 1.5f, 2, 2.5f, 3]);
    }

    /// <summary>When every source interval is one ULP there are no interior Float32 samples requiring cubic handles.</summary>
    [Fact]
    public void AdjacentFloatTimesDoNotInventUnrepresentableBezierHandles()
    {
        var track = Track([0, float.Epsilon, 2 * float.Epsilon], [10, 20, 30],
            SceneMatrixInterpolation.QuadraticGranny2,
            4 * float.Epsilon);
        var result = Lower(track, 2 * float.Epsilon);
        Assert.NotNull(result.SegmentInterpolations);
        Assert.All(result.SegmentInterpolations,
            interpolation => Assert.Equal(SceneInterpolation.Linear, interpolation));
        Compare(track, result, [0, float.Epsilon, 2 * float.Epsilon]);
    }

    /// <summary>A zero window and a singleton publish one exact held sample independently of native source origins.</summary>
    [Fact]
    public void ZeroDurationAndSingletonPublishOneStepKey()
    {
        var constant = Lower(Track([-7], [17], SceneMatrixInterpolation.QuadraticGranny2), 4);
        Assert.Equal(SceneInterpolation.Step, constant.Interpolation);
        Assert.Equal(new float[] { 0 }, constant.Times);
        Assert.Equal(17, Sample(constant, 3)[12]);
        var track = Track([-2, 1, 3], [10, 20, 50], SceneMatrixInterpolation.LinearExtrapolatedEnd);
        var zero = Lower(track, 0);
        Assert.Equal(SceneInterpolation.Step, zero.Interpolation);
        Assert.Equal(Components(new SceneMatrixCurve(track).Sample(0, TestContext.Current.CancellationToken)),
            zero.Values);
    }

    /// <summary>Clocks, malformed playback and finite-output/derivative overflow never publish a partial numeric curve.</summary>
    [Fact]
    public void UnsupportedPrecisionAndClockDomainsRefuse()
    {
        var track = Track([0, 1, 2], [10, 20, 30], SceneMatrixInterpolation.QuadraticGranny2, 4);
        var clocked = new SceneMatrixTrack(0, track.Times, track.Matrices, track.Interpolation, 4,
            new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp));
        Assert.Throws<NotSupportedException>(() => Lower(clocked, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lower(track, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lower(track, -1));
        var huge = new SceneMatrixTrack(0, [0, 1, 2], [
            Matrix4x4.Identity, Matrix4x4.Identity,
            Matrix4x4.CreateTranslation(float.MaxValue, 0, 0)
        ], SceneMatrixInterpolation.QuadraticGranny2, 4);
        Assert.Throws<NotSupportedException>(() => Lower(huge, 10));
        var steep = new SceneMatrixTrack(0, [0, 1e-30f, 2e-30f], [
                Matrix4x4.Identity,
                Matrix4x4.CreateTranslation(1e20f, 0, 0), Matrix4x4.CreateTranslation(2e20f, 0, 0)
            ],
            SceneMatrixInterpolation.QuadraticGranny2, 4e-30f);
        Assert.Throws<NotSupportedException>(() => Lower(steep, 2e-30f));
    }

    /// <summary>Expanded boundary schedules cannot evade the public output limit; pre-cancellation takes precedence.</summary>
    [Fact]
    public void BoundaryBudgetAndCancellationAreBounded()
    {
        var times = Enumerable.Range(0, 32_769).Select(index => (float)index).ToArray();
        var track = new SceneMatrixTrack(0, times, Enumerable.Repeat(Matrix4x4.Identity, times.Length),
            SceneMatrixInterpolation.LinearClamped);
        Assert.Throws<NotSupportedException>(() => Lower(track, times[^1]));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneMatrixComponentConversion.Lower(track, times[^1], cancellation.Token));
    }

    /// <summary>Creates shear and translation together so decomposition or component reordering cannot pass unnoticed.</summary>
    private static SceneMatrixTrack Track(float[] times, float[] values, SceneMatrixInterpolation policy,
        float duration = 0)
    {
        return new SceneMatrixTrack(0, times, values.Select(value => new Matrix4x4(1, value / 8, 0, 0, 0, 2, 0, 0,
            0, 0, -1, 0, value, -value / 4, value / 2, 1)), policy, duration);
    }

    /// <summary>Calls the public converter with the test's ordinary cancellation lifetime.</summary>
    private static (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]?
        SegmentInterpolations)
        Lower(SceneMatrixTrack track, float duration)
    {
        return SceneMatrixComponentConversion.Lower(track, duration,
            TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Compares independent native-policy sampling, allowing evaluation arithmetic beyond the storage-only
    ///     certificate.
    /// </summary>
    private static void Compare(SceneMatrixTrack track,
        (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]? SegmentInterpolations)
            result,
        float[] times)
    {
        var source = new SceneMatrixCurve(track);
        foreach (var time in times)
        {
            var expected = Components(source.Sample(time));
            var actual = Sample(result, time);
            for (var component = 0; component < 16; component++)
            {
                var allowance = 0.00001f * Math.Max(1, Math.Abs(expected[component]));
                Assert.InRange(actual[component], expected[component] - allowance, expected[component] + allowance);
            }

            Assert.Equal(0, actual[3]);
            Assert.Equal(0, actual[7]);
            Assert.Equal(0, actual[11]);
            Assert.Equal(1, actual[15]);
        }
    }

    /// <summary>Evaluates standard scalar STEP/LINEAR/Hermite output, independently of native matrix coefficient construction.</summary>
    private static float[] Sample(
        (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]? SegmentInterpolations)
            curve,
        float time)
    {
        var upper = Array.FindIndex(curve.Times, key => key > time);
        var lower = upper < 0 ? curve.Times.Length - 1 : Math.Max(0, upper - 1);
        var stride = curve.Interpolation == SceneInterpolation.CubicSpline ? 48 : 16;
        var offset = stride == 48 ? 16 : 0;
        var result = curve.Values.AsSpan(lower * stride + offset, 16).ToArray();
        if (upper <= 0)
        {
            return result;
        }

        var policy = curve.SegmentInterpolations?[lower] ?? curve.Interpolation;
        if (policy == SceneInterpolation.Step)
        {
            return result;
        }

        var width = (double)curve.Times[upper] - curve.Times[lower];
        var amount = ((double)time - curve.Times[lower]) / width;
        for (var component = 0; component < 16; component++)
        {
            var first = result[component];
            var last = curve.Values[upper * stride + offset + component];
            if (policy == SceneInterpolation.Linear)
            {
                result[component] = (float)(first + (last - (double)first) * amount);
            }
            else
            {
                var squared = amount * amount;
                var cubed = squared * amount;
                result[component] = (float)((2 * cubed - 3 * squared + 1) * first + (-2 * cubed + 3 * squared) * last +
                                            (cubed - 2 * squared + amount) * width *
                                            curve.Values[lower * stride + 32 + component] +
                                            (cubed - squared) * width * curve.Values[upper * stride + component]);
            }
        }

        return result;
    }

    /// <summary>Reads the public row-major component contract directly from a source matrix.</summary>
    private static float[] Components(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
