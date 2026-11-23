using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the GLB carrier whitelist, source identities, explicit limitations and bounded publication.</summary>
public sealed class ModelGltfCarrierTests
{
    /// <summary>
    ///     Only approved root keys survive, typed degraded state retains numeric detail, and structural extensions remain
    ///     intact.
    /// </summary>
    [Fact]
    public void ApprovedCarriersExcludeNativePayloadsAndPreserveTypedDegradedState()
    {
        var source = Source(new SceneSourceProvenance("models\\actor.nif", new string('A', 64)));
        ModelFidelityRow[] rows =
        [
            new(new SceneElementRef(SceneElementKind.Material, 1), "render/depth", ModelFidelityOutcome.Degraded,
                "depth.unsupported", "Depth comparison is unavailable."),
            new(new SceneElementRef(SceneElementKind.Material, 0), "render/depth", ModelFidelityOutcome.Exact,
                "depth.exact", "The prepared behavior agrees."),
            new(new SceneElementRef(SceneElementKind.Material, 1), "render/blend", ModelFidelityOutcome.Degraded,
                "blend.unsupported", "Blend equation is retained as metadata."),
            .. ModelGltfCarriers.Plan(source, TestContext.Current.CancellationToken)
        ];
        var graph = Graph();
        Assert.Contains("KHR_materials_unlit", graph.GetJsonPreview());

        ModelGltfCarriers.Apply(graph, source, rows, TestContext.Current.CancellationToken);

        var extras = graph.Extras!.AsObject();
        string[] expectedKeys =
        [
            "multitoolBasis", "multitoolFidelity", "multitoolLayers", "multitoolRenderState", "multitoolSource",
            "multitoolUnits"
        ];
        Assert.Equal(expectedKeys, extras.Select(pair => pair.Key).Order(StringComparer.Ordinal));
        Assert.Equal("models/actor.nif", extras["multitoolSource"]!["relativePath"]!.GetValue<string>());
        Assert.Equal(new string('a', 64), extras["multitoolSource"]!["sha256"]!.GetValue<string>());
        Assert.Equal("ReaderSupplied", extras["multitoolFidelity"]!["sourceProvenance"]!.GetValue<string>());
        Assert.Equal(.01, extras["multitoolUnits"]!["metersPerUnit"]!.GetValue<double>());
        Assert.Equal("Authored", extras["multitoolUnits"]!["provenance"]!.GetValue<string>());
        Assert.Equal("SourceDeclarations", extras["multitoolLayers"]!["scope"]!.GetValue<string>());
        int[] expectedMembers = [0, 0];
        Assert.Equal(expectedMembers,
            extras["multitoolLayers"]!["layers"]![0]!["sourceNodeIndices"]!.AsArray()
                .Select(value => value!.GetValue<int>()));
        var retained = Assert.Single(extras["multitoolRenderState"]!.AsArray())!;
        Assert.Equal(1, retained["target"]!["index"]!.GetValue<int>());
        Assert.Equal("Material", retained["target"]!["kind"]!.GetValue<string>());
        Assert.Equal(-2,
            retained["state"]!["blend"]!["colorEquation"]!["sourceFactor"]!["constant"]![0]!.GetValue<float>());
        Assert.Equal(.25, retained["state"]!["alphaTest"]!["reference"]!.GetValue<double>());
        Assert.Equal(17UL, retained["state"]!["alphaTest"]!["rawReference"]!.GetValue<ulong>());
        Assert.Equal(uint.MaxValue, retained["state"]!["stencil"]!["test"]!["writeMask"]!.GetValue<uint>());
        Assert.Equal(.9984, retained["state"]!["viewDepthOffset"]!["perspectiveScale"]!.GetValue<double>());
        Assert.Equal(-.0016, retained["state"]!["viewDepthOffset"]!["perspectiveOffset"]!.GetValue<double>());
        Assert.Equal(-.00008, retained["state"]!["viewDepthOffset"]!["orthographicOffset"]!.GetValue<double>());
        var json = graph.GetJsonPreview();
        Assert.Contains("KHR_materials_unlit", json);
        Assert.DoesNotContain("native-payload-marker", json);
        Assert.DoesNotContain("opaque-source-identity", json);
        Assert.DoesNotContain("unapprovedRoot", json);
        Assert.Contains("native-payload-marker", source.NativeStates[0].PayloadJson);

        var reordered = Graph();
        ModelGltfCarriers.Apply(reordered, source, rows.Reverse().ToArray(), TestContext.Current.CancellationToken);
        Assert.Equal(extras.ToJsonString(), reordered.Extras!.ToJsonString());
    }

    /// <summary>
    ///     Absent typed provenance remains Unknown; an opaque path-looking source identity cannot supply a digest or
    ///     path.
    /// </summary>
    [Fact]
    public void MissingProvenanceAndPendingWorkRemainExplicit()
    {
        var source = Source();
        var plan = ModelGltfCarriers.Plan(source, TestContext.Current.CancellationToken);
        var missing = Assert.Single(plan);
        Assert.Equal(ModelFidelityOutcome.Degraded, missing.Outcome);
        Assert.Equal(ModelGltfCarriers.SourceProvenanceFeatureId, missing.FeatureId);
        Assert.Equal(new SceneElementRef(SceneElementKind.Document), missing.Target);
        var graph = Graph();
        ModelFidelityRow[] rows =
        [
            .. plan,
            new(new SceneElementRef(SceneElementKind.Material, 1), "layers/1/sample", null, "sample.pending",
                "Pixel evaluation is pending.",
                new ModelFidelityBounds("linear color", "component", .01))
        ];

        ModelGltfCarriers.Apply(graph, source, rows, TestContext.Current.CancellationToken);

        Assert.Null(graph.Extras!["multitoolSource"]);
        Assert.Equal("Unknown", graph.Extras["multitoolFidelity"]!["sourceProvenance"]!.GetValue<string>());
        var pending = Assert.Single(graph.Extras["multitoolFidelity"]!["rows"]!.AsArray(),
            value => value!["featureId"]!.GetValue<string>() == "layers/1/sample")!;
        Assert.Equal("Pending", pending["outcome"]!.GetValue<string>());
        Assert.Equal(1, pending["target"]!["index"]!.GetValue<int>());
        Assert.Null(pending["bounds"]!["observedError"]);
        Assert.Empty(graph.Extras["multitoolRenderState"]!.AsArray());
        Assert.DoesNotContain("opaque-source-identity", graph.Extras.ToJsonString());
    }

    /// <summary>Oversized metadata is rejected before replacing the graph instead of truncating evidence.</summary>
    [Fact]
    public void OversizedMetadataPreservesExistingRootExtras()
    {
        var source = Source(evidence: new string('x', ModelGltfCarriers.MaximumMetadataBytes / 6 + 1));
        var graph = Graph();
        var before = graph.Extras!.ToJsonString();

        Assert.Throws<NotSupportedException>(() =>
            ModelGltfCarriers.Apply(graph, source, [], TestContext.Current.CancellationToken));

        Assert.Equal(before, graph.Extras!.ToJsonString());
    }

    /// <summary>Cancellation does not mutate graph extras or disguise itself as successful metadata preparation.</summary>
    [Fact]
    public void CanceledPreparationPreservesExistingRootExtras()
    {
        var source = Source();
        var graph = Graph();
        var before = graph.Extras!.ToJsonString();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => ModelGltfCarriers.Plan(source, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfCarriers.Apply(graph, source, [], cancellation.Token));

        Assert.Equal(before, graph.Extras!.ToJsonString());
    }

    /// <summary>Duplicate feature identities and out-of-domain material indices fail before publishing misleading carriers.</summary>
    [Fact]
    public void InvalidFidelityTargetsAndDuplicateKeysPreserveExistingRootExtras()
    {
        var source = Source();
        var graph = Graph();
        var before = graph.Extras!.ToJsonString();
        var missing = new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, 2), "state",
            ModelFidelityOutcome.Degraded, "test.missing", "The index is outside the source.");
        var duplicate = new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, 1), "state",
            ModelFidelityOutcome.Degraded, "test.duplicate", "Duplicate indexed feature.");

        Assert.Throws<ArgumentException>(() =>
            ModelGltfCarriers.Apply(graph, source, [missing], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            ModelGltfCarriers.Apply(graph, source, [duplicate, duplicate], TestContext.Current.CancellationToken));

        Assert.Equal(before, graph.Extras!.ToJsonString());
    }

    /// <summary>
    ///     Explicit and all-layer outputs carry exact scene/layer correspondence, and a foreign source plan cannot
    ///     replace it.
    /// </summary>
    [Fact]
    public void LayerSelectionCarriesActualSceneMappingAndRejectsForeignPlans()
    {
        var source = Source();
        foreach (var mode in new[] { ModelLayerSelectionMode.Explicit, ModelLayerSelectionMode.All })
        {
            var selection =
                new ModelLayerSelection(mode, mode == ModelLayerSelectionMode.Explicit ? ["costume/0"] : null);
            var plan = ModelGltfLayers.Plan(source, selection, TestContext.Current.CancellationToken);
            Assert.True(plan.IsSupported);
            var graph = Graph();
            for (var index = 0; index < plan.Scenes.Count; index++)
            {
                graph.UseScene(index);
            }

            ModelGltfCarriers.Apply(graph, source, plan.Fidelity, plan, TestContext.Current.CancellationToken);

            var layers = graph.Extras!["multitoolLayers"]!;
            Assert.Single(layers["layers"]!.AsArray());
            var output = layers["outputSelection"]!;
            Assert.Equal(mode.ToString(), output["mode"]!.GetValue<string>());
            Assert.Equal(selection.Ids, output["ids"]!.AsArray().Select(value => value!.GetValue<string>()));
            var scenes = output["scenes"]!.AsArray();
            Assert.Equal(plan.Scenes.Count, scenes.Count);
            for (var index = 0; index < scenes.Count; index++)
            {
                var actual = scenes[index]!;
                var expected = plan.Scenes[index];
                Assert.Equal(index, actual["outputSceneIndex"]!.GetValue<int>());
                Assert.Equal(0, actual["sourceSceneIndex"]!.GetValue<int>());
                Assert.Equal(expected.LayerId, actual["layerId"]?.GetValue<string>());
                Assert.Equal(expected.SelectedLayerIds,
                    actual["selectedLayerIds"]!.AsArray().Select(value => value!.GetValue<string>()));
                Assert.Equal(expected.RootNodeIndices,
                    actual["sourceRootNodeIndices"]!.AsArray().Select(value => value!.GetValue<int>()));
            }

            if (mode == ModelLayerSelectionMode.All)
            {
                Assert.Empty(scenes[0]!["selectedLayerIds"]!.AsArray());
                Assert.Empty(scenes[0]!["sourceRootNodeIndices"]!.AsArray());
                Assert.Equal("costume/0", scenes[1]!["layerId"]!.GetValue<string>());
                Assert.Equal(0, Assert.Single(scenes[1]!["sourceRootNodeIndices"]!.AsArray())!.GetValue<int>());
            }

            var before = graph.Extras.ToJsonString();
            var foreign = ModelGltfLayers.Plan(Source(), selection, TestContext.Current.CancellationToken);
            Assert.Throws<ArgumentException>(() =>
                ModelGltfCarriers.Apply(graph, source, [], foreign, TestContext.Current.CancellationToken));
            Assert.Equal(before, graph.Extras!.ToJsonString());
        }
    }

    /// <summary>Creates a graph with a real structural material extension and deliberately unapproved root extras.</summary>
    /// <returns>A small independent graph whose existing extension must survive carrier replacement.</returns>
    private static ModelRoot Graph()
    {
        var graph = ModelRoot.CreateModel();
        graph.CreateMaterial("existing").InitializeUnlit();
        graph.Extras = new JsonObject { ["unapprovedRoot"] = "native-payload-marker" };
        return graph;
    }

    /// <summary>Creates duplicate-labeled material identities and source-only native data that carriers must not copy.</summary>
    /// <param name="provenance">Optional explicitly supplied original-input path and digest.</param>
    /// <param name="evidence">Unit evidence used to exercise the bounded metadata reservation.</param>
    /// <returns>A small original document, with typed blend, stencil and alpha declarations.</returns>
    private static ModelDocument Source(SceneSourceProvenance? provenance = null, string evidence = "source header")
    {
        var equation = new SceneBlendEquation(new SceneBlendTerm(new Vector4(-2, 3, 4, 5), Vector4.Zero),
            SceneBlendTerm.One);
        var state = new SceneRenderState(new SceneBlendState(equation, equation),
            new SceneAlphaTest(SceneCompareFunction.Greater, .25, 17),
            stencil: new SceneStencilState(SceneStencilDrawMode.Both,
                new SceneStencilTest(SceneCompareFunction.Always, 37, 0xF0000000, uint.MaxValue)),
            viewDepthOffset: new SceneViewDepthOffset(.9984, -.0016, -.00008));
        SceneMaterial[] materials =
        [
            new("same label", Vector4.One, extrasJson: "{\"native\":\"native-payload-marker\"}")
                { RenderState = state },
            new("same label", Vector4.One, extrasJson: "{\"native\":\"native-payload-marker\"}") { RenderState = state }
        ];
        return new ModelDocument("fixture", "carrier fixture", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [], materials,
            sourceIdentity: "opaque-source-identity/models/fake.nif:sha256=not-a-digest",
            extrasJson: "{\"native\":\"native-payload-marker\"}",
            units: new SceneUnits(.01, SceneValueProvenance.Authored, evidence),
            nativeStates:
            [
                new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "fixture.native", 1,
                    "{\"native\":\"native-payload-marker\"}", rawBytes: new byte[] { 1, 2, 3, 4 })
            ],
            layerSets: [new SceneLayerSet("costume/0", "same label", [0, 0], false, "adapter.group")])
        {
            SourceProvenance = provenance
        };
    }
}
