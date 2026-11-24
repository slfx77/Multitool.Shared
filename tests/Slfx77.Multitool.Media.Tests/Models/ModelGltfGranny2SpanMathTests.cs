// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks the Hermite form of single Granny 2 knot spans and the glTF evaluation of stored keys.</summary>
public sealed class ModelGltfGranny2SpanMathTests
{
    /// <summary>
    ///     A quadratic translation span is its own Hermite segment: over knots 0 to 4 with x controls 0, 0, 0, 1, 1 the
    ///     spans (2, 3] and (3, 4] have midpoints 0.125 and 0.875, where their chords give 0.25 and 0.75.
    /// </summary>
    [Fact]
    public void QuadraticTranslationSpanIsItsHermiteKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(2, 3, [0, 1, 2, 3, 4], [0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0], 4);
        var spans = SceneGranny2CurveSegments.Enumerate(curve, 0, 4, SceneGranny2Precision.Pc53, false, token)
            .ToArray();
        Assert.Equal(4, spans.Length);
        AssertNumericSpan(spans[2], 0, .5, 0, 1, .125, .25, token);
        AssertNumericSpan(spans[3], .5, 1, 1, 0, .875, .75, token);
    }

    /// <summary>
    ///     The worked example of the design, span (1, 2] of the miniature: the end control has length 0.923880, the
    ///     rescaled keys are unit, and the cubic has the direction of the quadratic blend at every one of 65 points.
    /// </summary>
    [Fact]
    public void RotationSpanHasUnitKeysAndTheBlendsDirection()
    {
        var token = TestContext.Current.CancellationToken;
        var spans = SceneGranny2CurveSegments.Enumerate(ModelGltfGranny2KnotSpanTests.Miniature(), 0, 3,
            SceneGranny2Precision.Pc53, true, token).ToArray();
        Assert.Equal(3, spans.Length);
        Span<double> controls = stackalloc double[12];
        spans[1].CopyQuadraticBezierControls(controls, token);
        Assert.InRange(Length(controls[8..]), .92387, .92389);
        Span<double> start = stackalloc double[4];
        Span<double> outgoing = stackalloc double[4];
        Span<double> incoming = stackalloc double[4];
        Span<double> end = stackalloc double[4];
        Assert.True(ModelGltfGranny2SpanMath.RotationHermite(controls[..4], controls.Slice(4, 4), controls[8..], 1,
            start, outgoing, incoming, end));
        Assert.Equal(1, Length(start), 12);
        Assert.Equal(1, Length(end), 12);
        AssertLanes([0, 0, 0, 1], start);
        AssertLanes([0, 0, 0, .0823922], outgoing);
        AssertLanes([0, 0, .7944969, -.2466992], incoming);
        AssertLanes([0, 0, .3826834, .9238795], end);
        Span<double> cubic = stackalloc double[4];
        Span<double> blend = stackalloc double[4];
        for (var step = 0; step <= 64; step++)
        {
            var u = step / 64d;
            ModelGltfGranny2SpanMath.Hermite(start, outgoing, incoming, end, 1, u, cubic);
            for (var lane = 0; lane < 4; lane++)
            {
                blend[lane] = (1 - u) * (1 - u) * controls[lane] + 2 * u * (1 - u) * controls[4 + lane] +
                              u * u * controls[8 + lane];
            }

            Assert.InRange(AngleDegrees(blend, cubic), 0, 1e-8);
        }
    }

    /// <summary>
    ///     A linear blend from identity to (0, 0, 0.5, -0.866) passes within 0.26 of zero at its midpoint; it has no
    ///     unit rescale and is refused without writing a key.
    /// </summary>
    [Fact]
    public void BlendPassingNearZeroIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, .5f, -.8660254f]);
        var span = Assert.Single(SceneGranny2CurveSegments.Enumerate(curve, 0, 1, SceneGranny2Precision.Pc53, true,
            token));
        Span<double> controls = stackalloc double[12];
        span.CopyQuadraticBezierControls(controls, token);
        Assert.InRange(ModelGltfGranny2SpanMath.MinimumNorm(controls[..4], controls.Slice(4, 4), controls[8..]),
            .2588, .2589);
        Span<double> start = stackalloc double[] { double.NaN, double.NaN, double.NaN, double.NaN };
        Span<double> outgoing = stackalloc double[4];
        Span<double> incoming = stackalloc double[4];
        Span<double> end = stackalloc double[4];
        Assert.False(ModelGltfGranny2SpanMath.RotationHermite(controls[..4], controls.Slice(4, 4), controls[8..], 1,
            start, outgoing, incoming, end));
        Assert.True(double.IsNaN(start[0]));
    }

    /// <summary>
    ///     The constant factor acts before each control: a control q becomes q times m, whose matrix in row-vector
    ///     order is the matrix of m followed by the matrix of q.
    /// </summary>
    [Fact]
    public void MultiplyRightActsBeforeEachControl()
    {
        var z = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        var x = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
        Span<double> controls = stackalloc double[] { z.X, z.Y, z.Z, z.W, 0, 0, 0, 1 };
        ReadOnlySpan<double> constant = stackalloc double[] { x.X, x.Y, x.Z, x.W };
        ModelGltfGranny2SpanMath.MultiplyRight(controls, constant);
        AssertLanes([.5, .5, .5, .5], controls[..4]);
        AssertLanes([x.X, x.Y, x.Z, x.W], controls[4..]);
        var product = z * x;
        AssertLanes([product.X, product.Y, product.Z, product.W], controls[..4]);
        var order = Matrix4x4.CreateFromQuaternion(x) * Matrix4x4.CreateFromQuaternion(z);
        var combined = Matrix4x4.CreateFromQuaternion(product);
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                Assert.InRange(Math.Abs(order[row, column] - combined[row, column]), 0, 1e-6f);
            }
        }
    }

    /// <summary>
    ///     Stored keys evaluate by the glTF rule: a CUBICSPLINE span scales its per-second tangents by its length and
    ///     holds its end values outside its keys, and a LINEAR rotation takes the shorter arc to a negated key.
    /// </summary>
    /// <remarks>
    ///     The cubic span is x(t) = ((t - 2) / 2)^2 on [2, 4]: values 0 and 1, slopes 0 and 1 per second, 0.25 at 3 s.
    ///     Without the length factor of 2 on the tangents it would give 0.375.
    /// </remarks>
    [Fact]
    public void StoredChannelEvaluatesByTheGltfRule()
    {
        var cubic = new ModelGltfGranny2SpanChannel([2, 4], [0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0],
            3, SceneInterpolation.CubicSpline);
        Span<double> value = stackalloc double[3];
        Assert.True(cubic.Sample(3, value));
        Assert.Equal(.25, value[0], 12);
        Assert.True(cubic.Sample(1, value));
        Assert.Equal(0, value[0]);
        Assert.True(cubic.Sample(5, value));
        Assert.Equal(1, value[0]);
        var half = MathF.Sqrt(.5f);
        var linear = new ModelGltfGranny2SpanChannel([0, 1], [0, 0, 0, 1, 0, 0, -half, -half], 4,
            SceneInterpolation.Linear);
        Span<double> rotation = stackalloc double[4];
        Assert.True(linear.Sample(.5, rotation));
        AssertLanes([0, 0, Math.Sin(Math.PI / 8), Math.Cos(Math.PI / 8)], rotation);
        Assert.Throws<ArgumentException>(() =>
            new ModelGltfGranny2SpanChannel([0, 1], new float[7], 4, SceneInterpolation.Linear));
    }

    /// <summary>Converts one numeric span and checks its keys, its Hermite midpoint and its chord midpoint.</summary>
    private static void AssertNumericSpan(SceneGranny2CurveSpan span, double startValue, double endValue,
        double outTangent, double inTangent, double midpoint, double chord, CancellationToken token)
    {
        Span<double> controls = stackalloc double[9];
        span.CopyQuadraticBezierControls(controls, token);
        Span<double> start = stackalloc double[3];
        Span<double> outgoing = stackalloc double[3];
        Span<double> incoming = stackalloc double[3];
        Span<double> end = stackalloc double[3];
        var seconds = (double)span.EndSeconds - span.StartSeconds;
        Assert.Equal(1, seconds);
        ModelGltfGranny2SpanMath.NumericHermite(controls[..3], controls.Slice(3, 3), controls[6..], seconds, start,
            outgoing, incoming, end);
        Assert.Equal(startValue, start[0]);
        Assert.Equal(outTangent, outgoing[0]);
        Assert.Equal(inTangent, incoming[0]);
        Assert.Equal(endValue, end[0]);
        Span<double> middle = stackalloc double[3];
        ModelGltfGranny2SpanMath.Hermite(start, outgoing, incoming, end, seconds, .5, middle);
        Assert.Equal(midpoint, middle[0], 12);
        Assert.Equal(chord, (start[0] + end[0]) / 2);
    }

    /// <summary>Checks four lanes to 1e-6.</summary>
    private static void AssertLanes(double[] expected, ReadOnlySpan<double> actual)
    {
        for (var lane = 0; lane < expected.Length; lane++)
        {
            Assert.InRange(actual[lane], expected[lane] - 1e-6, expected[lane] + 1e-6);
        }
    }

    /// <summary>The Euclidean length of components.</summary>
    private static double Length(ReadOnlySpan<double> value)
    {
        double squared = 0;
        foreach (var component in value)
        {
            squared += component * component;
        }

        return Math.Sqrt(squared);
    }

    /// <summary>The rotation angle between two quaternions of any length and sign, in degrees.</summary>
    private static double AngleDegrees(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        var a = Length(first);
        var b = Length(second);
        double minus = 0, plus = 0;
        for (var lane = 0; lane < 4; lane++)
        {
            minus += (first[lane] / a - second[lane] / b) * (first[lane] / a - second[lane] / b);
            plus += (first[lane] / a + second[lane] / b) * (first[lane] / a + second[lane] / b);
        }

        return 4 * Math.Asin(Math.Min(1, Math.Sqrt(Math.Min(minus, plus)) / 2)) * (180 / Math.PI);
    }
}
