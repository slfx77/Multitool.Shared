// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks certified native publication and playback through the final ordinary animation domain.</summary>
public sealed class ModelGlbTimelineTests : IDisposable
{
    private const string Prefix = "mt-native-timeline-";
    private static readonly byte[] PreviousOutput = [7, 1, 9, 3];
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Prefix + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only this fixture's resolved direct child of the temporary directory.</summary>
    [SuppressMessage("Sonar", "S3877", Justification = "Cleanup must refuse a path outside this test's ownership.")]
    public void Dispose()
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_directory));
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith(Prefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The timeline test does not own this directory.");
        }

        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }
    }

    /// <summary>Independent native subtrees retain ordered clocks despite duplicate names, an omitted clip and affine helpers.</summary>
    /// <param name="precision">The original native frame and sampler precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public async Task IndependentNativeClipsRoundTripWithTheirActualFinalIndices(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(precision, token);
        var timeline = new SceneAnimationTimeline(source,
            [new SceneAnimationTimelineClip(2, .5f, true), new SceneAnimationTimelineClip(0, 1, true)], token);
        var (writer, plan) = await PlanAsync(source, token);
        var path = Path.Combine(_directory, "independent.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), timeline, token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Contains(result.Fidelity.Rows, static row => row.FeatureId == "animation/presentation-timeline");
        var graph = ModelRoot.Load(path);
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.All(graph.LogicalAnimations, static animation => Assert.Equal("duplicate", animation.Name));
        Assert.True(graph.LogicalNodes.Count > source.Nodes.Count,
            "The static shear must exercise generated affine helpers.");
        var rows = graph.Extras["multitoolAnimationTimeline"]!["clips"]!.AsArray();
        Assert.Equal(2, rows[0]!["sourceClipIndex"]!.GetValue<int>());
        Assert.Equal(1, rows[0]!["animationIndex"]!.GetValue<int>());
        Assert.Equal(0, rows[1]!["sourceClipIndex"]!.GetValue<int>());
        Assert.Equal(0, rows[1]!["animationIndex"]!.GetValue<int>());
        Assert.NotNull(graph.Extras["multitoolGranny2StaticSources"]);

        var bytes = await File.ReadAllBytesAsync(path, token);
        var imported = SceneGlbImporter.Read(bytes, "import", cancellationToken: token);
        var restored = Assert.IsType<SceneAnimationTimeline>(SceneGlbTimelineReader.Read(imported, token));
        Assert.Same(imported, restored.Document);
        Assert.Equal([1, 0], restored.Clips.Select(static clip => clip.ClipIndex));
        Assert.Equal([.5f, 1f], restored.Clips.Select(static clip => clip.IntervalEndSeconds));
        Assert.All(restored.Clips, static clip =>
        {
            Assert.True(clip.Loop);
            Assert.Equal(1f, clip.Weight);
        });
        Assert.All(imported.Animations, static clip => Assert.Empty(clip.MatrixTracks));
        AssertCombinedPositions(source, timeline, imported, restored, token);
        Assert.Equal(3, source.Animations.Count);
        Assert.Equal("kept source event", Assert.Single(source.Animations[1].Events).Text);
        Assert.NotNull(Assert.Single(source.Animations[0].MatrixTracks).Granny2Srt);
        Assert.Same(source, timeline.Document);
    }

    /// <summary>Zero contribution retains its output identity, while an explicit empty selection remains rest-only.</summary>
    [Fact]
    public async Task ZeroWeightAndEmptySelectionsRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(SceneGranny2Precision.Pc53, token);
        var (writer, plan) = await PlanAsync(source, token);
        foreach (var empty in new[] { false, true })
        {
            var timeline = new SceneAnimationTimeline(source,
                empty ? [] : [new SceneAnimationTimelineClip(0, 0, weight: 0), new SceneAnimationTimelineClip(2, 1)],
                token);
            var path = Path.Combine(_directory, empty ? "empty.glb" : "zero.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), timeline, token);
            var imported = SceneGlbImporter.Read(await File.ReadAllBytesAsync(path, token), "import",
                cancellationToken: token);
            var restored = Assert.IsType<SceneAnimationTimeline>(SceneGlbTimelineReader.Read(imported, token));
            Assert.Equal(2, imported.Animations.Count);
            Assert.Equal(timeline.Clips.Count, restored.Clips.Count);
            if (!empty)
            {
                Assert.Equal(0, restored.Clips[0].ClipIndex);
                Assert.Equal(0f, restored.Clips[0].Weight);
                Assert.Equal(0f, restored.Clips[0].IntervalEndSeconds);
            }

            AssertCombinedPositions(source, timeline, imported, restored, token);
        }
    }

    /// <summary>Separate per-clip certificates cannot authorize coupled geometry, partial weights or omitted selections.</summary>
    /// <param name="fault">An independently unsupported combined-pose premise.</param>
    [Theory]
    [InlineData("ancestor")]
    [InlineData("skin")]
    [InlineData("partial")]
    [InlineData("unbounded")]
    [InlineData("long")]
    [InlineData("omitted-zero")]
    public async Task UnsupportedSelectionsPreserveTheCompletedOutput(string fault)
    {
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(SceneGranny2Precision.Pc53, token, fault);
        var (writer, plan) = await PlanAsync(source, token);
        float? end = fault switch { "unbounded" => null, "long" => 2, _ => 1 };
        var weight = fault == "partial" ? .5f : 1;
        var first = fault == "omitted-zero"
            ? new SceneAnimationTimelineClip(1, 1, weight: 0)
            : new SceneAnimationTimelineClip(0, end, weight: weight);
        var timeline = new SceneAnimationTimeline(source, [first, new SceneAnimationTimelineClip(2, 1)], token);
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "previous.glb");
        await File.WriteAllBytesAsync(path, PreviousOutput, token);
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), timeline, token));
        Assert.Equal(PreviousOutput, await File.ReadAllBytesAsync(path, token));
        Assert.Single(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
    }

    /// <summary>Exact owner identity and both cancellation boundaries precede replacement of an existing file.</summary>
    [Fact]
    public async Task ForeignOwnersAndCancellationCannotPublish()
    {
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(SceneGranny2Precision.Pc53, token);
        var (writer, plan) = await PlanAsync(source, token);
        var timeline = new SceneAnimationTimeline(source,
            [new SceneAnimationTimelineClip(0, 1), new SceneAnimationTimelineClip(2, 1)], token);
        var foreign = new SceneAnimationTimeline(CreateSource(SceneGranny2Precision.Pc53, token),
            [new SceneAnimationTimelineClip(0, 1)], token);
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "previous.glb");
        await File.WriteAllBytesAsync(path, PreviousOutput, token);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), foreign, token));
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var early = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), timeline, canceled.Token));
        Assert.Equal(canceled.Token, early.CancellationToken);
        using var atStage = CancellationTokenSource.CreateLinkedTokenSource(token);
        var progress = new CancelAtStage(atStage);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path, progress), timeline, atStage.Token));
        Assert.True(progress.ReachedStage);
        Assert.Equal(PreviousOutput, await File.ReadAllBytesAsync(path, token));
        Assert.Single(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
    }

    /// <summary>
    ///     Imported policies reject ambiguous identities and playback authorities rather than silently selecting a
    ///     subset.
    /// </summary>
    [Fact]
    public async Task MalformedImportedPoliciesAndCancellationAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(SceneGranny2Precision.Pc53, token);
        var timeline = new SceneAnimationTimeline(source,
            [new SceneAnimationTimelineClip(2, .5f, true), new SceneAnimationTimelineClip(0, 1)], token);
        var (writer, plan) = await PlanAsync(source, token);
        var path = Path.Combine(_directory, "reader.glb");
        await writer.WriteAsync(new ModelWriteRequest(plan, path), timeline, token);
        var imported =
            SceneGlbImporter.Read(await File.ReadAllBytesAsync(path, token), "import", cancellationToken: token);
        foreach (var fault in new[]
                 {
                     "count", "duplicate-source", "missing-source", "duplicate-output", "missing-output",
                     "unknown-field", "missing-field", "loop", "sidecar", "legacy", "direct-root"
                 })
        {
            var envelope = JsonNode.Parse(imported.ExtrasJson!)!.AsObject();
            var extras = envelope["glTF"]!["extras"]!.AsObject();
            var policy = extras["multitoolAnimationTimeline"]!.AsObject();
            var rows = policy["clips"]!.AsArray();
            switch (fault)
            {
                case "count": policy["animationCount"] = 3; break;
                case "duplicate-source": rows[1]!["sourceClipIndex"] = 2; break;
                case "missing-source": rows[1]!["sourceClipIndex"] = int.MaxValue; break;
                case "duplicate-output": rows[1]!["animationIndex"] = 1; break;
                case "missing-output": rows[1]!["animationIndex"] = 2; break;
                case "unknown-field": rows[0]!["guess"] = true; break;
                case "missing-field": rows[0]!.AsObject().Remove("weight"); break;
                case "loop": rows[0]!["intervalEndSeconds"] = 0; break;
                case "sidecar": extras["multitoolMatrixAnimations"] = new JsonObject(); break;
                case "legacy": extras["aweAnimationTimeline"] = new JsonObject(); break;
                case "direct-root": envelope["multitoolAnimationTimeline"] = policy.DeepClone(); break;
                default: throw new InvalidOperationException("Unknown reader fixture fault.");
            }

            Assert.Throws<InvalidDataException>(() =>
                SceneGlbTimelineReader.Read(WithExtras(imported, envelope.ToJsonString()), token));
        }

        var revision = JsonNode.Parse(imported.ExtrasJson!)!;
        revision["glTF"]!["extras"]!["multitoolAnimationTimeline"]!["version"] = 2;
        Assert.Throws<NotSupportedException>(() =>
            SceneGlbTimelineReader.Read(WithExtras(imported, revision.ToJsonString()), token));
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var error = Assert.Throws<OperationCanceledException>(() =>
            SceneGlbTimelineReader.Read(imported, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Equal(2, SceneGlbTimelineReader.Read(imported, token)!.Clips.Count);
    }

    /// <summary>Plans the original source with replacement enabled so refusals really protect existing bytes.</summary>
    private static async Task<(ModelGlbWriter Writer, ModelGlbPlan Plan)> PlanAsync(ModelDocument source,
        CancellationToken token)
    {
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        return (writer, plan);
    }

    /// <summary>Compares actual combined native geometry to ordinary imported playback at independent clock boundaries.</summary>
    private static void AssertCombinedPositions(ModelDocument source, SceneAnimationTimeline original,
        ModelDocument imported, SceneAnimationTimeline restored, CancellationToken token)
    {
        var native = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var ordinary = ScenePoseEvaluator.CreateSourceSpace(imported, token);
        var before = native.CreateWorkspace(0, long.MaxValue, token, 2);
        var after = ordinary.CreateWorkspace(0, long.MaxValue, token, 2);
        var sourceLayers = new SceneAnimationLayer[original.Clips.Count];
        var outputLayers = new SceneAnimationLayer[restored.Clips.Count];
        var initialPositions = new Vector3[before.Instances.Count];
        var moved = false;
        foreach (var seconds in new[] { 0d, .125, .499, .5, .875, 1, 2.125 })
        {
            original.Sample(seconds, sourceLayers, token);
            restored.Sample(seconds, outputLayers, token);
            native.EvaluateLayers(before, sourceLayers, 0, token);
            ordinary.EvaluateLayers(after, outputLayers, 0, token);
            Assert.Equal(before.Instances.Count, after.Instances.Count);
            for (var instance = 0; instance < before.Instances.Count; instance++)
            {
                var expected = before.GetWorldPositions(instance).Span;
                var actual = after.GetWorldPositions(instance).Span;
                if (seconds == 0)
                {
                    initialPositions[instance] = expected[0];
                }
                else
                {
                    moved |= Vector3.Distance(initialPositions[instance], expected[0]) > .0001f;
                }

                Assert.Equal(expected.Length, actual.Length);
                for (var vertex = 0; vertex < expected.Length; vertex++)
                {
                    Assert.InRange(Vector3.Distance(expected[vertex], actual[vertex]), 0, .0005f);
                    var sourceNormal = RigidNormal(before, instance, vertex);
                    var outputNormal = RigidNormal(after, instance, vertex);
                    var angle = Math.Atan2(Vector3.Cross(sourceNormal, outputNormal).Length(),
                        Vector3.Dot(sourceNormal, outputNormal)) * 180 / Math.PI;
                    Assert.InRange(angle, 0, .1);
                }
            }
        }

        Assert.Equal(original.Clips.Any(static clip => clip.Weight > 0), moved);
    }

    /// <summary>Evaluates the fixed authored normals of this rigid fixture with the actual composed world matrix.</summary>
    private static Vector3 RigidNormal(ScenePoseWorkspace pose, int instanceIndex, int vertex)
    {
        var instance = pose.Instances[instanceIndex];
        Assert.Null(instance.SkinIndex);
        var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
        Assert.Empty(primitive.MorphTargets);
        Assert.True(Matrix4x4.Invert(pose.WorldMatrices.Span[instance.NodeIndex], out var inverse));
        var normal = Vector3.TransformNormal(primitive.Vertices[vertex].Normal, Matrix4x4.Transpose(inverse));
        Assert.True(normal.LengthSquared() > 0);
        return Vector3.Normalize(normal);
    }

    /// <summary>Builds two small native actors with a middle metadata-only clip and a shared static scene root.</summary>
    private static ModelDocument CreateSource(SceneGranny2Precision precision, CancellationToken token,
        string? fault = null)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.Translation,
            precision);
        var shear = Matrix4x4.Identity;
        shear.M12 = .125f;
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(.25f, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, .25f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var influences = fault == "skin"
            ? SceneSkinInfluences.FromGranny2FourWeightSse(
                [0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0], [128, 127, 0, 0, 128, 127, 0, 0, 128, 127, 0, 0])
            : null;
        return new ModelDocument("granny2", "independent actors", [new SceneDefinition("scene", [4])],
            [
                new SceneNode("actor", frame, fault == "ancestor" ? [1, 2] : [2]),
                new SceneNode("actor", frame, [3]),
                new SceneNode("mesh", shear, meshIndex: 0, skinIndex: influences is null ? null : 0),
                new SceneNode("mesh", shear, meshIndex: 1),
                new SceneNode("root", Matrix4x4.Identity, fault == "ancestor" ? [0] : [0, 1])
            ],
            [
                new SceneMesh("triangle",
                    [new ScenePrimitive("triangle", vertices, [0, 1, 2], skinInfluences: influences)]),
                new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2])])
            ],
            animations:
            [
                NativeClip(0, .003f, precision, token),
                new SceneAnimation("duplicate", [], durationSeconds: 1,
                    events: [new SceneAnimationEvent(0, "kept source event")]),
                NativeClip(1, -.005f, precision, token)
            ],
            skins: influences is null
                ? []
                : [new SceneSkin("crossing palette", [0, 1], [Matrix4x4.Identity, Matrix4x4.Identity], 4)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Retains the original native curve, including the explicit sampler and binding precision.</summary>
    private static SceneAnimation NativeClip(int node, float distance, SceneGranny2Precision precision,
        CancellationToken token)
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, distance, 0, 0]), null, null, precision, precision, token);
        return new SceneAnimation("duplicate", [], matrixTracks: [new SceneMatrixTrack(node, raw)], durationSeconds: 1);
    }

    /// <summary>Changes only imported metadata for adversarial reader checks; all executable channels remain identical.</summary>
    private static ModelDocument WithExtras(ModelDocument source, string extras)
    {
        return new ModelDocument(source.SourceFormat, source.Name,
            source.Scenes, source.Nodes, source.Meshes, source.Materials, source.Images, source.Samplers,
            source.Animations,
            source.DefaultSceneIndex, source.SourceIdentity, extras, source.Skins, units: source.Units,
            sourceBasis: source.SourceBasis);
    }

    /// <summary>Cancels at the real publication boundary after complete timeline admission and metadata preparation.</summary>
    private sealed class CancelAtStage(CancellationTokenSource cancellation) : IProgress<ModelWriteProgress>
    {
        /// <summary>Whether the writer reached the requested publication boundary.</summary>
        internal bool ReachedStage { get; private set; }

        /// <summary>Cancels before the writer can stage or replace any output bytes.</summary>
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
