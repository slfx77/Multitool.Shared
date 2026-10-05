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
        float[] controls = [44, -12, 1e-20f, MathF.BitIncrement(44), MathF.BitIncrement(-12), MathF.BitIncrement(1e-20f),
            45, -13, 2e-20f];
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
            [1e30f, -1e30f, float.Epsilon, negativeZero, -1e30f, 1e30f, -float.Epsilon, 0,
                2e29f, -3e29f, 2 * float.Epsilon, negativeZero], degree == 2 ? 2 : 0);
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
        Assert.Equal((double)float.MaxValue, point[0].Low);
        Assert.Equal((double)float.MaxValue, point[0].High);
    }

    /// <summary>Calls the existing complete-domain API with trailing publication sentinels.</summary>
    private static Bound[] Enclose(SceneGrannyCurve curve, float first, float last, SceneGranny2Precision precision, bool quaternion)
    {
        var bounds = Sentinels();
        var token = TestContext.Current.CancellationToken;
        if (quaternion) SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, first, last, precision, bounds, token);
        else SceneGranny2CurveBounds.EncloseNumericDefined(curve, first, last, precision, bounds, token);
        return bounds;
    }

    /// <summary>Checks seventeen independent native samples and exact stored singleton bits at the endpoints and midpoint.</summary>
    private static void AssertSamplesAndSingletons(SceneGrannyCurve curve, float first, float last,
        SceneGranny2Precision precision, bool quaternion, Bound[] bounds)
    {
        for (var step = 0; step <= 16; step++)
        {
            var seconds = (float)((double)first + ((double)last - first) * step / 16);
            var values = Sample(curve, seconds, precision, quaternion);
            var point = step is 0 or 8 or 16 ? Enclose(curve, seconds, seconds, precision, quaternion) : null;
            for (var lane = 0; lane < values.Length; lane++)
            {
                Assert.True(double.IsFinite(bounds[lane].Low));
                Assert.True(double.IsFinite(bounds[lane].High));
                Assert.InRange((double)values[lane], bounds[lane].Low, bounds[lane].High);
                if (point is null) continue;
                var bits = BitConverter.SingleToInt32Bits(values[lane]);
                Assert.Equal(bits, BitConverter.SingleToInt32Bits((float)point[lane].Low));
                Assert.Equal(bits, BitConverter.SingleToInt32Bits((float)point[lane].High));
                Assert.Equal((double)values[lane], point[lane].Low);
                Assert.Equal((double)values[lane], point[lane].High);
            }
            if (point is not null) AssertTail(point, curve.ComponentCount);
        }
    }

    /// <summary>Uses the unchanged actual sampler instead of an algebraically equivalent replacement expression.</summary>
    private static float[] Sample(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision, bool quaternion)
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
    private static void AssertTail(IReadOnlyList<Bound> bounds, int width)
    {
        for (var lane = width; lane < bounds.Count; lane++) Assert.Equal(Bound.Exact(101 + lane), bounds[lane]);
    }

    /// <summary>Creates distinct output sentinels for atomic-failure and untouched-tail checks.</summary>
    private static Bound[] Sentinels() => [Bound.Exact(101), Bound.Exact(102), Bound.Exact(103), Bound.Exact(104), Bound.Exact(105)];
}
