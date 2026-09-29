using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks opt-in enclosing-placement ordering against literal geometry and actual camera presentation.</summary>
public sealed class SceneTriangleInspectionPriorityTests
{
    private static readonly int[] ExpectedCycle = [1, 2, 0, 3, 1];

    /// <summary>
    ///     External hits rank before nearer enclosing boxes while duplicate placements and the default order remain
    ///     exact.
    /// </summary>
    [Fact]
    public void EnclosuresFollowExternalHitsWithoutMergingNamedPlacements()
    {
        var document = new ModelDocument("fixture", "priority", [new SceneDefinition("scene", [0, 1, 2, 3])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("enclosure", [Box(Vector3.One)]), new SceneMesh("target", [Triangle(3)])]);
        var (_, pose) = Rest(document);
        var provider = Provider(pose);
        var defaultRequest = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, Ray(),
            InspectionTriangleFaces.Both);
        Assert.False(defaultRequest.PreferExternalHits);
        var defaults = provider.Query(defaultRequest, TestContext.Current.CancellationToken);
        Assert.Equal([0, 3, 1, 2], defaults.Select(static hit => hit.Target.OccurrenceIndex));
        Assert.Equal([1d, 1d, 3d, 3d], defaults.Select(static hit => hit.Distance!.Value));
        var request = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, Ray(),
            InspectionTriangleFaces.Both, preferExternalHits: true);
        var preferred = provider.Query(request, TestContext.Current.CancellationToken);
        Assert.Equal([1, 2, 0, 3], preferred.Select(static hit => hit.Target.OccurrenceIndex));
        Assert.Equal([3d, 3d, 1d, 1d], preferred.Select(static hit => hit.Distance!.Value));
        Assert.All(preferred, static hit => Assert.Equal(InspectionHitKind.PosedTriangle, hit.Kind));
        var selection = new InspectionSelection(8, 4);
        selection.Bind(provider.Domain);
        foreach (var expected in ExpectedCycle)
        {
            Assert.True(selection.TryApply(selection.BeginQuery(), preferred, InspectionMissBehavior.RetainSelection,
                TestContext.Current.CancellationToken));
            Assert.Equal(expected, selection.SelectedTarget!.OccurrenceIndex);
        }

        Assert.Equal([0, 3, 1, 2], provider.Query(defaultRequest, TestContext.Current.CancellationToken)
            .Select(static hit => hit.Target.OccurrenceIndex));
    }

    /// <summary>A ray origin inside a rotated box's world AABB remains external when outside its actual oriented bounds.</summary>
    [Fact]
    public void RotatedPlacementUsesOrientedContainment()
    {
        var transform = Matrix4x4.CreateRotationY(MathF.PI / 4) * Matrix4x4.CreateTranslation(.5f, 0, -1);
        var document = TwoTargets(transform);
        var (_, pose) = Rest(document);
        var provider = Provider(pose);
        var results = provider.Query(new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version,
            Ray(near: .01f),
            InspectionTriangleFaces.Both, preferExternalHits: true), TestContext.Current.CancellationToken);
        Assert.Equal([0, 1], results.Select(static hit => hit.Target.OccurrenceIndex));
        Assert.InRange(results[0].Distance!.Value, .35, .37);
        Assert.Equal(2d, results[1].Distance);
    }

    /// <summary>Containment and exact hits use one current camera correction; camera-only updates reject stale requests.</summary>
    [Fact]
    public void CameraPresentationChangesBoundsWithoutChangingSourcePose()
    {
        var transform = Matrix4x4.CreateRotationY(MathF.PI / 4) * Matrix4x4.CreateTranslation(1, 0, -1);
        var document = TwoTargets(transform, new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane));
        var (_, pose) = Rest(document);
        var original = pose.GetWorldPositions(0).ToArray();
        var provider = Provider(pose);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var frame = Frame(Vector3.UnitY);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        var request = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version,
            frame.CreateRay(new Vector2(.5f)), InspectionTriangleFaces.Both, presentation, true);
        var first = provider.Query(request, TestContext.Current.CancellationToken);
        Assert.Equal([0, 1], first.Select(static hit => hit.Target.OccurrenceIndex));
        Assert.InRange(first[0].Distance!.Value, .89, .91);
        var rolled = Frame(Vector3.UnitX);
        presentation.Update(pose, rolled, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => provider.Query(request, TestContext.Current.CancellationToken));
        var remaining = provider.Query(new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version,
            rolled.CreateRay(new Vector2(.5f)),
            InspectionTriangleFaces.Both, presentation, true), TestContext.Current.CancellationToken);
        Assert.Equal(1, Assert.Single(remaining).Target.OccurrenceIndex);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        var restored = provider.Query(new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version,
            frame.CreateRay(new Vector2(.5f)),
            InspectionTriangleFaces.Both, presentation, true), TestContext.Current.CancellationToken);
        Assert.Equal(first.Select(static hit => hit.Target), restored.Select(static hit => hit.Target));
        Assert.Equal(original, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(1, pose.Version);
    }

    /// <summary>Creates the same narrow box and a farther independent triangle for orientation-sensitive queries.</summary>
    /// <param name="transform">The authored box transform.</param>
    /// <param name="presentation">Optional explicit camera-facing behavior of the box alone.</param>
    /// <returns>A complete source with separate target identities and exact mesh indices.</returns>
    private static ModelDocument TwoTargets(Matrix4x4 transform, SceneNodePresentation? presentation = null)
    {
        return new ModelDocument("fixture", "oriented", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", transform, meshIndex: 0, presentation: presentation),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1)
            ],
            [new SceneMesh("box", [Box(new Vector3(2, .25f, .1f))]), new SceneMesh("target", [Triangle()])]);
    }

    /// <summary>Creates a closed indexed box whose complete referenced geometry defines its bounds.</summary>
    /// <param name="halfExtent">Positive half-width, half-height and half-depth.</param>
    /// <returns>Twelve independently intersectable triangles sharing eight literal corner vertices.</returns>
    private static ScenePrimitive Box(Vector3 halfExtent)
    {
        return new ScenePrimitive("box",
            [
                Vertex(new Vector3(-halfExtent.X, -halfExtent.Y, -halfExtent.Z)),
                Vertex(new Vector3(halfExtent.X, -halfExtent.Y, -halfExtent.Z)),
                Vertex(new Vector3(halfExtent.X, halfExtent.Y, -halfExtent.Z)),
                Vertex(new Vector3(-halfExtent.X, halfExtent.Y, -halfExtent.Z)),
                Vertex(new Vector3(-halfExtent.X, -halfExtent.Y, halfExtent.Z)),
                Vertex(new Vector3(halfExtent.X, -halfExtent.Y, halfExtent.Z)),
                Vertex(new Vector3(halfExtent.X, halfExtent.Y, halfExtent.Z)),
                Vertex(new Vector3(-halfExtent.X, halfExtent.Y, halfExtent.Z))
            ],
            [
                0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 0, 4, 5, 0, 5, 1,
                3, 2, 6, 3, 6, 7, 0, 3, 7, 0, 7, 4, 1, 5, 6, 1, 6, 2
            ]);
    }

    /// <summary>Creates an actual centered camera whose up axis controls presentation roll.</summary>
    /// <param name="up">The orthogonal authored camera up direction.</param>
    /// <returns>An immutable camera frame with a positive clipped center ray.</returns>
    private static CameraFrame Frame(Vector3 up)
    {
        return new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, up),
            CameraLens.Orthographic(2, .01f, 10), 1);
    }
}
