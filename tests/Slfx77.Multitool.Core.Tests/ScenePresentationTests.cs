using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Actual pose, camera and geometric query checks for normalized camera-dependent presentation.</summary>
public sealed class ScenePresentationTests
{
    /// <summary>Full camera roll replaces source orientation while preserving nonuniform scale, origin and source buffers.</summary>
    [Fact]
    public void CameraPlaneRetainsScaleRollAndSourcePose()
    {
        var transform = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateRotationY(.6f) *
                        Matrix4x4.CreateTranslation(5, 6, 7);
        var source = Document([
            new SceneNode("card", transform, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
        ], [0]);
        var (_, pose) = Rest(source);
        var vertices = pose.GetWorldPositions(0).ToArray();
        var worlds = pose.WorldMatrices.ToArray();
        var frame = Frame(new Vector3(5, 6, 20), -Vector3.UnitZ, Vector3.UnitX);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        var world = presentation.GetWorldTransform(0);
        Near(new Vector3(5, 6, 7), world.Translation);
        Near(-2 * Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitX, world));
        Near(3 * Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitY, world));
        Near(4 * Vector3.UnitZ, Vector3.TransformNormal(Vector3.UnitZ, world));
        Assert.Equal(vertices, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(worlds, pose.WorldMatrices.ToArray());
        Assert.Equal(transform, source.Nodes[0].LocalTransform);
        Assert.Equal(1, pose.Version);
        Assert.Same(frame, presentation.Camera);
        Assert.Same(pose, presentation.Pose);
        var correction = presentation.GetWorldCorrection(0);
        Near(Vector3.Transform(new Vector3(1, 2, 3), world),
            Vector3.Transform(Vector3.Transform(new Vector3(1, 2, 3), transform), correction));
        Assert.InRange(Vector3.TransformNormal(Vector3.UnitX, correction).Length(), .99999f, 1.00001f);
    }

    /// <summary>Axial mode follows eye azimuth under either projection while a directly overhead eye leaves zero yaw.</summary>
    /// <param name="orthographic">Whether the actual frame uses parallel projection.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AxialFacingAndPoleUseAuthoredYUp(bool orthographic)
    {
        var source = Document([
            new SceneNode("card", Matrix4x4.CreateTranslation(2, 3, 4), meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
        ], [0]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Frame(new Vector3(12, 3, 4), -Vector3.UnitZ, Vector3.UnitY, orthographic),
            TestContext.Current.CancellationToken);
        Near(Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitZ, presentation.GetWorldTransform(0)));
        Near(Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitY, presentation.GetWorldTransform(0)));
        presentation.Update(pose, Frame(new Vector3(2, 30, 4), -Vector3.UnitY, Vector3.UnitZ, orthographic),
            TestContext.Current.CancellationToken);
        Near(Vector3.UnitZ, Vector3.TransformNormal(Vector3.UnitZ, presentation.GetWorldTransform(0)));
        Near(new Vector3(2, 3, 4), presentation.GetWorldTransform(0).Translation);
    }

    /// <summary>A sky ancestor moves once, nested flags do not double-translate, and nested facing rotates retained children.</summary>
    [Fact]
    public void HierarchyRetainsSkyShapeAndNestedCameraFacing()
    {
        var source = Document([
            new SceneNode("sky", Matrix4x4.CreateTranslation(10, 0, 0), [1],
                presentation: new SceneNodePresentation(true)),
            new SceneNode("card", Matrix4x4.CreateTranslation(0, 2, 0), [2], 0,
                presentation: new SceneNodePresentation(true, SceneBillboardMode.CameraPlane)),
            new SceneNode("child", Matrix4x4.CreateTranslation(1, 0, 0), meshIndex: 0),
            new SceneNode("ordinary", Matrix4x4.Identity, meshIndex: 0)
        ], [0, 3]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var first = Frame(new Vector3(0, 0, 20), -Vector3.UnitZ, Vector3.UnitX);
        presentation.Update(pose, first, TestContext.Current.CancellationToken);
        Near(new Vector3(10, 0, 20), presentation.GetWorldTransform(0).Translation);
        Near(new Vector3(10, 2, 20), presentation.GetWorldTransform(1).Translation);
        Near(new Vector3(10, 1, 20), presentation.GetWorldTransform(2).Translation);
        Assert.True(presentation.IsSky(2));
        Assert.True(presentation.IsBillboard(2));
        Assert.False(presentation.IsSky(3));
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(3));
        var initial = presentation.GetWorldTransform(2);
        presentation.Update(pose, Frame(new Vector3(4, 5, 6), -Vector3.UnitZ, Vector3.UnitY),
            TestContext.Current.CancellationToken);
        presentation.Update(pose, first, TestContext.Current.CancellationToken);
        Assert.Equal(initial, presentation.GetWorldTransform(2));
    }

    /// <summary>
    ///     Camera-dependent geometry is excluded only from presentation framing and the explicitly filtered collision
    ///     route.
    /// </summary>
    [Fact]
    public void BoundsAndCollisionExcludeEffectsWithoutChangingExportGeometry()
    {
        var source = Document([
            new SceneNode("sky", Matrix4x4.CreateTranslation(0, 0, -1), meshIndex: 0,
                presentation: new SceneNodePresentation(true)),
            new SceneNode("card", Matrix4x4.CreateTranslation(0, 0, -2), meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY)),
            new SceneNode("solid", Matrix4x4.CreateTranslation(0, 0, -4), meshIndex: 0)
        ], [0, 1, 2]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        Assert.True(presentation.HasFrameableGeometry);
        var bounds = Assert.IsType<Bounds3>(presentation.MeasureBounds(pose, TestContext.Current.CancellationToken));
        Assert.Equal(-4, bounds.Minimum.Z);
        Assert.Equal(-4, bounds.Maximum.Z);
        Assert.Equal(-1, ScenePoseBounds.Measure(pose, TestContext.Current.CancellationToken)!.Maximum.Z);
        var calls = 0;
        var include = true;
        var collision = new SceneSurfaceQuery(pose, 3, node =>
        {
            calls++;
            return include && !presentation.IsSky(node) && !presentation.IsBillboard(node);
        }, TestContext.Current.CancellationToken);
        include = false;
        Assert.Equal(new Vector3(0, 0, -4),
            collision.Nearest(pose, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        Assert.Equal(3, calls);
        var all = new SceneSurfaceQuery(pose, 3, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(0, 0, -1),
            all.Nearest(pose, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        var onlySky =
            Document(
                [new SceneNode("sky", Matrix4x4.Identity, meshIndex: 0, presentation: new SceneNodePresentation(true))],
                [0]);
        var (_, skyPose) = Rest(onlySky);
        var skyPresentation = new ScenePresentationWorkspace(onlySky, 0, TestContext.Current.CancellationToken);
        Assert.False(skyPresentation.HasFrameableGeometry);
        Assert.Null(skyPresentation.MeasureBounds(skyPose, TestContext.Current.CancellationToken));
    }

    /// <summary>Picking uses the rotated posed triangles and rejects a request after a camera-only update or a pose resample.</summary>
    [Fact]
    public void PickingUsesExactPresentationAndRejectsStaleRevisions()
    {
        var source = Document([
            new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY)),
            new SceneNode("sky", Matrix4x4.CreateTranslation(0, 0, -1), meshIndex: 0,
                presentation: new SceneNodePresentation(true))
        ], [0, 1]);
        var (evaluator, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var frame = Frame(new Vector3(10, 0, 0), -Vector3.UnitX, Vector3.UnitY);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        var provider = Provider(pose);
        var ray = frame.CreateRay(new Vector2(.5f, .5f));
        Assert.Empty(provider.Query(
            new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, ray, InspectionTriangleFaces.Both),
            TestContext.Current.CancellationToken));
        var request = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, ray,
            InspectionTriangleFaces.Both, presentation);
        var hit = Assert.Single(provider.Query(request, TestContext.Current.CancellationToken));
        Assert.Equal(0, provider.GetNodeIndex(hit.Target));
        Near(Vector3.Zero, hit.Position!.Value);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => provider.Query(request, TestContext.Current.CancellationToken));
        request = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, ray,
            InspectionTriangleFaces.Both, presentation);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => provider.Query(request, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => presentation.GetWorldCorrection(0));
        presentation.Update(pose, Frame(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            TestContext.Current.CancellationToken);
        var skyRay = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, .1f, 10), 1).CreateRay(new Vector2(.5f, .5f));
        Assert.Empty(provider.Query(
            new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, skyRay,
                InspectionTriangleFaces.Both, presentation), TestContext.Current.CancellationToken));
    }

    /// <summary>Camera corrections do not reuse a different evaluator bank merely because it has the same local pose version.</summary>
    [Fact]
    public void PickingRejectsDifferentPoseBankAtSameVersion()
    {
        var source = Document([
            new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
        ], [0]);
        var (_, pose) = Rest(source);
        var (_, other) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Frame(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY),
            TestContext.Current.CancellationToken);
        var provider = Provider(pose);
        Assert.Throws<InvalidOperationException>(() => provider.Query(new SceneTriangleInspectionRequest(
            provider.Domain, other, other.Version,
            new CameraFrame(new CameraPose(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY),
                CameraLens.Perspective(MathF.PI / 3, .1f, 20), 1).CreateRay(new Vector2(.5f, .5f)),
            InspectionTriangleFaces.Both, presentation), TestContext.Current.CancellationToken));
    }

    /// <summary>Morph samples retain their complete source deformation before facing and return exactly on absolute reseek.</summary>
    [Fact]
    public void MorphPositionsAreCorrectedAfterSamplingWithoutAccumulation()
    {
        var target = new SceneMorphTarget("move", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = new ModelDocument("fixture", "morph", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
            ],
            [new SceneMesh("mesh", [Triangle(0, morphs: [target])])],
            animations: [new SceneAnimation("move", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
        var (evaluator, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var camera = Frame(new Vector3(10, 0, 0), -Vector3.UnitX, Vector3.UnitY);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var first = Vector3.Transform(pose.GetWorldPositions(0).Span[0], presentation.GetWorldCorrection(0));
        Near(new Vector3(0, -1, 1), first);
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Near(new Vector3(0, -1, 0),
            Vector3.Transform(pose.GetWorldPositions(0).Span[0], presentation.GetWorldCorrection(0)));
        Assert.Equal(new Vector3(0, -1, 0), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Assert.Equal(first, Vector3.Transform(pose.GetWorldPositions(0).Span[0], presentation.GetWorldCorrection(0)));
    }

    /// <summary>
    ///     Cancellation leaves the existing camera publication unchanged and allocation rejects an insufficient explicit
    ///     budget.
    /// </summary>
    [Fact]
    public async Task CancellationAndBudgetDoNotPublishPartialPresentation()
    {
        var source = Document([
            new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
        ], [0]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var frame = Frame(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => presentation.Update(pose,
            Frame(new Vector3(10, 0, 0), -Vector3.UnitX, Vector3.UnitY), canceled.Token));
        Assert.Equal(1, presentation.Version);
        Assert.Same(frame, presentation.Camera);
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(0));
        Assert.Throws<InvalidOperationException>(() => new ScenePresentationWorkspace(source, 0,
            presentation.BufferByteCount - 1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneNodePresentation(billboard: (SceneBillboardMode)99));
    }

    /// <summary>Singular, reflected and sheared billboard bases cannot be silently converted into differently scaled cards.</summary>
    /// <param name="kind">The unsupported authored matrix case.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void UnsupportedBillboardBasesFailBeforePresentation(int kind)
    {
        var matrix = kind == 0 ? Matrix4x4.CreateScale(0, 1, 1) :
            kind == 1 ? Matrix4x4.CreateScale(-1, 1, 1) : Matrix4x4.Identity;
        if (kind == 2)
        {
            matrix.M12 = .25f;
        }

        var source = Document([
            new SceneNode("card", matrix, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
        ], [0]);
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Basis-changing animation and skinning are not silently bypassed when an effect changes their ancestry.</summary>
    [Fact]
    public void AnimatedAndSkinnedEffectAncestryIsExplicitlyUnsupported()
    {
        var animated = Document([
                new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1]),
                new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
            ], [0],
            [
                new SceneAnimation("scale", [], transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Scale,
                        [0, 1], [1, 1, 1, 2, 1, 1])
                ])
            ]);
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(animated, 0, TestContext.Current.CancellationToken));
        var skinned = new ModelDocument("fixture", "skin", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("joint", Matrix4x4.Identity), new SceneNode("skin", Matrix4x4.Identity,
                    meshIndex: 0, skinIndex: 0, presentation: new SceneNodePresentation(true))
            ],
            [new SceneMesh("mesh", [Triangle(0, influences: Influences([0], [1]))])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])]);
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(skinned, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates one immutable selected scene from literal nodes and the shared real indexed triangle fixture.</summary>
    /// <param name="nodes">Original hierarchy.</param>
    /// <param name="roots">Selected root indices.</param>
    /// <param name="animations">Optional exact authored channels.</param>
    /// <returns>The unchanged portable document.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<int> roots,
        IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "presentation", [new SceneDefinition("scene", roots)],
            nodes, [new SceneMesh("mesh", [Triangle(0)])], animations: animations);
    }

    /// <summary>Creates the actual portable perspective or orthographic camera used by the presentation and ray code.</summary>
    /// <param name="eye">World eye.</param>
    /// <param name="forward">Viewing direction.</param>
    /// <param name="up">Roll reference.</param>
    /// <param name="orthographic">Whether to use parallel projection.</param>
    /// <returns>A complete immutable frame.</returns>
    private static CameraFrame Frame(Vector3 eye, Vector3 forward, Vector3 up, bool orthographic = false)
    {
        return new CameraFrame(new CameraPose(eye, forward, up),
            orthographic ? CameraLens.Orthographic(20, .1f, 100) : CameraLens.Perspective(1, .1f, 100), 1);
    }

    /// <summary>Compares independently expected finite world vectors using a bounded Float32 arithmetic allowance.</summary>
    /// <param name="expected">Literal geometric expectation.</param>
    /// <param name="actual">Actual transformed coordinate.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .0001f);
    }
}
