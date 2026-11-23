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

/// <summary>Checks real GLB dielectric-index admission, exact material retention and exporter extension policy.</summary>
public sealed class SceneMaterialIorTests
{
    private const string Extension = "KHR_materials_ior";
    private const string SourceExtras = "{\"sourceIdentity\":\"surface-7\"}";

    /// <summary>Absent, empty and explicit default extensions use 1.5 and do not force an extension on export.</summary>
    /// <param name="extensionJson">Null for no extension, or a valid default extension object.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("{\"ior\":1.5}")]
    public void DefaultDoesNotInventAnExtension(string? extensionJson)
    {
        var bytes = GlbImportFixture.Encode(Document(1.5f));
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(bytes).ExtensionsUsed);
        if (extensionJson is not null)
        {
            bytes = EditExtension(bytes, JsonNode.Parse(extensionJson));
        }

        var restored = Import(bytes);
        Assert.Equal(1.5f, restored.Materials[0].IndexOfRefraction);
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(GlbImportFixture.Encode(restored)).ExtensionsUsed);
    }

    /// <summary>Special zero, unity and larger indices survive alongside all maps, factors and source-index metadata.</summary>
    /// <param name="index">An exact nondefault dielectric index.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(1.0000001f)]
    [InlineData(2.42f)]
    [InlineData(float.MaxValue)]
    public void IndexAndOtherMaterialChannelsRoundTrip(float index)
    {
        var source = Document(index);
        var bytes = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Contains(Extension, graph.ExtensionsUsed);
        Assert.Equal(index, graph.LogicalMaterials[0].IndexOfRefraction);
        var restored = Import(bytes);
        Array.Fill(bytes, (byte)0);
        AssertChannels(source, restored);
        using var extras = JsonDocument.Parse(restored.Materials[0].ExtrasJson!);
        Assert.Equal(0, extras.RootElement.GetProperty("glTFIndex").GetInt32());
        Assert.Equal("surface-7",
            extras.RootElement.GetProperty("glTFExtras").GetProperty("sourceIdentity").GetString());
        Assert.Equal("fixture-source", restored.SourceIdentity);
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices, restored.Meshes[0].Primitives[0].Vertices);
        Assert.Equal(source.Meshes[0].Primitives[0].Indices, restored.Meshes[0].Primitives[0].Indices);
        AssertChannels(restored, Import(GlbImportFixture.Encode(restored)));
    }

    /// <summary>The extension can be required by a source rather than merely optional.</summary>
    [Fact]
    public void RequiredExtensionIsSupported()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(2.42f)),
            root => root["extensionsRequired"] = new JsonArray(Extension));
        Assert.Equal(2.42f, Import(bytes).Materials[0].IndexOfRefraction);
    }

    /// <summary>Malformed values cannot become defaults, effective infinity or rounded unity.</summary>
    /// <param name="literal">An invalid JSON value or out-of-domain numeric literal.</param>
    [Theory]
    [InlineData("-1")]
    [InlineData("0.5")]
    [InlineData("0.9999999999999999")]
    [InlineData("1e-50")]
    [InlineData("1e-999")]
    [InlineData("-1e-999")]
    [InlineData("null")]
    [InlineData("\"1.5\"")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("1e999")]
    [InlineData("1e40")]
    public void InvalidIndexFailsBeforeSchemaDecoding(string literal)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(1.5f)),
            new JsonObject { ["ior"] = JsonNode.Parse(literal) });
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("GLB ior", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Nonobject payloads are malformed even if no index can be found inside them.</summary>
    /// <param name="literal">The invalid extension payload.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("true")]
    [InlineData("\"ior\"")]
    public void ExtensionRequiresObjectPayload(string literal)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(1.5f)), JsonNode.Parse(literal));
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("must be an object", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The material extension is never interpreted on a scene, node or nested material object.</summary>
    /// <param name="owner">The incorrect structural owner to test.</param>
    [Theory]
    [InlineData("root")]
    [InlineData("node")]
    [InlineData("pbr")]
    public void WrongExtensionLocationIsExplicitlyUnsupported(string owner)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(1.5f)), root =>
        {
            var target = owner switch
            {
                "root" => root,
                "node" => root["nodes"]![0]!.AsObject(),
                _ => root["materials"]![0]!["pbrMetallicRoughness"]!.AsObject()
            };
            target["extensions"] = new JsonObject { [Extension] = new JsonObject() };
            root["extensionsUsed"]!.AsArray().Add(JsonValue.Create(Extension));
        });
        var error = Assert.Throws<NotSupportedException>(() => Import(bytes));
        Assert.Contains("only represented on material objects", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Unlit and IOR are incompatible even for an empty or explicit-default extension.</summary>
    /// <param name="payload">An otherwise valid dielectric-index extension object.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"ior\":1.5}")]
    [InlineData("{\"ior\":0}")]
    public void UnlitIsRejectedIndependentlyOfIndex(string payload)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(GlbImportFixture.Scene()), JsonNode.Parse(payload));
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("KHR_materials_ior cannot coexist", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The incompatible specular-glossiness model cannot silently override the index.</summary>
    [Fact]
    public void SpecularGlossinessCannotCoexist()
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(1.5f)), new JsonObject());
        bytes = GlbImportFixture.Edit(bytes, root =>
            root["materials"]![0]!["extensions"]!["KHR_materials_pbrSpecularGlossiness"] = new JsonObject());
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("cannot coexist", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Both additive restoration and the explicit alpha fallback copy the index with the remaining channels.</summary>
    [Fact]
    public void AdditiveMaterialCopiesRetainIndex()
    {
        var source = Document(2.42f, SceneAlphaMode.Additive);
        var restored = Import(GlbImportFixture.Encode(source));
        Assert.Equal(SceneAlphaMode.Additive, restored.Materials[0].AlphaMode);
        AssertChannels(source, restored);
        var prepared = SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken);
        Assert.Equal(SceneAlphaMode.Blend, prepared.Materials[0].AlphaMode);
        Assert.Equal(2.42f, prepared.Materials[0].IndexOfRefraction);
        Assert.Equal(source.Materials[0].SpecularColorTexture, prepared.Materials[0].SpecularColorTexture);
        Assert.Equal(source.Materials[0].EmissiveStrength, prepared.Materials[0].EmissiveStrength);
        Assert.Equal(SceneAlphaMode.Additive, source.Materials[0].AlphaMode);
        using var extras = JsonDocument.Parse(prepared.Materials[0].ExtrasJson!);
        Assert.Equal("surface-7", extras.RootElement.GetProperty("sourceIdentity").GetString());
        Assert.Equal(2.42f, Import(GlbImportFixture.Encode(prepared)).Materials[0].IndexOfRefraction);
    }

    /// <summary>Retains actual source identities while propagating test cancellation into the importer.</summary>
    private static ModelDocument Import(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "ior", "fixture-source",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Replaces only IOR while preserving the fixture's other extensions and its binary payload.</summary>
    private static byte[] EditExtension(byte[] bytes, JsonNode? payload)
    {
        return GlbImportFixture.Edit(bytes, root =>
        {
            root["extensionsUsed"]!.AsArray().Add(JsonValue.Create(Extension));
            root["materials"]![0]!["extensions"]![Extension] = payload;
        });
    }

    /// <summary>Checks every independent lighting scalar and exact map addressing across import/export ownership boundaries.</summary>
    private static void AssertChannels(ModelDocument expected, ModelDocument actual)
    {
        var source = expected.Materials[0];
        var material = actual.Materials[0];
        Assert.Equal(source.IndexOfRefraction, material.IndexOfRefraction);
        Assert.Equal(source.Name, material.Name);
        Assert.Equal(source.BaseColor, material.BaseColor);
        Assert.Equal(source.NormalScale, material.NormalScale);
        Assert.Equal(source.MetallicFactor, material.MetallicFactor);
        Assert.Equal(source.RoughnessFactor, material.RoughnessFactor);
        Assert.Equal(source.SpecularFactor, material.SpecularFactor);
        Assert.Equal(source.SpecularColorFactor, material.SpecularColorFactor);
        Assert.Equal(source.OcclusionStrength, material.OcclusionStrength);
        Assert.Equal(source.EmissiveFactor, material.EmissiveFactor);
        Assert.Equal(source.EmissiveStrength, material.EmissiveStrength);
        var expectedMaps = Bindings(source);
        var actualMaps = Bindings(material);
        for (var map = 0; map < expectedMaps.Length; map++)
        {
            var expectedBinding = expectedMaps[map]!.Value;
            var actualBinding = actualMaps[map]!.Value;
            Assert.Equal(expectedBinding.Transform, actualBinding.Transform);
            Assert.Equal(expectedBinding.TextureCoordinateSet, actualBinding.TextureCoordinateSet);
            Assert.Equal(expected.Images[expectedBinding.ImageIndex].CopyContent(),
                actual.Images[actualBinding.ImageIndex].CopyContent());
            var sampler = expected.Samplers[expectedBinding.SamplerIndex];
            var restoredSampler = actual.Samplers[actualBinding.SamplerIndex];
            Assert.Equal(sampler.WrapU, restoredSampler.WrapU);
            Assert.Equal(sampler.WrapV, restoredSampler.WrapV);
            Assert.Equal(sampler.MinFilter, restoredSampler.MinFilter);
            Assert.Equal(sampler.MagFilter, restoredSampler.MagFilter);
        }
    }

    /// <summary>Enumerates each supported map in a stable order without comparing captions as identities.</summary>
    private static SceneTextureBinding?[] Bindings(SceneMaterial material)
    {
        return
        [
            material.Texture, material.NormalTexture, material.MetallicRoughnessTexture, material.SpecularTexture,
            material.SpecularColorTexture, material.OcclusionTexture, material.EmissiveTexture
        ];
    }

    /// <summary>Gives every map an independently recognizable transform within UV0.</summary>
    private static SceneTextureBinding Binding(int channel)
    {
        return new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(channel * .0625f, .25f), new Vector2(.5f, 1.25f), .125f)
        };
    }

    /// <summary>Creates a lit triangle with all existing material channels and scoped source metadata.</summary>
    private static ModelDocument Document(float index, SceneAlphaMode alpha = SceneAlphaMode.Opaque)
    {
        return new ModelDocument("fixture", "ior",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [GlbImportFixture.Mesh()],
            [
                new SceneMaterial("surface", new Vector4(.25f, .5f, .75f, 1), Binding(0), alpha,
                    unlit: false, extrasJson: SourceExtras)
                {
                    LightingModel = SceneLightingModel.MetallicRoughness, IndexOfRefraction = index,
                    NormalTexture = Binding(1), NormalScale = .75f,
                    MetallicRoughnessTexture = Binding(2), MetallicFactor = .25f, RoughnessFactor = .5f,
                    SpecularTexture = Binding(3), SpecularFactor = .375f,
                    SpecularColorTexture = Binding(4), SpecularColorFactor = new Vector3(2, .5f, .125f),
                    OcclusionTexture = Binding(5), OcclusionStrength = .625f,
                    EmissiveTexture = Binding(6), EmissiveFactor = new Vector3(.125f, .25f, .75f),
                    EmissiveStrength = 3.5f
                }
            ],
            [new SceneImage("image", PngExporter.WritePngToMemory(1, 1, [17, 89, 241, 255]))],
            [
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat,
                    SceneTextureFilter.Nearest, SceneTextureFilter.Linear)
            ]);
    }
}
