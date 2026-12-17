// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks ordinary transmission through actual GLB encoding and strict import with independent map identities.</summary>
public sealed class SceneMaterialTransmissionTests
{
    private const string Extension = "KHR_materials_transmission";

    /// <summary>Absent, empty and explicit zero declarations retain the ordinary opaque-material default.</summary>
    /// <param name="payload">Null for no extension, or an extension declaring its default factor.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("{\"transmissionFactor\":0}")]
    public void DefaultsDoNotInventTransmission(string? payload)
    {
        var bytes = GlbImportFixture.Encode(Document());
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(bytes).ExtensionsUsed);
        if (payload is not null)
        {
            bytes = EditExtension(bytes, JsonNode.Parse(payload));
        }

        var restored = Import(bytes);
        Assert.Equal(0, restored.Materials[0].TransmissionFactor);
        Assert.Null(restored.Materials[0].TransmissionTexture);
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(GlbImportFixture.Encode(restored)).ExtensionsUsed);
    }

    /// <summary>Scalar-only factors survive without allocating a texture or changing the other shading channels.</summary>
    /// <param name="factor">An exactly representable nonzero factor.</param>
    [Theory]
    [InlineData(.25f)]
    [InlineData(1f)]
    public void ScalarTransmissionRoundTrips(float factor)
    {
        var bytes = GlbImportFixture.Encode(Document(factor));
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Contains(Extension, graph.ExtensionsUsed);
        Assert.Null(graph.LogicalMaterials[0].FindChannel("Transmission")!.Value.Texture);
        Assert.Equal(factor, Import(bytes).Materials[0].TransmissionFactor);
    }

    /// <summary>Transmission shares image bytes while preserving its sampler, outer UV index and transform override.</summary>
    /// <param name="factor">Zero retains an authored but inactive texture; nonzero enables the red-channel multiplier.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.625f)]
    public void TextureIdentityAndOtherChannelsRoundTrip(float factor)
    {
        var source = Document(factor, true);
        var bytes = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Contains(Extension, graph.ExtensionsUsed);
        Assert.Contains("KHR_texture_transform", graph.ExtensionsRequired);
        Assert.Single(graph.LogicalImages);
        Assert.Equal(2, graph.LogicalTextureSamplers.Count);
        Assert.Equal(2, graph.LogicalTextures.Count);
        var channel = graph.LogicalMaterials[0].FindChannel("Transmission")!.Value;
        Assert.Same(graph.LogicalTextureSamplers[1], channel.TextureSampler);
        Assert.Equal(17, channel.TextureCoordinate);
        Assert.Equal(0, channel.TextureTransform.TextureCoordinateOverride);
        Assert.NotNull(graph.LogicalMaterials[0].FindChannel("SpecularFactor"));

        var restored = Import(bytes);
        Array.Fill(bytes, (byte)0);
        var expected = source.Materials[0];
        var actual = restored.Materials[0];
        Assert.Equal(expected.TransmissionFactor, actual.TransmissionFactor);
        Assert.Equal(expected.TransmissionTexture, actual.TransmissionTexture);
        Assert.Equal(expected.Texture, actual.Texture);
        Assert.Equal(expected.NormalTexture, actual.NormalTexture);
        Assert.Equal(expected.SpecularFactor, actual.SpecularFactor);
        Assert.Equal(expected.IndexOfRefraction, actual.IndexOfRefraction);
        Assert.Equal(source.Images[0].CopyContent(), restored.Images[0].CopyContent());
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices, restored.Meshes[0].Primitives[0].Vertices);
        Assert.Equal(source.Meshes[0].Primitives[0].Indices, restored.Meshes[0].Primitives[0].Indices);
        Assert.Equal(actual.TransmissionTexture,
            Import(GlbImportFixture.Encode(restored)).Materials[0].TransmissionTexture);
    }

    /// <summary>Explicit source extension requirements are accepted alongside the texture-transform requirement.</summary>
    [Fact]
    public void RequiredTransmissionImports()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(.5f, true)), root =>
            root["extensionsRequired"]!.AsArray().Add(JsonValue.Create(Extension)));
        Assert.Equal(.5f, Import(bytes).Materials[0].TransmissionFactor);
    }

    /// <summary>Malformed objects and factors fail before schema normalization can default or clamp their values.</summary>
    /// <param name="payload">An invalid transmission extension.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("true")]
    [InlineData("{\"transmissionFactor\":-1}")]
    [InlineData("{\"transmissionFactor\":1.00000001}")]
    [InlineData("{\"transmissionFactor\":1e999}")]
    [InlineData("{\"transmissionFactor\":1e-50}")]
    [InlineData("{\"transmissionFactor\":1e-999}")]
    [InlineData("{\"transmissionFactor\":-1e-999}")]
    [InlineData("{\"transmissionFactor\":null}")]
    [InlineData("{\"transmissionFactor\":\"0.5\"}")]
    [InlineData("{\"transmissionFactor\":true}")]
    [InlineData("{\"transmissionFactor\":{}}")]
    public void MalformedTransmissionIsRejected(string payload)
    {
        Assert.Throws<InvalidDataException>(() =>
            Import(EditExtension(GlbImportFixture.Encode(Document()), JsonNode.Parse(payload))));
    }

    /// <summary>Malformed or unresolved transmission texture references remain failures even when the factor is zero.</summary>
    /// <param name="texture">An invalid texture-info declaration.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"index\":-1}")]
    [InlineData("{\"index\":1}")]
    [InlineData("{\"index\":0.5}")]
    [InlineData("{\"index\":\"0\"}")]
    [InlineData("{\"index\":0,\"texCoord\":-1}")]
    [InlineData("{\"index\":0,\"texCoord\":null}")]
    [InlineData("{\"index\":0,\"texCoord\":2}")]
    [InlineData("{\"index\":0,\"extensions\":{\"KHR_texture_transform\":{\"texCoord\":2}}}")]
    public void InvalidTextureInfoIsRejected(string texture)
    {
        Assert.Throws<InvalidDataException>(() => Import(EditExtension(GlbImportFixture.Encode(Document()),
            new JsonObject { ["transmissionTexture"] = JsonNode.Parse(texture) })));
    }

    /// <summary>A valid material extension is rejected on other structural owners, including path-shaped property names.</summary>
    /// <param name="placement">The incorrect owner.</param>
    [Theory]
    [InlineData("root")]
    [InlineData("node")]
    [InlineData("pbr")]
    [InlineData("texture")]
    [InlineData("texture-info")]
    [InlineData("fake-material")]
    public void MisplacedTransmissionIsRejected(string placement)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document()), root =>
        {
            var material = root["materials"]![0]!.AsObject();
            var target = placement switch
            {
                "root" => root,
                "node" => root["nodes"]![0]!.AsObject(),
                "pbr" => material["pbrMetallicRoughness"]!.AsObject(),
                "texture" => root["textures"]![0]!.AsObject(),
                "texture-info" => material["pbrMetallicRoughness"]!["baseColorTexture"]!.AsObject(),
                _ => (root["materials[7]"] = new JsonObject()).AsObject()
            };
            target["extensions"] = new JsonObject { [Extension] = new JsonObject() };
        });
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>Unlit excludes transmission even when the extension carries only its inactive default.</summary>
    /// <param name="payload">An otherwise valid transmission declaration.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"transmissionFactor\":0}")]
    [InlineData("{\"transmissionFactor\":0.5}")]
    public void UnlitTransmissionIsRejected(string payload)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(GlbImportFixture.Scene()), JsonNode.Parse(payload));
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("cannot coexist", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The native additive metadata and explicit alpha fallback preserve independent transmission channels.</summary>
    [Fact]
    public void AdditiveCopiesRetainTransmission()
    {
        var source = Document(.375f, true, SceneAlphaMode.Additive);
        var restored = Import(GlbImportFixture.Encode(source));
        Assert.Equal(SceneAlphaMode.Additive, restored.Materials[0].AlphaMode);
        Assert.Equal(source.Materials[0].TransmissionFactor, restored.Materials[0].TransmissionFactor);
        Assert.Equal(source.Materials[0].TransmissionTexture, restored.Materials[0].TransmissionTexture);
        var prepared = SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken);
        Assert.Equal(SceneAlphaMode.Blend, prepared.Materials[0].AlphaMode);
        Assert.Equal(source.Materials[0].TransmissionFactor, prepared.Materials[0].TransmissionFactor);
        Assert.Equal(source.Materials[0].TransmissionTexture, prepared.Materials[0].TransmissionTexture);
    }

    /// <summary>Imports with source ownership independent of the input byte array.</summary>
    private static ModelDocument Import(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "transmission", "fixture-source",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Changes only the material extension while keeping the binary and other material channels intact.</summary>
    private static byte[] EditExtension(byte[] bytes, JsonNode? payload)
    {
        return GlbImportFixture.Edit(bytes, root =>
        {
            var material = root["materials"]![0]!.AsObject();
            var extensions = material["extensions"]?.AsObject() ?? new JsonObject();
            if (material["extensions"] is null)
            {
                material["extensions"] = extensions;
            }

            extensions[Extension] = payload;
            var used = root["extensionsUsed"]?.AsArray() ?? new JsonArray();
            if (root["extensionsUsed"] is null)
            {
                root["extensionsUsed"] = used;
            }

            if (!used.Any(value => value?.GetValue<string>() == Extension))
            {
                used.Add(JsonValue.Create(Extension));
            }
        });
    }

    /// <summary>
    ///     Builds a mapped lit triangle with two equal-valued sampler identities and independently addressed
    ///     transmission.
    /// </summary>
    private static ModelDocument Document(float factor = 0, bool texture = false,
        SceneAlphaMode alpha = SceneAlphaMode.Opaque)
    {
        return new ModelDocument("fixture", "transmission", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [GlbImportFixture.Mesh()],
            [
                new SceneMaterial("surface", Vector4.One, new SceneTextureBinding(0, 0), alpha, unlit: false)
                {
                    LightingModel = SceneLightingModel.MetallicRoughness,
                    IndexOfRefraction = 1.25f,
                    SpecularFactor = .5f,
                    NormalTexture = new SceneTextureBinding(0, 0),
                    TransmissionFactor = factor,
                    TransmissionTexture = texture
                        ? new SceneTextureBinding(0, 1)
                        {
                            TextureCoordinateSet = 17,
                            Transform = new SceneTextureTransform(new Vector2(.25f, -.5f), new Vector2(2, .5f), .125f)
                                { TextureCoordinateOverride = 0 }
                        }
                        : null
                }
            ],
            [new SceneImage("red-data", PngExporter.WritePngToMemory(1, 1, [31, 127, 223, 191]))],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
            ]);
    }
}
