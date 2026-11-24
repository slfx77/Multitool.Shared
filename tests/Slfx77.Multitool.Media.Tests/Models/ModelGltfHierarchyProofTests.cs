// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks published rigid GLB hierarchy bounds against the native source and pinned reader arithmetic.</summary>
public sealed class ModelGltfHierarchyProofTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-hierarchy-").FullName;

    /// <summary>Deletes only the unique directory owned by this test instance.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive cleanup must refuse an invalid ownership boundary before touching the filesystem.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var temporaryRoot = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-glb-hierarchy-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The hierarchy test does not own this directory.");
        }

        Directory.Delete(path, true);
    }

    /// <summary>
    ///     Actual serialized animation, rest, helper ancestry and coordinate conversion satisfy their complete point
    ///     bounds.
    /// </summary>
    /// <param name="declared">Whether the child also declares native composition while no typed track is active.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EncodedHierarchyCoversRestEveryClipAndExactSelectedSourceIdentity(bool declared)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(token, declared);
        var originalNodes = source.Nodes.ToArray();
        var originalClips = source.Animations.ToArray();
        var originalControls = source.Animations[0].MatrixTracks[0].GrannySrt!.Translation!.ControlPoints.ToArray();
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var options = new ModelConvertOptions(scale: 1.5);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        Assert.Equal(4, Assert.IsType<ModelGltfHierarchyProof>(plan.HierarchyProof).PhaseCount);
        var output = Path.Combine(_directory, "hierarchy.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(output);
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.All(graph.LogicalAnimations, static clip => Assert.Equal("duplicate", clip.Name));
        Assert.Single(graph.LogicalMeshes);

        var helper = plan.GrannySrt.Recipes[0].HelperNodeIndex;
        Assert.Equal(helper, graph.LogicalNodes[0].VisualParent.LogicalIndex);
        Assert.Equal(1, graph.LogicalNodes[helper].VisualParent.LogicalIndex);
        var coordinateRoot = Assert.Single(Assert.Single(graph.LogicalScenes).VisualChildren);
        Assert.Equal(coordinateRoot, graph.LogicalNodes[1].VisualParent);
        Assert.Null(graph.LogicalNodes[2].VisualParent);
        Assert.DoesNotContain(result.Fidelity.Rows,
            static row => row.ReasonCode == "node.rigid-world-positions-bounded" && row.Target.Index == 2);
        Assert.Equal([0, 1], result.Fidelity.Rows
            .Where(static row => row.ReasonCode == "node.rigid-world-positions-bounded")
            .Select(static row => row.Target.Index!.Value));
        Assert.Equal(new Vector3(.75f, 0, 0), Vector3.TransformNormal(Vector3.UnitX, coordinateRoot.LocalMatrix));
        Assert.Equal(new Vector3(0, 0, -.75f), Vector3.TransformNormal(Vector3.UnitY, coordinateRoot.LocalMatrix));
        Assert.Equal(new Vector3(0, .75f, 0), Vector3.TransformNormal(Vector3.UnitZ, coordinateRoot.LocalMatrix));

        // The source evaluator operates in document space; output conversion is applied independently in
        // CheckPoints. Keep every original node, mesh, skin and clip, while omitting only interpretation metadata
        // from this evaluator projection. Layer visibility is also writer-owned and does not change source pose.
        // The writer above still receives all original unit, Z-up basis and layer declarations.
        var poseDocument = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            source.Meshes, source.Materials, animations: source.Animations, skins: source.Skins);
        var evaluator = new ScenePoseEvaluator(poseDocument, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(workspace, token);
        CheckPoints(source, workspace, graph, null, 0, result.Fidelity);
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            foreach (var time in new[] { 0, .125f, .333f, .5f, .875f, 1 })
            {
                evaluator.EvaluateClip(workspace, clip, time, token);
                if (clip < 2)
                {
                    var local = source.Animations[clip].MatrixTracks[0].GrannySrt!.Sample(time, token);
                    Assert.Equal(SceneGrannySrtMath.ComposeWorld(local, source.Nodes[1].LocalTransform),
                        workspace.WorldMatrices.Span[0]);
                }

                CheckPoints(source, workspace, graph, clip < 2 ? graph.LogicalAnimations[clip] : null,
                    time, result.Fidelity);
            }
        }

        Assert.NotEqual(graph.LogicalNodes[0].GetWorldMatrix(graph.LogicalAnimations[0], 0),
            graph.LogicalNodes[0].GetWorldMatrix(graph.LogicalAnimations[0], 1));
        Assert.NotEqual(graph.LogicalNodes[0].GetWorldMatrix(graph.LogicalAnimations[0], .5f),
            graph.LogicalNodes[0].GetWorldMatrix(graph.LogicalAnimations[1], .5f));

        CheckMetadata(source, graph, declared);
        var imported = SceneGlbImporter.Read(await File.ReadAllBytesAsync(output, token), "readback",
            cancellationToken: token);
        Assert.All(imported.Nodes, static node => Assert.Equal(SceneWorldComposition.Standard, node.WorldComposition));
        Assert.All(imported.Animations, static clip => Assert.Empty(clip.MatrixTracks));
        for (var index = 0; index < originalNodes.Length; index++)
        {
            Assert.Same(originalNodes[index], source.Nodes[index]);
        }

        for (var index = 0; index < originalClips.Length; index++)
        {
            Assert.Same(originalClips[index], source.Animations[index]);
        }

        Assert.Equal(originalControls, source.Animations[0].MatrixTracks[0].GrannySrt!.Translation!.ControlPoints);
        Assert.Equal([0, 2], source.Nodes[1].Children);
        Assert.Equal(SceneWorldComposition.Granny1Pc53, source.Nodes[2].WorldComposition);
    }

    /// <summary>Independent unsupported deformation, direction and component scopes never publish a GLB.</summary>
    /// <param name="unsupported">The one deliberately unsupported selected source feature.</param>
    [Theory]
    [InlineData("morph")]
    [InlineData("component")]
    [InlineData("flat")]
    public async Task UnsupportedSelectedWorkCannotBorrowTheRigidCertificate(string unsupported)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(token, unsupported: unsupported);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(scale: 1.5),
            token));
        Assert.False(plan.IsSupported);
        Assert.Null(plan.HierarchyProof);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.ReasonCode == "node.rigid-world-positions-bounded");
        var limitation = unsupported switch
        {
            "morph" => "deformation",
            "component" => "component",
            _ => "surface-derived"
        };
        Assert.Contains(plan.Limitations, reason => reason.Contains(limitation, StringComparison.Ordinal));
        var output = Path.Combine(_directory, unsupported + ".glb");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output), token));
        Assert.False(File.Exists(output));
        Assert.Empty(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
        Assert.Equal(-2f, source.Animations[0].MatrixTracks[0].GrannySrt!.Rotation!.ControlPoints[3]);
    }

    /// <summary>
    ///     A rest bound beyond the 0.5 mm allowance (a parent one million units from the origin) refuses nothing: the
    ///     nodes' position rows state the bound as Metadata without bounds, the file is written, and the saved rest pose
    ///     is measured in its own rows, Approximated or Degraded by the measured distance.
    /// </summary>
    [Fact]
    public async Task RestBoundBeyondItsAllowanceIsStatedAndTheSavedRestPoseIsMeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(token, unsupported: "large-position");
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var options = new ModelConvertOptions(scale: 1.5);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        var proof = Assert.IsType<ModelGltfHierarchyProof>(plan.HierarchyProof);
        Assert.False(proof.IsRestProved);
        // Each node's row is decided by its own bound: a node whose rigid bound exceeds the allowance is a statement, a
        // node within it keeps its Approximated row. The far node must be among the statements.
        var statements = 0;
        foreach (var node in new[] { 0, 1 })
        {
            var target = new SceneElementRef(SceneElementKind.Node, node);
            var row = Assert.Single(plan.Fidelity.Rows,
                row => row.FeatureId == "transform/rigid-world-positions" && row.Target == target);
            if (row.Outcome == ModelFidelityOutcome.Metadata)
            {
                statements++;
                Assert.Equal("node.rigid-world-positions-unproved", row.ReasonCode);
                Assert.Null(row.Bounds);
                Assert.Contains(ModelGlbSavedRestFidelity.PositionFeatureId, row.Description, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
                var rowBounds = Assert.IsType<ModelFidelityBounds>(row.Bounds);
                Assert.True(rowBounds.IsWithinLimit);
            }
        }

        Assert.True(statements > 0, "The node one million units from the origin must exceed its rigid allowance.");

        Assert.Equal(ModelGlbSavedRestFidelity.PlannedReason, Assert.Single(plan.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedRestFidelity.PositionFeatureId).ReasonCode);
        Assert.Equal(ModelGlbSavedRestFidelity.NormalPlannedReason, Assert.Single(plan.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedRestFidelity.NormalFeatureId).ReasonCode);
        var output = Path.Combine(_directory, "large-position.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.True(File.Exists(output));
        var rest = Assert.Single(result.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedRestFidelity.PositionFeatureId);
        Assert.Equal(new SceneElementRef(SceneElementKind.Document), rest.Target);
        var bounds = Assert.IsType<ModelFidelityBounds>(rest.Bounds);
        Assert.Equal(.0005 * options.Scale, bounds.MaximumError);
        var exceeded = Assert.IsType<double>(bounds.ObservedError) > bounds.MaximumError;
        Assert.Equal(exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated, rest.Outcome);
        Assert.Equal(exceeded ? ModelGlbSavedRestFidelity.ExceededReason : ModelGlbSavedRestFidelity.MeasuredReason,
            rest.ReasonCode);
        var normal = Assert.Single(result.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedRestFidelity.NormalFeatureId);
        Assert.NotEqual(ModelGlbSavedRestFidelity.NormalPlannedReason, normal.ReasonCode);
        Assert.DoesNotContain(result.Fidelity.Rows,
            static row => row.ReasonCode == "node.world-composition-unsupported");
    }

    /// <summary>Canceled proof and late canceled publication do not expose a partial result or mutate retained controls.</summary>
    [Fact]
    public async Task CancellationLeavesSourceAndDestinationUnpublished()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(token);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var options = new ModelConvertOptions(scale: 1.5);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => ModelGltfHierarchyProof.Analyze(source, plan.Coordinates,
            plan.Layers, plan.Draw, plan.GrannySrt, options, canceled.Token));
        using var atStage = CancellationTokenSource.CreateLinkedTokenSource(token);
        var output = Path.Combine(_directory, "canceled.glb");
        var progress = new CancelAtStage(atStage);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output, progress), atStage.Token));
        Assert.True(progress.ReachedStage);
        Assert.Empty(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
        Assert.Equal(-2f, source.Animations[0].MatrixTracks[0].GrannySrt!.Rotation!.ControlPoints[3]);
        Assert.Equal([0, 2], source.Nodes[1].Children);
    }

    /// <summary>Checks every selected origin and mesh vertex against its own reported output displacement bound.</summary>
    private static void CheckPoints(ModelDocument source, ScenePoseWorkspace workspace, ModelRoot graph,
        Animation? animation, float time, ModelFidelityReport fidelity)
    {
        for (var node = 0; node < 2; node++)
        {
            var row = Assert.Single(fidelity.Rows,
                row => row.ReasonCode == "node.rigid-world-positions-bounded" && row.Target.Index == node);
            var bounds = Assert.IsType<ModelFidelityBounds>(row.Bounds);
            Assert.True(bounds.IsWithinLimit);
            var limit = Assert.IsType<double>(bounds.ObservedError);
            var destination = animation is null
                ? graph.LogicalNodes[node].WorldMatrix
                : graph.LogicalNodes[node].GetWorldMatrix(animation, time);
            var points = node == 0
                ? source.Meshes[0].Primitives[0].Vertices.Select(static vertex => vertex.Position).Append(Vector3.Zero)
                : [Vector3.Zero];
            foreach (var point in points)
            {
                var original = Vector3.Transform(point, workspace.WorldMatrices.Span[node]);
                var actual = Vector3.Transform(point, destination);
                // The fixture's exact cardinal conversion is (x, y, z) -> .75 * (x, z, -y).
                var dx = actual.X - .75 * original.X;
                var dy = actual.Y - .75 * original.Z;
                var dz = actual.Z + .75 * original.Y;
                var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                Assert.True(distance <= limit,
                    string.Create(CultureInfo.InvariantCulture,
                        $"Node {node}, time {time:R}: displacement {distance:R} exceeds {limit:R}."));
            }
        }
    }

    /// <summary>Checks source-only execution, exact clip indices, raw signed controls and declared versus implicit policies.</summary>
    private static void CheckMetadata(ModelDocument source, ModelRoot graph, bool declared)
    {
        var extras = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!;
        Assert.Null(extras["multitoolNodeMatrices"]);
        Assert.Null(extras["multitoolMatrixAnimations"]);
        var hierarchy = extras["multitoolHierarchySources"]!;
        Assert.Equal("sourceMetadataOnly", hierarchy["execution"]!.GetValue<string>());
        var nodes = hierarchy["nodes"]!.AsArray();
        var child = Assert.Single(nodes, static node => node!["sourceNode"]!.GetValue<int>() == 0)!;
        Assert.True(child["implicitGrannyWhenTracked"]!.GetValue<bool>());
        Assert.Equal((declared ? SceneWorldComposition.Granny1Pc53 : SceneWorldComposition.Standard).ToString(),
            child["worldComposition"]!.GetValue<string>());
        var excluded = Assert.Single(nodes, static node => node!["sourceNode"]!.GetValue<int>() == 2)!;
        Assert.Equal(SceneWorldComposition.Granny1Pc53.ToString(), excluded["worldComposition"]!.GetValue<string>());
        Assert.False(excluded["implicitGrannyWhenTracked"]!.GetValue<bool>());
        var granny = extras[ModelGltfGrannySrtMetadata.ExtrasName]!;
        Assert.Equal("sourceMetadataOnly", granny["execution"]!.GetValue<string>());
        var clips = granny["clips"]!.AsArray();
        Assert.Equal(3, clips.Count);
        for (var clip = 0; clip < 2; clip++)
        {
            Assert.Equal(clip, clips[clip]!["sourceAnimation"]!.GetValue<int>());
            Assert.Equal(clip, clips[clip]!["outputAnimation"]!.GetValue<int>());
            var raw = clips[clip]!["tracks"]![0]!["source"]!;
            var original = source.Animations[clip].MatrixTracks[0].GrannySrt!;
            Assert.Equal(original.Translation!.Times,
                graph.LogicalAccessors[raw["translation"]!["input"]!.GetValue<int>()].AsScalarArray());
            Assert.Equal(original.Translation.ControlPoints,
                graph.LogicalAccessors[raw["translation"]!["output"]!.GetValue<int>()].AsScalarArray());
            Assert.Equal(original.Rotation!.ControlPoints,
                graph.LogicalAccessors[raw["rotation"]!["output"]!.GetValue<int>()].AsScalarArray());
        }

        Assert.Equal(2, clips[2]!["sourceAnimation"]!.GetValue<int>());
        Assert.Null(clips[2]!["outputAnimation"]);
        Assert.Equal(1f, clips[2]!["durationSeconds"]!.GetValue<float>());
    }

    /// <summary>Builds a selected rigid child under a matrix parent and a deliberately excluded, distant lit sibling.</summary>
    private static ModelDocument Fixture(CancellationToken token, bool declared = false, string? unsupported = null)
    {
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(new Vector3(.125f, .25f, -.125f), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(.375f, .25f, -.125f), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(new Vector3(.125f, .5f, -.125f), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ],
            [0, 1, 2], 0,
            morphTargets: unsupported == "morph"
                ? [new SceneMorphTarget("morph", [Vector3.Zero, Vector3.UnitX, Vector3.Zero])]
                : null,
            normalMode: unsupported == "flat" ? SceneNormalMode.Flat : SceneNormalMode.Vertex);
        var excluded = new ScenePrimitive("excluded lit triangle", primitive.Vertices, primitive.Indices, 1);
        var parent = Matrix4x4.CreateScale(.75f, 1, 1.25f) * Matrix4x4.CreateRotationZ(.125f) *
                     Matrix4x4.CreateTranslation(unsupported == "large-position" ? 1_000_000 : .5f, -.25f, .125f);
        var clips = new List<SceneAnimation>();
        for (var clip = 0; clip < 2; clip++)
        {
            var curve = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
                new SceneGrannyCurve(1, 3, [0, 1], [.125f, .25f, -.125f, .25f + clip * .125f, .375f, -.0625f]),
                new SceneGrannyCurve(0, 4, [0], [0, 0, 0, -2]), cancellationToken: token);
            clips.Add(new SceneAnimation("duplicate", [], matrixTracks: [new SceneMatrixTrack(0, curve)],
                durationSeconds: 1));
        }

        clips.Add(unsupported == "component"
            ? new SceneAnimation("held", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, .25f, 0, 0])],
                durationSeconds: 1)
            : new SceneAnimation("held", [], durationSeconds: 1,
                clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp)));
        return new ModelDocument("fixture", "hierarchy", [new SceneDefinition("selected", [1])],
            [
                new SceneNode("child", new SceneTrs(new Vector3(.125f, .25f, -.125f), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
                {
                    WorldComposition = declared ? SceneWorldComposition.Granny1Pc53 : SceneWorldComposition.Standard
                },
                new SceneNode("matrix parent", parent, [0, 2]) { WorldComposition = SceneWorldComposition.Granny1Pc53 },
                new SceneNode("excluded", Matrix4x4.CreateTranslation(1_000_000, 0, 0), meshIndex: 1)
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 }
            ],
            [new SceneMesh("selected", [primitive]), new SceneMesh("excluded", [excluded])],
            [
                new SceneMaterial("surface", Vector4.One, unlit: unsupported != "flat"),
                new SceneMaterial("excluded lit", Vector4.One, unlit: false)
            ],
            animations: clips,
            units: new SceneUnits(.5, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored, right: Vector3.UnitX),
            layerSets: [new SceneLayerSet("hidden", "hidden", [2], false, "fixture", cancellationToken: token)]);
    }

    /// <summary>Requests caller cancellation at the real writer boundary immediately before file staging.</summary>
    private sealed class CancelAtStage(CancellationTokenSource cancellation) : IProgress<ModelWriteProgress>
    {
        /// <summary>Whether the writer finished preparation and reached its publication boundary.</summary>
        internal bool ReachedStage { get; private set; }

        /// <summary>Leaves preparation alone and cancels when publication is about to begin.</summary>
        public void Report(ModelWriteProgress value)
        {
            if (value.Phase != "stage")
            {
                return;
            }

            ReachedStage = true;
            cancellation.Cancel();
        }
    }
}
