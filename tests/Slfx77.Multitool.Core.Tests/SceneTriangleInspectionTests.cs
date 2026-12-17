using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Independent scalar geometry, exact occurrence identity and bounded provider admission tests.</summary>
public sealed class SceneTriangleInspectionTests
{
    /// <summary>Authored zero-near and infinite-far lenses retain exact geometric hit admission.</summary>
    /// <param name="perspective">Whether to exercise the infinite-far perspective case.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthoredClipDomainsRemainInspectable(bool perspective)
    {
        var depth = perspective ? 1_000_000f : 0f;
        var (_, pose) = Rest(Scene([Triangle(depth)]));
        var lens = perspective ? CameraLens.AuthoredPerspective(1, 1) : CameraLens.AuthoredOrthographic(-2, 2, 0, 4);
        var frame = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY), lens, 1);
        var result = Assert.Single(Query(Provider(pose), pose, frame.CreateRay(new Vector2(.5f, .5f))));
        Assert.Equal((double)depth, result.Distance);
    }

    /// <summary>Admits exact near/far contacts but rejects their adjacent Float32 planes and behind-eye geometry.</summary>
    [Fact]
    public void ClosedClipIntervalDoesNotExpandToAdjacentPlanes()
    {
        foreach (var depth in new[] { 1f, 3f, MathF.BitDecrement(1), MathF.BitIncrement(3), -2f })
        {
            var (_, pose) = Rest(Scene([Triangle(depth)]));
            var results = Query(Provider(pose), pose, Ray(near: 1, far: 3));
            if (depth is 1 or 3)
            {
                var hit = Assert.Single(results);
                Assert.Equal((double)depth, hit.Distance);
                Assert.Equal(new Vector3(0, 0, -depth), hit.Position);
            }
            else
            {
                Assert.Empty(results);
            }
        }
    }

    /// <summary>Uses independent camera geometry for off-axis perspective and orthographic rays.</summary>
    /// <param name="perspective">Whether to use a 3-4-5 perspective direction or parallel orthographic ray.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ActualCameraRaysReachKnownOffAxisPoint(bool perspective)
    {
        var (_, pose) = Rest(Scene([Triangle(extent: 4)]));
        var lens = perspective ? CameraLens.Perspective(MathF.PI / 2, 1, 4) : CameraLens.Orthographic(4, 1, 4);
        var frame = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY), lens, .75f);
        var hit = Assert.Single(Query(Provider(pose), pose, frame.CreateRay(new Vector2(1, .5f))));
        Assert.InRange(Math.Abs(hit.Distance!.Value - (perspective ? 2.5 : 2)), 0, .00001);
        Assert.InRange(Vector3.Distance(new Vector3(1.5f, 0, -2), hit.Position!.Value), 0, .00001f);
    }

    /// <summary>Closed computed barycentric comparisons include vertices and edges without inflating exterior geometry.</summary>
    /// <param name="x">Literal camera X.</param>
    /// <param name="y">Literal camera Y.</param>
    /// <param name="expected">Whether the hand-defined triangle contains that point.</param>
    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(0, -1, true)]
    [InlineData(-1, -1, true)]
    [InlineData(0, 0, true)]
    [InlineData(1, 1, false)]
    public void EdgeVertexAndExteriorPointsUseClosedGeometry(float x, float y, bool expected)
    {
        var (_, pose) = Rest(Scene([Triangle()]));
        var results = Query(Provider(pose), pose, Ray(x, y));
        if (expected)
        {
            Assert.Equal(new Vector3(x, y, -2), Assert.Single(results).Position);
        }
        else
        {
            Assert.Empty(results);
        }
    }

    /// <summary>Parallel, coplanar and degenerate triangles do not fabricate a unique geometric hit.</summary>
    /// <param name="kind">One independently specified zero-determinant configuration.</param>
    [Theory]
    [InlineData("parallel")]
    [InlineData("coplanar")]
    [InlineData("degenerate")]
    public void UndefinedSingleIntersectionsAreMisses(string kind)
    {
        Vector3[] points = kind switch
        {
            "parallel" => [new Vector3(-1, 1, -1), new Vector3(1, 1, -1), new Vector3(0, 1, -3)],
            "coplanar" => [new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(0, 0, -3)],
            _ => [new Vector3(0, 0, -2), new Vector3(1, 0, -2), new Vector3(2, 0, -2)]
        };
        var (_, pose) = Rest(Scene([new ScenePrimitive("same", points.Select(Vertex), [0, 1, 2])]));
        Assert.Empty(Query(Provider(pose), pose));
    }

    /// <summary>Scaled finite triangles remain queryable without a fixed mesh-unit determinant epsilon.</summary>
    /// <param name="extent">A planar extent whose squared scale challenges Float32 arithmetic.</param>
    [Theory]
    [InlineData(1e-30f)]
    [InlineData(1e30f)]
    public void Binary64GeometryHandlesSmallAndLargeFiniteExtents(float extent)
    {
        var (_, pose) = Rest(Scene([Triangle(extent: extent)]));
        var hit = Assert.Single(Query(Provider(pose), pose));
        Assert.Equal(2d, hit.Distance);
        Assert.Equal(new Vector3(0, 0, -2), hit.Position);
    }

    /// <summary>Face policy uses actual ordered world positions, including reflected nonuniform placements.</summary>
    /// <param name="reverse">Whether source indices reverse the face.</param>
    /// <param name="reflect">Whether the placement reverses orientation while changing scale.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void WorldWindingIsExplicitAndIndependentOfNativeRasterizerPolicy(bool reverse, bool reflect)
    {
        var transform = Matrix4x4.CreateScale(reflect ? -2 : 2, 3, 1);
        var (_, pose) = Rest(Scene([Triangle(reverse: reverse)], [transform]));
        var provider = Provider(pose);
        Assert.Single(Query(provider, pose, faces: InspectionTriangleFaces.Both));
        var front = Query(provider, pose, faces: InspectionTriangleFaces.Front);
        var back = Query(provider, pose, faces: InspectionTriangleFaces.Back);
        Assert.Equal(reverse == reflect ? 1 : 0, front.Count);
        Assert.Equal(reverse == reflect ? 0 : 1, back.Count);
    }

    /// <summary>Zero-alpha/mask/blend surfaces remain geometric candidates, with no visible-pixel promise.</summary>
    /// <param name="mode">The material mode that this provider intentionally does not sample.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque)]
    [InlineData(SceneAlphaMode.Mask)]
    [InlineData(SceneAlphaMode.Blend)]
    public void AlphaAndDoubleSidedMaterialFlagsDoNotChangeDeclaredGeometricPolicy(SceneAlphaMode mode)
    {
        var material = new SceneMaterial("same", new Vector4(1, 1, 1, 0), alphaMode: mode, doubleSided: true);
        var (_, pose) = Rest(Scene([Triangle(reverse: true, material: 0)], materials: [material]));
        var provider = Provider(pose);
        Assert.Equal(InspectionHitKind.PosedTriangle, Assert.Single(Query(provider, pose)).Kind);
        Assert.Empty(Query(provider, pose, faces: InspectionTriangleFaces.Front));
    }

    /// <summary>Combines a placement's primitives, retaining its nearest exact primitive and first triangle tie.</summary>
    [Fact]
    public void NearestSurfacePerPlacementKeepsOriginalPrimitiveAndTriangleOrder()
    {
        var near = Triangle();
        var repeated = new ScenePrimitive("same", near.Vertices, [0, 1, 2, 0, 1, 2]);
        var (_, pose) = Rest(Scene([Triangle(4), repeated, Triangle()]));
        var provider = Provider(pose);
        var hit = Assert.Single(Query(provider, pose));
        Assert.Equal(1, provider.Domain.TargetCount);
        Assert.Equal(0, provider.GetNodeIndex(hit.Target));
        Assert.Equal(1, hit.PrimitiveIndex);
        Assert.Equal(0, hit.TriangleIndex);
        Assert.Equal(2d, hit.Distance);
    }

    /// <summary>Equal labels/content are separate node targets; ordering is distance then original occurrence.</summary>
    [Fact]
    public void SharedMeshPlacementsRetainDeeperCandidatesAndStableDistanceTies()
    {
        var (_, pose) = Rest(Scene([Triangle()],
            [Matrix4x4.CreateTranslation(0, 0, -1), Matrix4x4.Identity, Matrix4x4.Identity]));
        var provider = Provider(pose);
        var results = Query(provider, pose);
        Assert.Collection(results,
            first =>
            {
                Assert.Equal(1, provider.GetNodeIndex(first.Target));
                Assert.Equal(2d, first.Distance);
            },
            second =>
            {
                Assert.Equal(2, provider.GetNodeIndex(second.Target));
                Assert.Equal(2d, second.Distance);
            },
            third =>
            {
                Assert.Equal(0, provider.GetNodeIndex(third.Target));
                Assert.Equal(3d, third.Distance);
            });
        Assert.NotEqual(results[0].Target, results[1].Target);
        Assert.Same(provider.Document, results[0].Target.Domain.CatalogIdentity);
    }

    /// <summary>Original indices above UInt16 and unreferenced outliers are not welded, narrowed or treated as hits.</summary>
    [Fact]
    public void OrderedIndex65536SurvivesAndUnreferencedVerticesDoNotParticipate()
    {
        var vertices = Enumerable.Repeat(Vertex(new Vector3(float.MaxValue)), 65538).ToArray();
        vertices[65536] = Vertex(new Vector3(-1, -1, -2));
        vertices[0] = Vertex(new Vector3(1, -1, -2));
        vertices[65537] = Vertex(new Vector3(0, 1, -2));
        var primitive = new ScenePrimitive("same", vertices, [65536, 0, 65537]);
        var (_, pose) = Rest(Scene([primitive]));
        var hit = Assert.Single(Query(Provider(pose), pose));
        Assert.Equal(new Vector3(0, 0, -2), hit.Position);
        Assert.Equal(0, hit.TriangleIndex);
        Assert.Equal(65536, primitive.Indices[hit.TriangleIndex!.Value * 3]);
        Assert.Equal(65538, pose.GetWorldPositions(0).Length);
    }

    /// <summary>Each preparation count limit rejects a real oversized layout before any query can run.</summary>
    /// <param name="kind">The preparation count restricted below this two-placement fixture.</param>
    [Theory]
    [InlineData("targets")]
    [InlineData("instances")]
    [InlineData("triangles")]
    public void PreparationBudgetsRejectRealLayoutCounts(string kind)
    {
        var (_, pose) = Rest(Scene([Triangle()], [Matrix4x4.Identity, Matrix4x4.Identity]));
        var limits = new SceneTriangleInspectionLimits(kind == "targets" ? 1 : 2,
            kind == "instances" ? 1 : 2, kind == "triangles" ? 1 : 2, 2);
        Assert.Throws<InvalidOperationException>(() => Provider(pose, limits));
        Assert.Equal(1, pose.Version);
        Assert.Equal(new Vector3(-1, -1, -2), pose.GetWorldPositions(1).Span[0]);
    }

    /// <summary>Result overflow returns no truncated batch and leaves controller admission available for a valid query.</summary>
    [Fact]
    public void ResultBudgetFailureDoesNotPublishOrConsumeSelectionQuery()
    {
        var (_, pose) = Rest(Scene([Triangle()], [Matrix4x4.Identity, Matrix4x4.CreateScale(-1, 1, 1)]));
        var provider = Provider(pose, new SceneTriangleInspectionLimits(2, 2, 2, 1));
        var selection = new InspectionSelection(4, 2);
        selection.Bind(provider.Domain);
        selection.Select(new InspectionTarget(provider.Domain, 1));
        var token = selection.BeginQuery();
        Assert.Throws<InvalidOperationException>(() => Query(provider, pose));
        Assert.Equal(1, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(0, selection.HistoryCount);
        var results = Query(provider, pose, faces: InspectionTriangleFaces.Front);
        Assert.True(selection.TryApply(token, results, InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(1, selection.HistoryCount);
    }

    /// <summary>Foreign domain/document/scene requests cannot borrow positions under another source interpretation.</summary>
    [Fact]
    public void ExactDomainDocumentAndSceneAreRequiredEvenWhenNumbersAndNamesMatch()
    {
        var source = new ModelDocument("fixture", "same",
            [new SceneDefinition("same", [0]), new SceneDefinition("same", [0])],
            [new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("same", [Triangle()])]);
        var (evaluator, pose) = Rest(source);
        var sourceMarker = new object();
        var limits = new SceneTriangleInspectionLimits(1, 1, 1, 1);
        var provider =
            new SceneTriangleInspectionProvider(sourceMarker, 7, pose, limits, TestContext.Current.CancellationToken);
        var secondProvider =
            new SceneTriangleInspectionProvider(sourceMarker, 7, pose, limits, TestContext.Current.CancellationToken);
        var otherScene = evaluator.CreateWorkspace(1, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(otherScene, TestContext.Current.CancellationToken);
        var (_, otherDocument) = Rest(Scene([Triangle()]));
        foreach (var request in new[]
                 {
                     new SceneTriangleInspectionRequest(secondProvider.Domain, pose, pose.Version, Ray(),
                         InspectionTriangleFaces.Both),
                     new SceneTriangleInspectionRequest(provider.Domain, otherScene, otherScene.Version, Ray(),
                         InspectionTriangleFaces.Both),
                     new SceneTriangleInspectionRequest(provider.Domain, otherDocument, otherDocument.Version, Ray(),
                         InspectionTriangleFaces.Both)
                 })
        {
            Assert.Throws<ArgumentException>(() => provider.Query(request, TestContext.Current.CancellationToken));
        }

        Assert.Throws<ArgumentException>(() => provider.GetNodeIndex(new InspectionTarget(secondProvider.Domain, 0)));
        Assert.Single(Query(provider, pose));
    }

    /// <summary>Pre-canceled preparation/query and unpopulated poses cannot produce a partial or default hit.</summary>
    [Fact]
    public void CancellationAndEmptyUnpopulatedStateDoNotFabricateResults()
    {
        var source = new ModelDocument("fixture", "empty", [new SceneDefinition("same", [])], [], []);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var limits = new SceneTriangleInspectionLimits(0, 0, 0, 0);
        Assert.Throws<OperationCanceledException>(() =>
            new SceneTriangleInspectionProvider(new object(), 0, pose, limits, new CancellationToken(true)));
        var provider = Provider(pose, limits);
        var request = new SceneTriangleInspectionRequest(provider.Domain, pose, 1, Ray(), InspectionTriangleFaces.Both);
        Assert.Throws<InvalidOperationException>(() => provider.Query(request, TestContext.Current.CancellationToken));
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => provider.Query(request, new CancellationToken(true)));
        Assert.Empty(provider.Query(request, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InspectionTarget(provider.Domain, 0));
    }

    /// <summary>Actual provider results drive cycling and source changes reject old batches before selection.</summary>
    [Fact]
    public void OwnedProviderBatchesCycleAndCannotCrossReplacementDomains()
    {
        var (_, pose) = Rest(Scene([Triangle()], [Matrix4x4.Identity, Matrix4x4.Identity]));
        var provider = Provider(pose);
        var selection = new InspectionSelection(4, 2);
        selection.Bind(provider.Domain);
        var results = Query(provider, pose);
        Assert.Throws<NotSupportedException>(() => ((IList<InspectionResult>)results).Clear());
        foreach (var expected in new[] { 0, 1, 0 })
        {
            Assert.True(selection.TryApply(selection.BeginQuery(), Query(provider, pose),
                InspectionMissBehavior.RetainSelection, TestContext.Current.CancellationToken));
            Assert.Equal(expected, provider.GetNodeIndex(selection.SelectedTarget!));
        }

        var pending = selection.BeginQuery();
        var replacement = Provider(pose);
        selection.Bind(replacement.Domain);
        Assert.False(selection.TryApply(pending, results, InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Null(selection.SelectedTarget);
        Assert.Equal(0, selection.HistoryCount);
        Assert.True(selection.TryApply(selection.BeginQuery(), Query(replacement, pose),
            InspectionMissBehavior.RetainSelection, TestContext.Current.CancellationToken));
        Assert.NotEqual(results[0].Target, selection.SelectedTarget);
    }
}
