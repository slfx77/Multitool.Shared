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

    /// <summary>Signed product residuals retain their bias and the zero-error raw alternative.</summary>
    /// <param name="sign">The sign of the exact product.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void SignedProductResidualIncludesItsBiasAndRawZero(int sign)
    {
        var a = MathF.BitIncrement(1);
        var magnitude = Math.ScaleB(1d, -46);
        Assert.True(SceneHierarchyStoredProductRounding.TryEnclose(Bound.Exact(sign * a), Bound.Exact(a),
            out var error, out var signed));
        Assert.InRange(-sign * magnitude, signed.Low, signed.High);
        Assert.InRange(0, signed.Low, signed.High);
        Assert.InRange(magnitude, 0, error);
        if (sign > 0)
        {
            Assert.True(signed.High < magnitude / 1024);
        }
        else
        {
            Assert.True(signed.Low > -magnitude / 1024);
        }
    }

    /// <summary>Opposite biased stores improve the preceding absolute-leaf proof without inventing shared execution.</summary>
    [Fact]
    public void OppositeSignedLeavesImproveThePriorAbsoluteBound()
    {
        var a = MathF.BitIncrement(1);
        float[] left = [a, -a, 0, 1];
        float[] right = [a, a, 0, 0];
        var (local, parent) = Matrices(left, right);
        var error = SceneHierarchyDotArithmetic.EncloseWithinCells(local, parent, 3, 0);
        var residual = MathF.ScaleB(1, -46);
        // d65 charges each leaf's absolute residual, so its complete bound is at least twice this value.
        Assert.InRange(residual, 0, error);
        Assert.True(error < 2 * (double)residual);
        Assert.Equal(residual, MathF.FusedMultiplyAdd(a, a, -(a * a)));
        Assert.Equal(-residual, MathF.FusedMultiplyAdd(-a, a, a * a));
        CheckOrders(left, right, error, true);
    }

    /// <summary>A common final store includes its incoming signed defect once while raw results remain possible.</summary>
    [Fact]
    public void OneCellStoreCoalescesTheIncomingDefect()
    {
        var a = MathF.BitIncrement(1);
        float[] left = [a, 0, 0, 1];
        float[] right = [a, 0, 0, .25f];
        var (local, parent) = Matrices(left, right);
        var error = SceneHierarchyDotArithmetic.EncloseWithinCells(local, parent, 3, 0);
        var residual = Math.ScaleB(1d, -46);
        Assert.InRange(residual, 0, error);
        // The preceding proof separately charges the nonzero leaf and final store residuals.
        Assert.True(error < 2 * residual);
        CheckOrders(left, right, error, true);
    }

    /// <summary>All independently chosen raw/stored nodes keep input and output subnormal losses.</summary>
    [Fact]
    public void SignedDefectsRetainIndependentDazAndFtzChoices()
    {
        float[] left = [MinimumNormal, -MathF.BitDecrement(MinimumNormal), float.Epsilon, 1];
        float[] right = [.5f, .5f, 2, -float.Epsilon];
        var (local, parent) = Matrices(left, right);
        var error = SceneHierarchyDotArithmetic.EncloseWithinCells(local, parent, 3, 0);
        Assert.True(error >= MinimumNormal / 2d);
        CheckOrders(left, right, error, true);
    }

    /// <summary>Unsupported complete product domains publish neither a partial magnitude nor a signed residual.</summary>
    /// <param name="scenario">Pair-cap overflow, an empty lattice, nonfinite input, or Float32 product overflow.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void FailedSignedProductProofLeavesBothOutputsEmpty(int scenario)
    {
        var left = scenario switch
        {
            0 => Bound.FromBounds(1, 1 + 64 * (double)Delta),
            1 => Bound.FromBounds(1 + Math.ScaleB(1d, -27), 1 + Math.ScaleB(1d, -26)),
            2 => Bound.Exact(double.PositiveInfinity),
            _ => Bound.Exact(float.MaxValue)
        };
        Assert.False(SceneHierarchyStoredProductRounding.TryEnclose(left, Bound.Exact(2),
            out var error, out var signed));
        Assert.Equal(0, error);
        Assert.Equal(0, signed.Low);
        Assert.Equal(0, signed.High);
    }

    /// <summary>A product domain exceeding the optional pair cap retains complete finite dot coverage.</summary>
    [Fact]
    public void PairCapFallbackRetainsEveryStoredOperand()
    {
        var a = MathF.BitIncrement(1);
        float[] left = [a, -a, 0, 1];
        float[] right = [1, 1, 0, 0];
        var (local, parent) = Matrices(left, right);
        var domain = Bound.FromBounds(1, 1 + 64 * (double)Delta);
        parent[0] = new Scalar(domain, default, default, 0);
        Assert.False(SceneHierarchyStoredProductRounding.TryEnclose(Bound.Exact(a), domain, out _, out _));
        var error = SceneHierarchyDotArithmetic.EncloseWithinCells(local, parent, 3, 0);
        Assert.True(double.IsFinite(error));
        Assert.InRange(error, 0, SceneHierarchyDotArithmetic.Enclose(local, parent, 3, 0));
        for (var offset = 0; offset <= 64; offset++)
        {
            right[0] = 1 + offset * Delta;
            CheckOrders(left, right, error);
        }
    }

    /// <summary>Signed arithmetic cannot erase inherited displacement or replace ideal derivative and raw-scratch fields.</summary>
    [Fact]
    public void SignedCancellationRetainsInheritedErrorAndOriginalReference()
    {
        var a = MathF.BitIncrement(1);
        var localImage = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(a, -a, 0));
        var parentImage = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M11 = a, M21 = a });
        var local = SceneHierarchyArithmetic.Nodes(localImage);
        var parent = SceneHierarchyArithmetic.Nodes(parentImage);
        var offset = Math.ScaleB(1d, -26);
        local[12] = new Scalar(Bound.Exact(a + offset), Bound.Exact(.5), Bound.Exact(-.25), 2 * offset);
        var before = local.ToArray();
        var original = SceneHierarchyArithmetic.FloatProduct(local, parent);
        var scratch = new double[16];
        var refined =
            SceneHierarchyArithmetic.FloatProduct(local, parent, localImage, parentImage, out var image, scratch);
        Assert.Equal(before, local);
        for (var lane = 0; lane < refined.Length; lane++)
        {
            Assert.Equal(original[lane].Value, refined[lane].Value);
            Assert.Equal(original[lane].First, refined[lane].First);
            Assert.Equal(original[lane].Second, refined[lane].Second);
        }

        Assert.True(refined[12].Error >= offset * a);
        Assert.InRange(0, refined[12].LowInclusive, refined[12].HighInclusive);
        Assert.InRange(0, image.Components[12].Low, image.Components[12].High);
        Assert.Equal(SceneHierarchyDotArithmetic.Enclose(SceneHierarchyArithmetic.Nodes(localImage), parent, 3, 0),
            scratch[12]);
    }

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
        if (scenario is 0 or 2)
        {
            Assert.True(refined < original * .001);
        }

        if (scenario == 1)
        {
            var residual = Math.Abs(left[0] * right[0] - (double)left[0] * right[0]);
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

    /// <summary>
    ///     The integrated optional path preserves reference derivatives, real inherited displacement and raw scratch
    ///     semantics.
    /// </summary>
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
        var refined =
            SceneHierarchyArithmetic.FloatProduct(local, parent, localImage, parentImage, out var image, scratch);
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
        Assert.Throws<NotSupportedException>(() =>
            SceneHierarchyArithmetic.FloatProduct(local, parent, identity, identity, out _));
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
    private static void CheckOrders(float[] left, float[] right, double error, bool allStorageChoices = false)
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
                if (a == b)
                {
                    continue;
                }

                for (var c = 0; c < 4; c++)
                {
                    if (c == a || c == b)
                    {
                        continue;
                    }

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
                    Check(Add(Fused(left[a], right[a], pb, daz, ftz), Fused(left[c], right[c], pd, daz, ftz), daz,
                        ftz));
                    if (!allStorageChoices)
                    {
                        continue;
                    }

                    for (var stores = 0; stores < 128; stores++)
                    {
                        var ra = OptionalProduct(left[a], right[a], 0, stores, daz, ftz);
                        var rb = OptionalProduct(left[b], right[b], 1, stores, daz, ftz);
                        var rc = OptionalProduct(left[c], right[c], 2, stores, daz, ftz);
                        var rd = OptionalProduct(left[d], right[d], 3, stores, daz, ftz);
                        Check(OptionalSum(
                            OptionalSum(OptionalSum(ra, rb, 4, stores, daz, ftz), rc, 5, stores, daz, ftz), rd, 6,
                            stores, daz, ftz).Value);
                        Check(OptionalSum(
                            OptionalSum(ra, OptionalSum(rb, rc, 4, stores, daz, ftz), 5, stores, daz, ftz), rd, 6,
                            stores, daz, ftz).Value);
                        Check(OptionalSum(ra,
                            OptionalSum(OptionalSum(rb, rc, 4, stores, daz, ftz), rd, 5, stores, daz, ftz), 6, stores,
                            daz, ftz).Value);
                        Check(OptionalSum(ra,
                            OptionalSum(rb, OptionalSum(rc, rd, 4, stores, daz, ftz), 5, stores, daz, ftz), 6, stores,
                            daz, ftz).Value);
                        Check(OptionalSum(OptionalSum(ra, rb, 4, stores, daz, ftz),
                            OptionalSum(rc, rd, 5, stores, daz, ftz), 6, stores, daz, ftz).Value);
                    }
                }
            }
        }

        // <summary>Compares each independent execution with the same unflushed real dot.</summary>
        void Check(double actual)
        {
            Assert.InRange(Math.Abs(actual - reference), 0, error);
        }
    }

    /// <summary>Executes exact dyadic product arithmetic with an independently selected Float32 storage boundary.</summary>
    private static (double Value, bool Stored) OptionalProduct(float first, float second, int node, int stores,
        bool daz, bool ftz)
    {
        return OptionalStore((double)Flush(first, daz) * Flush(second, daz), node, stores, ftz);
    }

    /// <summary>Executes a chosen expression-tree addition, flushing only previously stored inputs.</summary>
    private static (double Value, bool Stored) OptionalSum((double Value, bool Stored) first,
        (double Value, bool Stored) second, int node, int stores, bool daz, bool ftz)
    {
        var a = first.Stored ? Flush((float)first.Value, daz) : first.Value;
        var b = second.Stored ? Flush((float)second.Value, daz) : second.Value;
        return OptionalStore(a + b, node, stores, ftz);
    }

    /// <summary>Preserves raw exact fixture arithmetic or performs the selected nearest Float32 store and FTZ.</summary>
    private static (double Value, bool Stored) OptionalStore(double value, int node, int stores, bool ftz)
    {
        return (stores & (1 << node)) == 0 ? (value, false) : (Flush((float)value, ftz), true);
    }

    /// <summary>Executes a stored sum under independently selected DAZ and FTZ behavior.</summary>
    private static float Add(float first, float second, bool daz, bool ftz)
    {
        return Flush(Flush(first, daz) + Flush(second, daz), ftz);
    }

    /// <summary>Executes one actual fused multiply-add without an intermediate product store.</summary>
    private static float Fused(float first, float second, float third, bool daz, bool ftz)
    {
        return Flush(MathF.FusedMultiplyAdd(Flush(first, daz), Flush(second, daz), Flush(third, daz)), ftz);
    }

    /// <summary>Models flushing without changing the host floating-point control state.</summary>
    private static float Flush(float value, bool enabled)
    {
        return enabled && float.IsSubnormal(value) ? 0 : value;
    }
}
