// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks optional rounding-cell bounds against independent stored and fused dot executions.</summary>
public sealed class SceneHierarchyRoundingCellTests
{
    private const float MinimumNormal = 1.17549435E-38f;
    private const float Delta = 1f / 8388608;

    /// <summary>Exact arithmetic tightens while real product residuals, fusion choices and flushing remain enclosed.</summary>
    /// <param name="scenario">Exact mixed signs, a nonzero residual, fused cancellation, or subnormal arithmetic.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SameCellBoundsRetainAllReductionAndFlushChoices(int scenario)
    {
        float[] left;
        float[] right;
        switch (scenario)
        {
            case 0:
                left = [1.5f, -1.25f, .5f, 1];
                right = [2, 2, 2, .25f];
                break;
            case 1:
                left = [.1f, 0, 0, 1];
                right = [.1f, 0, 0, 0];
                break;
            case 2:
                left = [1 + Delta, -1, 0, 1];
                right = [1 - Delta, 1, 0, 0];
                break;
            default:
                left = [MinimumNormal, -MathF.BitDecrement(MinimumNormal), float.Epsilon, 1];
                right = [1, 1, .5f, 2 * float.Epsilon];
                break;
        }
        var (local, parent) = Matrices(left, right);
        var original = SceneHierarchyDotArithmetic.Enclose(local, parent, 3, 0);
        var refined = SceneHierarchyDotArithmetic.EncloseWithinCells(local, parent, 3, 0);
        Assert.InRange(refined, 0, original);
        if (scenario is 0 or 2) Assert.True(refined < original * .001);
        if (scenario == 1)
        {
            var residual = Math.Abs((double)(left[0] * right[0]) - (double)left[0] * right[0]);
            Assert.True(residual > 0);
            Assert.InRange(residual, 0, refined);
            Assert.True(refined < original);
        }
        if (scenario == 2)
        {
            Assert.Equal(0f, left[0] * right[0] - 1);
            Assert.Equal(-MathF.ScaleB(1, -46), MathF.FusedMultiplyAdd(left[0], right[0], -1));
        }
        CheckOrders(left, right, refined);
    }

    /// <summary>A midpoint and a domain spanning several cells retain their full store uncertainty on either sign.</summary>
    /// <param name="sign">The sign of the exact product.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void MidpointAndMultipleCellsKeepTheOriginalRadius(int sign)
    {
        float[] left = [sign * 1.5f, 0, 0, 1];
        float[] right = [1 + Delta, 0, 0, 0];
        var (local, parent) = Matrices(left, right);
        var original = SceneHierarchyDotArithmetic.Enclose(local, parent, 3, 0);
        var midpoint = SceneHierarchyDotArithmetic.EncloseWithinCells(local, parent, 3, 0);
        Assert.Equal(original, midpoint);
        Assert.True(midpoint >= Math.ScaleB(1d, -24));
        CheckOrders(left, right, midpoint);

        parent[0] = new Scalar(Bound.FromBounds(1, 1 + 8 * Delta), default, default, 0);
        original = SceneHierarchyDotArithmetic.Enclose(local, parent, 3, 0);
        var multiple = SceneHierarchyDotArithmetic.EncloseWithinCells(local, parent, 3, 0);
        Assert.Equal(original, multiple);
        // These are every stored operand in this small domain, not just its endpoints.
        for (var offset = 0; offset <= 8; offset++)
        {
            right[0] = 1 + offset * Delta;
            CheckOrders(left, right, multiple);
        }
    }

    /// <summary>The integrated optional path preserves reference derivatives, real inherited displacement and raw scratch semantics.</summary>
    [Fact]
    public void ProductRetainsInheritedErrorAndOriginalRawArithmetic()
    {
        var localImage = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1.25f, 0, 0));
        var parentImage = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2.5f, 1, 1));
        var local = SceneHierarchyArithmetic.Nodes(localImage);
        var parent = SceneHierarchyArithmetic.Nodes(parentImage);
        var offset = Math.ScaleB(1d, -25);
        local[12] = new Scalar(Bound.Exact(1.25 + offset), Bound.Exact(.5), Bound.Exact(-.25), 2 * offset);
        var before = local.ToArray();
        var original = SceneHierarchyArithmetic.FloatProduct(local, parent);
        var scratch = new double[16];
        var refined = SceneHierarchyArithmetic.FloatProduct(local, parent, localImage, parentImage, out var image, scratch);
        Assert.Equal(before, local);
        for (var lane = 0; lane < refined.Length; lane++)
        {
            Assert.Equal(original[lane].Value, refined[lane].Value);
            Assert.Equal(original[lane].First, refined[lane].First);
            Assert.Equal(original[lane].Second, refined[lane].Second);
        }
        Assert.True(refined[12].Error >= offset * 2.5);
        Assert.InRange(3.125, refined[12].LowInclusive, refined[12].HighInclusive);
        Assert.InRange(3.125, image.Components[12].Low, image.Components[12].High);
        var actualLocal = SceneHierarchyArithmetic.Nodes(localImage);
        Assert.Equal(SceneHierarchyDotArithmetic.Enclose(actualLocal, parent, 3, 0), scratch[12]);
    }

    /// <summary>Cancellation or benign optional images cannot bypass the original overflowing-product admission.</summary>
    [Fact]
    public void OriginalProductOverflowStillRefuses()
    {
        float[] left = [float.MaxValue, -float.MaxValue, 0, 1];
        float[] right = [2, 2, 0, 0];
        var (local, parent) = Matrices(left, right);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.FloatProduct(local, parent));
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.FloatProduct(local, parent, identity, identity, out _));
    }

    /// <summary>Packs one independently chosen dot into the translation row of two valid affine matrices.</summary>
    private static (Scalar[] Local, Scalar[] Parent) Matrices(float[] left, float[] right)
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        for (var lane = 0; lane < 4; lane++)
        {
            local[12 + lane] = Scalar.Constant(left[lane]);
            parent[lane * 4] = Scalar.Constant(right[lane]);
        }
        return (local, parent);
    }

    /// <summary>Checks all 24 permutations and five binary trees, plus serial and paired fusion, in four flush profiles.</summary>
    /// <remarks>The fixture products and their binary64 sum form an exact reference for these bounded dyadic cases.</remarks>
    private static void CheckOrders(float[] left, float[] right, double error)
    {
        var reference = (double)left[0] * right[0] + (double)left[1] * right[1] +
            (double)left[2] * right[2] + (double)left[3] * right[3];
        for (var profile = 0; profile < 4; profile++)
        {
            var daz = (profile & 1) != 0;
            var ftz = (profile & 2) != 0;
            for (var a = 0; a < 4; a++)
                for (var b = 0; b < 4; b++)
                {
                    if (a == b) continue;
                    for (var c = 0; c < 4; c++)
                    {
                        if (c == a || c == b) continue;
                        var d = 6 - a - b - c;
                        var pa = Flush(Flush(left[a], daz) * Flush(right[a], daz), ftz);
                        var pb = Flush(Flush(left[b], daz) * Flush(right[b], daz), ftz);
                        var pc = Flush(Flush(left[c], daz) * Flush(right[c], daz), ftz);
                        var pd = Flush(Flush(left[d], daz) * Flush(right[d], daz), ftz);
                        Check(Add(Add(Add(pa, pb, daz, ftz), pc, daz, ftz), pd, daz, ftz));
                        Check(Add(Add(pa, Add(pb, pc, daz, ftz), daz, ftz), pd, daz, ftz));
                        Check(Add(pa, Add(Add(pb, pc, daz, ftz), pd, daz, ftz), daz, ftz));
                        Check(Add(pa, Add(pb, Add(pc, pd, daz, ftz), daz, ftz), daz, ftz));
                        Check(Add(Add(pa, pb, daz, ftz), Add(pc, pd, daz, ftz), daz, ftz));
                        var fused = Fused(left[a], right[a], pb, daz, ftz);
                        fused = Fused(left[c], right[c], fused, daz, ftz);
                        Check(Fused(left[d], right[d], fused, daz, ftz));
                        Check(Add(Fused(left[a], right[a], pb, daz, ftz), Fused(left[c], right[c], pd, daz, ftz), daz, ftz));
                    }
                }
        }

        /// <summary>Compares each independent execution with the same unflushed real dot.</summary>
        void Check(float actual) => Assert.InRange(Math.Abs(actual - reference), 0, error);
    }

    /// <summary>Executes a stored sum under independently selected DAZ and FTZ behavior.</summary>
    private static float Add(float first, float second, bool daz, bool ftz) => Flush(Flush(first, daz) + Flush(second, daz), ftz);

    /// <summary>Executes one actual fused multiply-add without an intermediate product store.</summary>
    private static float Fused(float first, float second, float third, bool daz, bool ftz) =>
        Flush(MathF.FusedMultiplyAdd(Flush(first, daz), Flush(second, daz), Flush(third, daz)), ftz);

    /// <summary>Models flushing without changing the host floating-point control state.</summary>
    private static float Flush(float value, bool enabled) => enabled && float.IsSubnormal(value) ? 0 : value;
}
