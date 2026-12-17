using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks outline placement, animated geometry and visibility using real published poses.</summary>
public sealed class SceneSelectionGeometryTests
{
    /// <summary>Only the exact selected placement contributes, with all its primitives and its authored orientation.</summary>
    [Fact]
    public void SelectionPreservesPlacementAndAllIndexedPrimitives()
    {
        var transform = Matrix4x4.CreateScale(2, 3, 1) * Matrix4x4.CreateRotationZ(.5f) *
                        Matrix4x4.CreateTranslation(5, 6, 7);
        var (_, pose) = Rest(Scene([Triangle(), Triangle(4, 2)], [Matrix4x4.Identity, transform]));
        Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 1, null, out var box,
            TestContext.Current.CancellationToken));
        Assert.False(box.UsesWorldBounds);
        Assert.Equal(transform, box.Transform);
        Assert.InRange(Vector3.Distance(new Vector3(-2, -2, -4), box.Bounds.Minimum), 0, .00001f);
        Assert.InRange(Vector3.Distance(new Vector3(2, 2, -2), box.Bounds.Maximum), 0, .00001f);
        var vertices = new Vector3[25];
        vertices[24] = new Vector3(99);
        SceneSelectionGeometry.WriteEdges(box, vertices);
        Assert.InRange(Vector3.Distance(Vector3.Transform(new Vector3(-2, -2, -4), transform), vertices[0]), 0,
            .00001f);
        Assert.InRange(Vector3.Distance(Vector3.Transform(new Vector3(2, -2, -4), transform), vertices[1]), 0, .00001f);
        Assert.Equal(new Vector3(99), vertices[24]);
        Assert.True(box.ContainsWorldPoint(Vector3.Transform(new Vector3(0, 0, -3), transform)));
        Assert.False(box.ContainsWorldPoint(Vector3.Zero));
    }

    /// <summary>A flattened source keeps its real zero-width world box instead of an invented selection volume.</summary>
    [Fact]
    public void SingularPlacementUsesActualWorldBounds()
    {
        var (_, pose) = Rest(Scene([Triangle()],
            [Matrix4x4.CreateScale(0, 2, 1) * Matrix4x4.CreateTranslation(5, 0, 0)]));
        Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 0, null, out var box,
            TestContext.Current.CancellationToken));
        Assert.True(box.UsesWorldBounds);
        Assert.Equal(Matrix4x4.Identity, box.Transform);
        Assert.Equal(new Vector3(5, -2, -2), box.Bounds.Minimum);
        Assert.Equal(new Vector3(5, 2, -2), box.Bounds.Maximum);
    }

    /// <summary>Morph sampling changes the selected outline and reverse seeking restores its original bounds.</summary>
    [Fact]
    public void MorphBoundsFollowThePublishedPoseWithoutAccumulation()
    {
        var morph = new SceneMorphTarget("offset", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var document = new ModelDocument("fixture", "morph", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [Triangle(morphs: [morph])])],
            animations: [new SceneAnimation("morph", [new SceneMorphTrack(0, 1, [0, 2], [0, 1])])]);
        var (evaluator, pose) = Rest(document);
        foreach (var time in new[] { 0f, 2f, 0f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 0, null, out var box,
                TestContext.Current.CancellationToken));
            Assert.Equal(new Vector3(-1 + time / 2, -1, -2), box.Bounds.Minimum);
            Assert.Equal(new Vector3(1 + time / 2, 1, -2), box.Bounds.Maximum);
        }
    }

    /// <summary>Hidden frames and sky have no outline; stale or canceled reads cannot publish geometry.</summary>
    [Fact]
    public async Task PresentationVisibilityAndLifetimeAreRequired()
    {
        var nodes = new[]
        {
            new SceneNode("first", Matrix4x4.Identity, meshIndex: 0,
                presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 0, 2, 2))),
            new SceneNode("second", Matrix4x4.Identity, meshIndex: 0,
                presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 1, 2, 2))),
            new SceneNode("sky", Matrix4x4.Identity, meshIndex: 0, presentation: new SceneNodePresentation(true))
        };
        var document = new ModelDocument("fixture", "frames", [new SceneDefinition("scene", [0, 1, 2])],
            nodes, [new SceneMesh("mesh", [Triangle()])]);
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 2, .1f, 10), 1);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 0, presentation, out _,
            TestContext.Current.CancellationToken));
        Assert.False(SceneSelectionGeometry.TryGetBounds(pose, 1, presentation, out _,
            TestContext.Current.CancellationToken));
        Assert.False(SceneSelectionGeometry.TryGetBounds(pose, 2, null, out _, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() =>
            SceneSelectionGeometry.TryGetBounds(pose, 0, null, out _, TestContext.Current.CancellationToken));
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() =>
            SceneSelectionGeometry.TryGetBounds(pose, 0, presentation, out _, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        Assert.Throws<OperationCanceledException>(() =>
            SceneSelectionGeometry.TryGetBounds(pose, 0, presentation, out _, cancellation.Token));
    }
}
