// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the tighter native polynomial finalizer image independently of actual source sampling.</summary>
public sealed class SceneGranny2NormalizationImageBoundsTests
{
    /// <summary>A varying near-unit input no longer repeatedly treats its stored norm as independent values.</summary>
    /// <param name="precision">The original retained arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NearUnitWindowsReduceNormalizationWidth(SceneGranny2Precision precision)
    {
        var source = ScalarSource(precision, 1, 1.1f);
        var raw = new Bound[4];
        // The repeated-norm baseline is the sampler's independent hull. Since a02b9201 the defined PC24 sampler
        // retains its own normalization correlation, so its near-unit W image no longer serves as that baseline.
        SceneGranny2CurveBounds.EncloseQuaternion(source.Rotation!, 0, .01f, precision, raw,
            TestContext.Current.CancellationToken);
        Assert.InRange(raw[3].Low, .99, 1);
        Assert.InRange(raw[3].High, 1, 1.01);
        var rawWidth = raw[3].High - raw[3].Low;
        Assert.True(rawWidth > .001);
        var result = AssertWindow(source, 0, .01f, 16);
        // Bound growth must stay below the independent repeated-norm result while retaining operation losses.
        Assert.True(result.Rotation[3].High - result.Rotation[3].Low < 3 * rawWidth);
        Assert.Equal(SceneGranny2TransformComponents.Rotation, result.Components);
        Assert.Equal(precision, result.Precision);
    }

    /// <summary>
    ///     Adjacent stored clocks on opposite threshold branches retain both outputs and a nearby reciprocal-only
    ///     control.
    /// </summary>
    /// <param name="precision">The original arithmetic precision.</param>
    /// <param name="upper">Selects the upper rather than lower stored-norm threshold.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void AdjacentThresholdBranchesAndReciprocalControlRemainEnclosed(SceneGranny2Precision precision, bool upper)
    {
        var source = upper ? ScalarSource(precision, 2, 2.02f) : ScalarSource(precision, .8f, .82f);
        var first = upper ? .53f : .44f;
        var last = upper ? .56f : .46f;
        Assert.Equal(upper, UsesPolynomial(source, first));
        Assert.Equal(!upper, UsesPolynomial(source, last));
        var crossing = AdjacentBranchChange(source, first, last);
        Assert.Equal(BitConverter.SingleToInt32Bits(crossing.First) + 1, BitConverter.SingleToInt32Bits(crossing.Last));
        Assert.NotEqual(UsesPolynomial(source, crossing.First), UsesPolynomial(source, crossing.Last));
        AssertWindow(source, crossing.First, crossing.Last, 1);
        var reciprocal = upper ? last : first;
        var reciprocalLast = MathF.BitIncrement(reciprocal);
        Assert.False(UsesPolynomial(source, reciprocal));
        Assert.False(UsesPolynomial(source, reciprocalLast));
        AssertWindow(source, reciprocal, reciprocalLast, 1);
    }

    /// <summary>A near-unit norm does not excuse an earlier undefined retained quaternion operation in PC24.</summary>
    /// <param name="precision">The source precision, which determines whether the tiny intermediate is supported.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void EarlierSourceDomainAdmissionPrecedesPolynomialRefinement(SceneGranny2Precision precision)
    {
        var duration = MathF.ScaleB(1, 80);
        var rotation = new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
        var source = Source(precision, rotation);
        var token = TestContext.Current.CancellationToken;
        var last = MathF.ScaleB(1, -100);
        if (precision == SceneGranny2Precision.Pc24)
        {
            Assert.Throws<ArithmeticException>(() => source.SampleFrame(float.Epsilon, token));
            var failure = Record.Exception(() => SceneGranny2SrtBounds.EncloseDefined(source, 0, last, token));
            Assert.True(failure is ArithmeticException or NotSupportedException);
        }
        else
        {
            var result = SceneGranny2SrtBounds.EncloseDefined(source, 0, last, token);
            float[] samples = [0, float.Epsilon, last];
            foreach (var seconds in samples)
            {
                AssertFrameContained(source.SampleFrame(seconds, token), result);
            }
        }

        // Both successful endpoints still execute the original singleton graph and retain every stored bit.
        AssertSingleton(source, 0);
        AssertSingleton(source, last);
    }

    /// <summary>Finds one adjacent pair with opposite actual branch decisions, without assuming sample monotonicity.</summary>
    private static (float First, float Last) AdjacentBranchChange(SceneGranny2SrtCurve source, float first, float last)
    {
        var firstBits = BitConverter.SingleToInt32Bits(first);
        var lastBits = BitConverter.SingleToInt32Bits(last);
        var firstBranch = UsesPolynomial(source, first);
        var steps = 0;
        while (lastBits - firstBits > 1)
        {
            Assert.True(steps < 31);
            steps++;
            var middle = firstBits + (lastBits - firstBits) / 2;
            if (UsesPolynomial(source, BitConverter.Int32BitsToSingle(middle)) == firstBranch)
            {
                firstBits = middle;
            }
            else
            {
                lastBits = middle;
            }
        }

        return (BitConverter.Int32BitsToSingle(firstBits), BitConverter.Int32BitsToSingle(lastBits));
    }

    /// <summary>Observes the original stored norm for these scalar-only tracks using the actual retained arithmetic.</summary>
    private static bool UsesPolynomial(SceneGranny2SrtCurve source, float seconds)
    {
        var raw = SceneGranny2QuaternionSampler.Sample(source.Rotation!, seconds, source.SamplingPrecision,
            TestContext.Current.CancellationToken);
        var arithmetic = new SceneGrannyCurveArithmetic(source.SamplingPrecision == SceneGranny2Precision.Pc24);
        var storedNorm = (float)arithmetic.Multiply(raw.W, raw.W);
        return storedNorm is >= .9f and <= 1.1f;
    }

    /// <summary>Checks actual full native frames and exact singleton controls inside one admitted source interval.</summary>
    private static SceneGranny2FrameBounds AssertWindow(SceneGranny2SrtCurve source, float first, float last,
        int intervals)
    {
        var token = TestContext.Current.CancellationToken;
        var result = SceneGranny2SrtBounds.EncloseDefined(source, first, last, token);
        for (var index = 0; index <= intervals; index++)
        {
            var seconds = (float)(first + ((double)last - first) * index / intervals);
            AssertFrameContained(source.SampleFrame(seconds, token), result);
            if (index == 0 || index * 2 == intervals || index == intervals)
            {
                AssertSingleton(source, seconds);
            }
        }

        return result;
    }

    /// <summary>Requires every independently sampled stored frame lane to lie in its returned source interval.</summary>
    private static void AssertFrameContained(SceneGranny2Frame frame, SceneGranny2FrameBounds bounds)
    {
        var actual = SceneGranny2FrameBounds.FromFrame(frame, TestContext.Current.CancellationToken);
        for (var lane = 0; lane < actual.Lanes.Count; lane++)
        {
            Assert.InRange(actual.Lanes[lane].Low, bounds.Lanes[lane].Low, bounds.Lanes[lane].High);
        }
    }

    /// <summary>Singleton calls retain exact stored bits, including signed zero, without using the optional contraction.</summary>
    private static void AssertSingleton(SceneGranny2SrtCurve source, float seconds)
    {
        var token = TestContext.Current.CancellationToken;
        var actual = SceneGranny2FrameBounds.FromFrame(source.SampleFrame(seconds, token), token);
        var point = SceneGranny2SrtBounds.EncloseDefined(source, seconds, seconds, token);
        for (var lane = 0; lane < actual.Lanes.Count; lane++)
        {
            var bits = BitConverter.SingleToInt32Bits((float)actual.Lanes[lane].Low);
            Assert.Equal(bits, BitConverter.SingleToInt32Bits((float)point.Lanes[lane].Low));
            Assert.Equal(bits, BitConverter.SingleToInt32Bits((float)point.Lanes[lane].High));
            Assert.Equal(actual.Lanes[lane].Low, point.Lanes[lane].Low);
            Assert.Equal(actual.Lanes[lane].High, point.Lanes[lane].High);
        }
    }

    /// <summary>Retains a concrete scalar-only native curve without exact quaternion normalization.</summary>
    private static SceneGranny2SrtCurve ScalarSource(SceneGranny2Precision precision, float first, float last)
    {
        return Source(precision, new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, first, 0, 0, 0, last]));
    }

    /// <summary>Prepares only the original source binding and operation policies.</summary>
    private static SceneGranny2SrtCurve Source(SceneGranny2Precision precision, SceneGrannyCurve rotation)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, rotation, null, SceneGranny2Precision.Pc53,
            precision,
            TestContext.Current.CancellationToken);
    }
}
