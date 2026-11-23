using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks independent emissive color and HDR strength through real GLBs and strict extension admission.</summary>
public sealed class SceneEmissiveStrengthTests
{
    private const string Extension = "KHR_materials_emissive_strength";

    /// <summary>Absent, empty and explicit default extensions retain the multiplier without forcing an extension on export.</summary>
    /// <param name="extensionJson">Null for an absent extension, or an authored default-valued extension object.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("{\"emissiveStrength\":1}")]
    public void DefaultStrengthDoesNotInventAnExtension(string? extensionJson)
    {
        var bytes = GlbImportFixture.Encode(Document(1));
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(bytes).ExtensionsUsed);
        if (extensionJson is not null)
        {
            bytes = EditExtension(bytes, JsonNode.Parse(extensionJson));
        }

        var restored = Import(bytes);
        Assert.Equal(1, restored.Materials[0].EmissiveStrength);
        Assert.Equal(new Vector3(.25f, .5f, .75f), restored.Materials[0].EmissiveFactor);
        Assert.DoesNotContain(Extension, ModelRoot.ParseGLB(GlbImportFixture.Encode(restored)).ExtensionsUsed);
    }

    /// <summary>Zero, subunit and HDR multipliers survive independently of the bounded emissive color and optional texture.</summary>
    /// <param name="strength">The exact authored multiplier.</param>
    /// <param name="mapped">Whether the surface also has an encoded emissive image with explicit sampling.</param>
    [Theory]
    [InlineData(0f, false)]
    [InlineData(.375f, false)]
    [InlineData(8f, false)]
    [InlineData(0f, true)]
    [InlineData(8f, true)]
    public void ColorTextureAndStrengthRoundTripIndependently(float strength, bool mapped)
    {
        var source = Document(strength, mapped);
        var bytes = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Contains(Extension, graph.ExtensionsUsed);
        var channel = graph.LogicalMaterials[0].FindChannel("Emissive")!.Value;
        Assert.Equal(strength, channel.GetFactor("EmissiveStrength"));
        Assert.Equal(new Vector4(.25f, .5f, .75f, 1), channel.Color);
        var restored = Import(bytes);
        var material = restored.Materials[0];
        Assert.Equal(strength, material.EmissiveStrength);
        Assert.Equal(source.Materials[0].EmissiveFactor, material.EmissiveFactor);
        if (mapped)
        {
            var binding = material.EmissiveTexture!.Value;
            Assert.Equal(source.Images[0].CopyContent(), restored.Images[binding.ImageIndex].CopyContent());
            Assert.Equal(SceneTextureWrap.ClampToEdge, restored.Samplers[binding.SamplerIndex].WrapU);
            Assert.Equal(SceneTextureWrap.MirroredRepeat, restored.Samplers[binding.SamplerIndex].WrapV);
            Assert.Equal(SceneTextureFilter.Nearest, restored.Samplers[binding.SamplerIndex].MagFilter);
        }
        else
        {
            Assert.Null(material.EmissiveTexture);
        }

        var secondPass = Import(GlbImportFixture.Encode(restored));
        Assert.Equal(strength, secondPass.Materials[0].EmissiveStrength);
        Assert.Equal(material.EmissiveFactor, secondPass.Materials[0].EmissiveFactor);
    }

    /// <summary>Authored strength remains observable even when a black emissive factor currently suppresses its output.</summary>
    [Fact]
    public void BlackEmissionStillRetainsItsAuthoredStrength()
    {
        var source = Document(3, factor: Vector3.Zero);
        var restored = Import(GlbImportFixture.Encode(source));
        Assert.Equal(Vector3.Zero, restored.Materials[0].EmissiveFactor);
        Assert.Equal(3, restored.Materials[0].EmissiveStrength);
    }

    /// <summary>The represented extension is accepted when the source declares it required.</summary>
    [Fact]
    public void RequiredStrengthExtensionIsSupportedByImporter()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(4)),
            root => root["extensionsRequired"] = new JsonArray(Extension));
        Assert.Equal(4, Import(bytes).Materials[0].EmissiveStrength);
    }

    /// <summary>Strength payloads cannot be attached to node owners and silently disappear.</summary>
    [Fact]
    public void StrengthExtensionOnANodeIsAnExplicitCapabilityFailure()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(1)), root =>
        {
            root["extensionsUsed"] = new JsonArray(Extension);
            root["nodes"]![0]!["extensions"] = new JsonObject { [Extension] = new JsonObject() };
        });
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>The standard prohibits this extension on unlit surfaces, even when its strength equals the default.</summary>
    /// <param name="strength">The source multiplier; prohibition is independent of its value.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(4f)]
    public void UnlitAndEmissiveStrengthCannotCoexist(float strength)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(1, factor: Vector3.Zero)),
            new JsonObject { ["emissiveStrength"] = strength });
        bytes = GlbImportFixture.Edit(bytes, root =>
        {
            root["extensionsUsed"]!.AsArray().Add(JsonValue.Create("KHR_materials_unlit"));
            root["materials"]![0]!["extensions"]!["KHR_materials_unlit"] = new JsonObject();
        });
        Assert.Throws<InvalidDataException>(() => Import(bytes));
    }

    /// <summary>Invalid multipliers fail before clamping, defaulting or emitting a partial scene.</summary>
    /// <param name="literal">A negative, nonnumeric, nonfinite or single-precision-overflow value.</param>
    [Theory]
    [InlineData("-0.1")]
    [InlineData("null")]
    [InlineData("\"2\"")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("1e999")]
    [InlineData("1e40")]
    public void MalformedStrengthFailsExplicitly(string literal)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(1)),
            new JsonObject { ["emissiveStrength"] = JsonNode.Parse(literal) });
        Assert.Throws<InvalidDataException>(() => Import(bytes));
    }

    /// <summary>An extension payload must remain object-shaped instead of becoming an absent multiplier.</summary>
    /// <param name="literal">A nonobject extension payload.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"strength\"")]
    public void MalformedExtensionObjectFailsExplicitly(string literal)
    {
        var bytes = EditExtension(GlbImportFixture.Encode(Document(1)), JsonNode.Parse(literal));
        Assert.Throws<InvalidDataException>(() => Import(bytes));
    }

    /// <summary>Reads actual GLB bytes with test cancellation propagated to the production importer.</summary>
    private static ModelDocument Import(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "emission",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Replaces only the material extension while keeping valid geometry and image storage intact.</summary>
    private static byte[] EditExtension(byte[] bytes, JsonNode? payload)
    {
        return GlbImportFixture.Edit(bytes, root =>
        {
            root["extensionsUsed"] = new JsonArray(Extension);
            root["materials"]![0]!["extensions"] = new JsonObject { [Extension] = payload };
        });
    }

    /// <summary>Creates one lit triangle with optional emissive artwork and distinct wrapping modes.</summary>
    /// <param name="strength">The authored unitless emission multiplier.</param>
    /// <param name="mapped">Whether to bind the fixture image as emissive artwork.</param>
    /// <param name="factor">Optional RGB override; null uses a nonuniform bounded color.</param>
    /// <returns>A fully representable portable scene whose scalar and texture cannot mask each other's loss.</returns>
    private static ModelDocument Document(float strength, bool mapped = false, Vector3? factor = null)
    {
        return new ModelDocument("fixture", "emission",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [GlbImportFixture.Mesh()],
            [
                new SceneMaterial("emission", Vector4.One, unlit: false)
                {
                    LightingModel = SceneLightingModel.MetallicRoughness,
                    EmissiveFactor = factor ?? new Vector3(.25f, .5f, .75f),
                    EmissiveStrength = strength,
                    EmissiveTexture = mapped ? new SceneTextureBinding(0, 0) : null
                }
            ],
            [new SceneImage("emission", PngExporter.WritePngToMemory(1, 1, [17, 89, 241, 255]))],
            [
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat,
                    SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)
            ]);
    }
}
