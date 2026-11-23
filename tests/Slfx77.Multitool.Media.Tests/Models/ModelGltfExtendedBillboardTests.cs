// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks exact extended-facing GLB carriers and explicit static-pose/culling limitations through the published
///     writer.
/// </summary>
public sealed class ModelGltfExtendedBillboardTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-extended-billboards-").FullName;

    /// <summary>Removes only this fixture's generated temporary files.</summary>
    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    /// <summary>
    ///     Published GLB retains source-indexed declarations and exposes both losses without pretending to execute the
    ///     source renderer.
    /// </summary>
    [Fact]
    public async Task PublishedCarriersRetainExtendedFacingAndExplicitLosses()
    {
        const string facing = "  source-facing rule\r\ncamera premise: κ ≤ 4u  ";
        const string schedule = "\tanimated locals → facing → descendants\n";
        const string culling = " draw state\r\nreflection evidence ";
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true,
            new Vector3(1, 2, 3), new Vector3(4, 5, 6), ulong.MaxValue, 2 * Vector3.UnitZ, 3 * Vector3.UnitY,
            SceneBillboardRoll.CameraSwung, null, -7 * Vector3.UnitX, .75, .03125, Math.Acos(.75),
            SceneValueProvenance.ReverseEngineered, facing, SceneValueProvenance.Authored, schedule);
        var locked = new SceneBillboard(SceneBillboardAim.CameraPosition, 5 * Vector3.UnitY, false,
            Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ, Vector3.UnitY, null, SceneBillboardAxisFrame.Node);
        var source = Document([locked, billboard],
            new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding, SceneValueProvenance.ReverseEngineered,
                culling));
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var reflectionRow = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "reflectedFaces");
        Assert.Equal(ModelFidelityOutcome.Metadata, reflectionRow.Outcome);
        Assert.Equal("reflected-face-declaration-retained", reflectionRow.ReasonCode);
        Assert.Null(reflectionRow.Bounds);
        var output = Path.Combine(_directory, "extended.glb");
        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var extras = JsonNode.Parse(ModelRoot.Load(output).GetJsonPreview())!["extras"]!;
        var nodes = extras["multitoolBillboard"]!["nodes"]!.AsArray();
        Assert.Equal(2, nodes.Count);
        Assert.Equal(0, nodes[0]!["sourceNodeIndex"]!.GetValue<int>());
        Assert.Equal(1, nodes[1]!["sourceNodeIndex"]!.GetValue<int>());
        Assert.Equal("Node", nodes[0]!["source"]!["lockedAxisFrame"]!.GetValue<string>());
        AssertVector(5 * Vector3.UnitY, nodes[0]!["source"]!["lockedAxis"]!);
        var stored = nodes[1]!["source"]!;
        Assert.Equal("SourceDeclaration", stored["coordinateScope"]!.GetValue<string>());
        Assert.Equal(ulong.MaxValue, stored["rawMode"]!.GetValue<ulong>());
        Assert.Equal("CameraSwung", stored["roll"]!.GetValue<string>());
        AssertVector(new Vector3(1, 2, 3), stored["pivot"]!);
        AssertVector(new Vector3(4, 5, 6), stored["anchor"]!);
        AssertVector(2 * Vector3.UnitZ, stored["front"]!);
        AssertVector(3 * Vector3.UnitY, stored["up"]!);
        AssertVector(-7 * Vector3.UnitX, stored["reflection"]!);
        Assert.Equal(.75, stored["planeFallbackCosine"]!.GetValue<double>());
        Assert.Equal(.03125, stored["unfacedDistanceSquared"]!.GetValue<double>());
        Assert.Equal(Math.Acos(.75), stored["planeFallbackEdge"]!.GetValue<double>());
        Assert.Equal("ReverseEngineered", stored["facingProvenance"]!.GetValue<string>());
        Assert.Equal(facing, stored["facingEvidence"]!.GetValue<string>());
        Assert.Equal("Authored", stored["scheduleProvenance"]!.GetValue<string>());
        Assert.Equal(schedule, stored["scheduleEvidence"]!.GetValue<string>());
        var faces = extras["multitoolReflectedFaces"]!;
        Assert.Equal("DrawnWinding", faces["rule"]!.GetValue<string>());
        Assert.Equal("ReverseEngineered", faces["provenance"]!.GetValue<string>());
        Assert.Equal(culling, faces["evidence"]!.GetValue<string>());
        var writtenRows = extras["multitoolFidelity"]!["rows"]!.AsArray();
        var reflected = Assert.Single(writtenRows, row => row!["featureId"]!.GetValue<string>() == "reflectedFaces")!;
        Assert.Equal("Metadata", reflected["outcome"]!.GetValue<string>());
        Assert.Equal("reflected-face-declaration-retained", reflected["reasonCode"]!.GetValue<string>());
        var visibility = result.Fidelity.Rows
            .Where(row => row.FeatureId.EndsWith("/visibility", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, visibility.Length);
        Assert.All(visibility, row =>
        {
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Equal("reflected-face-unlowered", row.ReasonCode);
            Assert.Equal(1, row.Bounds!.ObservedError);
            Assert.Contains("not a rendered measurement", row.Description, StringComparison.Ordinal);
        });
        var staticRows = result.Fidelity.Rows.Where(row => row.FeatureId == "presentation/static").ToArray();
        Assert.Equal(2, staticRows.Length);
        Assert.All(staticRows, row => Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome));
        Assert.Same(billboard, source.Nodes[1].Billboard);
        Assert.Equal(Matrix4x4.Identity, source.Nodes[1].LocalTransform);
    }

    /// <summary>
    ///     Legacy carriers do not grow inferred new fields, and absent source culling creates neither a carrier nor an
    ///     admission row.
    /// </summary>
    [Fact]
    public void ExistingCarrierDoesNotInventNewSourceRules()
    {
        var source = Document([
            new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera)
        ]);
        var graph = ModelRoot.CreateModel();
        var rows = ModelGltfCarriers.Plan(source, TestContext.Current.CancellationToken);
        ModelGltfCarriers.Apply(graph, source, rows, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(rows, row => row.FeatureId == "reflectedFaces");
        Assert.Null(graph.Extras!["multitoolReflectedFaces"]);
        var stored = graph.Extras["multitoolBillboard"]!["nodes"]![0]!["source"]!.AsObject();
        foreach (var name in new[]
                 {
                     "lockedAxisFrame", "reflection", "planeFallbackCosine", "unfacedDistanceSquared",
                     "planeFallbackEdge", "facingProvenance", "facingEvidence", "scheduleProvenance", "scheduleEvidence"
                 })
        {
            Assert.False(stored.ContainsKey(name), name);
        }
    }

    /// <summary>Builds indexed duplicate-label billboard placements over a single unchanged triangle.</summary>
    /// <param name="billboards">The ordered source facing declarations.</param>
    /// <param name="faces">Optional renderer-wide culling evidence.</param>
    /// <returns>The portable document supplied to the actual writer.</returns>
    private static ModelDocument Document(SceneBillboard[] billboards, SceneReflectedFaces? faces = null)
    {
        return new ModelDocument("fixture", "extended billboards",
                [new SceneDefinition("scene", Enumerable.Range(0, billboards.Length))],
                billboards.Select(billboard => new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
                    { Billboard = billboard }),
                [
                    new SceneMesh("mesh", [
                        new ScenePrimitive("triangle", [
                            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                        ], [0, 1, 2])
                    ])
                ],
                units: new SceneUnits(1, SceneValueProvenance.Authored),
                sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded))
            { ReflectedFaces = faces };
    }

    /// <summary>Checks exact source vector components independently of any writer basis or root conversion.</summary>
    /// <param name="expected">The reader-supplied vector.</param>
    /// <param name="actual">The source-coordinate JSON array.</param>
    private static void AssertVector(Vector3 expected, JsonNode actual)
    {
        Assert.Equal(3, actual.AsArray().Count);
        Assert.Equal(expected.X, actual[0]!.GetValue<float>());
        Assert.Equal(expected.Y, actual[1]!.GetValue<float>());
        Assert.Equal(expected.Z, actual[2]!.GetValue<float>());
    }
}
