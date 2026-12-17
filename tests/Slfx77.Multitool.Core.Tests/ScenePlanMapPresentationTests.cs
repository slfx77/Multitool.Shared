using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Evaluator-backed plan-map identity, projection, deformation, presentation and bounded-admission checks.</summary>
public sealed class ScenePlanMapPresentationTests
{
    /// <summary>Gets the test runner's cancellation token for all source sampling and plan creation.</summary>
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A sheared child and translated parent are evaluated once, retaining original node/domain identities.</summary>
    [Fact]
    public void HierarchyAndOriginalPlacementIdentitySurviveProjection()
    {
        var shear = Matrix4x4.Identity;
        shear.M12 = 1;
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [2])],
            [
                new SceneNode("same", shear, meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(3, 4, -2), [0])
            ],
            [new SceneMesh("same", [Triangle(0)])]);
        var (_, pose) = Rest(source);
        var mapping = Provider(pose);
        var plan = ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token);
        Assert.Same(mapping.Domain, plan.Domain);
        Assert.Same(mapping.Domain, plan.Document.Domain);
        Assert.Same(plan, plan.Provider);
        Assert.Equal([new MapPoint(2, 2), new MapPoint(4, 4), new MapPoint(3, 5)],
            Assert.Single(Assert.Single(plan.Document.Layers).Shapes).Points);
        var hit = Assert.Single(Hits(plan, 3, 4));
        Assert.Equal(new Vector3(3, 4, -2), hit.Position);
        Assert.Equal(InspectionHitKind.MapMarker, hit.Kind);
        Assert.Equal(0, mapping.GetNodeIndex(hit.Target));
        Assert.Equal(new InspectionTarget(mapping.Domain, 0), hit.Target);
        Assert.Equal(new MapRectangle(2, 2, 2, 3), plan.Describe(hit.Target).Bounds);
    }

    /// <summary>An X/Z plane ranks +Y height first; duplicate names and shared meshes retain independent placements.</summary>
    [Fact]
    public void HighestPlaneNormalDepthThenOccurrenceOrdersOverlappingPlacements()
    {
        var primitive = new ScenePrimitive("floor",
            [Vertex(new Vector3(-1, 0, -1)), Vertex(new Vector3(1, 0, -1)), Vertex(new Vector3(0, 0, 1))], [0, 1, 2]);
        var source = Scene([primitive], [
            Matrix4x4.CreateTranslation(0, 2, 0),
            Matrix4x4.CreateTranslation(0, 5, 0), Matrix4x4.CreateTranslation(0, 5, 0)
        ]);
        var (_, pose) = Rest(source);
        var plan = ScenePlanMapPresentation.Create(Provider(pose), pose, Plane(Vector3.UnitZ), Token);
        var hits = Hits(plan);
        Assert.Equal([1, 2, 0], hits.Select(hit => hit.Target.OccurrenceIndex));
        Assert.Equal(new Vector3(0, 5, 0), hits[0].Position);
        Assert.Equal(new Vector3(0, 2, 0), hits[2].Position);
        Assert.All(hits, hit => Assert.Null(hit.Distance));
    }

    /// <summary>
    ///     Exact projected triangles reject empty corners inside their bounds even when the view supplies large marker
    ///     tolerance.
    /// </summary>
    [Fact]
    public void TriangleFootprintsDoNotBecomeBoundingBoxHits()
    {
        var (_, pose) = Rest(Scene([Triangle()]));
        var plan = ScenePlanMapPresentation.Create(Provider(pose), pose, Plane(), Token);
        Assert.Empty(Hits(plan, .9, .9, 100));
        Assert.Equal(InspectionHitKind.MapMarker, Assert.Single(Hits(plan)).Kind);
        Assert.Empty(plan.Query(new MapInspectionContext(new MapPoint(0, 0), 0, new HashSet<string>()), Token));
    }

    /// <summary>
    ///     Skewed and scaled explicit axes retain their actual units and offset rather than assuming a fixed world
    ///     projection.
    /// </summary>
    [Fact]
    public void ExplicitSkewedPlanePreservesCoordinatesAndWorldEvidence()
    {
        var (_, pose) = Rest(Scene([Triangle(0)], [Matrix4x4.CreateTranslation(10, 20, -3)]));
        var coordinates = new MapCoordinateSpace("world", "cell", "fixture", new Vector3(10, 20, 4),
            new Vector3(2, 0, 0), new Vector3(1, 3, 0));
        var plan = ScenePlanMapPresentation.Create(Provider(pose), pose, coordinates, Token);
        Assert.Equal(new Vector3(10, 20, -3), Assert.Single(Hits(plan)).Position);
        Assert.Same(coordinates, plan.Document.Coordinates);
        var points = Assert.Single(plan.Document.Layers[0].Shapes).Points;
        Assert.Equal(-1d / 3, points[0].X, 12);
        Assert.Equal(-1d / 3, points[0].Y, 12);
        Assert.Equal(2d / 3, points[1].X, 12);
    }

    /// <summary>Morph-before-skin positions are copied; recycling both mutable pose banks cannot alter an existing plan.</summary>
    [Fact]
    public void DeformedSnapshotRemainsIndependentOfLaterPoseSampling()
    {
        var morph = new SceneMorphTarget("shift", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = new ModelDocument("fixture", "skin", [new SceneDefinition("skin", [0, 1])],
            [
                new SceneNode("joint", Matrix4x4.CreateScale(2, 3, 1)),
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [Triangle(influences: Influences([0], [1]), morphs: [morph])])],
            animations: [new SceneAnimation("shift", [new SceneMorphTrack(1, 1, [0, 2], [0, 1])])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])]);
        var (evaluator, pose) = Rest(source);
        var mapping = Provider(pose);
        var rest = ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token);
        Assert.Empty(Hits(rest, 2.5, -2));
        evaluator.EvaluateClip(pose, 0, 1, Token);
        var moved = ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token);
        var points = moved.Document.Layers[0].Shapes[0].Points.ToArray();
        Assert.Equal(new Vector3(2.5f, -2, -2), Assert.Single(Hits(moved, 2.5, -2)).Position);
        evaluator.EvaluateRest(pose, Token);
        evaluator.EvaluateRest(pose, Token);
        Assert.Equal(2, moved.PoseVersion);
        Assert.Equal(points, moved.Document.Layers[0].Shapes[0].Points);
        Assert.Single(Hits(moved, 2.5, -2));
        Assert.Empty(Hits(rest, 2.5, -2));
    }

    /// <summary>The ninth influence contributes to the plan exactly as it does to the complete evaluated 3D pose.</summary>
    [Fact]
    public void CompleteSkinInfluencesAreNotReducedForPlanGeometry()
    {
        float[] weights = [1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, .5f];
        var nodes = Enumerable.Range(0, 9).Select(index => new SceneNode("joint",
            index == 8 ? Matrix4x4.CreateTranslation(4, 0, 0) : Matrix4x4.Identity)).ToList();
        nodes.Add(new SceneNode("mesh", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0, skinIndex: 0));
        nodes.Add(new SceneNode("skeleton", Matrix4x4.Identity, Enumerable.Range(0, 9)));
        var source = new ModelDocument("fixture", "skin", [new SceneDefinition("skin", [9, 10])], nodes,
            [new SceneMesh("mesh", [Triangle(influences: Influences(Enumerable.Range(0, 9).ToArray(), weights))])],
            skins: [new SceneSkin("skin", Enumerable.Range(0, 9), Enumerable.Repeat(Matrix4x4.Identity, 9))]);
        var (_, pose) = Rest(source);
        var mapping = Provider(pose);
        var plan = ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token);
        var hit = Assert.Single(Hits(plan, 2));
        Assert.Equal(new Vector3(2, 0, -2), hit.Position);
        Assert.Equal(9, mapping.GetNodeIndex(hit.Target));
        Assert.Empty(Hits(plan));
    }

    /// <summary>Sky exclusion is inherited through non-mesh ancestors without removing ordinary placements of the same mesh.</summary>
    [Fact]
    public void SkySubtreesAreExplicitlyExcluded()
    {
        var source = new ModelDocument("fixture", "sky", [new SceneDefinition("sky", [0, 2])],
            [
                new SceneNode("sky", Matrix4x4.Identity, [1], presentation: new SceneNodePresentation(true)),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("same", [Triangle()])]);
        var (_, pose) = Rest(source);
        var mapping = Provider(pose);
        var plan = ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token);
        Assert.Single(plan.Document.Layers[0].Shapes);
        Assert.Equal(2, mapping.GetNodeIndex(Assert.Single(Hits(plan)).Target));
        Assert.Null(plan.Describe(new InspectionTarget(mapping.Domain, 0)).Bounds);
    }

    /// <summary>
    ///     Camera-facing geometry requires and copies the actual presentation correction; later camera changes leave the
    ///     plan intact.
    /// </summary>
    [Fact]
    public void BillboardNeedsCurrentPresentationAndCopiesItsActualCameraCorrection()
    {
        var source = new ModelDocument("fixture", "card", [new SceneDefinition("card", [0])],
        [
            new SceneNode("card", Matrix4x4.CreateTranslation(5, 6, 7), meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
        ], [new SceneMesh("card", [Triangle(0)])]);
        var (_, pose) = Rest(source);
        var mapping = Provider(pose);
        Assert.Throws<NotSupportedException>(() => ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token));
        var presentation = new ScenePresentationWorkspace(source, 0, Token);
        presentation.Update(pose, Camera(Vector3.UnitX), Token);
        var plan = ScenePlanMapPresentation.Create(mapping, pose, Plane(), presentation, Token);
        Assert.Equal(1, plan.PresentationVersion);
        Assert.Equal([new MapPoint(4, 7), new MapPoint(4, 5), new MapPoint(6, 6)],
            plan.Document.Layers[0].Shapes[0].Points);
        presentation.Update(pose, Camera(Vector3.UnitY), Token);
        Assert.Equal(new MapPoint(4, 7), plan.Document.Layers[0].Shapes[0].Points[0]);
        Assert.Equal(new Vector3(5, 6, 7), Assert.Single(Hits(plan, 5, 6)).Position);
    }

    /// <summary>Only the current flipbook member is copied, preserving original occurrence IDs through a later seek.</summary>
    [Fact]
    public void FlipbookVisibilityIsSnapshotBoundAndUnpreparedOrStalePresentationIsRejected()
    {
        var source = new ModelDocument("fixture", "frames", [new SceneDefinition("frames", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("g", 0, 2, 2))),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("g", 1, 2, 2)))
            ],
            [new SceneMesh("same", [Triangle()])], animations: [new SceneAnimation("frames", [], durationSeconds: 2)]);
        var (evaluator, pose) = Rest(source);
        var mapping = Provider(pose);
        Assert.Throws<NotSupportedException>(() => ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token));
        var presentation = new ScenePresentationWorkspace(source, 0, Token);
        Assert.Throws<InvalidOperationException>(() =>
            ScenePlanMapPresentation.Create(mapping, pose, Plane(), presentation, Token));
        presentation.Update(pose, Camera(), Token);
        var first = ScenePlanMapPresentation.Create(mapping, pose, Plane(), presentation, Token);
        evaluator.EvaluateClip(pose, 0, 1, Token);
        Assert.Throws<InvalidOperationException>(() =>
            ScenePlanMapPresentation.Create(mapping, pose, Plane(), presentation, Token));
        presentation.Update(pose, Camera(), Token);
        var second = ScenePlanMapPresentation.Create(mapping, pose, Plane(), presentation, Token);
        Assert.Equal(0, Assert.Single(Hits(first)).Target.OccurrenceIndex);
        Assert.Equal(1, Assert.Single(Hits(second)).Target.OccurrenceIndex);
        Assert.Single(first.Document.Layers[0].Shapes);
        Assert.Single(second.Document.Layers[0].Shapes);
    }

    /// <summary>Walls seen edge-on remain labeled bounds markers; they never masquerade as an exact projected triangle.</summary>
    [Fact]
    public void DegenerateProjectedTriangleHasExplicitBoundsEvidence()
    {
        var (_, pose) = Rest(Scene([Triangle()]));
        var plan = ScenePlanMapPresentation.Create(Provider(pose), pose, Plane(Vector3.UnitZ), Token);
        var hit = Assert.Single(Hits(plan, 0, -2));
        Assert.Equal(InspectionHitKind.Bounds, hit.Kind);
        Assert.Null(hit.Position);
        Assert.Equal(MapShapeKind.Rectangle, plan.Document.Layers[0].Shapes[0].Kind);
        Assert.Contains(plan.Describe(hit.Target).Properties,
            property => property.Value.Contains("degenerate bounds", StringComparison.Ordinal));
        Assert.Empty(Hits(plan));
    }

    /// <summary>Shape admission counts placed triangles before copying and never silently drops an excess triangle.</summary>
    [Fact]
    public void GeometryBudgetRejectsAnExcessTriangleBeforeCopying()
    {
        var triangle = Triangle();
        var primitive = new ScenePrimitive("many", triangle.Vertices,
            Enumerable.Range(0, MapLimits.MaximumShapes + 1).SelectMany(_ => new[] { 0, 1, 2 }));
        var (_, pose) = Rest(Scene([primitive]));
        var mapping = Provider(pose, new SceneTriangleInspectionLimits(1, 1, MapLimits.MaximumShapes + 1, 1));
        var error = Assert.Throws<InvalidOperationException>(() =>
            ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token));
        Assert.Contains("not truncated", error.Message, StringComparison.Ordinal);
    }

    /// <summary>One map may contain many placements, but a query returns a complete bounded batch or an explicit failure.</summary>
    [Fact]
    public void OverlapBudgetIsExplicitAndDoesNotTruncate()
    {
        var (_, pose) = Rest(Scene([Triangle()], Enumerable.Repeat(Matrix4x4.Identity, 65)));
        var mapping = Provider(pose, new SceneTriangleInspectionLimits(65, 65, 65, 65));
        var plan = ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token);
        Assert.Equal(65, plan.Document.Layers[0].Shapes.Count);
        var error = Assert.Throws<InvalidOperationException>(() => Hits(plan));
        Assert.Contains("not truncated", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Cancellation, incomplete poses, missing world mappings and unrelated source domains fail at admission.</summary>
    [Fact]
    public void CanceledUnpublishedAndMismatchedInputsAreRejected()
    {
        var (evaluator, pose) = Rest(Scene([Triangle()]));
        var mapping = Provider(pose);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ScenePlanMapPresentation.Create(mapping, pose, Plane(), canceled.Token));
        var unpublished = evaluator.CreateWorkspace(0, Token);
        Assert.Throws<InvalidOperationException>(() =>
            ScenePlanMapPresentation.Create(mapping, unpublished, Plane(), Token));
        Assert.Throws<ArgumentException>(() =>
            ScenePlanMapPresentation.Create(mapping, pose, new MapCoordinateSpace("w", null, "u"), Token));
        var (_, otherPose) = Rest(Scene([Triangle()]));
        Assert.Throws<ArgumentException>(() => ScenePlanMapPresentation.Create(mapping, otherPose, Plane(), Token));
        var plan = ScenePlanMapPresentation.Create(mapping, pose, Plane(), Token);
        Assert.Throws<ArgumentException>(() => plan.Describe(new InspectionTarget(Provider(otherPose).Domain, 0)));
        Assert.Throws<OperationCanceledException>(() => plan.Query(Context(0, 0), canceled.Token));
    }

    /// <summary>Language-only description updates preserve the document, exact target, source indices and projected bounds.</summary>
    [Fact]
    public void DescriptionsLocalizeWithoutRecreatingTheGeometrySnapshot()
    {
        var (_, pose) = Rest(Scene([Triangle()]));
        var plan = ScenePlanMapPresentation.Create(Provider(pose), pose, Plane(), Token);
        var target = Assert.Single(Hits(plan)).Target;
        var english = plan.Describe(target, SharedStrings.Create(CultureInfo.GetCultureInfo("en-US")));
        var pseudo = plan.Describe(target, SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), true));
        Assert.Equal("Node", english.Properties[0].Key);
        Assert.StartsWith("[Node", pseudo.Properties[0].Key, StringComparison.Ordinal);
        Assert.Equal(english.Properties[0].Value, pseudo.Properties[0].Value);
        Assert.Equal(english.Bounds, pseudo.Bounds);
        Assert.Equal(target, Assert.Single(Hits(plan)).Target);
        Assert.Equal("SceneMap.GeometryLayer", Assert.Single(plan.Document.Layers).LabelResourceKey);
    }

    /// <summary>Builds an explicit fixture plane with positive normal cross(vertical, horizontal).</summary>
    private static MapCoordinateSpace Plane(Vector3? vertical = null)
    {
        return new MapCoordinateSpace("world", "cell", "fixture units",
            Vector3.Zero, Vector3.UnitX, vertical ?? Vector3.UnitY);
    }

    /// <summary>Builds a real camera whose roll can exercise actual billboard corrections.</summary>
    private static CameraFrame Camera(Vector3? up = null)
    {
        return new CameraFrame(new CameraPose(new Vector3(5, 6, 20), -Vector3.UnitZ,
            up ?? Vector3.UnitY), CameraLens.Orthographic(20, .1f, 100), 1);
    }

    /// <summary>Creates the actual copied map query input with only the geometry layer visible.</summary>
    private static MapInspectionContext Context(double x, double y, double tolerance = 0)
    {
        return new MapInspectionContext(new MapPoint(x, y), tolerance,
            new HashSet<string>(StringComparer.Ordinal) { ScenePlanMapPresentation.GeometryLayerId });
    }

    /// <summary>Invokes the public common map provider using literal test coordinates.</summary>
    private static IReadOnlyList<InspectionResult> Hits(ScenePlanMapPresentation plan, double x = 0, double y = 0,
        double tolerance = 0)
    {
        return plan.Provider.Query(Context(x, y, tolerance), Token);
    }
}
