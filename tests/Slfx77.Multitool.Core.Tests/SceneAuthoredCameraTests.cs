// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-indexed authored camera selection against actual rest and animated scene poses.</summary>
public sealed class SceneAuthoredCameraTests
{
    /// <summary>Reachable placements retain node identity despite shared lenses, repeated labels and unplaced definitions.</summary>
    [Fact]
    public void EnumeratesSelectedScenePlacementsBeforeEvaluation()
    {
        var source = new ModelDocument("fixture", "cameras",
            [new SceneDefinition("same", [2]), new SceneDefinition("same", [1]), new SceneDefinition("empty", [])],
            [
                new SceneNode("same", Matrix4x4.Identity, cameraIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, cameraIndex: 1),
                new SceneNode("same", Matrix4x4.Identity, [0, 3, 4]),
                new SceneNode("same", Matrix4x4.Identity, cameraIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, cameraIndex: 1)
            ], [], cameras:
            [
                new SceneCamera("same", new ScenePerspectiveCamera(1, .25)),
                new SceneCamera("same", orthographic: new SceneOrthographicCamera(-2, 3, 0, 20)),
                new SceneCamera("same", new ScenePerspectiveCamera(.5, .5))
            ]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        var first = evaluator.CreateWorkspace(0, token);
        var second = evaluator.CreateWorkspace(1, token);

        Assert.False(first.HasPose);
        Assert.Equal([0, 3, 4], SceneAuthoredCamera.EnumeratePlacements(first, token));
        Assert.Equal([1], SceneAuthoredCamera.EnumeratePlacements(second, token));
        Assert.Empty(SceneAuthoredCamera.EnumeratePlacements(evaluator.CreateWorkspace(2, token), token));
        Assert.Throws<InvalidOperationException>(() => SceneAuthoredCamera.ResolveFrame(first, 0, 1, token));
        evaluator.EvaluateRest(first, token);
        Assert.Equal(source.Nodes.Count, first.WorldMatrices.Length);
        Assert.Throws<ArgumentException>(() => SceneAuthoredCamera.ResolveFrame(first, 1, 1, token));
        Assert.Throws<ArgumentException>(() => SceneAuthoredCamera.ResolveFrame(first, 2, 1, token));
        var ortho = SceneAuthoredCamera.ResolveFrame(first, 4, 2, token);
        Assert.True(ortho.Lens.IsAuthored);
        Assert.False(ortho.Lens.IsPerspective);
        Assert.Equal(-2, ortho.Lens.AuthoredHorizontalHalfExtent);
        Assert.Equal(3, ortho.Lens.AuthoredVerticalHalfExtent);
        Assert.Equal(0, ortho.Lens.SourceNear);
        Assert.Equal(20, ortho.Lens.SourceFar);
        Assert.True(ortho.ProjectionReversesOrientation);
    }

    /// <summary>A rolled, nonuniformly scaled placement keeps source position and lens distances without flattening roll.</summary>
    [Fact]
    public void ResolvesScaledRolledPoseAndExactPerspectiveLens()
    {
        var near = double.BitIncrement(.25);
        var sourceLens = new ScenePerspectiveCamera(double.BitIncrement(1), near, aspectRatio: 1.25);
        var world = new Matrix4x4(0, 2, 0, 0, -3, 0, 0, 0, 0, 0, 4, 0, 7, 8, 9, 1);
        var pose = Rest(Document(world, new SceneCamera("camera", sourceLens)));
        var version = pose.Version;

        var frame = SceneAuthoredCamera.ResolveFrame(pose, 0, 2, TestContext.Current.CancellationToken);

        Assert.Equal(new Vector3(7, 8, 9), frame.Pose.Position);
        Assert.Equal(Vector3.UnitY, frame.Pose.Right);
        Assert.Equal(-Vector3.UnitX, frame.Pose.Up);
        Assert.Equal(-Vector3.UnitZ, frame.Pose.Forward);
        Assert.Equal(sourceLens.VerticalFieldOfViewRadians, frame.Lens.AuthoredFieldOfViewRadians);
        Assert.Equal(sourceLens.AspectRatio, frame.Lens.AuthoredAspectRatio);
        Assert.Equal(near, frame.Lens.SourceNear);
        Assert.Null(frame.Lens.SourceFar);
        Assert.Equal(world, pose.WorldMatrices.Span[0]);
        Assert.Equal(version, pose.Version);
        Near(Vector3.Zero, Vector3.Transform(frame.Pose.Position, frame.View));
        Near(new Vector3(0, 0, -2), Vector3.Transform(new Vector3(7, 8, 7), frame.View));
    }

    /// <summary>Parent animation changes the resolved placement at the current sample without introducing another clock.</summary>
    [Fact]
    public void ResolvesAnimatedParentFromCurrentPublishedPose()
    {
        var source = new ModelDocument("fixture", "animated camera", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("camera", Matrix4x4.CreateTranslation(0, 0, -2), cameraIndex: 0),
                new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [0])
            ], [], animations:
            [
                new SceneAnimation("motion", [], transformTracks:
                [
                    new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 10, 4, 6]),
                    new SceneTransformTrack(1, SceneTransformProperty.Rotation, [0, 2], [0, 0, 0, 1, 0, 1, 0, 0])
                ])
            ], cameras: [new SceneCamera("camera", new ScenePerspectiveCamera(1, .25, 100))]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(workspace, 0, 1, token);
        var version = workspace.Version;

        var animated = SceneAuthoredCamera.ResolveFrame(workspace, 0, 1, token);

        Near(new Vector3(3, 2, 3), animated.Pose.Position);
        Near(-Vector3.UnitX, animated.Pose.Forward);
        Near(-Vector3.UnitZ, animated.Pose.Right);
        Near(Vector3.UnitY, animated.Pose.Up);
        Assert.Equal(version, workspace.Version);
        Assert.Equal(1, workspace.SampleTimeSeconds);
        evaluator.EvaluateClip(workspace, 0, 0, token);
        var start = SceneAuthoredCamera.ResolveFrame(workspace, 0, 1, token);
        Assert.Equal(new Vector3(0, 0, -2), start.Pose.Position);
        Assert.Equal(-Vector3.UnitZ, start.Pose.Forward);
        Near(new Vector3(3, 2, 3), animated.Pose.Position);
    }

    /// <summary>Source transforms accepted for geometry cannot silently become repaired camera orientations.</summary>
    /// <param name="invalid">The unsupported camera basis to exercise.</param>
    [Theory]
    [InlineData("skew")]
    [InlineData("reflection")]
    [InlineData("zero")]
    public void RejectsSkewReflectionAndDegenerateAxes(string invalid)
    {
        var world = invalid switch
        {
            "reflection" => Matrix4x4.CreateScale(-1, 1, 1),
            "zero" => Matrix4x4.CreateScale(1, 0, 1),
            _ => new Matrix4x4(1, .25f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1)
        };
        var pose = Rest(Document(world));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneAuthoredCamera.ResolveFrame(pose, 0, 1, TestContext.Current.CancellationToken));
        Assert.Equal(world, pose.WorldMatrices.Span[0]);
    }

    /// <summary>Finite axis scales do not overflow or underflow while normalizing an otherwise valid camera basis.</summary>
    [Fact]
    public void SafelyNormalizesExtremeFiniteAxisLengths()
    {
        var world = Matrix4x4.CreateScale(float.MaxValue, float.Epsilon, 1e-30f);
        var pose = Rest(Document(world));

        var frame = SceneAuthoredCamera.ResolveFrame(pose, 0, 1, TestContext.Current.CancellationToken);

        Assert.Equal(Vector3.UnitX, frame.Pose.Right);
        Assert.Equal(Vector3.UnitY, frame.Pose.Up);
        Assert.Equal(-Vector3.UnitZ, frame.Pose.Forward);
        Assert.Equal(Matrix4x4.Identity, frame.View);
    }

    /// <summary>Invalid identity, viewport and cancellation fail without changing a valid published workspace.</summary>
    [Fact]
    public void RejectsInvalidArgumentsAndCanceledQueriesWithoutChangingPose()
    {
        var pose = Rest(Document(Matrix4x4.Identity));
        var version = pose.Version;
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => SceneAuthoredCamera.EnumeratePlacements(null!, token));
        Assert.Throws<ArgumentNullException>(() => SceneAuthoredCamera.ResolveFrame(null!, 0, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneAuthoredCamera.ResolveFrame(pose, -1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneAuthoredCamera.ResolveFrame(pose, 1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneAuthoredCamera.ResolveFrame(pose, 0, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneAuthoredCamera.ResolveFrame(pose, 0, float.NaN, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneAuthoredCamera.EnumeratePlacements(pose, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => SceneAuthoredCamera.ResolveFrame(pose, 0, 1, canceled.Token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(Matrix4x4.Identity, pose.WorldMatrices.Span[0]);
    }

    /// <summary>Creates a geometry-independent source with one exact camera attachment.</summary>
    /// <param name="world">Authored root transform, retained without TRS decomposition.</param>
    /// <param name="camera">Optional lens definition; omitted values use a bounded perspective lens.</param>
    /// <returns>A valid single-scene, single-placement camera document.</returns>
    private static ModelDocument Document(Matrix4x4 world, SceneCamera? camera = null)
    {
        return new ModelDocument("fixture", "camera", [new SceneDefinition("scene", [0])],
            [new SceneNode("camera", world, cameraIndex: 0)], [],
            cameras: [camera ?? new SceneCamera("camera", new ScenePerspectiveCamera(1, .25, 100))]);
    }

    /// <summary>Evaluates source matrices through the production pose evaluator.</summary>
    /// <param name="source">Immutable authored document to sample at rest.</param>
    /// <returns>The current published pose in its selected scene.</returns>
    private static ScenePoseWorkspace Rest(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return pose;
    }

    /// <summary>Compares sampled camera coordinates against independently known fixture geometry.</summary>
    /// <param name="expected">Expected position or direction in document coordinates.</param>
    /// <param name="actual">Resolved Float32 camera value.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .00001f);
    }
}
