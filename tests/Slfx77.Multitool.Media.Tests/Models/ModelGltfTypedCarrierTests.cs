// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks published typed billboard and normal-provenance carriers without restoring excluded source payloads.</summary>
public sealed class ModelGltfTypedCarrierTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-typed-carriers-").FullName;

    /// <summary>Removes only this fixture's generated temporary outputs.</summary>
    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    /// <summary>The actual writer retains exact declarations while ordinary GLB billboard behavior remains degraded.</summary>
    /// <param name="unknownMode">Whether only the uninterpreted source mode establishes the billboard declaration.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishedBillboardsAndNormalRecipeRetainSourceValues(bool unknownMode)
    {
        const string recipe = "angle weighted \"source\"\nrecipe/é";
        var source = Source(unknownMode, recipe);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        Assert.Equal(ModelFidelityOutcome.Metadata, Assert.Single(plan.Fidelity.Rows,
            row => row.FeatureId == "geometry/source-normal-provenance").Outcome);
        var output = Path.Combine(_directory, "typed.glb");

        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(output);
        var extras = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!;
        var billboardCarrier = extras["multitoolBillboard"]!;
        Assert.Equal("SourceDeclarations", billboardCarrier["scope"]!.GetValue<string>());
        var nodes = billboardCarrier["nodes"]!.AsArray();
        Assert.Equal(2, nodes.Count);
        Assert.Equal(1, nodes[0]!["sourceNodeIndex"]!.GetValue<int>());
        Assert.Equal(2, nodes[1]!["sourceNodeIndex"]!.GetValue<int>());
        var stored = nodes[0]!["source"]!;
        Assert.Equal("SourceDeclaration", stored["coordinateScope"]!.GetValue<string>());
        Assert.Equal(unknownMode ? ulong.MaxValue : 9UL, stored["rawMode"]!.GetValue<ulong>());
        Assert.Equal(unknownMode ? null : "CameraPosition", stored["aim"]?.GetValue<string>());
        Assert.Equal(unknownMode ? null : "FixedUp", stored["roll"]?.GetValue<string>());
        Assert.Equal(unknownMode ? null : true, stored["rigid"]?.GetValue<bool>());
        AssertVector(new Vector3(1.25f, -2.5f, 3.75f), stored["pivot"]!);
        AssertVector(new Vector3(-4, 5, 6), stored["anchor"]!);
        if (unknownMode)
        {
            Assert.Null(stored["lockedAxis"]);
            Assert.Null(stored["front"]);
            Assert.Null(stored["up"]);
        }
        else
        {
            AssertVector(new Vector3(0, 2, 0), stored["lockedAxis"]!);
            AssertVector(new Vector3(0, 0, -3), stored["front"]!);
            AssertVector(new Vector3(0, 5, 0), stored["up"]!);
        }

        Assert.Null(nodes[0]!["presentation"]);
        Assert.Null(nodes[1]!["source"]);
        Assert.Equal("YUpZFront", nodes[1]!["presentation"]!["coordinateConvention"]!.GetValue<string>());
        Assert.Equal("AxialY", nodes[1]!["presentation"]!["billboard"]!.GetValue<string>());

        var rows = extras["multitoolFidelity"]!["rows"]!.AsArray();
        var normals = Assert.Single(rows,
            row => row!["featureId"]!.GetValue<string>() == "geometry/source-normal-provenance")!;
        Assert.Equal("Metadata", normals["outcome"]!.GetValue<string>());
        Assert.Equal("Primitive", normals["target"]!["kind"]!.GetValue<string>());
        Assert.Equal(0, normals["target"]!["index"]!.GetValue<int>());
        Assert.Equal(0, normals["target"]!["primitiveIndex"]!.GetValue<int>());
        Assert.Equal("DerivedSmooth", normals["sourceNormalProvenance"]!["kind"]!.GetValue<string>());
        Assert.Equal(recipe, normals["sourceNormalProvenance"]!["ruleId"]!.GetValue<string>());
        Assert.Equal(ModelFidelityOutcome.Metadata, Assert.Single(result.Fidelity.Rows,
            row => row.FeatureId == "geometry/source-normal-provenance").Outcome);
        var presentationRows =
            rows.Where(row => row!["featureId"]!.GetValue<string>() == "presentation/static").ToArray();
        Assert.Equal(2, presentationRows.Length);
        Assert.All(presentationRows, row => Assert.Equal("Degraded", row!["outcome"]!.GetValue<string>()));
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices.Select(vertex => vertex.Normal),
            Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives).GetVertexAccessor("NORMAL").AsVector3Array());
        Assert.DoesNotContain("excluded-native-payload", graph.GetJsonPreview());
        Assert.Contains("excluded-native-payload", source.NativeStates[0].PayloadJson);
    }

    /// <summary>An oversized exact normal recipe fails the carrier budget before any root metadata is replaced.</summary>
    [Fact]
    public void OversizedNormalRecipePreservesExistingExtras()
    {
        var source = Source(false, new string('x', ModelGltfCarriers.MaximumMetadataBytes / 6 + 1));
        var rows = ModelGltfGeometry.Plan(source.Meshes[0].Primitives[0],
            new SceneElementRef(SceneElementKind.Primitive, 0, 0), 1,
            TestContext.Current.CancellationToken);
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["existing"] = 17 };

        Assert.Throws<NotSupportedException>(() => ModelGltfCarriers.Apply(graph, source, rows,
            TestContext.Current.CancellationToken));

        Assert.Equal(17, graph.Extras!["existing"]!.GetValue<int>());
        Assert.Null(graph.Extras["multitoolBillboard"]);
    }

    /// <summary>A large typed billboard domain is bounded before a JSON tree is allocated or published.</summary>
    [Fact]
    public void OversizedBillboardDomainPreservesExistingExtras()
    {
        var source = new ModelDocument("fixture", "many billboards", [new SceneDefinition("scene", [0])],
            Enumerable.Repeat(new SceneNode("same", Matrix4x4.Identity,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)), 2049), []);
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["existing"] = 23 };

        Assert.Throws<NotSupportedException>(() => ModelGltfCarriers.Apply(graph, source, [],
            TestContext.Current.CancellationToken));

        Assert.Equal(23, graph.Extras!["existing"]!.GetValue<int>());
        Assert.Null(graph.Extras["multitoolBillboard"]);
    }

    /// <summary>Checks the exact unnormalized XYZ components of one typed JSON direction or point.</summary>
    /// <param name="expected">The original source value.</param>
    /// <param name="actual">The published source-coordinate array.</param>
    private static void AssertVector(Vector3 expected, JsonNode actual)
    {
        Assert.Equal(3, actual.AsArray().Count);
        Assert.Equal(expected.X, actual[0]!.GetValue<float>());
        Assert.Equal(expected.Y, actual[1]!.GetValue<float>());
        Assert.Equal(expected.Z, actual[2]!.GetValue<float>());
    }

    /// <summary>Creates shared rigid geometry under duplicate-labeled source and legacy billboard placements.</summary>
    /// <param name="unknownMode">Whether the source billboard deliberately lacks interpreted facing fields.</param>
    /// <param name="rule">The exact retained smooth-normal recipe.</param>
    /// <returns>A complete portable source with deliberately excluded native data.</returns>
    private static ModelDocument Source(bool unknownMode, string rule)
    {
        var billboard = new SceneBillboard(unknownMode ? null : SceneBillboardAim.CameraPosition,
            unknownMode ? null : new Vector3(0, 2, 0), unknownMode ? null : true,
            new Vector3(1.25f, -2.5f, 3.75f), new Vector3(-4, 5, 6), unknownMode ? ulong.MaxValue : 9UL,
            unknownMode ? null : new Vector3(0, 0, -3), unknownMode ? null : new Vector3(0, 5, 0),
            unknownMode ? null : SceneBillboardRoll.FixedUp);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2])
        {
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.DerivedSmooth, rule)
        };
        byte[] nativeBytes = [1, 2, 3];
        return new ModelDocument("fixture", "typed declarations", [new SceneDefinition("scene", [0, 1, 2])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0) { Billboard = billboard },
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
            ],
            [new SceneMesh("mesh", [primitive])], units: new SceneUnits(.01, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored),
            nativeStates:
            [
                new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "fixture.raw", 1,
                    "{\"raw\":\"excluded-native-payload\"}", rawBytes: nativeBytes)
            ]);
    }
}
