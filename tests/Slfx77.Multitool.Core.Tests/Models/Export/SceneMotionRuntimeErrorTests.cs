// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks that completed runtime images tighten errors while retaining each smooth motion reference.</summary>
public sealed class SceneMotionRuntimeErrorTests
{
    /// <summary>An asymmetric image still owes its full distance from every admitted ideal reference value.</summary>
    [Fact]
    public void AsymmetricImageRetainsCarriedErrorAndReferenceBits()
    {
        var phase = MatrixNodes(Matrix4x4.Identity, 0);
        phase[12] = new Node(Bound.FromBounds(10, 11), Bound.FromBounds(-0d, 2), Bound.Exact(-3), 5);
        var original = phase[12];
        var components = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        components[12] = Bound.FromBounds(10.25, 10.5);

        SceneMotionRuntimeImages.ContractErrors(phase, new SceneAffineMatrixEnvelope(components),
            TestContext.Current.CancellationToken);

        AssertReferenceBits(original, phase[12]);
        Assert.InRange(phase[12].Error, .75, .750000000001);
        foreach (var reference in new[] { 10d, 10.5, 11 })
        foreach (var stored in new[] { 10.25, 10.5 })
        {
            Assert.InRange(Math.Abs(stored - reference), 0, phase[12].Error);
        }
    }

    /// <summary>The same complete runtime image must not collapse the distinct full, start, or end reference graphs.</summary>
    [Fact]
    public void EndpointPhasesKeepTheirOwnValuesAndDerivatives()
    {
        var nodes = new[]
        {
            new Node(Bound.FromBounds(0, .25), Bound.FromBounds(-1, 1), Bound.Exact(-2), .5),
            new Node(Bound.Exact(0), Bound.Exact(1), Bound.Exact(-2), .5),
            new Node(Bound.Exact(0), Bound.Exact(-1), Bound.Exact(-2), .5)
        };
        var image = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(.125f, 0, 0));
        foreach (var original in nodes)
        {
            var phase = MatrixNodes(Matrix4x4.Identity, 0);
            phase[12] = original;
            SceneMotionRuntimeImages.ContractErrors(phase, image, TestContext.Current.CancellationToken);
            AssertReferenceBits(original, phase[12]);
            Assert.InRange(phase[12].Error, .125, .125000000001);
        }
    }

    /// <summary>A late invalid or contradictory lane prevents publication of every earlier successful contraction.</summary>
    /// <param name="nonfinite">Uses a nonfinite original error instead of an empty image intersection.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LateOptionalFailureLeavesEveryLaneUnchanged(bool nonfinite)
    {
        var phase = MatrixNodes(Matrix4x4.Identity, .5);
        phase[14] = nonfinite
            ? new Node(Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), double.PositiveInfinity)
            : Node.Constant(100);
        var original = phase.ToArray();

        SceneMotionRuntimeImages.ContractErrors(phase, SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity),
            TestContext.Current.CancellationToken);

        AssertNodesUnchanged(original, phase);
    }

    /// <summary>Cancellation propagates without mutation, while incomplete and oversized matrices remain invalid.</summary>
    [Fact]
    public void CancellationAndCardinalityRetainTheirOriginalContracts()
    {
        var phase = MatrixNodes(Matrix4x4.Identity, .5);
        var original = phase.ToArray();
        var image = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var canceled = new CancellationToken(true);
        var error = Assert.Throws<OperationCanceledException>(() =>
            SceneMotionRuntimeImages.ContractErrors(phase, image, canceled));
        Assert.Equal(canceled, error.CancellationToken);
        AssertNodesUnchanged(original, phase);
        Assert.Throws<ArgumentException>(() => SceneMotionRuntimeImages.ContractErrors(new Node[15], image,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneMotionRuntimeImages.ContractErrors(new Node[17], image,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Matching constant-joint images improve the actual motion result and all six owned phase arrays.</summary>
    [Fact]
    public void ConstructorContractsBothExecutionsAndEveryPhaseBeforeRefiningPositions()
    {
        Matrix4x4[] matrices = [Matrix4x4.Identity, Matrix4x4.CreateTranslation(4, -2, 1)];
        var original = Phases(matrices, .25);
        var written = Phases(matrices, .25);
        var before = Phases(matrices, .25);
        var source = new SceneSourcePoseEnclosure(new ModelDocument("synthetic", "constant joints", [], [], []),
            null, 0, 1, [], [], [], [], ReadOnlyMemory<int>.Empty);
        var baseline = new SceneGranny2SkinMotion(source, Phases(matrices, .25), Phases(matrices, .25), null);
        var joints = matrices.Select(matrix => new SceneSkinPositionJoint(MatrixNodes(matrix, 0),
            MatrixNodes(matrix, 0), SceneAffineMatrixEnvelope.FromMatrix(matrix),
            SceneAffineMatrixEnvelope.FromMatrix(matrix), null)).ToArray();
        var palette = new SceneSkinPositionPalette(joints, null);
        var motion = new SceneGranny2SkinMotion(source, original, written, null, palette,
            TestContext.Current.CancellationToken);

        foreach (var execution in new[] { original, written })
        {
            for (var phase = 0; phase < 3; phase++)
            for (var lane = 0; lane < execution[phase].Length; lane++)
            {
                AssertReferenceBits(before[phase][lane], execution[phase][lane]);
                Assert.InRange(execution[phase][lane].Error, 0, 1e-12);
            }
        }

        int[] indices = [1, 0, 1, 0];
        byte[] rawWeights = [255, 0, 0, 0];
        float[] writtenWeights = [1, 0, 0, 0];
        var point = new Vector3(1, 2, 3);
        var previous = baseline.Refine(indices, rawWeights, writtenWeights, point, 10,
            TestContext.Current.CancellationToken);
        var refined = motion.Refine(indices, rawWeights, writtenWeights, point, 10,
            TestContext.Current.CancellationToken);
        Assert.InRange(refined, 0, .001);
        Assert.True(previous > refined * 100);
        var actualSource = SceneGranny2SkinMath.TransformPosition(point, indices, rawWeights, matrices,
            TestContext.Current.CancellationToken);
        var actualWritten = Vector3.Transform(point, matrices[1]);
        Assert.InRange(Vector3.Distance(actualSource, actualWritten), 0, refined);
    }

    /// <summary>Creates independent full, start, and end arrays for the same literal constant joint palettes.</summary>
    /// <param name="matrices">Complete stored matrices shared by both synthetic executions.</param>
    /// <param name="error">Conservative independent error on each non-border matrix lane.</param>
    /// <returns>Three exclusively owned arrays suitable for the motion constructor.</returns>
    private static Node[][] Phases(Matrix4x4[] matrices, double error)
    {
        return
        [
            matrices.SelectMany(matrix => MatrixNodes(matrix, error)).ToArray(),
            matrices.SelectMany(matrix => MatrixNodes(matrix, error)).ToArray(),
            matrices.SelectMany(matrix => MatrixNodes(matrix, error)).ToArray()
        ];
    }

    /// <summary>Preserves a matrix's exact affine border while assigning conservative error to its remaining lanes.</summary>
    /// <param name="matrix">The independently known stored constant matrix.</param>
    /// <param name="error">The admitted runtime uncertainty for non-border lanes.</param>
    /// <returns>Sixteen constant smooth references with zero derivatives.</returns>
    private static Node[] MatrixNodes(Matrix4x4 matrix, double error)
    {
        return SceneAffineMatrixEnvelope.FromMatrix(matrix).Components
            .Select((value, lane) => new Node(value, Bound.Exact(0), Bound.Exact(0), (lane & 3) == 3 ? 0 : error))
            .ToArray();
    }

    /// <summary>Requires complete rollback, including the error bits of nonfinite optional evidence.</summary>
    /// <param name="expected">The original array captured before attempting contraction.</param>
    /// <param name="actual">The same owned array after the attempted operation.</param>
    private static void AssertNodesUnchanged(Node[] expected, Node[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            AssertReferenceBits(expected[lane], actual[lane]);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Error),
                BitConverter.DoubleToInt64Bits(actual[lane].Error));
        }
    }

    /// <summary>Compares every ideal-reference endpoint without conflating signed-zero bit patterns.</summary>
    /// <param name="expected">The original smooth reference and its two derivatives.</param>
    /// <param name="actual">The reference after independent runtime-error contraction.</param>
    private static void AssertReferenceBits(Node expected, Node actual)
    {
        AssertIntervalBits(expected.Value, actual.Value);
        AssertIntervalBits(expected.First, actual.First);
        AssertIntervalBits(expected.Second, actual.Second);
    }

    /// <summary>Requires exact retention of both endpoints of one ideal interval.</summary>
    /// <param name="expected">Original bounds.</param>
    /// <param name="actual">Returned bounds.</param>
    private static void AssertIntervalBits(Bound expected, Bound actual)
    {
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Low), BitConverter.DoubleToInt64Bits(actual.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.High), BitConverter.DoubleToInt64Bits(actual.High));
    }
}
