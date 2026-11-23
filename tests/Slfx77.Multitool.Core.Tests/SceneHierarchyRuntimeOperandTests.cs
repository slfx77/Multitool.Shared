// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks arithmetic refinement from actual operand images without changing the original Taylor reference.</summary>
public sealed class SceneHierarchyRuntimeOperandTests
{
    /// <summary>
    ///     Narrow actual operands reduce only arithmetic allowance while nonzero inherited errors and reference
    ///     derivatives survive.
    /// </summary>
    [Fact]
    public void NarrowRuntimeOperandsTightenArithmeticAroundLooseMovingReferences()
    {
        var (local, parent) = References();
        var originalLocal = local.ToArray();
        var originalParent = parent.ToArray();
        var localImage = RuntimeImage(2, -.0005f, .0005f);
        var parentImage = RuntimeImage(.25f, -.001f, .001f);
        var generic = SceneHierarchyArithmetic.FloatProduct(local, parent);
        var inherited = SceneHierarchyArithmetic.ExactProduct(local, parent);
        var refined = SceneHierarchyArithmetic.FloatProduct(local, parent, localImage, parentImage, out var runtime);
        Assert.True(refined[0].Error < generic[0].Error);
        Assert.True(refined[0].Error >= inherited[0].Error);
        Assert.True(inherited[0].Error > 0);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(generic[lane].Value, refined[lane].Value);
            Assert.Equal(generic[lane].First, refined[lane].First);
            Assert.Equal(generic[lane].Second, refined[lane].Second);
        }

        var ideal = Matrix4x4.CreateTranslation(2, 0, 0) * Matrix4x4.CreateTranslation(.25f, 0, 0);
        for (var sample = 0; sample < 3; sample++)
        {
            var first = Matrix4x4.CreateTranslation(2, 0, 0) with { M11 = 1 + (sample - 1) * .0005f };
            var second = Matrix4x4.CreateTranslation(.25f, 0, 0) with { M11 = 1 + (1 - sample) * .001f };
            Matrix4x4[] schedules = [first * second, ScalarProduct(first, second), FusedProduct(first, second)];
            foreach (var actual in schedules)
            {
                for (var lane = 0; lane < 16; lane++)
                {
                    var value = actual[lane / 4, lane % 4];
                    Assert.InRange(value, runtime.Components[lane].Low, runtime.Components[lane].High);
                    Assert.True(Math.Abs((double)value - ideal[lane / 4, lane % 4]) <= refined[lane].Error);
                }
            }
        }

        Assert.Equal(originalLocal, local);
        Assert.Equal(originalParent, parent);
    }

    /// <summary>Disjoint actual images retain the symmetric fallback and cannot bypass original product overflow checks.</summary>
    [Fact]
    public void InvalidOptionalImagesPreserveFallbackAndOriginalFiniteAdmission()
    {
        var (local, parent) = References();
        var broadLocal = SceneHierarchyArithmetic.RuntimeEnvelope(local);
        var broadParent = SceneHierarchyArithmetic.RuntimeEnvelope(parent);
        var expected =
            SceneHierarchyArithmetic.FloatProduct(local, parent, broadLocal, broadParent, out var broadResult);
        var unrelated = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1000, 0, 0));
        var fallback =
            SceneHierarchyArithmetic.FloatProduct(local, parent, unrelated, unrelated, out var fallbackResult);
        Assert.Equal(expected, fallback);
        Assert.Equal(broadResult.Components, fallbackResult.Components);
        local[0] = new Scalar(B.Exact(float.MaxValue), B.Exact(0), B.Exact(0), 0);
        parent[0] = new Scalar(B.Exact(2), B.Exact(0), B.Exact(0), 0);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.FloatProduct(local, parent));
        Assert.Throws<NotSupportedException>(() =>
            SceneHierarchyArithmetic.FloatProduct(local, parent, identity, identity, out _));
    }

    /// <summary>Builds deliberately loose moving reference envelopes and independent nonzero inherited error budgets.</summary>
    /// <returns>Original scalar references whose center-time matrices have unit X scale and retained translations.</returns>
    private static (Scalar[] Local, Scalar[] Parent) References()
    {
        var local = SceneHierarchyArithmetic.Nodes(
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(2, 0, 0)));
        var parent =
            SceneHierarchyArithmetic.Nodes(
                SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(.25f, 0, 0)));
        // Actual sampled references are near one. These intentionally loose value envelopes remain truthful
        // while their nonzero derivatives and inherited errors must not be replaced by the runtime image.
        local[0] = new Scalar(B.FromBounds(-100, 100), B.Exact(.125), B.Exact(-.25), .001);
        parent[0] = new Scalar(B.FromBounds(-100, 100), B.Exact(-.25), B.Exact(.125), .002);
        return (local, parent);
    }

    /// <summary>Retains a small actual scale range independently from the broad original reference and error fields.</summary>
    /// <param name="translation">The exact X translation.</param>
    /// <param name="minimumDelta">Minimum stored X-scale offset from one.</param>
    /// <param name="maximumDelta">Maximum stored X-scale offset from one.</param>
    /// <returns>The actual affine operand image.</returns>
    private static SceneAffineMatrixEnvelope RuntimeImage(float translation, float minimumDelta, float maximumDelta)
    {
        var components = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(translation, 0, 0)).Components
            .ToArray();
        components[0] = B.FromBounds(1 + minimumDelta, 1 + maximumDelta);
        return new SceneAffineMatrixEnvelope(components);
    }

    /// <summary>Executes explicit four-product Float32 matrix dots in forward addition order.</summary>
    /// <param name="left">The actual left operand.</param>
    /// <param name="right">The actual right operand.</param>
    /// <returns>The independently stored matrix product.</returns>
    private static Matrix4x4 ScalarProduct(Matrix4x4 left, Matrix4x4 right)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var a = left[row, 0] * right[0, column];
                var b = left[row, 1] * right[1, column];
                var c = left[row, 2] * right[2, column];
                var d = left[row, 3] * right[3, column];
                result[row, column] = a + b + c + d;
            }
        }

        return result;
    }

    /// <summary>Executes an independently fused reverse-order matrix dot for every component.</summary>
    /// <param name="left">The actual left operand.</param>
    /// <param name="right">The actual right operand.</param>
    /// <returns>The product produced by the explicit fused schedule.</returns>
    private static Matrix4x4 FusedProduct(Matrix4x4 left, Matrix4x4 right)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            result[row, column] = MathF.FusedMultiplyAdd(left[row, 0], right[0, column],
                MathF.FusedMultiplyAdd(left[row, 1], right[1, column],
                    MathF.FusedMultiplyAdd(left[row, 2], right[2, column], left[row, 3] * right[3, column])));
        }

        return result;
    }
}
