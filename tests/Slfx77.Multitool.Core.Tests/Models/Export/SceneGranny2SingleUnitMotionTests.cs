// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks exact unit-weight destination motion without discarding stored-operand errors or legal execution
///     schedules.
/// </summary>
public sealed class SceneGranny2SingleUnitMotionTests
{
    /// <summary>
    ///     A sole unit slot removes redundant normal rounding while retaining real uncertainty and every original Taylor
    ///     bit.
    /// </summary>
    /// <param name="activeSlot">The position of the sole positive-unit written weight.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void UnitSlotRetainsCarriedErrorAndOriginalReferenceFields(int activeSlot)
    {
        var matrices = TranslationPalettes(new Node(Bound.Exact(1024), Bound.Exact(3), Bound.Exact(-2), .001));
        float[] weights = [0, -0f, 0, 0];
        weights[activeSlot] = 1;
        var original = OriginalGroupings(matrices, weights, Vector3.Zero);
        var result = Enumerable.Repeat(Node.Constant(91), 7).ToArray();
        SceneGranny2SkinPosition.EncloseDestination(matrices, weights, Vector3.Zero, result,
            TestContext.Current.CancellationToken);

        for (var lane = 0; lane < 6; lane++)
        {
            AssertReferenceBits(original[lane], result[lane]);
        }

        foreach (var lane in new[] { 0, 3 })
        {
            // This stored translation is genuinely admitted by the carried .001 error.
            const double actual = 1024.0009765625;
            Assert.InRange(actual, result[lane].LowInclusive, result[lane].HighInclusive);
            Assert.InRange(result[lane].Error, .0009765625, .00101);
            Assert.InRange(3d, result[lane].First.Low, result[lane].First.High);
            Assert.InRange(-2d, result[lane].Second.Low, result[lane].Second.High);
        }

        Assert.True(original[0].Error > result[0].Error + .00005);
        Assert.Equal(Node.Constant(91), result[6]);
    }

    /// <summary>
    ///     Independent stored point-first, matrix-first and fused executions remain inside both retained grouping
    ///     certificates.
    /// </summary>
    [Fact]
    public void StoredDestinationSchedulesRemainEnclosed()
    {
        float[][] palette =
        [
            [1.25f, .1f, -.75f, 0, -.3f, .9f, .0625f, 0, .5f, -.125f, 1.3f, 0, 1024.125f, -512.25f, .03125f, 1],
            [-.7f, .25f, 1.1f, 0, .3f, -1.2f, .75f, 0, .125f, .625f, -.4f, 0, -17.3f, 64.125f, -.1f, 1],
            [.125f, -.5f, .2f, 0, 1.5f, .375f, -.25f, 0, -.625f, .1f, .9f, 0, .0625f, -.03125f, 7.7f, 1],
            [.3f, .7f, -.1f, 0, -.2f, .4f, .6f, 0, .8f, -.9f, .5f, 0, -1.25f, 2.5f, -3.75f, 1]
        ];
        var matrices = palette.SelectMany(static matrix => matrix).Select(static value => Node.Constant(value))
            .ToArray();
        Vector3[] points = [new(3.25f, -.75f, .125f), new(-1024.25f, 512.125f, .3f), Vector3.Zero];
        for (var slot = 0; slot < 4; slot++)
        {
            var weights = new float[4];
            weights[slot] = 1;
            foreach (var point in points)
            {
                var result = new Node[6];
                SceneGranny2SkinPosition.EncloseDestination(matrices, weights, point, result,
                    TestContext.Current.CancellationToken);
                foreach (var matrixFirst in new[] { false, true })
                foreach (var fused in new[] { false, true })
                {
                    var actual = Observe(point, palette, weights, matrixFirst, fused);
                    for (var grouping = 0; grouping < 2; grouping++)
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var lane = result[grouping * 3 + axis];
                        Assert.InRange(actual[axis], lane.LowInclusive, lane.HighInclusive);
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Signed normal copies, exact zero and optionally flushed signed subnormal outputs retain the declared
    ///     destination policy.
    /// </summary>
    [Fact]
    public void UnitCopiesRetainZeroSignsAndSubnormalFlushingAllowance()
    {
        float[] values = [0f, -0f, 1.25f, -1.25f, float.Epsilon, -float.Epsilon];
        foreach (var value in values)
        {
            var matrices = TranslationPalettes(Node.Constant(value));
            var result = new Node[6];
            SceneGranny2SkinPosition.EncloseDestination(matrices, [0, 0, 1, -0f], Vector3.Zero, result,
                TestContext.Current.CancellationToken);
            foreach (var lane in new[] { 0, 3 })
            {
                Assert.InRange(value, result[lane].LowInclusive, result[lane].HighInclusive);
                if (Math.Abs(value) < MathF.ScaleB(1, -126))
                {
                    Assert.InRange(0d, result[lane].LowInclusive, result[lane].HighInclusive);
                }
            }
        }
    }

    /// <summary>
    ///     Nonunit, negative-unit, multiple-active and all-zero written weights retain the complete pre-refinement proof
    ///     exactly.
    /// </summary>
    [Fact]
    public void MissingPositiveUnitPremisePreservesOriginalProof()
    {
        var matrices = TranslationPalettes(new Node(Bound.Exact(1024), Bound.Exact(3), Bound.Exact(-2), .001));
        float[][] cases = [[.5f, 0, 0, 0], [-1, 0, 0, 0], [.5f, .5f, 0, 0], [1, float.Epsilon, 0, 0], [0, 0, 0, 0]];
        foreach (var weights in cases)
        {
            var original = OriginalGroupings(matrices, weights, Vector3.Zero);
            var result = new Node[6];
            SceneGranny2SkinPosition.EncloseDestination(matrices, weights, Vector3.Zero, result,
                TestContext.Current.CancellationToken);
            for (var lane = 0; lane < result.Length; lane++)
            {
                AssertReferenceBits(original[lane], result[lane]);
                Assert.Equal(BitConverter.DoubleToInt64Bits(original[lane].Error),
                    BitConverter.DoubleToInt64Bits(result[lane].Error));
            }
        }
    }

    /// <summary>
    ///     A zero-weight slot still undergoes original overflow admission, and neither refusal nor cancellation publishes
    ///     partial lanes.
    /// </summary>
    [Fact]
    public void OriginalOverflowAndCancellationPreserveDestination()
    {
        var matrices = TranslationPalettes(Node.Constant(1));
        matrices[3 * 16] = Node.Constant(float.MaxValue);
        var result = Enumerable.Repeat(Node.Constant(91), 7).ToArray();
        Assert.Throws<NotSupportedException>(() => SceneGranny2SkinPosition.EncloseDestination(matrices,
            [1, 0, 0, 0], new Vector3(2, 0, 0), result, TestContext.Current.CancellationToken));
        Assert.All(result, static lane => Assert.Equal(Node.Constant(91), lane));
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => SceneGranny2SkinPosition.EncloseDestination(
            TranslationPalettes(Node.Constant(1)), [1, 0, 0, 0], Vector3.Zero, result, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
        Assert.All(result, static lane => Assert.Equal(Node.Constant(91), lane));
    }

    /// <summary>Creates four stored affine identity palettes carrying the same independently uncertain X translation.</summary>
    /// <param name="translation">Reference, derivatives and full stored-translation uncertainty.</param>
    /// <returns>Four complete packed matrix slots.</returns>
    private static Node[] TranslationPalettes(Node translation)
    {
        var result = new Node[64];
        for (var slot = 0; slot < 4; slot++)
        {
            for (var lane = 0; lane < 16; lane++)
            {
                result[slot * 16 + lane] = Node.Constant(lane % 5 == 0 ? 1 : 0);
            }

            result[slot * 16 + 12] = translation;
        }

        return result;
    }

    /// <summary>
    ///     Retains the original complete two-grouping proof as a bitwise regression oracle for fields and ineligible
    ///     weights.
    /// </summary>
    /// <param name="matrices">Four packed admitted matrix operands.</param>
    /// <param name="weights">Four actual written weights.</param>
    /// <param name="position">Stored local position.</param>
    /// <returns>The six unrefined grouping lanes.</returns>
    private static Node[] OriginalGroupings(Node[] matrices, float[] weights, Vector3 position)
    {
        Node[] point =
            [Node.Constant(position.X), Node.Constant(position.Y), Node.Constant(position.Z), Node.Constant(1)];
        var points = new Node[3];
        var blended = new Node[12];
        var pointMagnitudes = new double[3];
        var matrixMagnitudes = new double[12];
        var activeCount = weights.Count(static weight => !weight.Equals(0f));
        for (var slot = 0; slot < 4; slot++)
        {
            var operands = matrices.AsSpan(slot * 16, 16);
            var weight = Node.Constant(weights[slot]);
            for (var axis = 0; axis < 3; axis++)
            {
                var term = Arithmetic.MultiplyFloat(Arithmetic.DestinationDot(point, operands, axis), weight);
                points[axis] = points[axis].Add(term);
                pointMagnitudes[axis] = Arithmetic.Sum(pointMagnitudes[axis], Arithmetic.Magnitude(term));
            }

            for (var row = 0; row < 4; row++)
            for (var axis = 0; axis < 3; axis++)
            {
                var lane = row * 3 + axis;
                var term = Arithmetic.MultiplyStoredFloat(operands[row * 4 + axis], weight);
                blended[lane] = blended[lane].Add(term);
                matrixMagnitudes[lane] = Arithmetic.Sum(matrixMagnitudes[lane], Arithmetic.Magnitude(term));
            }
        }

        for (var lane = 0; lane < blended.Length; lane++)
        {
            blended[lane] = Arithmetic.FinishSparseFloatSum(blended[lane], matrixMagnitudes[lane], 4, activeCount);
        }

        var result = new Node[6];
        for (var axis = 0; axis < 3; axis++)
        {
            result[axis] = Arithmetic.FinishSparseFloatSum(points[axis], pointMagnitudes[axis], 4, activeCount);
            result[axis + 3] = Arithmetic.DestinationDot(point, blended, axis, 3);
        }

        return result;
    }

    /// <summary>Requires exact endpoint bits for the original smooth reference and both derivatives.</summary>
    /// <param name="expected">The fully admitted original graph.</param>
    /// <param name="actual">The optionally refined graph.</param>
    private static void AssertReferenceBits(Node expected, Node actual)
    {
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Value.Low),
            BitConverter.DoubleToInt64Bits(actual.Value.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Value.High),
            BitConverter.DoubleToInt64Bits(actual.Value.High));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.First.Low),
            BitConverter.DoubleToInt64Bits(actual.First.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.First.High),
            BitConverter.DoubleToInt64Bits(actual.First.High));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Second.Low),
            BitConverter.DoubleToInt64Bits(actual.Second.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Second.High),
            BitConverter.DoubleToInt64Bits(actual.Second.High));
    }

    /// <summary>Executes actual stored arithmetic independently of every bound helper.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="palette">Four actual stored matrices.</param>
    /// <param name="weights">Unchanged stored weights.</param>
    /// <param name="matrixFirst">Whether to blend matrices before transforming.</param>
    /// <param name="fused">Whether each multiply/add pair contracts.</param>
    /// <returns>The observed destination position.</returns>
    private static Vector3 Observe(Vector3 point, float[][] palette, float[] weights, bool matrixFirst, bool fused)
    {
        float[] homogeneous = [point.X, point.Y, point.Z, 1];
        var result = Vector3.Zero;
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = 0f;
            if (matrixFirst)
            {
                for (var row = 0; row < 4; row++)
                {
                    var coefficient = 0f;
                    for (var slot = 0; slot < 4; slot++)
                    {
                        coefficient = Accumulate(coefficient, weights[slot], palette[slot][row * 4 + axis], fused);
                    }

                    sum = Accumulate(sum, homogeneous[row], coefficient, fused);
                }
            }
            else
            {
                for (var slot = 0; slot < 4; slot++)
                {
                    var transformed = 0f;
                    for (var row = 0; row < 4; row++)
                    {
                        transformed = Accumulate(transformed, homogeneous[row], palette[slot][row * 4 + axis], fused);
                    }

                    sum = Accumulate(sum, weights[slot], transformed, fused);
                }
            }

            result[axis] = sum;
        }

        return result;
    }

    /// <summary>Executes one fused operation or two independently stored Float32 operations.</summary>
    /// <param name="sum">Stored running sum.</param>
    /// <param name="left">First stored factor.</param>
    /// <param name="right">Second stored factor.</param>
    /// <param name="fused">Whether to use a fused operation.</param>
    /// <returns>The next stored sum.</returns>
    private static float Accumulate(float sum, float left, float right, bool fused)
    {
        return fused
            ? MathF.FusedMultiplyAdd(left, right, sum)
            : (float)((double)sum + (float)((double)left * right));
    }
}
