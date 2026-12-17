// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks source-world scalar retention, explicit unlowered cases and shared GLB evidence storage.</summary>
public sealed class ModelGltfBillboardSourceScaleTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-billboard-source-scale-").FullName;

    /// <summary>Removes only this test fixture's generated temporary directory.</summary>
    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    /// <summary>Actual GLB output retains the reader's scalar without inferring it from the identical rest matrix.</summary>
    /// <param name="scale">The independent source-world scalar.</param>
    /// <param name="outcome">The expected classification.</param>
    /// <param name="reason">The stable retention or unlowered-behavior reason.</param>
    [Theory]
    [InlineData(2.5, ModelFidelityOutcome.Metadata, "billboard.source-scale-retained")]
    [InlineData(-2.5, ModelFidelityOutcome.Degraded, "billboard.source-scale-negative-unlowered")]
    [InlineData(0, ModelFidelityOutcome.Degraded, "billboard.source-scale-zero-unlowered")]
    public async Task PublishedScaleIsIndependentFromTheRestMatrix(double scale, ModelFidelityOutcome outcome,
        string reason)
    {
        const string evidence = "  source scalar\r\nκ \t";
        var document =
            Document([new SceneBillboardSourceScale(scale, SceneValueProvenance.ReverseEngineered, evidence)]);
        var (graph, result) = await WriteAsync(document, "scale.glb");
        var row = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "billboard/source-scale");
        Assert.Equal(outcome, row.Outcome);
        Assert.Equal(reason, row.ReasonCode);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 0), row.Target);
        if (scale > 0)
        {
            Assert.Null(row.Bounds);
        }
        else if (scale < 0)
        {
            Assert.Equal("degrees", row.Bounds!.Unit);
            Assert.Equal(180, row.Bounds.ObservedError);
            Assert.Contains("not a rendered measurement", row.Description, StringComparison.Ordinal);
        }
        else
        {
            Assert.NotNull(row.Bounds);
            Assert.Null(row.Bounds.ObservedError);
            Assert.False(row.Bounds.IsWithinLimit);
            Assert.Contains("no finite engine-error bound", row.Description, StringComparison.Ordinal);
        }

        var carrier = Carrier(graph);
        var stored = carrier["nodes"]![0]!["source"]!["sourceScale"]!;
        Assert.Equal(scale, stored["restWorldScale"]!.GetValue<double>());
        Assert.Equal("ReverseEngineered", stored["provenance"]!.GetValue<string>());
        Assert.Equal(evidence, stored["evidence"]!.GetValue<string>());
        Assert.Null(stored["evidenceRef"]);
        Assert.Equal(Matrix4x4.Identity, document.Nodes[0].LocalTransform);
        Assert.Equal(1, graph.LogicalMeshes.Count);
    }

    /// <summary>The published GLB preserves negative zero as source data while reporting its unbounded engine behavior.</summary>
    [Fact]
    public async Task SignedZeroRoundTripsWithoutInventingAZeroErrorBound()
    {
        var negativeZero = BitConverter.Int64BitsToDouble(long.MinValue);
        var (graph, result) =
            await WriteAsync(Document([new SceneBillboardSourceScale(negativeZero)]), "negative-zero.glb");
        var stored = Carrier(graph)["nodes"]![0]!["source"]!["sourceScale"]!["restWorldScale"]!.GetValue<double>();
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(stored));
        var row = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "billboard/source-scale");
        Assert.Equal("billboard.source-scale-zero-unlowered", row.ReasonCode);
        Assert.Null(row.Bounds!.ObservedError);
    }

    /// <summary>Source-scale evidence shares the bounded exact-text table with facing and schedule evidence.</summary>
    [Fact]
    public async Task RepeatedSourceScaleEvidenceUsesTheExistingTable()
    {
        const int count = 80;
        var evidence = "  same source proof\r\nκ " + new string('x', 4096) + "\t";
        var scales = Enumerable.Range(0, count).Select(index =>
            new SceneBillboardSourceScale(index + 1, SceneValueProvenance.Authored, evidence)).ToArray();
        var document = Document(scales, evidence);
        var (graph, _) = await WriteAsync(document, "pooled.glb");
        var carrier = Carrier(graph);
        Assert.Equal(2, carrier["schemaVersion"]!.GetValue<int>());
        Assert.Equal(evidence, Assert.Single(carrier["evidence"]!.AsArray())!.GetValue<string>());
        for (var index = 0; index < count; index++)
        {
            var source = carrier["nodes"]![index]!["source"]!;
            Assert.Equal(0, source["facingEvidenceRef"]!.GetValue<int>());
            var scale = source["sourceScale"]!;
            Assert.Equal(index + 1, scale["restWorldScale"]!.GetValue<double>());
            Assert.Equal(0, scale["evidenceRef"]!.GetValue<int>());
            Assert.Null(scale["evidence"]);
            Assert.Equal(evidence, carrier["evidence"]![scale["evidenceRef"]!.GetValue<int>()]!.GetValue<string>());
        }

        Assert.All(document.Nodes, node => Assert.Equal(evidence, node.Billboard!.SourceScale!.Evidence));
    }

    /// <summary>Positive animated ancestry is reported separately from the retained positive rest scalar.</summary>
    [Fact]
    public async Task AnimatedSourceScaleIsAnExplicitGapWithoutDroppingTheClip()
    {
        var document = Document([new SceneBillboardSourceScale(1)], animatedParent: true);
        var (graph, result) = await WriteAsync(document, "animated.glb");
        var rest = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "billboard/source-scale");
        var animated = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "billboard/source-scale-animation");
        Assert.Equal(ModelFidelityOutcome.Metadata, rest.Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, animated.Outcome);
        Assert.Equal("billboard.source-scale-animation-unlowered", animated.ReasonCode);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 1), animated.Target);
        Assert.Null(animated.Bounds!.ObservedError);
        Assert.Single(graph.LogicalAnimations);
        Assert.Single(document.Animations);
    }

    /// <summary>Absent declarations do not acquire inferred scale metadata or fidelity rows.</summary>
    [Fact]
    public void AbsentSourceScalePreservesTheLegacyShape()
    {
        var document = Document([null]);
        Assert.Empty(SceneBillboardSourceScaleFidelity.CreateRows(document, TestContext.Current.CancellationToken));
        var graph = ModelRoot.CreateModel();
        ModelGltfCarriers.Apply(graph, document, [], TestContext.Current.CancellationToken);
        Assert.Null(graph.Extras!["multitoolBillboard"]!["nodes"]![0]!["source"]!["sourceScale"]);
    }

    /// <summary>A source-scale evidence overflow preserves the graph's existing metadata atomically.</summary>
    [Fact]
    public void OversizedUniqueScaleEvidenceRemainsBounded()
    {
        var evidence = new string('s', ModelGltfCarriers.MaximumMetadataBytes / 6 + 1);
        var document = Document([new SceneBillboardSourceScale(1, evidence: evidence)]);
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["existing"] = true };
        var previous = graph.Extras;
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfCarriers.Apply(graph, document, [], TestContext.Current.CancellationToken));
        Assert.Same(previous, graph.Extras);
    }

    /// <summary>Writes through the production planner and exporter, then loads the published GLB independently.</summary>
    /// <param name="document">The original source.</param>
    /// <param name="name">A file name within the fixture's temporary directory.</param>
    /// <returns>The readback graph and resolved fidelity.</returns>
    private async Task<(ModelRoot Graph, ModelWriteResult Result)> WriteAsync(ModelDocument document, string name)
    {
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(document, environment, options, TestContext.Current.CancellationToken);
        var path = Path.Combine(_directory, name);
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        return (ModelRoot.Load(path), result);
    }

    /// <summary>Reads the complete typed billboard carrier from independently serialized GLB extras.</summary>
    /// <param name="graph">The readback graph.</param>
    /// <returns>The source declaration carrier.</returns>
    private static JsonNode Carrier(ModelRoot graph)
    {
        return JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolBillboard"]!;
    }

    /// <summary>Creates repeated rest-identity billboard occurrences and optional parent-scale animation.</summary>
    /// <param name="scales">Independent reader declarations, including null when absent.</param>
    /// <param name="commonFacingEvidence">Optional repeated evidence shared across source field families.</param>
    /// <param name="animatedParent">Whether a common parent has a positive scale animation.</param>
    /// <returns>A complete source scene with no scale inferred from matrices.</returns>
    private static ModelDocument Document(IEnumerable<SceneBillboardSourceScale?> scales,
        string? commonFacingEvidence = null, bool animatedParent = false)
    {
        var nodes = scales.Select(scale => new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
        {
            Billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null,
                Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null,
                facingEvidence: commonFacingEvidence) { SourceScale = scale }
        }).ToList();
        if (animatedParent)
        {
            nodes.Insert(0, new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                Enumerable.Range(1, nodes.Count)));
        }

        return new ModelDocument("fixture", "source scale",
            [new SceneDefinition("scene", animatedParent ? [0] : Enumerable.Range(0, nodes.Count))],
            nodes, [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            animations: animatedParent
                ?
                [
                    new SceneAnimation("scale", [], transformTracks:
                        [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 2, 2])])
                ]
                : null,
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded));
    }
}
