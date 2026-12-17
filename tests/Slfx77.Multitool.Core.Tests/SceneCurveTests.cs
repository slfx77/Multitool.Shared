// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks target-free numeric curve ownership, source semantics and atomic sampling.</summary>
public sealed class SceneCurveTests
{
    /// <summary>Width four is a numeric vector, accepting zero endpoints and preserving component magnitudes.</summary>
    [Fact]
    public void FourComponentsAreNumericRatherThanQuaternion()
    {
        var curve = new SceneCurve(4, [-1, 1], [0, 0, 0, 0, 2, 4, 6, 8]);
        float[] sample = [-7, -7, -7, -7, 99];

        curve.Sample(0, sample, TestContext.Current.CancellationToken);

        Assert.Equal(1, sample[0]);
        Assert.Equal(2, sample[1]);
        Assert.Equal(3, sample[2]);
        Assert.Equal(4, sample[3]);
        Assert.Equal(99, sample[4]);
    }

    /// <summary>STEP takes the new value at an exact key and holds the nearest endpoint outside its source interval.</summary>
    [Fact]
    public void StepUsesExactBoundariesAndEndpointHolds()
    {
        var curve = new SceneCurve(1, [-1, 1], [2, 7], SceneInterpolation.Step);
        Span<float> sample = stackalloc float[1];
        foreach (var instant in new[] { -20f, -1f, MathF.BitDecrement(1) })
        {
            curve.Sample(instant, sample, TestContext.Current.CancellationToken);
            Assert.Equal(2, sample[0]);
        }

        foreach (var instant in new[] { 1f, 20f })
        {
            curve.Sample(instant, sample, TestContext.Current.CancellationToken);
            Assert.Equal(7, sample[0]);
        }
    }

    /// <summary>Per-second cubic derivatives and normalized Hermite tangents retain their different source units.</summary>
    /// <param name="interpolation">The tangent-unit policy.</param>
    /// <param name="expected">The independently calculated midpoint value.</param>
    [Theory]
    [InlineData(SceneInterpolation.CubicSpline, 2f)]
    [InlineData(SceneInterpolation.Hermite, 0.5f)]
    public void TangentPoliciesRetainTheirUnits(SceneInterpolation interpolation, float expected)
    {
        var curve = new SceneCurve(1, [0, 4], [0, 0, 2, -2, 0, 0], interpolation);
        Span<float> sample = stackalloc float[1];
        curve.Sample(2, sample, TestContext.Current.CancellationToken);
        Assert.Equal(expected, sample[0]);
        curve.Sample(-1, sample, TestContext.Current.CancellationToken);
        Assert.Equal(0, sample[0]);
        curve.Sample(5, sample, TestContext.Current.CancellationToken);
        Assert.Equal(0, sample[0]);
    }

    /// <summary>TBC uses supplied normalized endpoint tangents and never substitutes the keyed static fallback.</summary>
    [Fact]
    public void TbcDelegatesOriginalBoundaryTangents()
    {
        var curve = new SceneCurve(1, [-1, 3], [0, 4], SceneInterpolation.Tbc, staticValue: [99],
            tbcParameters: [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(0, 0, 0)],
            tbcEndpoints: new SceneTbcEndpointTangents([8], [-4]));
        Span<float> sample = stackalloc float[1];

        curve.Sample(1, sample, TestContext.Current.CancellationToken);

        // At u=1/2: h00=h01=1/2 and h10=-h11=1/8.
        Assert.Equal(3.5f, sample[0]);
        curve.Sample(-10, sample, TestContext.Current.CancellationToken);
        Assert.Equal(0, sample[0]);
    }

    /// <summary>Float B-spline controls remain source controls and use the established bounded numeric sampler.</summary>
    [Fact]
    public void SplineControlsAreNotExpandedOrNormalized()
    {
        var spline = new SceneBSplineCurve(1, 2, -2, 2, [1f, 2, 5, 10]);
        var curve = new SceneCurve(2, [], [], SceneInterpolation.BSpline, spline: spline);
        Span<float> sample = stackalloc float[2];

        curve.Sample(0, sample, TestContext.Current.CancellationToken);

        Assert.Equal(3, sample[0]);
        Assert.Equal(6, sample[1]);
        Assert.Same(spline, curve.Spline);
        Assert.Empty(curve.Times);
        Assert.Empty(curve.Values);
    }

    /// <summary>Compact spline encoding, signed controls and negative multipliers survive the target-free wrapper.</summary>
    [Fact]
    public void QuantizedSplineRetainsItsEncodedPayload()
    {
        var spline = new SceneBSplineCurve(1, 1, -2, 2, new[] { short.MinValue, short.MaxValue }, 5, -2);
        var curve = new SceneCurve(1, [], [], SceneInterpolation.BSpline, spline: spline);
        Span<float> actual = stackalloc float[1];
        Span<float> expected = stackalloc float[1];
        foreach (var seconds in new[] { -10f, -2, -1, 0, 1, 2, 10 })
        {
            spline.Sample(seconds, expected, TestContext.Current.CancellationToken);
            curve.Sample(seconds, actual, TestContext.Current.CancellationToken);
            Assert.Equal(expected[0], actual[0]);
        }

        Assert.True(curve.Spline!.IsQuantized);
        Assert.Equal(short.MinValue, curve.Spline.QuantizedControlPoints[0]);
        Assert.Empty(curve.Values);
    }

    /// <summary>Caller mutations do not change owned keys or the original keyed fallback.</summary>
    [Fact]
    public void InputArraysAreOwnedAndKeyedFallbackIsPreserved()
    {
        float[] times = [-1, 1];
        float[] values = [2, 6];
        float[] fallback = [99];
        var curve = new SceneCurve(1, times, values, staticValue: fallback);
        times[0] = 100;
        values[0] = float.NaN;
        fallback[0] = -99;
        Span<float> sample = stackalloc float[1];

        curve.Sample(0, sample, TestContext.Current.CancellationToken);

        Assert.Equal(4, sample[0]);
        Assert.Equal(-1, curve.Times[0]);
        Assert.Equal(2, curve.Values[0]);
        Assert.Equal(99, curve.StaticValue![0]);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)curve.Values)[0] = 0);
    }

    /// <summary>A constant numeric vector preserves signed zero without fabricated keys or quaternion normalization.</summary>
    [Fact]
    public void ConstantPreservesExactNumericVector()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneCurve(4, [], [], state: SceneAnimationChannelState.Constant,
            staticValue: [0, negativeZero, 0, 0]);
        Span<float> sample = stackalloc float[4];
        curve.Sample(-100, sample, TestContext.Current.CancellationToken);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(sample[1]));
        Assert.Equal(0, sample[0]);
        Assert.Empty(curve.Times);
        Assert.Empty(curve.Values);
    }

    /// <summary>Signed ordinary and spline times are structurally valid but require a clock in a document track.</summary>
    /// <param name="spline">Whether the signed source interval uses spline controls.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignedSourceRequiresExplicitDocumentClock(bool spline)
    {
        var curve = spline
            ? new SceneCurve(1, [], [], SceneInterpolation.BSpline, spline: new SceneBSplineCurve(1, 1, -1, 1, [2f, 4]))
            : new SceneCurve(1, [-1, 1], [2, 4]);

        SceneCurveValidation.Validate(curve, true, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneCurveValidation.Validate(curve, false, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed widths, states, key layouts and source-payload combinations are rejected before sampling.</summary>
    [Fact]
    public void InvalidNumericPayloadsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneCurve(0, [0], [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneCurve(5, [0], [1]));
        Assert.Throws<InvalidDataException>(() =>
            new SceneCurve(1, [], [], state: SceneAnimationChannelState.NotDriven));
        Assert.Throws<InvalidDataException>(() =>
            new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant));
        Assert.Throws<InvalidDataException>(() =>
            new SceneCurve(1, [0], [1], state: SceneAnimationChannelState.Constant, staticValue: [1]));
        Assert.Throws<InvalidDataException>(() =>
            new SceneCurve(4, [0], [0, 0, 0, 1], SceneInterpolation.GamebryoCounterWarpedNlerp));
        Assert.Throws<InvalidDataException>(() => new SceneCurve(1, [0, 0], [1, 2]));
        Assert.Throws<InvalidDataException>(() => new SceneCurve(2, [0], [1]));
        Assert.Throws<InvalidDataException>(() => new SceneCurve(1, [0], [float.NaN]));
        Assert.Throws<InvalidDataException>(() => new SceneCurve(1, [0], [0, 1, 0], SceneInterpolation.CubicSpline));
        Assert.Throws<InvalidDataException>(() => new SceneCurve(1, [], [], SceneInterpolation.BSpline,
            spline: new SceneBSplineCurve(1, 2, 0, 1, [1f, 2, 3, 4])));
        Assert.Throws<InvalidDataException>(() => new SceneCurve(1, [0, 1], [1, 2], SceneInterpolation.Tbc,
            tbcParameters: [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(0, 0, 0)]));
        Assert.Throws<InvalidDataException>(() =>
            new SceneCurve(1, [0], [1], tbcParameters: [new SceneTbcParameters(0, 0, 0)]));
    }

    /// <summary>Cancellation and invalid sample arguments cannot partially change caller storage.</summary>
    [Fact]
    public void CancellationAndArgumentFailuresLeaveDestinationUntouched()
    {
        var curve = new SceneCurve(2, [0, 1], [1, 2, 3, 4]);
        float[] destination = [91, 92, 93];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => curve.Sample(float.NaN, destination, cancellation.Token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            curve.Sample(float.NaN, destination, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            curve.Sample(0, destination.AsSpan(0, 1), TestContext.Current.CancellationToken));
        Assert.Equal(91, destination[0]);
        Assert.Equal(92, destination[1]);
        Assert.Equal(93, destination[2]);
    }

    /// <summary>A later component overflow leaves every destination slot unchanged.</summary>
    [Fact]
    public void NumericOverflowDoesNotPublishAnEarlierComponent()
    {
        var curve = new SceneCurve(2, [0, 4],
            [0, 0, 1, float.MaxValue, 0, float.MaxValue, 0, -float.MaxValue, 1, float.MaxValue, 0, 0],
            SceneInterpolation.CubicSpline);
        float[] destination = [91, 92];

        Assert.Throws<ArithmeticException>(() => curve.Sample(2, destination, TestContext.Current.CancellationToken));

        Assert.Equal(91, destination[0]);
        Assert.Equal(92, destination[1]);
    }
}
