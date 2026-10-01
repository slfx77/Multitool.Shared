// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Prevents raw Granny 2 rest or source channels from becoming generic or Granny 1 GLB output.</summary>
public sealed class ModelGlbGranny2AdmissionTests
{
    /// <summary>Registered planning reports the source refusal and neither resolution nor writing can publish a partial item.</summary>
    /// <param name="kind">Rest-only, a present empty track, or raw driven channels beside ordinary animation.</param>
    [Theory]
    [InlineData("rest")]
    [InlineData("empty")]
    [InlineData("channels")]
    [InlineData("skin")]
    public async Task RegisteredWriterRefusesCompleteOutputBeforeStaging(string kind)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(kind);
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.False(plan.IsSupported);
        Assert.Same(source, plan.Document);
        if (kind == "skin")
            Assert.Contains(plan.Fidelity.Rows, static row => row.Target.Kind == SceneElementKind.Primitive &&
                row.Target.Index == 0 && row.Target.PrimitiveIndex == 0 && row.ReasonCode == "skin.granny2-unsupported");
        else
            Assert.Contains(plan.Fidelity.Rows, static row => row.Target.Kind == SceneElementKind.Node &&
                row.Target.Index == 0 && row.ReasonCode == "node.granny2-unsupported");
        if (kind is not ("rest" or "skin"))
            Assert.Contains(plan.Fidelity.Rows, static row => row.Target.Kind == SceneElementKind.Animation &&
                row.Target.Index == 1 && row.ReasonCode == "animation.granny2-unsupported");
        var resolve = Assert.Throws<NotSupportedException>(() => writer.ResolveFidelity(plan, token));
        Assert.Contains("Granny 2", resolve.Message, StringComparison.Ordinal);
        var directory = Path.Combine(Path.GetTempPath(), "mt-granny2-refusal-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "actor.glb");
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(new ModelWriteRequest(plan, path), token));
        Assert.Contains("Granny 2", error.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(directory));
        Assert.False(File.Exists(path));
        if (kind is not ("rest" or "skin"))
        {
            Assert.Equal(2, source.Animations.Count);
            Assert.Single(source.Animations[1].TransformTracks);
            Assert.NotNull(Assert.Single(source.Animations[1].MatrixTracks).Granny2Srt);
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
        var error = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.BuildForModelWriter(Document("channels"),
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken, includeAnimations: false));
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
                [new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)], [0, 1, 2],
                skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(
                    new int[12], [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]));
            return new ModelDocument("granny2", "source skin", [new SceneDefinition("scene", [0])],
                [new SceneNode("mesh and joint", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
                [new SceneMesh("mesh", [primitive])], skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])]);
        }
        var bind = new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(.1f, -.2f, .3f, .75f), Matrix4x4.Identity);
        var rest = new SceneGranny2Frame(bind, SceneGranny2TransformComponents.Translation |
            SceneGranny2TransformComponents.Rotation | SceneGranny2TransformComponents.ScaleShear, SceneGranny2Precision.Pc53);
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
            [new SceneNode("raw", rest), new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))],
            [], animations: clips);
    }
}
