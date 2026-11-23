// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-byte ownership, interpretation admission and actual pose dispatch.</summary>
public sealed class SceneGranny2SkinInfluenceTests
{
    /// <summary>Copied source rows preserve zeros, repeats and the reciprocal-multiply bit pattern.</summary>
    [Fact]
    public void FactoryRetainsOwnedOrderedBytesAndNativeDecodedBits()
    {
        int[] indices = [3, 1, 3, 2];
        byte[] bytes = [3, 64, 0, 8];
        var source = SceneSkinInfluences.FromGranny2FourWeightSse(indices, bytes);
        indices[0] = 99;
        bytes[0] = 255;
        Assert.Equal(4, source.InfluencesPerVertex);
        Assert.Equal([3, 1, 3, 2], source.JointIndices);
        Assert.Equal(new byte[] { 3, 64, 0, 8 }, source.Granny2FourWeightBytes);
        Assert.Equal(0x3c40c0c2, BitConverter.SingleToInt32Bits(source.Weights[0]));
        Assert.Null(new SceneSkinInfluences(1, [0], [1]).Granny2FourWeightBytes);
        Assert.Throws<NotSupportedException>(() => ((IList<byte>)source.Granny2FourWeightBytes!)[0] = 5);
    }

    /// <summary>Invalid source shapes and negative zero-weight joint indices never become a typed policy.</summary>
    [Fact]
    public void FactoryRejectsMalformedRows()
    {
        Assert.Throws<ArgumentNullException>(() => SceneSkinInfluences.FromGranny2FourWeightSse(null!, []));
        Assert.Throws<ArgumentNullException>(() => SceneSkinInfluences.FromGranny2FourWeightSse([], null!));
        Assert.Throws<ArgumentException>(() => SceneSkinInfluences.FromGranny2FourWeightSse([0], [255]));
        Assert.Throws<ArgumentException>(() => SceneSkinInfluences.FromGranny2FourWeightSse([0, 0, 0, 0], []));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinInfluences.FromGranny2FourWeightSse([0, 0, 0, -1], [255, 0, 0, 0]));
    }

    /// <summary>Pose admission accepts the declared ordered policy while ordinary writers must explicitly lower it.</summary>
    [Fact]
    public void PoseAndStructureRetainRawNonunitRepeatedSlotsButLegacyRefuses()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([128, 64, 0, 0]);
        SceneValidation.ValidateStructure(source, token);
        SceneValidation.ValidatePose(source, token);
        Assert.Contains("Granny 2",
            Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(source, token)).Message,
            StringComparison.Ordinal);
        // An ordinary unnormalized skin remains unsupported by the existing pose policy.
        var generic = Document([128, 64, 0, 0], false);
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(generic, token));
    }

    /// <summary>
    ///     The production evaluator uses translation-first Float32 stores and keeps publication coherent across
    ///     cancellation.
    /// </summary>
    [Fact]
    public void PoseUsesQualifiedArithmeticWithoutDoubleAccumulation()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(Document([255, 0, 0, 0]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        // ((1 + 2^24) + 1) - 2^24 = 0. Generic double accumulation produces 2.
        // Both small terms are lost at the required Float32 stores.
        var positions = pose.GetWorldPositions(0).ToArray();
        Assert.Equal(new Vector3(0, 1, 1), positions[0]);
        Assert.Equal(new Vector3(-16777214, 1, 1), positions[1]);
        var version = pose.Version;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, canceled.Token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateRest(pose, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>A zero-weight source lane still belongs to the validated palette domain.</summary>
    [Fact]
    public void PoseRejectsOutOfRangeZeroWeightSlot()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([255, 0, 0, 0], lastJoint: 1);
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(source, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(source, token));
    }

    /// <summary>Creates one skin with distinguishable translation order and complete four-slot triangle rows.</summary>
    /// <param name="weights">The four bytes repeated for each vertex.</param>
    /// <param name="raw">Whether to declare native byte arithmetic or the generic decoded projection.</param>
    /// <param name="lastJoint">A final slot used to test validation of zero contributions.</param>
    /// <returns>The complete synthetic immutable source.</returns>
    private static ModelDocument Document(byte[] weights, bool raw = true, int lastJoint = 0)
    {
        int[] indices = [0, 0, 0, lastJoint, 0, 0, 0, lastJoint, 0, 0, 0, lastJoint];
        var allWeights = Enumerable.Repeat(weights, 3).SelectMany(static row => row).ToArray();
        var influences =
            raw
                ? SceneSkinInfluences.FromGranny2FourWeightSse(indices, allWeights)
                : new SceneSkinInfluences(4, indices, allWeights.Select(static weight => weight / 255f));
        var matrix = new Matrix4x4(16777216, 0, 0, 0, 1, 1, 0, 0, -16777216, 0, 1, 0, 1, 0, 0, 1);
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.One, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(0, 1, 1), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ],
            [0, 1, 2], skinInfluences: influences);
        return new ModelDocument("fixture", "raw skin", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("joint", matrix), new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("mesh", [primitive])], skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])]);
    }
}
