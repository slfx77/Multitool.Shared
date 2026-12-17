// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises cross-lane coefficient ownership against actual source sampling and complete native SRT composition.</summary>
public sealed class SceneGranny1SrtCurveCorrelationTests
{
    /// <summary>Opposite control lanes share coefficient perturbations, while their independent final stores remain charged.</summary>
    /// <param name="degree">The linear or quadratic native weighted-expression policy.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void OppositeLanesCancelSharedErrorsWithoutErasingStoreNoise(int degree)
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Curve(degree);
        var time = Node.Parameter(Bound.Exact(.5), .01);
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[64];
        Span<Bound> adjoints = stackalloc Bound[64];
        Span<Term> terms = stackalloc Term[4];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        SceneGranny1SrtCertificateCurveTrace.Enclose(ref trace, curve, .5f, .5f, time, terms);
        var original = Arithmetic.Add(terms[0].Taylor, terms[2].Taylor);
        var sum = trace.Sum(terms[0], terms[2], original, false);
        var proof = trace.Refine(sum, adjoints);
        Assert.Equal(original.Value, proof.Value);
        Assert.Equal(original.First, proof.First);
        Assert.Equal(original.Second, proof.Second);
        Assert.InRange(proof.Error, double.Epsilon, original.Error / 100);
        Span<float> actual = stackalloc float[4];
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = .5 + .009 * (sample / 16d - 1);
            SceneGranny1CurveSampler.Sample(curve, seconds, actual, token);
            Assert.Equal(-actual[0], actual[2]);
            Assert.InRange((double)actual[0] + actual[2], proof.LowInclusive, proof.HighInclusive);
        }
    }

    /// <summary>
    ///     Independent reduction noise covers all corners of the actual coefficient box without charging coefficient
    ///     error twice.
    /// </summary>
    /// <param name="quadratic">Whether both mixed and selected-control coefficients are independently perturbed.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeReductionAndStoreAreBoundedOverTheCompleteCoefficientBox(bool quadratic)
    {
        const double first = .1234567f, middle = -.7654321f, last = 1.3765432f;
        const double mixValue = .375, currentValue = .125, error = 1d / 1024;
        var mix = new Node(Bound.Exact(mixValue), Bound.Exact(1), Bound.Exact(0), error);
        var current = new Node(Bound.Exact(currentValue), Bound.Exact(1), Bound.Exact(0), error);
        var decomposition = quadratic
            ? SceneGranny1SrtCertificateCoefficientLane.Quadratic(mix, current, first, middle, last)
            : SceneGranny1SrtCertificateCoefficientLane.Linear(mix, first, last);
        Assert.True(decomposition.IsAvailable);
        Assert.InRange(decomposition.IndependentError, double.Epsilon, error / 100);
        var outcomes = new HashSet<float>();
        var hasRounding = false;
        for (var i = 0; i <= 16; i++)
        {
            for (var j = 0; j <= 16; j++)
            {
                var actualMix = mixValue + error * (i / 8d - 1);
                var actualCurrent = currentValue + error * (j / 8d - 1);
                var exact = quadratic
                    ? (1 - actualMix) * first + (actualMix - actualCurrent) * middle + actualCurrent * last
                    : (1 - actualMix) * first + actualMix * last;
                // Every input and operation above is a small dyadic here, so the binary64 value is exact.
                // The stored result still crosses Float32 cells, exercising a real rounding-only residual.
                var stored = (float)exact;
                outcomes.Add(stored);
                var residual = Math.Abs(stored - exact);
                hasRounding |= residual > 0;
                Assert.InRange(residual, 0, decomposition.IndependentError);
            }
        }

        Assert.True(outcomes.Count > 16);
        Assert.True(hasRounding);
    }

    /// <summary>
    ///     The production seam preserves every reference/derivative and encloses nonunit signed quaternions after full
    ///     native composition.
    /// </summary>
    /// <param name="degree">The raw linear or quadratic numeric interpolation retained by the source.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void FullSrtKeepsOriginalScalarGraphAndActualSamples(int degree)
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Curve(degree);
        var controls = curve.ControlPoints.ToArray();
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, curve, cancellationToken: token);
        Span<Node> original = stackalloc Node[16];
        Span<Node> refined = stackalloc Node[16];
        (float First, float Last)[] windows = [(.5f, .5f), (.5f, MathF.BitIncrement(.5f)), (.49f, .51f)];
        var tighter = false;
        foreach (var window in windows)
        {
            SceneGranny1SrtCertificateMath.EncloseScalar(source, window.First, window.Last, original, token);
            SceneGranny1SrtCertificateMath.Enclose(source, window.First, window.Last, refined, token);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(original[lane].Value, refined[lane].Value);
                Assert.Equal(original[lane].First, refined[lane].First);
                Assert.Equal(original[lane].Second, refined[lane].Second);
                Assert.InRange(refined[lane].Error, 0, original[lane].Error);
                tighter |= refined[lane].Error < original[lane].Error;
            }

            for (var sample = 0; sample <= 16; sample++)
            {
                var seconds = window.First + ((double)window.Last - window.First) * sample / 16;
                var actual = Components(source.Sample(seconds, token));
                for (var lane = 0; lane < 16; lane++)
                {
                    Assert.InRange(actual[lane], refined[lane].LowInclusive, refined[lane].HighInclusive);
                }
            }
        }

        Assert.True(tighter);
        Assert.Equal(controls, curve.ControlPoints);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny1SrtCertificate.Enclose(source, .49f, .51f, cancellation.Token));
    }

    /// <summary>Fixed-capacity exhaustion keeps the original scalar proof, including degree-zero source behavior.</summary>
    /// <param name="degree">A constant, linear or quadratic source policy.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ExhaustedOptionalTracePreservesEveryScalarField(int degree)
    {
        var curve = Curve(degree);
        var time = SceneGranny1SrtCertificateTime.Enclose(.49f, .51f);
        Span<Node> expected = stackalloc Node[4];
        Span<Term> actual = stackalloc Term[4];
        var trace = new SceneGranny1SrtCertificateTrace([]);
        SceneGranny1SrtCertificateCurve.Enclose(curve, .49f, .51f, time, expected);
        SceneGranny1SrtCertificateCurveTrace.Enclose(ref trace, curve, .49f, .51f, time, actual);
        for (var lane = 0; lane < 4; lane++)
        {
            var result = trace.Refine(actual[lane], []);
            Assert.Equal(expected[lane].Value, result.Value);
            Assert.Equal(expected[lane].First, result.First);
            Assert.Equal(expected[lane].Second, result.Second);
            Assert.Equal(expected[lane].Error, result.Error);
        }
    }

    /// <summary>A nonfinite optional coefficient domain cannot poison an otherwise independent scalar trace.</summary>
    [Fact]
    public void NonfiniteOptionalDecompositionRetainsTheIndependentSource()
    {
        var invalid = new Node(Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), double.PositiveInfinity);
        Assert.False(SceneGranny1SrtCertificateCoefficientLane.Linear(invalid, 0, 1).IsAvailable);
        Assert.False(SceneGranny1SrtCertificateCoefficientLane.Quadratic(Node.Constant(.5), invalid, 0, 1, 2)
            .IsAvailable);
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[4];
        Span<Bound> adjoints = stackalloc Bound[4];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var original = new Node(Bound.Exact(.25), Bound.Exact(2), Bound.Exact(3), .001);
        var expected = trace.Source(original);
        var actual = trace.AffineSource(original, original.Value, Term.Constant(0), Term.Constant(0),
            Bound.Exact(1), Bound.Exact(0), double.PositiveInfinity);
        var expectedProof = trace.Refine(expected, adjoints);
        var actualProof = trace.Refine(actual, adjoints);
        Assert.Equal(expectedProof.Value, actualProof.Value);
        Assert.Equal(expectedProof.First, actualProof.First);
        Assert.Equal(expectedProof.Second, actualProof.Second);
        Assert.Equal(expectedProof.Error, actualProof.Error);
    }

    /// <summary>A constant source's interval no longer loses its unique Float32 image merely because basis weights vary.</summary>
    /// <param name="degree">The qualified linear or quadratic expression, executed without a constant-curve shortcut.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ConstantIntervalRetainsPointSizedStoreEvidenceAndOriginalTaylorData(int degree)
    {
        var curve = new SceneGrannyCurve(degree, 4, [-1, 0, 1],
            [.5f, -.5f, .25f, .75f, .5f, -.5f, .25f, .75f, .5f, -.5f, .25f, .75f], degree == 2 ? 2 : 0);
        var interval = StoredFirstLane(curve, .25f, .75f, out var original);
        var point = StoredFirstLane(curve, .5f, .5f, out _);
        Assert.Equal(original.Value, interval.Value);
        Assert.Equal(original.First, interval.First);
        Assert.Equal(original.Second, interval.Second);
        Assert.InRange(interval.Error, double.Epsilon, point.Error * 2);
        Assert.True(interval.Error < original.Error / 1000);
        Span<float> actual = stackalloc float[4];
        for (var sample = 0; sample <= 32; sample++)
        {
            SceneGranny1CurveSampler.Sample(curve, .25 + sample / 64d, actual, TestContext.Current.CancellationToken);
            Assert.Equal(.5f, actual[0]);
            Assert.InRange(Math.Abs(actual[0] - .5), 0, interval.Error);
        }
    }

    /// <summary>Records the actual source seam and its following Float32 store in bounded trace storage.</summary>
    /// <param name="curve">The unchanged qualified numeric channel.</param>
    /// <param name="first">Inclusive stable-selector start.</param>
    /// <param name="last">Inclusive stable-selector stop.</param>
    /// <param name="original">The unchanged independently certified scalar store, before trace refinement.</param>
    /// <returns>The same Taylor data with the optional source-correlated store error.</returns>
    private static Node StoredFirstLane(SceneGrannyCurve curve, float first, float last, out Node original)
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[32];
        Span<Bound> adjoints = stackalloc Bound[32];
        Span<Term> terms = stackalloc Term[4];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        SceneGranny1SrtCertificateCurveTrace.Enclose(ref trace, curve, first, last,
            SceneGranny1SrtCertificateTime.Enclose(first, last), terms);
        original = Arithmetic.Store(terms[0].Taylor);
        return trace.Refine(trace.Store(terms[0], original), adjoints);
    }

    /// <summary>Retains three signed, nonunit quaternion controls with opposite vector lanes and varying amplitude.</summary>
    /// <param name="degree">The original degree, without normalizing or replacing any control.</param>
    /// <returns>The same immutable control/domain fixture for all supported numeric degrees.</returns>
    private static SceneGrannyCurve Curve(int degree)
    {
        return new SceneGrannyCurve(degree, 4, [-1, 0, 1],
            [.125f, .125f, -.125f, .75f, .25f, .25f, -.25f, .875f, .375f, .375f, -.375f, 1],
            degree == 2 ? 2 : 0);
    }

    /// <summary>Reads full affine geometry directly without unit quaternion projection or decomposition.</summary>
    /// <param name="matrix">An actual qualified source sample.</param>
    /// <returns>Sixteen row-major lane values.</returns>
    private static double[] Components(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24, matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
