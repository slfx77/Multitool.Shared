// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Media.Tests.Models.ModelMorphTargetExportTests;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks actual GLB channels and omission evidence for static exclusive-layer morph selections.</summary>
public sealed class ModelGltfExclusiveMorphTests
{
    /// <summary>Default selection drops only the disabled alternative's channel and reports its exact source clip and layer.</summary>
    /// <param name="scalar">Whether the source uses independent target curves instead of complete weight vectors.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DefaultSelectionPreservesSelectedMorphAndUnrelatedTransform(bool scalar)
    {
        var source = Fixture(scalar);
        var original = source.Animations[0];
        var (graph, plan, result) = await ExportSelection(source, new ModelLayerSelection());

        Assert.Equal([0, 1], SourceRoots(graph, 0));
        Assert.Null(graph.LogicalNodes[2].Mesh);
        AssertSelectedChannels(graph, scalar, 1, 2);
        AssertOmission(plan.Fidelity, 0, "skins/1");
        AssertOmission(result.Fidelity, 0, "skins/1");
        var serialized = Assert.Single(graph.Extras!["multitoolFidelity"]!["rows"]!.AsArray(),
            row => row!["reasonCode"]!.GetValue<string>() == "draw.exclusive-layer-morph-omitted")!;
        Assert.Equal("Dropped", serialized["outcome"]!.GetValue<string>());
        Assert.Equal("Animation", serialized["target"]!["kind"]!.GetValue<string>());
        Assert.Equal(0, serialized["target"]!["index"]!.GetValue<int>());
        Assert.Contains("skins/1", serialized["description"]!.GetValue<string>(), StringComparison.Ordinal);
        AssertOriginal(source, original, scalar);
    }

    /// <summary>An explicit alternative replaces the default choice without redirecting its weights or changing source data.</summary>
    /// <param name="scalar">Whether the source uses independent target curves instead of complete weight vectors.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitAlternativePreservesItsExactMorphChannel(bool scalar)
    {
        var source = Fixture(scalar);
        var original = source.Animations[0];
        var (graph, plan, result) = await ExportSelection(source,
            new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["skins/1"]));

        Assert.Equal([0, 2], SourceRoots(graph, 0));
        Assert.Null(graph.LogicalNodes[1].Mesh);
        AssertSelectedChannels(graph, scalar, 2, 1);
        AssertOmission(plan.Fidelity, 0, "skins/0");
        AssertOmission(result.Fidelity, 0, "skins/0");
        AssertOriginal(source, original, scalar);
    }

    /// <summary>All-mode independent roots retain every choice and both exact weight samplers in the serialized file.</summary>
    /// <param name="scalar">Whether the source uses independent target curves instead of complete weight vectors.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AllRootAlternativesRetainEveryMorphChannel(bool scalar)
    {
        var source = Fixture(scalar);
        var (graph, _, result) = await ExportSelection(source, new ModelLayerSelection(ModelLayerSelectionMode.All));

        Assert.Equal(3, graph.LogicalScenes.Count);
        Assert.Equal([0, 1], SourceRoots(graph, 0));
        Assert.Equal([0, 1], SourceRoots(graph, 1));
        Assert.Equal([0, 2], SourceRoots(graph, 2));
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(3, animation.Channels.Count);
        AssertMorph(animation, graph, scalar, 1);
        AssertMorph(animation, graph, scalar, 2);
        Assert.DoesNotContain(result.Fidelity.Rows, row => row.Target.Kind == SceneElementKind.Animation &&
                                                           row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>
    ///     Discrete source frames remain STEP weights after either exclusive choice, without interpolation between
    ///     frames.
    /// </summary>
    /// <param name="scalar">Whether each node drives a single target or complete weight vectors.</param>
    /// <param name="alternate">Whether the initially disabled alternative is explicitly selected.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task StepMorphFramesKeepTheirExactSelectedValues(bool scalar, bool alternate)
    {
        SceneMorphTrack[] vectors = scalar
            ? []
            :
            [
                new SceneMorphTrack(1, 2, [0, 1, 2], [0, 0.25f, 0.5f, 0.5f, 1, 0.75f], SceneInterpolation.Step),
                new SceneMorphTrack(2, 2, [0, 1, 2], [2, -1, 0, -0.25f, -2, 0.5f], SceneInterpolation.Step)
            ];
        SceneMorphTargetTrack[] targets = scalar
            ?
            [
                new SceneMorphTargetTrack(1, 1,
                    new SceneCurve(1, [0, 1, 2], [0.25f, 0.5f, 0.75f], SceneInterpolation.Step)),
                new SceneMorphTargetTrack(2, 1,
                    new SceneCurve(1, [0, 1, 2], [-1, -0.25f, 0.5f], SceneInterpolation.Step))
            ]
            : [];
        var clip = new SceneAnimation("same", vectors, morphTargetTracks: targets);
        var source = Fixture(scalar, animations: [clip]);
        var selection = alternate
            ? new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["skins/1"])
            : new ModelLayerSelection();
        var (graph, _, result) = await ExportSelection(source, selection);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Single(animation.Channels);
        var selected = alternate ? 2 : 1;
        Assert.Null(animation.FindMorphChannel(graph.LogicalNodes[alternate ? 1 : 2]));
        var sampler = animation.FindMorphChannel(graph.LogicalNodes[selected]).GetMorphSampler();
        Assert.Equal(AnimationInterpolationMode.STEP, sampler.InterpolationMode);
        Assert.Equal(new float[] { 0, 1, 2 }, sampler.GetLinearKeys().Select(key => key.Key));
        foreach (var time in new[] { 0, 0.5f, 0.999f, 1, 1.5f, 1.999f, 2, 3 })
        {
            var frame = time < 1 ? 0 : time < 2 ? 1 : 2;
            var first = scalar ? 0.125 : alternate ? 2 - 2 * frame : 0.5 * frame;
            var second = alternate ? -1 + 0.75 * frame : 0.25 + 0.25 * frame;
            AssertWeights(sampler, time, [first, second]);
        }

        AssertOmission(result.Fidelity, 0, alternate ? "skins/0" : "skins/1");
        Assert.Same(clip, source.Animations[0]);
        Assert.Equal(2, scalar ? clip.MorphTargetTracks.Count : clip.MorphTracks.Count);
        Assert.Equal(SceneInterpolation.Step,
            scalar ? clip.MorphTargetTracks[0].Weight.Interpolation : clip.MorphTracks[0].Interpolation);
    }

    /// <summary>Unrelated suppression cannot be excused by a disabled exclusive layer, and refuses before publishing output.</summary>
    /// <param name="suppression">The independent reason the target has no drawable geometry.</param>
    /// <param name="scalar">Whether the source targets one weight or the complete vector.</param>
    [Theory]
    [InlineData("nonexclusive", false)]
    [InlineData("nonexclusive", true)]
    [InlineData("role", false)]
    [InlineData("role", true)]
    [InlineData("purpose", false)]
    [InlineData("purpose", true)]
    [InlineData("disconnected", false)]
    [InlineData("disconnected", true)]
    public async Task OtherSuppressionRemainsUnsupported(string suppression, bool scalar)
    {
        var source = Fixture(scalar, suppression);
        var writer = new ModelGlbWriter();
        var plan = await PlanSelection(writer, source, new ModelLayerSelection());
        Assert.False(plan.IsSupported);
        Assert.True(plan.Draw.HasDrawableGeometry);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "draw.morph-target-suppressed" &&
                                                   row.Outcome == ModelFidelityOutcome.Degraded);
        var directory = Directory.CreateTempSubdirectory("multitool-exclusive-morph-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "refused.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>A retained overlapping membership wins over an unselected exclusive membership, so its channel stays intact.</summary>
    [Fact]
    public async Task SelectedOverlappingMembershipDoesNotDropMorphs()
    {
        var source = Fixture(true, overlap: true);
        var (graph, _, result) = await ExportSelection(source, new ModelLayerSelection());
        var animation = Assert.Single(graph.LogicalAnimations);

        Assert.Equal([0, 1, 2], SourceRoots(graph, 0));
        Assert.Equal(3, animation.Channels.Count);
        AssertMorph(animation, graph, true, 1);
        AssertMorph(animation, graph, true, 2);
        Assert.DoesNotContain(result.Fidelity.Rows, row => row.Target.Kind == SceneElementKind.Animation &&
                                                           row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>Removing a complete hidden clip preserves later source/output clip identities and original event metadata.</summary>
    [Fact]
    public async Task HiddenOnlyClipDoesNotShiftRetainedClipMetadata()
    {
        var hidden = new SceneAnimation("same", [VectorTrack(2)], events: [new SceneAnimationEvent(1, "hidden event")]);
        var retained = new SceneAnimation("same", [], transformTracks: [Translation()],
            morphTargetTracks: [TargetTrack(1)], events: [new SceneAnimationEvent(1, "selected event")]);
        var source = Fixture(false, animations: [hidden, retained]);
        var (graph, _, result) = await ExportSelection(source, new ModelLayerSelection());

        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal("same", animation.Name);
        Assert.Equal(2, animation.Channels.Count);
        AssertMorph(animation, graph, true, 1);
        var clips =
            JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!.AsArray();
        Assert.Equal(2, clips.Count);
        Assert.Equal(0, clips[0]!["sourceAnimation"]!.GetValue<int>());
        Assert.Null(clips[0]!["outputAnimation"]);
        Assert.Equal("hidden event", clips[0]!["events"]![0]!["text"]!.GetValue<string>());
        Assert.Equal(1, clips[1]!["sourceAnimation"]!.GetValue<int>());
        Assert.Equal(0, clips[1]!["outputAnimation"]!.GetValue<int>());
        Assert.Equal("selected event", clips[1]!["events"]![0]!["text"]!.GetValue<string>());
        AssertOmission(result.Fidelity, 0, "skins/1");
        Assert.Same(hidden, source.Animations[0]);
        Assert.Same(retained, source.Animations[1]);
        Assert.Single(hidden.MorphTracks);
        Assert.Single(retained.MorphTargetTracks);
    }

    /// <summary>
    ///     Pointer-only playback after an omitted clip preserves source indices and does not consume the later geometry
    ///     clip.
    /// </summary>
    /// <param name="includeMaterial">Whether the retained pointer clip mixes material alpha with node visibility.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HiddenOnlyClipPreservesPointerAndGeometryClipIndices(bool includeMaterial)
    {
        var hidden = new SceneAnimation("same", [VectorTrack(2)], events: [new SceneAnimationEvent(1, "hidden")]);
        var visibility = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 1),
            new SceneCurve(1, [0, 0.5f, 2], [1, 0, 1], SceneInterpolation.Step));
        var alpha = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
            new SceneCurve(1, [0, 2], [0.25f, 0.75f]));
        var pointers = new SceneAnimation("same", [],
            propertyTracks: includeMaterial ? [visibility, alpha] : [visibility],
            events: [new SceneAnimationEvent(1, "pointers")]);
        var geometry = new SceneAnimation("same", [VectorTrack(1)], transformTracks: [Translation()],
            events: [new SceneAnimationEvent(1, "geometry")]);
        var source = Fixture(false, animations: [hidden, pointers, geometry], withMaterial: includeMaterial);
        var (graph, _, result) = await ExportSelection(source, new ModelLayerSelection());
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.Equal(includeMaterial ? 2 : 1, graph.LogicalAnimations[0].Channels.Count);
        Assert.Equal(2, graph.LogicalAnimations[1].Channels.Count);
        AssertMorph(graph.LogicalAnimations[1], graph, false, 1);
        Assert.NotNull(graph.LogicalAnimations[1].FindTranslationChannel(graph.LogicalNodes[0]));
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        var visibilitySampler = PointerSampler(json, 0, "/nodes/1/extensions/KHR_node_visibility/visible");
        Assert.Equal("STEP", visibilitySampler["interpolation"]!.GetValue<string>());
        Assert.Equal(new[] { 0, 0.5f, 2 },
            graph.LogicalAccessors[visibilitySampler["input"]!.GetValue<int>()].AsScalarArray());
        Assert.Equal(new uint[] { 1, 0, 1 },
            graph.LogicalAccessors[visibilitySampler["output"]!.GetValue<int>()].AsIndexArray());
        if (includeMaterial)
        {
            var alphaSampler = PointerSampler(json, 0, "/materials/0/pbrMetallicRoughness/baseColorFactor");
            Assert.Equal("LINEAR", alphaSampler["interpolation"]?.GetValue<string>() ?? "LINEAR");
            Assert.Equal(new float[] { 0, 2 },
                graph.LogicalAccessors[alphaSampler["input"]!.GetValue<int>()].AsScalarArray());
            Assert.Equal(new[] { new Vector4(1, 1, 1, 0.25f), new Vector4(1, 1, 1, 0.75f) },
                graph.LogicalAccessors[alphaSampler["output"]!.GetValue<int>()].AsVector4Array());
        }

        var clips = json["extras"]!["multitoolAnimationMetadata"]!["clips"]!.AsArray();
        Assert.Equal(3, clips.Count);
        for (var index = 0; index < clips.Count; index++)
        {
            Assert.Equal(index, clips[index]!["sourceAnimation"]!.GetValue<int>());
        }

        Assert.Null(clips[0]!["outputAnimation"]);
        Assert.Equal(0, clips[1]!["outputAnimation"]!.GetValue<int>());
        Assert.Equal(1, clips[2]!["outputAnimation"]!.GetValue<int>());
        Assert.Equal(["hidden", "pointers", "geometry"],
            clips.Select(clip => clip!["events"]![0]!["text"]!.GetValue<string>()));
        AssertOmission(result.Fidelity, 0, "skins/1");
        Assert.Same(hidden, source.Animations[0]);
        Assert.Same(pointers, source.Animations[1]);
        Assert.Same(geometry, source.Animations[2]);
        Assert.Same(visibility, pointers.PropertyTracks[0]);
        Assert.Single(hidden.MorphTracks);
    }

    /// <summary>All-mode morph alternatives remain separate hierarchies with exact channels in one original clip.</summary>
    [Fact]
    public async Task AllInternalHierarchyVariantsRetainIndependentMorphChannels()
    {
        var source = Fixture(false, internalChoices: true);
        var (graph, plan, _) = await ExportSelection(source,
            new ModelLayerSelection(ModelLayerSelectionMode.All));

        Assert.True(plan.IsSupported);
        Assert.Equal(3, graph.LogicalScenes.Count);
        var animation = Assert.Single(graph.LogicalAnimations);
        for (var scene = 0; scene < graph.LogicalScenes.Count; scene++)
        {
            var wrapper = Assert.Single(graph.LogicalScenes[scene].VisualChildren);
            var root = Assert.Single(wrapper.VisualChildren);
            var child = Assert.Single(root.VisualChildren);
            var sampler = animation.FindMorphChannel(child).GetMorphSampler();
            AssertWeights(sampler, 1, scene == 2 ? [0d, -0.25d] : [0.5d, 0.5d]);
            Assert.NotNull(animation.FindTranslationChannel(root));
        }

        Assert.Equal([1, 2], source.Nodes[0].Children);
        Assert.Equal(2, source.Animations[0].MorphTracks.Count);
    }

    /// <summary>
    ///     An unselected exclusive ancestor loses only its mesh and morph while retaining its child and transform
    ///     channel.
    /// </summary>
    [Fact]
    public async Task UnselectedExclusiveAncestorPreservesSelectedDescendantAndTransform()
    {
        var ancestorTranslation =
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 2, 0, 0]);
        var clip = new SceneAnimation("same", [VectorTrack(1), VectorTrack(2)],
            transformTracks: [Translation(), ancestorTranslation]);
        var source = Fixture(false, animations: [clip], ancestorChoice: true);
        var (graph, _, result) =
            await ExportSelection(source, new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["skins/1"]));
        var animation = Assert.Single(graph.LogicalAnimations);

        Assert.Equal([0, 1], SourceRoots(graph, 0));
        Assert.Null(graph.LogicalNodes[1].Mesh);
        Assert.NotNull(graph.LogicalNodes[2].Mesh);
        Assert.Same(graph.LogicalNodes[2], Assert.Single(graph.LogicalNodes[1].VisualChildren));
        Assert.Same(graph.LogicalNodes[1], graph.LogicalNodes[2].VisualParent);
        Assert.Equal(3, animation.Channels.Count);
        Assert.Null(animation.FindMorphChannel(graph.LogicalNodes[1]));
        AssertMorph(animation, graph, false, 2);
        var keys = animation.FindTranslationChannel(graph.LogicalNodes[1]).GetTranslationSampler().GetLinearKeys()
            .ToArray();
        Assert.Equal(new float[] { 0, 2 }, keys.Select(key => key.Key));
        Assert.Equal(new[] { Vector3.Zero, new Vector3(2, 0, 0) }, keys.Select(key => key.Value));
        AssertOmission(result.Fidelity, 0, "skins/0");
        Assert.Same(clip, source.Animations[0]);
        Assert.Equal(2, clip.MorphTracks.Count);
        Assert.Same(ancestorTranslation, clip.TransformTracks[1]);
        Assert.Equal(0, source.Nodes[1].MeshIndex);
        Assert.Equal([2], source.Nodes[1].Children);
    }

    /// <summary>Asserts exact-channel identity, independent source values and an unrelated serialized translation channel.</summary>
    /// <param name="graph">The parsed output GLB.</param>
    /// <param name="scalar">Whether source weights were supplied independently.</param>
    /// <param name="selected">The selected original node index.</param>
    /// <param name="omitted">The omitted original node index.</param>
    private static void AssertSelectedChannels(ModelRoot graph, bool scalar, int selected, int omitted)
    {
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(2, animation.Channels.Count);
        Assert.Null(animation.FindMorphChannel(graph.LogicalNodes[omitted]));
        AssertMorph(animation, graph, scalar, selected);
        var translation = animation.FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler()
            .GetLinearKeys().ToArray();
        Assert.Equal(new float[] { 0, 2 }, translation.Select(key => key.Key));
        Assert.Equal(new[] { Vector3.Zero, new Vector3(4, 6, 8) }, translation.Select(key => key.Value));
    }

    /// <summary>
    ///     Samples serialized accessors at endpoints and the midpoint without reusing writer lowering or curve
    ///     evaluation.
    /// </summary>
    /// <param name="animation">The serialized clip.</param>
    /// <param name="graph">The parsed output node domain.</param>
    /// <param name="scalar">Whether the first target should retain its authored default.</param>
    /// <param name="node">The selected exact source node.</param>
    private static void AssertMorph(Animation animation, ModelRoot graph, bool scalar, int node)
    {
        var sampler = animation.FindMorphChannel(graph.LogicalNodes[node]).GetMorphSampler();
        Assert.Equal(AnimationInterpolationMode.LINEAR, sampler.InterpolationMode);
        foreach (var time in new float[] { 0, 1, 2 })
        {
            var first = scalar ? 0.125 : node == 1 ? time / 2d : 2 - 2 * time;
            var second = node == 1 ? 0.25 + time / 4d : -1 + 0.75 * time;
            AssertWeights(sampler, time, [first, second]);
        }
    }

    /// <summary>Requires a dropped animation row with a source clip identity and the exact omitted layer identity.</summary>
    /// <param name="report">The planned or resolved export report.</param>
    /// <param name="clip">The original clip index, independent of duplicate names.</param>
    /// <param name="layer">The exact omitted layer ID.</param>
    private static void AssertOmission(ModelFidelityReport report, int clip, string layer)
    {
        var row = Assert.Single(report.Rows, row =>
            row.Target == new SceneElementRef(SceneElementKind.Animation, clip) &&
            row.Outcome == ModelFidelityOutcome.Dropped);
        Assert.Equal("draw.exclusive-layer-morph-omitted", row.ReasonCode);
        Assert.Contains(layer, row.Description, StringComparison.Ordinal);
    }

    /// <summary>Reads selected source root indices below the writer's mandatory coordinate wrappers.</summary>
    /// <param name="graph">The parsed GLB graph.</param>
    /// <param name="scene">The exact output scene index.</param>
    /// <returns>Original source root indices in the serialized scene order.</returns>
    private static int[] SourceRoots(ModelRoot graph, int scene)
    {
        return graph.LogicalScenes[scene].VisualChildren
            .Select(wrapper => Assert.Single(wrapper.VisualChildren).LogicalIndex).ToArray();
    }

    /// <summary>Resolves a pointer channel through the serialized animation and sampler indices.</summary>
    /// <param name="json">The independently parsed output JSON.</param>
    /// <param name="animation">The compact output animation ordinal.</param>
    /// <param name="pointer">The exact expected property identity.</param>
    /// <returns>The serialized sampler whose accessors contain the actual binary keys.</returns>
    private static JsonNode PointerSampler(JsonNode json, int animation, string pointer)
    {
        var clip = json["animations"]![animation]!;
        var channel = Assert.Single(clip["channels"]!.AsArray(), channel =>
            channel!["target"]!["extensions"]?["KHR_animation_pointer"]?["pointer"]?.GetValue<string>() == pointer)!;
        Assert.Equal("pointer", channel["target"]!["path"]!.GetValue<string>());
        Assert.Null(channel["target"]!["node"]);
        return clip["samplers"]![channel["sampler"]!.GetValue<int>()]!;
    }

    /// <summary>Checks retained source objects and track payloads after export so another writer sees the original animation.</summary>
    /// <param name="source">The original shared document.</param>
    /// <param name="animation">The clip object captured before export.</param>
    /// <param name="scalar">Whether the clip uses per-target channels.</param>
    private static void AssertOriginal(ModelDocument source, SceneAnimation animation, bool scalar)
    {
        Assert.Same(animation, source.Animations[0]);
        Assert.Equal([0, 1, 2], source.Scenes[0].RootNodeIndices);
        Assert.All(source.Nodes, node => Assert.Equal(0, node.MeshIndex));
        Assert.Equal(2, source.LayerSets.Count);
        Assert.True(source.LayerSets[0].DefaultOn);
        Assert.False(source.LayerSets[1].DefaultOn);
        if (scalar)
        {
            Assert.Equal(2, animation.MorphTargetTracks.Count);
            Assert.Equal([1, 2], animation.MorphTargetTracks.Select(track => track.NodeIndex));
            Assert.Equal(new[] { -1, 0.5f }, animation.MorphTargetTracks[1].Weight.Values);
        }
        else
        {
            Assert.Equal(2, animation.MorphTracks.Count);
            Assert.Equal([1, 2], animation.MorphTracks.Select(track => track.NodeIndex));
            Assert.Equal(new[] { 2, -1, -2, 0.5f }, animation.MorphTracks[1].Weights);
        }

        Assert.Single(animation.TransformTracks);
    }

    /// <summary>
    ///     Publishes through the registered model writer path, loads the actual GLB and removes only its owned temporary
    ///     files.
    /// </summary>
    /// <param name="source">The unchanged source document.</param>
    /// <param name="selection">The static layer policy to exercise.</param>
    /// <returns>The independently parsed file and both source-bound plan and resolved report.</returns>
    private static async Task<(ModelRoot Graph, ModelGlbPlan Plan, ModelWriteResult Result)> ExportSelection(
        ModelDocument source, ModelLayerSelection selection)
    {
        var writer = new ModelGlbWriter();
        var plan = await PlanSelection(writer, source, selection);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-exclusive-morph-").FullName;
        try
        {
            var path = Path.Combine(directory, "choices.glb");
            var result =
                await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            return (ModelRoot.Load(path), plan, result);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Admits the exact requested selection through normal writer preflight and planning.</summary>
    /// <param name="writer">The owner that will publish the plan.</param>
    /// <param name="source">The immutable input document.</param>
    /// <param name="selection">The static layer policy.</param>
    /// <returns>The source-bound GLB plan.</returns>
    private static async Task<ModelGlbPlan> PlanSelection(ModelGlbWriter writer, ModelDocument source,
        ModelLayerSelection selection)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(layers: selection),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates two distinct animated alternatives sharing geometry and duplicate display labels.</summary>
    /// <param name="scalar">Whether the default clip uses independent scalar weights.</param>
    /// <param name="suppression">An independent suppression reason, or null for exclusive selection alone.</param>
    /// <param name="overlap">Whether another default-on layer retains the disabled alternative.</param>
    /// <param name="internalChoices">Whether both alternatives share a root whose child edges differ in All mode.</param>
    /// <param name="animations">Optional source clips used to check source/output ordinal correspondence.</param>
    /// <param name="withMaterial">Whether source geometry retains a blended material for property animation.</param>
    /// <param name="ancestorChoice">Whether the disabled choice is retained as the enabled choice's transform parent.</param>
    /// <returns>A complete source with authored unit and basis declarations.</returns>
    private static ModelDocument Fixture(bool scalar, string? suppression = null, bool overlap = false,
        bool internalChoices = false, SceneAnimation[]? animations = null, bool withMaterial = false,
        bool ancestorChoice = false)
    {
        var transform = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneNode[] nodes =
        [
            new("same", transform, internalChoices ? [1, 2] : null, 0, morphWeights: [0.125f, 0.375f]),
            new("same", transform, ancestorChoice ? [2] : null, 0, morphWeights: [0.125f, 0.375f]),
            new("same", transform, meshIndex: suppression == "purpose" ? 1 : 0, morphWeights: [0.125f, 0.375f])
                { Role = suppression == "role" ? SceneNodeRole.NoDraw : null }
        ];
        SceneLayerSet[] layers =
        [
            new("skins/0", "same", [1], true, "fixture.skin", suppression == "nonexclusive" ? null : "skins"),
            new("skins/1", "same", [2], false, "fixture.skin", suppression == "nonexclusive" ? null : "skins"),
            .. overlap ? new SceneLayerSet[] { new("visible", "same", [2], true, "fixture.overlay") } : []
        ];
        int[] roots = internalChoices ? [0] : suppression == "disconnected" || ancestorChoice ? [0, 1] : [0, 1, 2];
        animations ??=
        [
            new SceneAnimation("same", scalar ? [] : [VectorTrack(1), VectorTrack(2)],
                transformTracks: [Translation()], morphTargetTracks: scalar ? [TargetTrack(1), TargetTrack(2)] : [])
        ];
        return new ModelDocument("synthetic", "exclusive morphs", [new SceneDefinition("scene", roots)], nodes,
            [
                new SceneMesh("same", [Primitive(material: withMaterial ? 0 : null)]),
                new SceneMesh("same", [Primitive(ScenePrimitivePurpose.Collision)])
            ],
            withMaterial ? [new SceneMaterial("same", Vector4.One, alphaMode: SceneAlphaMode.Blend)] : [],
            animations: animations,
            layerSets: layers, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Creates exact two-target geometry with an optional non-render purpose.</summary>
    /// <param name="purpose">The original purpose; it is never inferred from a layer selection.</param>
    /// <param name="material">The optional material used by property animation.</param>
    /// <returns>A complete triangle whose morph target domains match the source tracks.</returns>
    private static ScenePrimitive Primitive(ScenePrimitivePurpose purpose = ScenePrimitivePurpose.Render,
        int? material = null)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], material, morphTargets:
            [
                new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero]),
                new SceneMorphTarget("same", [Vector3.Zero, Vector3.UnitZ, Vector3.Zero])
            ]) { Purpose = purpose };
    }

    /// <summary>Creates differing complete-vector motion so accidental target redirection changes output values.</summary>
    /// <param name="node">The exact alternative's source node.</param>
    /// <returns>A linear two-target source track.</returns>
    private static SceneMorphTrack VectorTrack(int node)
    {
        return new SceneMorphTrack(node, 2, [0, 2],
            node == 1 ? [0, 0.25f, 1, 0.75f] : [2, -1, -2, 0.5f]);
    }

    /// <summary>Creates an independently keyed target while leaving target zero at its authored node default.</summary>
    /// <param name="node">The exact alternative's source node.</param>
    /// <returns>A scalar source track targeting ordinal one.</returns>
    private static SceneMorphTargetTrack TargetTrack(int node)
    {
        return new SceneMorphTargetTrack(node, 1,
            new SceneCurve(1, [0, 2], node == 1 ? [0.25f, 0.75f] : [-1, 0.5f]));
    }

    /// <summary>Creates an unrelated base translation that must survive morph selection unchanged.</summary>
    /// <returns>A linear source channel with exact endpoint vectors.</returns>
    private static SceneTransformTrack Translation()
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 4, 6, 8]);
    }
}
