using System.Numerics;
using System.Text.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the explicit additive approximation against independent pixels and immutable scene identities.</summary>
public sealed class SceneAdditiveInterchangeTests
{
    /// <summary>Cloning for additive export preserves coordinate evidence, exact native payloads and existing document extras.</summary>
    [Fact]
    public void AdditiveClonePreservesNativeStateAndCoordinateProvenance()
    {
        var original = Document([new SceneMaterial("scalar", Vector4.One, alphaMode: SceneAlphaMode.Additive)], []);
        var units = new SceneUnits(1, SceneValueProvenance.Authored, " authored meter scale ");
        var basis = new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
            true, SceneValueProvenance.ReverseEngineered, " exact source axes ", Vector3.UnitX);
        var native = new SceneNativeState(new SceneElementRef(SceneElementKind.Material, 0), "awt.material.flags", 2,
            "{\"blendMode\":7,\"sourceFlags\":4294967295}",
            new SceneSourceLocation("original-input", "material:12", 48, 3), new byte[] { 1, 128, 255 });
        const string extras = "{\"source\":\"ordinary extras\",\"nativeState\":17}";
        var source = new ModelDocument(original.SourceFormat, original.Name, original.Scenes, original.Nodes,
            original.Meshes,
            original.Materials, original.Images, original.Samplers, extrasJson: extras,
            units: units, sourceBasis: basis, nativeStates: [native]);

        var prepared = SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken);

        Assert.NotSame(source, prepared);
        Assert.Equal(SceneAlphaMode.Blend, prepared.Materials[0].AlphaMode);
        Assert.Equal(SceneAlphaMode.Additive, source.Materials[0].AlphaMode);
        Assert.Same(units, prepared.Units);
        Assert.Same(basis, prepared.SourceBasis);
        Assert.Same(native, Assert.Single(prepared.NativeStates));
        Assert.Equal(native.PayloadJson, prepared.NativeStates[0].PayloadJson);
        Assert.Equal(new byte[] { 1, 128, 255 }, prepared.NativeStates[0].CopyRawContent());
        Assert.Equal(extras, prepared.ExtrasJson);
        Assert.Equal(extras, source.ExtrasJson);
        SceneValidation.Validate(prepared, TestContext.Current.CancellationToken);
    }

    /// <summary>Shared additive users reuse one derived image while opaque users keep the exact original image.</summary>
    [Fact]
    public void SharedImagesAreBakedByIndexWithoutChangingOpaqueUsesOrSourceAlpha()
    {
        var firstBytes = Png(2, 1, [9, 180, 32, 0, 240, 17, 22, 7]);
        var secondBytes = Png(2, 1, [3, 4, 90, 255, 0, 0, 0, 255]);
        var source = Document(
            [
                new SceneMaterial("opaque", Vector4.One, new SceneTextureBinding(0, 0)),
                Additive(0), Additive(0), Additive(1)
            ],
            [
                new SceneImage("duplicate-name", firstBytes, "{\"source\":\"first\"}"),
                new SceneImage("duplicate-name", secondBytes, "{\"source\":\"second\"}")
            ]);

        var prepared = SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken);

        Assert.Equal(4, prepared.Images.Count);
        Assert.Same(source.Materials[0], prepared.Materials[0]);
        Assert.Same(source.Images[0], prepared.Images[0]);
        Assert.Same(source.Images[1], prepared.Images[1]);
        Assert.Equal(0, prepared.Materials[0].Texture!.Value.ImageIndex);
        Assert.Equal(2, prepared.Materials[1].Texture!.Value.ImageIndex);
        Assert.Equal(2, prepared.Materials[2].Texture!.Value.ImageIndex);
        Assert.Equal(3, prepared.Materials[3].Texture!.Value.ImageIndex);
        AssertPixels(prepared.Images[2].CopyContent(), 2, 1, [9, 180, 32, 180, 240, 17, 22, 240]);
        AssertPixels(prepared.Images[3].CopyContent(), 2, 1, [3, 4, 90, 90, 0, 0, 0, 0]);
        Assert.Equal(firstBytes, source.Images[0].CopyContent());
        Assert.Equal(secondBytes, source.Images[1].CopyContent());
        Assert.Equal(2, source.Images.Count);
        Assert.All(source.Materials.Skip(1), material => Assert.Equal(SceneAlphaMode.Additive, material.AlphaMode));
        Assert.All(prepared.Materials.Skip(1), material => Assert.Equal(SceneAlphaMode.Blend, material.AlphaMode));
        Assert.Equal("duplicate-name", prepared.Images[2].Name);
        using var imageExtras = JsonDocument.Parse(prepared.Images[3].ExtrasJson!);
        Assert.Equal("second", imageExtras.RootElement.GetProperty("source").GetString());
        var imageProvenance = imageExtras.RootElement.GetProperty("multitoolAdditiveInterchange");
        Assert.Equal(1, imageProvenance.GetProperty("sourceImageIndex").GetInt32());
        Assert.Equal("additive-brightness-to-alpha-v1", imageProvenance.GetProperty("recipe").GetString());
        using var materialExtras = JsonDocument.Parse(prepared.Materials[2].ExtrasJson!);
        Assert.Equal(2, materialExtras.RootElement.GetProperty("multitoolAdditiveInterchange")
            .GetProperty("sourceMaterialIndex").GetInt32());
        Assert.Same(prepared, SceneAdditiveInterchange.Prepare(prepared, TestContext.Current.CancellationToken));
    }

    /// <summary>Every authored mip retains its own pixels and dimensions instead of being regenerated from level zero.</summary>
    [Fact]
    public void AuthoredMipsAreIndependentlyBakedAndOriginalEncodedBytesRemainUnchanged()
    {
        var baseBytes = Png(4, 2,
        [
            1, 2, 3, 255, 4, 5, 6, 255, 7, 8, 9, 255, 10, 11, 12, 255,
            13, 14, 15, 255, 16, 17, 18, 255, 19, 20, 21, 255, 22, 23, 24, 255
        ]);
        var lowerBytes = Png(2, 1, [41, 202, 31, 0, 221, 18, 33, 255]);
        var tailBytes = Png(1, 1, [11, 29, 97, 4]);
        var source = Document([Additive(0)],
        [
            new SceneImage("authored", baseBytes, mipLevels:
                [new SceneImageMipLevel(2, 1, lowerBytes), new SceneImageMipLevel(1, 1, tailBytes)])
        ]);

        var prepared = SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken);
        var baked = prepared.Images[1];

        Assert.Equal(2, baked.MipLevels.Count);
        AssertPixels(baked.CopyContent(), 4, 2,
        [
            1, 2, 3, 3, 4, 5, 6, 6, 7, 8, 9, 9, 10, 11, 12, 12,
            13, 14, 15, 15, 16, 17, 18, 18, 19, 20, 21, 21, 22, 23, 24, 24
        ]);
        Assert.Equal((2, 1), (baked.MipLevels[0].Width, baked.MipLevels[0].Height));
        Assert.Equal((1, 1), (baked.MipLevels[1].Width, baked.MipLevels[1].Height));
        AssertPixels(baked.MipLevels[0].CopyContent(), 2, 1, [41, 202, 31, 202, 221, 18, 33, 221]);
        AssertPixels(baked.MipLevels[1].CopyContent(), 1, 1, [11, 29, 97, 97]);
        Assert.Equal(baseBytes, source.Images[0].CopyContent());
        Assert.Equal(lowerBytes, source.Images[0].MipLevels[0].CopyContent());
        Assert.Equal(tailBytes, source.Images[0].MipLevels[1].CopyContent());

        var partial = Document([Additive(0)],
            [new SceneImage("partial", baseBytes, mipLevels: [new SceneImageMipLevel(2, 1, lowerBytes)])]);
        Assert.Single(SceneAdditiveInterchange.Prepare(partial, TestContext.Current.CancellationToken).Images[1]
            .MipLevels);
    }

    /// <summary>All lighting maps, factors and binding domains survive, alongside every nonmaterial scene identity.</summary>
    [Fact]
    public void PreparationPreservesAllSurfaceChannelsAndSceneStructure()
    {
        const string extras = "{\"source\":{\"tag\":7},\"uvTransform\":{\"offset\":[0.25,0.5],\"scale\":[2,3]}}";
        var material = new SceneMaterial("complete", new Vector4(0.1f, 0.2f, 0.3f, 0.4f), Binding(0),
            SceneAlphaMode.Additive, 0.375f, true, false, extras)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            NormalTexture = Binding(1), NormalScale = -0.75f,
            MetallicRoughnessTexture = Binding(2), MetallicFactor = 0.125f, RoughnessFactor = 0.25f,
            SpecularTexture = Binding(3), SpecularFactor = 0.5f,
            SpecularColorTexture = Binding(4), SpecularColorFactor = new Vector3(0.75f, 1.5f, 2.25f),
            OcclusionTexture = Binding(5), OcclusionStrength = 0.625f,
            EmissiveTexture = Binding(6), EmissiveFactor = new Vector3(0.2f, 0.4f, 0.6f), EmissiveStrength = 4.5f
        };
        var source = RichDocument(material);

        var prepared = SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken);
        var actual = Assert.Single(prepared.Materials);

        Assert.Equal(material.Name, actual.Name);
        Assert.Equal(material.BaseColor, actual.BaseColor);
        Assert.Equal(material.AlphaCutoff, actual.AlphaCutoff);
        Assert.Equal(material.DoubleSided, actual.DoubleSided);
        Assert.Equal(material.Unlit, actual.Unlit);
        Assert.Equal(material.LightingModel, actual.LightingModel);
        Assert.Equal(material.Texture!.Value with { ImageIndex = 1 }, actual.Texture);
        Assert.Equal(material.NormalTexture, actual.NormalTexture);
        Assert.Equal(material.NormalScale, actual.NormalScale);
        Assert.Equal(material.MetallicRoughnessTexture, actual.MetallicRoughnessTexture);
        Assert.Equal(material.MetallicFactor, actual.MetallicFactor);
        Assert.Equal(material.RoughnessFactor, actual.RoughnessFactor);
        Assert.Equal(material.SpecularTexture, actual.SpecularTexture);
        Assert.Equal(material.SpecularFactor, actual.SpecularFactor);
        Assert.Equal(material.SpecularColorTexture, actual.SpecularColorTexture);
        Assert.Equal(material.SpecularColorFactor, actual.SpecularColorFactor);
        Assert.Equal(material.OcclusionTexture, actual.OcclusionTexture);
        Assert.Equal(material.OcclusionStrength, actual.OcclusionStrength);
        Assert.Equal(material.EmissiveTexture, actual.EmissiveTexture);
        Assert.Equal(material.EmissiveFactor, actual.EmissiveFactor);
        Assert.Equal(material.EmissiveStrength, actual.EmissiveStrength);
        using var sourceExtras = JsonDocument.Parse(material.ExtrasJson!);
        using var resultExtras = JsonDocument.Parse(actual.ExtrasJson!);
        foreach (var property in sourceExtras.RootElement.EnumerateObject())
        {
            Assert.True(JsonElement.DeepEquals(property.Value, resultExtras.RootElement.GetProperty(property.Name)));
        }

        Assert.Equal(extras, material.ExtrasJson);
        Assert.Same(source.Scenes[0], prepared.Scenes[0]);
        Assert.Same(source.Scenes[1], prepared.Scenes[1]);
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            Assert.Same(source.Nodes[index], prepared.Nodes[index]);
        }

        Assert.Same(source.Meshes[0], prepared.Meshes[0]);
        Assert.Same(source.Animations[0], prepared.Animations[0]);
        Assert.Same(source.Skins[0], prepared.Skins[0]);
        Assert.Same(source.Diagnostics[0], prepared.Diagnostics[0]);
        Assert.Equal(source.Samplers, prepared.Samplers);
        Assert.Equal(source.SourceFormat, prepared.SourceFormat);
        Assert.Equal(source.Name, prepared.Name);
        Assert.Equal(source.SourceIdentity, prepared.SourceIdentity);
        Assert.Equal(source.ExtrasJson, prepared.ExtrasJson);
        Assert.Equal(source.DefaultSceneIndex, prepared.DefaultSceneIndex);
        SceneValidation.Validate(prepared, TestContext.Current.CancellationToken);
    }

    /// <summary>Scalar-only additive materials change alpha mode without inventing textures or touching factors.</summary>
    [Fact]
    public void UntexturedAdditiveAndAlreadyPortableMaterialsKeepTheirAuthoredFactors()
    {
        var additive = new SceneMaterial("scalar", new Vector4(0.2f, 0.3f, 0.4f, 0.5f),
            alphaMode: SceneAlphaMode.Additive);
        var mask = new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask, alphaCutoff: 0.7f,
            extrasJson: "{\"multitoolAdditiveInterchange\":\"source-owned\"}");
        var source = Document([additive, mask], []);
        var prepared = SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken);
        Assert.Empty(prepared.Images);
        Assert.Null(prepared.Materials[0].Texture);
        Assert.Equal(additive.BaseColor, prepared.Materials[0].BaseColor);
        Assert.Equal(SceneAlphaMode.Blend, prepared.Materials[0].AlphaMode);
        Assert.Same(mask, prepared.Materials[1]);
        var portable = Document([mask], []);
        Assert.Same(portable, SceneAdditiveInterchange.Prepare(portable, TestContext.Current.CancellationToken));
    }

    /// <summary>Both provenance scopes reject occupied keys without changing existing metadata or source bytes.</summary>
    /// <param name="materialCollision">Whether the source key belongs to the material instead of its image.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OccupiedProvenanceKeysAreRejected(bool materialCollision)
    {
        const string occupied = "{\"multitoolAdditiveInterchange\":null,\"source\":42}";
        var bytes = Png(1, 1, [4, 9, 21, 5]);
        var source = Document(
            [
                new SceneMaterial("additive", Vector4.One, new SceneTextureBinding(0, 0), SceneAlphaMode.Additive,
                    extrasJson: materialCollision ? occupied : null)
            ],
            [new SceneImage("image", bytes, materialCollision ? null : occupied)]);
        var error = Assert.Throws<InvalidDataException>(() =>
            SceneAdditiveInterchange.Prepare(source, TestContext.Current.CancellationToken));
        Assert.Contains("multitoolAdditiveInterchange", error.Message, StringComparison.Ordinal);
        Assert.Equal(occupied, materialCollision ? source.Materials[0].ExtrasJson : source.Images[0].ExtrasJson);
        Assert.Equal(bytes, source.Images[0].CopyContent());
        Assert.Equal(SceneAlphaMode.Additive, source.Materials[0].AlphaMode);
    }

    /// <summary>Cancellation is honored before decoding, invalid references are rejected, and legacy delegates still bind.</summary>
    [Fact]
    public void CancellationAndInvalidInputDoNotProducePartialPreparation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var source = Document([new SceneMaterial("plain", Vector4.One)], []);
        Assert.Throws<OperationCanceledException>(() => SceneAdditiveInterchange.Prepare(source, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            PngExporter.BakeBrightnessIntoAlpha([1, 2, 3], cancellation.Token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneAdditiveInterchange.Prepare(null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PngExporter.BakeBrightnessIntoAlpha(null!, cancellation.Token));
        var invalid = Document([Additive(2)], [new SceneImage("image", Png(1, 1, [1, 2, 3, 4]))]);
        Assert.Throws<InvalidDataException>(() =>
            SceneAdditiveInterchange.Prepare(invalid, TestContext.Current.CancellationToken));
        Func<byte[], byte[]> legacy = PngExporter.BakeBrightnessIntoAlpha;
        AssertPixels(legacy(Png(1, 1, [13, 7, 2, 0])), 1, 1, [13, 7, 2, 13]);
    }

    /// <summary>Creates an additive base binding without relying on image labels.</summary>
    /// <param name="imageIndex">The original indexed image.</param>
    /// <returns>An unlit additive surface.</returns>
    private static SceneMaterial Additive(int imageIndex)
    {
        return new SceneMaterial("additive", Vector4.One, new SceneTextureBinding(imageIndex, 0),
            SceneAlphaMode.Additive);
    }

    /// <summary>Uses a distinct sampler and coordinate set to expose channel transpositions.</summary>
    /// <param name="channel">The exact sampler and coordinate-set index.</param>
    /// <returns>An independent binding to the original image.</returns>
    private static SceneTextureBinding Binding(int channel)
    {
        return new SceneTextureBinding(0, channel) { TextureCoordinateSet = channel };
    }

    /// <summary>Creates a valid minimal scene with the supplied material and image identity domains.</summary>
    /// <param name="materials">Materials in source order.</param>
    /// <param name="images">Images in source order.</param>
    /// <returns>A valid source snapshot with one default sampler.</returns>
    private static ModelDocument Document(IEnumerable<SceneMaterial> materials, IEnumerable<SceneImage> images)
    {
        return new ModelDocument("fixture", "additive", [new SceneDefinition("scene", [])], [], [], materials, images,
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)]);
    }

    /// <summary>
    ///     Creates geometry, hierarchy, authored transforms, a bound skin, a clip and a diagnostic for preservation
    ///     checks.
    /// </summary>
    /// <param name="material">A fully mapped additive material.</param>
    /// <returns>An independently populated valid scene using every carried material binding domain.</returns>
    private static ModelDocument RichDocument(SceneMaterial material)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var coordinates = Enumerable.Range(1, 6).Select(index => new SceneTextureCoordinates(
            [new Vector2(index, 0), new Vector2(index, 1), new Vector2(index, 2)])).ToArray();
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2], 0, extrasJson: "{\"primitive\":3}",
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]),
            additionalTextureCoordinates: coordinates);
        return new ModelDocument("rich-fixture", "rich scene",
            [new SceneDefinition("first", [0]), new SceneDefinition("selected", [0])],
            [
                new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1, 2],
                    extrasJson: "{\"node\":1}"),
                new SceneNode("joint", Matrix4x4.CreateTranslation(2, 3, 4)),
                new SceneNode("instance", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive], "{\"mesh\":2}")], [material],
            [new SceneImage("art", Png(1, 1, [11, 99, 27, 33]))],
            Enumerable.Range(0, 7).Select(index => new SceneSampler(SceneTextureWrap.Repeat,
                index % 2 == 0 ? SceneTextureWrap.ClampToEdge : SceneTextureWrap.MirroredRepeat,
                SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest)),
            [
                new SceneAnimation("clip", [], "{\"clip\":4}",
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 2, 4, 6])])
            ],
            1, "exact-source-id", "{\"scene\":5}",
            [new SceneSkin("skin", [1], [Matrix4x4.CreateTranslation(-2, -3, -4)], 0, "{\"skin\":6}")],
            [new SceneDiagnostic("fixture-warning", DocumentText.Raw("Authored diagnostic"))]);
    }

    /// <summary>Encodes independently authored fixture pixels directly with ImageSharp.</summary>
    /// <param name="width">The fixture width.</param>
    /// <param name="height">The fixture height.</param>
    /// <param name="rgba">Explicit source RGBA bytes.</param>
    /// <returns>A complete PNG fixture.</returns>
    private static byte[] Png(int width, int height, byte[] rgba)
    {
        using var image = Image.LoadPixelData<Rgba32>(rgba, width, height);
        using var buffer = new MemoryStream();
        image.SaveAsPng(buffer, new PngEncoder { ColorType = PngColorType.RgbWithAlpha });
        return buffer.ToArray();
    }

    /// <summary>Compares decoded dimensions and every RGBA byte with independently specified expected pixels.</summary>
    /// <param name="png">The baked image payload.</param>
    /// <param name="width">The expected width.</param>
    /// <param name="height">The expected height.</param>
    /// <param name="expected">Explicit expected bytes, independent of the production brightness loop.</param>
    private static void AssertPixels(byte[] png, int width, int height, byte[] expected)
    {
        using var decoded = Image.Load<Rgba32>(png);
        Assert.Equal(width, decoded.Width);
        Assert.Equal(height, decoded.Height);
        var actual = new byte[width * height * 4];
        decoded.CopyPixelDataTo(actual);
        Assert.Equal(expected, actual);
    }
}
