// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks explicit image ownership, encoded preservation, measured normal reconstruction and bounded PNG
///     preparation.
/// </summary>
public sealed class ModelGltfImageTests
{
    /// <summary>Legacy PNG bytes survive exactly while omitted extras and authored mips receive explicit unbounded loss rows.</summary>
    [Fact]
    public void LegacyPngPreservesBytesWithoutEmbeddingUnusedSourceState()
    {
        var png = PngExporter.Encode(new DecodedImage(2, 2, Enumerable.Repeat((byte)255, 16).ToArray()),
            TestContext.Current.CancellationToken);
        var image = new SceneImage("unchanged", png, "{\"native\":\"private\"}", [new SceneImageMipLevel(1, 1, Png())]);
        var plan = ModelGltfImages.Plan(image, 7, TestContext.Current.CancellationToken);
        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Same(image, plan.Source);
        Assert.Equal("png-copy", plan.Recipe);
        Assert.Equal(png, result.Image.CopyContent());
        Assert.Equal(png, image.CopyContent());
        Assert.Equal("unchanged", result.Image.Name);
        Assert.Null(result.Image.Source);
        Assert.Null(result.Image.ExtrasJson);
        Assert.Empty(result.Image.MipLevels);
        Assert.Equal(ModelFidelityOutcome.Exact, Feature(result.Fidelity, "pixels").Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, Feature(result.Fidelity, "mips").Outcome);
        Assert.Null(Feature(result.Fidelity, "mips").Bounds);
        Assert.Equal(ModelFidelityOutcome.Dropped, Feature(result.Fidelity, "extras").Outcome);
        Assert.All(result.Fidelity, row => Assert.Equal(new SceneElementRef(SceneElementKind.Image, 7), row.Target));
    }

    /// <summary>Indexed and high-precision PNG storage are copied rather than unnecessarily decoded to eight-bit RGBA.</summary>
    /// <param name="indexed">Selects indexed storage instead of sixteen-bit luminance.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IndexedAndSixteenBitOriginalPngRemainByteIdentical(bool indexed)
    {
        var png = indexed
            ? SpecializedPng(1, 3, [0, 0], [11, 22, 33, 44, 55, 66])
            : SpecializedPng(16, 0, [0, 0x12, 0x34], null);
        var image = Original("PNG", png, new SceneTextureDescriptor(1, 1));
        var plan = ModelGltfImages.Plan(image, 0, TestContext.Current.CancellationToken);
        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Equal(png, result.Image.CopyContent());
        Assert.Equal(png, image.Source!.Original!.CopyContent());
        Assert.Equal(ModelFidelityOutcome.Exact, Feature(result.Fidelity, "pixels").Outcome);
        if (!indexed)
        {
            Assert.False(plan.CanPreparePixels);
            Assert.Equal("image.png-higher-precision", plan.PixelLimitationCode);
            Assert.Throws<NotSupportedException>(() =>
                ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes,
                    TestContext.Current.CancellationToken));
        }
    }

    /// <summary>
    ///     A declared lossless PNG may replace proprietary tiled storage without mistaking the original layout for its
    ///     own.
    /// </summary>
    [Fact]
    public void DeclaredStandardPngUsesItsOwnLayoutAndPreservesOriginalOwnership()
    {
        byte[] native = [9, 8, 7, 6];
        var png = Png();
        var original = new SceneImagePayload("private-tiles", native);
        var standard = new SceneStandardImagePayload(new SceneImagePayload("PNG", png),
            new SceneTextureDescriptor(1, 1, layout: "linear"), "Untiled without sample changes",
            "Synthetic exact four-byte equivalence");
        var image = new SceneImage("native", new SceneImageSource("private-tiles",
            new SceneTextureDescriptor(1, 1, layout: "source-tiles"), original, standardPayload: standard));

        var plan = ModelGltfImages.Plan(image, 2, TestContext.Current.CancellationToken);
        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Same(standard.Payload, plan.Payload);
        Assert.Equal(png, result.Image.CopyContent());
        Assert.Equal(native, original.CopyContent());
        Assert.Null(result.Image.Source);
        Assert.Equal(ModelFidelityOutcome.Converted, Feature(result.Fidelity, "representation").Outcome);
    }

    /// <summary>Derived ownership uses the explicit producer output even when original bytes remain available as provenance.</summary>
    /// <param name="recipe">An arbitrary producer label that must not dispatch writer behavior.</param>
    [Theory]
    [InlineData("not-an-executable-handler")]
    [InlineData("DDX-recovery")]
    public void DerivedImageUsesProducedPayloadWithoutExecutingItsRecipeName(string recipe)
    {
        var original = Png(1, 2, 3);
        var produced = Png(7, 8, 9);
        var derivation = new SceneImageDerivation(recipe, [], "{\"missingBlocks\":0,\"recoveredBlocks\":16}",
            "Recovery has no established equivalence bound",
            new SceneImagePayload("PNG", produced), new SceneTextureDescriptor(1, 1));
        var source = new SceneImageSource("PNG", new SceneTextureDescriptor(1, 1),
            new SceneImagePayload("PNG", original),
            derivation: derivation, origin: SceneImageOrigin.Derived);

        var plan = ModelGltfImages.Plan(new SceneImage("derived", source), 3, TestContext.Current.CancellationToken);
        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);

        Assert.Equal(produced, result.Image.CopyContent());
        Assert.Equal(original, source.Original!.CopyContent());
        Assert.Same(derivation.Payload, plan.Payload);
        var row = Feature(result.Fidelity, "derivation");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Null(row.Bounds);
        Assert.Contains(recipe, row.Description, StringComparison.Ordinal);
        Assert.Contains(source.Original!.Sha256, row.Description, StringComparison.Ordinal);
        Assert.Contains(derivation.Payload!.Sha256, row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("recoveredBlocks", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     BC5 channel decoding supplies raw R/G and zero B unless a typed normal interpretation explicitly requests
    ///     reconstruction.
    /// </summary>
    [Fact]
    public async Task Bc5WithoutDisplayRuleRetainsRawChannelsAndReportsOmittedMips()
    {
        var dds = Bc5(128, 64);
        Write(dds, 28, 3); // A 4-by-4 image can declare 4-by-4, 2-by-2 and 1-by-1 levels; only level zero is present.
        var image = Original("DDS", dds, new SceneTextureDescriptor(4, 4));
        var plan = ModelGltfImages.Plan(image, 4, TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported, plan.Description);
        Assert.Null(Feature(plan.Fidelity, "pixels").Outcome);

        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);
        using var decoded = await ReadPng(result.Image);
        Assert.Equal(new Rgba32(128, 64, 0, 255), decoded[0, 0]);
        Assert.Equal(dds, image.Source!.Original!.CopyContent());
        Assert.Equal(ModelFidelityOutcome.Converted, Feature(result.Fidelity, "pixels").Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, Feature(result.Fidelity, "mips").Outcome);
        Assert.Null(Feature(result.Fidelity, "mips").Bounds);
        Assert.All(result.Fidelity, row => Assert.NotNull(row.Outcome));
    }

    /// <summary>Both typed normal hemispheres preserve R/G and measure only the normalized reconstructed-Z byte quantization.</summary>
    /// <param name="positive">The declared normal hemisphere.</param>
    /// <param name="red">The raw unsigned X sample.</param>
    /// <param name="green">The raw unsigned Y sample.</param>
    /// <param name="blue">The expected quantized reconstructed Z sample.</param>
    [Theory]
    [InlineData(true, 128, 128, 255)]
    [InlineData(false, 128, 128, 0)]
    [InlineData(true, 255, 128, 128)]
    public async Task ExplicitBc5NormalReconstructionHasMeasuredBound(bool positive, byte red, byte green, byte blue)
    {
        var dds = Bc5(red, green);
        var image = Original("DDS", dds, new SceneTextureDescriptor(4, 4),
            [new SceneNormalZReconstruction(positiveZ: positive)]);
        var plan = ModelGltfImages.Plan(image, 5, TestContext.Current.CancellationToken);
        Assert.Null(Feature(plan.Fidelity, "display/0/normal-z").Bounds!.ObservedError);

        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);
        using var decoded = await ReadPng(result.Image);
        Assert.Equal(new Rgba32(red, green, blue, 255), decoded[0, 0]);
        Assert.Equal(dds, image.Source!.Original!.CopyContent());
        var row = Feature(result.Fidelity, "display/0/normal-z");
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(0.5 / 255, row.Bounds!.MaximumError);
        Assert.True(row.Bounds.IsWithinLimit);
        Assert.All(result.Fidelity, value => Assert.NotNull(value.Outcome));
        Assert.Null(result.Image.Source);
    }

    /// <summary>Unsupported signed rules and unknown containers remain explicit limitations instead of guessed pixels.</summary>
    [Fact]
    public void UnknownContainerAndUnsupportedDisplaySemanticsDoNotProducePlaceholders()
    {
        var bytes = Bc5(128, 128);
        var signed = Original("DDS", bytes, new SceneTextureDescriptor(4, 4), [new SceneNormalZReconstruction(true)]);
        var unknown = Original("private-bc5", bytes, new SceneTextureDescriptor(4, 4));
        foreach (var image in new[] { signed, unknown })
        {
            var plan = ModelGltfImages.Plan(image, 0, TestContext.Current.CancellationToken);
            Assert.False(plan.IsSupported);
            Assert.Equal("image.unsupported", plan.LimitationCode);
            Assert.Throws<NotSupportedException>(() =>
                ModelGltfImages.Apply(plan, long.MaxValue, TestContext.Current.CancellationToken));
            Assert.Equal(bytes, image.Source!.Original!.CopyContent());
        }
    }

    /// <summary>
    ///     Known metadata contradictions, unavailable content and unsafe alpha/layout meanings are rejected before pixel
    ///     allocation.
    /// </summary>
    [Fact]
    public void DescriptorsMustAgreeWithTheSelectedSingleSurface()
    {
        var png = Png();
        SceneTextureDescriptor[] descriptors =
        [
            new(2, 1), new(1, 1, isCube: true), new(1, 1, arrayLayers: 2), new(1, 1, layout: "tiled"),
            new(1, 1, alphaMeaning: SceneAlphaMeaning.Premultiplied),
            new(1, 1, alphaMeaning: SceneAlphaMeaning.Auxiliary),
            new(1, 1, mipLevels: [new SceneTextureMip(0, SceneTextureMipPresence.Missing)])
        ];
        foreach (var descriptor in descriptors)
        {
            Assert.False(ModelGltfImages
                .Plan(Original("PNG", png, descriptor), 0, TestContext.Current.CancellationToken).IsSupported);
        }

        var missing = new SceneImage("missing", new SceneImageSource("PNG", new SceneTextureDescriptor(), null,
            missingReason: "Companion absent"));
        Assert.False(ModelGltfImages.Plan(missing, 0, TestContext.Current.CancellationToken).IsSupported);
    }

    /// <summary>PNG CRC/truncation and DDS truncation failures stay visible rather than triggering replacement images.</summary>
    [Fact]
    public void TruncatedContainersAndCorruptPngAreExplicitInvalidSources()
    {
        var png = Png();
        var corrupt = png.ToArray();
        corrupt[29] ^= 1; // IHDR CRC.
        SceneImage[] images =
        [
            new("bad-crc", corrupt), new("truncated", png.AsSpan(0, png.Length - 1)),
            Original("DDS", Bc5(128, 128)[..^1], new SceneTextureDescriptor(4, 4))
        ];
        foreach (var image in images)
        {
            var plan = ModelGltfImages.Plan(image, 0, TestContext.Current.CancellationToken);
            Assert.False(plan.IsSupported);
            Assert.Equal("image.invalid-source", plan.LimitationCode);
            Assert.Throws<NotSupportedException>(() =>
                ModelGltfImages.Apply(plan, long.MaxValue, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Valid sixteen-bit luminance is inspectable but cannot silently lose precision in RGBA8 preparation.</summary>
    [Fact]
    public void HigherPrecisionDdsRequiresAnExplicitHigherPrecisionPath()
    {
        var bytes = DdsHeader([0x34, 0x12], 1, 1);
        Write(bytes, 80, 0x20000);
        Write(bytes, 88, 16);
        Write(bytes, 92, 0xFFFF);
        Assert.Equal(16, DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken).BitsPerPixel);

        var plan = ModelGltfImages.Plan(Original("DDS", bytes, new SceneTextureDescriptor(1, 1)), 0,
            TestContext.Current.CancellationToken);
        Assert.False(plan.IsSupported);
        Assert.Contains("higher-precision", plan.Description, StringComparison.Ordinal);
    }

    /// <summary>Admitted raw and run-length TGA preserve channel order, alpha and declared top-left orientation.</summary>
    /// <param name="rle">Selects RGBA run-length packets instead of raw RGB storage.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TrueColorTgaRoutesThroughThePortableDecoder(bool rle)
    {
        var bytes = Tga(rle);
        var plan = ModelGltfImages.Plan(Original("TGA", bytes, new SceneTextureDescriptor(2, 1)), 6,
            TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported);
        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);
        using var decoded = await ReadPng(result.Image);
        Assert.Equal(new Rgba32(11, 22, 33, rle ? (byte)44 : (byte)255), decoded[0, 0]);
        Assert.Equal(decoded[0, 0], decoded[1, 0]);
    }

    /// <summary>Working-byte admission includes retained input and refuses an undersized budget before decoding.</summary>
    [Fact]
    public void WorkingBudgetIsRequiredForBothPreservationAndConversion()
    {
        SceneImage[] images = [new("png", Png()), Original("DDS", Bc5(128, 128), new SceneTextureDescriptor(4, 4))];
        foreach (var image in images)
        {
            var plan = ModelGltfImages.Plan(image, 0, TestContext.Current.CancellationToken);
            Assert.True(plan.RequiredWorkingBytes > plan.Content.Length);
            Assert.Throws<InvalidDataException>(() =>
                ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes - 1, TestContext.Current.CancellationToken));
            Assert.NotNull(ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken)
                .Image);
        }
    }

    /// <summary>Cancellation takes precedence over planning, decoding and output allocation.</summary>
    [Fact]
    public void PreCanceledRequestsDoNotPrepareImages()
    {
        var image = Original("DDS", Bc5(128, 128), new SceneTextureDescriptor(4, 4));
        var plan = ModelGltfImages.Plan(image, 0, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfImages.Plan(image, 0, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredWorkingBytes, cancellation.Token));
    }

    /// <summary>
    ///     Material processing borrows the same decoded samples used by PNG conversion without repeating decoding or
    ///     reconstruction.
    /// </summary>
    /// <param name="tga">Selects TGA rather than typed BC5 normal reconstruction.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreparedPixelsMatchEncodedOutputAndKeepAdmission(bool tga)
    {
        var image = tga
            ? Original("TGA", Tga(true), new SceneTextureDescriptor(2, 1))
            : Original("DDS", Bc5(128, 128), new SceneTextureDescriptor(4, 4), [new SceneNormalZReconstruction()]);
        var plan = ModelGltfImages.Plan(image, 8, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredWorkingBytes - 1, TestContext.Current.CancellationToken));
        var pixels =
            ModelGltfImages.PreparePixels(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);
        var png = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);
        using var decoded = await ReadPng(png.Image);
        for (var y = 0; y < decoded.Height; y++)
        for (var x = 0; x < decoded.Width; x++)
        {
            var offset = (y * decoded.Width + x) * 4;
            var pixel = decoded[x, y];
            Assert.Equal(new[] { pixel.R, pixel.G, pixel.B, pixel.A }, pixels.Image.Pixels.Slice(offset, 4).ToArray());
        }

        Assert.All(pixels.Fidelity, row => Assert.NotNull(row.Outcome));
        Assert.Equal("image.level-zero-rgba", Feature(pixels.Fidelity, "pixels").ReasonCode);
    }

    /// <summary>Admitted PNG storage expands palette, transparency and grayscale without reducing source channel precision.</summary>
    /// <param name="colorType">The PNG stored channel organization.</param>
    /// <param name="depth">The source sample depth or index width.</param>
    /// <param name="red">The expected expanded red channel.</param>
    /// <param name="green">The expected expanded green channel.</param>
    /// <param name="blue">The expected expanded blue channel.</param>
    /// <param name="alpha">The expected retained or synthesized opaque alpha.</param>
    [Theory]
    [InlineData(0, 2, 170, 170, 170, 255)]
    [InlineData(0, 8, 73, 73, 73, 255)]
    [InlineData(2, 8, 11, 22, 33, 255)]
    [InlineData(3, 1, 44, 55, 66, 37)]
    [InlineData(4, 8, 73, 73, 73, 19)]
    [InlineData(6, 8, 11, 22, 33, 44)]
    public void PngChannelsExpandLosslesslyToIndependentRgba8(byte colorType, byte depth,
        byte red, byte green, byte blue, byte alpha)
    {
        var (channels, count) = colorType switch
        {
            0 => (SceneTextureChannels.Luminance, 1),
            2 => (SceneTextureChannels.Rgb, 3),
            3 => (SceneTextureChannels.Indexed, 1),
            4 => (SceneTextureChannels.LuminanceAlpha, 2),
            _ => (SceneTextureChannels.Rgba, 4)
        };
        byte[] row = colorType switch
        {
            0 => [0, depth == 2 ? (byte)0x80 : (byte)73],
            2 => [0, 11, 22, 33],
            3 => [0, 0x80],
            4 => [0, 73, 19],
            _ => [0, 11, 22, 33, 44]
        };
        var png = SpecializedPng(depth, colorType, row, colorType == 3 ? [11, 22, 33, 44, 55, 66] : null,
            colorType == 3 ? [255, 37] : null);
        var image = Original("PNG", png,
            new SceneTextureDescriptor(1, 1, channels: channels, bitsPerPixel: depth * count));
        var plan = ModelGltfImages.Plan(image, 10, TestContext.Current.CancellationToken);

        Assert.True(plan.CanPreparePixels);
        var first = ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes,
            TestContext.Current.CancellationToken);
        var second = ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes,
            TestContext.Current.CancellationToken);
        Assert.Equal(new[] { red, green, blue, alpha }, first.Image.Pixels.ToArray());
        Assert.True(MemoryMarshal.TryGetArray(first.Image.Pixels, out var firstStorage));
        Assert.True(MemoryMarshal.TryGetArray(second.Image.Pixels, out var secondStorage));
        Assert.NotSame(firstStorage.Array, secondStorage.Array);
        firstStorage.Array![firstStorage.Offset] ^= 255;
        Assert.Equal(new[] { red, green, blue, alpha }, second.Image.Pixels.ToArray());
        Assert.Equal(png, image.Source!.Original!.CopyContent());
        Assert.Equal(png,
            ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken).Image
                .CopyContent());
        Assert.Equal(ModelFidelityOutcome.Converted, Feature(second.Fidelity, "pixels").Outcome);
        Assert.Equal(ModelFidelityOutcome.Exact, Feature(plan.Fidelity, "pixels").Outcome);
    }

    /// <summary>
    ///     PNG copying retains its small encoded-only budget while optional pixel work requires separate bounded
    ///     admission.
    /// </summary>
    [Fact]
    public void PngPixelPreparationHasSeparateBudgetAndCancellation()
    {
        var png = Png();
        var plan = ModelGltfImages.Plan(new SceneImage("legacy", png), 11, TestContext.Current.CancellationToken);
        Assert.Equal(2L * png.Length, plan.RequiredWorkingBytes);
        Assert.True(plan.RequiredPixelWorkingBytes > plan.RequiredWorkingBytes);
        Assert.Equal(png,
            ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken).Image
                .CopyContent());
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes - 1,
                TestContext.Current.CancellationToken));
        Assert.Equal(4,
            ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes, TestContext.Current.CancellationToken)
                .Image.Pixels.Length);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes, cancellation.Token));
    }

    /// <summary>Encoded PNG precision and stored channels cannot silently override a contradictory source descriptor.</summary>
    [Fact]
    public void PngPrecisionAndChannelContradictionsRemainInvalid()
    {
        var png = SpecializedPng(8, 6, [0, 1, 2, 3, 4], null);
        SceneTextureDescriptor[] descriptors =
            [new(1, 1, bitsPerPixel: 64), new(1, 1, channels: SceneTextureChannels.Indexed)];
        foreach (var descriptor in descriptors)
        {
            var plan = ModelGltfImages.Plan(Original("PNG", png, descriptor), 0, TestContext.Current.CancellationToken);
            Assert.False(plan.IsSupported);
            Assert.False(plan.CanPreparePixels);
            Assert.Equal("image.invalid-source", plan.LimitationCode);
        }
    }

    /// <summary>Finds exactly one planned/resolved feature so a duplicate row cannot conceal a missing result.</summary>
    /// <param name="rows">The planned or applied image evidence.</param>
    /// <param name="id">The exact feature identity to assert.</param>
    /// <returns>The unique row with that identity.</returns>
    private static ModelFidelityRow Feature(IReadOnlyList<ModelFidelityRow> rows, string id)
    {
        return Assert.Single(rows, row => row.FeatureId == id);
    }

    /// <summary>Constructs explicit original ownership without filename-based format detection.</summary>
    /// <param name="container">The declared source container.</param>
    /// <param name="bytes">The exact encoded fixture payload.</param>
    /// <param name="descriptor">Its independent source metadata.</param>
    /// <param name="transforms">Optional typed source interpretations.</param>
    /// <returns>An immutable scene image owning the original payload.</returns>
    private static SceneImage Original(string container, byte[] bytes, SceneTextureDescriptor descriptor,
        IEnumerable<SceneImageDisplayTransform>? transforms = null)
    {
        return new SceneImage("source",
            new SceneImageSource(container, descriptor, new SceneImagePayload(container, bytes),
                displayTransforms: transforms));
    }

    /// <summary>Encodes a small true-color fixture through the existing shared PNG exporter.</summary>
    /// <param name="red">The red sample.</param>
    /// <param name="green">The green sample.</param>
    /// <param name="blue">The blue sample.</param>
    /// <returns>A complete one-pixel RGBA PNG.</returns>
    private static byte[] Png(byte red = 11, byte green = 22, byte blue = 33)
    {
        return PngExporter.Encode(new DecodedImage(1, 1, new byte[] { red, green, blue, 255 }),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Decodes the actual prepared output with the library PNG decoder for sample assertions.</summary>
    /// <param name="image">The prepared PNG-only scene image.</param>
    /// <returns>A decoded image owned and disposed by the caller.</returns>
    private static async Task<Image<Rgba32>> ReadPng(SceneImage image)
    {
        using var stream = new MemoryStream(image.CopyContent(), false);
        return await Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);
    }

    /// <summary>Builds one independently encoded one-pixel PNG with a chosen legal depth/type and optional palette.</summary>
    /// <param name="depth">The legal sample or palette-index bit depth.</param>
    /// <param name="color">The PNG color-type number.</param>
    /// <param name="scanline">A complete filtered row including its filter byte.</param>
    /// <param name="palette">Optional RGB palette entries.</param>
    /// <param name="transparency">Optional PNG transparency chunk, including palette-entry alpha.</param>
    /// <returns>A single-image PNG container with independent chunk CRCs.</returns>
    private static byte[] SpecializedPng(byte depth, byte color, byte[] scanline, byte[]? palette,
        byte[]? transparency = null)
    {
        using var stream = new MemoryStream();
        stream.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, 1);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 1);
        header[8] = depth;
        header[9] = color;
        Chunk(stream, "IHDR"u8, header);
        if (palette is not null)
        {
            Chunk(stream, "PLTE"u8, palette);
        }

        if (transparency is not null)
        {
            Chunk(stream, "tRNS"u8, transparency);
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, true))
        {
            zlib.Write(scanline);
        }

        Chunk(stream, "IDAT"u8, compressed.ToArray());
        Chunk(stream, "IEND"u8, []);
        return stream.ToArray();
    }

    /// <summary>Writes a fixture PNG chunk with a straightforward bitwise CRC independent of the production lookup table.</summary>
    /// <param name="stream">The caller-owned fixture destination.</param>
    /// <param name="tag">The exact four-byte chunk name.</param>
    /// <param name="content">The encoded chunk contents.</param>
    private static void Chunk(Stream stream, ReadOnlySpan<byte> tag, ReadOnlySpan<byte> content)
    {
        Span<byte> integer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(integer, content.Length);
        stream.Write(integer);
        stream.Write(tag);
        stream.Write(content);
        var crc = uint.MaxValue;
        foreach (var value in tag)
        {
            crc = UpdateCrc(crc, value);
        }

        foreach (var value in content)
        {
            crc = UpdateCrc(crc, value);
        }

        BinaryPrimitives.WriteUInt32BigEndian(integer, ~crc);
        stream.Write(integer);
    }

    /// <summary>Accumulates one fixture byte through the standard reflected CRC polynomial.</summary>
    /// <param name="crc">The running uncomplemented CRC.</param>
    /// <param name="value">The next encoded byte.</param>
    /// <returns>The updated uncomplemented CRC.</returns>
    private static uint UpdateCrc(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++)
        {
            crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xEDB88320u);
        }

        return crc;
    }

    /// <summary>Builds a BC5 level with constant unsigned channels and no fabricated lower levels.</summary>
    /// <param name="red">The constant first-channel sample.</param>
    /// <param name="green">The constant second-channel sample.</param>
    /// <returns>A legacy ATI2 DDS containing exactly one 4-by-4 block.</returns>
    private static byte[] Bc5(byte red, byte green)
    {
        var block = new byte[16];
        block[0] = block[1] = red;
        block[8] = block[9] = green;
        var bytes = DdsHeader(block, 4, 4);
        Write(bytes, 80, 4);
        "ATI2"u8.CopyTo(bytes.AsSpan(84));
        return bytes;
    }

    /// <summary>Creates the fixed legacy DDS header with only required structural declarations.</summary>
    /// <param name="payload">Encoded level-zero samples to append.</param>
    /// <param name="width">The positive declared width.</param>
    /// <param name="height">The positive declared height.</param>
    /// <returns>A DDS buffer whose pixel-format fields the fixture caller fills explicitly.</returns>
    private static byte[] DdsHeader(byte[] payload, int width, int height)
    {
        var bytes = new byte[128 + payload.Length];
        "DDS "u8.CopyTo(bytes);
        Write(bytes, 4, 124);
        Write(bytes, 8, 0x1007);
        Write(bytes, 12, (uint)height);
        Write(bytes, 16, (uint)width);
        Write(bytes, 76, 32);
        Write(bytes, 108, 0x1000);
        payload.CopyTo(bytes, 128);
        return bytes;
    }

    /// <summary>Writes a legacy DDS little-endian field.</summary>
    /// <param name="bytes">The fixture container to modify.</param>
    /// <param name="offset">The exact four-byte field offset.</param>
    /// <param name="value">The declared unsigned field value.</param>
    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
    }

    /// <summary>Creates two repeated top-left true-color TGA pixels with raw RGB or one RGBA run packet.</summary>
    /// <param name="rle">Whether to emit one run-length RGBA packet.</param>
    /// <returns>The complete two-pixel TGA without optional footer metadata.</returns>
    private static byte[] Tga(bool rle)
    {
        var bytes = new byte[18 + (rle ? 5 : 6)];
        bytes[2] = rle ? (byte)10 : (byte)2;
        bytes[12] = 2;
        bytes[14] = 1;
        bytes[16] = rle ? (byte)32 : (byte)24;
        bytes[17] = rle ? (byte)0x28 : (byte)0x20;
        if (rle)
        {
            new byte[] { 0x81, 33, 22, 11, 44 }.CopyTo(bytes, 18);
        }
        else
        {
            new byte[] { 33, 22, 11, 33, 22, 11 }.CopyTo(bytes, 18);
        }

        return bytes;
    }
}
