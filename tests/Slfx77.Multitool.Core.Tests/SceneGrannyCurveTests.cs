// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained Granny scalar controls, independent polynomial values, and matrix-policy correspondence.</summary>
public sealed class SceneGrannyCurveTests
{
    /// <summary>Exact keys select the strictly later control for degree zero, including duplicate-knot runs.</summary>
    /// <param name="seconds">Absolute source time.</param>
    /// <param name="expected">The independently selected source control.</param>
    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 20)]
    [InlineData(2, 20)]
    [InlineData(3, 50)]
    [InlineData(5, 50)]
    [InlineData(7, 50)]
    public void DegreeZeroSelectsNextControl(float seconds, float expected)
    {
        var curve = new SceneGrannyCurve(0, 1, [1, 3, 3, 5], [10, 20, 30, 50]);
        Assert.Equal(expected, SampleScalar(curve, seconds));
    }

    /// <summary>Inclusive degree zero keeps the first exact duplicate, including the largest finite knot.</summary>
    /// <param name="seconds">Finite sample time at or between the authored knots.</param>
    /// <param name="expected">The first control whose knot is equal to or greater than the sample.</param>
    [Theory]
    [InlineData(float.MinValue, 5)]
    [InlineData(-3, 10)]
    [InlineData(-2, 10)]
    [InlineData(-1, 30)]
    [InlineData(-float.Epsilon, 30)]
    [InlineData(0f, 30)]
    [InlineData(float.Epsilon, 50)]
    [InlineData(1, 50)]
    [InlineData(2, 60)]
    [InlineData(float.MaxValue, 60)]
    public void InclusiveDegreeZeroSelectsFirstEqualKnot(float seconds, float expected)
    {
        var curve = new SceneGrannyCurve(0, 1,
            [float.MinValue, -2, -2, -0f, 0f, 1, float.MaxValue, float.MaxValue],
            [5, 10, 20, 30, 40, 50, 60, 70], knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        Assert.Equal(expected, SampleScalar(curve, seconds));
        Assert.Equal(SceneGrannyKnotSelection.FirstAtOrAfter, curve.KnotSelection);
    }

    /// <summary>Both zero encodings select the first equal source knot while source bits remain unchanged.</summary>
    [Fact]
    public void InclusiveSignedZerosRetainSourceBitsAndTheSameOwner()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneGrannyCurve(0, 1, [negativeZero, 0, 1], [3, 5, 7],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(curve.Times[0]));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(curve.Times[1]));
        Assert.Equal(3, SampleScalar(curve, negativeZero));
        Assert.Equal(3, SampleScalar(curve, 0));
    }

    /// <summary>Inclusive exact ownership differs from the unchanged default; outside the knot domain both clamp the index.</summary>
    [Fact]
    public void InclusiveDuplicateRunsKeepFirstExactAndFinalClampedControls()
    {
        var inclusive = new SceneGrannyCurve(0, 1, [-2, -2, -2], [10, 20, 30],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var legacy = new SceneGrannyCurve(0, 1, [-2, -2, -2], [10, 20, 30]);
        Assert.Equal(10, SampleScalar(inclusive, MathF.BitDecrement(-2)));
        Assert.Equal(10, SampleScalar(inclusive, -2));
        Assert.Equal(30, SampleScalar(inclusive, MathF.BitIncrement(-2)));
        Assert.Equal(30, SampleScalar(inclusive, float.MaxValue));
        Assert.Equal(10, SampleScalar(legacy, MathF.BitDecrement(-2)));
        Assert.Equal(30, SampleScalar(legacy, -2));
        Assert.Equal(SceneGrannyKnotSelection.FirstAfter, legacy.KnotSelection);
        var maximum = new SceneGrannyCurve(0, 1, [float.MaxValue, float.MaxValue], [10, 20]);
        Assert.Equal(20, SampleScalar(maximum, float.MaxValue));
    }

    /// <summary>Inclusive selection owns its original signed-zero knots and controls and preserves atomic cancellation.</summary>
    [Fact]
    public void InclusivePolicyRetainsSourceBitsAndAtomicPublication()
    {
        float[] times = [-0f, 0f, 2];
        float[] controls = [-0f, 2, 3, 4, 5, 6];
        var curve = new SceneGrannyCurve(0, 2, times, controls,
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        times[0] = 99;
        controls[1] = 99;
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(curve.Times[0]));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(curve.Times[1]));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(curve.ControlPoints[0]));
        Assert.Equal(2, curve.ControlPoints[1]);
        float[] output = [-1, -2, -3];
        Assert.Throws<OperationCanceledException>(() => curve.Sample(0, output, new CancellationToken(true)));
        Assert.Equal(new[] { -1f, -2, -3 }, output);
        curve.Sample(0, output, TestContext.Current.CancellationToken);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(output[0]));
        Assert.Equal(2, output[1]);
        Assert.Equal(-3, output[2]);
    }

    /// <summary>Unknown policies and unqualified inclusive interpolation degrees fail at source admission.</summary>
    [Fact]
    public void InvalidKnotSelectionIsRejectedBeforeSampling()
    {
        foreach (var invalid in new[] { (SceneGrannyKnotSelection)(-1), (SceneGrannyKnotSelection)2 })
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneGrannyCurve(0, 1, [0], [1], knotSelection: invalid));
            Assert.Equal("knotSelection", error.ParamName);
        }

        foreach (var degree in new[] { 1, 2 })
        {
            var error = Assert.Throws<ArgumentException>(() => new SceneGrannyCurve(degree, 1, [0], [1],
                degree == 2 ? 4 : 0, SceneGrannyKnotSelection.FirstAtOrAfter));
            Assert.Equal("knotSelection", error.ParamName);
        }
    }

    /// <summary>Linear interpolation holds only at the start and preserves authored end extrapolation.</summary>
    /// <param name="seconds">Absolute source time.</param>
    /// <param name="expected">The independently evaluated linear control value.</param>
    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 10)]
    [InlineData(2, 15)]
    [InlineData(3, 30)]
    [InlineData(4, 40)]
    [InlineData(5, 50)]
    [InlineData(7, 70)]
    public void DegreeOnePreservesExtrapolationAndRepeatedKnots(float seconds, float expected)
    {
        var curve = new SceneGrannyCurve(1, 1, [1, 3, 3, 5], [10, 20, 30, 50]);
        Assert.Equal(expected, SampleScalar(curve, seconds));
    }

    /// <summary>Quadratic controls reproduce x = 4t² through and beyond the final knot, independently of knot origin.</summary>
    /// <param name="seconds">Source time relative to the first knot.</param>
    /// <param name="expected">The analytic quadratic result, holding zero before the start.</param>
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(.5f, 1)]
    [InlineData(1, 4)]
    [InlineData(1.5f, 9)]
    [InlineData(2, 16)]
    [InlineData(3, 36)]
    public void QuadraticPolynomialRetainsNonzeroSourceStart(float seconds, float expected)
    {
        var origin = new SceneGrannyCurve(2, 1, [0, 1, 2], [0, 8, 32], 4);
        var shifted = new SceneGrannyCurve(2, 1, [2, 3, 4], [0, 8, 32], 4);
        Assert.Equal(expected, SampleScalar(origin, seconds));
        Assert.Equal(expected, SampleScalar(shifted, seconds + 2));
    }

    /// <summary>The virtual terminal knot uses the explicit source duration rather than the last knot or endpoint hold.</summary>
    [Fact]
    public void QuadraticDurationControlsTheTerminalPolynomial()
    {
        var shortDuration = new SceneGrannyCurve(2, 1, [2, 3, 4], [0, 8, 32], 2);
        var longDuration = new SceneGrannyCurve(2, 1, [2, 3, 4], [0, 8, 32], 4);
        Assert.Equal(32, SampleScalar(shortDuration, 4));
        Assert.Equal(16, SampleScalar(longDuration, 4));
        Assert.Equal(36, SampleScalar(longDuration, 5));
    }

    /// <summary>Repeated final pairs and all-equal knots keep each source degree's distinct zero-denominator policy.</summary>
    [Fact]
    public void DegenerateIntervalsRetainTheirSourcePolicy()
    {
        var linear = new SceneGrannyCurve(1, 1, [1, 3, 3], [10, 20, 30]);
        var quadratic = new SceneGrannyCurve(2, 1, [1, 3, 3], [10, 20, 30], 4);
        foreach (var time in new[] { 3f, 10 })
        {
            Assert.Equal(20, SampleScalar(linear, time));
        }

        Assert.Equal(20, SampleScalar(quadratic, 3));
        Assert.Equal(55, SampleScalar(quadratic, 10));

        Assert.Equal(30, SampleScalar(new SceneGrannyCurve(0, 1, [1, 1, 1], [10, 20, 30]), 1));
        Assert.Equal(20, SampleScalar(new SceneGrannyCurve(1, 1, [1, 1, 1], [10, 20, 30]), 1));
        Assert.Equal(10, SampleScalar(new SceneGrannyCurve(2, 1, [1, 1, 1], [10, 20, 30], 4), 100));
    }

    /// <summary>Signed and repeated quadratic knots agree with hand-evaluated weights at interior and extrapolated times.</summary>
    /// <param name="seconds">Absolute signed source time.</param>
    /// <param name="expected">The independent polynomial result.</param>
    [Theory]
    [InlineData(-3, 10)]
    [InlineData(-2, 10)]
    [InlineData(-.5f, 15.625f)]
    [InlineData(0, 20)]
    [InlineData(1, 32.5f)]
    [InlineData(2, 50)]
    [InlineData(4, 100)]
    public void SignedRepeatedQuadraticKnotsMatchAnalyticValues(float seconds, float expected)
    {
        var curve = new SceneGrannyCurve(2, 1, [-2, 0, 0, 2], [10, 20, 30, 50], 4);
        Assert.Equal(expected, SampleScalar(curve, seconds));
    }

    /// <summary>Every supported width uses exactly the existing matrix degree policy and weighted component arithmetic.</summary>
    /// <param name="degree">Retained source degree.</param>
    /// <param name="policy">The corresponding existing matrix policy.</param>
    [Theory]
    [InlineData(0, SceneMatrixInterpolation.NextKey)]
    [InlineData(1, SceneMatrixInterpolation.LinearExtrapolatedEnd)]
    [InlineData(2, SceneMatrixInterpolation.QuadraticGranny2)]
    public void NumericWidthsMatchExistingMatrixComponents(int degree, SceneMatrixInterpolation policy)
    {
        float[] times = [-2, -.25f, -.25f, 2];
        Vector4[] values =
        [
            new(1.3f, -5.7f, .12f, 2), new(-7.1f, 4, .81f, 3),
            new(3.7f, -2.11f, 8, .01f), new(-9.3f, 6.83f, 2.87f, -4)
        ];
        var duration = degree == 2 ? 6 : 0;
        var matrix = new SceneMatrixCurve(new SceneMatrixTrack(0, times, values.Select(ToMatrix), policy, duration));
        var output = new float[4];
        for (var width = 1; width <= 4; width++)
        {
            var controls = values.SelectMany(value => new[] { value.X, value.Y, value.Z, value.W }.Take(width));
            var curve = new SceneGrannyCurve(degree, width, times, controls, duration);
            foreach (var time in new[] { -3f, -2, -1.73f, -.25f, .137f, 1.937f, 2, 2.713f, 5 })
            {
                curve.Sample(time, output, TestContext.Current.CancellationToken);
                var expectedMatrix = matrix.Sample(time, TestContext.Current.CancellationToken);
                float[] expected = [expectedMatrix.M11, expectedMatrix.M12, expectedMatrix.M13, expectedMatrix.M41];
                for (var component = 0; component < width; component++)
                {
                    Assert.Equal(BitConverter.SingleToInt32Bits(expected[component]),
                        BitConverter.SingleToInt32Bits(output[component]));
                }
            }
        }
    }

    /// <summary>All constant degrees preserve exact raw controls, signed zero, and extreme finite sample times.</summary>
    /// <param name="degree">Retained source degree.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SingleControlRetainsExactBitsForEveryDegree(int degree)
    {
        float[] times = [-2];
        float[] controls = [2, -0f, 0, -2];
        var curve = new SceneGrannyCurve(degree, 4, times, controls, degree == 2 ? 4 : 0);
        times[0] = 50;
        controls[0] = 99;
        Assert.Equal(-2, curve.Times[0]);
        Assert.Equal(2, curve.ControlPoints[0]);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(curve.ControlPoints[1]));
        var output = new float[5];
        output[4] = 91;
        foreach (var time in new[] { float.MinValue, -2, 0, float.MaxValue })
        {
            curve.Sample(time, output, TestContext.Current.CancellationToken);
            Assert.Equal(2, output[0]);
            Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(output[1]));
            Assert.Equal(-2, output[3]);
            Assert.Equal(91, output[4]);
        }

        Assert.Equal(1, curve.ControlPointCount);
    }

    /// <summary>Quaternion-width controls remain numeric values until their rotation consumer applies normalization.</summary>
    [Fact]
    public void RawQuaternionControlsAreNeitherNormalizedNorSignAdjusted()
    {
        var curve = new SceneGrannyCurve(1, 4, [0, 1], [2, 0, 0, 2, -2, 0, 0, -2]);
        var output = new float[4];
        curve.Sample(.25f, output, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 1f, 0, 0, 1 }, output);
        curve.Sample(.5f, output, TestContext.Current.CancellationToken);
        Assert.Equal(new float[4], output);
        curve.Sample(.25f, output, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 1f, 0, 0, 1 }, output);
        Assert.Equal(-2, curve.ControlPoints[4]);
    }

    /// <summary>Overflow in a later component, cancellation, and invalid input cannot partially publish a vector.</summary>
    /// <param name="degree">An extrapolating source policy.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void FailedSamplingLeavesTheWholeDestinationUnchanged(int degree)
    {
        var curve = degree == 1
            ? new SceneGrannyCurve(1, 2, [0, 1], [4, 0, 8, float.MaxValue])
            : new SceneGrannyCurve(2, 2, [0, 1, 2], [4, 0, 8, 0, 16, float.MaxValue], 4);
        float[] output = [70, 80, 90];
        Assert.Throws<ArithmeticException>(() => curve.Sample(10, output, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 70f, 80, 90 }, output);
        Assert.Throws<OperationCanceledException>(() => curve.Sample(0, output, new CancellationToken(true)));
        Assert.Equal(new[] { 70f, 80, 90 }, output);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            curve.Sample(float.NaN, output, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 70f, 80, 90 }, output);
        Assert.Throws<ArgumentException>(() =>
            curve.Sample(0, output.AsSpan(0, 1), TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 70f, 80, 90 }, output);
        curve.Sample(0, output, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 4f, 0, 90 }, output);
    }

    /// <summary>Invalid dimensions, source payloads, and durations fail before a sample can be published.</summary>
    [Fact]
    public void InvalidSourcePayloadsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(-1, 1, [0], [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(3, 1, [0], [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(1, 0, [0], [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(1, 5, [0], [1]));
        Assert.Throws<ArgumentNullException>(() => new SceneGrannyCurve(1, 1, null!, [1]));
        Assert.Throws<ArgumentNullException>(() => new SceneGrannyCurve(1, 1, [0], null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(1, 1, [], []));
        Assert.Throws<ArgumentException>(() => new SceneGrannyCurve(1, 2, [0, 1], [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => new SceneGrannyCurve(1, 1, [1, 0], [1, 2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(1, 1, [float.NaN], [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(1, 1, [0], [float.PositiveInfinity]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(2, 1, [0, 1], [1, 2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(2, 1, [0], [1], -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(1, 1, [0], [1], 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(2, 1, [0], [1], float.NaN));
    }

    /// <summary>A single quadratic control has no terminal interval and remains constant without inventing a duration.</summary>
    [Fact]
    public void SingletonQuadraticRetainsDegreeWithoutATerminalInterval()
    {
        var curve = new SceneGrannyCurve(2, 1, [4], [7]);
        Assert.Equal(2, curve.Degree);
        Assert.Equal(0, curve.CurveDurationSeconds);
        foreach (var time in new[] { -float.MaxValue, -1, 0, 4, float.MaxValue })
        {
            Assert.Equal(7, SampleScalar(curve, time));
        }
    }

    /// <summary>Unknown-length controls stop at the exact tuple budget without exhausting an oversized producer.</summary>
    [Fact]
    public void UnknownLengthControlsRemainBounded()
    {
        var reads = 0;
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneGrannyCurve(1, 2, [0, 1], CountedValues(() => reads++)));
        Assert.Equal(5, reads);
    }

    /// <summary>The knot collection limit rejects a known oversized input before an owned copy is admitted.</summary>
    [Fact]
    public void KnownLengthKnotBudgetIsEnforced()
    {
        var times = new float[SceneGrannyCurve.MaximumControlPointCount + 1];
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGrannyCurve(1, 1, times, [1]));
    }

    /// <summary>Produces beyond the admitted scalar budget, rejecting runaway enumeration instead of hanging the test.</summary>
    /// <param name="onValue">Counts each value requested by the production constructor.</param>
    /// <returns>An unknown-length sequence with more values than the tested curve admits.</returns>
    private static IEnumerable<float> CountedValues(Action onValue)
    {
        for (var index = 0; index < 32; index++)
        {
            onValue();
            yield return 1;
        }

        throw new InvalidOperationException("Source admission did not stop at its control budget.");
    }

    /// <summary>Samples a scalar curve through the production atomic API.</summary>
    /// <param name="curve">The owned one-component source curve.</param>
    /// <param name="seconds">Absolute source time.</param>
    /// <returns>The sole completed scalar.</returns>
    private static float SampleScalar(SceneGrannyCurve curve, float seconds)
    {
        Span<float> output = stackalloc float[1];
        curve.Sample(seconds, output, TestContext.Current.CancellationToken);
        return output[0];
    }

    /// <summary>Places four independent numeric components in valid affine matrix slots.</summary>
    /// <param name="value">The exact source components.</param>
    /// <returns>An affine matrix admitting all existing source interpolation policies.</returns>
    private static Matrix4x4 ToMatrix(Vector4 value)
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = value.X;
        matrix.M12 = value.Y;
        matrix.M13 = value.Z;
        matrix.M41 = value.W;
        return matrix;
    }
}
