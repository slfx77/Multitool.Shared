// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks stored dot images against independently executed binary32 orders, fusion and denormal policies.</summary>
public sealed class SceneHierarchyFloatImageTests
{
    private const float MinimumNormal = 1.17549435E-38f;

    /// <summary>All admitted schedules remain enclosed for ordinary, cancellation and underflow-sensitive inputs.</summary>
    /// <param name="scenario">A bounded set of distinct arithmetic domains.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void StoredImagesEncloseEveryReductionAndFlushProfile(int scenario)
    {
        float[] left;
        float[] right;
        if (scenario == 0)
        {
            left = [1.25f, -.75f, .125f, 1];
            right = [.2f, .3f, -.4f, .15f];
        }
        else if (scenario == 1)
        {
            left = [100_000_000, -100_000_000, .5f, 1];
            right = [1, 1, 1, .1234567f];
        }
        else
        {
            left = [MinimumNormal, -MathF.BitDecrement(MinimumNormal), float.Epsilon, 1];
            right = [1, 1, .5f, 2 * float.Epsilon];
        }

        var (local, parent, reference) = Dot(left, right);
        Assert.True(SceneHierarchyFloatImages.TryError(local, parent, 3, 0, reference, out var error));
        var proof = new Scalar(reference.Value, reference.First, reference.Second, error);
        CheckOrders(left, right, value => AssertEnclosed(value, proof));
        var integrated = SceneHierarchyArithmetic.FloatProduct(local, parent)[12];
        Assert.Equal(reference.Value, integrated.Value);
        Assert.Equal(reference.First, integrated.First);
        Assert.Equal(reference.Second, integrated.Second);
        Assert.InRange(integrated.Error, 0, error);
        CheckOrders(left, right, value => AssertEnclosed(value, integrated));
    }

    /// <summary>A nonunit near-identity product has one final stored image although its exact-real product is different.</summary>
    [Fact]
    public void NearIdentityNonunitProductRetainsItsSingleStoredImage()
    {
        float[] left = [MathF.BitIncrement(1), 0, 0, 1];
        float[] right = [MathF.BitDecrement(1), 0, 0, 0];
        var (local, parent, reference) = Dot(left, right);
        Assert.False(SceneHierarchyArithmetic.IsRuntimeConstant(local[12], 1));
        Assert.False(SceneHierarchyArithmetic.IsRuntimeConstant(parent[0], 1));
        Assert.True(SceneHierarchyFloatImages.TryError(local, parent, 3, 0, reference, out var error));
        var oneImageError = (Bound.Exact(1) - reference.Value).Magnitude();
        Assert.InRange(error, 0, oneImageError);
        Assert.True(error > 0);
        CheckOrders(left, right, value => Assert.Equal(1f, value));
        AssertEnclosed(1, new Scalar(reference.Value, reference.First, reference.Second, error));
    }

    /// <summary>An asymmetric ideal reference and real inherited perturbation survive restriction to stored operand images.</summary>
    [Fact]
    public void ImageRestrictionPreservesReferenceMismatchAndInheritedError()
    {
        float[] left = [1.25f, .5f, 0, 1];
        float[] right = [2.5f, -.25f, 0, 0];
        var (local, parent, _) = Dot(left, right);
        var offset = Math.ScaleB(1d, -25);
        local[12] = new Scalar(Bound.Exact(1.25 + offset), Bound.Exact(.5), Bound.Exact(-.25), 2 * offset);
        var beforeLocal = local.ToArray();
        var beforeParent = parent.ToArray();
        var reference = SceneHierarchyArithmetic.ExactProduct(local, parent)[12];
        Assert.True(SceneHierarchyFloatImages.TryError(local, parent, 3, 0, reference, out var error));
        var expectedDifference = offset * 2.5;
        Assert.InRange(error, expectedDifference, expectedDifference * 1.000001);
        var integrated = SceneHierarchyArithmetic.FloatProduct(local, parent)[12];
        Assert.Equal(reference.Value, integrated.Value);
        Assert.Equal(reference.First, integrated.First);
        Assert.Equal(reference.Second, integrated.Second);
        Assert.True(integrated.Error >= expectedDifference);
        Assert.Equal(beforeLocal, local);
        Assert.Equal(beforeParent, parent);
        CheckOrders(left, right, value =>
        {
            Assert.Equal(3f, value);
            AssertEnclosed(value, integrated);
        });
    }

    /// <summary>A mandatory output store charges the real difference from a product that is not itself Float32.</summary>
    [Fact]
    public void FinalRoundingIsIncludedEvenWithoutNonzeroAddends()
    {
        float[] left = [.1f, 0, 0, 1];
        float[] right = [.1f, 0, 0, 0];
        var (local, parent, reference) = Dot(left, right);
        Assert.True(SceneHierarchyFloatImages.TryError(local, parent, 3, 0, reference, out var error));
        var exactProduct = (double)left[0] * right[0];
        var actual = left[0] * right[0];
        var actualError = Math.Abs(actual - exactProduct);
        Assert.True(actualError > 0);
        Assert.True(error >= actualError);
        CheckOrders(left, right, value => AssertEnclosed(value,
            new Scalar(reference.Value, reference.First, reference.Second, error)));
    }

    /// <summary>Optional fused intermediates retain non-Float32 products that a premature lattice restriction would erase.</summary>
    [Fact]
    public void FusedProductBetweenStoredValuesIsNotRestrictedToTheFloat32Lattice()
    {
        var delta = MathF.ScaleB(1, -23);
        float[] left = [1 + delta, -1, 0, 1];
        float[] right = [1 - delta, 1, 0, 0];
        var (local, parent, reference) = Dot(left, right);
        Assert.True(SceneHierarchyFloatImages.TryError(local, parent, 3, 0, reference, out var error));
        var separated = left[0] * right[0] + left[1];
        var fused = MathF.FusedMultiplyAdd(left[0], right[0], left[1]);
        Assert.Equal(0f, separated);
        Assert.Equal(-MathF.ScaleB(1, -46), fused);
        Assert.NotEqual(separated, fused);
        var proof = new Scalar(reference.Value, reference.First, reference.Second, error);
        AssertEnclosed(separated, proof);
        AssertEnclosed(fused, proof);
        CheckOrders(left, right, value => AssertEnclosed(value, proof));
    }

    /// <summary>Missing stored operand values or nonfinite inputs preserve the preexisting certificate path.</summary>
    /// <param name="scenario">An empty lattice, nonfinite value or nonfinite inherited-error domain.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void InvalidOptionalImageDomainsReturnNoProof(int scenario)
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        local[0] = scenario switch
        {
            0 => new Scalar(Bound.FromBounds(1 + Math.ScaleB(1d, -27), 1 + Math.ScaleB(1d, -26)), default, default, 0),
            1 => Scalar.Constant(double.NaN),
            2 => Scalar.Constant(double.PositiveInfinity),
            _ => new Scalar(Bound.Exact(1), default, default, double.PositiveInfinity)
        };
        Assert.False(SceneHierarchyFloatImages.TryError(local, parent, 0, 0, Scalar.Constant(1), out _));
    }

    /// <summary>Optional image cancellation cannot authorize a matrix with a possible overflowing product.</summary>
    [Fact]
    public void OriginalFiniteAdmissionRunsBeforeTheImageRefinement()
    {
        var (local, parent, _) = Dot([float.MaxValue, -float.MaxValue, 0, 1], [2, 2, 0, 1]);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.FloatProduct(local, parent));
    }

    /// <summary>Builds one affine translation-row dot with exact stored inputs and its independent ideal reference.</summary>
    /// <param name="left">Four row operands, with a homogeneous final one.</param>
    /// <param name="right">Four matching column operands.</param>
    /// <returns>Full matrices and the exact-real dot certificate before runtime rounding.</returns>
    private static (Scalar[] Local, Scalar[] Parent, Scalar Reference) Dot(float[] left, float[] right)
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        for (var lane = 0; lane < 4; lane++)
        {
            local[12 + lane] = Scalar.Constant(left[lane]);
            parent[lane * 4] = Scalar.Constant(right[lane]);
        }

        return (local, parent, SceneHierarchyArithmetic.ExactProduct(local, parent)[12]);
    }

    /// <summary>Checks a separately executed stored value against the untouched ideal reference and proved error.</summary>
    /// <param name="value">One real binary32 execution result.</param>
    /// <param name="proof">Its analytic certificate.</param>
    private static void AssertEnclosed(float value, Scalar proof)
    {
        Assert.InRange(value, proof.LowInclusive, proof.HighInclusive);
    }

    /// <summary>Executes all 24 product permutations, five binary addition trees and two fused schedules in four flush modes.</summary>
    /// <param name="left">Four actual Float32 multiplicands.</param>
    /// <param name="right">Their matching multipliers.</param>
    /// <param name="check">Checks every executed result without changing the analytic proof.</param>
    private static void CheckOrders(float[] left, float[] right, Action<float> check)
    {
        for (var profile = 0; profile < 4; profile++)
        {
            var daz = (profile & 1) != 0;
            var ftz = (profile & 2) != 0;
            for (var a = 0; a < 4; a++)
            for (var b = 0; b < 4; b++)
            {
                if (b == a)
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
                    check(Add(Add(Add(pa, pb, daz, ftz), pc, daz, ftz), pd, daz, ftz));
                    check(Add(Add(pa, Add(pb, pc, daz, ftz), daz, ftz), pd, daz, ftz));
                    check(Add(pa, Add(Add(pb, pc, daz, ftz), pd, daz, ftz), daz, ftz));
                    check(Add(pa, Add(pb, Add(pc, pd, daz, ftz), daz, ftz), daz, ftz));
                    check(Add(Add(pa, pb, daz, ftz), Add(pc, pd, daz, ftz), daz, ftz));
                    var fused = Fused(left[a], right[a], pb, daz, ftz);
                    fused = Fused(left[c], right[c], fused, daz, ftz);
                    check(Fused(left[d], right[d], fused, daz, ftz));
                    check(Add(Fused(left[a], right[a], pb, daz, ftz), Fused(left[c], right[c], pd, daz, ftz), daz,
                        ftz));
                }
            }
        }
    }

    /// <summary>Executes one binary32 sum with independently selected input and output denormal handling.</summary>
    private static float Add(float first, float second, bool daz, bool ftz)
    {
        return Flush(Flush(first, daz) + Flush(second, daz), ftz);
    }

    /// <summary>Executes one actual fused multiply-add with explicit input and output flush policies.</summary>
    private static float Fused(float first, float second, float third, bool daz, bool ftz)
    {
        return Flush(MathF.FusedMultiplyAdd(Flush(first, daz), Flush(second, daz), Flush(third, daz)), ftz);
    }

    /// <summary>Models numerical subnormal flushing without altering the process floating-point control state.</summary>
    private static float Flush(float value, bool enabled)
    {
        return enabled && Math.Abs(value) < MinimumNormal ? 0 : value;
    }
}
