using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks native preview framing against actual selected poses and camera-presented effect geometry.</summary>
public sealed class ScenePreviewBoundsTests
{
    /// <summary>Ordinary indexed geometry keeps its established framing despite distant effects and inherited sky.</summary>
    [Fact]
    public void OrdinaryWorldGeometryTakesPrecedenceOverEffects()
    {
        var document = Document([
            new SceneNode("world", Matrix4x4.CreateTranslation(2, 3, 4), meshIndex: 0),
            new SceneNode("card", Matrix4x4.CreateTranslation(1000, 0, 0), meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)),
            new SceneNode("frame", Matrix4x4.CreateTranslation(-1000, 0, 0), meshIndex: 0,
                presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("sequence", 0, 1, 1))),
            new SceneNode("sky", Matrix4x4.CreateTranslation(0, 2000, 0), [4],
                presentation: new SceneNodePresentation(true)),
            new SceneNode("sky child", Matrix4x4.Identity, meshIndex: 0)
        ], [0, 1, 2, 3]);
        var (_, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);

        var preview = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken);

        Assert.True(presentation.HasFrameableGeometry);
        Assert.True(presentation.HasPreviewGeometry);
        Assert.NotNull(preview);
        Assert.Equal(new Vector3(1, 2, 4), preview.Minimum);
        Assert.Equal(new Vector3(3, 4, 4), preview.Maximum);
        EqualBounds(presentation.MeasureBounds(pose, TestContext.Current.CancellationToken)!, preview);
        Assert.Null(presentation.Pose);
        Assert.Equal(0, presentation.Version);
    }

    /// <summary>Only indexed vertices in the selected effect scene influence its envelope, including nonuniform source scale.</summary>
    [Fact]
    public void EffectEnvelopeExcludesUnusedVerticesAndUnselectedWorldGeometry()
    {
        var primitive = new ScenePrimitive("card", [
            Vertex(-Vector3.UnitX), Vertex(Vector3.UnitX),
            Vertex(Vector3.UnitY), Vertex(new Vector3(9999))
        ], [0, 1, 2]);
        var document = new ModelDocument("fixture", "selected", [
                new SceneDefinition("effect", [1]),
                new SceneDefinition("world", [0])
            ], [
                new SceneNode("unselected", Matrix4x4.CreateTranslation(1000, 0, 0), meshIndex: 0),
                new SceneNode("effect", Matrix4x4.CreateScale(2, 3, 1) * Matrix4x4.CreateTranslation(7, -4, 2),
                    meshIndex: 0, presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
            ],
            [new SceneMesh("card", [primitive])]);
        var (_, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);

        var bounds = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken);

        Assert.False(presentation.HasFrameableGeometry);
        Assert.True(presentation.HasPreviewGeometry);
        Assert.Null(presentation.MeasureBounds(pose, TestContext.Current.CancellationToken));
        Assert.NotNull(bounds);
        Assert.Equal(new Vector3(4, -7, -1), bounds.Minimum);
        Assert.Equal(new Vector3(10, -1, 5), bounds.Maximum);
        var (_, otherScenePose) = Rest(document, 1);
        Assert.Throws<ArgumentException>(() => presentation.MeasurePreviewBounds(otherScenePose,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Every frame contributes even when hidden, and the framing does not jump while cycling or seeking backward.</summary>
    [Fact]
    public void FlipbookEnvelopeIncludesAllFramesAtEveryPresentationTime()
    {
        var document = Document([
                new SceneNode("frame0", Matrix4x4.CreateTranslation(-12, -3, -6), [1],
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("sequence", 0, 2, 2))),
                new SceneNode("mesh0", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("frame1", Matrix4x4.CreateTranslation(8, 20, 3), [3],
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("sequence", 1, 2, 2))),
                new SceneNode("mesh1", Matrix4x4.Identity, meshIndex: 0)
            ], [0, 2],
            animations: [new SceneAnimation("clock", [], durationSeconds: 2)]);
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var camera = Camera(new Vector3(20, 30, 40), Vector3.Zero, Vector3.UnitY, false);
        Assert.False(presentation.HasFrameableGeometry);
        Assert.True(presentation.HasPreviewGeometry);
        foreach (var time in new[] { 0, 1, 2, 7, 100, .5f, 0 })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            presentation.Update(pose, camera, TestContext.Current.CancellationToken);
            Assert.NotEqual(presentation.IsVisible(1), presentation.IsVisible(3));
            var version = presentation.Version;
            var bounds = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken);
            Assert.NotNull(bounds);
            Assert.Equal(new Vector3(-13, -4, -6), bounds.Minimum);
            Assert.Equal(new Vector3(9, 21, 3), bounds.Maximum);
            Assert.Equal(version, presentation.Version);
        }

        var poseVersion = pose.Version;
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateClip(pose, 0, -1,
            TestContext.Current.CancellationToken));
        Assert.Equal(poseVersion, pose.Version);
        Assert.Equal(new Vector3(-13, -4, -6),
            presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken)!.Minimum);
    }

    /// <summary>Sky-only scenes or selected hierarchies without mesh instances have no frameable native preview.</summary>
    /// <param name="sky">Whether the selected hierarchy contains sky geometry or has no mesh instances.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SourcesWithoutSelectedIndexedNonSkyGeometryHaveNoPreviewBounds(bool sky)
    {
        var document = Document([
            new SceneNode("root", Matrix4x4.Identity, [1], presentation: sky ? new SceneNodePresentation(true) : null),
            new SceneNode("card", Matrix4x4.Identity, meshIndex: sky ? 0 : null,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)),
            new SceneNode("unselected geometry", Matrix4x4.Identity, meshIndex: 0)
        ], [0]);
        var (_, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        Assert.False(presentation.HasPreviewGeometry);
        Assert.False(presentation.HasFrameableGeometry);
        Assert.Null(presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken));
    }

    /// <summary>A stable envelope contains actual nested camera corrections with translated pivots and nonuniform scale.</summary>
    /// <param name="nested">Whether the hierarchy has a second independently facing pivot.</param>
    /// <param name="orthographic">Whether the camera uses parallel projection.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BillboardEnvelopeContainsRenderedPositionsAcrossCameraChanges(bool nested, bool orthographic)
    {
        var transform = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateRotationY(.6f) *
                        Matrix4x4.CreateTranslation(-5, 6, 7);
        var document = Document([
            new SceneNode("outer", transform, [1],
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)),
            new SceneNode("offset", Matrix4x4.CreateTranslation(2, -3, 1), [2]),
            new SceneNode("inner", Matrix4x4.CreateScale(1.5f, .5f, 2) * Matrix4x4.CreateTranslation(4, 5, -2), [3],
                presentation: nested ? new SceneNodePresentation(billboard: SceneBillboardMode.AxialY) : null),
            new SceneNode("geometry", Matrix4x4.CreateTranslation(3, -2, 1), meshIndex: 0)
        ], [0]);
        var (_, pose) = Rest(document);
        var positions = pose.GetWorldPositions(0).ToArray();
        var worlds = pose.WorldMatrices.ToArray();
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var bounds = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken);
        Assert.NotNull(bounds);
        // Outward endpoint rounding can move the representable midpoint by a few Float32 ULPs
        // at this fixture's scale. Rendered vertices below still require exact containment.
        Assert.InRange(Vector3.Distance(new Vector3(-5, 6, 7), bounds.Center), 0, .00001f);
        for (var step = 0; step < 12; step++)
        {
            var angle = step * MathF.PI / 6;
            var eye = new Vector3(50 * MathF.Cos(angle), 10 + step * 2, 50 * MathF.Sin(angle));
            var camera = Camera(eye, bounds.Center, step % 2 == 0 ? Vector3.UnitY : Vector3.UnitZ, orthographic);
            presentation.Update(pose, camera, TestContext.Current.CancellationToken);
            foreach (var position in positions)
            {
                Contains(bounds, Vector3.Transform(position, presentation.GetWorldCorrection(3)));
            }

            EqualBounds(bounds, presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken)!);
        }

        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(worlds, pose.WorldMatrices.ToArray());
        Assert.Equal(1, pose.Version);
    }

    /// <summary>Bounds use current posed deformation without reviving a stale camera publication or modifying pose data.</summary>
    [Fact]
    public void NewPoseCanBeMeasuredWithoutRepublishingStalePresentation()
    {
        var morph = new SceneMorphTarget("shift", [Vector3.UnitX * 10, Vector3.UnitX * 10, Vector3.UnitX * 10]);
        var document = Document([
                new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            ], [0], Triangle(0, morphs: [morph]),
            [new SceneAnimation("shift", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var restBounds = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken)!;
        presentation.Update(pose, Camera(new Vector3(0, 0, 20), Vector3.Zero, Vector3.UnitY, false),
            TestContext.Current.CancellationToken);
        var version = presentation.Version;
        var publicationPoseVersion = presentation.PoseVersion;
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        var positions = pose.GetWorldPositions(0).ToArray();

        var movedBounds = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken)!;

        Assert.True(movedBounds.Radius > restBounds.Radius * 5);
        Assert.Equal(version, presentation.Version);
        Assert.Equal(publicationPoseVersion, presentation.PoseVersion);
        Assert.Throws<InvalidOperationException>(() => presentation.GetWorldCorrection(0));
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        EqualBounds(restBounds, presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken)!);
    }

    /// <summary>Cancellation and invalid pose identity cannot publish partial bounds or alter a live presentation.</summary>
    [Fact]
    public void CancellationAndForeignOrIncompletePosesAreRejected()
    {
        var document = Document([
            new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
        ], [0]);
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var camera = Camera(new Vector3(0, 0, 10), Vector3.Zero, Vector3.UnitY, false);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var correction = presentation.GetWorldCorrection(0);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => presentation.MeasurePreviewBounds(pose, canceled.Token));
        var incomplete = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => presentation.MeasurePreviewBounds(incomplete,
            TestContext.Current.CancellationToken));
        var other = Document([new SceneNode("card", Matrix4x4.Identity, meshIndex: 0)], [0]);
        var (_, foreign) = Rest(other);
        Assert.Throws<ArgumentException>(() =>
            presentation.MeasurePreviewBounds(foreign, TestContext.Current.CancellationToken));
        Assert.Same(camera, presentation.Camera);
        Assert.Equal(1, presentation.Version);
        Assert.Equal(correction, presentation.GetWorldCorrection(0));
        Assert.Equal(1, pose.Version);
    }

    /// <summary>Double-precision distances permit finite large effects, while unrepresentable envelopes fail explicitly.</summary>
    /// <param name="overflow">Whether the translated sphere extends beyond finite Float32 coordinates.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeCoordinatesDoNotOverflowIntermediateFloatDistance(bool overflow)
    {
        var extent = overflow ? 1e38f : 1e20f;
        var primitive = new ScenePrimitive("large", [
            Vertex(new Vector3(0, extent, 0)), Vertex(new Vector3(0, -extent, 0)),
            Vertex(new Vector3(0, 0, extent))
        ], [0, 1, 2]);
        var transform = Matrix4x4.CreateTranslation(overflow ? float.MaxValue * .9f : 0, 0, 0);
        var document = Document([
            new SceneNode("card", transform, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
        ], [0], primitive);
        var (_, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        if (overflow)
        {
            Assert.Throws<ArithmeticException>(() =>
                presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken));
        }
        else
        {
            var bounds = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken)!;
            Assert.Equal(new Vector3(-extent), bounds.Minimum);
            Assert.Equal(new Vector3(extent), bounds.Maximum);
            Assert.True(double.IsFinite(bounds.Radius));
        }

        Assert.Null(presentation.Pose);
        Assert.Equal(0, presentation.Version);
        Assert.Equal(1, pose.Version);
    }

    /// <summary>Builds immutable source nodes around actual indexed geometry and optional authored animations.</summary>
    /// <param name="nodes">Original source hierarchy.</param>
    /// <param name="roots">Exact selected scene roots.</param>
    /// <param name="primitive">Optional custom primitive; otherwise the standard centered triangle is used.</param>
    /// <param name="animations">Optional complete source animation domain.</param>
    /// <returns>The immutable test scene.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<int> roots,
        ScenePrimitive? primitive = null, IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "preview", [new SceneDefinition("selected", roots)], nodes,
            [new SceneMesh("mesh", [primitive ?? Triangle(0)])], animations: animations);
    }

    /// <summary>Creates an actual portable camera with a specified eye, target, roll reference and projection.</summary>
    /// <param name="eye">Camera position.</param>
    /// <param name="target">A distinct world target.</param>
    /// <param name="up">Nonparallel roll reference.</param>
    /// <param name="orthographic">Whether to use parallel projection.</param>
    /// <returns>A complete camera frame for the real presentation evaluator.</returns>
    private static CameraFrame Camera(Vector3 eye, Vector3 target, Vector3 up, bool orthographic)
    {
        return new CameraFrame(new CameraPose(eye, target - eye, up),
            orthographic ? CameraLens.Orthographic(100, .1f, 1000) : CameraLens.Perspective(1, .1f, 1000), 1);
    }

    /// <summary>Requires an actual rendered point to remain within a measured conservative envelope.</summary>
    /// <param name="bounds">The stable preview bounds.</param>
    /// <param name="point">One actual camera-corrected point.</param>
    private static void Contains(Bounds3 bounds, Vector3 point)
    {
        Assert.InRange(point.X, bounds.Minimum.X, bounds.Maximum.X);
        Assert.InRange(point.Y, bounds.Minimum.Y, bounds.Maximum.Y);
        Assert.InRange(point.Z, bounds.Minimum.Z, bounds.Maximum.Z);
    }

    /// <summary>Compares the complete finite endpoints without relying on object identity.</summary>
    /// <param name="expected">Previously measured or separately established bounds.</param>
    /// <param name="actual">The bounds being compared.</param>
    private static void EqualBounds(Bounds3 expected, Bounds3 actual)
    {
        Assert.Equal(expected.Minimum, actual.Minimum);
        Assert.Equal(expected.Maximum, actual.Maximum);
    }
}
