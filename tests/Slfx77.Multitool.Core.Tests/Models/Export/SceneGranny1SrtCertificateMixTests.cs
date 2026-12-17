// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks quadratic coefficient correlation against the original arithmetic and actual qualified source sampling.</summary>
public sealed class SceneGranny1SrtCertificateMixTests
{
    /// <summary>Near-one coefficients charge their small complements, retaining all original Taylor fields.</summary>
    [Fact]
    public void SharedOccurrencesTightenErrorWithoutReplacingTheReferenceGraph()
    {
        var first = new Node(Bound.FromBounds(.8125, .828125), Bound.Exact(.5), Bound.Exact(.25), 1d / 1048576);
        var second = new Node(Bound.FromBounds(.875, .890625), Bound.Exact(.25), Bound.Exact(-.5), 1d / 2097152);
        var original = Original(first, second);
        var refined = SceneGranny1SrtCertificateMix.Refine(first, second, original);
        Assert.Equal(original.Value, refined.Value);
        Assert.Equal(original.First, refined.First);
        Assert.Equal(original.Second, refined.Second);
        Assert.InRange(refined.Error, double.Epsilon, original.Error / 4);
        CheckRuntime(first, second, refined);
    }

    /// <summary>Signed extrapolated domains retain their cross term and the qualified final Float32 store.</summary>
    /// <param name="firstLow">First input domain lower bound.</param>
    /// <param name="firstHigh">First input domain upper bound.</param>
    /// <param name="secondLow">Second input domain lower bound.</param>
    /// <param name="secondHigh">Second input domain upper bound.</param>
    [Theory]
    [InlineData(-2d, -1.75, 1.5, 1.75)]
    [InlineData(1.25, 1.5, -1d, -.75)]
    [InlineData(-.25, .25, -.5, .5)]
    public void ExtrapolatedAndSignedInputsKeepEveryActualPerturbation(double firstLow, double firstHigh,
        double secondLow, double secondHigh)
    {
        var first = new Node(Bound.FromBounds(firstLow, firstHigh), Bound.Exact(1), Bound.Exact(0), 1d / 4096);
        var second = new Node(Bound.FromBounds(secondLow, secondHigh), Bound.Exact(-1), Bound.Exact(0), 1d / 8192);
        var original = Original(first, second);
        var refined = SceneGranny1SrtCertificateMix.Refine(first, second, original);
        Assert.Equal(original.Value, refined.Value);
        Assert.Equal(original.First, refined.First);
        Assert.Equal(original.Second, refined.Second);
        Assert.InRange(refined.Error, 0, original.Error);
        CheckRuntime(first, second, refined);
    }

    /// <summary>The actual numeric sampler preserves unequal signed controls before, inside and beyond its knot domain.</summary>
    /// <param name="first">Start of a stable selector interval.</param>
    /// <param name="last">End of the same interval.</param>
    [Theory]
    [InlineData(-3f, -2.5f)]
    [InlineData(-.75f, .25f)]
    [InlineData(3.5f, 4f)]
    public void QualifiedCurveKeepsSignedControlsAndInteriorSamples(float first, float last)
    {
        var token = TestContext.Current.CancellationToken;
        float[] controls = [1, -.5f, 2, 2, -1, 3, -1, 1.5f, -2, .75f, -.25f, -1];
        var curve = new SceneGrannyCurve(2, 3, [-2, -1, 1, 3], controls, 5);
        Span<Node> proof = stackalloc Node[3];
        Span<float> actual = stackalloc float[3];
        SceneGranny1SrtCertificateCurve.Enclose(curve, first, last,
            SceneGranny1SrtCertificateTime.Enclose(first, last), proof);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = first + ((double)last - first) * sample / 32;
            SceneGranny1CurveSampler.Sample(curve, (float)seconds, actual, token);
            for (var lane = 0; lane < 3; lane++)
            {
                var ideal = Ideal(curve, seconds, lane);
                Assert.InRange(actual[lane], proof[lane].LowInclusive, proof[lane].HighInclusive);
                Assert.InRange(Math.Abs(actual[lane] - ideal), 0, proof[lane].Error);
            }
        }

        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>Nonfinite optional inputs and overflowing independent boxes retain the original certified fallback.</summary>
    [Fact]
    public void OptionalOverflowNeverReplacesTheOriginalScalarCertificate()
    {
        var original = new Node(Bound.Exact(.5), Bound.Exact(2), Bound.Exact(-3), .001);
        Node[] invalid =
        [
            new(Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), double.PositiveInfinity),
            Node.Constant(1e200)
        ];
        foreach (var first in invalid)
        {
            var refined = SceneGranny1SrtCertificateMix.Refine(first, Node.Constant(2), original);
            Assert.Equal(original.Value, refined.Value);
            Assert.Equal(original.First, refined.First);
            Assert.Equal(original.Second, refined.Second);
            Assert.Equal(original.Error, refined.Error);
        }
    }

    /// <summary>Retains the original qualified add/product/subtract/store schedule for exact field comparison.</summary>
    /// <param name="u">First ideal input with complete runtime error.</param>
    /// <param name="v">Second ideal input with complete runtime error.</param>
    /// <returns>The existing independently propagated coefficient certificate.</returns>
    private static Node Original(Node u, Node v)
    {
        return Store(Subtract(Add(u, v), Multiply(v, u)));
    }

    /// <summary>
    ///     Exercises both error signs and interior reference points against an independently evaluated actual weighted
    ///     coefficient.
    /// </summary>
    /// <param name="first">The bounded ideal first input and its perturbation radius.</param>
    /// <param name="second">The bounded ideal second input and its perturbation radius.</param>
    /// <param name="proof">The analytic refined coefficient bound, without sampled fitting.</param>
    private static void CheckRuntime(Node first, Node second, Node proof)
    {
        for (var sample = 0; sample <= 16; sample++)
        {
            // All fixture values and fractions are small dyadics. These reference operations are exact binary64.
            var u = first.Value.Low + (first.Value.High - first.Value.Low) * sample / 16;
            var v = second.Value.Low + (second.Value.High - second.Value.Low) * (16 - sample) / 16;
            var ideal = u + v - v * u;
            for (var signs = 0; signs < 4; signs++)
            {
                var actualU = u + ((signs & 1) == 0 ? -first.Error : first.Error);
                var actualV = v + ((signs & 2) == 0 ? -second.Error : second.Error);
                var actual = (float)(actualU + actualV - actualV * actualU);
                Assert.InRange(Math.Abs(actual - ideal), 0, proof.Error);
                Assert.InRange(actual, proof.LowInclusive, proof.HighInclusive);
            }
        }
    }

    /// <summary>Evaluates the fixture's ideal padded quadratic independently in decimal arithmetic.</summary>
    /// <param name="curve">The four-control fixture with its original signed controls.</param>
    /// <param name="seconds">An unrounded source second in one of the explicit test windows.</param>
    /// <param name="lane">One original numeric lane.</param>
    /// <returns>The reference quadratic value, without native Float32 coefficient or output stores.</returns>
    private static double Ideal(SceneGrannyCurve curve, double seconds, int lane)
    {
        if (seconds < -2)
        {
            return curve.ControlPoints[lane];
        }

        var selected = seconds <= 1 ? 2 : 3;
        decimal t0 = (decimal)curve.Times[selected],
            t1 = (decimal)curve.Times[selected - 1],
            t2 = (decimal)curve.Times[selected - 2];
        var next = (decimal)curve.Times[Math.Min(selected + 1, curve.Times.Count - 1)];
        var time = (decimal)seconds;
        var u = (time - t1) / (t0 - t1);
        var v = (time - t2) / (t0 - t2);
        var mix = u + v - v * u;
        var current = (time - t1) / (next - t1) * u;
        var a = (decimal)curve.ControlPoints[(selected - 2) * 3 + lane];
        var b = (decimal)curve.ControlPoints[(selected - 1) * 3 + lane];
        var c = (decimal)curve.ControlPoints[selected * 3 + lane];
        return (double)((1 - mix) * a + (mix - current) * b + current * c);
    }
}
