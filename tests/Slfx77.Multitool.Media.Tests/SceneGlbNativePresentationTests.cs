using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises native presentation through real shared-exporter GLBs and the production importer.</summary>
public sealed class SceneGlbNativePresentationTests
{
    private const string NodeProtocol = "multitoolNodePresentation";
    private const string MaterialProtocol = "multitoolMaterialPresentation";

    private const string SourceExtras =
        "{\"source\":{\"id\":37,\"historical\":{\"multitoolBlend\":\"opaque annotation\"}},\"labels\":[\"kept\",\"ordered\"]}";

    private const string GroupIdentity = " source:group/37 ";
    private const double Period = 0.123456789012345;

    /// <summary>
    ///     Sky, all supported billboard modes and complete flipbook membership retain their exact independent placement
    ///     data.
    /// </summary>
    /// <param name="billboard">The authored orientation policy.</param>
    [Theory]
    [InlineData(SceneBillboardMode.None)]
    [InlineData(SceneBillboardMode.AxialY)]
    [InlineData(SceneBillboardMode.CameraPlane)]
    public void NativeNodeEffectsRoundTripWithoutChangingPlacementOrSourceExtras(SceneBillboardMode billboard)
    {
        var source = Document(billboard);
        var restored = Import(GlbImportFixture.Encode(source));
        Assert.Equal(3, restored.Nodes.Count);
        for (var index = 0; index < 2; index++)
        {
            var node = restored.Nodes[index];
            Assert.NotNull(node.Presentation);
            Assert.True(node.Presentation.IsSky);
            Assert.Equal(billboard, node.Presentation.Billboard);
            var flipbook = node.Presentation.Flipbook;
            Assert.NotNull(flipbook);
            Assert.Equal(GroupIdentity, flipbook.GroupIdentity);
            Assert.Equal(index, flipbook.FrameIndex);
            Assert.Equal(2, flipbook.FrameCount);
            Assert.Equal(Period, flipbook.PeriodSeconds);
            Assert.Equal(source.Nodes[index].LocalTransform, node.LocalTransform);
            Assert.Equal(0, node.MeshIndex);
            AssertSourceExtras(node.ExtrasJson);
        }

        Assert.Null(restored.Nodes[2].Presentation);
        Assert.Equal(source.Nodes[2].LocalTransform, restored.Nodes[2].LocalTransform);
        AssertSourceExtras(restored.Nodes[2].ExtrasJson);
        Assert.Single(restored.Meshes);
        Assert.Equal(SceneAlphaMode.Opaque, restored.Materials[0].AlphaMode);
    }

    /// <summary>
    ///     Additive and subtractive decoding retain every standard scalar and all seven independently addressed image,
    ///     sampler and UV bindings.
    /// </summary>
    /// <param name="mode">The native effect policy under test.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Additive)]
    [InlineData(SceneAlphaMode.Subtractive)]
    public void NativePolicyPreservesLitMapsSpecularRgbAndIndependentUvSets(SceneAlphaMode mode)
    {
        var material = new SceneMaterial("lit effect", new Vector4(.2f, .4f, .6f, .8f), Binding(0, 0, 0),
            mode, doubleSided: true, unlit: false, extrasJson: SourceExtras)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            NormalTexture = Binding(1, 0, 0), NormalScale = .75f,
            MetallicRoughnessTexture = Binding(0, 1, 0), MetallicFactor = .25f, RoughnessFactor = .5f,
            SpecularTexture = Binding(0, 0, 1), SpecularFactor = .375f,
            SpecularColorTexture = Binding(1, 1, 1), SpecularColorFactor = new Vector3(2f, .5f, .125f),
            OcclusionTexture = Binding(1, 1, 0), OcclusionStrength = .625f,
            EmissiveTexture = Binding(1, 0, 1), EmissiveFactor = new Vector3(.1f, .3f, .7f), EmissiveStrength = 7.5f
        };
        var source = Document(material: material);
        var restored = Import(GlbImportFixture.Encode(source));
        var actual = restored.Materials[0];
        Assert.Equal(mode, actual.AlphaMode);
        Assert.Equal(material.Name, actual.Name);
        Assert.Equal(material.BaseColor, actual.BaseColor);
        Assert.Equal(material.AlphaCutoff, actual.AlphaCutoff);
        Assert.Equal(material.DoubleSided, actual.DoubleSided);
        Assert.Equal(material.Unlit, actual.Unlit);
        Assert.Equal(material.LightingModel, actual.LightingModel);
        Assert.Equal(material.NormalScale, actual.NormalScale);
        Assert.Equal(material.MetallicFactor, actual.MetallicFactor);
        Assert.Equal(material.RoughnessFactor, actual.RoughnessFactor);
        Assert.Equal(material.SpecularFactor, actual.SpecularFactor);
        Assert.Equal(material.SpecularColorFactor, actual.SpecularColorFactor);
        Assert.Equal(material.OcclusionStrength, actual.OcclusionStrength);
        Assert.Equal(material.EmissiveFactor, actual.EmissiveFactor);
        Assert.Equal(material.EmissiveStrength, actual.EmissiveStrength);
        var expectedBindings = new[]
        {
            material.Texture, material.NormalTexture, material.MetallicRoughnessTexture,
            material.SpecularTexture, material.SpecularColorTexture, material.OcclusionTexture, material.EmissiveTexture
        };
        var actualBindings = new[]
        {
            actual.Texture, actual.NormalTexture, actual.MetallicRoughnessTexture,
            actual.SpecularTexture, actual.SpecularColorTexture, actual.OcclusionTexture, actual.EmissiveTexture
        };
        for (var index = 0; index < expectedBindings.Length; index++)
        {
            Assert.NotNull(actualBindings[index]);
            var expected = expectedBindings[index]!.Value;
            var binding = actualBindings[index]!.Value;
            Assert.Equal(expected.TextureCoordinateSet, binding.TextureCoordinateSet);
            Assert.Equal(source.Images[expected.ImageIndex].CopyContent(),
                restored.Images[binding.ImageIndex].CopyContent());
            var expectedSampler = source.Samplers[expected.SamplerIndex];
            var actualSampler = restored.Samplers[binding.SamplerIndex];
            Assert.Equal(expectedSampler.WrapU, actualSampler.WrapU);
            Assert.Equal(expectedSampler.WrapV, actualSampler.WrapV);
            Assert.Equal(expectedSampler.MinFilter, actualSampler.MinFilter);
            Assert.Equal(expectedSampler.MagFilter, actualSampler.MagFilter);
        }

        AssertSourceExtras(actual.ExtrasJson);
        var secondPass = Import(GlbImportFixture.Encode(restored));
        Assert.Equal(mode, secondPass.Materials[0].AlphaMode);
        Assert.Equal(material.EmissiveStrength, secondPass.Materials[0].EmissiveStrength);
        Assert.Equal(Period, secondPass.Nodes[0].Presentation!.Flipbook!.PeriodSeconds);
    }

    /// <summary>Recognized node and material records cannot be interpreted using an unsupported revision.</summary>
    /// <param name="collection">The precise metadata owner.</param>
    /// <param name="protocol">The recognized versioned record.</param>
    [Theory]
    [InlineData("nodes", NodeProtocol)]
    [InlineData("materials", MaterialProtocol)]
    public void UnsupportedRevisionFailsExplicitly(string collection, string protocol)
    {
        var bytes = EditProtocol(collection, protocol, metadata => metadata["version"] = 2);
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>An unknown orientation policy cannot silently become an ordinary placement or another billboard mode.</summary>
    [Fact]
    public void UnsupportedBillboardPolicyFailsExplicitly()
    {
        var bytes = EditProtocol("nodes", NodeProtocol, metadata => metadata["billboard"] = "spherical");
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>
    ///     Changing a rendering equation, pass, fallback or depth rule is declined instead of flattened into additive
    ///     blending.
    /// </summary>
    /// <param name="field">The authored policy to change.</param>
    /// <param name="json">A validly typed policy the native renderer cannot reproduce.</param>
    [Theory]
    [InlineData("sourceColorFactor", "\"one\"")]
    [InlineData("destinationAlphaFactor", "\"zero\"")]
    [InlineData("colorOperation", "\"subtract\"")]
    [InlineData("depthWrite", "true")]
    [InlineData("renderPass", "\"before-transparency\"")]
    [InlineData("interchangeFallback", "\"OPAQUE\"")]
    public void UnsupportedAdditivePolicyFailsExplicitly(string field, string json)
    {
        var bytes = EditProtocol("materials", MaterialProtocol, metadata => metadata[field] = JsonNode.Parse(json));
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>
    ///     A record that mixes the additive and subtractive equations, or names another mode, is declined instead of read
    ///     as either effect.
    /// </summary>
    /// <param name="mode">The exported effect policy whose record is edited.</param>
    /// <param name="field">The authored policy to change.</param>
    /// <param name="json">A validly typed value belonging to the other effect or to no effect.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Subtractive, "colorOperation", "\"add\"")]
    [InlineData(SceneAlphaMode.Subtractive, "sourceAlphaFactor", "\"one\"")]
    [InlineData(SceneAlphaMode.Additive, "colorOperation", "\"reverse-subtract\"")]
    [InlineData(SceneAlphaMode.Additive, "sourceAlphaFactor", "\"zero\"")]
    [InlineData(SceneAlphaMode.Subtractive, "alphaMode", "\"multiply\"")]
    [InlineData(SceneAlphaMode.Subtractive, "depthWrite", "true")]
    public void MixedEffectPolicyFailsExplicitly(SceneAlphaMode mode, string field, string json)
    {
        var bytes = EditProtocol("materials", MaterialProtocol, metadata => metadata[field] = JsonNode.Parse(json),
            mode);
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>An effect record over a standard material that is not BLEND is malformed for either effect.</summary>
    /// <param name="mode">The exported effect policy whose standard fallback is edited.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Additive)]
    [InlineData(SceneAlphaMode.Subtractive)]
    public void EffectRecordWithoutBlendFallbackFailsAsInvalidData(SceneAlphaMode mode)
    {
        var bytes = GlbImportFixture.Edit(Effect(mode), root => root["materials"]![0]!["alphaMode"] = "OPAQUE");
        Assert.Throws<InvalidDataException>(() => Import(bytes));
    }

    /// <summary>Known flipbook fields reject invalid source identity, incomplete fields and invalid frame domains.</summary>
    /// <param name="field">The malformed required field.</param>
    /// <param name="json">Its replacement, or null to remove it.</param>
    [Theory]
    [InlineData("groupIdentity", "\"   \"")]
    [InlineData("groupIdentity", "37")]
    [InlineData("frameIndex", "2")]
    [InlineData("frameCount", null)]
    [InlineData("periodSeconds", "0")]
    public void MalformedFlipbookMetadataFailsAsInvalidData(string field, string? json)
    {
        var bytes = EditProtocol("nodes", NodeProtocol, metadata =>
        {
            var flipbook = metadata["flipbook"]!.AsObject();
            if (json is null)
            {
                flipbook.Remove(field);
            }
            else
            {
                flipbook[field] = JsonNode.Parse(json);
            }
        });
        Assert.Throws<InvalidDataException>(() => Import(bytes));
    }

    /// <summary>Duplicate semantic members are rejected before JSON last-member selection can hide a conflicting policy.</summary>
    [Fact]
    public void DuplicatePresentationMemberFailsAsInvalidData()
    {
        var bytes = GlbImportFixture.Encode(Document());
        var length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12)));
        var json = SceneJson.Serialize(JsonNode.Parse(bytes.AsSpan(20, length))!);
        var edited = json.Replace("\"isSky\":true", "\"isSky\":false,\"isSky\":true", StringComparison.Ordinal);
        Assert.NotEqual(json, edited);
        Assert.Throws<InvalidDataException>(() => Import(GlbImportFixture.ReplaceJson(bytes, edited)));
    }

    /// <summary>Reads the actual binary scene using the cancellation-aware public import entry point.</summary>
    private static ModelDocument Import(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "native-effects",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Mutates one exporter-authored protocol while preserving real binary geometry, textures and unrelated metadata.</summary>
    /// <param name="collection">The precise metadata owner.</param>
    /// <param name="protocol">The recognized versioned record.</param>
    /// <param name="edit">The change applied to the record.</param>
    /// <param name="mode">The exported material's effect policy.</param>
    /// <returns>The edited GLB.</returns>
    private static byte[] EditProtocol(string collection, string protocol, Action<JsonObject> edit,
        SceneAlphaMode mode = SceneAlphaMode.Additive)
    {
        return GlbImportFixture.Edit(Effect(mode),
            root => edit(root[collection]![0]!["extras"]![protocol]!.AsObject()));
    }

    /// <summary>Encodes the shared fixture with one unlit effect material.</summary>
    /// <param name="mode">Additive or Subtractive.</param>
    /// <returns>The exporter's GLB, carrying the material presentation record.</returns>
    private static byte[] Effect(SceneAlphaMode mode)
    {
        return GlbImportFixture.Encode(Document(material:
            new SceneMaterial("effect", Vector4.One, alphaMode: mode, extrasJson: SourceExtras)));
    }

    /// <summary>Checks opaque authored annotations separately from the restored rendering record.</summary>
    private static void AssertSourceExtras(string? json)
    {
        var extras = JsonNode.Parse(json!)!["glTFExtras"]!;
        var expected = JsonNode.Parse(SourceExtras)!;
        Assert.True(JsonNode.DeepEquals(expected["source"], extras["source"]));
        Assert.True(JsonNode.DeepEquals(expected["labels"], extras["labels"]));
    }

    /// <summary>Creates one binding with independently selected image, sampler and UV domain.</summary>
    private static SceneTextureBinding Binding(int image, int sampler, int uv)
    {
        return new SceneTextureBinding(image, sampler) { TextureCoordinateSet = uv };
    }

    /// <summary>
    ///     Creates a complete two-frame group, an ordinary shared-mesh placement and two distinct image/sampler/UV
    ///     domains.
    /// </summary>
    private static ModelDocument Document(SceneBillboardMode billboard = SceneBillboardMode.None,
        SceneMaterial? material = null)
    {
        return new ModelDocument("fixture", "native-presentation", [new SceneDefinition("scene", [0, 1, 2])],
            Enumerable.Range(0, 3).Select(index => new SceneNode("duplicate", Matrix4x4.CreateTranslation(index, 2, 3),
                meshIndex: 0, extrasJson: SourceExtras,
                presentation: index == 2
                    ? null
                    : new SceneNodePresentation(true, billboard,
                        new SceneFlipbookFrame(GroupIdentity, index, 2, Period)))),
            [
                new SceneMesh("shared", [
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
            ],
            [material ?? new SceneMaterial("ordinary", Vector4.One)],
            [
                new SceneImage("first", PngExporter.WritePngToMemory(1, 1, [17, 89, 241, 63])),
                new SceneImage("second", PngExporter.WritePngToMemory(1, 1, [181, 97, 35, 127]))
            ],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                    SceneTextureFilter.Nearest),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat,
                    SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear)
            ]);
    }
}
