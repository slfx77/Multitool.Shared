// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks palette loss reporting through real GLB planning, lowering and publication.</summary>
public sealed class ModelGltfPaletteTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-palette-").FullName;

    /// <summary>Releases only the private temporary output directory owned by this test instance.</summary>
    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    /// <summary>Separate source palettes retain distinct loss identities even when their labels and colors agree.</summary>
    [Fact]
    public async Task PublishedGlbReportsOriginalPaletteLossSeparatelyFromGeometry()
    {
        var source = Source();
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var planned = plan.Fidelity.Rows.Where(row => row.FeatureId == "source/palette").ToArray();
        Assert.Equal(2, planned.Length);
        Assert.All(planned, row =>
        {
            Assert.Equal(SceneElementKind.Palette, row.Target.Kind);
            Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
            Assert.Equal("source.palette-provenance-omitted", row.ReasonCode);
            Assert.Null(row.Bounds);
        });
        var output = Path.Combine(_directory, "palettes.glb");

        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(output);
        Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        var json = graph.GetJsonPreview();
        var rows = JsonNode.Parse(json)!["extras"]!["multitoolFidelity"]!["rows"]!.AsArray()
            .Where(row => row!["featureId"]!.GetValue<string>() == "source/palette").ToArray();
        Assert.Equal(2, rows.Length);
        for (var index = 0; index < rows.Length; index++)
        {
            Assert.Equal("Palette", rows[index]!["target"]!["kind"]!.GetValue<string>());
            Assert.Equal(index, rows[index]!["target"]!["index"]!.GetValue<int>());
            Assert.Equal("Dropped", rows[index]!["outcome"]!.GetValue<string>());
        }

        Assert.DoesNotContain("palette-source-only-marker", json);
        Assert.Equal(planned, result.Fidelity.Rows.Where(row => row.FeatureId == "source/palette"));
        Assert.Equal(2, source.Palettes.Count);
        Assert.Equal(3, source.Palettes[0].OriginalByteLength);
        Assert.Equal(new SceneElementRef(SceneElementKind.Palette, 1), source.NativeStates[0].Target);
    }

    /// <summary>Builds a unit-scaled triangle and two independent source palettes with native provenance.</summary>
    private static ModelDocument Source()
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        byte[] original = [1, 2, 3];
        var palette = new ScenePalette("same", ScenePaletteEncoding.Rgb8, "fixture", original,
            [new ScenePaletteEntry(1, 2, 3, 255)],
            new ScenePaletteRule("fixture.identity", SceneValueProvenance.Authored, "palette-source-only-marker"));
        return new ModelDocument("palette fixture", "fixture", [new SceneDefinition("scene", [0])],
            [new SceneNode("triangle", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2])])],
            units: new SceneUnits(.01, SceneValueProvenance.Authored),
            nativeStates:
            [
                new SceneNativeState(new SceneElementRef(SceneElementKind.Palette, 1), "fixture.palette", 1,
                    "{\"source\":\"palette-source-only-marker\"}")
            ], palettes: [palette, palette]);
    }
}
