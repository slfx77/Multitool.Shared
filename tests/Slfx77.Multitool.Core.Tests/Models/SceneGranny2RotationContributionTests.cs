// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the first unit-weight contribution before the independent Granny 2 final normalization.</summary>
public sealed class SceneGranny2RotationContributionTests
{
    private static readonly SceneGranny2Precision[] Precisions =
        [SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53];

    /// <summary>Endpoint opposition takes priority over fixed rest alignment, including equality and absent-curve identity.</summary>
    /// <param name="lastW">The last control's scalar component; the first control is identity.</param>
    /// <param name="restW">The target rest quaternion's scalar component.</param>
    /// <param name="expected">The source binding's sign mode.</param>
    [Theory]
    [InlineData(-1, 1, SceneGranny2QuaternionMode.RestRelative)]
    [InlineData(-1, -1, SceneGranny2QuaternionMode.RestRelative)]
    [InlineData(1, -1, SceneGranny2QuaternionMode.Negate)]
    [InlineData(1, 1, SceneGranny2QuaternionMode.Keep)]
    [InlineData(0, 0, SceneGranny2QuaternionMode.Keep)]
    public void BindingSelectsFromOriginalEndpoints(float lastW, float restW, SceneGranny2QuaternionMode expected)
    {
        foreach (var precision in Precisions)
        {
            Assert.Equal(expected, SceneGranny2PoseMath.SelectQuaternionMode(Quaternion.Identity,
                new Quaternion(0, 0, 0, lastW), new Quaternion(0, 0, 0, restW), precision,
                TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Binding uses its own z, y, w, x reduction, distinct from the later contribution's w, z, y, x order.</summary>
    /// <param name="precision">The precision at binding creation.</param>
    /// <param name="expected">The original endpoint test's result.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, SceneGranny2QuaternionMode.RestRelative)]
    [InlineData(SceneGranny2Precision.Pc53, SceneGranny2QuaternionMode.Keep)]
    public void BindingDotRetainsItsOwnOrder(SceneGranny2Precision precision, SceneGranny2QuaternionMode expected)
    {
        var first = new Quaternion(1, 1, 1, 1);
        var last = new Quaternion(-MathF.ScaleB(1, -26), MathF.ScaleB(1, -25), 1, -1);
        Assert.Equal(expected, SceneGranny2PoseMath.SelectQuaternionMode(first, last, first, precision,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Each explicit source mode retains amplitude and signed zero while selecting the required hemisphere.</summary>
    /// <param name="mode">The retained native mode.</param>
    /// <param name="restW">The rest quaternion's scalar component.</param>
    /// <param name="negate">Whether the finite unit-weight contribution must reverse every sign.</param>
    [Theory]
    [InlineData(SceneGranny2QuaternionMode.Keep, -1, false)]
    [InlineData(SceneGranny2QuaternionMode.Negate, 1, true)]
    [InlineData(SceneGranny2QuaternionMode.RestRelative, -1, true)]
    [InlineData(SceneGranny2QuaternionMode.RestRelative, 1, false)]
    [InlineData(SceneGranny2QuaternionMode.RestRelative, 0, false)]
    public void ExplicitModePreservesAmplitudeAndSignedZeros(SceneGranny2QuaternionMode mode, float restW, bool negate)
    {
        var sample = new Quaternion(BitConverter.Int32BitsToSingle(int.MinValue), 0, .625f, .625f);
        var rest = new Quaternion(0, 0, 0, restW);
        foreach (var precision in Precisions)
        {
            var actual = SceneGranny2PoseMath.AccumulateSingleRotation(sample, rest, mode, precision,
                TestContext.Current.CancellationToken);
            Assert.Equal(negate ? 0 : int.MinValue, BitConverter.SingleToInt32Bits(actual.X));
            Assert.Equal(negate ? int.MinValue : 0, BitConverter.SingleToInt32Bits(actual.Y));
            Assert.Equal(negate ? -.625f : .625f, actual.Z);
            Assert.Equal(negate ? -.625f : .625f, actual.W);
        }
    }

    /// <summary>The ordered dot's precision determines a sign near cancellation, without an intermediate Float32 store.</summary>
    /// <param name="precision">The explicit source precision.</param>
    /// <param name="expectedW">The expected contribution's scalar lane.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, -1)]
    [InlineData(SceneGranny2Precision.Pc53, 1)]
    public void OrderedDotRetainsSelectedPrecision(SceneGranny2Precision precision, float expectedW)
    {
        // ((1 + 2^-25) - 1) - 2^-26 is positive in PC53 and negative in PC24.
        var sample = new Quaternion(1, 1, 1, 1);
        var rest = new Quaternion(-MathF.ScaleB(1, -26), -1, MathF.ScaleB(1, -25), 1);
        var actual = SceneGranny2PoseMath.AccumulateSingleRotation(sample, rest,
            SceneGranny2QuaternionMode.RestRelative, precision, TestContext.Current.CancellationToken);
        Assert.Equal(new Quaternion(expectedW, expectedW, expectedW, expectedW), actual);
    }

    /// <summary>The contribution stage preserves a zero sample; only final normalization rejects its zero norm.</summary>
    [Fact]
    public void ZeroSampleIsNotNormalizedOrReplaced()
    {
        var actual = SceneGranny2PoseMath.AccumulateSingleRotation(default, Quaternion.Identity,
            SceneGranny2QuaternionMode.RestRelative, SceneGranny2Precision.Pc53, TestContext.Current.CancellationToken);
        Assert.Equal(default, actual);
    }

    /// <summary>Invalid source fields and enum values are rejected before publishing a contribution.</summary>
    [Fact]
    public void InvalidInputsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.AccumulateSingleRotation(
            new Quaternion(float.NaN, 0, 0, 1), Quaternion.Identity,
            SceneGranny2QuaternionMode.Keep, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.AccumulateSingleRotation(
            Quaternion.Identity, new Quaternion(0, float.PositiveInfinity, 0, 1),
            SceneGranny2QuaternionMode.Keep, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2PoseMath.AccumulateSingleRotation(
            Quaternion.Identity, Quaternion.Identity, (SceneGranny2QuaternionMode)3, SceneGranny2Precision.Pc53,
            token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2PoseMath.AccumulateSingleRotation(
            Quaternion.Identity, Quaternion.Identity, SceneGranny2QuaternionMode.Keep, (SceneGranny2Precision)(-1),
            token));
    }

    /// <summary>Even an early endpoint decision must validate the whole retained binding and its precision.</summary>
    [Fact]
    public void InvalidBindingInputsAreRejected()
    {
        var invalid = new Quaternion(0, 0, float.NaN, 1);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.SelectQuaternionMode(
            invalid, Quaternion.Identity, Quaternion.Identity, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.SelectQuaternionMode(
            Quaternion.Identity, invalid, Quaternion.Identity, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.SelectQuaternionMode(
            Quaternion.Identity, -Quaternion.Identity, invalid, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2PoseMath.SelectQuaternionMode(
            Quaternion.Identity, Quaternion.Identity, Quaternion.Identity, (SceneGranny2Precision)(-1), token));
    }

    /// <summary>Cancellation is observed even when the sign mode would simply keep the existing components.</summary>
    [Fact]
    public void CancellationPreventsContribution()
    {
        Assert.Throws<OperationCanceledException>(() => SceneGranny2PoseMath.SelectQuaternionMode(
            Quaternion.Identity, Quaternion.Identity, Quaternion.Identity,
            SceneGranny2Precision.Pc53, new CancellationToken(true)));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2PoseMath.AccumulateSingleRotation(
            Quaternion.Identity, Quaternion.Identity, SceneGranny2QuaternionMode.Keep,
            SceneGranny2Precision.Pc53, new CancellationToken(true)));
    }
}
