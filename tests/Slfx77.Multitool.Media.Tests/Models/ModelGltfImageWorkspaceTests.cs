// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks actual GLB image orchestration's selected identities, cache lifetime and aggregate byte admission.</summary>
public sealed class ModelGltfImageWorkspaceTests
{
    /// <summary>
    ///     Only mapped images become output; pixel preparation is cached independently and bindings preserve their other
    ///     fields.
    /// </summary>
    [Fact]
    public void UsedImagesKeepMapOrderAndPixelCacheHasAnExplicitLifetime()
    {
        var first = Png("first", 11, 22, 33, 44);
        var second = Png("second", 99, 1, 2, 3);
        var plan = Plan([Unused(4096), first, second]);
        var workspace = new ModelGltfImageWorkspace(plan, 128L * 1024 * 1024, TestContext.Current.CancellationToken);

        Assert.Empty(workspace.OutputImages);
        Assert.Empty(workspace.Fidelity);
        Assert.Equal(4096L + first.ByteLength + second.ByteLength, workspace.RetainedSourceBytes);
        Assert.Equal(workspace.RetainedSourceBytes, workspace.ReservedWorkingBytes);
        workspace.PrepareImages(TestContext.Current.CancellationToken);
        Assert.Equal(["first", "second"], workspace.OutputImages.Select(image => image.Name));
        Assert.Equal(first.CopyContent(), workspace.OutputImages[0].CopyContent());
        Assert.Equal(second.CopyContent(), workspace.OutputImages[1].CopyContent());
        var rowCount = workspace.Fidelity.Count;
        workspace.PrepareImages(TestContext.Current.CancellationToken);
        Assert.Equal(2, workspace.OutputImages.Count);
        Assert.Equal(rowCount, workspace.Fidelity.Count);
        var binding = new SceneTextureBinding(2, 0)
            { TextureCoordinateSet = 2, Transform = SceneTextureTransform.Identity };
        Assert.Equal(binding with { ImageIndex = 1 }, workspace.ImageMapRemap(binding));
        Assert.Throws<InvalidDataException>(() => workspace.ImageMapRemap(new SceneTextureBinding(0, 0)));
        Assert.Throws<InvalidDataException>(() => workspace.GetPixels(0, TestContext.Current.CancellationToken));

        var beforePixels = workspace.ReservedWorkingBytes;
        var pixels = workspace.GetPixels(1, TestContext.Current.CancellationToken);
        Assert.NotNull(pixels);
        Assert.Equal(new byte[] { 11, 22, 33, 44 }, pixels.Pixels.ToArray());
        Assert.Same(pixels, workspace.GetPixels(1, TestContext.Current.CancellationToken));
        Assert.Equal(beforePixels + 4, workspace.ReservedWorkingBytes);
        workspace.ReleasePixels();
        Assert.Equal(beforePixels, workspace.ReservedWorkingBytes);
        Assert.NotSame(pixels, workspace.GetPixels(1, TestContext.Current.CancellationToken));
        Assert.Equal(first.CopyContent(), workspace.OutputImages[0].CopyContent());
        workspace.ReleasePixels();
    }

    /// <summary>Unused source bytes, completed PNG reservations and retained decoded pixels all contribute to later admission.</summary>
    [Fact]
    public void AggregateBudgetIncludesUnusedInputsCompletedPngsAndCachedPixels()
    {
        var image = Png("same", 11, 22, 33, 44);
        var plan = Plan([Unused(4096), image, new SceneImage("same", image.CopyContent())]);
        var sourceBytes = 4096L + image.ByteLength * 2L;
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ModelGltfImageWorkspace(plan, 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ModelGltfImageWorkspace(plan, -1, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ModelGltfImageWorkspace(plan, sourceBytes - 1, TestContext.Current.CancellationToken));

        var oneOutput = new ModelGltfImageWorkspace(plan, sourceBytes + 4L * image.ByteLength,
            TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() => oneOutput.PrepareImages(TestContext.Current.CancellationToken));
        Assert.Single(oneOutput.OutputImages);
        Assert.Equal(sourceBytes + 4L * image.ByteLength, oneOutput.ReservedWorkingBytes);

        var oneDecodeBudget = sourceBytes + 8L * image.ByteLength + plan.Images[1].RequiredPixelWorkingBytes;
        var oneDecode = new ModelGltfImageWorkspace(plan, oneDecodeBudget, TestContext.Current.CancellationToken);
        oneDecode.PrepareImages(TestContext.Current.CancellationToken);
        Assert.NotNull(oneDecode.GetPixels(1, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => oneDecode.GetPixels(2, TestContext.Current.CancellationToken));
        oneDecode.ReleasePixels();
        Assert.NotNull(oneDecode.GetPixels(2, TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => oneDecode.GetPixels(2, canceled.Token));
        oneDecode.ReleasePixels();
    }

    /// <summary>
    ///     A planned normal rewrite appends encoded output, preserves both inputs and resolves exactly the material
    ///     plan's keys.
    /// </summary>
    [Fact]
    public async Task PreparedNormalAppendsOneOutputWithFixedResolvedKeys()
    {
        var normal = Png("normal-name", 11, 22, 33, 44);
        var scalar = Png("scalar", 99, 1, 2, 3);
        var plan = Plan([Unused(4096), normal, scalar], true);
        var workspace = new ModelGltfImageWorkspace(plan, 128L * 1024 * 1024, TestContext.Current.CancellationToken);
        var normalPlan = ModelGltfNormalMaps.Plan(0, new SceneTextureBinding(1, 0),
            new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored),
            new SceneTextureBinding(2, 0),
            SceneTextureChannel.Red, TestContext.Current.CancellationToken);

        var prepared = workspace.AddPreparedNormal(normalPlan, TestContext.Current.CancellationToken);

        Assert.Equal(2, prepared.OutputImageIndex);
        Assert.Equal(3, workspace.OutputImages.Count);
        Assert.Equal("normal-name", workspace.OutputImages[2].Name);
        Assert.Equal(normalPlan.Fidelity.Select(row => (row.Target, row.FeatureId)),
            prepared.Fidelity.Select(row => (row.Target, row.FeatureId)));
        Assert.All(prepared.Fidelity, row => Assert.NotNull(row.Outcome));
        Assert.Equal(normal.CopyContent(), workspace.OutputImages[0].CopyContent());
        Assert.Equal(scalar.CopyContent(), workspace.OutputImages[1].CopyContent());
        using var stream = new MemoryStream(workspace.OutputImages[2].CopyContent(), false);
        using var decoded = await Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);
        Assert.Equal(new Rgba32(11, 233, 33, 99), decoded[0, 0]);
        Assert.Equal(new byte[] { 11, 22, 33, 44 },
            workspace.GetPixels(1, TestContext.Current.CancellationToken)!.Pixels.ToArray());
        workspace.ReleasePixels();
    }

    /// <summary>
    ///     Only the DDS sampled by declared sRGB colors retains first-pass pixels, so subsequent shading does not decode
    ///     again.
    /// </summary>
    [Fact]
    public void FirstDdsConversionSeedsOnlyTheDemandedPixelCache()
    {
        var plan = Plan([Unused(4096), Dds("ordinary-normal"), Dds("color-base")], srgbColors: true);
        var workspace = new ModelGltfImageWorkspace(plan, 128L * 1024 * 1024, TestContext.Current.CancellationToken);

        workspace.PrepareImages(TestContext.Current.CancellationToken);

        var encoded = workspace.OutputImages.Sum(image => image.ByteLength * 4L);
        Assert.Equal(workspace.RetainedSourceBytes + encoded + 64, workspace.ReservedWorkingBytes);
        var before = workspace.ReservedWorkingBytes;
        var cached = workspace.GetPixels(2, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, cached!.Pixels[..4].ToArray());
        Assert.Same(cached, workspace.GetPixels(2, TestContext.Current.CancellationToken));
        Assert.Equal(before, workspace.ReservedWorkingBytes);
        workspace.ReleasePixels();
        Assert.Equal(workspace.RetainedSourceBytes + encoded, workspace.ReservedWorkingBytes);

        var copiedOnly = ModelGltfImages.Apply(plan.Images[1], plan.Images[1].RequiredWorkingBytes,
            TestContext.Current.CancellationToken);
        Assert.Null(copiedOnly.PreparedPixels);
    }

    /// <summary>Ignored source colors keep base pixels only when another material operation actually needs them.</summary>
    /// <param name="otherColorConsumer">Whether another primitive still samples base pixels with authored sRGB colors.</param>
    /// <param name="expectedPixelBytes">The live pixel charge retained for actual consumers after ordinary preparation.</param>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 64)]
    public void IgnoredVertexColorsRetainOnlyIndependentlyDemandedBasePixels(bool otherColorConsumer,
        int expectedPixelBytes)
    {
        var plan = Plan([Unused(4096), Dds("ordinary-normal"), Dds("color-base")],
            srgbColors: true, ignoredColors: true, otherColorConsumer: otherColorConsumer);
        var workspace = new ModelGltfImageWorkspace(plan, 128L * 1024 * 1024, TestContext.Current.CancellationToken);

        workspace.PrepareImages(TestContext.Current.CancellationToken);

        var encoded = workspace.OutputImages.Sum(image => image.ByteLength * 4L);
        Assert.Equal(workspace.RetainedSourceBytes + encoded + expectedPixelBytes, workspace.ReservedWorkingBytes);
        Assert.Equal(2, workspace.OutputImages.Count);
        var before = workspace.ReservedWorkingBytes;
        var requested = workspace.GetPixels(2, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, requested!.Pixels[..4].ToArray());
        Assert.Equal(before + 64 - expectedPixelBytes, workspace.ReservedWorkingBytes);
        workspace.ReleasePixels();
    }

    /// <summary>An aggregate failure identifies the rejected image and retained charges without changing the byte gate.</summary>
    [Fact]
    public void BudgetFailureReportsImageAndChargedComponents()
    {
        var image = Png("same", 11, 22, 33, 44);
        var plan = Plan([Unused(4096), image, new SceneImage("same", image.CopyContent())]);
        var sourceBytes = 4096L + image.ByteLength * 2L;
        var budget = sourceBytes + 4L * image.ByteLength;
        var workspace = new ModelGltfImageWorkspace(plan, budget, TestContext.Current.CancellationToken);

        var error = Assert.Throws<InvalidDataException>(() =>
            workspace.PrepareImages(TestContext.Current.CancellationToken));

        Assert.Contains("Stage=prepare-image; sourceImage=2; size=1x1; recipe=png-copy;", error.Message);
        Assert.Contains($"retainedSourceBytes={sourceBytes};", error.Message);
        Assert.Contains($"pngReservationBytes={4L * image.ByteLength}; decodedPixelBytes=0;", error.Message);
        Assert.Contains($"maximumBytes={budget}.", error.Message);
        Assert.Single(workspace.OutputImages);
    }

    /// <summary>Builds a real metadata-only GLB plan whose sampled images are original indices one and two.</summary>
    /// <param name="images">An unsampled original followed by the normal and ordinary base/scalar image.</param>
    /// <param name="companion">Whether the second sampled image is also an explicit scalar binding.</param>
    /// <param name="srgbColors">Whether explicit source colors require base-image stored-value comparison.</param>
    /// <param name="ignoredColors">Whether the material explicitly reads neither vertex RGB nor alpha.</param>
    /// <param name="otherColorConsumer">Whether a second primitive still uses the same base image with sRGB colors.</param>
    /// <returns>The actual writer admission plan with compact image map [-1,0,1].</returns>
    private static ModelGlbPlan Plan(SceneImage[] images, bool companion = false, bool srgbColors = false,
        bool ignoredColors = false, bool otherColorConsumer = false)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var material = new SceneMaterial("sampled", Vector4.One, new SceneTextureBinding(2, 0), unlit: false)
        {
            NormalTexture = new SceneTextureBinding(1, 0),
            SpecularTexture = companion ? new SceneTextureBinding(2, 0) : null,
            RenderState = ignoredColors
                ? new SceneRenderState(vertexColorUse: new SceneVertexColorUse(SceneVertexColorSource.Ignore,
                    SceneVertexLightingMode.EmissiveAmbientDiffuse, Vector4.One, false))
                : null
        };
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)
        {
            Attributes = srgbColors
                ? new[]
                {
                    new SceneAttributeStream("source-color", "COLOR", SceneAttributeDomain.Vertex,
                        SceneAttributeComponentType.UInt8, 4, 3,
                        new byte[] { 255, 128, 64, 255, 255, 128, 64, 255, 255, 128, 64, 255 },
                        true, SceneColorSpace.Srgb)
                }
                : Array.Empty<SceneAttributeStream>(),
            PrimaryColorAttributeIndex = srgbColors ? 0 : null
        };
        var primitives = new List<ScenePrimitive> { primitive };
        var materials = new List<SceneMaterial> { material };
        if (otherColorConsumer)
        {
            materials.Add(new SceneMaterial("other color consumer", Vector4.One, new SceneTextureBinding(2, 0),
                unlit: false));
            primitives.Add(new ScenePrimitive("other triangle", vertices, [0, 1, 2], 1)
            {
                Attributes = primitive.Attributes, PrimaryColorAttributeIndex = primitive.PrimaryColorAttributeIndex
            });
        }

        var document = new ModelDocument("fixture", "images", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", primitives)],
            materials, images, [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge)],
            units: new SceneUnits(1, SceneValueProvenance.Authored));
        var writer = new ModelGlbWriter();
        return ModelGltfAdmission.Plan(document, new ModelGlbEnvironment(writer, 128L * 1024 * 1024),
            new ModelConvertOptions(), TestContext.Current.CancellationToken);
    }

    /// <summary>Retains unsupported source bytes without asking draw selection to decode or export the unused image.</summary>
    /// <param name="bytes">The exact retained unused-payload size.</param>
    /// <returns>An owned source-form image whose format is deliberately unavailable to the PNG pipeline.</returns>
    private static SceneImage Unused(int bytes)
    {
        return new SceneImage("unused", new SceneImageSource("fixture.native",
            new SceneTextureDescriptor(), new SceneImagePayload("fixture.native", new byte[bytes])));
    }

    /// <summary>Builds one legacy DXT1 block whose visible pixels are constant red without implicit normal interpretation.</summary>
    /// <param name="name">The original image label.</param>
    /// <returns>An owned four-by-four DDS source image.</returns>
    private static SceneImage Dds(string name)
    {
        var bytes = new byte[136];
        "DDS "u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 124);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 0x1007);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), 4);
        "DXT1"u8.CopyTo(bytes.AsSpan(84));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(108), 0x1000);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(128), 0xF800);
        return new SceneImage(name,
            new SceneImageSource("DDS", new SceneTextureDescriptor(4, 4), new SceneImagePayload("DDS", bytes)));
    }

    /// <summary>Creates one owned source PNG with distinct raw color and alpha values.</summary>
    /// <param name="name">The exact image name preserved in output.</param>
    /// <param name="red">The red byte.</param>
    /// <param name="green">The green byte.</param>
    /// <param name="blue">The blue byte.</param>
    /// <param name="alpha">The straight alpha byte.</param>
    /// <returns>An independently owned one-pixel PNG scene image.</returns>
    private static SceneImage Png(string name, byte red, byte green, byte blue, byte alpha)
    {
        return new SceneImage(name,
            PngExporter.Encode(new DecodedImage(1, 1, new[] { red, green, blue, alpha }),
                TestContext.Current.CancellationToken));
    }
}
