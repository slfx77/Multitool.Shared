// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks signed source-window conversion and explicit prior-error reporting without executing matrix clocks.</summary>
public sealed class SceneMatrixWindowConversionTests
{
    /// <summary>Keyed policies retain identical outputs; a valid typed SRT source explicitly requires its own certificate.</summary>
    [Fact]
    public void ZeroOriginWindowMatchesOriginalLowerForEveryPolicy()
    {
        foreach (var policy in Enum.GetValues<SceneMatrixInterpolation>())
        {
            if (policy == SceneMatrixInterpolation.Granny1Srt)
            {
                var token = TestContext.Current.CancellationToken;
                var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
                    new SceneGrannyCurve(0, 3, [0], [1, 2, 3]), null, cancellationToken: token);
                var typed = new SceneMatrixTrack(0, source);
                Assert.Equal(Matrix4x4.CreateTranslation(1, 2, 3), new SceneMatrixCurve(typed, token).Sample(0, token));
                Assert.Throws<NotSupportedException>(() => SceneMatrixComponentConversion.Lower(typed, 3, token));
                Assert.Throws<NotSupportedException>(() => Lower(typed, 0, 3));
                continue;
            }

            if (policy == SceneMatrixInterpolation.Granny2Srt)
            {
                // Since 612a5ede a Granny 2 source requires explicit native lowering; both entry points refuse it.
                var token = TestContext.Current.CancellationToken;
                var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                    new SceneGrannyCurve(0, 3, [0], [1, 2, 3]), null, null, SceneGranny2Precision.Pc53,
                    SceneGranny2Precision.Pc53, token);
                var typed = new SceneMatrixTrack(0, source);
                Assert.Throws<NotSupportedException>(() => SceneMatrixComponentConversion.Lower(typed, 3, token));
                Assert.Throws<NotSupportedException>(() => Lower(typed, 0, 3));
                continue;
            }

            var track = Track([0, 1, 2], [10, 20, 50], policy,
                policy == SceneMatrixInterpolation.QuadraticGranny2 ? 4 : 0);
            var old = SceneMatrixComponentConversion.Lower(track, 3, TestContext.Current.CancellationToken);
            var window = Lower(track, 0, 3);
            Assert.Equal(old.Times, window.Times);
            Assert.Equal(old.Values, window.Values);
            Assert.Equal(old.Interpolation, window.Interpolation);
            Assert.Equal(old.SegmentInterpolations, window.SegmentInterpolations);
        }
    }

    /// <summary>A signed source window accepts strict matrix policies without weakening document clock validation.</summary>
    [Fact]
    public void SignedWindowRetainsSourceTimesAndBoundsLinearStorageError()
    {
        var track = Track([-4, -1, 2], [10, 20, 50], SceneMatrixInterpolation.LinearClamped);
        var result = Lower(track, -3.5f, .75f);
        Assert.Equal(-3.5f, result.Times[0]);
        Assert.Equal(.75f, result.Times[^1]);
        Assert.All(result.Times, time => Assert.InRange(time, -3.5f, .75f));
        Assert.Contains(-1, result.Times);
        Compare(track, result, [-3.5f, -3.125f, -2.25f, -1.75f, -1, -.25f, .75f]);
        foreach (var time in new[] { -3.125f, -2.25f, -1.75f })
        {
            var exactTranslation = 10 + 10 * ((double)time + 4) / 3;
            Assert.InRange(Math.Abs(Sample(result, time)[12] - exactTranslation), 0,
                result.MaximumAbsoluteComponentError + 1e-11);
        }

        Assert.Throws<InvalidDataException>(() => SceneMatrixComponentConversion.Lower(track, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>The track's clock declaration remains intact while LowerWindow samples its source time directly.</summary>
    [Fact]
    public void SourceWindowDoesNotExecuteTrackClock()
    {
        var source = Track([-4, -1, 2], [10, 20, 50], SceneMatrixInterpolation.LinearClamped);
        var clock = new SceneAnimationClock(0, .75f, -4, 2, SceneAnimationCycle.Clamp);
        var track = new SceneMatrixTrack(0, source.Times, source.Matrices, source.Interpolation, clock: clock);
        var result = Lower(track, -3, 1);
        var sampler = new SceneMatrixCurve(track);
        Assert.Equal(sampler.Sample(-3, TestContext.Current.CancellationToken).M41, Sample(result, -3)[12]);
        Assert.NotEqual(sampler.Sample(clock.Map(-3), TestContext.Current.CancellationToken).M41,
            Sample(result, -3)[12]);
        Assert.Same(clock, track.Clock);
        Assert.Equal(source.Times, track.Times);
        Assert.Equal(source.Matrices, track.Matrices);
        Assert.Throws<NotSupportedException>(() => SceneMatrixComponentConversion.Lower(track, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Strict-next repeated negative knots preserve their exact right-side ownership in the signed window.</summary>
    [Fact]
    public void NegativeRepeatedNextKeysKeepSourceBoundaryOwnership()
    {
        var track = Track([-4, -2, -2, 0, 3], [10, 20, 30, 50, 90], SceneMatrixInterpolation.NextKey);
        var result = Lower(track, -3, 1);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        Assert.Equal(20, Sample(result, -3)[12]);
        Assert.Equal(20, Sample(result, MathF.BitDecrement(-2))[12]);
        Assert.Equal(50, Sample(result, -2)[12]);
        Assert.Equal(90, Sample(result, 0)[12]);
        Assert.Equal(0, result.MaximumAbsoluteComponentError);
        Assert.Equal(0, result.MaximumNormalizedComponentError);
        Compare(track, result, [-3, MathF.BitDecrement(-2), -2, MathF.BitIncrement(-2), -.5f, 0, 1]);
    }

    /// <summary>Repeated quadratic source knots retain the one-ULP bridge and actual source values on both sides.</summary>
    [Fact]
    public void SignedQuadraticJumpKeepsLinearBridgeAndTerminalPolynomial()
    {
        var track = Track([-2, -1, -1, -1, 0], [10, 20, 30, 40, 50], SceneMatrixInterpolation.QuadraticGranny2, 4);
        var result = Lower(track, -2, 1);
        var preceding = MathF.BitDecrement(-1);
        var key = Array.IndexOf(result.Times, preceding);
        Assert.True(key >= 0);
        Assert.Equal(-1, result.Times[key + 1]);
        Assert.NotNull(result.SegmentInterpolations);
        Assert.Equal(SceneInterpolation.Linear, result.SegmentInterpolations[key]);
        Assert.True(Math.Abs(Sample(result, -1)[12] - Sample(result, preceding)[12]) > 9);
        Compare(track, result, [-2, -1.75f, -1.25f, preceding, -1, MathF.BitIncrement(-1), -.5f, 0, .5f, 1]);
    }

    /// <summary>The requested source stop retains each matrix policy's original clamp or finite extrapolation semantics.</summary>
    [Theory]
    [InlineData(SceneMatrixInterpolation.LinearClamped, 50)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, 80)]
    public void SourceStopRetainsTerminalSemantics(SceneMatrixInterpolation policy, double expected)
    {
        var track = Track([-2, 0, 2], [10, 20, 50], policy);
        var result = Lower(track, -1, 4);
        Assert.Equal(expected, Sample(result, 4)[12]);
        Assert.Equal(expected, Sample(result, 100)[12]);
        Compare(track, result, [-1, -.25f, 0, .75f, 2, 3.25f, 4]);
    }

    /// <summary>The prior conversion reports actual storage error and a fixed key-value magnitude excluding large derivatives.</summary>
    [Fact]
    public void ErrorReportUsesActualCertificateAndValueOnlyMagnitude()
    {
        var track = Track([0, .001f, .002f], [0, 10, 30], SceneMatrixInterpolation.QuadraticGranny2, .004f);
        var result = Lower(track, 0, .003f);
        Assert.True(result.MaximumAbsoluteComponentError > 0);
        Assert.InRange(result.MaximumNormalizedComponentError, 0,
            SceneMatrixComponentConversion.MaximumNormalizedComponentError);
        Assert.True(result.MaximumNormalizedComponentError <
                    SceneMatrixComponentConversion.MaximumNormalizedComponentError);
        var magnitude = 1d;
        var derivativeMagnitude = 0d;
        for (var key = 0; key < result.Times.Length; key++)
        for (var component = 0; component < 16; component++)
        {
            magnitude = Math.Max(magnitude, Math.Abs((double)result.Values[key * 48 + 16 + component]));
            derivativeMagnitude =
                Math.Max(derivativeMagnitude, Math.Abs((double)result.Values[key * 48 + 32 + component]));
        }

        Assert.Equal(magnitude, result.Magnitude);
        Assert.True(derivativeMagnitude > result.Magnitude * 100);
        Assert.True(double.IsFinite(result.MaximumAbsoluteComponentError / result.Magnitude));
    }

    /// <summary>Singleton and zero-width windows publish an exact held sample at the requested signed source start.</summary>
    [Fact]
    public void SingletonAndZeroWidthWindowKeepTheirSignedOrigin()
    {
        var singleton = Lower(Track([-9], [17], SceneMatrixInterpolation.QuadraticGranny2), -7, 5);
        Assert.Equal(SceneInterpolation.Step, singleton.Interpolation);
        Assert.Single(singleton.Times);
        Assert.Equal(-7, singleton.Times[0]);
        Assert.Equal(17, singleton.Magnitude);
        Assert.Equal(0, singleton.MaximumAbsoluteComponentError);
        var track = Track([-2, 0, 2], [10, 20, 50], SceneMatrixInterpolation.LinearExtrapolatedEnd);
        var zero = Lower(track, -.5f, -.5f);
        Assert.Single(zero.Times);
        Assert.Equal(-.5f, zero.Times[0]);
        Assert.Equal(SceneInterpolation.Step, zero.Interpolation);
        Assert.Equal(0, zero.MaximumNormalizedComponentError);
        Compare(track, zero, [-.5f]);
    }

    /// <summary>Nonfinite or reversed windows and cancellation refuse before publishing derived source data.</summary>
    [Fact]
    public void WindowValidationAndCancellationRemainAtomic()
    {
        var track = Track([0, 1, 2], [10, 20, 30], SceneMatrixInterpolation.QuadraticGranny2, 4);
        Assert.Throws<ArgumentNullException>(() => Lower(null!, -1, 1));
        foreach (var invalid in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Lower(track, invalid, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Lower(track, -1, invalid));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => Lower(track, 2, -2));
        Assert.Throws<OperationCanceledException>(() => SceneMatrixComponentConversion.LowerWindow(null!, -1, 1,
            new CancellationToken(true)));
    }

    /// <summary>Negative-domain boundary expansion obeys the unchanged output-key cap before value allocation.</summary>
    [Fact]
    public void SignedBoundaryExpansionCannotEvadeBudget()
    {
        var times = Enumerable.Range(0, 32_769).Select(index => (float)(index - 20_000)).ToArray();
        var track = new SceneMatrixTrack(0, times, Enumerable.Repeat(Matrix4x4.Identity, times.Length),
            SceneMatrixInterpolation.LinearClamped);
        Assert.Throws<NotSupportedException>(() => Lower(track, times[0], times[^1]));
    }

    /// <summary>
    ///     Builds a node-zero matrix track whose keyed matrices combine fixed scale/reflection with value-dependent shear
    ///     and translation.
    /// </summary>
    /// <param name="times">The source key times.</param>
    /// <param name="values">The scalar values expanded into each fixture matrix.</param>
    /// <param name="policy">The native matrix interpolation policy.</param>
    /// <param name="duration">The declared track duration.</param>
    /// <returns>The matrix track for signed-window lowering checks.</returns>
    private static SceneMatrixTrack Track(float[] times, float[] values, SceneMatrixInterpolation policy,
        float duration = 0)
    {
        return new SceneMatrixTrack(0, times, values.Select(value => new Matrix4x4(1, value / 8, 0, 0, 0, 2, 0, 0,
            0, 0, -1, 0, value, -value / 4, value / 2, 1)), policy, duration);
    }

    /// <summary>Lowers the requested matrix time window with the current test cancellation token.</summary>
    /// <param name="track">The native matrix track.</param>
    /// <param name="start">The first requested source time.</param>
    /// <param name="stop">The last requested source time.</param>
    /// <returns>The component keys, interpolation declarations and reported storage-error bounds.</returns>
    private static (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]?
        SegmentInterpolations,
        double MaximumNormalizedComponentError, double MaximumAbsoluteComponentError, double Magnitude)
        Lower(SceneMatrixTrack track, float start, float stop)
    {
        return SceneMatrixComponentConversion.LowerWindow(track, start, stop,
            TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Checks native source policy values while allowing sampler arithmetic excluded from the storage-only
    ///     certificate.
    /// </summary>
    private static void Compare(SceneMatrixTrack track,
        (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]? SegmentInterpolations,
            double MaximumNormalizedComponentError, double MaximumAbsoluteComponentError, double Magnitude) result,
        float[] times)
    {
        var sampler = new SceneMatrixCurve(track, true, TestContext.Current.CancellationToken);
        foreach (var time in times)
        {
            var matrix = sampler.Sample(time);
            double[] expected =
            [
                matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
                matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
            ];
            var actual = Sample(result, time);
            for (var component = 0; component < 16; component++)
            {
                Assert.InRange(Math.Abs(actual[component] - expected[component]), 0,
                    1e-5 * Math.Max(1, Math.Abs(expected[component])));
            }

            Assert.Equal(0, actual[3]);
            Assert.Equal(0, actual[7]);
            Assert.Equal(0, actual[11]);
            Assert.Equal(1, actual[15]);
        }
    }

    /// <summary>Evaluates scalar output independently while honoring explicit jump-bridge overrides.</summary>
    private static double[] Sample(
        (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]? SegmentInterpolations,
            double MaximumNormalizedComponentError, double MaximumAbsoluteComponentError, double Magnitude) curve,
        float time)
    {
        var upper = Array.FindIndex(curve.Times, key => key > time);
        var lower = upper < 0 ? curve.Times.Length - 1 : Math.Max(0, upper - 1);
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 48 : 16;
        var offset = cubic ? 16 : 0;
        var result = new double[16];
        for (var component = 0; component < 16; component++)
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

        var width = (double)curve.Times[upper] - curve.Times[lower];
        var amount = ((double)time - curve.Times[lower]) / width;
        for (var component = 0; component < 16; component++)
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
                                    (cubed - 2 * squared + amount) * width *
                                    curve.Values[lower * stride + 32 + component] +
                                    (cubed - squared) * width * curve.Values[upper * stride + component];
            }
        }

        return result;
    }
}
