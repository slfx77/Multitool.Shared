// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the qualified four-weight skin policy with independent synthetic arithmetic cases.</summary>
public sealed class SceneGranny2SkinMathTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly int[] OrderedJoints = [0, 1, 2, 3];
    private static readonly byte[] SingleWeight = [255, 0, 0, 0];
    private static readonly byte[] FullWeights = [255, 255, 255, 255];
    private static readonly Matrix4x4[] IdentityPalette = [Matrix4x4.Identity];

    /// <summary>Byte conversion uses the native stored reciprocal; division by 255 differs by one bit here.</summary>
    /// <param name="weight">The raw source byte.</param>
    /// <param name="expectedBits">The independent rounded product bits.</param>
    [Theory]
    [InlineData(3, 0x3c40c0c2)]
    [InlineData(7, 0x3ce0e0e2)]
    public void ByteConversionUsesStoredReciprocal(byte weight, int expectedBits)
    {
        byte[] weights = [weight, 0, 0, 0];
        var token = TestContext.Current.CancellationToken;
        AssertBits(expectedBits, 0, 0, SceneGranny2SkinMath.TransformPosition(Vector3.UnitX,
            SameJoint, weights, IdentityPalette, token));
        AssertBits(expectedBits, 0, 0, SceneGranny2SkinMath.TransformDirection(Vector3.UnitX,
            SameJoint, weights, IdentityPalette, token));
    }

    /// <summary>Each adjacent pair rounds before combining, including a cancellation that defeats linear accumulation.</summary>
    /// <param name="last">The fourth contribution.</param>
    /// <param name="expected">The independently derived pair sum.</param>
    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(1f, 1f)]
    public void PairReductionPreservesCancellation(float last, float expected)
    {
        Matrix4x4[] palette =
        [
            ContributionMatrix(16777216), ContributionMatrix(1),
            ContributionMatrix(-16777216), ContributionMatrix(last)
        ];
        var token = TestContext.Current.CancellationToken;
        AssertBits(BitConverter.SingleToInt32Bits(expected), 0, 0,
            SceneGranny2SkinMath.TransformPosition(Vector3.Zero, OrderedJoints, FullWeights, palette, token));
        AssertBits(BitConverter.SingleToInt32Bits(expected), 0, 0,
            SceneGranny2SkinMath.TransformDirection(Vector3.UnitX, OrderedJoints, FullWeights, palette, token));
    }

    /// <summary>Reordering the authored slots changes cancellation and must not happen implicitly.</summary>
    [Fact]
    public void OrderedSlotsAreNotSortedOrMerged()
    {
        Matrix4x4[] palette =
        [
            ContributionMatrix(16777216), ContributionMatrix(1),
            ContributionMatrix(-16777216), ContributionMatrix(1)
        ];
        int[] reordered = [0, 2, 1, 3];
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(Vector3.UnitX, SceneGranny2SkinMath.TransformDirection(Vector3.UnitX,
            OrderedJoints, FullWeights, palette, token));
        Assert.Equal(new Vector3(2, 0, 0), SceneGranny2SkinMath.TransformDirection(Vector3.UnitX,
            reordered, FullWeights, palette, token));
    }

    /// <summary>Translation enters before the x product, so a halfway addition is rounded before cancellation.</summary>
    [Fact]
    public void PositionStartsWithTranslation()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = 16777216;
        matrix.M21 = -16777216;
        matrix.M31 = 1;
        matrix.M41 = 1;
        Matrix4x4[] palette = [matrix];
        var token = TestContext.Current.CancellationToken;
        // ((1 + 2^24) + -2^24) + 1 is 1; adding translation after the dot product would give 2.
        Assert.Equal(new Vector3(1, 1, 1), SceneGranny2SkinMath.TransformPosition(Vector3.One,
            SameJoint, SingleWeight, palette, token));
    }

    /// <summary>A product store discards a tiny residual that a fused multiply-add would retain.</summary>
    [Fact]
    public void MultiplicationCannotFuseWithTranslation()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = BitConverter.Int32BitsToSingle(0x3f7ffffe); // 1 - 2^-23.
        matrix.M41 = -1;
        Matrix4x4[] palette = [matrix];
        var position = new Vector3(BitConverter.Int32BitsToSingle(0x3f800001), 0, 0); // 1 + 2^-23.
        AssertBits(0, 0, 0, SceneGranny2SkinMath.TransformPosition(position, SameJoint,
            SingleWeight, palette, TestContext.Current.CancellationToken));
    }

    /// <summary>Repeated joints and a byte sum of 510 preserve amplitude; directions use the original upper block.</summary>
    [Fact]
    public void NonunitWeightSumsAndDirectionsAreNotNormalized()
    {
        var matrix = Matrix4x4.CreateScale(2, 3, 4);
        matrix.Translation = new Vector3(9, 10, 11);
        Matrix4x4[] palette = [matrix];
        byte[] weights = [255, 255, 0, 0];
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(new Vector3(22, 26, 30), SceneGranny2SkinMath.TransformPosition(Vector3.One,
            SameJoint, weights, palette, token));
        Assert.Equal(new Vector3(4, 6, 8), SceneGranny2SkinMath.TransformDirection(Vector3.One,
            SameJoint, weights, palette, token));
    }

    /// <summary>All-zero byte weights are preserved and produce a zero tuple without normalization.</summary>
    [Fact]
    public void ZeroWeightSumRemainsRepresentable()
    {
        byte[] weights = [0, 0, 0, 0];
        var token = TestContext.Current.CancellationToken;
        AssertBits(0, 0, 0, SceneGranny2SkinMath.TransformPosition(Vector3.One,
            SameJoint, weights, IdentityPalette, token));
        AssertBits(0, 0, 0, SceneGranny2SkinMath.TransformDirection(Vector3.One,
            SameJoint, weights, IdentityPalette, token));
    }

    /// <summary>Gradual underflow and the native all-negative-zero direction reduction keep their exact bits.</summary>
    [Fact]
    public void SubnormalsAndSignedZerosSurvive()
    {
        var token = TestContext.Current.CancellationToken;
        AssertBits(1, 0, 0, SceneGranny2SkinMath.TransformPosition(new Vector3(float.Epsilon, 0, 0),
            SameJoint, SingleWeight, IdentityPalette, token));
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        AssertBits(int.MinValue, int.MinValue, int.MinValue, SceneGranny2SkinMath.TransformDirection(
            new Vector3(negativeZero), SameJoint, FullWeights, IdentityPalette, token));
    }

    /// <summary>Both channels reject short and long input tuples instead of silently trimming slots.</summary>
    /// <param name="indexCount">The supplied index count.</param>
    /// <param name="weightCount">The supplied byte count.</param>
    [Theory]
    [InlineData(3, 4)]
    [InlineData(5, 4)]
    [InlineData(4, 3)]
    [InlineData(4, 5)]
    public void RequiresExactlyFourSlots(int indexCount, int weightCount)
    {
        var indices = new int[indexCount];
        var weights = new byte[weightCount];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinMath.TransformPosition(Vector3.One,
            indices, weights, IdentityPalette, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinMath.TransformDirection(Vector3.One,
            indices, weights, IdentityPalette, token));
    }

    /// <summary>Even a zero-weight slot must address a valid palette entry.</summary>
    /// <param name="invalidIndex">An index outside the single-entry palette.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ZeroWeightSlotsStillValidateIndices(int invalidIndex)
    {
        int[] indices = [0, 0, 0, invalidIndex];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SkinMath.TransformPosition(Vector3.One,
            indices, SingleWeight, IdentityPalette, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SkinMath.TransformDirection(Vector3.One,
            indices, SingleWeight, IdentityPalette, token));
    }

    /// <summary>Nonfinite input coordinates are rejected without allowing a zero weight to hide them.</summary>
    /// <param name="coordinate">The nonfinite coordinate.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void RejectsNonfiniteSource(float coordinate)
    {
        var source = new Vector3(coordinate, 0, 0);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinMath.TransformPosition(source,
            SameJoint, SingleWeight, IdentityPalette, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinMath.TransformDirection(source,
            SameJoint, SingleWeight, IdentityPalette, token));
    }

    /// <summary>A malformed referenced matrix is rejected even when its slot carries zero weight.</summary>
    /// <param name="nonfinite">Selects a nonfinite matrix instead of a finite non-affine one.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroWeightSlotsStillValidateMatrices(bool nonfinite)
    {
        var invalid = Matrix4x4.Identity;
        if (nonfinite)
        {
            invalid.M11 = float.NaN;
        }
        else
        {
            invalid.M44 = 0;
        }

        Matrix4x4[] palette = [Matrix4x4.Identity, invalid];
        int[] indices = [0, 0, 0, 1];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinMath.TransformPosition(Vector3.One,
            indices, SingleWeight, palette, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinMath.TransformDirection(Vector3.One,
            indices, SingleWeight, palette, token));
    }

    /// <summary>Required overflowing operations are not skipped merely because their contribution weight is zero.</summary>
    [Fact]
    public void ZeroWeightSlotsStillRejectNonfiniteArithmetic()
    {
        Matrix4x4[] palette = [Matrix4x4.Identity, Matrix4x4.CreateScale(float.MaxValue)];
        int[] indices = [0, 1, 0, 0];
        var source = new Vector3(2, 0, 0);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinMath.TransformPosition(source,
            indices, SingleWeight, palette, token));
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinMath.TransformDirection(source,
            indices, SingleWeight, palette, token));
    }

    /// <summary>Cancellation is observed before even invalid input spans can publish or perform arithmetic.</summary>
    [Fact]
    public void CancellationPrecedesValidation()
    {
        var token = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => SceneGranny2SkinMath.TransformPosition(Vector3.One,
            [], [], [], token));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2SkinMath.TransformDirection(Vector3.One,
            [], [], [], token));
    }

    /// <summary>Creates a simple affine matrix whose x direction and origin have the specified x coordinate.</summary>
    /// <param name="value">The authored x scale and translation.</param>
    /// <returns>The independently specified matrix.</returns>
    private static Matrix4x4 ContributionMatrix(float value)
    {
        var result = Matrix4x4.Identity;
        result.M11 = value;
        result.M41 = value;
        return result;
    }

    /// <summary>Checks all output lane bits, including signed zero, without using a second implementation.</summary>
    /// <param name="x">Expected x bits.</param>
    /// <param name="y">Expected y bits.</param>
    /// <param name="z">Expected z bits.</param>
    /// <param name="actual">The completed result.</param>
    private static void AssertBits(int x, int y, int z, Vector3 actual)
    {
        Assert.Equal(x, BitConverter.SingleToInt32Bits(actual.X));
        Assert.Equal(y, BitConverter.SingleToInt32Bits(actual.Y));
        Assert.Equal(z, BitConverter.SingleToInt32Bits(actual.Z));
    }
}
