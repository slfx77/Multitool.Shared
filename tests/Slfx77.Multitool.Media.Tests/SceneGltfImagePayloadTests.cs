// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks actual GLB storage sharing independently of image, sampler and material identity.</summary>
public sealed class SceneGltfImagePayloadTests
{
    private static readonly int[] TriangleIndices = [0, 1, 2];

    /// <summary>Equal payloads share one binary view while labels, metadata, bindings and samplers remain independent.</summary>
    /// <param name="modelWriter">Selects the PNG-only model writer instead of the public scene builder.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EqualBytesShareStorageWithoutMergingImageOrSamplerIdentity(bool modelWriter)
    {
        var png = Png(2, 37);
        var different = Png(2, 193);
        var source = Document([
            new SceneImage("first", png, "{\"sourceImage\":11}"),
            new SceneImage("second", png, "{\"sourceImage\":29}"),
            new SceneImage("first", different, "{\"sourceImage\":41}")
        ]);
        var token = TestContext.Current.CancellationToken;
        var built = modelWriter
            ? SceneGltfBuilder.BuildForModelWriter(source, GltfExportIntent.Interchange, token)
            : SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, token);
        var encoded = GltfExporter.Encode(built, token);
        var json = Json(encoded);
        var images = json["images"]!.AsArray();
        Assert.Equal(3, images.Count);
        Assert.Equal(View(images[0]), View(images[1]));
        Assert.NotEqual(View(images[0]), View(images[2]));
        var sharedView = json["bufferViews"]![View(images[0])]!;
        Assert.Equal(png.Length, sharedView["byteLength"]!.GetValue<int>());

        var restored = ModelRoot.ParseGLB(encoded);
        Assert.Equal(3, restored.LogicalImages.Count);
        for (var index = 0; index < source.Images.Count; index++)
        {
            Assert.Equal(source.Images[index].Name, restored.LogicalImages[index].Name);
            Assert.Equal(source.Images[index].CopyContent(), restored.LogicalImages[index].Content.Content.ToArray());
            Assert.Equal(JsonNode.Parse(source.Images[index].ExtrasJson!)!["sourceImage"]!.GetValue<int>(),
                restored.LogicalImages[index].Extras!["sourceImage"]!.GetValue<int>());
            Assert.Same(restored.LogicalImages[index],
                restored.LogicalMaterials[index].FindChannel("BaseColor")!.Value.Texture!.PrimaryImage);
        }

        var first = restored.LogicalMaterials[0].FindChannel("BaseColor")!.Value;
        var second = restored.LogicalMaterials[1].FindChannel("BaseColor")!.Value;
        Assert.NotSame(first.Texture!.PrimaryImage, second.Texture!.PrimaryImage);
        Assert.NotSame(first.TextureSampler, second.TextureSampler);
        Assert.Equal(TextureWrapMode.REPEAT, first.TextureSampler!.WrapS);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, second.TextureSampler!.WrapS);
        Assert.Equal(TextureInterpolationFilter.NEAREST, second.TextureSampler.MagFilter);
        Assert.Equal(new Vector2(0.25f, -0.5f), second.TextureTransform.Offset);
        Assert.Equal(new Vector2(2, 1), second.TextureTransform.Scale);
        Assert.Equal(0.3f, second.TextureTransform.Rotation);
        Assert.Equal(png, source.Images[0].CopyContent());
        Assert.Equal(png, source.Images[1].CopyContent());
        Assert.Equal(different, source.Images[2].CopyContent());
    }

    /// <summary>Identical authored DDS alternatives share storage without merging their separate PNG fallbacks.</summary>
    [Fact]
    public void AuthoredAlternativesShareBytesAndRetainEachFallback()
    {
        var png = Png(2, 37);
        var mip = new SceneImageMipLevel(1, 1, Png(1, 193));
        var source = Document([
            new SceneImage("first", png, "{\"sourceImage\":11}", [mip]),
            new SceneImage("second", png, "{\"sourceImage\":29}", [mip])
        ]);
        var encoded = GlbImportFixture.Encode(source);
        var images = Json(encoded)["images"]!.AsArray();
        Assert.Equal(4, images.Count);
        Assert.Equal(View(images[0]), View(images[1]));
        Assert.Equal(View(images[2]), View(images[3]));
        Assert.NotEqual(View(images[0]), View(images[2]));
        var restored = ModelRoot.ParseGLB(encoded);
        Assert.Contains("MSFT_texture_dds", restored.ExtensionsUsed);
        for (var index = 0; index < source.Images.Count; index++)
        {
            var texture = restored.LogicalMaterials[index].FindChannel("BaseColor")!.Value.Texture!;
            Assert.Same(restored.LogicalImages[index], texture.FallbackImage);
            Assert.Same(restored.LogicalImages[index + 2], texture.PrimaryImage);
            Assert.True(texture.PrimaryImage.Content.IsDds);
            Assert.Equal(source.Images[index].Name, texture.PrimaryImage.Name);
            Assert.Equal(JsonNode.Parse(source.Images[index].ExtrasJson!)!["sourceImage"]!.GetValue<int>(),
                texture.PrimaryImage.Extras!["sourceImage"]!.GetValue<int>());
        }
    }

    /// <summary>
    ///     Storage is local to one build; already owned encodings are retained without copying and cancellation covers
    ///     hits.
    /// </summary>
    [Fact]
    public void PoolOwnershipAndCancellationRemainLocalToTheGraph()
    {
        var png = Png(2, 37);
        var source = new SceneImage("source", png);
        var token = TestContext.Current.CancellationToken;
        var pool = new SceneGltfImagePayloads();
        Assert.Same(png, pool.ReuseOwned(png, token));
        Assert.Same(png, pool.CopyOrReuse(source, token));
        var other = new SceneGltfImagePayloads().CopyOrReuse(source, token);
        Assert.NotSame(png, other);
        Assert.Equal(png, other);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => pool.CopyOrReuse(source, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => pool.ReuseOwned(png, canceled.Token));
        Assert.Same(png, pool.CopyOrReuse(source, token));
    }

    /// <summary>Builds independent draw/material bindings with deliberately different sampling operations.</summary>
    private static ModelDocument Document(SceneImage[] images)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var materials = Enumerable.Range(0, images.Length).Select(index =>
            new SceneMaterial("surface", Vector4.One, new SceneTextureBinding(index, index == 1 ? 1 : 0)
            {
                Transform = index == 1
                    ? new SceneTextureTransform(new Vector2(0.25f, -0.5f), new Vector2(2, 1), 0.3f)
                    : null
            }));
        return new ModelDocument("payloads", "fixture", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", Enumerable.Range(0, images.Length).Select(index =>
                    new ScenePrimitive("triangle", vertices, TriangleIndices, index)))
            ], materials, images,
            [
                new SceneSampler(), new SceneSampler(SceneTextureWrap.ClampToEdge,
                    SceneTextureWrap.MirroredRepeat, SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest)
            ]);
    }

    /// <summary>Encodes known pixels; differing red components produce distinct payloads despite equal dimensions.</summary>
    private static byte[] Png(int size, byte red)
    {
        var pixels = new byte[size * size * 4];
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = red;
            pixels[index + 1] = 71;
            pixels[index + 2] = 113;
            pixels[index + 3] = 255;
        }

        return PngExporter.Encode(new DecodedImage(size, size, pixels), TestContext.Current.CancellationToken);
    }

    /// <summary>Reads only the GLB JSON chunk to verify persisted binary range identity.</summary>
    private static JsonObject Json(byte[] encoded)
    {
        var length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(12)));
        return JsonNode.Parse(encoded.AsSpan(20, length))!.AsObject();
    }

    /// <summary>Reads the actual binary view selected by an exported image record.</summary>
    private static int View(JsonNode? image)
    {
        return image!["bufferView"]!.GetValue<int>();
    }
}
