// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks complete published skin slots and hierarchy arithmetic against the unchanged native source pose.</summary>
public sealed class ModelGltfSkinnedHierarchyTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-skin-hierarchy-").FullName;

    /// <summary>Deletes only this test's unique temporary directory after checking its ownership boundary.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive cleanup must reject an invalid ownership boundary before changing files.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var temporaryRoot = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-glb-skin-hierarchy-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The skin hierarchy test does not own this directory.");
        }

        Directory.Delete(path, true);
    }

    /// <summary>Six retained influences, their inverse binds and native animated parents meet the complete output bound.</summary>
    /// <param name="normalize">Whether the source has a small authored nonunit sum that the writer must lower explicitly.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EncodedAllSlotSkinMatchesNativePoseWithoutApplyingMeshPlacementAgain(bool normalize)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(token, normalize);
        var sourceNodes = source.Nodes.ToArray();
        var sourceSkin = source.Skins[0];
        var sourceInfluences = source.Meshes[0].Primitives[0].SkinInfluences!;
        var sourceWeights = sourceInfluences.Weights.ToArray();
        var sourceBinds = sourceSkin.InverseBindMatrices.ToArray();
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(scale: 1.5),
            token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        Assert.Equal(4, Assert.IsType<ModelGltfHierarchyProof>(plan.HierarchyProof).PhaseCount);
        var output = Path.Combine(_directory, "skin.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(output);
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.All(graph.LogicalAnimations, static animation => Assert.Equal("same clip", animation.Name));
        Assert.Single(graph.LogicalSkins);
        Assert.Single(graph.LogicalMeshes);
        Assert.Same(graph.LogicalNodes[0].Mesh, graph.LogicalNodes[3].Mesh);
        Assert.Same(graph.LogicalNodes[0].Skin, graph.LogicalNodes[3].Skin);
        Assert.NotEqual(graph.LogicalNodes[0].WorldMatrix, graph.LogicalNodes[3].WorldMatrix);
        Assert.Equal("same placement", graph.LogicalNodes[0].Name);
        Assert.Equal("same placement", graph.LogicalNodes[3].Name);
        CheckSlotsAndBinds(source, graph, normalize);
        Assert.Equal([0, 3], result.Fidelity.Rows
            .Where(static row => row.ReasonCode == "node.skinned-world-positions-bounded")
            .Select(static row => row.Target.Index!.Value));

        // Pose evaluation is deliberately in original document space. The writer still receives the complete
        // authored units, Z-up basis and layer declarations; the independent comparison applies their output map.
        var poseDocument = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            source.Meshes, source.Materials, animations: source.Animations, skins: source.Skins);
        var evaluator = new ScenePoseEvaluator(poseDocument, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        Assert.Equal([0, 3], workspace.Instances.Select(static instance => instance.NodeIndex));
        evaluator.EvaluateRest(workspace, token);
        CheckPositions(workspace, graph, null, 0, result.Fidelity);
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            foreach (var seconds in new[] { 0, .125f, .375f, .625f, 1 })
            {
                evaluator.EvaluateClip(workspace, clip, seconds, token);
                CheckPositions(workspace, graph, clip < 2 ? graph.LogicalAnimations[clip] : null,
                    seconds, result.Fidelity);
            }
        }

        Assert.NotEqual(DecodedPosition(graph.LogicalNodes[0], 0, graph.LogicalAnimations[0], 0),
            DecodedPosition(graph.LogicalNodes[0], 0, graph.LogicalAnimations[0], 1));
        Assert.NotEqual(DecodedPosition(graph.LogicalNodes[0], 0, graph.LogicalAnimations[0], .5f),
            DecodedPosition(graph.LogicalNodes[0], 0, graph.LogicalAnimations[1], .5f));
        var posed = DecodedPosition(graph.LogicalNodes[0], 0, graph.LogicalAnimations[0], .5f);
        var doubleApplied =
            Vector3.Transform(posed, graph.LogicalNodes[0].GetWorldMatrix(graph.LogicalAnimations[0], .5f));
        Assert.True(Vector3.Distance(posed, doubleApplied) > .0005 * plan.Options.Scale);
        var truncated = DecodedPosition(graph.LogicalNodes[0], 0, graph.LogicalAnimations[0], .5f, 1);
        Assert.True(Vector3.Distance(posed, truncated) > .0005 * plan.Options.Scale);

        CheckRawMetadata(source, graph);
        Assert.Same(sourceSkin, source.Skins[0]);
        Assert.Same(sourceInfluences, source.Meshes[0].Primitives[0].SkinInfluences);
        Assert.Equal(sourceWeights, sourceInfluences.Weights);
        Assert.Equal(sourceBinds, sourceSkin.InverseBindMatrices);
        for (var node = 0; node < sourceNodes.Length; node++)
        {
            Assert.Same(sourceNodes[node], source.Nodes[node]);
        }
    }

    /// <summary>Uncertified morph deformation cannot use a successful skin-only proof to publish partial fidelity.</summary>
    [Fact]
    public async Task MorphOnSelectedSkinRemainsAnExplicitRefusal()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(token, morph: true);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(scale: 1.5),
            token));
        Assert.False(plan.IsSupported);
        Assert.Null(plan.HierarchyProof);
        Assert.Contains(plan.Limitations,
            static reason => reason.Contains("morph", StringComparison.OrdinalIgnoreCase));
        var output = Path.Combine(_directory, "morph.glb");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output), token));
        Assert.False(File.Exists(output));
        Assert.Single(source.Meshes[0].Primitives[0].MorphTargets);
        Assert.Equal(6, source.Meshes[0].Primitives[0].SkinInfluences!.InfluencesPerVertex);
    }

    /// <summary>A missing palette node fails structural admission rather than being replaced or silently discarded.</summary>
    [Fact]
    public async Task MissingPaletteJointNeverReachesPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(token, missingJoint: true);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        Assert.Throws<InvalidDataException>(() =>
            writer.Plan(source, environment, new ModelConvertOptions(scale: 1.5), token));
        Assert.Equal(99, source.Skins[0].JointNodeIndices[^1]);
        Assert.Empty(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
    }

    /// <summary>A superseded source cannot publish after cancellation; the next plan uses its own complete skin snapshot.</summary>
    [Fact]
    public async Task CanceledSupersededSourceLeavesNextSkinPlanIndependent()
    {
        var token = TestContext.Current.CancellationToken;
        var original = Fixture(token);
        var replacement = Fixture(token, true);
        var current = original;
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var options = new ModelConvertOptions(scale: 1.5);
        var oldPlan = Assert.IsType<ModelGlbPlan>(writer.Plan(current, environment, options, token));
        Assert.True(oldPlan.IsSupported, string.Join("\n", oldPlan.Limitations));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var progress = new ReplaceAtStage(() =>
        {
            current = replacement;
            canceled.Cancel();
        });
        var path = Path.Combine(_directory, "current.glb");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            writer.WriteAsync(new ModelWriteRequest(oldPlan, path, progress), canceled.Token));
        Assert.True(progress.ReachedStage);
        Assert.Same(original, oldPlan.Document);
        Assert.Same(replacement, current);
        Assert.Empty(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
        var newPlan = Assert.IsType<ModelGlbPlan>(writer.Plan(current, environment, options, token));
        Assert.Same(replacement, newPlan.Document);
        Assert.True(newPlan.IsSupported, string.Join("\n", newPlan.Limitations));
        var completed = await writer.WriteAsync(new ModelWriteRequest(newPlan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, completed.Outcome);
        CheckSlotsAndBinds(replacement, ModelRoot.Load(path), true);
        Assert.Equal(.25f, original.Meshes[0].Primitives[0].SkinInfluences!.Weights[0]);
        Assert.Equal(.25f + 1f / 1_048_576, replacement.Meshes[0].Primitives[0].SkinInfluences!.Weights[0]);
    }

    /// <summary>Reads both attribute sets, including padding, and checks every original palette and inverse-bind identity.</summary>
    private static void CheckSlotsAndBinds(ModelDocument source, ModelRoot graph, bool normalize)
    {
        var skin = Assert.Single(graph.LogicalSkins);
        var originalSkin = source.Skins[0];
        Assert.Equal(originalSkin.JointNodeIndices.Count, skin.JointsCount);
        for (var joint = 0; joint < skin.JointsCount; joint++)
        {
            var pair = skin.GetJoint(joint);
            Assert.Equal(originalSkin.JointNodeIndices[joint], pair.Joint.LogicalIndex);
            Assert.Equal(originalSkin.InverseBindMatrices[joint], pair.InverseBindMatrix);
        }

        var primitive = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        var influences = source.Meshes[0].Primitives[0].SkinInfluences!;
        var joints = new[]
        {
            primitive.GetVertexAccessor("JOINTS_0").AsVector4Array(),
            primitive.GetVertexAccessor("JOINTS_1").AsVector4Array()
        };
        var weights = new[]
        {
            primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array(),
            primitive.GetVertexAccessor("WEIGHTS_1").AsVector4Array()
        };
        Assert.False(primitive.VertexAccessors.ContainsKey("JOINTS_2"));
        for (var vertex = 0; vertex < 3; vertex++)
        {
            var offset = vertex * influences.InfluencesPerVertex;
            double sum = 0;
            for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
            {
                sum += influences.Weights[offset + slot];
            }

            for (var slot = 0; slot < 8; slot++)
            {
                var present = slot < influences.InfluencesPerVertex;
                Assert.Equal(present ? influences.JointIndices[offset + slot] : 0,
                    (int)joints[slot / 4][vertex][slot % 4]);
                var expected = present ? (float)(influences.Weights[offset + slot] / sum) : 0f;
                Assert.Equal(expected, weights[slot / 4][vertex][slot % 4]);
            }
        }

        if (normalize)
        {
            Assert.NotEqual(influences.Weights[0], weights[0][0].X);
        }
        else
        {
            Assert.Equal(influences.Weights[0], weights[0][0].X);
        }
    }

    /// <summary>Compares every decoded weighted point for both placements against independently sampled source positions.</summary>
    private static void CheckPositions(ScenePoseWorkspace workspace, ModelRoot graph, Animation? animation,
        float seconds, ModelFidelityReport fidelity)
    {
        for (var instance = 0; instance < workspace.Instances.Count; instance++)
        {
            var node = workspace.Instances[instance].NodeIndex;
            var row = Assert.Single(fidelity.Rows,
                row => row.ReasonCode == "node.skinned-world-positions-bounded" && row.Target.Index == node);
            var bounds = Assert.IsType<ModelFidelityBounds>(row.Bounds);
            Assert.True(bounds.IsWithinLimit);
            Assert.Equal(.00075, bounds.MaximumError, 12);
            var limit = Assert.IsType<double>(bounds.ObservedError);
            var sourcePositions = workspace.GetWorldPositions(instance).Span;
            for (var vertex = 0; vertex < sourcePositions.Length; vertex++)
            {
                var source = sourcePositions[vertex];
                var actual = DecodedPosition(graph.LogicalNodes[node], vertex, animation, seconds);
                var dx = actual.X - .75 * source.X;
                var dy = actual.Y - .75 * source.Z;
                var dz = actual.Z + .75 * source.Y;
                var error = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                Assert.True(error <= limit, string.Create(CultureInfo.InvariantCulture,
                    $"Skin node {node}, vertex {vertex}, time {seconds:R}: displacement {error:R} exceeds {limit:R}."));
                Assert.Equal(actual,
                    DecodedPosition(graph.LogicalNodes[node == 0 ? 3 : 0], vertex, animation, seconds));
            }
        }
    }

    /// <summary>Executes both decoded slot sets; the optional single-set counterexample proves truncation exceeds the bound.</summary>
    private static Vector3 DecodedPosition(Node node, int vertex, Animation? animation, float seconds, int setCount = 2)
    {
        var primitive = Assert.Single(node.Mesh.Primitives);
        var position = primitive.GetVertexAccessor("POSITION").AsVector3Array()[vertex];
        var result = Vector3.Zero;
        for (var set = 0; set < setCount; set++)
        {
            var suffix = set.ToString(CultureInfo.InvariantCulture);
            var indices = primitive.GetVertexAccessor("JOINTS_" + suffix).AsVector4Array()[vertex];
            var weights = primitive.GetVertexAccessor("WEIGHTS_" + suffix).AsVector4Array()[vertex];
            for (var slot = 0; slot < 4; slot++)
            {
                var (joint, inverseBind) = node.Skin.GetJoint((int)indices[slot]);
                var world = animation is null ? joint.WorldMatrix : joint.GetWorldMatrix(animation, seconds);
                result += Vector3.Transform(position, inverseBind * world) * weights[slot];
            }
        }

        return result;
    }

    /// <summary>Checks source clip identities and unchanged signed quaternion and translation controls in binary accessors.</summary>
    private static void CheckRawMetadata(ModelDocument source, ModelRoot graph)
    {
        var extras = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!;
        Assert.Null(extras["multitoolMatrixAnimations"]);
        Assert.Null(extras["multitoolNodeMatrices"]);
        var hierarchy = extras["multitoolHierarchySources"]!;
        Assert.Equal("sourceMetadataOnly", hierarchy["execution"]!.GetValue<string>());
        foreach (var index in new[] { 2, 5, 6 })
        {
            var node = Assert.Single(hierarchy["nodes"]!.AsArray(),
                item => item!["sourceNode"]!.GetValue<int>() == index)!;
            Assert.Equal(source.Nodes[index].WorldComposition.ToString(), node["worldComposition"]!.GetValue<string>());
            Assert.Equal(index != 6, node["implicitGrannyWhenTracked"]!.GetValue<bool>());
        }

        var carrier = extras["multitoolGrannySrtSources"]!;
        Assert.Equal("sourceMetadataOnly", carrier["execution"]!.GetValue<string>());
        var clips = carrier["clips"]!.AsArray();
        Assert.Equal(3, clips.Count);
        for (var clip = 0; clip < 2; clip++)
        {
            Assert.Equal(clip, clips[clip]!["sourceAnimation"]!.GetValue<int>());
            Assert.Equal(clip, clips[clip]!["outputAnimation"]!.GetValue<int>());
            for (var track = 0; track < source.Animations[clip].MatrixTracks.Count; track++)
            {
                var original = source.Animations[clip].MatrixTracks[track];
                var encoded = clips[clip]!["tracks"]![track]!;
                Assert.Equal(original.NodeIndex, encoded["node"]!.GetValue<int>());
                var raw = encoded["source"]!;
                Assert.Equal(original.GrannySrt!.Translation!.ControlPoints,
                    graph.LogicalAccessors[raw["translation"]!["output"]!.GetValue<int>()].AsScalarArray());
                Assert.Equal(original.GrannySrt.Rotation!.ControlPoints,
                    graph.LogicalAccessors[raw["rotation"]!["output"]!.GetValue<int>()].AsScalarArray());
            }
        }

        Assert.Equal(2, clips[2]!["sourceAnimation"]!.GetValue<int>());
        Assert.Null(clips[2]!["outputAnimation"]);
        Assert.Equal(1f, clips[2]!["durationSeconds"]!.GetValue<float>());
    }

    /// <summary>Builds two placements sharing six out-of-order joints with native and ordinary parent edges.</summary>
    private static ModelDocument Fixture(CancellationToken token, bool normalize = false, bool morph = false,
        bool missingJoint = false)
    {
        var jointIndices = new int[18];
        var weights = new float[18];
        float[] pattern = [.25f, .25f, .125f, .125f, .125f, .125f];
        for (var vertex = 0; vertex < 3; vertex++)
        {
            for (var slot = 0; slot < 6; slot++)
            {
                jointIndices[vertex * 6 + slot] = (vertex * 2 + slot) % 6;
                weights[vertex * 6 + slot] = pattern[slot] + (normalize && slot == 0 ? 1f / 1_048_576 : 0);
            }
        }

        var primitive = new ScenePrimitive("six influences",
            [
                new SceneVertex(new Vector3(.125f, .25f, -.125f), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(.375f, .25f, -.125f), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(new Vector3(.125f, .5f, -.125f), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            morphTargets: morph
                ? [new SceneMorphTarget("unqualified", [Vector3.Zero, new Vector3(.01f), Vector3.Zero])]
                : null,
            skinInfluences: new SceneSkinInfluences(6, jointIndices, weights));
        var nodes = new SceneNode[]
        {
            new("same placement", Matrix4x4.CreateTranslation(.75f, -.25f, .125f), meshIndex: 0, skinIndex: 0),
            new("joint", Matrix4x4.CreateTranslation(.0625f, .125f, 0)),
            new("joint", Matrix4x4.CreateTranslation(0, .125f, 0)),
            new("same placement", Matrix4x4.CreateTranslation(-.5f, .375f, -.25f), meshIndex: 0, skinIndex: 0),
            new("joint", Matrix4x4.CreateTranslation(-.03125f, .0625f, .015625f)),
            new("joint", Matrix4x4.CreateTranslation(.0625f, 0, 0))
                { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("native parent",
                    Matrix4x4.CreateScale(1, .875f, 1.125f) * Matrix4x4.CreateTranslation(.125f, 0, -.0625f), [2, 5])
                { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("joint", Matrix4x4.CreateTranslation(.03125f, -.0625f, .015625f)),
            new("ordinary root", Matrix4x4.CreateRotationZ(.0625f) * Matrix4x4.CreateTranslation(.25f, -.125f, .0625f),
                [0, 3, 6, 1, 4, 7, 9]),
            new("joint", Matrix4x4.CreateTranslation(.015625f, .03125f, -.03125f))
        };
        var inverseBinds = Enumerable.Range(0, 6).Select(joint =>
            Matrix4x4.CreateScale(1, .9375f, 1.0625f) *
            Matrix4x4.CreateTranslation(-.03125f * (joint + 1), 0, .015625f * joint)).ToArray();
        var clips = new SceneAnimation[]
        {
            new("same clip", [], matrixTracks:
            [
                Track(2, [0, .125f, 0, .125f, .25f, .0625f], token),
                Track(5, [.0625f, 0, 0, .09375f, .03125f, .015625f], token)
            ], durationSeconds: 1),
            new("same clip", [], matrixTracks: [Track(2, [0, .125f, 0, -.125f, .0625f, .125f], token)],
                durationSeconds: 1),
            new("held", [], durationSeconds: 1, clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
        };
        return new ModelDocument("fixture", "native all-slot skin", [new SceneDefinition("scene", [8])], nodes,
            [new SceneMesh("shared mesh", [primitive])], [new SceneMaterial("unlit", Vector4.One)], animations: clips,
            skins: [new SceneSkin("skin", [2, 5, 1, 7, 4, missingJoint ? 99 : 9], inverseBinds, 8)],
            units: new SceneUnits(.5, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored, right: Vector3.UnitX),
            layerSets: [new SceneLayerSet("skin", "skin", [0, 3], true, "fixture", cancellationToken: token)]);
    }

    /// <summary>Retains one exact raw translation channel and signed quaternion amplitude without generated matrix keys.</summary>
    private static SceneMatrixTrack Track(int node, float[] translation, CancellationToken token)
    {
        return new SceneMatrixTrack(node,
            new SceneGranny1SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, [0, 1], translation),
                new SceneGrannyCurve(0, 4, [0], [0, 0, 0, -2]), cancellationToken: token));
    }

    /// <summary>Changes the caller's selected source only after actual writer preparation, immediately before cancellation.</summary>
    private sealed class ReplaceAtStage(Action replace) : IProgress<ModelWriteProgress>
    {
        /// <summary>Whether publication reached the expected cancellation boundary.</summary>
        internal bool ReachedStage { get; private set; }

        /// <summary>Invokes the replacement once when the writer is about to stage its prepared output.</summary>
        public void Report(ModelWriteProgress value)
        {
            if (value.Phase != "stage" || ReachedStage)
            {
                return;
            }

            ReachedStage = true;
            replace();
        }
    }
}
