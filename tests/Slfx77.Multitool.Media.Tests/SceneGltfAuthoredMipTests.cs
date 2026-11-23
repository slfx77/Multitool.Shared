using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;
using Image = SixLabors.ImageSharp.Image;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks actual GLB DDS alternatives, independent bindings and preservation of deliberately nonfiltered authored
///     levels.
/// </summary>
public sealed class SceneGltfAuthoredMipTests
{
    /// <summary>
    ///     The model-writer profile preserves encoded base images and independent bindings without exporting DDS
    ///     alternatives.
    /// </summary>
    /// <param name="partial">Whether the original source contains only part of its lower mip chain.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModelWriterUsesPngOnlyWithoutChangingLegacyMipExport(bool partial)
    {
        var source = Document(partial);
        var token = TestContext.Current.CancellationToken;
        var legacyBefore = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(GltfExporter.Encode(
            SceneGltfBuilder.BuildForModelWriter(source, GltfExportIntent.Interchange, token), token));

        Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsUsed);
        Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsRequired);
        Assert.Equal(2, graph.LogicalImages.Count);
        for (var index = 0; index < source.Images.Count; index++)
        {
            Assert.Equal(source.Images[index].CopyContent(), graph.LogicalImages[index].Content.Content.ToArray());
        }

        var color = graph.LogicalMaterials[0].FindChannel("BaseColor")!.Value;
        var emission = graph.LogicalMaterials[0].FindChannel("Emissive")!.Value;
        Assert.Same(graph.LogicalImages[1], color.Texture!.PrimaryImage);
        Assert.Null(color.Texture.FallbackImage);
        Assert.Same(graph.LogicalImages[0], emission.Texture!.PrimaryImage);
        Assert.Equal(1, color.TextureCoordinate);
        Assert.Equal(TextureMipMapFilter.LINEAR_MIPMAP_LINEAR, color.TextureSampler!.MinFilter);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, color.TextureSampler.WrapS);

        Assert.Equal(partial ? 1 : 2, source.Images[1].MipLevels.Count);
        Assert.Equal(legacyBefore, GlbImportFixture.Encode(source));
        var legacy = ModelRoot.ParseGLB(legacyBefore);
        Assert.Contains("MSFT_texture_dds", legacy.ExtensionsUsed);
        Assert.Equal(3, legacy.LogicalImages.Count);
    }

    /// <summary>Without authored lower levels the private profile and public builder produce the same serialized graph.</summary>
    [Fact]
    public void ModelWriterProfileDoesNotChangeOrdinaryPngBytes()
    {
        var source = Document(false, false);
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(GlbImportFixture.Encode(source), GltfExporter.Encode(
            SceneGltfBuilder.BuildForModelWriter(source, GltfExportIntent.Interchange, token), token));
    }

    /// <summary>Authored green/blue lower levels survive two full GLB passes while the original red PNG remains the fallback.</summary>
    /// <param name="partial">Whether the authored chain ends before one pixel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredMipPixelsAndIndependentTextureBindingsRoundTrip(bool partial)
    {
        var original = Document(partial);
        var encoded = GlbImportFixture.Encode(original);
        var graph = ModelRoot.ParseGLB(encoded);
        var color = graph.LogicalMaterials[0].FindChannel("BaseColor")!.Value;
        var emission = graph.LogicalMaterials[0].FindChannel("Emissive")!.Value;
        Assert.Contains("MSFT_texture_dds", graph.ExtensionsUsed);
        Assert.Equal(3, graph.LogicalImages.Count);
        Assert.Equal(original.Images[0].CopyContent(), graph.LogicalImages[0].Content.Content.ToArray());
        Assert.Equal(original.Images[1].CopyContent(), graph.LogicalImages[1].Content.Content.ToArray());
        Assert.True(color.Texture!.PrimaryImage.Content.IsDds);
        Assert.Same(graph.LogicalImages[1], color.Texture.FallbackImage);
        Assert.Same(graph.LogicalImages[0], emission.Texture!.PrimaryImage);
        Assert.Equal(1, color.TextureCoordinate);
        Assert.Equal(TextureMipMapFilter.LINEAR_MIPMAP_LINEAR, color.TextureSampler!.MinFilter);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, color.TextureSampler.WrapS);
        var restored =
            SceneGlbImporter.Read(encoded, "first", cancellationToken: TestContext.Current.CancellationToken);
        AssertAuthored(restored, partial);
        var second = SceneGlbImporter.Read(GlbImportFixture.Encode(restored), "second",
            cancellationToken: TestContext.Current.CancellationToken);
        AssertAuthored(second, partial);
    }

    /// <summary>Ordinary PNGs keep their exact bytes and do not gain DDS alternatives or an extension.</summary>
    [Fact]
    public void OrdinaryPngExportDoesNotIntroduceDds()
    {
        var original = Document(false, false);
        var encoded = GlbImportFixture.Encode(original);
        var graph = ModelRoot.ParseGLB(encoded);
        Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsUsed);
        Assert.Equal(2, graph.LogicalImages.Count);
        for (var index = 0; index < original.Images.Count; index++)
        {
            Assert.Equal(original.Images[index].CopyContent(), graph.LogicalImages[index].Content.Content.ToArray());
        }

        var restored =
            SceneGlbImporter.Read(encoded, "ordinary", cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(restored.Images, image => Assert.Empty(image.MipLevels));
    }

    /// <summary>DDS selection is not permitted in a material extension or when it references the fallback PNG.</summary>
    /// <param name="wrongScope">Whether to attach the extension directly to a material.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidDdsBindingIsNotSilentlyReplacedByFallback(bool wrongScope)
    {
        var encoded = GlbImportFixture.Encode(Document(false));
        encoded = GlbImportFixture.Edit(encoded, root =>
        {
            if (wrongScope)
            {
                root["materials"]![0]!["extensions"] = new JsonObject
                    { ["MSFT_texture_dds"] = new JsonObject { ["source"] = 2 } };
            }
            else
            {
                foreach (var texture in root["textures"]!.AsArray())
                {
                    if (texture!["extensions"]?["MSFT_texture_dds"] is { } extension)
                    {
                        extension["source"] = 0;
                    }
                }
            }
        });
        if (wrongScope)
        {
            Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(encoded, "scope",
                cancellationToken: TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(encoded, "binding",
                cancellationToken: TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Checks selected DDS pixels and their independent PNG emission binding after each import.</summary>
    private static void AssertAuthored(ModelDocument scene, bool partial)
    {
        var color = scene.Materials[0].Texture!.Value;
        var emission = scene.Materials[0].EmissiveTexture!.Value;
        Assert.NotEqual(color.ImageIndex, emission.ImageIndex);
        Assert.Equal(1, color.TextureCoordinateSet);
        Assert.Equal(0, emission.TextureCoordinateSet);
        var image = scene.Images[color.ImageIndex];
        Assert.Equal(partial ? 1 : 2, image.MipLevels.Count);
        AssertPixels(image.CopyContent(), 4, [241, 13, 37, 127]);
        AssertPixels(image.MipLevels[0].CopyContent(), 2, [7, 211, 83, 61]);
        if (!partial)
        {
            AssertPixels(image.MipLevels[1].CopyContent(), 1, [19, 41, 229, 0]);
        }

        Assert.Empty(scene.Images[emission.ImageIndex].MipLevels);
        AssertPixels(scene.Images[emission.ImageIndex].CopyContent(), 1, [83, 109, 157, 255]);
    }

    /// <summary>
    ///     Reads PNG pixels independently; no generated downsampling could turn the red base into the expected green or
    ///     blue levels.
    /// </summary>
    private static void AssertPixels(byte[] png, int size, byte[] expected)
    {
        using var image = Image.Load<Rgba32>(png);
        Assert.Equal(size, image.Width);
        Assert.Equal(size, image.Height);
        var pixels = new byte[size * size * 4];
        image.CopyPixelDataTo(pixels);
        for (var index = 0; index < size * size; index++)
        {
            Assert.Equal(expected, pixels.AsSpan(index * 4, 4).ToArray());
        }
    }

    /// <summary>Creates a PBR triangle with two distinct image identities and independent sampler/UV bindings.</summary>
    private static ModelDocument Document(bool partial, bool includeMips = true)
    {
        var mips = new List<SceneImageMipLevel>();
        if (includeMips)
        {
            mips.Add(new SceneImageMipLevel(2, 2, Png(2, [7, 211, 83, 61])));
            if (!partial)
            {
                mips.Add(new SceneImageMipLevel(1, 1, Png(1, [19, 41, 229, 0])));
            }
        }

        var material = new SceneMaterial("surface", Vector4.One,
            new SceneTextureBinding(1, 1) { TextureCoordinateSet = 1 }, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            EmissiveFactor = Vector3.One, EmissiveTexture = new SceneTextureBinding(0, 0)
        };
        return new ModelDocument("mips", "fixture", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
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
                new SceneImage("same", Png(1, [83, 109, 157, 255])),
                new SceneImage("same", Png(4, [241, 13, 37, 127]), mipLevels: mips)
            ],
            [
                new SceneSampler(), new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat,
                    SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest)
            ]);
    }

    /// <summary>Encodes one known solid straight-alpha RGBA image through the maintained PNG exporter.</summary>
    private static byte[] Png(int size, byte[] pixel)
    {
        var pixels = new byte[size * size * 4];
        for (var index = 0; index < size * size; index++)
        {
            pixel.CopyTo(pixels, index * 4);
        }

        return PngExporter.Encode(new DecodedImage(size, size, pixels), TestContext.Current.CancellationToken);
    }
}
