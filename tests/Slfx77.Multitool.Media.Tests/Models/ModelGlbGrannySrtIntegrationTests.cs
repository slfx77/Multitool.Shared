// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Exercises actual GLB planning, helper serialization and raw-source retention while hierarchy admission stays
///     closed.
/// </summary>
public sealed class ModelGlbGrannySrtIntegrationTests
{
    /// <summary>A Standard declaration does not bypass the native parent arithmetic implicitly selected by a typed SRT track.</summary>
    [Fact]
    public async Task WriterPlansActualFactorsButRefusesUnprovedHierarchy()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(token);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));

        var retained = Assert.Single(plan.GrannySrt.Tracks);
        Assert.Same(source.Animations[0].MatrixTracks[0], retained.Source);
        Assert.Same(retained.Source.GrannySrt, retained.Destination.Factors.Source.Source);
        Assert.Single(plan.GrannySrt.Recipes);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, static row => row.ReasonCode == "node.world-composition-unsupported");
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.ReasonCode == "animation.extension-unsupported");
        Assert.Contains(plan.Fidelity.Rows, static row => row.ReasonCode == "animation.granny-srt-two-trs");
        var runtime = Assert.Single(plan.Fidelity.Rows,
            static row => row.ReasonCode == "animation.granny-srt-destination-runtime");
        Assert.Contains(ModelGltfTrsDestinationCertificate.RuntimeProfile, runtime.Description,
            StringComparison.Ordinal);
        Assert.Equal(retained.Destination.MaximumAbsoluteDestinationError, runtime.Bounds!.ObservedError);
        var local = Assert.Single(plan.Fidelity.Rows,
            static row => row.ReasonCode == "animation.granny-srt-ordinary-local");
        Assert.Equal(retained.Destination.MaximumAbsoluteOrdinaryLocalError, local.Bounds!.ObservedError);
        Assert.Throws<NotSupportedException>(() => writer.ResolveFidelity(plan, token));
        Assert.Equal(SceneWorldComposition.Standard, source.Nodes[0].WorldComposition);
        Assert.Equal(2f, source.Animations[0].MatrixTracks[0].GrannySrt!.Rotation!.ControlPoints[3]);
    }

    /// <summary>
    ///     Actual encoded helpers keep original skin identities, rest defaults, clip maps and exact nonexecuting raw
    ///     accessors.
    /// </summary>
    [Fact]
    public void EncodedStageRetainsRestSkinAndIndependentSourceMetadata()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(token);
        var failures = new List<string>();
        var plan = ModelGltfGrannySrtAnimation.Plan(source, new Dictionary<int, ModelGltfAffineNode>(),
            ModelGltfGranny2SpanFixture.Limit(), failures, token);
        Assert.Empty(failures);
        var recipe = plan.Recipes[0];
        var clips = new List<SceneAnimation>();
        for (var index = 0; index < 2; index++)
        {
            clips.Add(new SceneAnimation(source.Animations[index].Name, [],
                transformTracks: ModelGltfGrannySrtAnimation.Channels(source, index, plan,
                    source.Animations[index].TransformTracks, token), durationSeconds: 1));
        }

        var stage = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            animations: clips, skins: source.Skins);
        stage = ModelGltfAffineLowering.Apply(stage, plan.Recipes, token);
        var graph = SceneGltfBuilder.Build(stage, GltfExportIntent.Interchange, token);
        var layers = ModelGltfLayers.Plan(source, new ModelConvertOptions().Layers, token);
        ModelGltfCarriers.Apply(graph.Model, source, plan.Fidelity, layers, plan.Recipes, token);
        ModelGltfGrannySrtMetadata.Apply(graph.Model, source, plan, layers, token);
        var bytes = GltfExporter.Encode(graph, token);
        var readback = SceneGlbImporter.Read(bytes, "factored stage", cancellationToken: token);

        Assert.Equal(3, readback.Nodes.Count);
        Assert.Equal([recipe.HelperNodeIndex], readback.Nodes[1].Children);
        Assert.Equal([0], readback.Nodes[recipe.HelperNodeIndex].Children);
        Assert.Equal([0], Assert.Single(readback.Skins).JointNodeIndices);
        Assert.Equal(0, readback.Nodes[0].SkinIndex);
        Assert.Equal(0, readback.Nodes[0].MeshIndex);
        Assert.Equal(recipe.Child.ToMatrix(), readback.Nodes[0].LocalTransform);
        Assert.Equal(recipe.Parent.ToMatrix(), readback.Nodes[recipe.HelperNodeIndex].LocalTransform);
        Assert.All(readback.Animations, static clip => Assert.Empty(clip.MatrixTracks));
        var extras = Assert.IsType<JsonObject>(graph.Model.Extras);
        Assert.Null(extras["multitoolMatrixAnimations"]);
        var carrier = extras[ModelGltfGrannySrtMetadata.ExtrasName]!;
        Assert.Equal("sourceMetadataOnly", carrier["execution"]!.GetValue<string>());
        var mappings = carrier["clips"]!.AsArray();
        Assert.Equal(3, mappings.Count);
        Assert.Equal(0, mappings[0]!["outputAnimation"]!.GetValue<int>());
        Assert.Equal(1, mappings[1]!["outputAnimation"]!.GetValue<int>());
        Assert.Null(mappings[2]!["outputAnimation"]);
        var raw = mappings[0]!["tracks"]![0]!["source"]!;
        var accessor = raw["rotation"]!["output"]!.GetValue<int>();
        Assert.Equal(source.Animations[0].MatrixTracks[0].GrannySrt!.Rotation!.ControlPoints,
            graph.Model.LogicalAccessors[accessor].AsScalarArray());
        Assert.Equal(recipe.HelperNodeIndex, mappings[0]!["tracks"]![0]!["helperNode"]!.GetValue<int>());
        Assert.Equal(1f, mappings[2]!["durationSeconds"]!.GetValue<float>());
    }

    /// <summary>Another clip animating only translation retains its authored rotation/scale and resets the appended helper.</summary>
    [Fact]
    public void ComponentClipUsesOriginalRestComponentsAndIdentityHelper()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(token);
        var plan = ModelGltfGrannySrtAnimation.Plan(source, new Dictionary<int, ModelGltfAffineNode>(),
            ModelGltfGranny2SpanFixture.Limit(), [], token);
        var channels = ModelGltfGrannySrtAnimation.Channels(source, 1, plan,
            source.Animations[1].TransformTracks, token).ToArray();
        Assert.Same(source.Animations[1].TransformTracks[0], channels[0]);
        var scale = Assert.Single(channels,
            static track => track.NodeIndex == 0 && track.Property == SceneTransformProperty.Scale);
        Assert.Equal(new float[] { 2, 3, 4, 2, 3, 4 }, scale.Values);
        var helper = plan.Recipes[0].HelperNodeIndex;
        var translation = Assert.Single(channels,
            track => track.NodeIndex == helper && track.Property == SceneTransformProperty.Translation);
        Assert.All(translation.Values, static value => Assert.Equal(0f, value));
        Assert.Equal(6, channels.Length);
        Assert.Equal(new Vector3(7, 8, 9), source.Nodes[0].LocalTrs!.Value.Translation);
    }

    /// <summary>Nonzero reached source time remains distinct from output keys and retains the original source owner.</summary>
    [Fact]
    public void ClockPreparationOwnsOutputKeysWithoutRelabelingSourceEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [2, 3], [1, 0, 0, 3, 0, 0]), null, cancellationToken: token);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("clock", [], matrixTracks: [track],
            clock: new SceneAnimationClock(1, 2, 2, 3, SceneAnimationCycle.Clamp));
        var input = ModelGltfGrannySrtInput.Prepare(clip, track, token);

        Assert.Same(raw, input.Source.Source);
        Assert.Equal(2f, input.Source.Times[0]);
        Assert.Equal(3f, input.Source.Times[^1]);
        Assert.Equal(0f, input.Times[0]);
        Assert.Equal(1f, input.Times[^1]);
        Assert.NotSame(input.Source.Times, input.Times);
        Assert.All(input.Segments, static segment => Assert.Equal(-1, segment.SourceSegmentIndex));
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        Assert.Same(input, factors.Input);
        Assert.Same(input.Source, factors.Source);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfGrannySrtInput.Prepare(clip, track, canceled.Token));
    }

    /// <summary>Mixed selector intervals become explicitly bounded continuous bridges rather than silently flattened holds.</summary>
    [Fact]
    public void MixedStepLinearMatrixCarrierReportsTransitionTimeAndAmplitude()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0, 1, 1, 2], [0, 0, 0, 2, 0, 0, 4, 0, 0, 6, 0, 0],
                knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter), null, cancellationToken: token);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("selectors", [], matrixTracks: [track], durationSeconds: 2);
        var input = ModelGltfGrannySrtInput.Prepare(clip, track, token);
        Assert.Contains(input.Source.Segments, static segment => segment.Interpolation == SceneInterpolation.Step);
        Assert.All(input.Segments, static segment => Assert.Equal(SceneInterpolation.Linear, segment.Interpolation));
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        var destination = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
        var evidence = ModelGltfGrannySrtFidelity.Rows(0, "source", destination, token).ToArray();
        Assert.Contains(evidence, static row => row.ReasonCode == "animation.granny-srt-output-selector-time");
        Assert.Contains(evidence,
            static row => row.ReasonCode == "animation.granny-srt-selector-value" && row.Bounds!.ObservedError > 0);
        var runtime = Assert.Single(evidence,
            static row => row.ReasonCode == "animation.granny-srt-selector-runtime-value");
        Assert.Equal(destination.MaximumAbsoluteBridgeLocalError, runtime.Bounds!.ObservedError);
        Assert.Equal(raw.Translation!.ControlPoints, input.Source.Source.Translation!.ControlPoints);
    }

    /// <summary>Builds a skinned original node, an independent component clip and an indexed timing-only source clip.</summary>
    private static ModelDocument Document(CancellationToken token)
    {
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 2, 3]),
            new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 2]), cancellationToken: token);
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ], [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        return new ModelDocument("fixture", "Granny writer", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("original", new SceneTrs(new Vector3(7, 8, 9), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0, skinIndex: 0),
                new SceneNode("ancestor", Matrix4x4.CreateTranslation(10, 0, 0), [0])
            ],
            [new SceneMesh("mesh", [primitive])], animations:
            [
                new SceneAnimation("same name", [], matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1),
                new SceneAnimation("same name", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [7, 8, 9, 9, 8, 7])],
                    durationSeconds: 1),
                new SceneAnimation("held", [], durationSeconds: 1,
                    clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
            ],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 1)]);
    }
}
