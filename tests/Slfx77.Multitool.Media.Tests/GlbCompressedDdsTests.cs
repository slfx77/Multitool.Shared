// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks compressed DDS primary-image selection and complete authored mip preservation through the actual GLB
///     importer.
/// </summary>
public sealed class GlbCompressedDdsTests
{
    /// <summary>BC7 edges and independently colored lower levels retain exact raw bytes for both UNORM and sRGB storage.</summary>
    /// <param name="format">The typed BC7 DXGI identity.</param>
    [Theory]
    [InlineData(98u)]
    [InlineData(99u)]
    public void Bc7PrimaryPreservesEveryAuthoredLevelAndRole(uint format)
    {
        var bytes = GlbCompressedDdsFixture.Encode(GlbCompressedDdsFixture.Bc7(format: format));
        var original = bytes.ToArray();
        var scene = SceneGlbImporter.Read(bytes, "bc7", "dds-source",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(original, bytes);
        AssertBindings(scene);

        var image = scene.Images[1];
        var top = ReadPixels(image.CopyContent(), 5, 3);
        for (var y = 0; y < 3; y++)
        for (var x = 0; x < 5; x++)
        {
            Assert.Equal(x < 4 ? [10, 20, 30, 40] : [50, 60, 70, 80],
                top.AsSpan((y * 5 + x) * 4, 4).ToArray());
        }

        Assert.Equal(2, image.MipLevels.Count);
        Assert.Equal<byte>([90, 100, 110, 120, 90, 100, 110, 120], ReadPixels(image.MipLevels[0].CopyContent(), 2, 1));
        Assert.Equal<byte>([32, 64, 128, 0], ReadPixels(image.MipLevels[1].CopyContent(), 1, 1));

        // The returned scene cannot retain a view into either original compressed bytes or GLB framing.
        bytes.AsSpan().Clear();
        Assert.Equal(top, ReadPixels(image.CopyContent(), 5, 3));
    }

    /// <summary>BC1 uses complete edge blocks and preserves independently authored one-bit transparency in lower levels.</summary>
    /// <param name="format">The typed BC1 DXGI identity.</param>
    [Theory]
    [InlineData(71u)]
    [InlineData(72u)]
    public void Bc1CropsStoredBlocksAndKeepsLowerTransparency(uint format)
    {
        var bytes = GlbCompressedDdsFixture.Encode(GlbCompressedDdsFixture.Bc1(format), 3, 2);
        var scene = SceneGlbImporter.Read(bytes, "bc1", cancellationToken: TestContext.Current.CancellationToken);
        AssertBindings(scene);
        var image = scene.Images[1];
        var top = ReadPixels(image.CopyContent(), 3, 2);
        for (var pixel = 0; pixel < 6; pixel++)
        {
            Assert.Equal<byte>([255, 0, 0, 255], top.AsSpan(pixel * 4, 4).ToArray());
        }

        Assert.Single(image.MipLevels);
        Assert.Equal<byte>([0, 0, 0, 0], ReadPixels(image.MipLevels[0].CopyContent(), 1, 1));
    }

    /// <summary>A declared partial chain remains partial rather than synthesizing its missing one-pixel tail.</summary>
    [Fact]
    public void MissingUndeclaredMipsAreNotGenerated()
    {
        var bytes = GlbCompressedDdsFixture.Encode(GlbCompressedDdsFixture.Bc7(2));
        var scene = SceneGlbImporter.Read(bytes, "partial", cancellationToken: TestContext.Current.CancellationToken);
        var mip = Assert.Single(scene.Images[1].MipLevels);
        Assert.Equal((2, 1), (mip.Width, mip.Height));
        Assert.Equal<byte>([90, 100, 110, 120, 90, 100, 110, 120], ReadPixels(mip.CopyContent(), 2, 1));
    }

    /// <summary>Import enforces one image's pixel ceiling and an aggregate allocation ceiling covering every authored level.</summary>
    [Fact]
    public void PixelAndAggregateMipBudgetsRemainEffective()
    {
        var one = GlbCompressedDdsFixture.Encode(GlbCompressedDdsFixture.Bc7(1));
        var all = GlbCompressedDdsFixture.Encode(GlbCompressedDdsFixture.Bc7());
        var limited = new SceneGlbImportLimits { MaximumDecodedBytes = 256 * 1024 };
        var token = TestContext.Current.CancellationToken;

        Assert.Empty(
            SceneGlbImporter.Read(one, "single", limits: limited, cancellationToken: token).Images[1].MipLevels);
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(all, "aggregate", limits: limited, cancellationToken: token));
        Assert.Equal(2, SceneGlbImporter.Read(all, "admitted", cancellationToken: token).Images[1].MipLevels.Count);
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(all, "pixels",
            limits: new SceneGlbImportLimits { MaximumImagePixels = 14 }, cancellationToken: token));
    }

    /// <summary>
    ///     An explicit DDS binding cannot silently fall back to PNG when a lower mip or exact payload framing is
    ///     malformed.
    /// </summary>
    /// <param name="fault">The independently introduced DDS defect.</param>
    [Theory]
    [InlineData("truncated")]
    [InlineData("trailing")]
    [InlineData("overlong-chain")]
    public void MalformedDdsNeverUsesTheValidPngFallback(string fault)
    {
        var dds = GlbCompressedDdsFixture.Bc7();
        switch (fault)
        {
            case "truncated": dds = dds[..^1]; break;
            case "trailing": dds = [.. dds, 0]; break;
            case "overlong-chain": BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(28, 4), 4); break;
        }

        var bytes = GlbCompressedDdsFixture.Encode(dds);
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Typeless, HDR and alpha interpretations requiring source-specific conversion remain explicit capability
    ///     failures.
    /// </summary>
    /// <param name="format">The declared DXGI identity.</param>
    /// <param name="alphaMode">The DX10 alpha interpretation.</param>
    [Theory]
    [InlineData(97u, 1u)]
    [InlineData(95u, 1u)]
    [InlineData(96u, 1u)]
    [InlineData(99u, 2u)]
    [InlineData(99u, 3u)]
    [InlineData(99u, 4u)]
    public void UnsupportedDdsSemanticsRemainExplicit(uint format, uint alphaMode)
    {
        var dds = GlbCompressedDdsFixture.Bc7(format: format);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(144, 4), alphaMode);
        var bytes = GlbCompressedDdsFixture.Encode(dds);
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, "unsupported",
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation prevents publication without changing the source, and a later uncanceled import still succeeds.</summary>
    [Fact]
    public void CancellationDoesNotConsumeOrModifyInput()
    {
        var bytes = GlbCompressedDdsFixture.Encode(GlbCompressedDdsFixture.Bc7());
        var original = bytes.ToArray();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => SceneGlbImporter.Read(bytes, "canceled",
            cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(original, bytes);
        Assert.Equal(2, SceneGlbImporter.Read(bytes, "retry",
            cancellationToken: TestContext.Current.CancellationToken).Images[1].MipLevels.Count);
    }

    /// <summary>
    ///     Checks that duplicate names never collapse image identity and material roles retain independently authored
    ///     samplers.
    /// </summary>
    /// <param name="scene">The actual importer result containing both primary and fallback images.</param>
    private static void AssertBindings(ModelDocument scene)
    {
        Assert.Equal(2, scene.Images.Count);
        Assert.Equal("same", scene.Images[0].Name);
        Assert.Equal("same", scene.Images[1].Name);
        Assert.Empty(scene.Images[0].MipLevels);
        var material = scene.Materials[0];
        Assert.Equal(1, material.Texture!.Value.ImageIndex);
        Assert.Equal(1, material.NormalTexture!.Value.ImageIndex);
        Assert.Equal(0, material.EmissiveTexture!.Value.ImageIndex);
        Assert.Equal(0, material.Texture.Value.SamplerIndex);
        Assert.Equal(1, material.NormalTexture.Value.SamplerIndex);
        Assert.Equal(0.75f, material.NormalScale);
        Assert.Equal(SceneAlphaMode.Blend, material.AlphaMode);
        Assert.Equal(SceneTextureWrap.ClampToEdge, scene.Samplers[0].WrapU);
        Assert.Equal(SceneTextureWrap.MirroredRepeat, scene.Samplers[0].WrapV);
        Assert.Equal(SceneTextureFilter.LinearMipmapLinear, scene.Samplers[0].MinFilter);
        Assert.Equal(SceneTextureFilter.NearestMipmapNearest, scene.Samplers[1].MinFilter);
        using var metadata = JsonDocument.Parse(scene.Images[1].ExtrasJson!);
        Assert.Equal(1, metadata.RootElement.GetProperty("glTFIndex").GetInt32());
        Assert.Equal("authored-dds",
            metadata.RootElement.GetProperty("glTFExtras").GetProperty("sourceRole").GetString());
        using var fallback = Image.Load<Rgba32>(scene.Images[0].CopyContent());
        Assert.Equal(new Rgba32(251, 3, 239, 255), fallback[0, 0]);
    }

    /// <summary>Decodes a normalized PNG independently and checks its declared authored dimensions.</summary>
    /// <param name="png">One imported independently owned PNG level.</param>
    /// <param name="width">Its expected width.</param>
    /// <param name="height">Its expected height.</param>
    /// <returns>Exact RGBA bytes without any color-space conversion.</returns>
    private static byte[] ReadPixels(byte[] png, int width, int height)
    {
        using var image = Image.Load<Rgba32>(png);
        Assert.Equal((width, height), (image.Width, image.Height));
        var pixels = new byte[width * height * 4];
        image.CopyPixelDataTo(pixels);
        return pixels;
    }
}
