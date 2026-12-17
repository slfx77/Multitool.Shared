// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks structural dot-product arithmetic against real Float32 associations, fused operations and flushing.</summary>
public sealed class SceneHierarchySparseArithmeticTests
{
    private const float MinimumNormal = 1.17549435E-38f;

    /// <summary>Identity and reflection avoid normal rounding charges while still enclosing optional subnormal flushing.</summary>
    [Fact]
    public void SignedUnitCopiesRetainOnlyPossibleFlushing()
    {
        var matrix = Matrix4x4.Identity with { M11 = .1234567f, M22 = -13.25f, M33 = float.Epsilon, M41 = 12 };
        var reference = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(matrix));
        var reflection =
            SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-1, 1, 1)));
        var result = SceneHierarchyArithmetic.FloatProduct(reference, reflection);
        Assert.InRange(result[0].Error, 0, 1e-30);
        Assert.InRange(result[5].Error, 0, 1e-30);
        AssertEnclosed(-matrix.M11, result[0]);
        AssertEnclosed(matrix.M22, result[5]);
        AssertEnclosed(matrix.M33, result[10]);
        AssertEnclosed(0, result[10]);
        Assert.Equal(0d, result[1].Error);
    }

    /// <summary>
    ///     Every sequential ordering and fused accumulation encloses cancellation, including flushes before the last
    ///     nonzero sum.
    /// </summary>
    /// <param name="small">Chooses the near-underflow rather than ordinary cancellation case.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SparseCancellationCoversAssociationsAndFusedSchedules(bool small)
    {
        var a = small ? MinimumNormal : .1234567f;
        var b = small ? -MathF.BitDecrement(MinimumNormal) : -.1234566f;
        float[] left = [a, b, 0, 0];
        float[] right = [1, 1, 5, -7];
        var local = Matrix4x4.Identity with { M11 = a, M12 = b, M13 = 0 };
        var parent = Matrix4x4.Identity with { M11 = 1, M21 = 1, M31 = 5, M41 = -7 };
        var result = SceneHierarchyArithmetic.FloatProduct(
            SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(local)),
            SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(parent)))[0];
        for (var first = 0; first < 4; first++)
        {
            for (var second = 0; second < 4; second++)
            {
                for (var third = 0; third < 4; third++)
                {
                    if (first == second || first == third || second == third)
                    {
                        continue;
                    }

                    int[] order = [first, second, third, 6 - first - second - third];
                    foreach (var flush in new[] { false, true })
                    {
                        AssertEnclosed(Dot(left, right, order, flush, false), result);
                        AssertEnclosed(Dot(left, right, order, flush, true), result);
                    }
                }
            }
        }
    }

    /// <summary>A zero or unit reference with inherited error remains a potentially nonconstant arithmetic operand.</summary>
    [Fact]
    public void InheritedErrorPreventsStructuralShortcuts()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var errors = new double[16];
        errors[0] = .125;
        errors[1] = .25;
        var result = SceneHierarchyArithmetic.FloatProduct(SceneHierarchyArithmetic.Nodes(identity, errors),
            SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 3, 1))));
        AssertEnclosed(2.25f, result[0]);
        AssertEnclosed(.75f, result[1]);
        Assert.True(result[0].Error >= .25);
        Assert.True(result[1].Error >= .75);
    }

    /// <summary>
    ///     Repeated identity edges retain their actual Float32 constants despite outward reference width and flush
    ///     bounds.
    /// </summary>
    [Fact]
    public void CopiedIdentityConstantsRemainAvailableToLaterNonunitProducts()
    {
        var identity = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity));
        var parent = identity;
        for (var edge = 0; edge < 16; edge++)
        {
            parent = SceneHierarchyArithmetic.FloatProduct(identity, parent);
        }

        var matrix = Matrix4x4.Identity with { M11 = .1234567f, M22 = -13.25f, M33 = float.Epsilon, M41 = 12 };
        var result = SceneHierarchyArithmetic.FloatProduct(
            SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(matrix)), parent);
        Assert.InRange(result[0].Error, 0, 1e-30);
        Assert.InRange(result[5].Error, 0, 1e-30);
        AssertEnclosed(matrix.M11, result[0]);
        AssertEnclosed(matrix.M22, result[5]);
        AssertEnclosed(matrix.M33, result[10]);
        AssertEnclosed(0, result[10]);
    }

    /// <summary>A sole runtime zero does not erase a distinct ideal reference or its derivative evidence.</summary>
    [Fact]
    public void RuntimeZeroPreservesNonzeroReferenceAndChargesItsDistance()
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        var center = Math.ScaleB(1d, -151);
        local[0] = new Scalar(Bound.Exact(center), Bound.Exact(7), Bound.Exact(-9), center);
        var original = SceneHierarchyArithmetic.ExactProduct(local, parent)[0];
        var result = SceneHierarchyArithmetic.FloatProduct(local, parent)[0];
        Assert.Equal(original.Value.Low, result.Value.Low);
        Assert.Equal(original.Value.High, result.Value.High);
        Assert.Equal(original.First.Low, result.First.Low);
        Assert.Equal(original.First.High, result.First.High);
        Assert.Equal(original.Second.Low, result.Second.Low);
        Assert.Equal(original.Second.High, result.Second.High);
        Assert.Equal(original.Value.Magnitude(), result.Error);
        Assert.True(result.Value.Low > 0);
        AssertEnclosed(0, result);
    }

    /// <summary>A singleton runtime unit permits an exact copy, while an admitted adjacent value remains distinct.</summary>
    /// <param name="sign">The positive or negative unit neighborhood.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void SingletonUnitProofNarrowsUnreachableErrorAndRejectsAdjacentValues(float sign)
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        local[0] = Scalar.Constant(.1234567f);
        var radius = Math.ScaleB(1d, -27);
        parent[0] = new Scalar(Bound.Exact(sign), Bound.Exact(0), Bound.Exact(0), radius);
        var reference = SceneHierarchyArithmetic.ExactProduct(local, parent)[0];
        var narrowed = SceneHierarchyArithmetic.FloatProduct(local, parent)[0];
        AssertEnclosed(.1234567f * sign, narrowed);
        Assert.Equal(reference.Value, narrowed.Value);
        Assert.Equal(reference.First, narrowed.First);
        Assert.Equal(reference.Second, narrowed.Second);
        // The interval admits only the exact stored unit, so this radius cannot change the copied value.
        Assert.InRange(narrowed.Error, 0, 1e-30);

        var adjacent = sign > 0 ? MathF.BitIncrement(sign) : MathF.BitDecrement(sign);
        var distance = Math.Abs((double)adjacent - sign);
        parent[0] = new Scalar(Bound.Exact(sign), Bound.Exact(0), Bound.Exact(0), distance);
        var widened = SceneHierarchyArithmetic.FloatProduct(local, parent)[0];
        AssertEnclosed(.1234567f * sign, widened);
        AssertEnclosed(.1234567f * adjacent, widened);
        Assert.True(widened.Error > distance * .1234567f);
    }

    /// <summary>A runtime interval containing the smallest nonzero Float32 value cannot be treated as constant zero.</summary>
    [Fact]
    public void AdjacentSubnormalPreventsZeroCollapse()
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        local[0] = new Scalar(Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Math.ScaleB(1d, -149));
        parent[0] = Scalar.Constant(2);
        var result = SceneHierarchyArithmetic.FloatProduct(local, parent)[0];
        AssertEnclosed(2 * float.Epsilon, result);
        AssertEnclosed(-2 * float.Epsilon, result);
        AssertEnclosed(0, result);
        Assert.True(result.Error >= 2d * float.Epsilon);
    }

    /// <summary>All permutations, sequential/fused reductions and balanced trees retain cancellation and flushing behavior.</summary>
    /// <param name="small">Whether terms straddle normal/subnormal boundaries.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FourProductGroupingBoundCoversIndependentExecution(bool small)
    {
        float[] left = small
            ? [MinimumNormal, -MathF.BitDecrement(MinimumNormal), float.Epsilon, 1]
            : [100_000_000, -100_000_000, .5f, 1];
        float[] right = [1, 1, 1, small ? 2 * float.Epsilon : .1234567f];
        var local = Matrix4x4.Identity with { M41 = left[0], M42 = left[1], M43 = left[2] };
        var parent = Matrix4x4.Identity with { M11 = right[0], M21 = right[1], M31 = right[2], M41 = right[3] };
        var proof = SceneHierarchyArithmetic.FloatProduct(
            SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(local)),
            SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(parent)))[12];
        if (!small)
        {
            Assert.InRange(proof.Error, 0, 24);
        }

        for (var first = 0; first < 4; first++)
        {
            for (var second = 0; second < 4; second++)
            {
                for (var third = 0; third < 4; third++)
                {
                    if (first == second || first == third || second == third)
                    {
                        continue;
                    }

                    int[] order = [first, second, third, 6 - first - second - third];
                    foreach (var flush in new[] { false, true })
                    {
                        AssertEnclosed(Dot(left, right, order, flush, false), proof);
                        AssertEnclosed(Dot(left, right, order, flush, true), proof);
                        AssertEnclosed(BalancedDot(left, right, order, flush, false), proof);
                        AssertEnclosed(BalancedDot(left, right, order, flush, true), proof);
                    }
                }
            }
        }
    }

    /// <summary>New dot-rounding bounds leave the common ideal reference and inherited input deviations intact.</summary>
    [Fact]
    public void GroupingRefinementRetainsReferenceAndInheritedInputErrors()
    {
        var local = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(
            Matrix4x4.CreateTranslation(1.25f, -.5f, .75f)));
        var parent = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(
            Matrix4x4.Identity with { M11 = .7f, M21 = -.3f, M31 = .4f, M41 = .1f }));
        local[12] = new Scalar(local[12].Value, Bound.Exact(2), Bound.Exact(-3), .125);
        parent[4] = new Scalar(parent[4].Value, Bound.Exact(-1), Bound.Exact(4), .0625);
        var reference = SceneHierarchyArithmetic.ExactProduct(local, parent)[12];
        var result = SceneHierarchyArithmetic.FloatProduct(local, parent)[12];
        Assert.Equal(reference.Value, result.Value);
        Assert.Equal(reference.First, result.First);
        Assert.Equal(reference.Second, result.Second);
        Assert.True(result.Error >= reference.Error);
        foreach (var shift in new[] { -1, 0, 1 })
        {
            float[] a = [1.25f + shift * .125f, -.5f, .75f, 1];
            float[] b = [.7f, -.3f + shift * .0625f, .4f, .1f];
            AssertEnclosed(Dot(a, b, [0, 1, 2, 3], false, false), result);
            AssertEnclosed(Dot(a, b, [2, 0, 3, 1], false, true), result);
        }
    }

    /// <summary>A possibly overflowing legal grouping is still refused even if another grouping could cancel its terms.</summary>
    [Fact]
    public void GroupingRefinementCannotHideIntermediateOverflow()
    {
        var local = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(
            Matrix4x4.CreateTranslation(float.MaxValue, float.MaxValue, -float.MaxValue)));
        var parent = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(
            Matrix4x4.Identity with { M11 = 1, M21 = 1, M31 = 1 }));
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.FloatProduct(local, parent));
    }

    /// <summary>Executes two independently rounded pair sums followed by their rounded sum.</summary>
    /// <param name="left">Four actual Float32 left operands.</param>
    /// <param name="right">Corresponding right operands.</param>
    /// <param name="order">The tested permutation.</param>
    /// <param name="flush">Whether inputs/results flush subnormals.</param>
    /// <param name="fused">Whether each pair uses an FMA for its second product.</param>
    /// <returns>The independently computed actual Float32 result.</returns>
    private static float BalancedDot(float[] left, float[] right, int[] order, bool flush, bool fused)
    {
        var first = Dot(left, right, order[..2], flush, fused);
        var last = Dot(left, right, order[2..], flush, fused);
        return Flush(Flush(first, flush) + Flush(last, flush), flush);
    }

    /// <summary>Executes one actual binary32 schedule with optional input/output subnormal flushing.</summary>
    /// <param name="left">Four left operands.</param>
    /// <param name="right">Four right operands.</param>
    /// <param name="order">The tested permutation.</param>
    /// <param name="flush">Whether to simulate DAZ and FTZ.</param>
    /// <param name="fused">Whether each product and accumulation use one fused operation.</param>
    /// <returns>The actual computed Float32 dot product.</returns>
    private static float Dot(float[] left, float[] right, int[] order, bool flush, bool fused)
    {
        var value = 0f;
        foreach (var lane in order)
        {
            var a = Flush(left[lane], flush);
            var b = Flush(right[lane], flush);
            value = fused
                ? Flush(MathF.FusedMultiplyAdd(a, b, Flush(value, flush)), flush)
                : Flush(Flush(value, flush) + Flush(a * b, flush), flush);
        }

        return value;
    }

    /// <summary>Simulates numeric subnormal flushing; signed-zero bits are outside the displacement contract.</summary>
    /// <param name="value">The binary32 operand or result.</param>
    /// <param name="enabled">Whether flushing is active.</param>
    /// <returns>The unchanged normal value or zero for a flushed subnormal.</returns>
    private static float Flush(float value, bool enabled)
    {
        return enabled && Math.Abs(value) < MinimumNormal ? 0 : value;
    }

    /// <summary>Checks an actual operation result against the independently derived reference interval and error.</summary>
    /// <param name="actual">The executed binary32 value.</param>
    /// <param name="proof">Complete analytic enclosure.</param>
    private static void AssertEnclosed(float actual, Scalar proof)
    {
        Assert.InRange(actual, Math.BitDecrement(proof.Value.Low - proof.Error),
            Math.BitIncrement(proof.Value.High + proof.Error));
    }
}
