// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Xunit;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Pins the matrix-product reduction that Blender armature execution actually reaches.</summary>
public sealed class BlendArmatureDestinationArithmeticTests
{
    /// <summary>Cancellation-sensitive terms keep the measured SSE pair reduction, not an ordered accumulation.</summary>
    /// <remarks>
    ///     An ordered sum from zero would return 1 in the first lane; Blender's float4x4 operator* and
    ///     mul_m4_m4m4 both pair the first two and last two products, so that lane cancels to 0.
    /// </remarks>
    [Fact]
    public void ModifierProductUsesTheMeasuredPairReduction()
    {
        var token = TestContext.Current.CancellationToken;
        var left = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(100_000_000, 1, -100_000_000, 1,
            0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        var right = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(1, 0, 0, 0,
            1, 1, 0, 0, 1, 0, 1, 0, 1, 0, 0, 1));

        var paired = BlendArmatureDestinationArithmetic.Product(left, right, token);

        Assert.Equal(0, paired.Components[0].Low);
        Assert.Equal(0, paired.Components[0].High);
        Assert.Equal(1, paired.Components[3].Low);
        Assert.Equal(1, paired.Components[3].High);
        Assert.Throws<OperationCanceledException>(() =>
            BlendArmatureDestinationArithmetic.Product(left, right, new CancellationToken(true)));
    }

    /// <summary>A real product just below the smallest normal admits the flushed zero although it rounds to that normal.</summary>
    /// <param name="left">First stored operand bits.</param>
    /// <param name="right">Second stored operand bits.</param>
    /// <remarks>
    ///     Measured on x86: both products store 0x00800000 with gradual underflow and 0 with flush-to-zero. The
    ///     second lies strictly inside the band that predates exact arithmetic; the first is its exact tie.
    /// </remarks>
    [Theory]
    [InlineData(0x3F7FFFFFu, 0x00800000u)]
    [InlineData(0x3F7FF448u, 0x008005DCu)]
    public void TinyExactProductsAdmitTheFlushedZero(uint left, uint right)
    {
        var product = A.Store(A.Multiply(B.Exact(BitConverter.UInt32BitsToSingle(left)),
            B.Exact(BitConverter.UInt32BitsToSingle(right))));

        Assert.True(product.Low <= 0);
        Assert.Equal(BitConverter.UInt32BitsToSingle(0x00800000u), product.High);
    }

    /// <summary>A determinant that flush-to-zero hardware sees as zero keeps the predicate refusal.</summary>
    [Fact]
    public void FlushedDeterminantProductKeepsThePredicateRefusal()
    {
        var matrix = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(BitConverter.UInt32BitsToSingle(0x3F7FFFFFu), 0, 0, 0,
            0, 1, 0, 0, 0, 0, BitConverter.UInt32BitsToSingle(0x00800000u), 0, 0, 0, 0, 1));

        Assert.Throws<NotSupportedException>(() =>
            BlendMatrixInverseBounds.Enclose(matrix, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() => BlendMatrixInverseBounds.Enclose(matrix,
            BlendInverseReciprocalSchedule.Division,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Exact singleton ties store the one nearest-even hardware value instead of two neighbors.</summary>
    /// <remarks>
    ///     1 + 2^-24 and (1 + 2^-23) * 1.5 are exact Float32 ties. Outward interval operators widen them by a
    ///     binary64 step, so a plain store keeps both neighbors although Float32 hardware returns the even one.
    /// </remarks>
    [Fact]
    public void ExactSingletonTiesStoreTheNearestEvenHardwareValue()
    {
        var one = B.Exact(1f);
        var half = B.Exact(MathF.ScaleB(1f, -24));
        var odd = B.Exact(MathF.BitIncrement(1f));
        var sum = A.Store(A.Sum(one, half));
        var product = A.Store(A.Multiply(odd, B.Exact(1.5f)));
        var hardwareSum = 1f + MathF.ScaleB(1f, -24);
        var hardwareProduct = MathF.BitIncrement(1f) * 1.5f;

        Assert.Equal(hardwareSum, sum.Low);
        Assert.Equal(hardwareSum, sum.High);
        Assert.Equal(hardwareProduct, product.Low);
        Assert.Equal(hardwareProduct, product.High);
        Assert.True(A.Store(one + half).High > A.Store(one + half).Low);
        Assert.True(A.Store(odd * B.Exact(1.5f)).High > A.Store(odd * B.Exact(1.5f)).Low);
        var difference = A.Difference(B.Exact(3), B.Exact(1f));
        Assert.Equal(2, difference.Low);
        Assert.Equal(2, difference.High);
        var inexact = A.Sum(B.Exact(1e30), B.Exact(1e-30));
        Assert.True(inexact.Low < 1e30 && inexact.High > 1e30);
        var interval = A.Multiply(B.FromBounds(1, 2), B.Exact(3));
        Assert.True(interval.Low < 3 && interval.High > 6);
        var tiny = A.Multiply(B.Exact(1e-200), B.Exact(1e-200));
        Assert.True(tiny.Low < tiny.High);
        var zero = A.Multiply(B.Exact(0), B.Exact(-7));
        Assert.Equal(0, zero.Low);
        Assert.Equal(0, zero.High);
    }
}
