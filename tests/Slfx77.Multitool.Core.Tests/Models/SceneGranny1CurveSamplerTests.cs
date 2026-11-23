// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the explicit PC Granny 1 padded selector and arithmetic independently of the legacy curve policy.</summary>
public sealed class SceneGranny1CurveSamplerTests
{
    /// <summary>Independent scalar quadratic values expose prefix padding and terminal extrapolation without a duration wrap.</summary>
    /// <param name="seconds">Source seconds before, within or after the actual knots.</param>
    /// <param name="expected">The independently evaluated padded polynomial value.</param>
    [Theory]
    [InlineData(-5, 2)]
    [InlineData(0, 2)]
    [InlineData(0.5, 2.25f)]
    [InlineData(1, 3)]
    [InlineData(1.5, 4.75f)]
    [InlineData(2, 8)]
    [InlineData(3, 19)]
    public void QuadraticPaddingAndExtrapolationPreserveTheNativePolicy(double seconds, float expected)
    {
        var curve = new SceneGrannyCurve(2, 1, [0, 1, 2], [2, 4, 8], 3);
        Assert.Equal(expected, Scalar(curve, seconds));
        var alternateLegacyDuration = new SceneGrannyCurve(2, 1, [0, 1, 2], [2, 4, 8], 999);
        Assert.Equal(expected, Scalar(alternateLegacyDuration, seconds));
    }

    /// <summary>The incoming double selects past an exact Float32 boundary even when the evaluator stores that boundary.</summary>
    [Fact]
    public void SelectionUsesDoubleTimeBeforeEvaluationTimeStorage()
    {
        var zero = new SceneGrannyCurve(0, 1, [0, 1, 2], [10, 20, 30]);
        var after = Math.BitIncrement(1d);
        Assert.Equal(1f, (float)after);
        Assert.Equal(20f, Scalar(zero, 1));
        Assert.Equal(30f, Scalar(zero, after));

        var linear = new SceneGrannyCurve(1, 1, [0, 1, 1, 2], [0, 10, 20, 30]);
        Assert.Equal(10f, Scalar(linear, 1));
        Assert.Equal(20f, Scalar(linear, after));
        Assert.Equal(30f, Scalar(linear, 2));
    }

    /// <summary>Inclusive zero-degree selection copies every signed raw quaternion component, independent of legacy policy.</summary>
    [Fact]
    public void DegreeZeroRetainsRawSignsMagnitudesAndTrailingDestination()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneGrannyCurve(0, 4, [0, 1], [negativeZero, 2, -3, 4, 5, -6, 7, -8]);
        float[] result = [99, 99, 99, 99, 101];
        SceneGranny1CurveSampler.Sample(curve, 0, result, TestContext.Current.CancellationToken);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(result[0]));
        Assert.Equal(new[] { 2f, -3, 4, 101 }, result[1..]);
        Assert.Equal(SceneGrannyKnotSelection.FirstAfter, curve.KnotSelection);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(curve.ControlPoints[0]));
        curve.Sample(0, result, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 5f, -6, 7, -8, 101 }, result);
    }

    /// <summary>Linear interpolation retains the binary64 parameter instead of storing it as Float32.</summary>
    [Fact]
    public void LinearAmountDoesNotAcquireAnUnspecifiedFloatStore()
    {
        var curve = new SceneGrannyCurve(1, 1, [0, 7], [12.008480072021484f, 27.93324851989746f]);
        var actual = Scalar(curve, 3.7242655754089355);
        Assert.Equal(0x41a3d937, BitConverter.SingleToInt32Bits(actual));
        // Storing u first produces 0x41a3d936; neither payload controls nor the final output tolerance can hide that loss.
        Assert.NotEqual(0x41a3d936, BitConverter.SingleToInt32Bits(actual));
    }

    /// <summary>Quadratic dt/u/mix stores preserve the independently calculated native scalar result.</summary>
    [Fact]
    public void QuadraticCoefficientStoresRemainObservable()
    {
        var curve = new SceneGrannyCurve(2, 1, [0, 3, 7],
            [92.4911880493164f, -83.5334701538086f, 8.81165885925293f], 7);
        var actual = Scalar(curve, 6.205323219299316);
        Assert.Equal(unchecked((int)0xc1a2203b), BitConverter.SingleToInt32Bits(actual));
        // An all-binary64 coefficient path produces 0xc1a2203c for this synthetic source.
        Assert.NotEqual(unchecked((int)0xc1a2203c), BitConverter.SingleToInt32Bits(actual));
    }

    /// <summary>A singleton still executes weighted arithmetic; rewriting the blend or taking a constant shortcut changes it.</summary>
    [Fact]
    public void SingletonLinearSourceDoesNotSkipNativeArithmetic()
    {
        var curve = new SceneGrannyCurve(1, 1, [0], [3]);
        Assert.Equal(0f, Scalar(curve, -1e20));
        var legacy = new float[1];
        curve.Sample(-1e20f, legacy, TestContext.Current.CancellationToken);
        Assert.Equal(3f, legacy[0]);
    }

    /// <summary>Repeated terminal knots and collapsed prefix padding fail instead of substituting held controls.</summary>
    /// <param name="degree">The source degree whose required divisors must remain valid.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ZeroRequiredDivisorsFailWithoutPublishing(int degree)
    {
        var terminal = new SceneGrannyCurve(degree, 1, [0, 1, 1], [1, 2, 3], degree == 2 ? 1 : 0);
        var collapsedPrefix = new SceneGrannyCurve(degree, 1, [33554432], [7]);
        float[] result = [73, 91];
        Assert.Throws<ArithmeticException>(() =>
            SceneGranny1CurveSampler.Sample(terminal, 2, result, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 73f, 91 }, result);
        Assert.Throws<ArithmeticException>(() =>
            SceneGranny1CurveSampler.Sample(collapsedPrefix, 33554432, result, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 73f, 91 }, result);
    }

    /// <summary>A later lane's overflow does not leak earlier finite lanes from private sampling scratch.</summary>
    [Fact]
    public void NonfiniteOutputAndEvaluationTimeFailAtomically()
    {
        var curve = new SceneGrannyCurve(1, 2, [0, 1], [1, float.MaxValue, 2, -float.MaxValue]);
        float[] result = [73, 91, 107];
        Assert.Throws<ArithmeticException>(() =>
            SceneGranny1CurveSampler.Sample(curve, 2, result, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 73f, 91, 107 }, result);
        Assert.Throws<ArithmeticException>(() =>
            SceneGranny1CurveSampler.Sample(curve, double.MaxValue, result, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 73f, 91, 107 }, result);
    }

    /// <summary>Cancellation and invalid arguments leave the complete output and raw source controls unchanged.</summary>
    [Fact]
    public void CancellationAndInvalidArgumentsPreserveOwnership()
    {
        var curve = new SceneGrannyCurve(0, 2, [0], [-2, 3]);
        float[] result = [73, 91, 107];
        Assert.Throws<OperationCanceledException>(() => SceneGranny1CurveSampler.Sample(curve, 0, result,
            new CancellationToken(true)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1CurveSampler.Sample(curve, double.NaN, result, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny1CurveSampler.Sample(null!, 0, result, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny1CurveSampler.Sample(curve, 0, result.AsSpan(0, 1), TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 73f, 91, 107 }, result);
        Assert.Equal(new[] { -2f, 3 }, curve.ControlPoints);
    }

    /// <summary>Samples a scalar fixture through the public policy entry point.</summary>
    /// <param name="curve">The synthetic width-one source.</param>
    /// <param name="seconds">The exact binary64 selector time.</param>
    /// <returns>The single published source scalar.</returns>
    private static float Scalar(SceneGrannyCurve curve, double seconds)
    {
        Span<float> value = stackalloc float[1];
        SceneGranny1CurveSampler.Sample(curve, seconds, value, TestContext.Current.CancellationToken);
        return value[0];
    }
}
