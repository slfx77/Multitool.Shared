// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks shared caller-time rounding against unchanged numeric policies and actual padded source samples.</summary>
public sealed class SceneGranny1SrtCallerTimeTests
{
    /// <summary>Opposing coefficient slopes share one caller-time store without erasing subsequent runtime noise.</summary>
    [Fact]
    public void SharedTimeTightensOpposingControlsAndPreservesTaylorDataAndCoefficientNoise()
    {
        var curve = Curve(2);
        var first = MathF.BitDecrement(.5f);
        var last = MathF.BitIncrement(.5f);
        Span<Node> original = stackalloc Node[3];
        Span<Node> refined = stackalloc Node[3];
        Span<SceneGranny1SrtCertificateCoefficientLane>
            before = stackalloc SceneGranny1SrtCertificateCoefficientLane[3];
        Span<SceneGranny1SrtCertificateCoefficientLane> after = stackalloc SceneGranny1SrtCertificateCoefficientLane[3];
        SceneGranny1SrtCertificateCurve.Enclose(curve, first, last,
            SceneGranny1SrtCertificateTime.Enclose(first, last), original, before);
        SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, first, last, refined, after);
        for (var lane = 0; lane < 3; lane++)
        {
            Assert.Equal(original[lane].Value, refined[lane].Value);
            Assert.Equal(original[lane].First, refined[lane].First);
            Assert.Equal(original[lane].Second, refined[lane].Second);
            Assert.Equal(before[lane], after[lane]);
            Assert.InRange(refined[lane].Error, double.Epsilon, original[lane].Error);
        }

        Assert.True(refined[0].Error < original[0].Error);
        CheckSamples(curve, first, last, refined);
    }

    /// <summary>The source's full padding, signed interior and terminal extrapolation retain their actual stored samples.</summary>
    /// <param name="degree">The unchanged native numeric degree.</param>
    /// <param name="first">The closed interval start.</param>
    /// <param name="last">The closed interval end on the same source selector.</param>
    [Theory]
    [InlineData(1, -2.75f, -2.5f)]
    [InlineData(2, -2.75f, -2.5f)]
    [InlineData(1, -.75f, -.25f)]
    [InlineData(2, -.75f, -.25f)]
    [InlineData(1, .25f, .75f)]
    [InlineData(2, .25f, .75f)]
    [InlineData(1, 2.25f, 2.5f)]
    [InlineData(2, 2.25f, 2.5f)]
    public void PaddingSignedDomainsAndExtrapolationRetainEverySample(int degree, float first, float last)
    {
        var curve = Curve(degree);
        var controls = curve.ControlPoints.ToArray();
        Span<Node> proof = stackalloc Node[3];
        SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, first, last, proof, []);
        CheckSamples(curve, first, last, proof);
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>A supplied arbitrary time perturbation remains on the generic proof path, even for a singleton domain.</summary>
    /// <param name="degree">The actual native interpolation policy.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ArbitrarySuppliedTimeUncertaintyIsNotReplacedByCanonicalRounding(int degree)
    {
        var curve = Curve(degree);
        var time = Node.Parameter(Bound.Exact(.25), .01);
        Span<Node> generic = stackalloc Node[3];
        Span<Node> qualified = stackalloc Node[3];
        Span<Term> recorded = stackalloc Term[3];
        var trace = new SceneGranny1SrtCertificateTrace([]);
        SceneGranny1SrtCertificateCurve.Enclose(curve, .25f, .25f, time, generic);
        SceneGranny1SrtCertificateCurveTrace.Enclose(ref trace, curve, .25f, .25f, time, recorded);
        SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, .25f, .25f, qualified, []);
        Assert.True(generic[0].Error > qualified[0].Error * 100);
        Span<float> actual = stackalloc float[3];
        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds = .25 + .009 * (sample / 8d - 1);
            SceneGranny1CurveSampler.Sample(curve, seconds, actual, TestContext.Current.CancellationToken);
            for (var lane = 0; lane < 3; lane++)
            {
                Assert.Equal(generic[lane].Error, recorded[lane].Taylor.Error);
                Assert.InRange(Math.Abs(actual[lane] - Ideal(curve, .25, lane)), 0, generic[lane].Error);
            }
        }
    }

    /// <summary>Changing selectors, repeated knots and invalid caller domains cannot enter the smooth refinement.</summary>
    [Fact]
    public void SelectorCrossingsAndInvalidCallerDomainsRemainRefused()
    {
        var curve = Curve(2);
        var output = new Node[3];
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificateCurve.EncloseCallerTime(
            curve, 1, MathF.BitIncrement(1), output, []));
        var repeated = new SceneGrannyCurve(2, 3, [-1, 0, 0, 1], curve.ControlPoints, 2);
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificateCurve.EncloseCallerTime(
            repeated, 0, float.Epsilon, output, []));
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificateCurve.EncloseCallerTime(
            curve, float.NaN, 1, output, []));
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificateCurve.EncloseCallerTime(
            curve, 0, float.PositiveInfinity, output, []));
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificateCurve.EncloseCallerTime(
            curve, .75f, .25f, output, []));
    }

    /// <summary>The real SRT path and empty-trace fallback retain source positions through rounding midpoints.</summary>
    [Fact]
    public void ProductionTraceAndFullSrtUseTheQualifiedCallerDomain()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Curve(2);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, curve, null, cancellationToken: token);
        const float first = .5f;
        var last = MathF.BitIncrement(first);
        Span<Node> expected = stackalloc Node[3];
        Span<Term> recorded = stackalloc Term[3];
        var trace = new SceneGranny1SrtCertificateTrace([]);
        SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, first, last, expected, []);
        SceneGranny1SrtCertificateCurveTrace.EncloseCallerTime(ref trace, curve, first, last, recorded);
        for (var lane = 0; lane < 3; lane++)
        {
            Assert.Equal(expected[lane].Value, recorded[lane].Taylor.Value);
            Assert.Equal(expected[lane].First, recorded[lane].Taylor.First);
            Assert.Equal(expected[lane].Second, recorded[lane].Taylor.Second);
            Assert.Equal(expected[lane].Error, recorded[lane].Taylor.Error);
        }

        var proof = SceneGranny1SrtCertificate.Enclose(source, first, last, token);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = first + ((double)last - first) * sample / 32;
            var actual = source.Sample(seconds, token).Translation;
            Assert.InRange(actual.X, proof.Components[12].RuntimeValue.Low, proof.Components[12].RuntimeValue.High);
            Assert.InRange(actual.Y, proof.Components[13].RuntimeValue.Low, proof.Components[13].RuntimeValue.High);
            Assert.InRange(actual.Z, proof.Components[14].RuntimeValue.Low, proof.Components[14].RuntimeValue.High);
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny1SrtCertificate.Enclose(source, first, last, canceled.Token));
    }

    /// <summary>Retains unequal signed controls whose quadratic coefficient slopes oppose each other.</summary>
    /// <param name="degree">The unchanged numeric degree.</param>
    /// <returns>A shared three-lane raw source fixture with dyadic controls.</returns>
    private static SceneGrannyCurve Curve(int degree)
    {
        return new SceneGrannyCurve(degree, 3, [-1, 0, 1, 2],
            [3.25f, -1.5f, .75f, -2.5f, 2.75f, -.5f, 3.25f, -.75f, 1.25f, -1.75f, .5f, -2], degree == 2 ? 3 : 0);
    }

    /// <summary>Checks actual source arithmetic at interior times and both sides of a rounding midpoint.</summary>
    /// <param name="curve">The retained source.</param>
    /// <param name="first">The stable selector interval start.</param>
    /// <param name="last">The stable selector interval end.</param>
    /// <param name="proof">The analytic enclosure, never fitted to these samples.</param>
    private static void CheckSamples(SceneGrannyCurve curve, float first, float last, ReadOnlySpan<Node> proof)
    {
        Span<float> actual = stackalloc float[3];
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = first + ((double)last - first) * sample / 32;
            SceneGranny1CurveSampler.Sample(curve, seconds, actual, TestContext.Current.CancellationToken);
            for (var lane = 0; lane < 3; lane++)
            {
                Assert.InRange(actual[lane], proof[lane].LowInclusive, proof[lane].HighInclusive);
                Assert.InRange(Math.Abs(actual[lane] - Ideal(curve, seconds, lane)), 0, proof[lane].Error);
            }
        }
    }

    /// <summary>Evaluates the test fixture's unrounded polynomial independently in decimal arithmetic.</summary>
    /// <param name="curve">The fixture with signed dyadic knots and raw controls.</param>
    /// <param name="seconds">The unrounded incoming time, also used for selector ownership.</param>
    /// <param name="lane">The numeric lane.</param>
    /// <returns>The exact-real reference to decimal precision, without native arithmetic or storage rounding.</returns>
    private static double Ideal(SceneGrannyCurve curve, double seconds, int lane)
    {
        var selected = 0;
        while (selected < curve.Times.Count - 1 && curve.Times[selected] < seconds)
        {
            selected++;
        }

        var t0 = (decimal)curve.Times[selected];
        var t1 = (decimal)(selected > 0 ? curve.Times[selected - 1] : curve.Times[0] - 1);
        var time = (decimal)seconds;
        var b = (decimal)curve.ControlPoints[Math.Max(0, selected - 1) * 3 + lane];
        var c = (decimal)curve.ControlPoints[selected * 3 + lane];
        var u = (time - t1) / (t0 - t1);
        if (curve.Degree == 1)
        {
            return (double)((1 - u) * b + u * c);
        }

        var t2 = (decimal)(selected > 1 ? curve.Times[selected - 2] : curve.Times[0] + selected - 2);
        var next = (decimal)curve.Times[Math.Min(selected + 1, curve.Times.Count - 1)];
        var v = (time - t2) / (t0 - t2);
        var mix = u + v - v * u;
        var current = (time - t1) / (next - t1) * u;
        var a = (decimal)curve.ControlPoints[Math.Max(0, selected - 2) * 3 + lane];
        return (double)((1 - mix) * a + (mix - current) * b + current * c);
    }
}
