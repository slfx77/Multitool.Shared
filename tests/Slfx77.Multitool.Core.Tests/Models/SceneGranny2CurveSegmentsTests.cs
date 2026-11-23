// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks original-knot polynomial conversion separately from native runtime fidelity admission.</summary>
public sealed class SceneGranny2CurveSegmentsTests
{
    private static readonly double[] UnchangedOutput = [91, 92, 93, 94];

    /// <summary>Nonuniform quadratic knots retain the original open-boundary polynomial controls.</summary>
    [Fact]
    public void NonuniformQuadraticControlsUseOriginalKnots()
    {
        var curve = new SceneGrannyCurve(2, 1, [0, 1, 3, 6], [0, 2, 8, 20], 999);
        var spans = Spans(curve, 0, 6);
        Assert.Equal(3, spans.Length);
        Assert.Same(curve, spans[1].Source);
        Assert.Equal(2, spans[1].SourceUpperControlIndex);
        Assert.True(spans[0].IncludesStart);
        Assert.False(spans[1].IncludesStart);
        Assert.Equal(1f, spans[1].StartSeconds);
        Assert.Equal(3f, spans[1].EndSeconds);
        var first = Controls(spans[0]);
        var middle = Controls(spans[1]);
        var last = Controls(spans[2]);
        Assert.Equal(0, first[0]);
        Assert.Equal(0, first[1]);
        Assert.Equal(2d / 3, first[2], 14);
        Assert.Equal(first[2], middle[0]);
        Assert.Equal(2, middle[1]);
        Assert.Equal(4.4, middle[2], 14);
        Assert.Equal(middle[2], last[0]);
        Assert.Equal(8, last[1]);
        Assert.Equal(20, last[2]);
    }

    /// <summary>Clipping changes the polynomial's time coordinates without sampling it into replacement keys.</summary>
    [Fact]
    public void ClippedSpanIsTheSameQuadraticPolynomial()
    {
        var curve = new SceneGrannyCurve(2, 1, [0, 1, 3, 6], [0, 2, 8, 20], 6);
        var original = Controls(Spans(curve, 0, 6)[1]);
        var clipped = Assert.Single(Spans(curve, 1.25f, 2.5f));
        var controls = Controls(clipped);
        for (var sample = 0; sample <= 8; sample++)
        {
            var amount = sample / 8d;
            var seconds = 1.25 + 1.25 * amount;
            Assert.Equal(Evaluate(original, (seconds - 1) / 2), Evaluate(controls, amount), 12);
        }
    }

    /// <summary>The ideal polynomial agrees with the existing numeric evaluator within its explicit rounding for these inputs.</summary>
    /// <param name="degree">The linear or quadratic source degree.</param>
    /// <param name="precision">The source lane arithmetic precision.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void NumericPolynomialMatchesIndependentSamplerExamples(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 1, [0, 1, 3, 6], [0, 2, 8, 20], degree == 2 ? 6 : 0);
        Span<float> actual = stackalloc float[1];
        foreach (var span in SceneGranny2CurveSegments.Enumerate(curve, 0, 6, precision,
                     cancellationToken: TestContext.Current.CancellationToken))
        {
            var controls = Controls(span);
            for (var sample = 0; sample <= 8; sample++)
            {
                var amount = sample / 8f;
                var seconds = span.StartSeconds + (span.EndSeconds - span.StartSeconds) * amount;
                SceneGranny2NumericSampler.Sample(curve, seconds, precision, actual, TestContext.Current.CancellationToken);
                Assert.InRange(Math.Abs(Evaluate(controls, amount) - actual[0]), 0, .00002);
            }
        }
    }

    /// <summary>Upper-held STEP windows retain their jump ownership, including a requested initial knot instant.</summary>
    [Fact]
    public void DegreeZeroRetainsInclusiveUpperControlAndInitialInstant()
    {
        var curve = new SceneGrannyCurve(0, 1, [0, 1, 3], [10, 20, 30]);
        var complete = Spans(curve, 0, 3);
        Assert.Equal(2, complete.Length);
        Assert.All(Controls(complete[0]), value => Assert.Equal(20, value));
        Assert.All(Controls(complete[1]), value => Assert.Equal(30, value));
        var clipped = Spans(curve, 1, 2);
        Assert.Equal(2, clipped.Length);
        Assert.True(clipped[0].IsInstant);
        Assert.True(clipped[0].IncludesStart);
        Assert.Equal(1f, clipped[0].EndSeconds);
        Assert.All(Controls(clipped[0]), value => Assert.Equal(20, value));
        Assert.False(clipped[1].IncludesStart);
        Assert.All(Controls(clipped[1]), value => Assert.Equal(30, value));
        var instant = Assert.Single(Spans(curve, 1, 1));
        Span<float> expected = stackalloc float[1];
        SceneGranny2NumericSampler.Sample(curve, 1, SceneGranny2Precision.Pc53, expected,
            TestContext.Current.CancellationToken);
        Assert.Equal(expected[0], Controls(instant)[0]);
    }

    /// <summary>Singletons hold every original component without normalization or Float32 bit mutation.</summary>
    /// <param name="degree">The retained singleton degree.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SingletonHoldsAnyFiniteRangeAndUnnormalizedControls(int degree)
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneGrannyCurve(degree, 4, [2], [negativeZero, 2, -3, 4]);
        var span = Assert.Single(SceneGranny2CurveSegments.Enumerate(curve, -float.MaxValue, float.MaxValue,
            SceneGranny2Precision.Pc24, quaternion: true, TestContext.Current.CancellationToken));
        var output = Controls(span);
        for (var control = 0; control < 3; control++)
        {
            Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(output[control * 4]));
            Assert.Equal(2, output[control * 4 + 1]);
            Assert.Equal(-3, output[control * 4 + 2]);
            Assert.Equal(4, output[control * 4 + 3]);
        }
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(curve.ControlPoints[0]));
    }

    /// <summary>Only padded windows align signs; an initial instant retains the preceding raw quaternion value.</summary>
    [Fact]
    public void QuaternionBoundaryPolicyDoesNotRewriteInteriorControls()
    {
        var curve = new SceneGrannyCurve(2, 4, [0, 1, 2, 3],
            [0, 0, 0, 1, 0, 0, 0, -1, 0, 0, 0, -1, 0, 0, 0, -1], 3);
        var original = curve.ControlPoints.ToArray();
        var spans = SceneGranny2CurveSegments.Enumerate(curve, 1, 2, SceneGranny2Precision.Pc53,
            quaternion: true, TestContext.Current.CancellationToken).ToArray();
        Assert.Equal(2, spans.Length);
        Assert.True(spans[0].IsInstant);
        Assert.Equal(1, Controls(spans[0])[3]);
        Assert.False(spans[1].IncludesStart);
        var interior = Controls(spans[1]);
        Assert.Equal(0, interior[3]);
        Assert.Equal(-1, interior[7]);
        Assert.Equal(-1, interior[11]);
        Assert.Equal(original, curve.ControlPoints);
    }

    /// <summary>The padded sign decision retains source operation precision rather than an ordinary double dot product.</summary>
    [Fact]
    public void QuaternionBoundarySignComparisonUsesSourcePrecision()
    {
        // Native order is w, z, y, x. PC24 rounds 1 - 2^-25 to 1 before subtracting 1;
        // PC53 retains the negative residual, so only PC53 flips the second original control.
        var curve = new SceneGrannyCurve(2, 4, [0, 1, 2],
            [1, 1, 1, 1, 0, -1, -1f / 33554432, 1, 0, 0, 0, 1], 2);
        var pc24 = Assert.Single(SceneGranny2CurveSegments.Enumerate(curve, 0, 1,
            SceneGranny2Precision.Pc24, quaternion: true, TestContext.Current.CancellationToken));
        var pc53 = Assert.Single(SceneGranny2CurveSegments.Enumerate(curve, 0, 1,
            SceneGranny2Precision.Pc53, quaternion: true, TestContext.Current.CancellationToken));
        Assert.Equal(1, Controls(pc24)[11]);
        Assert.Equal(0, Controls(pc53)[11]);
        Assert.Equal(1f, curve.ControlPoints[7]);
    }

    /// <summary>Invalid domains and repeated knots refuse before returning a partially usable enumeration.</summary>
    [Fact]
    public void UnsupportedAndInvalidInputsAreRejected()
    {
        var curve = new SceneGrannyCurve(1, 1, [0, 1], [2, 4]);
        var repeated = new SceneGrannyCurve(1, 1, [0, 0, 1], [1, 2, 3]);
        Assert.Throws<NotSupportedException>(() => Spans(repeated, 0, 1));
        Assert.Throws<ArgumentNullException>(() => Spans(null!, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Spans(curve, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Spans(curve, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Spans(curve, 0, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2CurveSegments.Enumerate(curve, 0, 1,
            (SceneGranny2Precision)(-1), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneGranny2CurveSegments.Enumerate(curve, 0, 1,
            SceneGranny2Precision.Pc53, quaternion: true, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => Controls(default));
    }

    /// <summary>Cancellation between windows and during publication leaves caller storage untouched.</summary>
    [Fact]
    public void CancellationAndShortDestinationPreserveCallerStorage()
    {
        var curve = new SceneGrannyCurve(1, 1, [0, 1, 2], [0, 2, 3]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var iterator = SceneGranny2CurveSegments.Enumerate(curve, 0, 2,
            SceneGranny2Precision.Pc53, cancellationToken: cancellation.Token).GetEnumerator();
        Assert.True(iterator.MoveNext());
        var span = iterator.Current;
        var output = (double[])UnchangedOutput.Clone();
        Assert.Throws<ArgumentException>(() => span.CopyQuadraticBezierControls(output.AsSpan(0, 2),
            TestContext.Current.CancellationToken));
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => iterator.MoveNext());
        Assert.Throws<OperationCanceledException>(() => span.CopyQuadraticBezierControls(output, cancellation.Token));
        Assert.Equal(UnchangedOutput, output);
        span.CopyQuadraticBezierControls(output, TestContext.Current.CancellationToken);
        Assert.Equal(94, output[3]);
    }

    /// <summary>Materializes only a small test fixture with the current test cancellation token.</summary>
    private static SceneGranny2CurveSpan[] Spans(SceneGrannyCurve curve, float start, float end)
    {
        return SceneGranny2CurveSegments.Enumerate(curve, start, end, SceneGranny2Precision.Pc53,
            cancellationToken: TestContext.Current.CancellationToken).ToArray();
    }

    /// <summary>Copies one fixture span's bounded controls.</summary>
    private static double[] Controls(SceneGranny2CurveSpan span)
    {
        var result = new double[3 * span.ComponentCount];
        span.CopyQuadraticBezierControls(result, TestContext.Current.CancellationToken);
        return result;
    }

    /// <summary>Evaluates one scalar Bernstein polynomial independently of the conversion implementation.</summary>
    private static double Evaluate(IReadOnlyList<double> controls, double amount)
    {
        var inverse = 1 - amount;
        return inverse * inverse * controls[0] + 2 * inverse * amount * controls[1] + amount * amount * controls[2];
    }
}
