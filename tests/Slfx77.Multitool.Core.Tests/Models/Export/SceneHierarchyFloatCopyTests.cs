// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises exact signed Float32 copies against real dot-product orders and inherited reference errors.</summary>
public sealed class SceneHierarchyFloatCopyTests
{
    private const double MinimumNormal = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Small residuals preserve the principal Float32 operand under every tested association and fused order.</summary>
    /// <param name="sign">The exact signed-unit runtime operand.</param>
    /// <param name="unitOnLeft">Whether the signed unit is in the local or parent matrix.</param>
    [Theory]
    [InlineData(1, true)]
    [InlineData(-1, true)]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    public void SignedCopyPreservesAllOrdersAndInheritedError(int sign, bool unitOnLeft)
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        var unitReference = sign * (1 + Math.ScaleB(1d, -28));
        var unit = new Scalar(Bound.Exact(unitReference), Bound.Exact(0), Bound.Exact(0), Math.ScaleB(1d, -27));
        var variable = new Scalar(Bound.FromBounds(1.25, 1.75), Bound.Exact(.5), Bound.Exact(-.25),
            Math.ScaleB(1d, -22));
        local[0] = unitOnLeft ? unit : variable;
        parent[0] = unitOnLeft ? variable : unit;
        local[1] = Scalar.Constant(Math.ScaleB(1d, -16));
        parent[4] = Scalar.Constant(Math.ScaleB(1d, -16));
        local[2] = Scalar.Constant(Math.ScaleB(1d, -16));
        parent[8] = Scalar.Constant(-Math.ScaleB(1d, -17));
        var reference = SceneHierarchyArithmetic.ExactProduct(local, parent)[0];
        Assert.True(SceneHierarchyFloatCopy.TryEnclose(local, parent, 0, 0, reference, out var error));
        Assert.InRange(error, variable.Error, 1e-6);
        var proof = SceneHierarchyArithmetic.FloatProduct(local, parent)[0];
        Assert.Equal(reference.Value, proof.Value);
        Assert.Equal(reference.First, proof.First);
        Assert.Equal(reference.Second, proof.Second);
        Assert.InRange(proof.Error, 0, error);

        for (var position = 0; position < 3; position++)
        {
            var idealVariable = 1.25f + position * .25f;
            for (var direction = -1; direction <= 1; direction++)
            {
                var actualVariable = idealVariable;
                if (direction < 0)
                {
                    actualVariable = MathF.BitDecrement(MathF.BitDecrement(actualVariable));
                }

                if (direction > 0)
                {
                    actualVariable = MathF.BitIncrement(MathF.BitIncrement(actualVariable));
                }

                float[] left = [unitOnLeft ? sign : actualVariable, MathF.ScaleB(1, -16), MathF.ScaleB(1, -16), 0];
                float[] right = [unitOnLeft ? actualVariable : sign, MathF.ScaleB(1, -16), -MathF.ScaleB(1, -17), 0];
                var expected = sign * actualVariable;
                CheckOrders(left, right, expected);
                var ideal = unitReference * idealVariable + Math.ScaleB(1d, -32) - Math.ScaleB(1d, -33);
                Assert.InRange(Math.Abs(expected - ideal), 0, error);
            }
        }
    }

    /// <summary>Optional flushing of subnormal residual inputs and products cannot change an admitted normal principal.</summary>
    [Fact]
    public void SubnormalResidualsRetainNormalPrincipalAcrossFlushProfiles()
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        parent[0] = Scalar.Constant(-1.5);
        local[1] = Scalar.Constant(float.Epsilon);
        parent[4] = Scalar.Constant(.5);
        local[2] = Scalar.Constant(MinimumNormal);
        parent[8] = Scalar.Constant(Math.ScaleB(1d, -24));
        var reference = SceneHierarchyArithmetic.ExactProduct(local, parent)[0];
        Assert.True(SceneHierarchyFloatCopy.TryEnclose(local, parent, 0, 0, reference, out var error));
        Assert.True(double.IsFinite(error));
        CheckOrders([1, float.Epsilon, (float)MinimumNormal, 0], [-1.5f, .5f, MathF.ScaleB(1, -24), 0], -1.5f);
    }

    /// <summary>
    ///     Repeated near-identity references retain their small ideal discrepancy without inventing a fresh full-ULP
    ///     error.
    /// </summary>
    [Fact]
    public void NearIdentityChainRetainsReferenceDriftAndActualUnchangedMatrix()
    {
        var local = SceneHierarchyArithmetic.Identity();
        var deviation = Math.ScaleB(1d, -40);
        for (var lane = 0; lane < 3; lane++)
        {
            local[lane * 5] = new Scalar(Bound.Exact(1 + deviation), Bound.Exact(0), Bound.Exact(0), 2 * deviation);
        }

        var actual = Matrix4x4.CreateScale(1.5f, 1.25f, .75f) * Matrix4x4.CreateTranslation(3, -2, .5f);
        var world = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(actual));
        for (var step = 0; step < 32; step++)
        {
            world = SceneHierarchyArithmetic.FloatProduct(local, world);
            actual = Matrix4x4.Identity * actual;
            Assert.InRange(actual.M11, world[0].LowInclusive, world[0].HighInclusive);
            Assert.InRange(actual.M22, world[5].LowInclusive, world[5].HighInclusive);
            Assert.InRange(actual.M33, world[10].LowInclusive, world[10].HighInclusive);
        }

        Assert.True(world[0].Value.Low > actual.M11);
        Assert.InRange(world[0].Error, double.Epsilon, 1e-8);
    }

    /// <summary>A tie-sized residual is rejected even when one particular round-to-even order happens to copy the principal.</summary>
    [Fact]
    public void HalfNeighborGapDoesNotAuthorizeTheCopyShortcut()
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        parent[0] = Scalar.Constant(1.5);
        local[1] = Scalar.Constant(Math.ScaleB(1d, -12));
        parent[4] = Scalar.Constant(Math.ScaleB(1d, -12));
        Assert.False(SceneHierarchyFloatCopy.TryEnclose(local, parent, 0, 0,
            SceneHierarchyArithmetic.ExactProduct(local, parent)[0], out _));
        var fallback = SceneHierarchyArithmetic.FloatProduct(local, parent)[0];
        Assert.True(fallback.Error > 0);
        Assert.InRange(1.5f + MathF.ScaleB(1, -24), fallback.LowInclusive, fallback.HighInclusive);
    }

    /// <summary>Boundary, denormal, zero-crossing and uncertain signed-unit domains keep the general arithmetic proof.</summary>
    /// <param name="scenario">One distinct missing admission premise.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void UnprovedPrincipalOrUnitKeepsTheFallback(int scenario)
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        parent[0] = scenario switch
        {
            0 => Scalar.Constant(MinimumNormal),
            1 => Scalar.Constant(float.Epsilon),
            2 => new Scalar(Bound.FromBounds(-1, 1), Bound.Exact(0), Bound.Exact(0), 0),
            _ => Scalar.Constant(1.5)
        };
        if (scenario == 3)
        {
            local[0] = new Scalar(Bound.FromBounds(1, MathF.BitIncrement(1)), Bound.Exact(0), Bound.Exact(0), 0);
        }

        Assert.False(SceneHierarchyFloatCopy.TryEnclose(local, parent, 0, 0,
            SceneHierarchyArithmetic.ExactProduct(local, parent)[0], out _));
        Assert.True(SceneHierarchyArithmetic.FloatProduct(local, parent)[0].IsFinite);
    }

    /// <summary>The copy optimization cannot bypass an overflowing product just because residual references cancel.</summary>
    [Fact]
    public void OriginalFloatProductOverflowAdmissionRunsBeforeAnyShortcut()
    {
        var local = SceneHierarchyArithmetic.Identity();
        var parent = SceneHierarchyArithmetic.Identity();
        parent[0] = Scalar.Constant(1.5);
        local[1] = Scalar.Constant(float.MaxValue);
        parent[4] = Scalar.Constant(2);
        local[2] = Scalar.Constant(float.MaxValue);
        parent[8] = Scalar.Constant(-2);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.FloatProduct(local, parent));
    }

    /// <summary>Checks every product permutation, five binary sum trees and sequential/balanced fused schedules.</summary>
    /// <param name="left">Four actual finite Float32 left operands.</param>
    /// <param name="right">Their matching Float32 right operands.</param>
    /// <param name="expected">The principal Float32 value proved to survive all these operations.</param>
    private static void CheckOrders(float[] left, float[] right, float expected)
    {
        for (var profile = 0; profile < 4; profile++)
        {
            var daz = (profile & 1) != 0;
            var ftz = (profile & 2) != 0;
            for (var a = 0; a < 4; a++)
            {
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
                        Assert.Equal(expected, Add(Add(Add(pa, pb, daz, ftz), pc, daz, ftz), pd, daz, ftz));
                        Assert.Equal(expected, Add(Add(pa, Add(pb, pc, daz, ftz), daz, ftz), pd, daz, ftz));
                        Assert.Equal(expected, Add(pa, Add(Add(pb, pc, daz, ftz), pd, daz, ftz), daz, ftz));
                        Assert.Equal(expected, Add(pa, Add(pb, Add(pc, pd, daz, ftz), daz, ftz), daz, ftz));
                        Assert.Equal(expected, Add(Add(pa, pb, daz, ftz), Add(pc, pd, daz, ftz), daz, ftz));
                        var fused = Fused(left[a], right[a], pb, daz, ftz);
                        fused = Fused(left[c], right[c], fused, daz, ftz);
                        Assert.Equal(expected, Fused(left[d], right[d], fused, daz, ftz));
                        Assert.Equal(expected, Add(Fused(left[a], right[a], pb, daz, ftz),
                            Fused(left[c], right[c], pd, daz, ftz), daz, ftz));
                    }
                }
            }
        }
    }

    /// <summary>Executes one actual binary32 sum with the chosen independent input/output denormal policy.</summary>
    /// <param name="first">The first stored operand.</param>
    /// <param name="second">The second stored operand.</param>
    /// <param name="daz">Whether subnormal inputs become zero.</param>
    /// <param name="ftz">Whether subnormal outputs become zero.</param>
    /// <returns>The actual stored binary32 sum.</returns>
    private static float Add(float first, float second, bool daz, bool ftz)
    {
        return Flush(Flush(first, daz) + Flush(second, daz), ftz);
    }

    /// <summary>Executes one correctly rounded fused multiply-add with explicit denormal handling.</summary>
    /// <param name="first">The first product operand.</param>
    /// <param name="second">The second product operand.</param>
    /// <param name="third">The independently stored addend.</param>
    /// <param name="daz">Whether subnormal inputs become zero.</param>
    /// <param name="ftz">Whether subnormal outputs become zero.</param>
    /// <returns>The fused stored binary32 value.</returns>
    private static float Fused(float first, float second, float third, bool daz, bool ftz)
    {
        return Flush(MathF.FusedMultiplyAdd(Flush(first, daz), Flush(second, daz), Flush(third, daz)), ftz);
    }

    /// <summary>Models a numerical denormal flush without changing the test process's floating-point mode.</summary>
    /// <param name="value">The stored binary32 input or result.</param>
    /// <param name="enabled">Whether this boundary flushes subnormal numbers.</param>
    /// <returns>The unchanged normal value, or numeric zero for a flushed subnormal.</returns>
    private static float Flush(float value, bool enabled)
    {
        return enabled && Math.Abs(value) < MinimumNormal ? 0 : value;
    }
}
