using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks selected-placement framing with actual published deformation and presentation geometry.</summary>
public sealed class SceneSelectionFramingTests
{
    /// <summary>Exact occurrence geometry fits without including duplicate placements, descendants or unused vertices.</summary>
    /// <param name="perspective">Whether the retained camera uses perspective or orthographic projection.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExactPlacementFitsBothProjectionsWithoutChangingThePose(bool perspective)
    {
        var token = TestContext.Current.CancellationToken;
        var transform = Matrix4x4.CreateScale(2, 3, .5f) * Matrix4x4.CreateRotationZ(.6f) *
                        Matrix4x4.CreateTranslation(5, 6, 7);
        var document = new ModelDocument("fixture", "duplicates", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(-500, 0, 0), meshIndex: 0),
                new SceneNode("same", transform, [2], 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(500, 0, 0), meshIndex: 0)
            ],
            [new SceneMesh("shared", [Triangle(-1), Triangle(1)])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var version = pose.Version;
        var worlds = pose.WorldMatrices.ToArray();
        var camera = Camera(perspective);
        var result = SceneSelectionFraming.Frame(pose, 1, null, camera, .4f, token);

        Assert.InRange(Vector3.Distance(new Vector3(5, 6, 7), result.Pivot), 0, .00001f);
        Assert.InRange(result.Distance, .01, 100);
        Assert.Equal(perspective, result.Lens.IsPerspective);
        Assert.Equal(camera.Lens.Near, result.Lens.Near);
        Assert.Equal(camera.Lens.Far, result.Lens.Far);
        Assert.Equal(camera.Pose.Forward, result.Pose.Forward);
        Assert.Same(camera.Limits, result.Limits);
        AssertFits(pose, 1, null, result, .4f);
        Assert.Equal(version, pose.Version);
        Assert.Equal(worlds, pose.WorldMatrices.ToArray());
        Assert.Equal(new Vector3(0, 0, 20), camera.Pose.Position);
        Assert.Equal(Vector3.Zero, camera.Pivot);
    }

    /// <summary>Forward and reverse morph samples use current geometry without advancing or replacing the published pose.</summary>
    [Fact]
    public void CurrentMorphAndReverseSeekDetermineTheFramedTarget()
    {
        var token = TestContext.Current.CancellationToken;
        var offset = new Vector3(6, 2, -1);
        var target = new SceneMorphTarget("offset", [offset, offset, offset, Vector3.Zero]);
        var document = new ModelDocument("fixture", "morph", [new SceneDefinition("scene", [0])],
            [new SceneNode("selected", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [Triangle(0, [target])])],
            animations: [new SceneAnimation("move", [new SceneMorphTrack(0, 1, [0, 2], [0, 1])])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var camera = Camera(true);
        foreach (var seconds in new[] { 0f, 2f, 0f })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            var version = pose.Version;
            var points = pose.GetWorldPositions(0).ToArray();
            var result = SceneSelectionFraming.Frame(pose, 0, null, camera, 1.5f, token);
            Assert.InRange(Vector3.Distance(offset * (seconds / 2), result.Pivot), 0, .00001f);
            AssertFits(pose, 0, null, result, 1.5f);
            Assert.Equal(version, pose.Version);
            Assert.Equal(points, pose.GetWorldPositions(0).ToArray());
        }
    }

    /// <summary>Visibility and exact pose ownership remain mandatory, and cancellation leaves the same pose reusable.</summary>
    [Fact]
    public async Task HiddenSkyMissingAndStaleGeometryCannotBeFramed()
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "frames", [new SceneDefinition("scene", [0, 1, 2, 3])],
            [
                new SceneNode("first", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 0, 2, 2))),
                new SceneNode("second", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 1, 2, 2))),
                new SceneNode("sky", Matrix4x4.Identity, meshIndex: 0, presentation: new SceneNodePresentation(true)),
                new SceneNode("empty", Matrix4x4.Identity)
            ],
            [new SceneMesh("mesh", [Triangle(0)])], animations: [new SceneAnimation("clock", [], durationSeconds: 2)]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var camera = Camera(true);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        presentation.Update(pose, camera.CreateFrame(1, 1), token);
        _ = SceneSelectionFraming.Frame(pose, 0, presentation, camera, 1, token);
        foreach (var node in new[] { 1, 2, 3 })
        {
            Assert.Throws<InvalidOperationException>(() =>
                SceneSelectionFraming.Frame(pose, node, presentation, camera, 1, token));
        }

        Assert.Throws<InvalidOperationException>(() => SceneSelectionFraming.Frame(pose, 0, null, camera, 1, token));

        evaluator.EvaluateClip(pose, 0, 1.5f, token);
        Assert.Throws<InvalidOperationException>(() =>
            SceneSelectionFraming.Frame(pose, 1, presentation, camera, 1, token));
        presentation.Update(pose, camera.CreateFrame(1, 1), token);
        _ = SceneSelectionFraming.Frame(pose, 1, presentation, camera, 1, token);
        Assert.Throws<InvalidOperationException>(() =>
            SceneSelectionFraming.Frame(pose, 0, presentation, camera, 1, token));

        var foreignPose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(foreignPose, 0, 1.5f, token);
        var foreignPresentation = new ScenePresentationWorkspace(document, 0, token);
        foreignPresentation.Update(foreignPose, camera.CreateFrame(1, 1), token);
        Assert.Throws<InvalidOperationException>(() =>
            SceneSelectionFraming.Frame(pose, 1, foreignPresentation, camera, 1, token));
        var version = pose.Version;
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var error = Assert.Throws<OperationCanceledException>(() =>
            SceneSelectionFraming.Frame(pose, 1, presentation, camera, 1, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Equal(version, pose.Version);
        AssertFits(pose, 1, presentation, SceneSelectionFraming.Frame(pose, 1, presentation, camera, 1, token), 1);
    }

    /// <summary>Framing a billboard uses its admitted camera correction rather than the unchanged source vertex positions.</summary>
    [Fact]
    public void CameraDependentPlacementUsesTheCurrentPresentation()
    {
        var token = TestContext.Current.CancellationToken;
        SceneVertex[] vertices =
        [
            new(new Vector3(3, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(5, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(4, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var document = new ModelDocument("fixture", "billboard", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("selected", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
            ],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2])])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var camera = new CameraNavigationState(new Vector3(20, 0, 0), Vector3.Zero, Vector3.UnitY,
            CameraLens.Perspective(1, .1f, 1000), new CameraNavigationLimits(.01, 10000, .01f, 10000));
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        presentation.Update(pose, camera.CreateFrame(1, 1), token);
        var version = presentation.Version;
        Assert.Equal(pose.GetWorldPositions(0).ToArray(), presentation.GetWorldPositions(0).ToArray());
        Assert.NotEqual(Matrix4x4.Identity, presentation.GetWorldCorrection(0));
        var result = SceneSelectionFraming.Frame(pose, 0, presentation, camera, 1, token);
        Assert.True(Vector3.Distance(new Vector3(4, 0, 0), result.Pivot) > 1);
        AssertFits(pose, 0, presentation, result, 1);
        Assert.Equal(version, presentation.Version);
        Assert.Equal(camera.Pose.Forward, result.Pose.Forward);
    }

    /// <summary>Creates an indexed triangle with one deliberately unused distant vertex.</summary>
    /// <param name="z">The authored depth of all three referenced vertices.</param>
    /// <param name="morphs">Optional four-vertex targets, including the unused vertex.</param>
    /// <returns>A retained primitive whose indexed geometry excludes the distant vertex.</returns>
    private static ScenePrimitive Triangle(float z, SceneMorphTarget[]? morphs = null)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(new Vector3(-1, -1, z), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(1, -1, z), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(new Vector3(0, 1, z), Vector3.UnitZ, Vector4.One, Vector2.UnitY),
                new SceneVertex(new Vector3(10000), Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ],
            [0, 1, 2], morphTargets: morphs);
    }

    /// <summary>Creates the existing bounded camera contract without a native view or second owner.</summary>
    /// <param name="perspective">Whether to retain a perspective or orthographic lens.</param>
    /// <returns>A camera looking toward the origin with explicit shared navigation limits.</returns>
    private static CameraNavigationState Camera(bool perspective)
    {
        return new CameraNavigationState(new Vector3(0, 0, 20), Vector3.Zero,
            Vector3.UnitY, perspective ? CameraLens.Perspective(1, .1f, 1000) : CameraLens.Orthographic(10, .1f, 1000),
            new CameraNavigationLimits(.01, 10000, .01f, 10000));
    }

    /// <summary>Projects every referenced selected vertex through the actual returned rendering camera.</summary>
    /// <param name="pose">The fixture's complete rigid pose, unchanged by framing.</param>
    /// <param name="node">The exact selected occurrence, independent of its reusable mesh.</param>
    /// <param name="presentation">Optional current rigid mesh correction, applied once to posed world positions.</param>
    /// <param name="camera">The candidate returned by the framing helper.</param>
    /// <param name="aspect">The same viewport ratio supplied to framing.</param>
    private static void AssertFits(ScenePoseWorkspace pose, int node, ScenePresentationWorkspace? presentation,
        CameraNavigationState camera, float aspect)
    {
        var matrix = camera.CreateFrame(aspect, 1).ViewProjection;
        for (var index = 0; index < pose.Instances.Count; index++)
        {
            var instance = pose.Instances[index];
            if (instance.NodeIndex != node)
            {
                continue;
            }

            Assert.Null(instance.SkinIndex);
            var positions = (presentation?.GetWorldPositions(index) ?? pose.GetWorldPositions(index)).Span;
            // Rigid positions remain in posed world space; rendering applies this correction exactly once.
            var correction = presentation?.GetWorldCorrection(instance.NodeIndex) ?? Matrix4x4.Identity;
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            foreach (var vertex in primitive.Indices)
            {
                var presented = Vector3.Transform(positions[vertex], correction);
                var clip = Vector4.Transform(new Vector4(presented, 1), matrix);
                Assert.True(clip.W > 0);
                Assert.InRange(clip.X / clip.W, -1f, 1f);
                Assert.InRange(clip.Y / clip.W, -1f, 1f);
                Assert.InRange(clip.Z / clip.W, 0f, 1f);
            }
        }
    }
}
