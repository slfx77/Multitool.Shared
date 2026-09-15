using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks anatomical bounds against exact indexed pose geometry and source node identities.</summary>
public sealed class PortraitRegionPoseTests
{
    /// <summary>Morphing, animation and hierarchy affect the crop, while an unreferenced outlier does not.</summary>
    [Fact]
    public void IndexedPosedGeometryExcludesUnreferencedOutliersAndRetainsFaceAnchor()
    {
        SceneVertex[] vertices = [.. Vertices(), new(new Vector3(1000), Vector3.UnitZ, Vector4.One, Vector2.Zero)];
        var target = new SceneMorphTarget("same", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX, new Vector3(1000)]);
        var mesh = new SceneMesh("same", [new ScenePrimitive("same", vertices, [0, 2, 1], morphTargets: [target])]);
        var source = new SceneDocument("fixture", "same", [new SceneDefinition("same", [1])],
            [new SceneNode("same", new SceneTrs(Vector3.UnitX, Quaternion.Identity, Vector3.One), meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateScale(2, 3, 1), [0])], [mesh],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])],
                transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [1, 0, 0, 5, 0, 0])])]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .5f, cancellationToken: TestContext.Current.CancellationToken);
        var anchor = new Vector3(7.25f, 2, .5f);

        var region = PortraitRegion.FromPose(pose, anchor, [0], TestContext.Current.CancellationToken);

        Assert.Equal(anchor, region.FaceAnchor);
        Near(new Vector3(7, 0, 0), region.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(9, 3, 0), region.HeadAndShouldersBounds.Maximum);
        Assert.True(pose.GetWorldPositions(0).Span[3].X > 1000);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Near(new Vector3(7, 0, 0), region.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(9, 3, 0), region.HeadAndShouldersBounds.Maximum);
    }

    /// <summary>Later positive slots select posed vertices; zero-weight membership cannot add distant geometry.</summary>
    /// <param name="count">The complete influence stride, including the final zero-weight slot.</param>
    /// <param name="expectedX">The independently weighted translation of the selected triangle.</param>
    [Theory]
    [InlineData(8, 4.6875f)]
    [InlineData(10, 5.75f)]
    public void CompleteInfluencesBeyondFourParticipateAndZeroWeightsDoNot(int count, float expectedX)
    {
        var joints = Enumerable.Range(0, count).ToArray();
        var selectedWeights = new float[count];
        Array.Fill(selectedWeights, 1 / 16f, 0, count - 2);
        selectedWeights[count - 2] = 1 - (count - 2) / 16f;
        var otherWeights = new float[count];
        otherWeights[0] = 1;
        var selectedInfluences = Influences(joints, selectedWeights);
        var otherInfluences = Influences(joints, otherWeights);
        var influences = new SceneSkinInfluences(count,
            selectedInfluences.JointIndices.Concat(otherInfluences.JointIndices),
            selectedInfluences.Weights.Concat(otherInfluences.Weights));
        var vertices = Vertices().Concat(Vertices().Select(vertex => vertex with { Position = vertex.Position + new Vector3(1000) }));
        var mesh = new SceneMesh("same", [new ScenePrimitive("same", vertices, [0, 1, 2, 3, 4, 5], skinInfluences: influences)]);
        var nodes = joints.Select(index => new SceneNode("same", Matrix4x4.CreateTranslation(index, 0, 0))).ToList();
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, joints));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        var source = new SceneDocument("fixture", "same", [new SceneDefinition("same", [count, count + 1])], nodes, [mesh],
            skins: [new SceneSkin("same", joints, Enumerable.Repeat(Matrix4x4.Identity, count), count)]);
        var pose = RestPose(source);

        var region = PortraitRegion.FromPose(pose, Vector3.Zero, [count - 2], TestContext.Current.CancellationToken);

        Near(new Vector3(expectedX, 0, 0), region.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(expectedX + 1, 1, 0), region.HeadAndShouldersBounds.Maximum);
        Assert.Throws<InvalidDataException>(() => PortraitRegion.FromPose(pose, Vector3.Zero,
            [count - 1], TestContext.Current.CancellationToken));
        Assert.Equal(selectedWeights, influences.Weights.Take(count));
    }

    /// <summary>Names and shared mesh indices do not alias instance-specific joint palettes or inverse binds.</summary>
    [Fact]
    public void DuplicateNamesAndSharedMeshRetainDistinctInstancePalettes()
    {
        var source = new SceneDocument("fixture", "same", [new SceneDefinition("same", [2, 3, 4])],
            [new SceneNode("same", Matrix4x4.CreateTranslation(10, 0, 0)),
             new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0)),
             new SceneNode("same", Matrix4x4.Identity, [0, 1]),
             new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
             new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 1)],
            [Triangle(Influences([0], [1]))],
            skins: [new SceneSkin("same", [0], [Matrix4x4.Identity], 0),
                new SceneSkin("same", [1], [Matrix4x4.CreateTranslation(-50, 0, 0)], 1)]);
        var pose = RestPose(source);

        var first = PortraitRegion.FromPose(pose, Vector3.Zero, [0], TestContext.Current.CancellationToken);
        var second = PortraitRegion.FromPose(pose, Vector3.Zero, [1], TestContext.Current.CancellationToken);
        var both = PortraitRegion.FromPose(pose, Vector3.Zero, [0, 1], TestContext.Current.CancellationToken);

        Near(new Vector3(10, 0, 0), first.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(11, 1, 0), first.HeadAndShouldersBounds.Maximum);
        Near(new Vector3(50, 0, 0), second.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(51, 1, 0), second.HeadAndShouldersBounds.Maximum);
        Near(new Vector3(10, 0, 0), both.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(51, 1, 0), both.HeadAndShouldersBounds.Maximum);
        Assert.Throws<InvalidDataException>(() => PortraitRegion.FromPose(pose, Vector3.Zero, [3], TestContext.Current.CancellationToken));
    }

    /// <summary>Rigid mesh nodes require explicit inclusion; selecting an ancestor does not infer descendant anatomy.</summary>
    [Fact]
    public void RigidNodesAreExplicitAndRepeatedSelectionsDoNotEnlargeBounds()
    {
        var source = new SceneDocument("fixture", "same", [new SceneDefinition("same", [0])],
            [new SceneNode("same", Matrix4x4.CreateTranslation(10, 0, 0), [1], meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0)], [Triangle()]);
        var pose = RestPose(source);

        var parent = PortraitRegion.FromPose(pose, Vector3.Zero, [0, 0], TestContext.Current.CancellationToken);
        var child = PortraitRegion.FromPose(pose, Vector3.Zero, [1], TestContext.Current.CancellationToken);
        var both = PortraitRegion.FromPose(pose, Vector3.Zero, [0, 1], TestContext.Current.CancellationToken);

        Near(new Vector3(10, 0, 0), parent.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(11, 1, 0), parent.HeadAndShouldersBounds.Maximum);
        Near(new Vector3(110, 0, 0), child.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(111, 1, 0), child.HeadAndShouldersBounds.Maximum);
        Near(new Vector3(10, 0, 0), both.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(111, 1, 0), both.HeadAndShouldersBounds.Maximum);
    }

    /// <summary>A valid source node without participating geometry does not invent bounds from its transform.</summary>
    [Fact]
    public void NodesWithoutGeometryAreRejected()
    {
        var source = new SceneDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateTranslation(10, 20, 30))], [Triangle()]);
        var pose = RestPose(source);

        Assert.Throws<InvalidDataException>(() => PortraitRegion.FromPose(pose, Vector3.Zero, [1], TestContext.Current.CancellationToken));
    }

    /// <summary>Every requested node is validated before returning bounds, including nodes after valid geometry.</summary>
    /// <param name="node">An index outside the single-node document.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void InvalidNodesAreRejected(int node)
    {
        var pose = RestPose(Single());

        Assert.Throws<ArgumentOutOfRangeException>(() => PortraitRegion.FromPose(pose, Vector3.Zero,
            [0, node], TestContext.Current.CancellationToken));
    }

    /// <summary>Absent input and an empty anatomical selection are admission failures, not full-model fallbacks.</summary>
    [Fact]
    public void NullInputsAndEmptySelectionAreRejected()
    {
        var pose = RestPose(Single());

        Assert.Throws<ArgumentNullException>(() => PortraitRegion.FromPose(null!, Vector3.Zero, [0], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PortraitRegion.FromPose(pose, Vector3.Zero, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PortraitRegion.FromPose(pose, Vector3.Zero, [], TestContext.Current.CancellationToken));
    }

    /// <summary>Allocation without a successful evaluation cannot supply a partially initialized portrait region.</summary>
    [Fact]
    public void UnpublishedPoseIsRejectedWithoutPublishing()
    {
        var pose = new ScenePoseEvaluator(Single()).CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Throws<InvalidOperationException>(() => PortraitRegion.FromPose(pose, Vector3.Zero, [0], TestContext.Current.CancellationToken));

        Assert.False(pose.HasPose);
        Assert.Equal(0, pose.Version);
        Assert.Empty(pose.WorldMatrices.ToArray());
    }

    /// <summary>A canceled request preserves the complete published sample, its borrowed positions and evaluator state.</summary>
    [Fact]
    public void PreCancellationLeavesPublishedWorkspaceUnchanged()
    {
        var target = new SceneMorphTarget("same", [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY]);
        var source = Single([new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])],
            transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 4, 0, 0])])],
            Triangle(targets: [target]));
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .5f, cancellationToken: TestContext.Current.CancellationToken);
        var positions = pose.GetWorldPositions(0);
        var expectedPositions = positions.ToArray();
        var local = pose.LocalMatrices.ToArray();
        var world = pose.WorldMatrices.ToArray();
        var weights = pose.GetMorphWeights(0).ToArray();
        var version = pose.Version;
        var presentationTime = pose.PresentationTimeSeconds;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() => PortraitRegion.FromPose(pose, Vector3.Zero, [0], canceled.Token));

        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Equal(version, pose.Version);
        Assert.Equal(0, pose.ClipIndex);
        Assert.Equal(.5f, pose.SampleTimeSeconds);
        Assert.Equal(presentationTime, pose.PresentationTimeSeconds);
        Assert.Equal(expectedPositions, positions.ToArray());
        Assert.Equal(expectedPositions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(local, pose.LocalMatrices.ToArray());
        Assert.Equal(world, pose.WorldMatrices.ToArray());
        Assert.Equal(weights, pose.GetMorphWeights(0).ToArray());
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(version + 1, pose.Version);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Evaluates one source's rest state using the same owned pose path as native scene consumers.</summary>
    /// <param name="source">The exact indexed fixture document.</param>
    /// <returns>A published pose owned by its evaluator.</returns>
    private static ScenePoseWorkspace RestPose(SceneDocument source)
    {
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        return pose;
    }
}
