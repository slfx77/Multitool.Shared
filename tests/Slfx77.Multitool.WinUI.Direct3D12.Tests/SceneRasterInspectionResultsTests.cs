using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks copied raster identities, source mapping, depth evidence and complete result ordering without a GPU.</summary>
public sealed class SceneRasterInspectionResultsTests
{
    private static readonly int[] NearOrder = [0, 1, 2];
    private static readonly int[] ExternalOrder = [1, 2, 0];
    private static readonly int[] RankedOrder = [2, 1, 0];
    private static readonly int[] RankedPriorities = [10, -2, 1, 3, 5, 0];
    private static readonly int[] SeparatedDepthOrder = [0, 2];

    /// <summary>Tested-depth ranking may reverse displayed targets without replacing their original posed coordinates.</summary>
    /// <param name="useRasterDepth">Whether to rank the same depth pairs by actual raster testing or ordinary posed distance.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BiasedOrderingRetainsOriginalPositionsAndDistances(bool useRasterDepth)
    {
        var (pose, provider) = Fixture();
        SceneInspectionCandidate[] candidates = [Candidate(2), Candidate(0), Candidate(1)];
        SceneInspectionPixel[] pixels = [new(5, 1, .5f, .1f), new(2, 1, .1f, .8f), new(3, 2, .3f, .2f)];

        var results = Resolve(provider, pose, candidates, pixels, useRasterDepth: useRasterDepth);

        Assert.Equal(useRasterDepth ? RankedOrder : NearOrder, results.Select(result => result.Target.OccurrenceIndex));
        foreach (var result in results)
        {
            var target = result.Target.OccurrenceIndex;
            Assert.Same(provider.Domain, result.Target.Domain);
            Assert.Equal(InspectionHitKind.RasterizedTriangle, result.Kind);
            AssertClose(2 + 2 * target, result.Distance!.Value);
            AssertClose(-2 - 2 * target, result.Position!.Value.Z);
        }

        Assert.Equal(1, results.Single(result => result.Target.OccurrenceIndex == 0).PrimitiveIndex);
        Assert.Equal(1, results.Single(result => result.Target.OccurrenceIndex == 1).TriangleIndex);
    }

    /// <summary>External placement preference remains ahead of tested-depth ranking even when enclosed geometry wins depth.</summary>
    [Fact]
    public void ExternalPreferencePrecedesBiasedRasterDepth()
    {
        var (pose, provider) = Fixture();
        SceneInspectionCandidate[] candidates =
            [Candidate(2), Candidate(0) with { EnclosesOrigin = true }, Candidate(1)];
        SceneInspectionPixel[] pixels = [new(5, 1, .5f, .9f), new(1, 1, .1f, 0), new(3, 1, .3f, .8f)];

        var results = Resolve(provider, pose, candidates, pixels, useRasterDepth: true);

        Assert.Equal(ExternalOrder, results.Select(result => result.Target.OccurrenceIndex));
        AssertClose(2, results[2].Distance!.Value);
    }

    /// <summary>Exact tested-depth ties use the last actual draw before original distance; absent ordering retains distance.</summary>
    [Fact]
    public void ExactRasterTieUsesDrawOrderBeforeOriginalDistance()
    {
        var (pose, provider) = Fixture(RankedPriorities);
        SceneInspectionCandidate[] candidates = [Candidate(1), Candidate(0), Candidate(2)];
        SceneInspectionPixel[] pixels = [new(3, 1, .1f, .2f), new(2, 1, .2f, .2f), new(5, 1, .5f, .2f)];

        var results = Resolve(provider, pose, candidates, pixels, authoredDrawOrder: AcknowledgedOrder(pose),
            useRasterDepth: true);

        Assert.Equal(RankedOrder, results.Select(result => result.Target.OccurrenceIndex));
        AssertClose(6, results[0].Distance!.Value);
        Assert.Equal([1, 0, 2], Resolve(provider, pose, candidates, pixels, useRasterDepth: true)
            .Select(result => result.Target.OccurrenceIndex));
    }

    /// <summary>Adjacent tested-depth values remain distinct despite conflicting draw priority and original distance.</summary>
    [Fact]
    public void AdjacentRasterDepthsDoNotUseApproximateOrderingTies()
    {
        var (pose, provider) = Fixture(RankedPriorities);
        SceneInspectionCandidate[] candidates = [Candidate(2), Candidate(0)];
        SceneInspectionPixel[] pixels = [new(5, 1, .1f, MathF.BitIncrement(.3f)), new(2, 1, .5f, .3f)];

        var results = Resolve(provider, pose, candidates, pixels, authoredDrawOrder: AcknowledgedOrder(pose),
            useRasterDepth: true);

        Assert.Equal(SeparatedDepthOrder, results.Select(result => result.Target.OccurrenceIndex));
        AssertClose(6, results[0].Distance!.Value);
    }

    /// <summary>Invalid tested depth is rejected even when the caller requests ordinary distance ordering.</summary>
    /// <param name="rasterDepth">The malformed independent tested-depth value.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-.01f)]
    [InlineData(1.01f)]
    public void InvalidRasterDepthIsRejectedByBothOrderingModes(float rasterDepth)
    {
        var (pose, provider) = Fixture();
        foreach (var useRasterDepth in new[] { false, true })
        {
            Assert.Throws<InvalidDataException>(() => Resolve(provider, pose, [Candidate(0)],
                [new SceneInspectionPixel(1, 1, .3f, rasterDepth)], useRasterDepth: useRasterDepth));
        }
    }

    /// <summary>Exact coplanar hits use the sampled primitive's actual draw priority across original node identities.</summary>
    [Fact]
    public void AuthoredOrderingSelectsLastDrawnExactDepthHitFirst()
    {
        var (pose, provider) = Fixture(RankedPriorities);
        var order = AcknowledgedOrder(pose);
        SceneInspectionCandidate[] candidates = [Candidate(1), Candidate(0), Candidate(2)];
        SceneInspectionPixel[] pixels = [new(3, 1, 0.3f), new(2, 1, 0.3f), new(5, 1, 0.3f)];

        var results = Resolve(provider, pose, candidates, pixels, authoredDrawOrder: order);

        Assert.Equal(RankedOrder, results.Select(result => result.Target.OccurrenceIndex));
        Assert.Equal(1, results[2].PrimitiveIndex);
        Assert.Equal(3, results.Select(result => result.Target).Distinct().Count());
        Assert.All(results, result => Assert.Same(provider.Domain, result.Target.Domain));
        Assert.Equal(NearOrder, Resolve(provider, pose, candidates, pixels)
            .Select(result => result.Target.OccurrenceIndex));
    }

    /// <summary>Authoring priorities never replace external-hit preference or the actual nearest-depth ordering.</summary>
    [Fact]
    public void ExternalAndDistancePreferencesPrecedeAuthoredOrdering()
    {
        var (pose, provider) = Fixture(RankedPriorities);
        SceneInspectionCandidate[] candidates =
            [Candidate(2) with { EnclosesOrigin = true }, Candidate(1), Candidate(0)];
        SceneInspectionPixel[] pixels = [new(5, 1, 0.1f), new(3, 1, 0.5f), new(2, 1, 0.3f)];

        var results = Resolve(provider, pose, candidates, pixels, authoredDrawOrder: AcknowledgedOrder(pose));

        Assert.Equal(NearOrder, results.Select(result => result.Target.OccurrenceIndex));
        Assert.True(results[2].Distance < results[0].Distance);
    }

    /// <summary>Even adjacent representable depth samples do not qualify for an authored-order tie.</summary>
    [Fact]
    public void AdjacentDepthValuesDoNotUseAnApproximateTie()
    {
        var (pose, provider) = Fixture(RankedPriorities);
        SceneInspectionCandidate[] candidates = [Candidate(2), Candidate(0)];
        SceneInspectionPixel[] pixels = [new(5, 1, MathF.BitIncrement(0.3f)), new(2, 1, 0.3f)];

        var results = Resolve(provider, pose, candidates, pixels, authoredDrawOrder: AcknowledgedOrder(pose));

        Assert.Equal(SeparatedDepthOrder, results.Select(result => result.Target.OccurrenceIndex));
    }

    /// <summary>Opaque placements with identical labels remain distinct selectable targets behind the nearest hit.</summary>
    [Fact]
    public void DuplicateNamesAndOpaqueDepthsRetainAllOriginalTargetsInNearOrder()
    {
        var (pose, provider) = Fixture();
        SceneInspectionCandidate[] candidates = [Candidate(2), Candidate(0), Candidate(1)];
        SceneInspectionPixel[] pixels = [new(5, 1, 0.5f), new(2, 1, 0.1f), new(3, 2, 0.3f)];
        var results = Resolve(provider, pose, candidates, pixels);
        Assert.Equal(NearOrder, results.Select(result => result.Target.OccurrenceIndex));
        Assert.Equal(3, results.Select(result => result.Target).Distinct().Count());
        Assert.All(results, result =>
        {
            Assert.Same(provider.Domain, result.Target.Domain);
            Assert.Equal("same name", provider.Document.Nodes[provider.GetNodeIndex(result.Target)].Name);
            Assert.Equal(InspectionHitKind.RasterizedTriangle, result.Kind);
        });
        Assert.Equal(1, results[0].PrimitiveIndex);
        Assert.Equal(0, results[0].TriangleIndex);
        Assert.Equal(0, results[1].PrimitiveIndex);
        Assert.Equal(1, results[1].TriangleIndex);
        AssertClose(2, results[0].Distance!.Value);
        AssertClose(4, results[1].Distance!.Value);
        AssertClose(6, results[2].Distance!.Value);
        Assert.Equal(3, results.Count);
    }

    /// <summary>External targets precede enclosing geometry, with original occurrence order breaking equal-depth ties.</summary>
    [Fact]
    public void ExternalPreferencePrecedesDistanceAndOccurrenceBreaksTies()
    {
        var (pose, provider) = Fixture();
        SceneInspectionCandidate[] candidates =
            [Candidate(2), Candidate(0) with { EnclosesOrigin = true }, Candidate(1)];
        SceneInspectionPixel[] pixels = [new(5, 1, 0.3f), new(1, 1, 0.1f), new(3, 1, 0.3f)];
        var results = Resolve(provider, pose, candidates, pixels);
        Assert.Equal(ExternalOrder, results.Select(result => result.Target.OccurrenceIndex));
        Assert.True(results[2].Distance < results[0].Distance);
    }

    /// <summary>Depth evidence uses the sampled device-pixel center and the acknowledged translated projection.</summary>
    /// <param name="perspective">Whether the sampled depth uses perspective or orthographic projection.</param>
    /// <param name="biased">Whether raster testing uses a different depth while original projected evidence remains unchanged.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void PixelDepthRecoversWorldPositionAndRayDistance(bool perspective, bool biased)
    {
        var (pose, provider) = Fixture();
        var cameraPose = new CameraPose(new Vector3(3, -2, 5), -Vector3.UnitZ, Vector3.UnitY);
        var camera = new CameraFrame(cameraPose, perspective
            ? CameraLens.Perspective(MathF.PI / 2, 1, 11)
            : CameraLens.Orthographic(4, 1, 11), 2);
        var location = new SceneInspectionLocation(new Vector2(0.68f, 0.24f), 8, 4);
        Assert.Equal(new Vector2(0.6875f, 0.125f), location.Center);
        var expected = perspective ? new Vector3(6, 1, 1) : new Vector3(4.5f, -0.5f, 1);
        var clip = Vector4.Transform(new Vector4(expected, 1), camera.ViewProjection);
        var result = Assert.Single(SceneRasterInspectionResults.Resolve(provider, pose, [Candidate(0)],
            [new SceneInspectionPixel(1, 1, clip.Z / clip.W, biased ? 0 : clip.Z / clip.W)], camera, location, 1,
            biased, null,
            TestContext.Current.CancellationToken));
        var point = Assert.IsType<Vector3>(result.Position);
        AssertClose(expected.X, point.X);
        AssertClose(expected.Y, point.Y);
        AssertClose(expected.Z, point.Z);
        AssertClose(perspective ? Math.Sqrt(34) : 4, result.Distance!.Value);
    }

    /// <summary>Coherent clears create no evidence and are valid even when the permitted result count is zero.</summary>
    [Fact]
    public void ZeroPixelsAndEmptyCandidatesReturnNoHits()
    {
        var (pose, provider) = Fixture();
        Assert.Empty(Resolve(provider, pose, [Candidate(0), Candidate(2)], [default, default], 0));
        Assert.Empty(Resolve(provider, pose, [], [], 0));
    }

    /// <summary>Partial sentinels, nonfinite samples and source identities outside the exact draw are rejected.</summary>
    /// <param name="instance">Raw one-based instance identity.</param>
    /// <param name="triangle">Raw one-based triangle identity.</param>
    /// <param name="depth">Raw normalized depth.</param>
    [Theory]
    [InlineData(0u, 1u, 0f)]
    [InlineData(1u, 0u, 0f)]
    [InlineData(0u, 0u, 0.1f)]
    [InlineData(1u, 1u, float.NaN)]
    [InlineData(1u, 1u, float.PositiveInfinity)]
    [InlineData(1u, 1u, -0.01f)]
    [InlineData(1u, 1u, 1.01f)]
    [InlineData(3u, 1u, 0.5f)]
    [InlineData(uint.MaxValue, 1u, 0.5f)]
    [InlineData(1u, 3u, 0.5f)]
    [InlineData(2u, 2u, 0.5f)]
    [InlineData(1u, uint.MaxValue, 0.5f)]
    public void MalformedPixelEvidenceIsRejected(uint instance, uint triangle, float depth)
    {
        var (pose, provider) = Fixture();
        Assert.Throws<InvalidDataException>(() => Resolve(provider, pose, [Candidate(0)],
            [new SceneInspectionPixel(instance, triangle, depth)]));
    }

    /// <summary>Complete original node ranges are required even when the corresponding pixel missed.</summary>
    /// <param name="target">Candidate occurrence identity.</param>
    /// <param name="node">Declared original source node.</param>
    /// <param name="first">First original instance.</param>
    /// <param name="count">Declared contiguous instance count.</param>
    [Theory]
    [InlineData(-1, 0, 0, 2)]
    [InlineData(3, 0, 0, 2)]
    [InlineData(0, 1, 2, 2)]
    [InlineData(0, 0, -1, 2)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 0, int.MaxValue, 2)]
    [InlineData(0, 0, 0, int.MaxValue)]
    [InlineData(0, 0, 0, 1)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(0, 0, 0, 3)]
    [InlineData(0, 0, 2, 2)]
    public void ForeignOrPartialCandidateRangesAreRejected(int target, int node, int first, int count)
    {
        var (pose, provider) = Fixture();
        Assert.Throws<ArgumentException>(() => Resolve(provider, pose,
            [new SceneInspectionCandidate(target, node, first, count, false)], [default]));
    }

    /// <summary>The copied batch may neither repeat a placement nor pair a candidate with a different number of readbacks.</summary>
    [Fact]
    public void DuplicateTargetsAndCountMismatchAreRejected()
    {
        var (pose, provider) = Fixture();
        Assert.Throws<ArgumentException>(() =>
            Resolve(provider, pose, [Candidate(0), Candidate(0)], [default, default]));
        Assert.Throws<ArgumentException>(() => Resolve(provider, pose, [Candidate(0)], []));
    }

    /// <summary>Equal-looking documents and different selected scenes cannot consume another provider's readback.</summary>
    [Fact]
    public void ForeignDocumentSceneAndUnpublishedPoseAreRejected()
    {
        var (pose, provider) = Fixture();
        var (foreign, _) = Fixture();
        Assert.Throws<ArgumentException>(() => Resolve(provider, foreign, [Candidate(0)], [default]));
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(pose.Document, token);
        var otherScene = evaluator.CreateWorkspace(1, token);
        evaluator.EvaluateRest(otherScene, token);
        Assert.Throws<ArgumentException>(() => Resolve(provider, otherScene, [Candidate(0)], [default]));
        var unpublished = evaluator.CreateWorkspace(0, token);
        Assert.Throws<InvalidOperationException>(() => Resolve(provider, unpublished, [Candidate(0)], [default]));
    }

    /// <summary>Hit limits fail explicitly while extra miss-only candidates remain admissible.</summary>
    [Fact]
    public void ResultLimitRejectsExcessHitsWithoutTruncation()
    {
        var (pose, provider) = Fixture();
        SceneInspectionCandidate[] candidates = [Candidate(0), Candidate(1)];
        Assert.Throws<InvalidOperationException>(() => Resolve(provider, pose, candidates,
            [new SceneInspectionPixel(1, 1, 0.1f), new SceneInspectionPixel(3, 1, 0.3f)], 1));
        Assert.Throws<InvalidOperationException>(() => Resolve(provider, pose, [Candidate(0)],
            [new SceneInspectionPixel(1, 1, 0.1f)], 0));
        Assert.Single(Resolve(provider, pose, candidates, [new SceneInspectionPixel(1, 1, 0.1f), default], 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Resolve(provider, pose, [], [], -1));
    }

    /// <summary>Cancellation publishes no partial batch and returned evidence does not borrow the caller's arrays.</summary>
    [Fact]
    public void CancellationAndResultOwnershipRemainExplicit()
    {
        var (pose, provider) = Fixture();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var camera = Camera();
        var location = new SceneInspectionLocation(new Vector2(0.5f), 1, 1);
        Assert.Throws<OperationCanceledException>(() => SceneRasterInspectionResults.Resolve(provider, pose,
            [Candidate(0)], [new SceneInspectionPixel(1, 1, 0.1f)], camera, location, 1, canceled.Token));
        SceneInspectionCandidate[] candidates = [Candidate(0)];
        SceneInspectionPixel[] pixels = [new(2, 1, 0.1f)];
        var results = Resolve(provider, pose, candidates, pixels);
        candidates[0] = Candidate(2);
        pixels[0] = default;
        var retained = Assert.Single(results);
        Assert.Equal(0, retained.Target.OccurrenceIndex);
        Assert.Equal(1, retained.PrimitiveIndex);
        AssertClose(2, retained.Distance!.Value);
        Assert.Throws<NotSupportedException>(() => ((IList<InspectionResult>)results)[0] = retained);
    }

    /// <summary>Runs the pure resolver with a one-pixel orthographic viewport centered on the forward axis.</summary>
    /// <param name="provider">The prepared exact placement mapping.</param>
    /// <param name="pose">The borrowed complete source pose.</param>
    /// <param name="candidates">Copied original candidate ranges.</param>
    /// <param name="pixels">Copied paired raster records.</param>
    /// <param name="maximumResults">Nonnegative retained hit limit.</param>
    /// <param name="authoredDrawOrder">Optional current renderer ordering used only for exact depth ties.</param>
    /// <param name="useRasterDepth">Whether tested depth orders the results while original depth supplies their coordinates.</param>
    /// <returns>The owned resolved result collection.</returns>
    private static IReadOnlyList<InspectionResult> Resolve(SceneTriangleInspectionProvider provider,
        ScenePoseWorkspace pose,
        IReadOnlyList<SceneInspectionCandidate> candidates, IReadOnlyList<SceneInspectionPixel> pixels,
        int maximumResults = 3, IComparer<int>? authoredDrawOrder = null, bool useRasterDepth = false)
    {
        return SceneRasterInspectionResults.Resolve(provider, pose, candidates, pixels, Camera(),
            new SceneInspectionLocation(new Vector2(0.5f), 1, 1), maximumResults, useRasterDepth, authoredDrawOrder,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Updates the same production comparer used by native rendering for the fixture's acknowledged camera.</summary>
    /// <param name="pose">The complete source-retaining placement sample.</param>
    /// <returns>The existing renderer ordering algorithm with current depths and original instance identities.</returns>
    private static SceneDrawOrder AcknowledgedOrder(ScenePoseWorkspace pose)
    {
        var order = new SceneDrawOrder(pose);
        order.Update(new SceneRenderParameters(Camera(), Vector3.Zero, -Vector3.UnitZ, 1, Vector3.Zero),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(order.HasAuthoredOrdering);
        return order;
    }

    /// <summary>Creates the known near/far mapping where depth 0.1, 0.3 and 0.5 correspond to forward distances 2, 4 and 6.</summary>
    /// <returns>The finite acknowledged test camera.</returns>
    private static CameraFrame Camera()
    {
        return new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(4, 1, 11), 1);
    }

    /// <summary>Declares one node's complete two-primitive range in the fixture's immutable source order.</summary>
    /// <param name="target">Original node/occurrence index.</param>
    /// <returns>The copied range without origin enclosure.</returns>
    private static SceneInspectionCandidate Candidate(int target)
    {
        return new SceneInspectionCandidate(target, target, 2 * target, 2, false);
    }

    /// <summary>Prepares three same-name placements of a reused mesh with different original primitive triangle counts.</summary>
    /// <param name="priorities">
    ///     Optional per-instance authored priorities; each placement then keeps separately bound material
    ///     indices.
    /// </param>
    /// <returns>A complete rest pose and its exact bounded source provider.</returns>
    private static (ScenePoseWorkspace Pose, SceneTriangleInspectionProvider Provider) Fixture(int[]? priorities = null)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(1, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.One),
            new(new Vector3(-1, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var mesh = new SceneMesh("shared mesh", [
            new ScenePrimitive("quad", vertices, [0, 1, 2, 0, 2, 3]),
            new ScenePrimitive("triangle", vertices, [0, 1, 2])
        ]);
        var meshes = priorities is null
            ? [mesh]
            : Enumerable.Range(0, 3)
                .Select(index => new SceneMesh($"ranked mesh {index}", [
                    new ScenePrimitive("quad", vertices, [0, 1, 2, 0, 2, 3], 2 * index),
                    new ScenePrimitive("triangle", vertices, [0, 1, 2], 2 * index + 1)
                ])).ToArray();
        var materials = priorities?.Select(priority => new SceneMaterial("ranked", Vector4.One)
        {
            RenderState = new SceneRenderState(drawOrder: new Core.Models.SceneDrawOrder(priority))
        }).ToArray();
        var nodes = Enumerable.Range(0, 3).Select(index => new SceneNode("same name",
            Matrix4x4.CreateTranslation(0, 0, priorities is null ? -2 - 2 * index : -4),
            meshIndex: priorities is null ? 0 : index));
        var document = new ModelDocument("fixture", "raster mapping",
            [new SceneDefinition("all", [0, 1, 2]), new SceneDefinition("last", [2])], nodes, meshes, materials);
        var token = TestContext.Current.CancellationToken;
        var evaluator = priorities is null
            ? new ScenePoseEvaluator(document, token)
            : ScenePoseEvaluator.CreateRetainingSourceMaterials(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var provider = new SceneTriangleInspectionProvider(new object(), 7, pose,
            new SceneTriangleInspectionLimits(3, 6, 9, 3), token);
        return (pose, provider);
    }

    /// <summary>Checks independently known depth-derived evidence within finite Float32 projection error.</summary>
    /// <param name="expected">Known world coordinate or distance.</param>
    /// <param name="actual">Recovered raster evidence.</param>
    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(Math.Abs(expected - actual), 0, 0.00003);
    }
}
