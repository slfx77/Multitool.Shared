// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks sparse reduction rounding against independent stored and fused Float32 executions.</summary>
public sealed class SceneSkinSparseReductionTests
{
    private static readonly double MinimumNormal = Math.ScaleB(1d, -126);

    /// <summary>Every four-term order and association remains enclosed with signed, zero and subnormal weights.</summary>
    [Fact]
    public void SparseFourTermReductionsEncloseStoredAndFusedSchedules()
    {
        (float[] Values, float[] Weights)[] fixtures =
        [
            ([65535.996f, -8192, .125f, 2], [1, 0, 0, -0f]),
            ([.1f, -.2f, 1048576, -1048576], [.1f, -.3f, 0, 0]),
            ([16777216, 1, -16777216, 7], [1, 1, 1, 0]),
            ([.5f, -2, MathF.ScaleB(1, -126), 4], [float.Epsilon, 0, .5f, 0]),
            ([1, -1, float.MaxValue, -float.MaxValue], [0, -0f, 0, -0f])
        ];
        foreach (var (values, weights) in fixtures)
        {
            var (sum, magnitude) = IndependentTerms(values, weights);
            var active = weights.Count(static weight => !weight.Equals(0f));
            var proof = Arithmetic.FinishSparseFloatSum(sum, magnitude, 4, active);
            var original = Arithmetic.FinishFloatSum(sum, magnitude, 4);
            Assert.True(proof.Error <= original.Error);
            Assert.Equal(sum.Value, proof.Value);
            foreach (var order in Orders())
            {
                for (var profile = 0; profile < 4; profile++)
                {
                    var terms = order.Select(slot => Multiply(values[slot], weights[slot], profile)).ToArray();
                    foreach (var result in Associations(terms, profile))
                    {
                        AssertEnclosed(result, proof);
                    }

                    for (var fusion = 0; fusion < 16; fusion++)
                    {
                        float result = 0;
                        for (var step = 0; step < 4; step++)
                        {
                            var slot = order[step];
                            result = Accumulate(values[slot], weights[slot], result, profile,
                                (fusion & (1 << step)) != 0);
                        }

                        AssertEnclosed(result, proof);
                    }
                }
            }
        }
    }

    /// <summary>A sole nonzero term may remain unrounded before its final store; zero-slot removal must retain that store.</summary>
    [Fact]
    public void SingleActiveTermStillChargesItsPossibleFinalStore()
    {
        var unrounded = 1 + Math.ScaleB(1d, -24) + Math.ScaleB(1d, -48);
        var stored = (float)unrounded;
        Assert.NotEqual(unrounded, stored);
        var sum = Scalar.Constant(unrounded);
        var proof = Arithmetic.FinishSparseFloatSum(sum, unrounded, 4, 1);
        AssertEnclosed(unrounded, proof);
        AssertEnclosed(stored, proof);
        Assert.True(proof.Error >= Math.Abs(stored - unrounded));
        Assert.True(proof.Error < Arithmetic.FinishFloatSum(sum, unrounded, 4).Error);
    }

    /// <summary>Zero slots retain all original input and output flushing allowances even when no normal term survives.</summary>
    /// <param name="activeCount">Nonzero written weights; their palette values may still all be zero.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void FullSlotFlushingFloorSurvivesEveryActiveCount(int activeCount)
    {
        var proof = Arithmetic.FinishSparseFloatSum(Scalar.Constant(0), 0, 4, activeCount);
        Assert.InRange(proof.Error, 12 * MinimumNormal, 13 * MinimumNormal);
        var singleSlot = Arithmetic.FinishSparseFloatSum(Scalar.Constant(0), 0, 1, Math.Min(activeCount, 1));
        Assert.True(proof.Error > 3.9 * singleSlot.Error);
        if (activeCount == 4)
        {
            Assert.Equal(Arithmetic.FinishFloatSum(Scalar.Constant(0), 0, 4), proof);
        }
    }

    /// <summary>Refinement changes only the new normal allowance and preserves reference derivatives and inherited error.</summary>
    [Fact]
    public void SparseRefinementRetainsReferenceAndInheritedError()
    {
        var sum = new Scalar(Bound.Exact(65536), Bound.Exact(3), Bound.Exact(-2), .25);
        var proof = Arithmetic.FinishSparseFloatSum(sum, 65536.25, 4, 1);
        var original = Arithmetic.FinishFloatSum(sum, 65536.25, 4);
        Assert.Equal(sum.Value, proof.Value);
        Assert.Equal(sum.First, proof.First);
        Assert.Equal(sum.Second, proof.Second);
        Assert.True(proof.Error >= sum.Error);
        Assert.True(proof.Error < original.Error);
        Assert.Equal(original, Arithmetic.FinishSparseFloatSum(sum, 65536.25, 4, 4));
    }

    /// <summary>Smaller active counts cannot bypass the original full-count overflow or nonfinite-domain rejection.</summary>
    [Fact]
    public void OriginalFiniteAdmissionRunsBeforeSparseRefinement()
    {
        var nearLimit = float.MaxValue * (1 - 1d / 512);
        Assert.Throws<NotSupportedException>(() => Arithmetic.FinishFloatSum(Scalar.Constant(0), nearLimit, 65536));
        Assert.Throws<NotSupportedException>(() =>
            Arithmetic.FinishSparseFloatSum(Scalar.Constant(0), nearLimit, 65536, 1));
        Assert.Throws<NotSupportedException>(() =>
            Arithmetic.FinishSparseFloatSum(Scalar.Constant(0), 0, int.MaxValue, 0));
        var nonfinite = new Scalar(Bound.Exact(0), Bound.Exact(double.NaN), default, 0);
        Assert.Throws<NotSupportedException>(() => Arithmetic.FinishSparseFloatSum(nonfinite, 0, 4, 0));
        Assert.Throws<NotSupportedException>(() =>
            Arithmetic.FinishSparseFloatSum(Scalar.Constant(0), double.PositiveInfinity, 4, 0));
    }

    /// <summary>Invalid active counts do not authorize removing unrelated terms.</summary>
    /// <param name="activeCount">An impossible number of active terms in four validated slots.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void InvalidActiveCountsAreRejected(int activeCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Arithmetic.FinishSparseFloatSum(Scalar.Constant(0), 0, 4, activeCount));
    }

    /// <summary>Builds exact Float32-product references and independently measured leaf-rounding envelopes.</summary>
    /// <param name="values">Stored finite palette or point values.</param>
    /// <param name="weights">Actual written weights, retaining every zero slot.</param>
    /// <returns>The exact-real sum and a conservative sum of actual leaf magnitudes.</returns>
    private static (Scalar Sum, double Magnitude) IndependentTerms(float[] values, float[] weights)
    {
        var sum = Scalar.Constant(0);
        double magnitude = 0;
        for (var slot = 0; slot < values.Length; slot++)
        {
            // A product of two Float32 operands is exactly representable in binary64.
            var exact = (double)values[slot] * weights[slot];
            double error = 0;
            for (var profile = 0; profile < 4; profile++)
            {
                error = Math.Max(error, Math.Abs(Multiply(values[slot], weights[slot], profile) - exact));
            }

            error = error == 0 ? 0 : Math.BitIncrement(error);
            sum = sum.Add(new Scalar(Bound.Exact(exact), default, default, error));
            magnitude = Math.BitIncrement(magnitude + Math.BitIncrement(Math.Abs(exact) + error));
        }

        return (sum, magnitude);
    }

    /// <summary>Enumerates all 24 distinct four-slot orders without dropping repeated values or zero weights.</summary>
    /// <returns>Every permutation of the four retained slot identities.</returns>
    private static IEnumerable<int[]> Orders()
    {
        for (var first = 0; first < 4; first++)
        for (var second = 0; second < 4; second++)
        for (var third = 0; third < 4; third++)
        for (var fourth = 0; fourth < 4; fourth++)
        {
            if (first != second && first != third && first != fourth && second != third &&
                second != fourth && third != fourth)
            {
                yield return [first, second, third, fourth];
            }
        }
    }

    /// <summary>Evaluates each binary association of four independently stored terms.</summary>
    /// <param name="terms">Four stored products in the selected order.</param>
    /// <param name="profile">Independent DAZ and FTZ flags.</param>
    /// <returns>All five association results.</returns>
    private static IEnumerable<float> Associations(float[] terms, int profile)
    {
        var a = terms[0];
        var b = terms[1];
        var c = terms[2];
        var d = terms[3];
        yield return Add(Add(Add(a, b, profile), c, profile), d, profile);
        yield return Add(Add(a, Add(b, c, profile), profile), d, profile);
        yield return Add(a, Add(Add(b, c, profile), d, profile), profile);
        yield return Add(a, Add(b, Add(c, d, profile), profile), profile);
        yield return Add(Add(a, b, profile), Add(c, d, profile), profile);
    }

    /// <summary>Performs an independent stored product with explicit input and output flushing.</summary>
    /// <param name="left">First stored Float32 operand.</param>
    /// <param name="right">Second stored Float32 operand.</param>
    /// <param name="profile">Bit zero enables DAZ; bit one enables FTZ.</param>
    /// <returns>The stored product after the selected flushing policy.</returns>
    private static float Multiply(float left, float right, int profile)
    {
        return Flush(Flush(left, (profile & 1) != 0) * Flush(right, (profile & 1) != 0), (profile & 2) != 0);
    }

    /// <summary>Performs an independent stored addition with explicit input and output flushing.</summary>
    /// <param name="left">First stored Float32 operand.</param>
    /// <param name="right">Second stored Float32 operand.</param>
    /// <param name="profile">Bit zero enables DAZ; bit one enables FTZ.</param>
    /// <returns>The stored sum after the selected flushing policy.</returns>
    private static float Add(float left, float right, int profile)
    {
        return Flush(Flush(left, (profile & 1) != 0) + Flush(right, (profile & 1) != 0), (profile & 2) != 0);
    }

    /// <summary>Executes one fused or separately stored weighted accumulation without certificate arithmetic.</summary>
    /// <param name="value">Stored palette or point value to weight.</param>
    /// <param name="weight">Actual written Float32 weight.</param>
    /// <param name="sum">Previously stored accumulator value.</param>
    /// <param name="profile">Bit zero enables DAZ; bit one enables FTZ.</param>
    /// <param name="fused">Whether multiplication and addition share one final rounding.</param>
    /// <returns>The stored accumulator after the selected arithmetic and flushing policy.</returns>
    private static float Accumulate(float value, float weight, float sum, int profile, bool fused)
    {
        return fused
            ? Flush(MathF.FusedMultiplyAdd(Flush(value, (profile & 1) != 0), Flush(weight, (profile & 1) != 0),
                Flush(sum, (profile & 1) != 0)), (profile & 2) != 0)
            : Add(Multiply(value, weight, profile), sum, profile);
    }

    /// <summary>Simulates optional signed subnormal flushing without changing process arithmetic settings.</summary>
    /// <param name="value">Stored value before input or output flushing.</param>
    /// <param name="enabled">Whether subnormal values are replaced by signed zero.</param>
    /// <returns>The original value, or a zero retaining its sign when flushing applies.</returns>
    private static float Flush(float value, bool enabled)
    {
        return enabled && Math.Abs(value) < MinimumNormal
            ? MathF.CopySign(0, value)
            : value;
    }

    /// <summary>Checks an independent real or stored execution against the retained reference and error envelope.</summary>
    /// <param name="value">Independent execution result to enclose.</param>
    /// <param name="proof">Reference interval with its certified runtime error.</param>
    private static void AssertEnclosed(double value, Scalar proof)
    {
        Assert.InRange(value, proof.LowInclusive, proof.HighInclusive);
    }
}
