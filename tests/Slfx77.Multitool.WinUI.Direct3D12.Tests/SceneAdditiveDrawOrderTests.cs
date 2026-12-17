using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises the native additive pass against real posed placements and camera publications.</summary>
public sealed class SceneAdditiveDrawOrderTests
{
    /// <summary>Additive effects follow both ordinary transparency and depth-writing geometry even when farther away.</summary>
    [Fact]
    public void AdditivePassFollowsBlendedDrawsRegardlessOfDepth()
    {
        var document = Document(
            (90, SceneAlphaMode.Additive, null),
            (1, SceneAlphaMode.Blend, null),
            (50, SceneAlphaMode.Mask, null),
            (2, SceneAlphaMode.Opaque, null),
            (80, SceneAlphaMode.Additive, null),
            (3, SceneAlphaMode.Blend, null));
        var (_, pose) = Rest(document);
        var order = new SceneDrawOrder(pose);

        order.Update(Parameters(Camera(0, Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([2, 3, 5, 1, 0, 4], order.Indices.ToArray());
    }

    /// <summary>Reversing the camera changes the two additive surfaces' depth order without replacing their pose or storage.</summary>
    [Fact]
    public void AdditiveDepthOrderTracksCameraReversalAndReturn()
    {
        var (_, pose) = Rest(Document((2, SceneAlphaMode.Additive, null), (8, SceneAlphaMode.Additive, null)));
        var sourcePositions = pose.GetWorldPositions(0).ToArray();
        var version = pose.Version;
        var order = new SceneDrawOrder(pose);

        order.Update(Parameters(Camera(0, Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0], order.Indices.ToArray());
        order.Update(Parameters(Camera(10, -Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0, 1], order.Indices.ToArray());
        order.Update(Parameters(Camera(0, Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0], order.Indices.ToArray());
        Assert.Equal(version, pose.Version);
        Assert.Equal(sourcePositions, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>
    ///     Equal-depth effects retain original placement identity after another camera has already reordered the draw
    ///     storage.
    /// </summary>
    [Fact]
    public void EqualAdditiveDepthRetainsSourceOrderAfterCameraChanges()
    {
        var (_, pose) = Rest(Document(
            (4, SceneAlphaMode.Additive, null), (8, SceneAlphaMode.Additive, null),
            (4, SceneAlphaMode.Additive, null)));
        var order = new SceneDrawOrder(pose);

        order.Update(Parameters(Camera(0, Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0, 2], order.Indices.ToArray());
        order.Update(Parameters(Camera(10, -Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0, 2, 1], order.Indices.ToArray());
        order.Update(Parameters(Camera(0, Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0, 2], order.Indices.ToArray());
    }

    /// <summary>
    ///     The separate background policy keeps mixed sky materials first in source order instead of applying world pass
    ///     ranking.
    /// </summary>
    [Fact]
    public void AdditiveSkyKeepsBackgroundSourceOrder()
    {
        var document = Document(
            (2, SceneAlphaMode.Blend, null),
            (1, SceneAlphaMode.Additive, new SceneNodePresentation(true)),
            (90, SceneAlphaMode.Opaque, new SceneNodePresentation(true)),
            (3, SceneAlphaMode.Opaque, null),
            (8, SceneAlphaMode.Additive, null),
            (70, SceneAlphaMode.Blend, new SceneNodePresentation(true)));
        var (_, pose) = Rest(document);
        var token = TestContext.Current.CancellationToken;
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        var camera = Camera(0, Vector3.UnitZ);
        presentation.Update(pose, camera, token);
        var order = new SceneDrawOrder(pose, presentation);

        order.Update(Parameters(camera), presentation, TestContext.Current.CancellationToken);

        Assert.Equal([1, 2, 5, 3, 0, 4], order.Indices.ToArray());
    }

    /// <summary>Hidden additive frames never enter the final pass, and absolute reseeking restores the original source draw.</summary>
    [Fact]
    public void AdditiveFlipbookUsesPublishedVisibilityWhileKeepingPassOrder()
    {
        var document = Document(
            (20, SceneAlphaMode.Additive,
                new SceneNodePresentation(flipbook: new SceneFlipbookFrame("effect", 0, 2, 1))),
            (30, SceneAlphaMode.Additive,
                new SceneNodePresentation(flipbook: new SceneFlipbookFrame("effect", 1, 2, 1))),
            (2, SceneAlphaMode.Blend, null));
        var (evaluator, pose) = Rest(document);
        var token = TestContext.Current.CancellationToken;
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        var camera = Camera(0, Vector3.UnitZ);
        var parameters = Parameters(camera);
        var order = new SceneDrawOrder(pose, presentation);

        presentation.Update(pose, camera, token);
        order.Update(parameters, presentation, TestContext.Current.CancellationToken);
        Assert.Equal([2, 0], order.Indices.ToArray());
        evaluator.EvaluateClip(pose, 0, 0.75f, token);
        presentation.Update(pose, camera, token);
        order.Update(parameters, presentation, TestContext.Current.CancellationToken);
        Assert.Equal([2, 1], order.Indices.ToArray());
        evaluator.EvaluateClip(pose, 0, 0, token);
        presentation.Update(pose, camera, token);
        order.Update(parameters, presentation, TestContext.Current.CancellationToken);
        Assert.Equal([2, 0], order.Indices.ToArray());
    }

    /// <summary>Places one indexed triangle per source node, with explicit material and presentation identities.</summary>
    /// <param name="draws">Authored Z translations, alpha policies and optional view effects in original order.</param>
    /// <returns>An immutable scene whose positions must be produced by the normal pose evaluator.</returns>
    private static ModelDocument Document(
        params (float Z, SceneAlphaMode Alpha, SceneNodePresentation? Presentation)[] draws)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var nodes = new List<SceneNode>();
        var meshes = new List<SceneMesh>();
        var materials = new List<SceneMaterial>();
        foreach (var (z, alpha, presentation) in draws)
        {
            var index = nodes.Count;
            nodes.Add(new SceneNode("same label", Matrix4x4.CreateTranslation(0, 0, z), meshIndex: index,
                presentation: presentation));
            meshes.Add(new SceneMesh("triangle", [new ScenePrimitive("surface", vertices, [0, 1, 2], index)]));
            materials.Add(new SceneMaterial("surface", new Vector4(1, 1, 1, 0.5f), alphaMode: alpha, unlit: true));
        }

        SceneAnimation[] animations = draws.Any(static draw => draw.Presentation?.Flipbook is not null)
            ? [new SceneAnimation("effect", [], durationSeconds: 1)]
            : [];
        return new ModelDocument("fixture", "additive order",
            [new SceneDefinition("scene", Enumerable.Range(0, nodes.Count))],
            nodes, meshes, materials, animations: animations);
    }

    /// <summary>Publishes actual rest positions using the shared evaluator.</summary>
    /// <param name="document">The immutable fixture.</param>
    /// <returns>The original evaluator and its complete workspace for subsequent absolute sampling.</returns>
    private static (ScenePoseEvaluator Evaluator, ScenePoseWorkspace Pose) Rest(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return (evaluator, pose);
    }

    /// <summary>Creates a coherent perspective camera with an exact axial eye and viewing direction.</summary>
    /// <param name="eyeZ">The world-space eye coordinate on Z.</param>
    /// <param name="forward">The unit direction toward the geometry.</param>
    /// <returns>The actual camera frame consumed by draw ordering and view effects.</returns>
    private static CameraFrame Camera(float eyeZ, Vector3 forward)
    {
        return new CameraFrame(
            new CameraPose(new Vector3(0, 0, eyeZ), forward, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, 0.1f, 100), 1);
    }

    /// <summary>Supplies one coherent native camera sample with fixed finite lighting.</summary>
    /// <param name="camera">The frame whose eye and forward direction determine transparent depth.</param>
    /// <returns>The native render parameters, without reimplementing their depth calculation.</returns>
    private static SceneRenderParameters Parameters(CameraFrame camera)
    {
        return new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
    }
}
