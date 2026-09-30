// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks actual numeric dependencies on one caller-time identity without a second full-frame evaluation.</summary>
public sealed class SceneGranny1SrtSharedTimeTraceTests
{
    /// <summary>Two distinct raw curves cancel their common time perturbation while retaining independent native stores.</summary>
    /// <param name="degree">The retained native linear or quadratic numeric degree.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void OneTimeIdentityRetainsCrossCurveCancellation(int degree)
    {
        var shared = SumProof(degree, true);
        var independent = SumProof(degree, false);
        Assert.Equal(independent.Value, shared.Value);
        Assert.Equal(independent.First, shared.First);
        Assert.Equal(independent.Second, shared.Second);
        Assert.InRange(shared.Error, double.Epsilon, independent.Error);
        Assert.True(shared.Error < independent.Error);
        var first = OppositeCurve(degree, 1);
        var second = OppositeCurve(degree, -1);
        Span<float> a = stackalloc float[1];
        Span<float> b = stackalloc float[1];
        var start = MathF.BitDecrement(.5f);
        var stop = MathF.BitIncrement(.5f);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = start + ((double)stop - start) * sample / 32;
            SceneGranny1CurveSampler.Sample(first, seconds, a, TestContext.Current.CancellationToken);
            SceneGranny1CurveSampler.Sample(second, seconds, b, TestContext.Current.CancellationToken);
            Assert.Equal(-a[0], b[0]);
            Assert.InRange((double)a[0] + b[0], shared.LowInclusive, shared.HighInclusive);
        }
    }

    /// <summary>Signed padded, interior and extrapolated curves preserve scalar data and actual raw four-lane samples.</summary>
    /// <param name="degree">The unchanged native numeric degree.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void CompleteNativeOperationGraphEnclosesRawSamplesWithoutReplacingTaylorFields(int degree)
    {
        var curve = Curve(degree);
        var controls = curve.ControlPoints.ToArray();
        (float First, float Last)[] windows = [(-2.5f, -2.25f), (-.75f, -.25f), (.49f, .51f), (1.25f, 1.5f)];
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[256];
        Span<Bound> adjoints = stackalloc Bound[256];
        Span<Scalar> original = stackalloc Scalar[4];
        Span<Scalar> proof = stackalloc Scalar[4];
        Span<Term> terms = stackalloc Term[4];
        Span<float> actual = stackalloc float[4];
        foreach (var window in windows)
        {
            var trace = new SceneGranny1SrtCertificateTrace(steps);
            var time = trace.Source(SceneGranny1SrtCertificateTime.Enclose(window.First, window.Last));
            SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, window.First, window.Last, original, []);
            SceneGranny1SrtCertificateCurveTrace.EncloseSharedCallerTime(ref trace, curve, window.First, window.Last, time, terms);
            for (var lane = 0; lane < 4; lane++)
            {
                proof[lane] = trace.Refine(terms[lane], adjoints);
                Assert.Equal(original[lane].Value, proof[lane].Value);
                Assert.Equal(original[lane].First, proof[lane].First);
                Assert.Equal(original[lane].Second, proof[lane].Second);
                Assert.InRange(proof[lane].Error, 0, original[lane].Error);
            }
            for (var sample = 0; sample <= 32; sample++)
            {
                var seconds = window.First + ((double)window.Last - window.First) * sample / 32;
                SceneGranny1CurveSampler.Sample(curve, seconds, actual, TestContext.Current.CancellationToken);
                for (var lane = 0; lane < 4; lane++)
                    Assert.InRange(actual[lane], proof[lane].LowInclusive, proof[lane].HighInclusive);
            }
        }
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>Exhausting the trace immediately after time ownership preserves the complete established scalar fallback.</summary>
    /// <param name="degree">Any admitted raw degree, including the unchanged constant path.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CapacityExhaustionDoesNotLoseScalarEvidence(int degree)
    {
        var curve = Curve(degree);
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[1];
        Span<Bound> adjoints = stackalloc Bound[1];
        Span<Scalar> original = stackalloc Scalar[4];
        Span<Term> terms = stackalloc Term[4];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var time = trace.Source(SceneGranny1SrtCertificateTime.Enclose(.49f, .51f));
        SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, .49f, .51f, original, []);
        SceneGranny1SrtCertificateCurveTrace.EncloseSharedCallerTime(ref trace, curve, .49f, .51f, time, terms);
        for (var lane = 0; lane < 4; lane++) AssertSame(original[lane], trace.Refine(terms[lane], adjoints));
    }

    /// <summary>A singleton caller time retains the existing affine-source trace rather than replacing its established bounds.</summary>
    /// <param name="degree">The original native numeric degree.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void PointSourcesRetainThePreviousAffineTraceExactly(int degree)
    {
        var curve = Curve(degree);
        Span<SceneGranny1SrtCertificateTraceStep> beforeSteps = stackalloc SceneGranny1SrtCertificateTraceStep[64];
        Span<SceneGranny1SrtCertificateTraceStep> afterSteps = stackalloc SceneGranny1SrtCertificateTraceStep[64];
        Span<Bound> adjoints = stackalloc Bound[64];
        Span<Term> before = stackalloc Term[4];
        Span<Term> after = stackalloc Term[4];
        var previous = new SceneGranny1SrtCertificateTrace(beforeSteps);
        var current = new SceneGranny1SrtCertificateTrace(afterSteps);
        var time = new Term(SceneGranny1SrtCertificateTime.Enclose(.5f, .5f), -1);
        SceneGranny1SrtCertificateCurveTrace.EncloseCallerTime(ref previous, curve, .5f, .5f, before);
        SceneGranny1SrtCertificateCurveTrace.EncloseSharedCallerTime(ref current, curve, .5f, .5f, time, after);
        for (var lane = 0; lane < 4; lane++)
            AssertSame(previous.Refine(before[lane], adjoints), current.Refine(after[lane], adjoints));
    }

    /// <summary>The new primitive encloses actual constant division and inherited input errors with either divisor sign.</summary>
    /// <param name="divisor">An exactly retained non-power-of-two denominator.</param>
    [Theory]
    [InlineData(3d)]
    [InlineData(-7d)]
    public void DivisionRetainsTheOriginalOperationAndSharedInput(double divisor)
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[8];
        Span<Bound> adjoints = stackalloc Bound[8];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var input = Scalar.Parameter(Bound.FromBounds(.125, .75), Math.ScaleB(1d, -28));
        var original = Arithmetic.Divide(input, divisor);
        var term = trace.Source(input);
        var proof = trace.Refine(trace.Divide(term, divisor, original), adjoints);
        Assert.Equal(original.Value, proof.Value);
        Assert.Equal(original.First, proof.First);
        Assert.Equal(original.Second, proof.Second);
        Assert.InRange(proof.Error, 0, original.Error);
        for (var sample = 0; sample <= 16; sample++)
        {
            var value = .125 + .625 * sample / 16;
            var ideal = (double)((decimal)value / (decimal)divisor);
            var actual = (value + input.Error * (sample / 8d - 1)) / divisor;
            Assert.InRange(actual, proof.LowInclusive, proof.HighInclusive);
            Assert.InRange(Math.Abs(actual - ideal), 0, proof.Error);
        }
    }

    /// <summary>A native zero divisor is still rejected by the scalar admission before an optional graph can record it.</summary>
    [Fact]
    public void InvalidNativeSelectorArithmeticCannotEnterTheNewTrace()
    {
        var repeated = new SceneGrannyCurve(2, 4, [0, 0], [1, 0, 0, 1, 2, 0, 0, 1], 1);
        Assert.Throws<NotSupportedException>(() => RecordInvalid(repeated));
    }

    /// <summary>Builds the two actual numeric sources with either one common or two independent time identities.</summary>
    /// <param name="degree">The native numeric degree.</param><param name="shared">Whether both sources use the same time step.</param>
    /// <returns>The unchanged ideal sum with its independently certified trace error.</returns>
    private static Scalar SumProof(int degree, bool shared)
    {
        var start = MathF.BitDecrement(.5f);
        var stop = MathF.BitIncrement(.5f);
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[256];
        Span<Bound> adjoints = stackalloc Bound[256];
        Span<Term> first = stackalloc Term[1];
        Span<Term> second = stackalloc Term[1];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var time = SceneGranny1SrtCertificateTime.Enclose(start, stop);
        var firstTime = trace.Source(time);
        var secondTime = shared ? firstTime : trace.Source(time);
        SceneGranny1SrtCertificateCurveTrace.EncloseSharedCallerTime(ref trace, OppositeCurve(degree, 1), start, stop, firstTime, first);
        SceneGranny1SrtCertificateCurveTrace.EncloseSharedCallerTime(ref trace, OppositeCurve(degree, -1), start, stop, secondTime, second);
        var scalar = Arithmetic.Add(first[0].Taylor, second[0].Taylor);
        return trace.Refine(trace.Sum(first[0], second[0], scalar, false), adjoints);
    }

    /// <summary>Owns the bounded ref-struct scratch needed to test rejection without capturing it in a delegate.</summary>
    /// <param name="curve">The deliberately undefined native source.</param>
    private static void RecordInvalid(SceneGrannyCurve curve)
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[64];
        Span<Term> terms = stackalloc Term[4];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var time = trace.Source(SceneGranny1SrtCertificateTime.Enclose(.25f, .75f));
        SceneGranny1SrtCertificateCurveTrace.EncloseSharedCallerTime(ref trace, curve, .25f, .75f, time, terms);
    }

    /// <summary>Creates an unchanged signed four-lane source with no unit-quaternion projection.</summary>
    /// <param name="degree">The raw degree.</param><returns>The immutable fixture.</returns>
    private static SceneGrannyCurve Curve(int degree) => new(degree, 4, [-1, 0, 1],
        [.125f, -.25f, .0625f, .75f, .5f, -.125f, .25f, -.875f, -.25f, .375f, -.125f, .625f], degree == 2 ? 2 : 0);

    /// <summary>Creates opposite scalar polynomials with small values around the tested source-time interval.</summary>
    /// <param name="degree">The retained degree.</param><param name="sign">Exact positive or negative orientation.</param>
    /// <returns>The original controls, whose independently sampled outputs cancel.</returns>
    private static SceneGrannyCurve OppositeCurve(int degree, float sign) => degree == 1
        ? new SceneGrannyCurve(1, 1, [-1, 0, 1], [-1.5f * sign, -.5f * sign, .5f * sign])
        : new SceneGrannyCurve(2, 1, [-1, 0, 1], [-.25f * sign, -.25f * sign, .75f * sign], 2);

    /// <summary>Checks that fallback/reference preservation includes every scalar field.</summary>
    /// <param name="expected">The independently retained scalar certificate.</param><param name="actual">The trace result.</param>
    private static void AssertSame(Scalar expected, Scalar actual)
    {
        Assert.Equal(expected.Value, actual.Value);
        Assert.Equal(expected.First, actual.First);
        Assert.Equal(expected.Second, actual.Second);
        Assert.Equal(expected.Error, actual.Error);
    }
}
