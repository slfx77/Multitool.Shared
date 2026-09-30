// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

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
        var reflection = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-1, 1, 1)));
        var result = SceneHierarchyArithmetic.FloatProduct(reference, reflection);
        Assert.InRange(result[0].Error, 0, 1e-30);
        Assert.InRange(result[5].Error, 0, 1e-30);
        AssertEnclosed(-matrix.M11, result[0]);
        AssertEnclosed(matrix.M22, result[5]);
        AssertEnclosed(matrix.M33, result[10]);
        AssertEnclosed(0, result[10]);
        Assert.Equal(0d, result[1].Error);
    }

    /// <summary>Every sequential ordering and fused accumulation encloses cancellation, including flushes before the last nonzero sum.</summary>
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
        for (var second = 0; second < 4; second++)
        for (var third = 0; third < 4; third++)
        {
            if (first == second || first == third || second == third) continue;
            int[] order = [first, second, third, 6 - first - second - third];
            foreach (var flush in new[] { false, true })
            {
                AssertEnclosed(Dot(left, right, order, flush, false), result);
                AssertEnclosed(Dot(left, right, order, flush, true), result);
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

    /// <summary>Executes one actual binary32 schedule with optional input/output subnormal flushing.</summary>
    /// <param name="left">Four left operands.</param><param name="right">Four right operands.</param>
    /// <param name="order">The tested permutation.</param><param name="flush">Whether to simulate DAZ and FTZ.</param>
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
    /// <param name="value">The binary32 operand or result.</param><param name="enabled">Whether flushing is active.</param>
    /// <returns>The unchanged normal value or zero for a flushed subnormal.</returns>
    private static float Flush(float value, bool enabled) => enabled && Math.Abs(value) < MinimumNormal ? 0 : value;

    /// <summary>Checks an actual operation result against the independently derived reference interval and error.</summary>
    /// <param name="actual">The executed binary32 value.</param><param name="proof">Complete analytic enclosure.</param>
    private static void AssertEnclosed(float actual, SceneScalarTaylorNode proof) =>
        Assert.InRange((double)actual, Math.BitDecrement(proof.Value.Low - proof.Error),
            Math.BitIncrement(proof.Value.High + proof.Error));
}
