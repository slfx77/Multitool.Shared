using System.Buffers.Binary;
using System.Numerics;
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
///     Checks sixteen-bit authored mip storage through the public GLB writer and importer without changing the
///     PNG-only writer profile.
/// </summary>
public sealed class SceneGltfRgba16MipTests
{
    /// <summary>
    ///     Two complete export/import passes retain every authored word, hidden color, partial chain and independent
    ///     texture binding.
    /// </summary>
    /// <param name="partial">Whether the authored chain ends at two by two pixels.</param>
    /// <param name="baseDepth">Eight or sixteen bits in the original fallback PNG.</param>
    /// <param name="lowerDepth">Eight or sixteen bits in the authored lower PNG levels.</param>
    [Theory]
    [InlineData(false, 16, 16)]
    [InlineData(true, 16, 16)]
    [InlineData(false, 8, 16)]
    [InlineData(true, 16, 8)]
    public void PublicWriterPreservesRgba16AndPromotedAuthoredMips(bool partial, int baseDepth, int lowerDepth)
    {
        var original = Document(partial, baseDepth, lowerDepth);
        var current = original;
        for (var round = 0; round < 2; round++)
        {
            var currentBinding = BoundMaterial(current).Texture!.Value;
            var fallback = current.Images[currentBinding.ImageIndex].CopyContent();
            var encoded = GlbImportFixture.Encode(current);
            AssertDdsAlternative(ModelRoot.ParseGLB(encoded), fallback, partial);
            current = SceneGlbImporter.Read(encoded, "rgba16-round-" + round,
                cancellationToken: TestContext.Current.CancellationToken);
            AssertRestored(current, partial, baseDepth, lowerDepth);
        }

        Assert.Equal(baseDepth, original.Images[1].CopyContent()[24]);
        Assert.Equal(lowerDepth, original.Images[1].MipLevels[0].CopyContent()[24]);
    }

    /// <summary>
    ///     The model-writer profile retains its exact sixteen-bit PNG fallback and bindings without generating DDS
    ///     alternatives.
    /// </summary>
    /// <param name="partial">Whether authored lower levels end before one pixel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModelWriterProfileRetainsSixteenBitPngWithoutDds(bool partial)
    {
        var source = Document(partial, 16, 16);
        var token = TestContext.Current.CancellationToken;
        var encoded =
            GltfExporter.Encode(SceneGltfBuilder.BuildForModelWriter(source, GltfExportIntent.Interchange, token),
                token);
        var graph = ModelRoot.ParseGLB(encoded);
        Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsUsed);
        Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsRequired);
        Assert.DoesNotContain(graph.LogicalImages, image => image.Content.IsDds);
        var material = BoundMaterial(graph);
        var color = material.FindChannel("BaseColor")!.Value;
        Assert.Null(color.Texture!.FallbackImage);
        var png = color.Texture.PrimaryImage.Content.Content.ToArray();
        Assert.Equal(source.Images[1].CopyContent(), png);
        AssertPixels(png, 4, 0, 16, 16);
        Assert.Equal(1, color.TextureCoordinate);
        Assert.Equal(TextureMipMapFilter.LINEAR_MIPMAP_LINEAR, color.TextureSampler!.MinFilter);
        var emission = material.FindChannel("Emissive")!.Value;
        Assert.NotSame(color.Texture.PrimaryImage, emission.Texture!.PrimaryImage);
        Assert.Equal(source.Images[0].CopyContent(), emission.Texture.PrimaryImage.Content.Content.ToArray());
        Assert.Equal(partial ? 1 : 2, source.Images[1].MipLevels.Count);
    }

    /// <summary>Checks the actually bound DDS alternative's format, alpha contract, dimensions and unchanged PNG fallback.</summary>
    /// <param name="graph">One serialized and reparsed public GLB graph.</param>
    /// <param name="fallback">Exact source PNG bytes before export.</param>
    /// <param name="partial">Whether the chain has two rather than three levels including the base.</param>
    private static void AssertDdsAlternative(ModelRoot graph, byte[] fallback, bool partial)
    {
        Assert.Contains("MSFT_texture_dds", graph.ExtensionsUsed);
        Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsRequired);
        var material = BoundMaterial(graph);
        var color = material.FindChannel("BaseColor")!.Value;
        Assert.Equal(1, color.TextureCoordinate);
        Assert.Equal(TextureMipMapFilter.LINEAR_MIPMAP_LINEAR, color.TextureSampler!.MinFilter);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, color.TextureSampler.WrapS);
        Assert.True(color.Texture!.PrimaryImage.Content.IsDds);
        Assert.NotNull(color.Texture.FallbackImage);
        Assert.Equal(fallback, color.Texture.FallbackImage.Content.Content.ToArray());
        var dds = color.Texture.PrimaryImage.Content.Content.ToArray();
        Assert.Equal("DDS "u8.ToArray(), dds.AsSpan(0, 4).ToArray());
        Assert.Equal("DX10"u8.ToArray(), dds.AsSpan(84, 4).ToArray());
        Assert.Equal(4u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(12)));
        Assert.Equal(4u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(16)));
        Assert.Equal(32u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(20)));
        Assert.Equal(partial ? 2u : 3u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(28)));
        Assert.Equal(11u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(128)));
        Assert.Equal(3u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(132)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(140)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(144)));
        Assert.Equal(148 + (16 + 4 + (partial ? 0 : 1)) * 8, dds.Length);
        var emission = material.FindChannel("Emissive")!.Value;
        Assert.False(emission.Texture!.PrimaryImage.Content.IsDds);
        Assert.NotSame(color.Texture.FallbackImage, emission.Texture.PrimaryImage);
    }

    /// <summary>Follows the imported primitive's material and checks exact RGBA16 samples at every declared mip.</summary>
    /// <param name="scene">Actual imported document.</param>
    /// <param name="partial">Expected absence of a generated terminal level.</param>
    /// <param name="baseDepth">Original base precision before uniform DDS16 promotion.</param>
    /// <param name="lowerDepth">Original lower-level precision before uniform DDS16 promotion.</param>
    private static void AssertRestored(ModelDocument scene, bool partial, int baseDepth, int lowerDepth)
    {
        var material = BoundMaterial(scene);
        var color = material.Texture!.Value;
        var emission = material.EmissiveTexture!.Value;
        Assert.NotEqual(color.ImageIndex, emission.ImageIndex);
        Assert.Equal(1, color.TextureCoordinateSet);
        Assert.Equal(0, emission.TextureCoordinateSet);
        Assert.Equal(SceneTextureFilter.LinearMipmapLinear, scene.Samplers[color.SamplerIndex].MinFilter);
        var image = scene.Images[color.ImageIndex];
        AssertPixels(image.CopyContent(), 4, 0, baseDepth, 16);
        Assert.Equal(partial ? 1 : 2, image.MipLevels.Count);
        Assert.Equal((2, 2), (image.MipLevels[0].Width, image.MipLevels[0].Height));
        AssertPixels(image.MipLevels[0].CopyContent(), 2, 1, lowerDepth, 16);
        if (!partial)
        {
            Assert.Equal((1, 1), (image.MipLevels[1].Width, image.MipLevels[1].Height));
            AssertPixels(image.MipLevels[1].CopyContent(), 1, 2, lowerDepth, 16);
        }

        Assert.Empty(scene.Images[emission.ImageIndex].MipLevels);
        AssertPixels(scene.Images[emission.ImageIndex].CopyContent(), 1, 0, 8, 8);
    }

    /// <summary>Reads the material attached to the actual emitted primitive instead of assuming material zero.</summary>
    /// <param name="graph">Serialized graph retaining one explicitly bound triangle.</param>
    /// <returns>Its referenced material.</returns>
    private static Material BoundMaterial(ModelRoot graph)
    {
        var material = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives).Material;
        Assert.NotNull(material);
        return material;
    }

    /// <summary>Reads the imported triangle's material index, which may differ from the original source index.</summary>
    /// <param name="scene">Imported or original neutral document.</param>
    /// <returns>The referenced source material.</returns>
    private static SceneMaterial BoundMaterial(ModelDocument scene)
    {
        var index = Assert.Single(Assert.Single(scene.Meshes).Primitives).MaterialIndex;
        Assert.NotNull(index);
        return scene.Materials[index.Value];
    }

    /// <summary>Constructs one bound triangle with an unused first material and two same-named but independently bound images.</summary>
    /// <param name="partial">Whether to omit the terminal authored level.</param>
    /// <param name="baseDepth">Base PNG precision.</param>
    /// <param name="lowerDepth">Authored lower PNG precision.</param>
    /// <returns>The exact small source document.</returns>
    private static ModelDocument Document(bool partial, int baseDepth, int lowerDepth)
    {
        var mips = new List<SceneImageMipLevel> { new(2, 2, Png(2, 1, lowerDepth)) };
        if (!partial)
        {
            mips.Add(new SceneImageMipLevel(1, 1, Png(1, 2, lowerDepth)));
        }

        var material = new SceneMaterial("bound-surface", Vector4.One,
            new SceneTextureBinding(1, 1) { TextureCoordinateSet = 1 }, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            EmissiveFactor = Vector3.One, EmissiveTexture = new SceneTextureBinding(0, 0)
        };
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 1,
            additionalTextureCoordinates:
            [
                new SceneTextureCoordinates([Vector2.One, Vector2.UnitY, Vector2.UnitX],
                    TestContext.Current.CancellationToken)
            ]);
        return new ModelDocument("rgba16-mips", "fixture", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [new SceneMaterial("unused", Vector4.One), material],
            [new SceneImage("same", Png(1, 0, 8)), new SceneImage("same", Png(4, 0, baseDepth), mipLevels: mips)],
            [
                new SceneSampler(), new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat,
                    SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest)
            ]);
    }

    /// <summary>Uses independent Rgba64 decoding to check every source-order pixel, including transparent low-bit colors.</summary>
    /// <param name="png">Actual encoded level.</param>
    /// <param name="size">Expected square dimension.</param>
    /// <param name="level">Source level identity.</param>
    /// <param name="sourceDepth">Original sample precision before promotion.</param>
    /// <param name="expectedDepth">Required precision in the resulting PNG header.</param>
    private static void AssertPixels(byte[] png, int size, int level, int sourceDepth, int expectedDepth)
    {
        Assert.Equal(expectedDepth, png[24]);
        using var decoded = Image.Load<Rgba64>(png);
        Assert.Equal(size, decoded.Width);
        Assert.Equal(size, decoded.Height);
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            Assert.Equal(Pixel(level, (y * size + x) % 2 != 0, sourceDepth), decoded[x, y]);
        }
    }

    /// <summary>Defines nonfiltered level colors and adjacent sixteen-bit values, widening eight-bit samples exactly by 257.</summary>
    /// <param name="level">Authored level identity.</param>
    /// <param name="alternate">Whether this is the second distinct source texel.</param>
    /// <param name="depth">Original precision.</param>
    /// <returns>Expected words in the common RGBA16 domain.</returns>
    private static Rgba64 Pixel(int level, bool alternate, int depth)
    {
        if (depth == 8)
        {
            return alternate
                ? new Rgba64(13 * 257, 35 * 257, 57 * 257, 128 * 257)
                : new Rgba64(12 * 257, 34 * 257, 56 * 257, 0);
        }

        return level switch
        {
            0 => alternate ? new Rgba64(0x1201, 0x3402, 0xffff, 0x8001) : new Rgba64(0x1200, 0x1201, 0x8001, 0),
            1 => alternate ? new Rgba64(0xabce, 0x8001, 0x2223, 0x1235) : new Rgba64(0xabcd, 0x8000, 0x2222, 0x1234),
            2 => new Rgba64(0x2345, 0x6789, 0xabcd, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(level))
        };
    }

    /// <summary>Encodes exact literal texels at the requested source precision through the maintained shared PNG exporter.</summary>
    /// <param name="size">Square image size.</param>
    /// <param name="level">Independent authored level identity.</param>
    /// <param name="depth">Eight or sixteen bits per channel.</param>
    /// <returns>Owned source PNG bytes.</returns>
    private static byte[] Png(int size, int level, int depth)
    {
        var bytes = new byte[size * size * (depth == 16 ? 8 : 4)];
        for (var index = 0; index < size * size; index++)
        {
            var pixel = Pixel(level, index % 2 != 0, depth);
            if (depth == 16)
            {
                var destination = bytes.AsSpan(index * 8);
                BinaryPrimitives.WriteUInt16LittleEndian(destination, pixel.R);
                BinaryPrimitives.WriteUInt16LittleEndian(destination[2..], pixel.G);
                BinaryPrimitives.WriteUInt16LittleEndian(destination[4..], pixel.B);
                BinaryPrimitives.WriteUInt16LittleEndian(destination[6..], pixel.A);
            }
            else
            {
                bytes[index * 4] = (byte)(pixel.R / 257);
                bytes[index * 4 + 1] = (byte)(pixel.G / 257);
                bytes[index * 4 + 2] = (byte)(pixel.B / 257);
                bytes[index * 4 + 3] = (byte)(pixel.A / 257);
            }
        }

        return depth == 16
            ? PngExporter.Encode(new Rgba16Image(size, size, bytes), TestContext.Current.CancellationToken)
            : PngExporter.Encode(new DecodedImage(size, size, bytes), TestContext.Current.CancellationToken);
    }
}
