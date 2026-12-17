using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks anatomical bounds against exact indexed pose geometry and source node identities.</summary>
public sealed class PortraitRegionPoseTests
{
    /// <summary>Depth-diagonal geometry fits its actual screen extents instead of the larger projected world box.</summary>
    /// <param name="aspect">Output width divided by height.</param>
    /// <param name="rotated">Whether to cyclically rotate the game coordinate system and actor axes.</param>
    /// <param name="orientation">Explicit camera recipe used by both independent geometry and region measurement.</param>
    [Theory]
    [InlineData(.5f, false, PortraitFramingOrientation.CharacterFacingRight)]
    [InlineData(1f, false, PortraitFramingOrientation.CharacterFacingRight)]
    [InlineData(2f, false, PortraitFramingOrientation.CharacterFacingRight)]
    [InlineData(1f, true, PortraitFramingOrientation.CharacterFacingRight)]
    [InlineData(.5f, false, PortraitFramingOrientation.ObjectFrontLowerLeft)]
    [InlineData(2f, false, PortraitFramingOrientation.ObjectFrontLowerLeft)]
    [InlineData(1f, true, PortraitFramingOrientation.ObjectFrontLowerLeft)]
    public void OrientedGeometryCropAvoidsWorldBoxInflationAndPreservesFullDepth(float aspect, bool rotated,
        PortraitFramingOrientation orientation)
    {
        var source = DiagonalScene(rotated, orientation);
        var pose = RestPose(source);
        var anchor = RotateAxes(new Vector3(3, 7, -2), rotated);
        var facing = RotateAxes(Vector3.UnitZ, rotated);
        var up = RotateAxes(Vector3.UnitY, rotated);
        var fullBounds = new Bounds3(new Vector3(-100), new Vector3(100));
        var region = PortraitRegion.FromPose(pose, anchor, [0], facing, up, orientation,
            TestContext.Current.CancellationToken);
        var legacy = PortraitRegion.FromPose(pose, anchor, [0], TestContext.Current.CancellationToken);

        var frame = PortraitFraming.Create(fullBounds, facing, up, aspect, .01, region, orientation);
        var legacyFrame = PortraitFraming.Create(fullBounds, facing, up, aspect, .01, legacy, orientation);

        Assert.Equal(anchor, region.FaceAnchor);
        Assert.Equal(legacy.HeadAndShouldersBounds.Minimum, region.HeadAndShouldersBounds.Minimum);
        Assert.Equal(legacy.HeadAndShouldersBounds.Maximum, region.HeadAndShouldersBounds.Maximum);
        Assert.InRange(Math.Abs(frame.Lens.VerticalExtent - 2.2 * Math.Max(1, 2 / aspect)), 0, .0001);
        Assert.True(legacyFrame.Lens.VerticalExtent > frame.Lens.VerticalExtent * 3);
        Assert.Equal(legacyFrame.Lens.Near, frame.Lens.Near);
        Assert.Equal(legacyFrame.Lens.Far, frame.Lens.Far);
        var projectedFace = Vector4.Transform(new Vector4(anchor, 1), frame.ViewProjection);
        Assert.InRange(Math.Abs(projectedFace.X), 0, .00001f);
        Assert.InRange(Math.Abs(projectedFace.Y), 0, .00001f);
        foreach (var position in pose.GetWorldPositions(0).Span)
        {
            var projected = Vector4.Transform(new Vector4(position, 1), frame.ViewProjection);
            Assert.InRange(projected.X, -1, 1);
            Assert.InRange(projected.Y, -1, 1);
            Assert.InRange(projected.Z, 0, 1);
        }

        AssertFullDepth(frame, fullBounds);
    }

    /// <summary>The region owns its oriented extrema and remains unchanged after the pose's buffers are recycled.</summary>
    [Fact]
    public void OrientedRegionRetainsItsSnapshotAfterSubsequentPosePublications()
    {
        var evaluator = new ScenePoseEvaluator(DiagonalScene(false));
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        var anchor = new Vector3(3, 7, -2);
        var region = PortraitRegion.FromPose(pose, anchor, [0], Vector3.UnitZ, Vector3.UnitY,
            TestContext.Current.CancellationToken);
        var fullBounds = new Bounds3(new Vector3(-100), new Vector3(100));
        var before = PortraitFraming.Create(fullBounds, Vector3.UnitZ, Vector3.UnitY, 1, .01, region);
        var minimum = region.HeadAndShouldersBounds.Minimum;
        var maximum = region.HeadAndShouldersBounds.Maximum;
        evaluator.EvaluateClip(pose, 0, .5f, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);

        var after = PortraitFraming.Create(fullBounds, Vector3.UnitZ, Vector3.UnitY, 1, .01, region);
        var moved = PortraitRegion.FromPose(pose, anchor + new Vector3(40, 0, 0), [0],
            Vector3.UnitZ, Vector3.UnitY, TestContext.Current.CancellationToken);

        Assert.Equal(before.ViewProjection, after.ViewProjection);
        Assert.Equal(before.Lens.VerticalExtent, after.Lens.VerticalExtent);
        Assert.Equal(minimum, region.HeadAndShouldersBounds.Minimum);
        Assert.Equal(maximum, region.HeadAndShouldersBounds.Maximum);
        Near(minimum + new Vector3(40, 0, 0), moved.HeadAndShouldersBounds.Minimum);
        Near(maximum + new Vector3(40, 0, 0), moved.HeadAndShouldersBounds.Maximum);
    }

    /// <summary>Morphing, animation and hierarchy affect the crop, while an unreferenced outlier does not.</summary>
    [Fact]
    public void IndexedPosedGeometryExcludesUnreferencedOutliersAndRetainsFaceAnchor()
    {
        SceneVertex[] vertices = [.. Vertices(), new(new Vector3(1000), Vector3.UnitZ, Vector4.One, Vector2.Zero)];
        var target = new SceneMorphTarget("same", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX, new Vector3(1000)]);
        var mesh = new SceneMesh("same", [new ScenePrimitive("same", vertices, [0, 2, 1], morphTargets: [target])]);
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [1])],
            [
                new SceneNode("same", new SceneTrs(Vector3.UnitX, Quaternion.Identity, Vector3.One), meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateScale(2, 3, 1), [0])
            ], [mesh],
            animations:
            [
                new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])],
                    transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [1, 0, 0, 5, 0, 0])])
            ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .5f, TestContext.Current.CancellationToken);
        var anchor = new Vector3(7.25f, 2, .5f);

        var region = PortraitRegion.FromPose(pose, anchor, [0], TestContext.Current.CancellationToken);

        Assert.Equal(anchor, region.FaceAnchor);
        Near(new Vector3(7, 0, 0), region.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(9, 3, 0), region.HeadAndShouldersBounds.Maximum);
        Assert.True(pose.GetWorldPositions(0).Span[3].X > 1000);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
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
        var vertices = Vertices()
            .Concat(Vertices().Select(vertex => vertex with { Position = vertex.Position + new Vector3(1000) }));
        var mesh = new SceneMesh("same",
            [new ScenePrimitive("same", vertices, [0, 1, 2, 3, 4, 5], skinInfluences: influences)]);
        var nodes = joints.Select(index => new SceneNode("same", Matrix4x4.CreateTranslation(index, 0, 0))).ToList();
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, joints));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [count, count + 1])], nodes,
            [mesh],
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
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [2, 3, 4])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(10, 0, 0)),
                new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0)),
                new SceneNode("same", Matrix4x4.Identity, [0, 1]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 1)
            ],
            [Triangle(Influences([0], [1]))],
            skins:
            [
                new SceneSkin("same", [0], [Matrix4x4.Identity], 0),
                new SceneSkin("same", [1], [Matrix4x4.CreateTranslation(-50, 0, 0)], 1)
            ]);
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
        Assert.Throws<InvalidDataException>(() =>
            PortraitRegion.FromPose(pose, Vector3.Zero, [3], TestContext.Current.CancellationToken));
    }

    /// <summary>Rigid mesh nodes require explicit inclusion; selecting an ancestor does not infer descendant anatomy.</summary>
    [Fact]
    public void RigidNodesAreExplicitAndRepeatedSelectionsDoNotEnlargeBounds()
    {
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0])],
        [
            new SceneNode("same", Matrix4x4.CreateTranslation(10, 0, 0), [1], 0),
            new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0)
        ], [Triangle()]);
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
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
        [
            new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
            new SceneNode("same", Matrix4x4.CreateTranslation(10, 20, 30))
        ], [Triangle()]);
        var pose = RestPose(source);

        Assert.Throws<InvalidDataException>(() =>
            PortraitRegion.FromPose(pose, Vector3.Zero, [1], TestContext.Current.CancellationToken));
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

        Assert.Throws<ArgumentNullException>(() =>
            PortraitRegion.FromPose(null!, Vector3.Zero, [0], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            PortraitRegion.FromPose(pose, Vector3.Zero, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            PortraitRegion.FromPose(pose, Vector3.Zero, [], TestContext.Current.CancellationToken));
    }

    /// <summary>Allocation without a successful evaluation cannot supply a partially initialized portrait region.</summary>
    [Fact]
    public void UnpublishedPoseIsRejectedWithoutPublishing()
    {
        var pose = new ScenePoseEvaluator(Single()).CreateWorkspace(0, TestContext.Current.CancellationToken);

        Assert.Throws<InvalidOperationException>(() =>
            PortraitRegion.FromPose(pose, Vector3.Zero, [0], TestContext.Current.CancellationToken));

        Assert.False(pose.HasPose);
        Assert.Equal(0, pose.Version);
        Assert.Empty(pose.WorldMatrices.ToArray());
    }

    /// <summary>A canceled request preserves the complete published sample, its borrowed positions and evaluator state.</summary>
    [Fact]
    public void PreCancellationLeavesPublishedWorkspaceUnchanged()
    {
        var target = new SceneMorphTarget("same", [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY]);
        var source = Single([
                new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])],
                    transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 4, 0, 0])])
            ],
            Triangle(targets: [target]));
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .5f, TestContext.Current.CancellationToken);
        var positions = pose.GetWorldPositions(0);
        var expectedPositions = positions.ToArray();
        var local = pose.LocalMatrices.ToArray();
        var world = pose.WorldMatrices.ToArray();
        var weights = pose.GetMorphWeights(0).ToArray();
        var version = pose.Version;
        var presentationTime = pose.PresentationTimeSeconds;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() =>
            PortraitRegion.FromPose(pose, Vector3.Zero, [0], canceled.Token));
        Assert.Throws<OperationCanceledException>(() => PortraitRegion.FromPose(pose, Vector3.Zero,
            [0], Vector3.UnitZ, Vector3.UnitY, canceled.Token));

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
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(version + 1, pose.Version);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Evaluates one source's rest state using the same owned pose path as native scene consumers.</summary>
    /// <param name="source">The exact indexed fixture document.</param>
    /// <returns>A published pose owned by its evaluator.</returns>
    private static ScenePoseWorkspace RestPose(ModelDocument source)
    {
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        return pose;
    }

    /// <summary>Builds a four-vertex surface with exact screen half-extents two and one but a long depth diagonal.</summary>
    /// <param name="rotated">Whether to rotate all document coordinates cyclically.</param>
    /// <param name="orientation">Declared camera preset used to author independent screen-space geometry.</param>
    /// <returns>A rigid source with one independently authored translation clip.</returns>
    private static ModelDocument DiagonalScene(bool rotated,
        PortraitFramingOrientation orientation = PortraitFramingOrientation.CharacterFacingRight)
    {
        var right = new Vector3(1, 0, -1) / MathF.Sqrt(2);
        var up = new Vector3(-1, 2, -1) / MathF.Sqrt(6);
        var forward = new Vector3(-1, -1, -1) / MathF.Sqrt(3);
        if (orientation == PortraitFramingOrientation.CharacterFacingRight)
        {
            var sinElevation = MathF.Sin(MathF.PI / 18);
            var cosElevation = MathF.Cos(MathF.PI / 18);
            var cosAzimuth = MathF.Sqrt(3) / 2;
            right = new Vector3(cosAzimuth, 0, .5f);
            up = new Vector3(.5f * sinElevation, cosElevation, -cosAzimuth * sinElevation);
            forward = new Vector3(.5f * cosElevation, -sinElevation, -cosAzimuth * cosElevation);
        }

        var anchor = new Vector3(3, 7, -2);
        Vector3[] components = [new(-2, -1, 20), new(-2, 1, -20), new(2, 1, 20), new(2, -1, -20)];
        var vertices = components.Select(value => new SceneVertex(
            RotateAxes(anchor + right * value.X + up * value.Y + forward * value.Z, rotated),
            Vector3.UnitZ, Vector4.One, Vector2.Zero));
        return Single([
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 40, 0, 0])])
            ],
            new SceneMesh("same", [new ScenePrimitive("same", vertices, [0, 1, 2, 0, 2, 3])]));
    }

    /// <summary>Checks that equipment throughout the complete world volume remains within the depth interval.</summary>
    /// <param name="frame">The fitted portrait camera.</param>
    /// <param name="bounds">Full actor and equipment bounds.</param>
    private static void AssertFullDepth(CameraFrame frame, Bounds3 bounds)
    {
        for (var index = 0; index < 8; index++)
        {
            var corner = new Vector3((index & 1) == 0 ? bounds.Minimum.X : bounds.Maximum.X,
                (index & 2) == 0 ? bounds.Minimum.Y : bounds.Maximum.Y,
                (index & 4) == 0 ? bounds.Minimum.Z : bounds.Maximum.Z);
            var projected = Vector4.Transform(new Vector4(corner, 1), frame.ViewProjection);
            Assert.InRange(projected.Z, 0, 1);
        }
    }

    /// <summary>Applies an optional right-handed cyclic axis permutation without changing lengths or angles.</summary>
    /// <param name="value">Vector expressed in the original game axes.</param>
    /// <param name="rotated">Whether to apply the permutation.</param>
    /// <returns>The original or consistently rotated vector.</returns>
    private static Vector3 RotateAxes(Vector3 value, bool rotated)
    {
        return rotated ? new Vector3(value.Z, value.X, value.Y) : value;
    }
}
