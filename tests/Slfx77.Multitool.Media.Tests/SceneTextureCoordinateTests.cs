using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks actual GLB storage, independent material UV choices and malformed coordinate domains.</summary>
public sealed class SceneTextureCoordinateTests
{
    private static readonly int[] ExpectedCoordinateSets = [0, 1, 2, 3, 4, 5];

    /// <summary>All six material slots retain distinct coordinate indices, exact values and the authored normal basis.</summary>
    [Fact]
    public void SixMaterialSlotsKeepTheirOwnCoordinatesThroughEncodedGlb()
    {
        var source = Document(5, true);
        var bytes = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        var channels = new[] { "BaseColor", "Normal", "MetallicRoughness", "SpecularFactor", "Occlusion", "Emissive" };
        for (var index = 0; index < channels.Length; index++)
        {
            Assert.Equal(index, graph.LogicalMaterials[0].FindChannel(channels[index])!.Value.TextureCoordinate);
        }

        var restored =
            SceneGlbImporter.Read(bytes, "coordinates", cancellationToken: TestContext.Current.CancellationToken);
        var primitive = restored.Meshes[0].Primitives[0];
        Assert.Equal(5, primitive.AdditionalTextureCoordinates.Count);
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices, primitive.Vertices);
        for (var set = 1; set <= 5; set++)
        {
            Assert.Equal(Values(set), primitive.AdditionalTextureCoordinates[set - 1].Values);
        }

        Assert.Equal(source.Meshes[0].Primitives[0].Tangents!.Values, primitive.Tangents!.Values);
        Assert.Equal(ExpectedCoordinateSets,
            Bindings(restored.Materials[0]).Select(binding => binding.TextureCoordinateSet));
        var reencoded = ModelRoot.ParseGLB(GlbImportFixture.Encode(restored));
        for (var index = 0; index < channels.Length; index++)
        {
            Assert.Equal(index, reencoded.LogicalMaterials[0].FindChannel(channels[index])!.Value.TextureCoordinate);
        }
    }

    /// <summary>Additional UV buffers preserve the old vertex bytes and remain valid beyond glTF's interleaved stride limit.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(32)]
    public void SeparateCoordinateBuffersPreserveTheOriginalVertexLayout(int additionalSets)
    {
        var token = TestContext.Current.CancellationToken;
        var baseline = SceneGltfBuilder.Build(Document(0), GltfExportIntent.Interchange, token).Model.LogicalMeshes[0]
            .Primitives[0];
        var graph = SceneGltfBuilder.Build(Document(additionalSets), GltfExportIntent.Interchange, token);
        var primitive = graph.Model.LogicalMeshes[0].Primitives[0];
        var original = baseline.GetVertexAccessor("POSITION").SourceBufferView;
        var retained = primitive.GetVertexAccessor("POSITION").SourceBufferView;
        Assert.Equal(original.ByteStride, retained.ByteStride);
        Assert.Equal(original.Content.ToArray(), retained.Content.ToArray());
        Assert.Null(primitive.GetVertexAccessor("TEXCOORD_" + (additionalSets + 1)));
        for (var set = 1; set <= additionalSets; set++)
        {
            var accessor = primitive.GetVertexAccessor("TEXCOORD_" + set);
            Assert.Equal(8, accessor.SourceBufferView.ByteStride);
            Assert.NotEqual(retained.LogicalIndex, accessor.SourceBufferView.LogicalIndex);
            Assert.Equal(Values(set), accessor.AsVector2Array());
        }

        var restored = SceneGlbImporter.Read(GltfExporter.Encode(graph, token), "many-uv", cancellationToken: token);
        Assert.Equal(additionalSets, restored.Meshes[0].Primitives[0].AdditionalTextureCoordinates.Count);
    }

    /// <summary>Untextured sources without UV0 retain their existing zero-coordinate behavior without inventing extra sets.</summary>
    [Fact]
    public void MissingPrimaryCoordinatesRemainZeroForUntexturedGeometry()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(0)), root =>
            root["meshes"]![0]!["primitives"]![0]!["attributes"]!.AsObject().Remove("TEXCOORD_0"));
        var document = SceneGlbImporter.Read(bytes, "no-uv", cancellationToken: TestContext.Current.CancellationToken);
        var primitive = document.Meshes[0].Primitives[0];
        Assert.Empty(primitive.AdditionalTextureCoordinates);
        Assert.All(primitive.Vertices, vertex => Assert.Equal(Vector2.Zero, vertex.TexCoord));
        Assert.Null(primitive.Tangents);
    }

    /// <summary>No textured slot may silently replace an absent authored UV0 domain with zero coordinates.</summary>
    /// <param name="slot">The single material texture slot retained in the otherwise untextured fixture.</param>
    [Theory]
    [InlineData("baseColorTexture")]
    [InlineData("normalTexture")]
    [InlineData("metallicRoughnessTexture")]
    [InlineData("specularTexture")]
    [InlineData("occlusionTexture")]
    [InlineData("emissiveTexture")]
    public void TexturedGeometryCannotInventMissingPrimaryCoordinates(string slot)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(5, true)), root =>
        {
            var attributes = root["meshes"]![0]!["primitives"]![0]!["attributes"]!.AsObject();
            for (var index = 0; index <= 5; index++)
            {
                attributes.Remove("TEXCOORD_" + index);
            }

            var binding = new JsonObject { ["index"] = 0, ["texCoord"] = 0 };
            var material = new JsonObject();
            if (slot is "baseColorTexture" or "metallicRoughnessTexture")
            {
                material["pbrMetallicRoughness"] = new JsonObject { [slot] = binding };
            }
            else if (slot == "specularTexture")
            {
                material["extensions"] = new JsonObject
                {
                    ["KHR_materials_specular"] = new JsonObject { [slot] = binding }
                };
            }
            else
            {
                material[slot] = binding;
            }

            root["materials"]![0] = material;
        });
        var error = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "missing-primary",
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("TEXCOORD_0", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Gaps and noncanonical semantic names are malformed rather than silently renumbered or dropped.</summary>
    [Theory]
    [InlineData("TEXCOORD_0", "TEXCOORD_2")]
    [InlineData("TEXCOORD_1", "TEXCOORD_2")]
    [InlineData("TEXCOORD_1", "TEXCOORD_01")]
    [InlineData("TEXCOORD_1", "TEXCOORD_-1")]
    public void NonconsecutiveAndNoncanonicalCoordinateDomainsAreRejected(string original, string replacement)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(1)), root =>
        {
            var attributes = root["meshes"]![0]!["primitives"]![0]!["attributes"]!.AsObject();
            var accessor = attributes[original]!.DeepClone();
            attributes.Remove(original);
            attributes[replacement] = accessor;
        });
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(bytes, "gap", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A material cannot select an absent or negative coordinate set, even when other slots are valid.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public void InvalidMaterialCoordinateIndicesAreRejected(int index)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(5, true)), root =>
            root["materials"]![0]!["normalTexture"]!["texCoord"] = index);
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(bytes, "missing-set", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Every imported set must address the same full vertex domain instead of truncating its longer peers.</summary>
    [Fact]
    public void AdditionalCoordinateCountMustMatchVertices()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(1)), root =>
        {
            var accessor = root["meshes"]![0]!["primitives"]![0]!["attributes"]!["TEXCOORD_1"]!.GetValue<int>();
            root["accessors"]![accessor]!["count"] = 2;
        });
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(bytes, "short-set", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Nonfinite binary coordinates fail even when their JSON accessor shape is otherwise valid.</summary>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void NonfiniteAdditionalCoordinatesAreRejected(float invalid)
    {
        var bytes = GlbImportFixture.Encode(Document(1));
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
        using var json = JsonDocument.Parse(bytes.AsMemory(20, jsonLength));
        var root = json.RootElement;
        var accessorIndex = root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("attributes")
            .GetProperty("TEXCOORD_1").GetInt32();
        var accessor = root.GetProperty("accessors")[accessorIndex];
        var view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
        var offset = 28 + jsonLength +
                     (view.TryGetProperty("byteOffset", out var viewOffset) ? viewOffset.GetInt32() : 0) +
                     (accessor.TryGetProperty("byteOffset", out var accessorOffset) ? accessorOffset.GetInt32() : 0);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(offset), invalid);
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(bytes, "nonfinite", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Aliased source accessors still charge every independently owned normalized coordinate copy.</summary>
    [Fact]
    public void RepeatedAccessorReferencesRemainBoundedByDecodedPayloadBudget()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(0)), root =>
        {
            var attributes = root["meshes"]![0]!["primitives"]![0]!["attributes"]!;
            for (var set = 1; set < 64; set++)
            {
                attributes["TEXCOORD_" + set] = attributes["TEXCOORD_0"]!.DeepClone();
            }
        });
        var restored =
            SceneGlbImporter.Read(bytes, "bounded", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(63, restored.Meshes[0].Primitives[0].AdditionalTextureCoordinates.Count);
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
        var limits = new SceneGlbImportLimits { MaximumDecodedBytes = 4L * jsonLength + 4096 };
        var failure = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "budget", limits: limits,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("decoded-payload limit", failure.Message, StringComparison.Ordinal);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGlbImporter.Read(bytes, "canceled", cancellationToken: cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGltfBuilder.Build(Document(1), GltfExportIntent.Interchange, cancellation.Token));
    }

    /// <summary>Creates distinct source UVs with valid values outside the unit square to detect clamping or crossed indices.</summary>
    /// <param name="set">The exact source coordinate index.</param>
    /// <returns>Three ordered coordinates in the triangle vertex domain.</returns>
    private static Vector2[] Values(int set)
    {
        return [new Vector2(set + .125f, -set), new Vector2(set + .25f, .5f), new Vector2(set + .75f, 1.5f)];
    }

    /// <summary>Enumerates fixed slot order independently of importer/exporter implementation.</summary>
    /// <param name="material">The fully mapped fixture surface.</param>
    /// <returns>Its six required bindings in base, normal, metallic-roughness, specular, occlusion and emissive order.</returns>
    private static SceneTextureBinding[] Bindings(SceneMaterial material)
    {
        return
        [
            material.Texture!.Value, material.NormalTexture!.Value, material.MetallicRoughnessTexture!.Value,
            material.SpecularTexture!.Value, material.OcclusionTexture!.Value, material.EmissiveTexture!.Value
        ];
    }

    /// <summary>Builds an independent indexed triangle with optional full mapping and an unchanged authored tangent basis.</summary>
    /// <param name="additionalSets">The number of consecutive UV sets after vertex UV0.</param>
    /// <param name="mapped">Whether six material roles bind independently to UV0 through UV5.</param>
    /// <returns>The portable source before serialization.</returns>
    private static ModelDocument Document(int additionalSets, bool mapped = false)
    {
        var token = TestContext.Current.CancellationToken;
        var primary = Values(0);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, primary[0]),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, primary[1]),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, primary[2])
        ];
        var primitive = new ScenePrimitive("triangle", vertices, [2, 0, 1], mapped ? 0 : null,
            tangents: mapped
                ? new SceneTangents([new Vector4(0, 1, 0, -1), new Vector4(0, 1, 0, -1), new Vector4(0, 1, 0, -1)])
                : null,
            additionalTextureCoordinates: Enumerable.Range(1, additionalSets)
                .Select(set => new SceneTextureCoordinates(Values(set), token)));
        var material = new SceneMaterial("mapped", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            NormalTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 },
            MetallicRoughnessTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 2 },
            SpecularTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 3 },
            OcclusionTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 4 },
            EmissiveTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 5 },
            EmissiveFactor = new Vector3(.25f)
        };
        var png = PngExporter.WritePngToMemory(1, 1, [255, 255, 255, 255]);
        return new ModelDocument("fixture", "coordinates", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            mapped ? [material] : null, mapped ? [new SceneImage("pixel", png)] : null,
            mapped ? [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)] : null);
    }
}
