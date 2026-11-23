// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks correlated native blend images without replacing the executed source arithmetic or stores.</summary>
public sealed class SceneGranny2BlendImageBoundsTests
{
    /// <summary>Repeated boundary controls and nearby controls retain rounding costs without independent weight-box inflation.</summary>
    /// <param name="degree">The original linear or quadratic graph.</param>
    /// <param name="precision">The actual retained arithmetic precision.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void NearbyControlsAvoidIndependentWeightInflation(int degree, SceneGranny2Precision precision)
    {
        float[] controls =
        [
            44, -12, 1e-20f, MathF.BitIncrement(44), MathF.BitIncrement(-12), MathF.BitIncrement(1e-20f),
            45, -13, 2e-20f
        ];
        var curve = new SceneGrannyCurve(degree, 3, [0, 1 / 600f, 1 / 16f], controls, degree == 2 ? 1 / 16f : 0);
        var bounds = Enclose(curve, 0, 1e-6f, precision, false);
        // The independent old weight boxes are about 0.1 wide at this magnitude; source rounding still remains.
        Assert.True(bounds[0].High - bounds[0].Low < 1e-4);
        Assert.True(bounds[1].High - bounds[1].Low < 3e-5);
        Assert.True(bounds[2].High - bounds[2].Low < 1e-25);
        AssertSamplesAndSingletons(curve, 0, 1e-6f, precision, false, bounds);
        Assert.Equal(controls, curve.ControlPoints);
        AssertTail(bounds, curve.ComponentCount);
    }

    /// <summary>Distinct controls cannot be collapsed, including opposite large values, tiny stored values and signed zeros.</summary>
    /// <param name="degree">The original linear or quadratic graph.</param>
    /// <param name="precision">The actual retained arithmetic precision.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void DistinctSignedAndSubnormalControlsRemainEnclosed(int degree, SceneGranny2Precision precision)
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneGrannyCurve(degree, 4, [0, 1, 2],
        [
            1e30f, -1e30f, float.Epsilon, negativeZero, -1e30f, 1e30f, -float.Epsilon, 0,
            2e29f, -3e29f, 2 * float.Epsilon, negativeZero
        ], degree == 2 ? 2 : 0);
        var bounds = Enclose(curve, .125f, .875f, precision, false);
        Assert.True(bounds[0].High - bounds[0].Low > 1e28);
        Assert.True(bounds[1].High - bounds[1].Low > 1e28);
        AssertSamplesAndSingletons(curve, .125f, .875f, precision, false, bounds);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(curve.ControlPoints[3]));
        AssertTail(bounds, curve.ComponentCount);
    }

    /// <summary>A refined quadratic blend continues through the native approximate quaternion normalization graph.</summary>
    /// <param name="precision">The actual retained arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void QuaternionNormalizationRetainsTheTighterBlendImage(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(2, 4, [0, 1 / 600f, 1 / 16f],
            [0, 0, -.6787619f, .73435843f, 0, 0, -.678782f, .73433983f, .1f, 0, -.7f, .7f], 1 / 16f);
        var bounds = Enclose(curve, 0, 1e-6f, precision, true);
        Assert.True(bounds[2].High - bounds[2].Low < 1e-4);
        Assert.True(bounds[3].High - bounds[3].Low < 1e-4);
        AssertSamplesAndSingletons(curve, 0, 1e-6f, precision, true, bounds);
        AssertTail(bounds, curve.ComponentCount);
    }

    /// <summary>An optional finite-looking constant image cannot erase the original required Float32 store refusal.</summary>
    /// <param name="precision">The original source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void OriginalStoreFailurePrecedesOptionalContraction(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(1, 1, [0, 1], [float.MaxValue, float.MaxValue]);
        var bounds = Sentinels();
        Assert.Throws<ArithmeticException>(() => SceneGranny2CurveBounds.EncloseNumericDefined(curve, 0, .25f,
            precision, bounds, TestContext.Current.CancellationToken));
        Assert.Equal(Sentinels(), bounds);
        var point = Enclose(curve, 0, 0, precision, false);
        Assert.Equal(float.MaxValue, point[0].Low);
        Assert.Equal(float.MaxValue, point[0].High);
    }


    /// <summary>Even complement cells include both exact ties; odd cells exclude them and cover adjacent stored inputs.</summary>
    /// <param name="offset">Selects an even or odd retained complement significand.</param>
    [Theory]
    [InlineData(48)]
    [InlineData(49)]
    public void ComplementCellsPreserveTiesAndImmediateStoredNeighbors(int offset)
    {
        var complement = BitConverter.UInt32BitsToSingle(0x3f800000u - (uint)offset);
        var lower = (float)(1d - ((double)complement + MathF.BitIncrement(complement)) * .5);
        var upper = (float)(1d - ((double)MathF.BitDecrement(complement) + complement) * .5);
        var mix = Bound.FromBounds(MathF.BitDecrement(lower), MathF.BitIncrement(upper));
        Assert.True(SceneGranny2BlendImages.TryComplementCell(mix, complement, out var cell));
        var native = new SceneGrannyCurveArithmetic(true);
        foreach (var value in new[]
                 {
                     MathF.BitDecrement(lower), lower, MathF.BitIncrement(lower),
                     MathF.BitDecrement(upper), upper, MathF.BitIncrement(upper)
                 })
        {
            var belongs = native.Subtract(1, value).Equals((double)complement);
            Assert.Equal(belongs, value >= cell.Low && value <= cell.High);
        }

        Assert.Equal((offset & 1) == 0, cell.Low.Equals((double)lower));
        Assert.Equal((offset & 1) == 0, cell.High.Equals((double)upper));
    }


    /// <summary>Both admission endpoints retain complete clipped cells, including complement one-half's spacing change.</summary>
    /// <param name="lowerEndpoint">Whether to check the minimum admitted mix or its one-half maximum.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComplementCellsPreserveAdmissionEndpoints(bool lowerEndpoint)
    {
        var boundary = lowerEndpoint ? MathF.ScaleB(1, -24) : .5f;
        var low = lowerEndpoint ? boundary : MathF.BitDecrement(boundary);
        var high = lowerEndpoint ? MathF.BitIncrement(boundary) : boundary;
        var native = new SceneGrannyCurveArithmetic(true);
        var complement = (float)native.Subtract(1, boundary);
        var mix = Bound.FromBounds(low, high);
        Assert.True(SceneGranny2BlendImages.TryComplementCell(mix, complement, out var cell));
        Assert.Equal(mix, cell);
        Assert.Equal((double)complement, native.Subtract(1, low));
        Assert.Equal((double)complement, native.Subtract(1, high));
        var outside = lowerEndpoint
            ? Bound.FromBounds(MathF.BitDecrement(boundary), boundary)
            : Bound.FromBounds(boundary, MathF.BitIncrement(boundary));
        Assert.False(SceneGranny2BlendImages.TryComplementCell(outside, complement, out _));
    }

    /// <summary>Adjacent cells cover every stored test input once, including a tie at a requested endpoint.</summary>
    [Fact]
    public void ComplementCellsCoverClippedEndpointDomainWithoutGapsOrOverlap()
    {
        var complement = BitConverter.UInt32BitsToSingle(0x3f800000u - 48);
        var tie = (float)(1d - ((double)complement + MathF.BitIncrement(complement)) * .5);
        var low = MathF.BitDecrement(tie);
        var high = MathF.BitIncrement(tie);
        var mix = Bound.FromBounds(low, high);
        for (var current = low; current <= high; current = MathF.BitIncrement(current))
        {
            var owners = 0;
            foreach (var c in new[] { MathF.BitDecrement(complement), complement, MathF.BitIncrement(complement) })
            {
                if (SceneGranny2BlendImages.TryComplementCell(mix, c, out var cell) &&
                    current >= cell.Low && current <= cell.High)
                {
                    owners++;
                }
            }

            Assert.Equal(1, owners);
        }

        Assert.True(SceneGranny2BlendImages.TryComplementCell(Bound.Exact(tie), complement, out var endpoint));
        Assert.Equal(Bound.Exact(tie), endpoint);
    }

    /// <summary>Every exact original blend in a small complete stored domain survives coupled native pose finalization.</summary>
    [Fact]
    public void ComplementImageContainsEverySmallDomainNativePose()
    {
        float[] controls =
        [
            .9346493f, .09607296f, .030734599f, .34096354f,
            .9346493f, .09607296f, .030734599f, .34096354f,
            .9346353f, .09616099f, .030870387f, .34096608f
        ];
        var curve = new SceneGrannyCurve(2, 4, [0, 1 / 600f, 1 / 16f], controls, 1 / 16f);
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, curve, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24);
        var first = 3e-6f;
        var last = first;
        for (var i = 0; i < 16; i++)
        {
            last = MathF.BitIncrement(last);
        }

        var mix = SceneGranny2DomainInterval.FromStoredRange(Bound.FromBounds(first, last));
        var final = SceneGranny2DomainInterval.Exact(1e-12f);
        var image = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
        Assert.True(SceneGranny2BlendImages.TryContractQuaternionPose(mix, final, controls, source,
            Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray(), image,
            out var attemptedTuples, TestContext.Current.CancellationToken));
        Assert.True(attemptedTuples);
        var native = new SceneGrannyCurveArithmetic(true);
        var raw = new double[4];
        for (var m = first; m <= last; m = MathF.BitIncrement(m))
        {
            for (var lane = 0; lane < 4; lane++)
            {
                raw[lane] = native.Add(native.Add(native.Multiply(native.Subtract(1, m), controls[lane]),
                        native.Multiply(native.Subtract(m, final.Low), controls[4 + lane])),
                    native.Multiply(final.Low, controls[8 + lane]));
            }

            var sample = SceneGranny2QuaternionSampler.Normalize(raw, native);
            var accumulated = SceneGranny2PoseMath.AccumulateSingleRotation(sample, source.BindFrame.Rotation,
                source.QuaternionMode, source.SamplingPrecision);
            var pose = SceneGranny2PoseMath.NormalizeAccumulatedRotation(accumulated, source.SamplingPrecision);
            foreach (var pair in new[] { (pose.X, 0), (pose.Y, 1), (pose.Z, 2), (pose.W, 3) })
            {
                Assert.InRange((double)pair.Item1, image[pair.Item2].Low, image[pair.Item2].High);
            }
        }

        Assert.True(image.All(lane => lane.High - lane.Low < 1e-6));
        Assert.Equal(controls, curve.ControlPoints);
    }


    /// <summary>Thirty-three individually small cells refuse as one union before normalization can exceed 256 tuples.</summary>
    [Fact]
    public void ComplementCellsShareOneAggregateTupleAllowance()
    {
        float[] controls = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];
        var curve = new SceneGrannyCurve(2, 4, [0, 1, 2], controls, 2);
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, curve, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24);
        var step = MathF.ScaleB(1, -24);
        var mix = SceneGranny2DomainInterval.FromStoredRange(Bound.FromBounds(step, 33 * step));
        var arithmetic = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, true);
        var complement = arithmetic.Subtract(SceneGranny2DomainInterval.Exact(1), mix).Range;
        Assert.True(SceneStoredFloatDomain.TryCreate(complement, 256, false, out _, out var cells));
        Assert.Equal(33, cells);
        // Three zero lanes retain both encodings: every cell contributes at least eight complete tuples.
        // Giving each cell its own allowance would wrongly accept this 264-or-more tuple union.
        var image = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
        var before = image.ToArray();
        Assert.False(SceneGranny2BlendImages.TryContractQuaternionPose(mix, SceneGranny2DomainInterval.Exact(0),
            controls, source, Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray(), image, out var attemptedTuples,
            TestContext.Current.CancellationToken));
        Assert.False(attemptedTuples);
        Assert.Equal(before, image);
    }


    /// <summary>A native normalization failure consumes the optional allowance without publishing a partial image.</summary>
    [Fact]
    public void InvalidZeroQuaternionAttemptConsumesTupleAllowanceWithoutPublication()
    {
        // Deliberately invalid normalization input exercises defensive refusal. This is not an
        // admitted source-domain fixture, and no finite source or fidelity conclusion is asserted.
        var controls = new float[12];
        var curve = new SceneGrannyCurve(2, 4, [0, 1, 2], controls, 2);
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, curve, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24);
        var sampled = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
        var image = sampled.ToArray();
        var before = image.ToArray();
        Assert.False(SceneGranny2BlendImages.TryContractQuaternionPose(SceneGranny2DomainInterval.Exact(.25f),
            SceneGranny2DomainInterval.Exact(0), controls, source, sampled, image, out var attemptedTuples,
            TestContext.Current.CancellationToken));
        Assert.True(attemptedTuples);
        Assert.Equal(before, image);
    }

    /// <summary>A legal singleton quadratic remains a held control and never indexes a preceding blend knot.</summary>
    [Fact]
    public void SingletonQuadraticPoseRetainsHeldControlOnNonSingletonTimeWindow()
    {
        var curve = new SceneGrannyCurve(2, 4, [0], [0, 0, 0, 1]);
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, curve, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24);
        var frame = SceneGranny2SrtBounds.EncloseDefined(source, 0, 1, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1) }, frame.Rotation);
        Assert.Equal(new[] { 0f }, curve.Times);
        Assert.Equal(new[] { 0f, 0f, 0f, 1f }, curve.ControlPoints);
    }

    /// <summary>Unsupported precision, oversized domains and cancellation retain every supplied pose lane.</summary>
    [Fact]
    public void ComplementImageRefusalAndCancellationAreAtomic()
    {
        float[] controls =
        [
            .9346493f, .09607296f, .030734599f, .34096354f,
            .9346493f, .09607296f, .030734599f, .34096354f,
            .9346353f, .09616099f, .030870387f, .34096608f
        ];
        var curve = new SceneGrannyCurve(2, 4, [0, 1 / 600f, 1 / 16f], controls, 1 / 16f);
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, curve, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24);
        var image = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
        var before = image.ToArray();
        var mix = SceneGranny2DomainInterval.FromStoredRange(Bound.FromBounds(1e-6f, .5f));
        Assert.False(SceneGranny2BlendImages.TryContractQuaternionPose(mix, SceneGranny2DomainInterval.Exact(0),
            controls, source, Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray(), image, out _,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, image);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGranny2BlendImages.TryContractQuaternionPose(mix,
            SceneGranny2DomainInterval.Exact(0), controls, source,
            Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray(), image, out _, cancelled.Token));
        Assert.Equal(before, image);
        Assert.False(SceneGranny2BlendImages.TryComplementCell(Bound.FromBounds(0, 1e-6f), .999999f, out _));
        var pc53 = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, curve, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53);
        Assert.False(SceneGranny2BlendImages.TryContractQuaternionPose(SceneGranny2DomainInterval.Exact(3e-6f),
            SceneGranny2DomainInterval.Exact(0), controls, pc53,
            Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray(), image, out _,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, image);
    }

    /// <summary>Calls the existing complete-domain API with trailing publication sentinels.</summary>
    private static Bound[] Enclose(SceneGrannyCurve curve, float first, float last, SceneGranny2Precision precision,
        bool quaternion)
    {
        var bounds = Sentinels();
        var token = TestContext.Current.CancellationToken;
        if (quaternion)
        {
            SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, first, last, precision, bounds, token);
        }
        else
        {
            SceneGranny2CurveBounds.EncloseNumericDefined(curve, first, last, precision, bounds, token);
        }

        return bounds;
    }

    /// <summary>Checks seventeen independent native samples and exact stored singleton bits at the endpoints and midpoint.</summary>
    private static void AssertSamplesAndSingletons(SceneGrannyCurve curve, float first, float last,
        SceneGranny2Precision precision, bool quaternion, Bound[] bounds)
    {
        for (var step = 0; step <= 16; step++)
        {
            var seconds = (float)(first + ((double)last - first) * step / 16);
            var values = Sample(curve, seconds, precision, quaternion);
            var point = step is 0 or 8 or 16 ? Enclose(curve, seconds, seconds, precision, quaternion) : null;
            for (var lane = 0; lane < values.Length; lane++)
            {
                Assert.True(double.IsFinite(bounds[lane].Low));
                Assert.True(double.IsFinite(bounds[lane].High));
                Assert.InRange(values[lane], bounds[lane].Low, bounds[lane].High);
                if (point is null)
                {
                    continue;
                }

                var bits = BitConverter.SingleToInt32Bits(values[lane]);
                Assert.Equal(bits, BitConverter.SingleToInt32Bits((float)point[lane].Low));
                Assert.Equal(bits, BitConverter.SingleToInt32Bits((float)point[lane].High));
                Assert.Equal(values[lane], point[lane].Low);
                Assert.Equal(values[lane], point[lane].High);
            }

            if (point is not null)
            {
                AssertTail(point, curve.ComponentCount);
            }
        }
    }

    /// <summary>Uses the unchanged actual sampler instead of an algebraically equivalent replacement expression.</summary>
    private static float[] Sample(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision,
        bool quaternion)
    {
        var token = TestContext.Current.CancellationToken;
        if (quaternion)
        {
            var value = SceneGranny2QuaternionSampler.Sample(curve, seconds, precision, token);
            return [value.X, value.Y, value.Z, value.W];
        }

        var result = new float[curve.ComponentCount];
        SceneGranny2NumericSampler.Sample(curve, seconds, precision, result, token);
        return result;
    }

    /// <summary>Detects publication beyond the requested native component width.</summary>
    private static void AssertTail(Bound[] bounds, int width)
    {
        for (var lane = width; lane < bounds.Length; lane++)
        {
            Assert.Equal(Bound.Exact(101 + lane), bounds[lane]);
        }
    }

    /// <summary>Creates distinct output sentinels for atomic-failure and untouched-tail checks.</summary>
    private static Bound[] Sentinels()
    {
        return [Bound.Exact(101), Bound.Exact(102), Bound.Exact(103), Bound.Exact(104), Bound.Exact(105)];
    }
}
