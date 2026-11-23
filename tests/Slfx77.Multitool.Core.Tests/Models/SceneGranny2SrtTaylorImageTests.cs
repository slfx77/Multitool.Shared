// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks optional local source contraction without changing native sampling or whole-domain refusal.</summary>
public sealed class SceneGranny2SrtTaylorImageTests
{
    /// <summary>A smooth reciprocal-root window tightens at least one lane while retaining captured midpoint bits.</summary>
    /// <param name="precision">The original native arithmetic precision.</param>
    /// <param name="midpointBits">Independent captured z/w bits after sampling and pose finalization.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1060439284)]
    [InlineData(SceneGranny2Precision.Pc53, 1060439283)]
    public void ReciprocalWindowTightensAndRetainsCapturedSampler(SceneGranny2Precision precision, int midpointBits)
    {
        var source = Create(precision, new SceneGrannyCurve(1, 4, [0, 1],
            [0, 0, 0, 1, 0, 0, 1, 6.123032e-17f]));
        var token = TestContext.Current.CancellationToken;
        var original = SceneGranny2SrtBounds.Enclose(source, .49f, .51f, token);
        var refined = AssertWindow(source, .49f, .51f);
        Assert.True(refined.Rotation[2].High - refined.Rotation[2].Low <
                    .95 * (original.Rotation[2].High - original.Rotation[2].Low));
        var captured = BitConverter.Int32BitsToSingle(midpointBits);
        Assert.InRange(captured, refined.Rotation[2].Low, refined.Rotation[2].High);
        Assert.InRange(captured, refined.Rotation[3].Low, refined.Rotation[3].High);
        AssertSingleton(source, .5f);
    }

    /// <summary>Polynomial finalization retains native amplitude and either fixed contribution sign.</summary>
    /// <param name="precision">The original native arithmetic precision.</param>
    /// <param name="restW">The prepared bind sign.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1)]
    [InlineData(SceneGranny2Precision.Pc53, 1)]
    [InlineData(SceneGranny2Precision.Pc24, -1)]
    [InlineData(SceneGranny2Precision.Pc53, -1)]
    public void PolynomialAndNegativeContributionRemainSourceFaithful(SceneGranny2Precision precision, float restW)
    {
        var source = Create(precision, new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 0, 1.1f]), restW);
        AssertWindow(source, 0, .01f);
        var constant = Create(precision, new SceneGrannyCurve(0, 4, [0], [0, 0, 0, .95f]), restW);
        var result = AssertWindow(constant, 0, 1);
        var expected = restW < 0 ? -1082130774 : 1065352874;
        Assert.Equal(expected, BitConverter.SingleToInt32Bits((float)result.Rotation[3].Low));
        Assert.Equal(expected, BitConverter.SingleToInt32Bits((float)result.Rotation[3].High));
        AssertSingleton(constant, .375f);
    }

    /// <summary>A branch-only overflowed Float32 norm remains a valid retained-norm reciprocal-root execution.</summary>
    /// <param name="precision">The source arithmetic precision with its binary64 exponent range.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void OverflowedBranchStoreKeepsFiniteFrames(SceneGranny2Precision precision)
    {
        var source = Create(precision, new SceneGrannyCurve(0, 4, [0], [0, 0, 0, float.MaxValue]));
        AssertWindow(source, 0, 1);
        AssertSingleton(source, .375f);
    }

    /// <summary>Threshold crossings decline smooth contraction and preserve both actual normalization branches.</summary>
    /// <param name="precision">The source arithmetic precision.</param>
    /// <param name="upper">Selects the upper norm threshold.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void NormalizationBranchCrossingRetainsOriginalImage(SceneGranny2Precision precision, bool upper)
    {
        var a = upper ? 2f : .8f;
        var b = upper ? 2.02f : .82f;
        var start = upper ? .53f : .44f;
        var stop = upper ? .56f : .46f;
        var source = Create(precision, new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, a, 0, 0, 0, b]));
        var token = TestContext.Current.CancellationToken;
        var original = SceneGranny2SrtBounds.Enclose(source, start, stop, token);
        var refined = AssertWindow(source, start, stop);
        // The smooth pose image declines across the stored-norm branch and keeps every original endpoint bit.
        var lanes = original.Lanes.ToArray();
        SceneGranny2SrtImages.TryContract(source, start, stop, SceneGranny2FrameBounds.KeepRotationSign, lanes,
            token);
        AssertSame(original.Lanes, lanes);
        // Since a02b9201 the defined PC24 sampler can contract its own normalization before the pose branch.
        // Only an unchanged sampler image requires the whole defined frame to equal the original bit for bit;
        // otherwise AssertWindow has already required containment in the original and every sampled frame.
        var sampled = new Bound[4];
        var defined = new Bound[4];
        SceneGranny2CurveBounds.EncloseQuaternion(source.Rotation!, start, stop, precision, sampled, token);
        SceneGranny2CurveBounds.EncloseQuaternionDefined(source.Rotation!, start, stop, precision, defined, token);
        if (sampled.SequenceEqual(defined))
        {
            AssertSame(original, refined);
        }
    }

    /// <summary>An ambiguous rest-relative sign cannot become one smooth quaternion reference.</summary>
    /// <param name="precision">The source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ContributionSignCrossingRetainsOriginalImage(SceneGranny2Precision precision)
    {
        var source = Create(precision, new SceneGrannyCurve(1, 4, [0, 1, 2],
            [1, 0, 0, 1, 1, 0, 0, -1, -1, 0, 0, -1]));
        Assert.Equal(SceneGranny2QuaternionMode.RestRelative, source.QuaternionMode);
        var original = SceneGranny2SrtBounds.Enclose(source, .49f, .51f, TestContext.Current.CancellationToken);
        var refined = AssertWindow(source, .49f, .51f);
        AssertSame(original, refined);
        Assert.True(refined.Rotation[0].Low < 0);
        Assert.True(refined.Rotation[0].High > 0);
    }

    /// <summary>Finite endpoints never substitute for the original PC24 interior-definedness proof.</summary>
    [Fact]
    public void OriginalDomainRefusalPrecedesOptionalContraction()
    {
        var duration = MathF.ScaleB(1, 80);
        var rotation = new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
        var source = Create(SceneGranny2Precision.Pc24, rotation);
        var token = TestContext.Current.CancellationToken;
        var stop = MathF.ScaleB(1, -100);
        AssertSingleton(source, 0);
        AssertSingleton(source, stop);
        Assert.Throws<ArithmeticException>(() => source.SampleFrame(float.Epsilon, token));
        var failure = Record.Exception(() => SceneGranny2SrtBounds.EncloseDefined(source, 0, stop, token));
        Assert.True(failure is ArithmeticException or NotSupportedException);
    }

    /// <summary>Cancellation prevents publishing refined lanes, including through the internal optional seam.</summary>
    [Fact]
    public void CancellationLeavesOptionalDestinationUnchanged()
    {
        var source = Create(SceneGranny2Precision.Pc53,
            new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0]));
        var lanes = Enumerable.Repeat(Bound.Exact(123), 16).ToArray();
        var before = (Bound[])lanes.Clone();
        var token = new CancellationToken(true);
        Assert.Equal(token, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2SrtImages.TryContract(source, .49f, .51f, SceneGranny2FrameBounds.KeepRotationSign,
                lanes, token)).CancellationToken);
        Assert.Equal(before, lanes);
        Assert.Equal(token, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2SrtBounds.EncloseDefined(source, .49f, .51f, token)).CancellationToken);
    }

    /// <summary>Compares every refined lane with original bounds and independently evaluated stored source frames.</summary>
    /// <param name="source">The original source curve.</param>
    /// <param name="start">Inclusive source-time start.</param>
    /// <param name="stop">Inclusive source-time end.</param>
    /// <returns>The completed production refinement.</returns>
    private static SceneGranny2FrameBounds AssertWindow(SceneGranny2SrtCurve source, float start, float stop)
    {
        var token = TestContext.Current.CancellationToken;
        var original = SceneGranny2SrtBounds.Enclose(source, start, stop, token);
        var result = SceneGranny2SrtBounds.EncloseDefined(source, start, stop, token);
        Assert.Equal(original.Components, result.Components);
        Assert.Equal(original.Precision, result.Precision);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(result.Lanes[lane].Low, original.Lanes[lane].Low, original.Lanes[lane].High);
            Assert.InRange(result.Lanes[lane].High, original.Lanes[lane].Low, original.Lanes[lane].High);
        }

        for (var sample = 0; sample <= 128; sample++)
        {
            var time = (float)(start + ((double)stop - start) * sample / 128);
            var actual = SceneGranny2FrameBounds.FromFrame(source.SampleFrame(time, token), token);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(actual.Lanes[lane].Low, result.Lanes[lane].Low, result.Lanes[lane].High);
            }
        }

        return result;
    }

    /// <summary>Preserves every exact stored singleton lane and its signed-zero encoding.</summary>
    /// <param name="source">The native source curve.</param>
    /// <param name="time">An admitted stored source time.</param>
    private static void AssertSingleton(SceneGranny2SrtCurve source, float time)
    {
        var token = TestContext.Current.CancellationToken;
        var actual = SceneGranny2FrameBounds.FromFrame(source.SampleFrame(time, token), token);
        var result = SceneGranny2SrtBounds.EncloseDefined(source, time, time, token);
        for (var lane = 0; lane < 16; lane++)
        {
            var expected = BitConverter.SingleToInt32Bits((float)actual.Lanes[lane].Low);
            Assert.Equal(expected, BitConverter.SingleToInt32Bits((float)result.Lanes[lane].Low));
            Assert.Equal(expected, BitConverter.SingleToInt32Bits((float)result.Lanes[lane].High));
        }
    }

    /// <summary>Requires an unsupported optional branch to retain all original endpoint encodings.</summary>
    /// <param name="expected">The original successful-output image.</param>
    /// <param name="actual">The defined source result.</param>
    private static void AssertSame(SceneGranny2FrameBounds expected, SceneGranny2FrameBounds actual)
    {
        AssertSame(expected.Lanes, actual.Lanes);
    }

    /// <summary>Requires sixteen lanes to retain every original endpoint encoding.</summary>
    /// <param name="expected">The original lanes.</param>
    /// <param name="actual">The lanes after an optional refinement attempt.</param>
    private static void AssertSame(IReadOnlyList<Bound> expected, IReadOnlyList<Bound> actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Low),
                BitConverter.DoubleToInt64Bits(actual[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].High),
                BitConverter.DoubleToInt64Bits(actual[lane].High));
        }
    }

    /// <summary>Retains independent binding precision and a source-owned native rotation track.</summary>
    /// <param name="precision">The actual sampling and pose precision.</param>
    /// <param name="rotation">The raw curve.</param>
    /// <param name="restW">The bind quaternion's scalar sign.</param>
    /// <returns>The unchanged source interpretation.</returns>
    private static SceneGranny2SrtCurve Create(SceneGranny2Precision precision, SceneGrannyCurve rotation,
        float restW = 1)
    {
        return new SceneGranny2SrtCurve(
            new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, 0, restW), Matrix4x4.Identity), null, rotation,
            null,
            SceneGranny2Precision.Pc53, precision, TestContext.Current.CancellationToken);
    }
}
