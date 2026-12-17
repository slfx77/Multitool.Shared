// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks Granny 2 EndLocalPose quaternion normalization independently of curve sampling and rest alignment.</summary>
public sealed class SceneGranny2PoseMathTests
{
    /// <summary>Stored accumulation inputs reproduce every recorded EndLocalPose quaternion bit in both precision modes.</summary>
    /// <param name="precision">The operation precision explicitly set by the native probe.</param>
    /// <param name="beforeBits">The four stored quaternion lanes immediately before EndLocalPose.</param>
    /// <param name="afterBits">The four independently recorded lanes immediately after EndLocalPose.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 0, 0, 1059061760, 1059061760 }, new[] { 0, 0, 1060439284, 1060439284 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 0, 0, 0, 1064514355 }, new[] { 0, 0, 0, 1065352874 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 0, 0, 0, 1065353216 }, new[] { 0, 0, 0, 1065353216 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { int.MinValue, 0, int.MinValue, 1065353216 }, new[] { int.MinValue, 0, int.MinValue, 1065353216 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { int.MinValue, 0, int.MinValue, -1082130432 }, new[] { int.MinValue, 0, int.MinValue, -1082130432 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 1036831949, 1045220557, 1050253722, 1053609165 },
        new[] { 1044051130, 1052439738, 1057765260, 1060828346 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 0, 0, 0, 1064492264 }, new[] { 0, 0, 0, 1065353216 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 0, 0, 0, 1064492265 }, new[] { 0, 0, 0, 1065352837 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 0, 0, 0, 1065762654 }, new[] { 0, 0, 0, 1065352885 })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[] { 0, 0, 0, 1065762655 }, new[] { 0, 0, 0, 1065353216 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 0, 0, 1059061760, 1059061760 }, new[] { 0, 0, 1060439283, 1060439283 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 0, 0, 0, 1064514355 }, new[] { 0, 0, 0, 1065352874 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 0, 0, 0, 1065353216 }, new[] { 0, 0, 0, 1065353216 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { int.MinValue, 0, int.MinValue, 1065353216 }, new[] { int.MinValue, 0, int.MinValue, 1065353216 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { int.MinValue, 0, int.MinValue, -1082130432 }, new[] { int.MinValue, 0, int.MinValue, -1082130432 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 1036831949, 1045220557, 1050253722, 1053609165 },
        new[] { 1044051130, 1052439738, 1057765260, 1060828346 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 0, 0, 0, 1064492264 }, new[] { 0, 0, 0, 1065353216 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 0, 0, 0, 1064492265 }, new[] { 0, 0, 0, 1065352837 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 0, 0, 0, 1065762654 }, new[] { 0, 0, 0, 1065352885 })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[] { 0, 0, 0, 1065762655 }, new[] { 0, 0, 0, 1065353216 })]
    public void AccumulatedRotationMatchesNativeBits(SceneGranny2Precision precision, int[] beforeBits, int[] afterBits)
    {
        // LcpNativePoseNormalization01/samples.json, normalization.samples, before/after.quaternionBits.
        // Granny 2.4.0.10 DLL SHA256 bf8352a753a7b769faa3fdd4b10ed1b95bf5de2b5432ff5c097a7d87bfb6fb33.
        // Unit-weight mode-zero accumulation; this checks EndLocalPose only, without curve or rest-frame conversion.
        var rotation = new Quaternion(BitConverter.Int32BitsToSingle(beforeBits[0]),
            BitConverter.Int32BitsToSingle(beforeBits[1]), BitConverter.Int32BitsToSingle(beforeBits[2]),
            BitConverter.Int32BitsToSingle(beforeBits[3]));
        var actual = SceneGranny2PoseMath.NormalizeAccumulatedRotation(rotation, precision,
            TestContext.Current.CancellationToken);
        Assert.Equal(afterBits, new[]
        {
            BitConverter.SingleToInt32Bits(actual.X), BitConverter.SingleToInt32Bits(actual.Y),
            BitConverter.SingleToInt32Bits(actual.Z), BitConverter.SingleToInt32Bits(actual.W)
        });
    }

    /// <summary>A nonfinite value in any quaternion lane is refused before normalization.</summary>
    /// <param name="precision">The explicit arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonfiniteQuaternionLanesAreRejected(SceneGranny2Precision precision)
    {
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(
            new Quaternion(float.NaN, 0, 0, 1), precision, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(
            new Quaternion(0, float.PositiveInfinity, 0, 1), precision, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(
            new Quaternion(0, 0, float.NegativeInfinity, 1), precision, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(
            new Quaternion(0, 0, 0, float.NaN), precision, TestContext.Current.CancellationToken));
    }

    /// <summary>A zero quaternion cannot acquire an invented identity or nonfinite normalized result.</summary>
    /// <param name="precision">The explicit arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ZeroQuaternionIsRejected(SceneGranny2Precision precision)
    {
        Assert.Throws<ArithmeticException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(
            default, precision, TestContext.Current.CancellationToken));
    }

    /// <summary>A finite identity input does not bypass explicit precision validation.</summary>
    [Fact]
    public void UnknownPrecisionIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(
            Quaternion.Identity, (SceneGranny2Precision)(-1), TestContext.Current.CancellationToken));
    }

    /// <summary>Preexisting cancellation prevents normalization even for an already unit-length input.</summary>
    [Fact]
    public void CancellationPreventsNormalization()
    {
        Assert.Throws<OperationCanceledException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(
            Quaternion.Identity, SceneGranny2Precision.Pc53, new CancellationToken(true)));
    }
}
