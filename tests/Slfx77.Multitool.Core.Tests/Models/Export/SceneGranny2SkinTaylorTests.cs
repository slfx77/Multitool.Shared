// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks original four-slot skin execution against independent polynomial derivatives and rounding witnesses.</summary>
public sealed class SceneGranny2SkinTaylorTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly byte[] SingleWeight = [255, 0, 0, 0];
    private static readonly double Reciprocal = BitConverter.Int32BitsToSingle(0x3b808081);

    /// <summary>Duplicate and zero slots retain a nonunit byte sum and independently expanded moving-matrix derivatives.</summary>
    [Fact]
    public void MovingMatricesRetainIndependentReferenceDerivativesAndNativeExecution()
    {
        int[] indices = [0, 1, 0, 1];
        byte[] weights = [10, 20, 0, 30];
        var point = new Vector3(2, -3, .5f);
        var token = TestContext.Current.CancellationToken;
        var palette = MovingPalette(Node.Parameter(Bound.FromBounds(.125, .875), 0));
        var original = palette.ToArray();
        var result = Sentinels();
        SceneGranny2SkinTaylor.TransformPosition(point, indices, weights, palette, result, token);
        for (var sample = 1; sample <= 7; sample++)
        {
            var time = sample / 8f;
            var actual = SceneGranny2SkinMath.TransformPosition(point, indices, weights, Matrices(time), token);
            AssertRuntime(result, actual);
            var singleton = new Node[3];
            SceneGranny2SkinTaylor.TransformPosition(point, indices, weights,
                MovingPalette(Node.Parameter(Bound.Exact(time), 0)), singleton, token);
            // Point images are A=(2+2t+t^2, -6-t, .5+3t), B=(-2+2t, -3+t^2, 1-.5t).
            // Original slots therefore give reciprocal*(10*A+50*B), without normalizing the byte sum of 60.
            AssertReference(singleton[0], Reciprocal * (-80 + 120 * time + 10 * time * time),
                Reciprocal * (120 + 20 * time), 20 * Reciprocal);
            AssertReference(singleton[1], Reciprocal * (-210 - 10 * time + 50 * time * time),
                Reciprocal * (-10 + 100 * time), 100 * Reciprocal);
            AssertReference(singleton[2], Reciprocal * (55 + 5 * time), 5 * Reciprocal, 0);
            AssertRuntime(singleton, actual);
        }

        Assert.Equal(original, palette);
        Assert.Equal(Node.Constant(104), result[3]);
    }

    /// <summary>The exact reference uses the stored native reciprocal while its error contains the actual byte product.</summary>
    /// <param name="weight">The unchanged original byte.</param>
    /// <param name="expectedBits">Independent native rounded product bits.</param>
    [Theory]
    [InlineData(3, 0x3c40c0c2)]
    [InlineData(7, 0x3ce0e0e2)]
    public void StoredReciprocalAndByteRoundingRemainSeparate(byte weight, int expectedBits)
    {
        byte[] weights = [weight, 0, 0, 0];
        var result = new Node[3];
        SceneGranny2SkinTaylor.TransformPosition(Vector3.UnitX, SameJoint, weights,
            MatrixNodes(Matrix4x4.Identity), result, TestContext.Current.CancellationToken);
        AssertReference(result[0], weight * Reciprocal, 0, 0);
        AssertRuntime(result, new Vector3(BitConverter.Int32BitsToSingle(expectedBits), 0, 0));
    }

    /// <summary>Each stored adjacent pair contributes its own loss before the native second-pair-plus-first-pair reduction.</summary>
    /// <param name="last">The last original matrix translation.</param>
    /// <param name="expected">The independent rounded native result.</param>
    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(1f, 1f)]
    public void PairCancellationIsCoveredByRuntimeError(float last, float expected)
    {
        int[] indices = [0, 1, 2, 3];
        byte[] weights = [255, 255, 255, 255];
        var palette = MatrixNodes(Matrix4x4.CreateTranslation(16777216, 0, 0), Matrix4x4.CreateTranslation(1, 0, 0),
            Matrix4x4.CreateTranslation(-16777216, 0, 0), Matrix4x4.CreateTranslation(last, 0, 0));
        var result = new Node[3];
        SceneGranny2SkinTaylor.TransformPosition(Vector3.Zero, indices, weights, palette, result,
            TestContext.Current.CancellationToken);
        AssertReference(result[0], (1d + last) * 255 * Reciprocal, 0, 0);
        AssertRuntime(result, new Vector3(expected, 0, 0));
    }

    /// <summary>
    ///     Translation enters before the ordered products, and the lost unit remains error rather than a derivative
    ///     change.
    /// </summary>
    [Fact]
    public void TranslationFirstStoreLossIsCarriedSeparately()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = 16777216;
        matrix.M21 = -16777216;
        matrix.M31 = 1;
        matrix.M41 = 1;
        var result = new Node[3];
        SceneGranny2SkinTaylor.TransformPosition(Vector3.One, SameJoint, SingleWeight, MatrixNodes(matrix), result,
            TestContext.Current.CancellationToken);
        // The smooth dot is 2, whereas ((1 + 2^24) + -2^24) + 1 stores as 1 in the native kernel.
        AssertReference(result[0], 2 * 255 * Reciprocal, 0, 0);
        AssertRuntime(result, Vector3.One);
        Assert.True(result[0].Error >= 1);
    }

    /// <summary>Incoming palette errors propagate through repeated slots without changing any reference derivative.</summary>
    [Fact]
    public void PaletteRuntimeErrorSurvivesDuplicateContributions()
    {
        byte[] weights = [255, 255, 0, 0];
        var reference = MatrixNodes(Matrix4x4.Identity);
        reference[12] = Node.Parameter(Bound.Exact(.5), 0);
        var uncertain = reference.ToArray();
        uncertain[12] = new Node(reference[12].Value, reference[12].First, reference[12].Second, .125);
        var exactResult = new Node[3];
        var result = new Node[3];
        var token = TestContext.Current.CancellationToken;
        SceneGranny2SkinTaylor.TransformPosition(Vector3.Zero, SameJoint, weights, reference, exactResult, token);
        SceneGranny2SkinTaylor.TransformPosition(Vector3.Zero, SameJoint, weights, uncertain, result, token);
        Assert.Equal(exactResult[0].Value, result[0].Value);
        Assert.Equal(exactResult[0].First, result[0].First);
        Assert.Equal(exactResult[0].Second, result[0].Second);
        AssertReference(result[0], 255 * Reciprocal, 510 * Reciprocal, 0);
        Assert.True(result[0].Error > exactResult[0].Error);
        Assert.True(result[0].Error >= .25);
        foreach (var translation in new[] { .375f, .625f })
        {
            Matrix4x4[] actualPalette = [Matrix4x4.CreateTranslation(translation, 0, 0)];
            AssertRuntime(result,
                SceneGranny2SkinMath.TransformPosition(Vector3.Zero, SameJoint, weights, actualPalette, token));
        }
    }

    /// <summary>All-zero original weights retain a zero reference and enclose the finite native result without normalization.</summary>
    [Fact]
    public void AllZeroWeightsPreserveZeroReference()
    {
        byte[] weights = [0, 0, 0, 0];
        var result = new Node[3];
        SceneGranny2SkinTaylor.TransformPosition(Vector3.One, SameJoint, weights,
            MovingPalette(Node.Parameter(Bound.FromBounds(.125, .875), 0)), result,
            TestContext.Current.CancellationToken);
        foreach (var lane in result)
        {
            AssertReference(lane, 0, 0, 0);
        }

        AssertRuntime(result, Vector3.Zero);
    }

    /// <summary>A zero-weight slot still has to address the original palette and cannot publish on failure.</summary>
    /// <param name="invalidIndex">An index outside the one-matrix palette.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ZeroWeightSlotsStillValidateOriginalIndices(int invalidIndex)
    {
        int[] indices = [0, 0, 0, invalidIndex];
        var result = Sentinels();
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SkinTaylor.TransformPosition(Vector3.One,
            indices, SingleWeight, MatrixNodes(Matrix4x4.Identity), result, TestContext.Current.CancellationToken));
        Assert.Equal(Sentinels(), result);
    }

    /// <summary>Every referenced lane and every zero-weight intermediate must remain finite before any result is published.</summary>
    [Fact]
    public void ZeroWeightValidationAndArithmeticFailuresPreserveDestination()
    {
        int[] indices = [0, 0, 0, 1];
        var invalid = MatrixNodes(Matrix4x4.Identity, Matrix4x4.Identity);
        invalid[31] = Node.Constant(double.NaN);
        var overflow = MatrixNodes(Matrix4x4.Identity, Matrix4x4.CreateScale(float.MaxValue));
        var result = Sentinels();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => SceneGranny2SkinTaylor.TransformPosition(Vector3.One,
            indices, SingleWeight, invalid, result, token));
        Assert.Throws<NotSupportedException>(() => SceneGranny2SkinTaylor.TransformPosition(new Vector3(2, 0, 0),
            indices, SingleWeight, overflow, result, token));
        Assert.Equal(Sentinels(), result);
    }

    /// <summary>Malformed shapes and canceled work cannot change any destination lane.</summary>
    [Fact]
    public void InvalidShapesAndCancellationPreserveDestination()
    {
        var palette = MatrixNodes(Matrix4x4.Identity);
        var result = Sentinels();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinTaylor.TransformPosition(new Vector3(float.NaN, 0, 0),
            SameJoint, SingleWeight, palette, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinTaylor.TransformPosition(Vector3.One,
            SameJoint.AsSpan(0, 3), SingleWeight, palette, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinTaylor.TransformPosition(Vector3.One,
            SameJoint, SingleWeight.AsSpan(0, 3), palette, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinTaylor.TransformPosition(Vector3.One,
            SameJoint, SingleWeight, palette.AsSpan(0, 15), result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinTaylor.TransformPosition(Vector3.One,
            SameJoint, SingleWeight, palette, result.AsSpan(0, 2), token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => SceneGranny2SkinTaylor.TransformPosition(
            Vector3.One, [], [], [], result, canceled)).CancellationToken);
        Assert.Equal(Sentinels(), result);
    }

    /// <summary>Constructs two literal affine matrix paths whose point images can be expanded independently.</summary>
    /// <param name="time">The unchanged stored fixture time.</param>
    /// <returns>The two original matrices.</returns>
    private static Matrix4x4[] Matrices(float time)
    {
        return
        [
            new(1 + time, 0, 0, 0, 0, 2, 0, 0, 0, 0, 1, 0, time * time, -time, 3 * time, 1),
            new(-1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 2 + time, 0, 2 * time, time * time, -time, 1)
        ];
    }

    /// <summary>Retains the same two matrix paths with explicit storage and derivatives in their common time.</summary>
    /// <param name="time">The smooth common parameter.</param>
    /// <returns>Two consecutive matrix certificates.</returns>
    private static Node[] MovingPalette(Node time)
    {
        var result = MatrixNodes(Matrices(0));
        var square = time.Multiply(time).StoreFloat32();
        var negative = Node.Constant(0).Subtract(time).StoreFloat32();
        result[0] = Node.Constant(1).Add(time).StoreFloat32();
        result[12] = result[29] = square;
        result[13] = result[30] = negative;
        result[14] = Node.Constant(3).Multiply(time).StoreFloat32();
        result[26] = Node.Constant(2).Add(time).StoreFloat32();
        result[28] = Node.Constant(2).Multiply(time).StoreFloat32();
        return result;
    }

    /// <summary>Packs unchanged literal matrix components without performing a matrix operation.</summary>
    /// <param name="matrices">The finite fixture matrices.</param>
    /// <returns>Consecutive row-major constant certificates.</returns>
    private static Node[] MatrixNodes(params Matrix4x4[] matrices)
    {
        var result = new Node[matrices.Length * 16];
        for (var matrix = 0; matrix < matrices.Length; matrix++)
        for (var lane = 0; lane < 16; lane++)
        {
            result[matrix * 16 + lane] = Node.Constant(matrices[matrix][lane / 4, lane % 4]);
        }

        return result;
    }

    /// <summary>Requires all native position components to lie in finite runtime envelopes.</summary>
    /// <param name="nodes">Three completed certificates.</param>
    /// <param name="actual">The independent stored native result.</param>
    private static void AssertRuntime(Node[] nodes, Vector3 actual)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(nodes[axis].IsFinite);
            Assert.InRange(actual[axis], nodes[axis].LowInclusive, nodes[axis].HighInclusive);
        }
    }

    /// <summary>Checks literal polynomial values and narrow derivative enclosures without differentiating rounded execution.</summary>
    /// <param name="node">A completed certificate.</param>
    /// <param name="value">The independent reference value.</param>
    /// <param name="first">The independent first derivative.</param>
    /// <param name="second">The independent second derivative.</param>
    private static void AssertReference(Node node, double value, double first, double second)
    {
        Assert.InRange(value, node.Value.Low, node.Value.High);
        Assert.InRange(first, node.First.Low, node.First.High);
        Assert.InRange(second, node.Second.Low, node.Second.High);
        Assert.InRange(node.First.High - node.First.Low, 0, 1e-9);
        Assert.InRange(node.Second.High - node.Second.Low, 0, 1e-9);
    }

    /// <summary>Creates publication sentinels, including one trailing destination lane.</summary>
    /// <returns>Four exact constants.</returns>
    private static Node[] Sentinels()
    {
        return Enumerable.Range(101, 4).Select(static value => Node.Constant(value)).ToArray();
    }
}
