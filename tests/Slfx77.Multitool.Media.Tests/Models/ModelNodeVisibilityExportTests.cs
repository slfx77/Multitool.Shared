// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks node-visibility animation through KHR_node_visibility and KHR_animation_pointer in real GLB files.</summary>
public sealed class ModelNodeVisibilityExportTests
{
    private const string VisibilityPointer = "/nodes/0/extensions/KHR_node_visibility/visible";
    private const string BaseColorPointer = "/materials/0/pbrMetallicRoughness/baseColorFactor";

    /// <summary>Static hidden rest survives all writer lowering without removing the source subtree.</summary>
    [Fact]
    public async Task HiddenRestWritesAnOptionalVisibilityExtensionWithoutAnimation()
    {
        var source = Document([], false);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "node.visibility-extension");
        var graph = await Export(source);
        Assert.Equal(3, graph.LogicalNodes.Count); // Two source nodes plus the writer's root transform.
        Assert.Same(graph.LogicalNodes[0], graph.LogicalNodes[1].VisualParent);
        Assert.True(graph.LogicalNodes[0].TryGetVisibility(out var visible));
        Assert.False(visible);
        Assert.False(graph.LogicalNodes[1].TryGetVisibility(out _));
        Assert.Empty(graph.LogicalAnimations);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        Assert.Contains("KHR_node_visibility", Names(json["extensionsUsed"]));
        Assert.DoesNotContain("KHR_node_visibility", Names(json["extensionsRequired"]));
    }

    /// <summary>Adding a visibility pointer does not replace hidden source rest with the schema's visible default.</summary>
    [Fact]
    public async Task VisibilityAnimationPreservesHiddenRest()
    {
        var source = Document([
            new SceneAnimation("toggle", [], propertyTracks:
                [Visibility(new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))])
        ], false);
        var graph = await Export(source);
        Assert.True(graph.LogicalNodes[0].TryGetVisibility(out var visible));
        Assert.False(visible);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        var sampler = PointerSampler(json, 0, VisibilityPointer);
        CompareWithEvaluator(source, graph, sampler, [0, .5f, 1, 0]);
        Assert.False(source.Nodes[0].Visible);
    }

    /// <summary>
    ///     A visibility clip writes the node extension at rest and a STEP pointer channel of unsigned bytes 0 and 1
    ///     that plays back as the Core evaluator's visibility.
    /// </summary>
    [Fact]
    public async Task VisibilityWritesTheExtensionAndABinaryStepPointer()
    {
        var curve = new SceneCurve(1, [0, .5f, 1.5f], [1, 0, 1], SceneInterpolation.Step);
        var source = Document([new SceneAnimation("visibility", [], propertyTracks: [Visibility(curve)])]);
        var plan = await Plan(new ModelGlbWriter(), source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var pointerRow = Assert.Single(plan.Fidelity.Rows,
            row => row.FeatureId == "animation/property-targets/0/NodeVisibility/-1");
        Assert.Equal(ModelFidelityOutcome.Converted, pointerRow.Outcome);
        Assert.Equal("animation.node-visibility-pointer", pointerRow.ReasonCode);
        var viewerRow = Assert.Single(plan.Fidelity.Rows,
            row => row.FeatureId == "animation/property-targets/0/NodeVisibility/-1/viewer-support");
        Assert.Equal("animation.node-visibility-viewer-support", viewerRow.ReasonCode);
        Assert.Contains("always visible", viewerRow.Description, StringComparison.Ordinal);

        var graph = await Export(source);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        var used = Names(json["extensionsUsed"]);
        var required = Names(json["extensionsRequired"]);
        Assert.Contains("KHR_node_visibility", used);
        Assert.Contains("KHR_animation_pointer", used);
        Assert.DoesNotContain("KHR_node_visibility", required);
        Assert.Contains("KHR_animation_pointer", required);
        var extension = json["nodes"]![0]!["extensions"]!["KHR_node_visibility"]!.AsObject();
        Assert.True(extension["visible"] is null || extension["visible"]!.GetValue<bool>(),
            "The rest value must be visible.");
        Assert.Null(json["nodes"]![1]!["extensions"]?["KHR_node_visibility"]);
        Assert.True(graph.LogicalNodes[0].TryGetVisibility(out var rest));
        Assert.True(rest);
        Assert.False(graph.LogicalNodes[1].TryGetVisibility(out _));

        var sampler = PointerSampler(json, 0, VisibilityPointer);
        Assert.Equal("STEP", sampler["interpolation"]!.GetValue<string>());
        var output = json["accessors"]![sampler["output"]!.GetValue<int>()]!;
        Assert.Equal(5121, output["componentType"]!.GetValue<int>());
        Assert.Equal("SCALAR", output["type"]!.GetValue<string>());
        Assert.NotEqual(true, output["normalized"]?.GetValue<bool>());
        Assert.Equal(new[] { 0, .5f, 1.5f }, Times(graph, sampler));
        Assert.Equal(new uint[] { 1, 0, 1 }, Values(graph, sampler));
        CompareWithEvaluator(source, graph, sampler, [0, .25f, .4999f, .5f, 1, 1.4999f, 1.5f, 2.5f]);
        Assert.Same(curve, source.Animations[0].PropertyTracks[0].Curve);
        Assert.Equal([1f, 0, 1], curve.Values);
    }

    /// <summary>A reversing clip clock plays the visibility out and back over its two-second window, as Core samples it.</summary>
    [Fact]
    public async Task ClockedVisibilityMatchesTheEvaluatorAwayFromTransitions()
    {
        var curve = new SceneCurve(1, [0, .3f, .6f], [1, 0, 1], SceneInterpolation.Step);
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Reverse);
        var source = Document([new SceneAnimation("reversing", [], clock: clock, propertyTracks: [Visibility(curve)])]);
        var graph = await Export(source);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        var sampler = PointerSampler(json, 0, VisibilityPointer);
        Assert.Equal("STEP", sampler["interpolation"]!.GetValue<string>());
        Assert.Equal(2f, graph.LogicalAnimations[0].Duration);
        Assert.All(Values(graph, sampler), value => Assert.True(value is 0 or 1));
        // Half-sample offsets stay clear of the transitions at 0.3, 0.6, 1.4 and 1.7 seconds.
        CompareWithEvaluator(source, graph, sampler,
            Enumerable.Range(0, 64).Select(index => (index + .5f) / 32).ToArray());
        Assert.Same(clock, source.Animations[0].Clock);
    }

    /// <summary>
    ///     Control: a non-visibility property in the same clip keeps its material pointer, and a clip without
    ///     visibility writes no node extension at all.
    /// </summary>
    [Fact]
    public async Task OtherPropertiesKeepTheMaterialPointerPath()
    {
        var alpha = new SceneCurve(1, [0, 2], [.25f, .75f]);
        var mixed = Document([
            new SceneAnimation("mixed", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0), alpha),
                Visibility(new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
            ])
        ]);
        var json = JsonNode.Parse((await Export(mixed)).GetJsonPreview())!;
        Assert.Equal("LINEAR",
            PointerSampler(json, 0, BaseColorPointer)["interpolation"]?.GetValue<string>() ?? "LINEAR");
        Assert.Equal("STEP", PointerSampler(json, 0, VisibilityPointer)["interpolation"]!.GetValue<string>());
        Assert.Equal(2, json["animations"]![0]!["channels"]!.AsArray().Count);

        var alphaOnly = Document([
            new SceneAnimation("alpha", [],
                propertyTracks:
                [new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0), alpha)])
        ]);
        var control = JsonNode.Parse((await Export(alphaOnly)).GetJsonPreview())!;
        PointerSampler(control, 0, BaseColorPointer);
        Assert.DoesNotContain("KHR_node_visibility", Names(control["extensionsUsed"]));
        Assert.All(control["nodes"]!.AsArray(), node => Assert.Null(node!["extensions"]?["KHR_node_visibility"]));
    }

    /// <summary>Creates a node-visibility track on the root node, whose child is hidden with it.</summary>
    private static ScenePropertyTrack Visibility(SceneCurve curve)
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0), curve);
    }

    /// <summary>Creates a drawable parent and child that share one blended material.</summary>
    private static ModelDocument Document(SceneAnimation[] animations, bool visible = true)
    {
        var primitive = new ScenePrimitive("same",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);
        return new ModelDocument("fixture", "node visibility", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1], 0)
                    { Visible = visible },
                new SceneNode("child", new SceneTrs(Vector3.UnitX, Quaternion.Identity, Vector3.One), meshIndex: 0)
            ],
            [new SceneMesh("same", [primitive])],
            [new SceneMaterial("same", new Vector4(.5f, .5f, .5f, .5f), alphaMode: SceneAlphaMode.Blend)],
            animations: animations, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Runs the production planner with the ordinary writer environment.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Writes and reloads a real GLB, then removes its uniquely owned temporary output.</summary>
    private static async Task<ModelRoot> Export(ModelDocument source)
    {
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-node-visibility-").FullName;
        try
        {
            var path = Path.Combine(directory, "visibility.glb");
            Assert.Equal(ModelItemOutcome.Converted,
                (await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken))
                .Outcome);
            return ModelRoot.Load(path);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Lists a root extension-name array, which may be absent.</summary>
    private static string[] Names(JsonNode? array)
    {
        return array?.AsArray().Select(static node => node!.GetValue<string>()).ToArray() ?? [];
    }

    /// <summary>Finds exactly one serialized pointer channel and resolves its sampler using JSON indices.</summary>
    private static JsonNode PointerSampler(JsonNode json, int animation, string pointer)
    {
        var clip = json["animations"]![animation]!;
        var channel = Assert.Single(clip["channels"]!.AsArray(), channel =>
            channel!["target"]!["extensions"]?["KHR_animation_pointer"]?["pointer"]?.GetValue<string>() == pointer)!;
        Assert.Equal("pointer", channel["target"]!["path"]!.GetValue<string>());
        Assert.Null(channel["target"]!["node"]);
        return clip["samplers"]![channel["sampler"]!.GetValue<int>()]!;
    }

    /// <summary>Reads the input accessor's key times from the reloaded binary file.</summary>
    private static float[] Times(ModelRoot graph, JsonNode sampler)
    {
        return graph.LogicalAccessors[sampler["input"]!.GetValue<int>()].AsScalarArray().ToArray();
    }

    /// <summary>Reads the unsigned-byte output values from the reloaded binary file.</summary>
    private static uint[] Values(ModelRoot graph, JsonNode sampler)
    {
        return graph.LogicalAccessors[sampler["output"]!.GetValue<int>()].AsIndexArray().ToArray();
    }

    /// <summary>Samples the serialized STEP channel independently and compares it with Core's local node visibility.</summary>
    private static void CompareWithEvaluator(ModelDocument source, ModelRoot graph, JsonNode sampler, float[] times)
    {
        var keys = Times(graph, sampler);
        var values = Values(graph, sampler);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var time in times)
        {
            var key = 0;
            while (key + 1 < keys.Length && time >= keys[key + 1])
            {
                key++;
            }

            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            Assert.True(pose.IsNodeVisible(0) == (values[key] != 0),
                $"At {time}: Core visibility {pose.IsNodeVisible(0)}, serialized {values[key]}.");
        }
    }
}
