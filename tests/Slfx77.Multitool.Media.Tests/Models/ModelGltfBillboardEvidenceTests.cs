// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded evidence references through the published GLB writer without losing source text or identities.</summary>
public sealed class ModelGltfBillboardEvidenceTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-billboard-evidence-").FullName;

    /// <summary>Removes only the generated files in this fixture's dedicated temporary directory.</summary>
    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    /// <summary>Repeated reader evidence fits the original budget and round-trips exactly in an actual written GLB.</summary>
    [Fact]
    public async Task RepeatedLongEvidenceIsStoredOnceByThePublishedWriter()
    {
        const int count = 200;
        var evidence = " \treader \"proof\"\r\nκ → 🧭 " + new string('x', 4096) + "  ";
        Assert.True(count * (2048 + 4 + 6L * evidence.Length) > ModelGltfCarriers.MaximumMetadataBytes);
        var source = Document(Enumerable.Repeat(Billboard(evidence), count));
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "repeated.glb");
        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(output);
        var carrier = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolBillboard"]!;
        Assert.Equal(2, carrier["schemaVersion"]!.GetValue<int>());
        Assert.Equal(evidence, Assert.Single(carrier["evidence"]!.AsArray())!.GetValue<string>());
        var nodes = carrier["nodes"]!.AsArray();
        Assert.Equal(count, nodes.Count);
        for (var index = 0; index < count; index++)
        {
            Assert.Equal(index, nodes[index]!["sourceNodeIndex"]!.GetValue<int>());
            var declaration = nodes[index]!["source"]!;
            Assert.Equal(0, declaration["facingEvidenceRef"]!.GetValue<int>());
            Assert.Null(declaration["facingEvidence"]);
            Assert.Equal(evidence, Resolve(carrier, declaration, "facingEvidence"));
            Assert.Equal("ReverseEngineered", declaration["facingProvenance"]!.GetValue<string>());
        }

        Assert.Equal(count, graph.LogicalNodes.Count(node => node.Name == "same"));
        var inline = carrier.DeepClone().AsObject();
        inline.Remove("schemaVersion");
        inline.Remove("evidence");
        foreach (var node in inline["nodes"]!.AsArray())
        {
            var declaration = node!["source"]!.AsObject();
            declaration.Remove("facingEvidenceRef");
            declaration["facingEvidence"] = evidence;
        }

        var storedBytes = Encoding.UTF8.GetByteCount(carrier.ToJsonString());
        var inlineBytes = Encoding.UTF8.GetByteCount(inline.ToJsonString());
        Assert.True(storedBytes * 5L < inlineBytes);
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"Billboard carrier UTF-8 bytes: references={storedBytes}, equivalent inline={inlineBytes}.");
        Assert.All(source.Nodes, node => Assert.Equal(evidence, node.Billboard!.FacingEvidence));
    }

    /// <summary>Interning compares exact text across both fields, preserving case, whitespace and first-encounter order.</summary>
    [Fact]
    public void OrdinalEvidencePoolIsDeterministicAcrossFields()
    {
        var first = "  Case κ " + new string('a', 128);
        var second = first.ToLowerInvariant();
        var third = first.Trim();
        var source = Document([
            Billboard(first, second), Billboard(new string(first.ToCharArray()), third),
            Billboard(second, third)
        ]);
        var graph = Apply(source);
        var carrier = graph.Extras!["multitoolBillboard"]!;
        var table = carrier["evidence"]!.AsArray();
        Assert.Equal(3, table.Count);
        Assert.Equal(first, table[0]!.GetValue<string>());
        Assert.Equal(second, table[1]!.GetValue<string>());
        Assert.Equal(third, table[2]!.GetValue<string>());
        var nodes = carrier["nodes"]!.AsArray();
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            var stored = nodes[index]!["source"]!;
            Assert.Equal(source.Nodes[index].Billboard!.FacingEvidence, Resolve(carrier, stored, "facingEvidence"));
            Assert.Equal(source.Nodes[index].Billboard!.ScheduleEvidence, Resolve(carrier, stored, "scheduleEvidence"));
        }

        Assert.Equal(carrier.ToJsonString(), Apply(source).Extras!["multitoolBillboard"]!.ToJsonString());
    }

    /// <summary>Short or unique evidence retains the previous inline form, including empty and absent values.</summary>
    [Fact]
    public void UnsharedEvidenceKeepsTheExistingCarrierShape()
    {
        var unique = "only once " + new string('u', 1024);
        var source = Document([Billboard("x", ""), Billboard("x", unique), Billboard(null)]);
        var carrier = Apply(source).Extras!["multitoolBillboard"]!;
        Assert.Null(carrier["schemaVersion"]);
        Assert.Null(carrier["evidence"]);
        var nodes = carrier["nodes"]!.AsArray();
        Assert.Equal("x", nodes[0]!["source"]!["facingEvidence"]!.GetValue<string>());
        Assert.Equal("", nodes[0]!["source"]!["scheduleEvidence"]!.GetValue<string>());
        Assert.Equal(unique, nodes[1]!["source"]!["scheduleEvidence"]!.GetValue<string>());
        Assert.Null(nodes[2]!["source"]!["facingEvidence"]);
        Assert.DoesNotContain("EvidenceRef", carrier.ToJsonString(), StringComparison.Ordinal);
    }

    /// <summary>A unique evidence overflow still refuses before replacing the caller's original metadata.</summary>
    [Fact]
    public void UniqueEvidenceOverflowPreservesExistingExtras()
    {
        var evidence = new string('u', ModelGltfCarriers.MaximumMetadataBytes / 6 + 1);
        var source = Document([Billboard(evidence)]);
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["existing"] = 42 };
        var original = graph.Extras;
        Assert.Throws<NotSupportedException>(() => ModelGltfCarriers.Apply(graph, source, [],
            TestContext.Current.CancellationToken));
        Assert.Same(original, graph.Extras);
    }

    /// <summary>Cancellation never publishes a partly built table or destroys existing root metadata.</summary>
    [Fact]
    public void CanceledEvidencePreparationPreservesExistingExtras()
    {
        var source = Document(Enumerable.Repeat(Billboard(new string('r', 2048)), 200));
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["existing"] = 42 };
        var original = graph.Extras;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfCarriers.Apply(graph, source, [], canceled.Token));
        Assert.Same(original, graph.Extras);
    }

    /// <summary>Resolves a version-two reference or the compatible inline field without changing its text.</summary>
    /// <param name="carrier">The complete billboard carrier.</param>
    /// <param name="source">One node's declaration.</param>
    /// <param name="field">The original evidence field name.</param>
    /// <returns>The exact text, or null when absent.</returns>
    private static string? Resolve(JsonNode carrier, JsonNode source, string field)
    {
        return source[field + "Ref"] is { } reference
            ? carrier["evidence"]![reference.GetValue<int>()]!.GetValue<string>()
            : source[field]?.GetValue<string>();
    }

    /// <summary>Creates a typed camera-facing declaration with exact reader evidence.</summary>
    /// <param name="facing">Optional source-facing evidence.</param>
    /// <param name="schedule">Optional scheduling evidence.</param>
    /// <returns>A source-coordinate declaration whose other semantics stay unchanged.</returns>
    private static SceneBillboard Billboard(string? facing, string? schedule = null)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null,
            Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null,
            facingProvenance: SceneValueProvenance.ReverseEngineered, facingEvidence: facing,
            scheduleProvenance: SceneValueProvenance.Authored, scheduleEvidence: schedule);
    }

    /// <summary>Builds repeated placements without conflating their duplicate labels or copying geometry per node.</summary>
    /// <param name="billboards">The source declarations in stable node order.</param>
    /// <returns>A complete portable document.</returns>
    private static ModelDocument Document(IEnumerable<SceneBillboard> billboards)
    {
        var nodes = billboards.Select(billboard => new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            { Billboard = billboard }).ToArray();
        return new ModelDocument("fixture", "billboard evidence",
            [new SceneDefinition("scene", Enumerable.Range(0, nodes.Length))],
            nodes, [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded));
    }

    /// <summary>Runs the production atomic carrier builder with no unrelated fidelity rows.</summary>
    /// <param name="source">The original immutable source.</param>
    /// <returns>The graph holding the completed carriers.</returns>
    private static ModelRoot Apply(ModelDocument source)
    {
        var graph = ModelRoot.CreateModel();
        ModelGltfCarriers.Apply(graph, source, [], TestContext.Current.CancellationToken);
        return graph;
    }
}
