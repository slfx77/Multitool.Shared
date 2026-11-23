// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact owned spline payloads, analytic basis behavior and component-only bounded evaluation.</summary>
public sealed class SceneBSplineCurveTests
{
    private static readonly float[] InteriorControls = [0, 0, 8, 0, 0];
    private static readonly float[] CompactVectorMidpoint = [3, 4];
    private static readonly float[] UnnormalizedQuaternion = [1, 0, 0, 1];
    private static readonly float[] UntouchedDestination = [7, 8, 9, 10];

    /// <summary>Four cubic controls reproduce the independent Bernstein polynomial rather than linearized control keys.</summary>
    [Fact]
    public void CubicComponentsFollowAnalyticBezierSegment()
    {
        var curve = new SceneBSplineCurve(3, 3, 2, 6,
            [0, 0, 1, 0, 0, 2, 0, 4, 3, 8, 4, 4]);
        var output = new float[4];
        output[3] = 99;
        for (var step = 0; step <= 4; step++)
        {
            var t = step / 4f;
            curve.Sample(2 + step, output, TestContext.Current.CancellationToken);
            Assert.Equal(8 * t * t * t, output[0], 5);
            Assert.Equal(12 * t * t - 8 * t * t * t, output[1], 5);
            Assert.Equal(1 + 3 * t, output[2], 5);
            Assert.Equal(99, output[3]);
        }

        curve.Sample(4, output, TestContext.Current.CancellationToken);
        Assert.Equal(1, output[0]);
        Assert.Equal(4, curve.ControlPointCount);
    }

    /// <summary>
    ///     Five cubic controls use the interior uniform knot; endpoint controls remain exact and replay does not
    ///     accumulate samples.
    /// </summary>
    [Fact]
    public void InteriorUniformKnotAndEndpointsPreserveSourceControls()
    {
        var curve = new SceneBSplineCurve(3, 1, -1, 1, [0, 0, 8, 0, 0]);
        var output = new float[1];
        curve.Sample(0, output, TestContext.Current.CancellationToken);
        Assert.Equal(4, output[0]);
        curve.Sample(-.5f, output, TestContext.Current.CancellationToken);
        var first = output[0];
        curve.Sample(.75f, output, TestContext.Current.CancellationToken);
        curve.Sample(-.5f, output, TestContext.Current.CancellationToken);
        Assert.Equal(first, output[0]);
        foreach (var time in new[] { -100f, -1, 1, 100 })
        {
            curve.Sample(time, output, TestContext.Current.CancellationToken);
            Assert.Equal(0, output[0]);
        }

        Assert.Equal(InteriorControls, curve.ControlPoints);
    }

    /// <summary>Lower degrees use the same clamped open-uniform basis and retain both exact source endpoints.</summary>
    /// <param name="degree">The portable lower polynomial degree.</param>
    /// <param name="quarter">The independently calculated quarter-interval value.</param>
    /// <param name="middle">The independently calculated midpoint value.</param>
    /// <param name="threeQuarters">The independently calculated three-quarter value.</param>
    [Theory]
    [InlineData(0, 0f, 0f, 8f)]
    [InlineData(1, 0f, 0f, 4f)]
    [InlineData(2, .5f, 2f, 4.5f)]
    public void LowerDegreesUseClampedSourceIntervals(int degree, float quarter, float middle, float threeQuarters)
    {
        var curve = new SceneBSplineCurve(degree, 1, -2, 2, [0, 0, 8]);
        var output = new float[1];
        foreach (var (time, expected) in new[]
                 {
                     (-3f, 0f), (-2f, 0f), (-1f, quarter), (0f, middle),
                     (1f, threeQuarters), (2f, 8f), (3f, 8f)
                 })
        {
            curve.Sample(time, output, TestContext.Current.CancellationToken);
            Assert.Equal(expected, output[0], 5);
        }
    }

    /// <summary>
    ///     Degree zero changes control at the uniform knot instead of treating every degree-zero curve as globally
    ///     constant.
    /// </summary>
    [Fact]
    public void DegreeZeroSelectsTheControlAtTheCurrentUniformInterval()
    {
        var curve = new SceneBSplineCurve(0, 1, 0, 3, [2, 6, 10]);
        var output = new float[1];
        curve.Sample(MathF.BitDecrement(1), output, TestContext.Current.CancellationToken);
        Assert.Equal(2, output[0]);
        curve.Sample(1, output, TestContext.Current.CancellationToken);
        Assert.Equal(6, output[0]);
        curve.Sample(2, output, TestContext.Current.CancellationToken);
        Assert.Equal(10, output[0]);
    }

    /// <summary>
    ///     Compact controls preserve signed-short bits and use the donor's unsaturated Float32 division, multiplier and
    ///     bias rule.
    /// </summary>
    [Fact]
    public void CompactDecodePreservesNegativeEndpointAndSourceEncoding()
    {
        short[] controls = [short.MinValue, -32767, 0, short.MaxValue];
        var curve = new SceneBSplineCurve(3, 1, -1, 1, controls, 10, 2);
        controls[0] = 0;
        Assert.True(curve.IsQuantized);
        Assert.Empty(curve.ControlPoints);
        Assert.Equal(short.MinValue, curve.QuantizedControlPoints[0]);
        Assert.Equal(10, curve.Bias);
        Assert.Equal(2, curve.Multiplier);
        var output = new float[1];
        var first = 10 + short.MinValue / 32767f * 2;
        curve.Sample(-1, output, TestContext.Current.CancellationToken);
        Assert.Equal(BitConverter.SingleToInt32Bits(first), BitConverter.SingleToInt32Bits(output[0]));
        Assert.True(output[0] < 8);
        curve.Sample(0, output, TestContext.Current.CancellationToken);
        Assert.Equal((float)(first * .125d + 8 * .375d + 10 * .375d + 12 * .125d), output[0]);
        curve.Sample(1, output, TestContext.Current.CancellationToken);
        Assert.Equal(12, output[0]);
        Assert.Throws<NotSupportedException>(() => ((IList<short>)curve.QuantizedControlPoints)[0] = 7);
    }

    /// <summary>
    ///     One quantization pair applies independently to every vector component and preserves signed or zero
    ///     multipliers.
    /// </summary>
    [Fact]
    public void CompactVectorUsesOneExactChannelQuantizationPair()
    {
        var curve = new SceneBSplineCurve(1, 2, 0, 1,
            [-32767, 0, 32767, -32767], 3, -2);
        var output = new float[2];
        curve.Sample(.5f, output, TestContext.Current.CancellationToken);
        Assert.Equal(CompactVectorMidpoint, output);
        var zero = new SceneBSplineCurve(0, 1, 0, 1, [short.MinValue], 5, -0.0f);
        zero.Sample(.3f, output, TestContext.Current.CancellationToken);
        Assert.Equal(5, output[0]);
        Assert.Equal(4, output[1]);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0.0f), BitConverter.SingleToInt32Bits(zero.Multiplier!.Value));
    }

    /// <summary>
    ///     Generic quaternion components remain unnormalized and preserve authored opposing signs for their consumer to
    ///     interpret.
    /// </summary>
    [Fact]
    public void ComponentSamplingDoesNotNormalizeOrReorientQuaternions()
    {
        float[] controls = [1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1];
        var curve = new SceneBSplineCurve(3, 4, 0, 1, controls);
        controls[0] = 99;
        var output = new float[4];
        curve.Sample(.375f, output, TestContext.Current.CancellationToken);
        Assert.Equal(UnnormalizedQuaternion, output);
        Assert.Equal(1, curve.ControlPoints[0]);
        Assert.False(curve.IsQuantized);
        Assert.Null(curve.Bias);
        Assert.Null(curve.Multiplier);
        Assert.Empty(curve.QuantizedControlPoints);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)curve.ControlPoints)[0] = 7);
        var opposing = new SceneBSplineCurve(3, 4, 0, 1,
            [1, 0, 0, 1, 1, 0, 0, 1, -1, 0, 0, -1, -1, 0, 0, -1]);
        opposing.Sample(.5f, output, TestContext.Current.CancellationToken);
        Assert.Equal(new float[4], output);
    }

    /// <summary>
    ///     Extremely wide and tiny finite source intervals use double parameterization without overflow or division
    ///     underflow.
    /// </summary>
    [Fact]
    public void FiniteIntervalExtremesRemainUsable()
    {
        var output = new float[1];
        var wide = new SceneBSplineCurve(1, 1, float.MinValue, float.MaxValue, [-1, 1]);
        wide.Sample(0, output, TestContext.Current.CancellationToken);
        Assert.Equal(0, output[0]);
        var tiny = new SceneBSplineCurve(1, 1, 0, float.Epsilon, [-2, 3]);
        tiny.Sample(0, output, TestContext.Current.CancellationToken);
        Assert.Equal(-2, output[0]);
        tiny.Sample(float.Epsilon, output, TestContext.Current.CancellationToken);
        Assert.Equal(3, output[0]);
    }

    /// <summary>Canceled or invalid samples do not publish a partial component vector or disturb trailing caller storage.</summary>
    [Fact]
    public void CancellationAndInvalidSampleLeaveDestinationUnchanged()
    {
        var curve = new SceneBSplineCurve(1, 3, 0, 1, [0, 1, 2, 3, 4, 5]);
        float[] output = [7, 8, 9, 10];
        Assert.Throws<OperationCanceledException>(() => curve.Sample(.5f, output, new CancellationToken(true)));
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                curve.Sample(invalid, output, TestContext.Current.CancellationToken));
        }

        Assert.Throws<ArgumentException>(() =>
            curve.Sample(.5f, output.AsSpan(0, 2), TestContext.Current.CancellationToken));
        Assert.Equal(UntouchedDestination, output);
    }

    /// <summary>Unsupported shapes, incomplete controls, invalid intervals and nonfinite decoded values fail before sampling.</summary>
    [Fact]
    public void InvalidSourcePayloadsAreRejectedWithoutCoercion()
    {
        Assert.Throws<ArgumentNullException>(() => new SceneBSplineCurve(0, 1, 0, 1, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(4, 1, 0, 1, new float[5]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(-1, 1, 0, 1, new float[4]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 0, 0, 1, new float[4]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 5, 0, 1, new float[5]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(3, 1, 0, 1, new float[3]));
        Assert.Throws<ArgumentException>(() => new SceneBSplineCurve(0, 3, 0, 1, new float[4]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 1, 1, 1, new float[1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 1, 1, 0, new float[1]));
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 1, invalid, 1, new float[1]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 1, 0, invalid, new float[1]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 1, 0, 1, new[] { invalid }));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneBSplineCurve(0, 1, 0, 1, new short[1], invalid, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneBSplineCurve(0, 1, 0, 1, new short[1], 1, invalid));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 1, 0, 1,
            [short.MaxValue], float.MaxValue, float.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBSplineCurve(0, 1, 0, 1,
            new float[SceneBSplineCurve.MaximumControlPointCount + 1]));
    }
}
