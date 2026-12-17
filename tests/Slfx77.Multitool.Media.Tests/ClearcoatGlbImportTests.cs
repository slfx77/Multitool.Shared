// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks clearcoat GLB admission before defaults, scalar rounding or map decoding can erase source errors.</summary>
public sealed class ClearcoatGlbImportTests
{
    internal const string Extension = "KHR_materials_clearcoat";

    /// <summary>Absent and explicitly empty clearcoat retain the ordinary portable defaults without forcing export metadata.</summary>
    /// <param name="payload">Null for an absent extension or a default-valued extension object.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("{\"clearcoatFactor\":0,\"clearcoatRoughnessFactor\":0}")]
    public void DefaultsRemainInactive(string? payload)
    {
        var bytes = GlbImportFixture.Encode(Document(OrdinaryMaterial()));
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(bytes).ExtensionsUsed);
        if (payload is not null)
        {
            bytes = EditExtension(bytes, JsonNode.Parse(payload));
        }

        var restored = Read(bytes);
        var material = restored.Materials[0];
        Assert.Equal(0f, material.ClearcoatFactor);
        Assert.Equal(0f, material.ClearcoatRoughnessFactor);
        Assert.Equal(1f, material.ClearcoatNormalScale);
        Assert.Null(material.ClearcoatTexture);
        Assert.Null(material.ClearcoatRoughnessTexture);
        Assert.Null(material.ClearcoatNormalTexture);
        Assert.False(material.HasClearcoat);
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(GlbImportFixture.Encode(restored)).ExtensionsUsed);
    }

    /// <summary>A source can require clearcoat while retaining all independent maps and the existing transform requirement.</summary>
    [Fact]
    public void RequiredClearcoatImportsWithEveryIndependentBinding()
    {
        var source = Document(CoatedMaterial());
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(source), root =>
        {
            var required = (root["extensionsRequired"] ??= new JsonArray()).AsArray();
            if (!required.Any(item => item?.GetValue<string>() == Extension))
            {
                required.Add(JsonValue.Create(Extension));
            }
        });
        var restored = Read(bytes);
        Array.Fill(bytes, (byte)0);
        AssertAppearance(source, 0, restored, 0);
        Assert.Equal("fixture:clearcoat", restored.SourceIdentity);
    }

    /// <summary>Malformed factors cannot be silently defaulted, clamped or rounded to zero or one.</summary>
    /// <param name="payload">An invalid extension object, factor or normal-map scale.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"clearcoatFactor\":-0.01}")]
    [InlineData("{\"clearcoatFactor\":1.00000001}")]
    [InlineData("{\"clearcoatFactor\":1e999}")]
    [InlineData("{\"clearcoatFactor\":1e-50}")]
    [InlineData("{\"clearcoatRoughnessFactor\":-1e-999}")]
    [InlineData("{\"clearcoatRoughnessFactor\":null}")]
    [InlineData("{\"clearcoatRoughnessFactor\":\"0.5\"}")]
    [InlineData("{\"clearcoatRoughnessFactor\":true}")]
    [InlineData("{\"clearcoatNormalTexture\":{\"index\":0,\"scale\":1e999}}")]
    [InlineData("{\"clearcoatNormalTexture\":{\"index\":0,\"scale\":null}}")]
    public void MalformedClearcoatFailsAsInvalidInput(string payload)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(OrdinaryMaterial())), JsonNode.Parse(payload));
        Assert.Throws<InvalidDataException>(() => Read(bytes));
    }

    /// <summary>Each role requires its own valid texture reference and effective UV domain, even with a zero factor.</summary>
    /// <param name="texture">The invalid texture-info object substituted into each clearcoat role.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"index\":999}")]
    [InlineData("{\"index\":0.5}")]
    [InlineData("{\"index\":0,\"texCoord\":2}")]
    [InlineData("{\"index\":0,\"extensions\":{\"KHR_texture_transform\":{\"texCoord\":2}}}")]
    public void InvalidMapInfoFailsEveryClearcoatRole(string texture)
    {
        var original = GlbImportFixture.Encode(Document(OrdinaryMaterial()));
        foreach (var role in new[] { "clearcoatTexture", "clearcoatRoughnessTexture", "clearcoatNormalTexture" })
        {
            var bytes = EditExtension(original, new JsonObject { [role] = JsonNode.Parse(texture) });
            Assert.Throws<InvalidDataException>(() => Read(bytes));
        }
    }

    /// <summary>Unlit remains incompatible even when clearcoat's extension carries only its default values.</summary>
    /// <param name="payload">An otherwise valid empty or active extension declaration.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"clearcoatFactor\":0.5}")]
    public void UnlitConflictIsNeverNormalizedAway(string payload)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(OrdinaryMaterial())), JsonNode.Parse(payload));
        bytes = GlbImportFixture.Edit(bytes, root =>
        {
            root["materials"]![0]!["extensions"]!["KHR_materials_unlit"] = new JsonObject();
            root["extensionsUsed"]!.AsArray().Add(JsonValue.Create("KHR_materials_unlit"));
        });
        var failure = Assert.Throws<InvalidDataException>(() => Read(bytes));
        Assert.Contains("cannot coexist", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Clearcoat normals need explicit NORMAL and TANGENT evidence when no base normal map supplies a basis path.</summary>
    /// <param name="attribute">The authored basis attribute removed from an otherwise valid real GLB.</param>
    [Theory]
    [InlineData("NORMAL")]
    [InlineData("TANGENT")]
    public void CoatNormalRequiresAuthoredBasisWithoutBaseNormal(string attribute)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(CoatedMaterial())), root =>
            root["meshes"]![0]!["primitives"]![0]!["attributes"]!.AsObject().Remove(attribute));
        Assert.Throws<InvalidDataException>(() => Read(bytes));
    }

    /// <summary>An authored base normal map permits the existing computed-tangent path without becoming the coat map.</summary>
    [Fact]
    public void BaseNormalMapPermitsMissingTangentsAndRetainsIndependentCoatNormal()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(CoatedMaterial())), root =>
        {
            root["meshes"]![0]!["primitives"]![0]!["attributes"]!.AsObject().Remove("TANGENT");
            var baseTexture = root["materials"]![0]!["pbrMetallicRoughness"]!["baseColorTexture"]!["index"]!
                .GetValue<int>();
            root["materials"]![0]!["normalTexture"] = new JsonObject { ["index"] = baseTexture, ["scale"] = .75f };
        });
        var restored = Read(bytes);
        var material = restored.Materials[0];
        Assert.Null(restored.Meshes[0].Primitives[0].Tangents);
        Assert.Equal(material.Texture, material.NormalTexture);
        Assert.NotEqual(material.NormalTexture, material.ClearcoatNormalTexture);
        Assert.Equal(.75f, material.NormalScale);
        Assert.Equal(-2f, material.ClearcoatNormalScale);
    }

    /// <summary>Creates a lit base appearance without declaring any clearcoat values.</summary>
    /// <returns>The unchanged ordinary material used for malformed and default GLB fixtures.</returns>
    internal static SceneMaterial OrdinaryMaterial()
    {
        return new SceneMaterial("ordinary", new Vector4(.25f, .5f, .75f, .875f), new SceneTextureBinding(0, 0),
                unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness, RoughnessFactor = .75f };
    }

    /// <summary>Creates all six clearcoat fields with distinct images, samplers, coordinate selections and transforms.</summary>
    /// <returns>A complete portable clearcoat material with an independently authored base surface.</returns>
    internal static SceneMaterial CoatedMaterial()
    {
        return new SceneMaterial("coated", new Vector4(.25f, .5f, .75f, .875f), new SceneTextureBinding(0, 0),
            unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, RoughnessFactor = .75f,
            ClearcoatFactor = .625f, ClearcoatRoughnessFactor = .375f, ClearcoatNormalScale = -2,
            ClearcoatTexture = new SceneTextureBinding(1, 2)
            {
                TextureCoordinateSet = 17,
                Transform = new SceneTextureTransform(new Vector2(.25f, -.5f), new Vector2(2, .5f), .125f)
                    { TextureCoordinateOverride = 0 }
            },
            ClearcoatRoughnessTexture = new SceneTextureBinding(2, 3)
            {
                TextureCoordinateSet = 1,
                Transform = new SceneTextureTransform(new Vector2(-.125f, .25f), new Vector2(.75f, 1.25f), -.25f)
            },
            ClearcoatNormalTexture = new SceneTextureBinding(3, 1)
            {
                Transform = new SceneTextureTransform(new Vector2(0, .375f), new Vector2(1, -1), .5f)
                    { TextureCoordinateOverride = 1 }
            }
        };
    }

    /// <summary>Creates a complete UV0/UV1 triangle with authored tangent evidence and four distinct encoded images.</summary>
    /// <param name="material">The immutable appearance to use.</param>
    /// <param name="animation">Optional property animation retained by the complete writer fixture.</param>
    /// <returns>A small actual exporter input with no native resources.</returns>
    internal static ModelDocument Document(SceneMaterial material, SceneAnimation? animation = null)
    {
        var vertices = new[]
        {
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        };
        var primitive = new ScenePrimitive("triangle", vertices, [2, 0, 1], 0,
            tangents: new SceneTangents([new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1)]),
            additionalTextureCoordinates: [new SceneTextureCoordinates([Vector2.UnitY, Vector2.Zero, Vector2.UnitX])]);
        return new ModelDocument("fixture", "clearcoat", [new SceneDefinition("scene", [0])],
            [new SceneNode("triangle", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material],
            [
                new SceneImage("base", PngExporter.WritePngToMemory(1, 1, [17, 29, 43, 255])),
                new SceneImage("intensity", PngExporter.WritePngToMemory(1, 1, [61, 79, 97, 255])),
                new SceneImage("roughness", PngExporter.WritePngToMemory(1, 1, [109, 127, 149, 255])),
                new SceneImage("normal", PngExporter.WritePngToMemory(1, 1, [131, 139, 251, 255]))
            ],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat)
            ],
            animation is null ? [] : [animation]);
    }

    /// <summary>Reads through the application-facing importer with owned bytes and stable source provenance.</summary>
    /// <param name="bytes">The complete GLB framing and content.</param>
    /// <returns>The independently owned imported scene.</returns>
    internal static ModelDocument Read(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "clearcoat", "fixture:clearcoat",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Changes only the material extension and its used declaration while preserving binary storage.</summary>
    /// <param name="bytes">The baseline actual GLB.</param>
    /// <param name="payload">The exact valid or malformed extension value.</param>
    /// <returns>A freshly framed GLB retaining every unrelated source field.</returns>
    internal static byte[] EditExtension(byte[] bytes, JsonNode? payload)
    {
        return GlbImportFixture.Edit(bytes, root =>
        {
            var material = root["materials"]![0]!;
            var extensions = (material["extensions"] ??= new JsonObject()).AsObject();
            extensions[Extension] = payload;
            var used = (root["extensionsUsed"] ??= new JsonArray()).AsArray();
            if (!used.Any(value => value?.GetValue<string>() == Extension))
            {
                used.Add(JsonValue.Create(Extension));
            }
        });
    }

    /// <summary>
    ///     Checks material values and bound payload identities without assuming resource-array numbering survives
    ///     lowering.
    /// </summary>
    /// <param name="expected">The original scene.</param>
    /// <param name="expectedIndex">Its original material index.</param>
    /// <param name="actual">The imported scene.</param>
    /// <param name="actualIndex">The corresponding output material index.</param>
    internal static void AssertAppearance(ModelDocument expected, int expectedIndex, ModelDocument actual,
        int actualIndex)
    {
        var left = expected.Materials[expectedIndex];
        var right = actual.Materials[actualIndex];
        Assert.Equal(left.BaseColor, right.BaseColor);
        Assert.Equal(left.RoughnessFactor, right.RoughnessFactor);
        Assert.Equal(left.ClearcoatFactor, right.ClearcoatFactor);
        Assert.Equal(left.ClearcoatRoughnessFactor, right.ClearcoatRoughnessFactor);
        Assert.Equal(left.ClearcoatNormalScale, right.ClearcoatNormalScale);
        AssertBinding(left.Texture, right.Texture);
        AssertBinding(left.ClearcoatTexture, right.ClearcoatTexture);
        AssertBinding(left.ClearcoatRoughnessTexture, right.ClearcoatRoughnessTexture);
        AssertBinding(left.ClearcoatNormalTexture, right.ClearcoatNormalTexture);

        // <summary>Checks optional binding presence and equivalent UV transforms, image bytes and sampler values across the captured source and imported documents.</summary>
        // <param name="original">The optional source material binding.</param>
        // <param name="restored">The corresponding optional imported binding; image and sampler indices are resolved in its own document.</param>
        // <remarks>A missing transform is compared as identity; resource indices need not remain equal after import.</remarks>
        void AssertBinding(SceneTextureBinding? original, SceneTextureBinding? restored)
        {
            Assert.Equal(original.HasValue, restored.HasValue);
            if (original is not { } a || restored is not { } b)
            {
                return;
            }

            Assert.Equal(a.TextureCoordinateSet, b.TextureCoordinateSet);
            Assert.Equal(a.Transform ?? SceneTextureTransform.Identity, b.Transform ?? SceneTextureTransform.Identity);
            Assert.Equal(expected.Images[a.ImageIndex].CopyContent(), actual.Images[b.ImageIndex].CopyContent());
            Assert.Equal(expected.Samplers[a.SamplerIndex], actual.Samplers[b.SamplerIndex]);
        }
    }
}
