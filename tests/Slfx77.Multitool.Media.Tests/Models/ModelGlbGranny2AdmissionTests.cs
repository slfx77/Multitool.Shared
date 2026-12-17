// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Prevents raw Granny 2 animation or direct graph construction from bypassing qualified writer lowering.</summary>
public sealed class ModelGlbGranny2AdmissionTests
{
    /// <summary>
    ///     Registered lowering retains both original clips and raw source data beside independently checked ordinary
    ///     playback.
    /// </summary>
    /// <param name="kind">A present empty track or raw driven channels beside ordinary animation.</param>
    [Theory]
    [InlineData("empty")]
    [InlineData("channels")]
    public async Task RegisteredWriterPublishesEveryRetainedSourceClip(string kind)
    {
        var token = TestContext.Current.CancellationToken;
        var source = WithOrdinaryGeometry(Document(kind));
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Same(source, plan.Document);
        var resolved = writer.ResolveFidelity(plan, token);
        var directory = Path.Combine(Path.GetTempPath(), "mt-granny2-admission-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "actor.glb");
        try
        {
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            // A native Granny 2 model is sampled even without a skin: only its saved-pose row is measured at write.
            var measured = ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity);
            Assert.NotNull(measured);
            Assert.Equal(0, result.Fidelity.PendingCount);
            var graph = ModelRoot.Load(path);
            Assert.Equal(2, graph.LogicalAnimations.Count);
            var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
            var pose = evaluator.CreateWorkspace(0, token);
            for (var clip = 0; clip < source.Animations.Count; clip++)
            {
                Assert.Equal(source.Animations[clip].Name, graph.LogicalAnimations[clip].Name);
                for (var sample = 0; sample <= 4; sample++)
                {
                    var seconds = sample / 4f;
                    evaluator.EvaluateClip(pose, clip, seconds, token);
                    var written = graph.LogicalNodes[1].GetWorldMatrix(graph.LogicalAnimations[clip], seconds);
                    Assert.InRange(Vector3.Distance(pose.GetWorldPositions(0).Span[0], written.Translation), 0, .0005);
                }
            }

            var metadata = graph.Extras[ModelGltfGranny2StaticMetadata.ExtrasName]!;
            Assert.Equal(2, metadata["sourceAnimationCount"]!.GetValue<int>());
            var clips = metadata["clips"]!.AsArray();
            Assert.Equal(2, clips.Count);
            Assert.Equal(0, clips[0]!["outputAnimation"]!.GetValue<int>());
            Assert.Equal(1, clips[1]!["outputAnimation"]!.GetValue<int>());
            Assert.Single(clips[1]!["tracks"]!.AsArray());
        }
        finally
        {
            DeleteTestDirectory(directory);
        }

        Assert.Equal(2, source.Animations.Count);
        Assert.Single(source.Animations[1].TransformTracks);
        Assert.NotNull(Assert.Single(source.Animations[1].MatrixTracks).Granny2Srt);
    }

    /// <summary>
    ///     Adds a drawn ordinary triangle so writer preservation is tested by publication rather than an empty-scene
    ///     skip.
    /// </summary>
    private static ModelDocument WithOrdinaryGeometry(ModelDocument source)
    {
        var nodes = source.Nodes.ToArray();
        nodes[1] = new SceneNode(nodes[1].Name, nodes[1].LocalTrs!.Value, meshIndex: 0);
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes,
            [new SceneMesh("mesh", [primitive])], animations: source.Animations);
    }

    /// <summary>Deletes only this fixture's resolved direct child of the system temporary directory.</summary>
    private static void DeleteTestDirectory(string directory)
    {
        var resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var temporaryRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(resolved), temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-granny2-admission-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The Granny 2 admission test does not own this temporary directory.");
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }
    }

    /// <summary>Viewer metadata and both interchange modes must reject the same raw source before building a graph.</summary>
    /// <param name="intent">Each independently callable graph policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void EveryDirectGraphIntentRefusesRawGranny2(GltfExportIntent intent)
    {
        foreach (var kind in new[] { "rest", "empty", "channels", "skin" })
        {
            var error = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(Document(kind), intent,
                TestContext.Current.CancellationToken));
            Assert.Contains("Granny 2", error.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>The model-writer seam cannot bypass admission by requesting hierarchy-only output.</summary>
    [Fact]
    public void WriterGraphWithoutAnimationsStillRefusesTypedRest()
    {
        var error = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.BuildForModelWriter(
            Document("channels"),
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken, false));
        Assert.Contains("Granny 2", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Unchanged clone placement retains raw arithmetic, while an attempted local replacement refuses it.</summary>
    [Fact]
    public void AffineNodeCloningPreservesTypedRestAndRefusesReplacement()
    {
        var source = Document("rest");
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var recipe = new ModelGltfAffineNode(2, identity, identity, 0, 0);
        var copy = ModelGltfAffineLowering.Apply(source, new Dictionary<int, ModelGltfAffineNode> { [1] = recipe },
            TestContext.Current.CancellationToken);
        Assert.NotSame(source.Nodes[0], copy.Nodes[0]);
        Assert.Equal(source.Nodes[0].Granny2Transform, copy.Nodes[0].Granny2Transform);
        Assert.Equal(source.Nodes[0].LocalTransform, copy.Nodes[0].LocalTransform);
        Assert.Throws<NotSupportedException>(() => ModelGltfAffineLowering.Apply(source,
            new Dictionary<int, ModelGltfAffineNode> { [0] = recipe }, TestContext.Current.CancellationToken));
    }

    /// <summary>Builds independent ordinary channels beside a source whose arithmetic has no destination lowering.</summary>
    private static ModelDocument Document(string kind)
    {
        if (kind == "skin")
        {
            var primitive = new ScenePrimitive("triangle",
                [
                    new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
                ], [0, 1, 2],
                skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(
                    new int[12], [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]));
            return new ModelDocument("granny2", "source skin", [new SceneDefinition("scene", [0])],
                [new SceneNode("mesh and joint", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
                [new SceneMesh("mesh", [primitive])], skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])]);
        }

        var bind = new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(.1f, -.2f, .3f, .75f), Matrix4x4.Identity);
        var rest = new SceneGranny2Frame(bind, SceneGranny2TransformComponents.Translation |
                                               SceneGranny2TransformComponents.Rotation |
                                               SceneGranny2TransformComponents.ScaleShear, SceneGranny2Precision.Pc53);
        var ordinary = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clips = new List<SceneAnimation>();
        if (kind != "rest")
        {
            var raw = new SceneGranny2SrtCurve(bind,
                kind == "channels" ? new SceneGrannyCurve(1, 3, [0, 1], [2, 3, 5, 4, 6, 8]) : null,
                kind == "channels" ? new SceneGrannyCurve(0, 4, [0], [0, 0, .5f, .75f]) : null,
                null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
            clips.Add(new SceneAnimation("ordinary", [], transformTracks: [ordinary], durationSeconds: 1));
            clips.Add(new SceneAnimation("mixed", [], transformTracks: [ordinary],
                matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1));
        }

        return new ModelDocument("granny2", "source admission", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("raw", rest),
                new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
            ],
            [], animations: clips);
    }
}
