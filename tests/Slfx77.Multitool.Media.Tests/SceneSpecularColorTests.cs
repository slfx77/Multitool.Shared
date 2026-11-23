using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks actual GLB specular color storage, independent strength/color bindings and explicit malformed-input
///     failures.
/// </summary>
public sealed class SceneSpecularColorTests
{
    /// <summary>
    ///     Missing color fields and an empty extension both retain neutral color and do not force an extension on
    ///     re-export.
    /// </summary>
    /// <param name="emptyExtension">Whether the source explicitly contains an otherwise empty specular extension.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbsentColorUsesNeutralDefaultsWithoutInventingMaps(bool emptyExtension)
    {
        var bytes = GlbImportFixture.Encode(Document(Material(Vector3.One)));
        if (emptyExtension)
        {
            bytes = EditSpecular(bytes, extension => extension.Clear());
        }

        var restored =
            SceneGlbImporter.Read(bytes, "defaults", cancellationToken: TestContext.Current.CancellationToken);
        var material = restored.Materials[0];
        Assert.Equal(Vector3.One, material.SpecularColorFactor);
        Assert.Null(material.SpecularColorTexture);
        Assert.Equal(1, material.SpecularFactor);
        Assert.Null(material.SpecularTexture);
        var reencoded = ModelRoot.ParseGLB(GlbImportFixture.Encode(restored));
        Assert.DoesNotContain("KHR_materials_specular", reencoded.ExtensionsUsed);
    }

    /// <summary>A scalar-only RGB factor survives without textures, including zero and greater-than-one components.</summary>
    /// <param name="red">The authored red multiplier, which must not be clamped to one.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.25f)]
    [InlineData(2.5f)]
    public void ColorFactorAndIndependentStrengthRoundTripWithoutTextures(float red)
    {
        var expected = new Vector3(red, .75f, 1.5f);
        var material = new SceneMaterial("color", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, SpecularColorFactor = expected, SpecularFactor = .375f
        };
        var bytes = GlbImportFixture.Encode(Document(material));
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Contains("KHR_materials_specular", graph.ExtensionsUsed);
        Assert.Equal(new Vector4(expected, 1), Channel(graph, "SpecularColor").Color);
        Assert.Equal(.375f, Channel(graph, "SpecularFactor").GetFactor("SpecularFactor"));
        Assert.Null(Channel(graph, "SpecularColor").Texture);
        var restored = SceneGlbImporter.Read(bytes, "factor", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, restored.Materials[0].SpecularColorFactor);
        Assert.Equal(.375f, restored.Materials[0].SpecularFactor);
        Assert.Null(restored.Materials[0].SpecularColorTexture);
        Assert.Equal(new Vector4(expected, 1),
            Channel(ModelRoot.ParseGLB(GlbImportFixture.Encode(restored)), "SpecularColor").Color);
    }

    /// <summary>
    ///     Strength alpha and color RGB retain separate image bytes, sampling rules, UV domains and multipliers across
    ///     two GLB passes.
    /// </summary>
    [Fact]
    public void ColorAndStrengthPreserveIndependentImagesSamplersAndCoordinates()
    {
        var material = new SceneMaterial("independent", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            SpecularFactor = .625f,
            SpecularTexture = new SceneTextureBinding(0, 0),
            SpecularColorFactor = new Vector3(2f, .5f, .125f),
            SpecularColorTexture = new SceneTextureBinding(1, 1) { TextureCoordinateSet = 1 }
        };
        var source = Document(material);
        var bytes = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        AssertBindings(graph);
        var restored =
            SceneGlbImporter.Read(bytes, "independent", cancellationToken: TestContext.Current.CancellationToken);
        var color = restored.Materials[0].SpecularColorTexture!.Value;
        var strength = restored.Materials[0].SpecularTexture!.Value;
        Assert.NotEqual(strength.ImageIndex, color.ImageIndex);
        Assert.NotEqual(strength.SamplerIndex, color.SamplerIndex);
        Assert.Equal(0, strength.TextureCoordinateSet);
        Assert.Equal(1, color.TextureCoordinateSet);
        Assert.Equal(source.Images[0].CopyContent(), restored.Images[strength.ImageIndex].CopyContent());
        Assert.Equal(source.Images[1].CopyContent(), restored.Images[color.ImageIndex].CopyContent());
        Assert.Equal(material.SpecularColorFactor, restored.Materials[0].SpecularColorFactor);
        Assert.Equal(material.SpecularFactor, restored.Materials[0].SpecularFactor);
        Assert.Equal(source.Meshes[0].Primitives[0].AdditionalTextureCoordinates[0].Values,
            restored.Meshes[0].Primitives[0].AdditionalTextureCoordinates[0].Values);
        AssertBindings(ModelRoot.ParseGLB(GlbImportFixture.Encode(restored)));
    }

    /// <summary>Malformed authored RGB fields fail import rather than becoming white or a clamped approximation.</summary>
    /// <param name="json">A malformed component count, negative value or nonnumeric factor.</param>
    [Theory]
    [InlineData("[-0.1,1,1]")]
    [InlineData("[1,-0.1,1]")]
    [InlineData("[1,1,-0.1]")]
    [InlineData("[1,1]")]
    [InlineData("[1,1,1,1]")]
    [InlineData("[1,\"red\",1]")]
    public void MalformedAuthoredColorFailsExplicitly(string json)
    {
        var bytes = EditSpecular(GlbImportFixture.Encode(Document(Material(Vector3.One))),
            extension => extension["specularColorFactor"] = JsonNode.Parse(json));
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "bad-color",
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unlit imported materials cannot silently discard authored color factors or maps.</summary>
    /// <param name="mapped">Whether a color texture accompanies neutral RGB instead of an active RGB factor.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnlitImportedColorIsAnExplicitCapabilityFailure(bool mapped)
    {
        var source = Document(new SceneMaterial("color", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            SpecularColorFactor = mapped ? Vector3.One : new Vector3(.5f),
            SpecularColorTexture = mapped ? new SceneTextureBinding(1, 1) { TextureCoordinateSet = 1 } : null
        });
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(source), root =>
        {
            root["extensionsUsed"]!.AsArray().Add(JsonValue.Create("KHR_materials_unlit"));
            root["materials"]![0]!["extensions"]!["KHR_materials_unlit"] = new JsonObject();
        });
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, "unlit-color",
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The color channel alone still requires its selected authored coordinates, including UV0.</summary>
    /// <param name="coordinates">The missing source coordinate set selected by the color texture.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ColorTextureCannotInventAnAbsentCoordinateDomain(int coordinates)
    {
        var material = new SceneMaterial("color", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            SpecularColorTexture = new SceneTextureBinding(1, 1) { TextureCoordinateSet = coordinates }
        };
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(material)), root =>
        {
            var attributes = root["meshes"]![0]!["primitives"]![0]!["attributes"]!.AsObject();
            attributes.Remove("TEXCOORD_" + coordinates);
            if (coordinates == 0)
            {
                attributes.Remove("TEXCOORD_1");
            }
        });
        var error = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "missing-color-uv",
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("TEXCOORD_" + coordinates, error.Message, StringComparison.Ordinal);
    }

    /// <summary>Checks the serialized channels against distinct expected images and wrap/filter policies.</summary>
    private static void AssertBindings(ModelRoot graph)
    {
        var color = Channel(graph, "SpecularColor");
        var strength = Channel(graph, "SpecularFactor");
        Assert.NotSame(color.Texture!.PrimaryImage, strength.Texture!.PrimaryImage);
        Assert.Equal(1, color.TextureCoordinate);
        Assert.Equal(0, strength.TextureCoordinate);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, color.TextureSampler!.WrapS);
        Assert.Equal(TextureWrapMode.MIRRORED_REPEAT, color.TextureSampler.WrapT);
        Assert.Equal(TextureMipMapFilter.LINEAR_MIPMAP_LINEAR, color.TextureSampler.MinFilter);
        Assert.Equal(TextureInterpolationFilter.LINEAR, color.TextureSampler.MagFilter);
        Assert.Equal(TextureWrapMode.REPEAT, strength.TextureSampler!.WrapS);
        Assert.Equal(TextureMipMapFilter.NEAREST, strength.TextureSampler.MinFilter);
        Assert.Equal(TextureInterpolationFilter.NEAREST, strength.TextureSampler.MagFilter);
        Assert.Equal(new Vector4(2f, .5f, .125f, 1), color.Color);
        Assert.Equal(.625f, strength.GetFactor("SpecularFactor"));
    }

    /// <summary>Gets the exact extension channel rather than identifying it by texture name.</summary>
    private static MaterialChannel Channel(ModelRoot model, string key)
    {
        return model.LogicalMaterials[0].FindChannel(key)!.Value;
    }

    /// <summary>Creates a PBR surface with no maps for absent-field and malformed-field cases.</summary>
    private static SceneMaterial Material(Vector3 factor)
    {
        return new SceneMaterial("factor", Vector4.One, unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness, SpecularColorFactor = factor };
    }

    /// <summary>Edits only the specular extension while preserving the real binary geometry and image chunks.</summary>
    private static byte[] EditSpecular(byte[] bytes, Action<JsonObject> edit)
    {
        return GlbImportFixture.Edit(bytes, root =>
        {
            root["extensionsUsed"] = new JsonArray("KHR_materials_specular");
            var extension = new JsonObject();
            edit(extension);
            root["materials"]![0]!["extensions"] = new JsonObject { ["KHR_materials_specular"] = extension };
        });
    }

    /// <summary>
    ///     Creates valid distinct PNGs and two UV domains so sampler, image and coordinate transpositions remain
    ///     observable.
    /// </summary>
    private static ModelDocument Document(SceneMaterial material)
    {
        return new ModelDocument("fixture", "specular-color",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                        [
                            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                        ], [0, 1, 2], 0,
                        additionalTextureCoordinates:
                        [
                            new SceneTextureCoordinates([Vector2.One, Vector2.UnitY, Vector2.UnitX],
                                TestContext.Current.CancellationToken)
                        ])
                ])
            ], [material],
            [
                new SceneImage("strength", PngExporter.WritePngToMemory(1, 1, [17, 89, 241, 63])),
                new SceneImage("color", PngExporter.WritePngToMemory(1, 1, [181, 97, 35, 127]))
            ],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                    SceneTextureFilter.Nearest),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat,
                    SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear)
            ]);
    }
}
