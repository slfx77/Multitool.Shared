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
using ModelRoot = SharpGLTF.Schema2.ModelRoot;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks signed normal sample lowering, full-width channel processing and actual bound PNG16 publication.</summary>
public sealed class ModelGltfSignedBc5ImageTests
{
    private const long ImageBudget = 128L * 1024 * 1024;

    /// <summary>Both declared hemispheres retain signed endpoint precision until the measured PNG16 store.</summary>
    /// <param name="positive">The explicitly declared Z hemisphere.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SignedSamplesUsePng16AndReportMeasuredLowering(bool positive)
    {
        var source = SignedImage(positive);
        var original = source.Source!.Original!.CopyContent();
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfImages.Plan(source, 7, token);
        Assert.True(plan.IsSupported, plan.Description);
        Assert.False(plan.CanPreparePixels);
        Assert.True(plan.CanPreparePixels16);
        Assert.Equal("dds-snorm-normal-to-png16", plan.Recipe);
        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, true, token);
        Assert.Null(result.PreparedPixels);
        Assert.NotNull(result.PreparedPixels16);
        Assert.Null(result.Image.Source);
        Assert.Null(source.Source.StandardPayload);
        Assert.Equal(original, source.Source.Original.CopyContent());
        var encoded = result.Image.CopyContent();
        Assert.Equal(16, encoded[24]);
        using var decoded = Image.Load<Rgba64>(encoded);
        var pixel = decoded[0, 0];
        Assert.NotEqual(0, pixel.R % 257);
        AssertNormal(pixel, positive, false, ushort.MaxValue);
        var pixels = Assert.Single(result.Fidelity, row => row.FeatureId == "pixels");
        Assert.Equal(ModelFidelityOutcome.Approximated, pixels.Outcome);
        Assert.Equal("image.signed-normal-png16-quantized", pixels.ReasonCode);
        Assert.True(pixels.Bounds!.IsWithinLimit);
        Assert.True(pixels.Bounds.ObservedError > 0);
        var decode = Assert.Single(result.Fidelity, row => row.FeatureId == "pixels/signed-decode");
        Assert.Equal(ModelFidelityOutcome.Approximated, decode.Outcome);
        Assert.Equal(1d / 33554432, decode.Bounds!.MaximumError);
        Assert.True(decode.Bounds.IsWithinLimit);
        Assert.Contains("filtering", pixels.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Fidelity, row => row.ReasonCode == "image.reader-lossless-standard");
        Assert.All(result.Fidelity, row => Assert.Equal(new SceneElementRef(SceneElementKind.Image, 7), row.Target));
        Assert.True(Assert.Single(result.Fidelity, row => row.FeatureId == "display/0/normal-z").Bounds!.IsWithinLimit);
    }

    /// <summary>Complete admission, pre-cancellation and the RGBA8 refusal remain independent of successful PNG16 support.</summary>
    [Fact]
    public void SignedPreparationHonorsBudgetCancellationAndPrecisionBoundary()
    {
        var image = SignedImage(true);
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfImages.Plan(image, 0, token);
        Assert.Throws<InvalidDataException>(() => ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes - 1, token));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfImages.Plan(image, 0, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfImages.PreparePixels16(plan, plan.RequiredWorkingBytes, canceled.Token));
        Assert.NotNull(ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, token).Image);
    }

    /// <summary>Signed storage requires an explicit matching normal interpretation; unsigned storage cannot enter that route.</summary>
    [Fact]
    public void StorageAndTypedSignedRuleMustAgree()
    {
        var signedBytes = SignedDds();
        var unsignedBytes = (byte[])signedBytes.Clone();
        "ATI2"u8.CopyTo(unsignedBytes.AsSpan(84));
        var descriptor = new SceneTextureDescriptor(4, 4, colorSpace: SceneColorSpace.Linear);
        SceneImage[] rejected =
        [
            new("undeclared", new SceneImageSource("DDS", descriptor, new SceneImagePayload("DDS", signedBytes))),
            new("unsigned rule", new SceneImageSource("DDS", descriptor, new SceneImagePayload("DDS", signedBytes),
                displayTransforms: [new SceneNormalZReconstruction()])),
            new("unsigned bytes", new SceneImageSource("DDS", descriptor, new SceneImagePayload("DDS", unsignedBytes),
                displayTransforms: [new SceneNormalZReconstruction(true)]))
        ];
        foreach (var image in rejected)
        {
            Assert.False(ModelGltfImages.Plan(image, 0, TestContext.Current.CancellationToken).IsSupported);
        }
    }

    /// <summary>A signed normal interpretation cannot silently remap the same signed data into unsigned scalar alpha.</summary>
    [Fact]
    public void SignedNormalReusedAsScalarIsRefused()
    {
        var source = Document(true);
        var original = source.Images[0].Source!.Original!.CopyContent();
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(ImageBudget), ImageBudget), new ModelConvertOptions(),
            TestContext.Current.CancellationToken);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, limitation => limitation.Contains("signed scalar", StringComparison.Ordinal));
        Assert.Equal(original, source.Images[0].Source!.Original!.CopyContent());
        Assert.Null(source.Images[0].Source!.StandardPayload);
    }

    /// <summary>Word-level green inversion and scalar selection preserve non-byte-aligned low bits at the exact pixel budget.</summary>
    [Fact]
    public void FullWidthNormalProcessingKeepsLowBitsAndExactBudget()
    {
        var normalBytes = Words(17, 4097, 60003, 123);
        var scalarBytes = Words(19, 53, 107, 197);
        var normal = new Rgba16Image(1, 1, normalBytes);
        var scalar = new Rgba16Image(1, 1, scalarBytes);
        var plan = ModelGltfNormalMaps.Plan(3, new SceneTextureBinding(0, 0),
            new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored),
            new SceneTextureBinding(1, 0), SceneTextureChannel.Green, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() => ModelGltfNormalMaps.Apply(plan, normal, scalar, 23,
            TestContext.Current.CancellationToken));
        var result = ModelGltfNormalMaps.Apply(plan, normal, scalar, 24, TestContext.Current.CancellationToken);
        Assert.Equal(Words(17, 61438, 60003, 53), result.Image.Pixels.ToArray());
        Assert.Equal(Words(17, 4097, 60003, 123), normalBytes);
        Assert.Equal(Words(19, 53, 107, 197), scalarBytes);
        Assert.All(result.Fidelity, row => Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome));
    }

    /// <summary>The real lowering workspace preserves PNG16 normals and an independent, differently sized scalar image.</summary>
    [Fact]
    public void NormalGreenAndByteScalarStayWideThroughLowering()
    {
        var source = Document();
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(ImageBudget), ImageBudget), new ModelConvertOptions(),
            TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);
        var material = Assert.Single(result.Document.Materials);
        Assert.NotEqual(material.NormalTexture!.Value.ImageIndex, material.SpecularTexture!.Value.ImageIndex);
        var image = result.Document.Images[material.NormalTexture!.Value.ImageIndex];
        using var decoded = Image.Load<Rgba64>(image.CopyContent());
        Assert.Equal((4, 4), (decoded.Width, decoded.Height));
        AssertNormal(decoded[0, 0], true, true, ushort.MaxValue);
        using var scalar =
            Image.Load<Rgba32>(result.Document.Images[material.SpecularTexture.Value.ImageIndex].CopyContent());
        Assert.Equal((2, 1), (scalar.Width, scalar.Height));
        Assert.Equal(new Rgba32(19, 53, 107, 53), scalar[0, 0]);
        Assert.Equal(new Rgba32(71, 89, 131, 89), scalar[1, 0]);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Contains(result.Fidelity.Rows, row => row.FeatureId == "pixels/signed-store" &&
                                                     row.ReasonCode == "image.signed-normal-png16-quantized" &&
                                                     row.Outcome == ModelFidelityOutcome.Approximated &&
                                                     row.Bounds!.IsWithinLimit);
        Assert.Contains(result.Fidelity.Rows, row => row.FeatureId == "pixels/signed-decode" &&
                                                     row.Outcome == ModelFidelityOutcome.Approximated &&
                                                     row.Bounds!.IsWithinLimit);
        Assert.Contains(result.Fidelity.Rows, row => row.FeatureId == "pixels" &&
                                                     row.ReasonCode == "image.only-derived-output");
        Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "specular-map.channel-to-alpha" &&
                                                     row.Outcome == ModelFidelityOutcome.Converted);
        Assert.Null(source.Images[0].Source!.StandardPayload);
        Assert.Equal(SignedDds(), source.Images[0].Source!.Original!.CopyContent());
    }

    /// <summary>Registered GLB writing binds independent normal and scalar PNGs with their own source dimensions.</summary>
    /// <returns>Completion after independent GLB/PNG readback and retirement of the unique test directory.</returns>
    [Fact]
    public async Task RegisteredWriterPublishesSignedNormalAsPng16()
    {
        var source = Document();
        var writer = new ModelGlbWriter(ImageBudget);
        var token = TestContext.Current.CancellationToken;
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = writer.Plan(source, environment, new ModelConvertOptions(), token);
        Assert.True(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
        var directory = Directory.CreateTempSubdirectory("mt-signed-bc5-").FullName;
        var tempRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(directory), tempRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(directory).StartsWith("mt-signed-bc5-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The signed BC5 test directory must be inside the temporary directory.");
        }

        try
        {
            var output = Path.Combine(directory, "normal.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            Assert.Equal(0, result.Fidelity.PendingCount);
            var graph = ModelRoot.Load(output);
            var material = Assert.Single(graph.LogicalMaterials);
            var normal = material.FindChannel("Normal")!.Value.Texture!;
            var scalar = material.FindChannel("SpecularFactor")!.Value.Texture!;
            Assert.NotSame(normal.PrimaryImage, scalar.PrimaryImage);
            var encoded = normal.PrimaryImage.Content.Content.ToArray();
            Assert.Equal(16, encoded[24]);
            using var decoded = Image.Load<Rgba64>(encoded);
            Assert.Equal((4, 4), (decoded.Width, decoded.Height));
            AssertNormal(decoded[0, 0], true, true, ushort.MaxValue);
            using var scalarPixels = Image.Load<Rgba32>(scalar.PrimaryImage.Content.Content.ToArray());
            Assert.Equal((2, 1), (scalarPixels.Width, scalarPixels.Height));
            Assert.Equal(new Rgba32(19, 53, 107, 53), scalarPixels[0, 0]);
            Assert.Equal(new Rgba32(71, 89, 131, 89), scalarPixels[1, 0]);
            Assert.Contains(result.Fidelity.Rows, row => row.FeatureId == "pixels/signed-store" &&
                                                         row.Outcome == ModelFidelityOutcome.Approximated &&
                                                         row.Bounds!.IsWithinLimit);
            Assert.Contains(result.Fidelity.Rows, row => row.FeatureId == "pixels/signed-decode" &&
                                                         row.Outcome == ModelFidelityOutcome.Approximated &&
                                                         row.Bounds!.IsWithinLimit);
            Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsUsed);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Compares decoded PNG16 against signed Float32 endpoint samples and the declared hemisphere.</summary>
    /// <param name="pixel">An independently decoded PNG sample.</param>
    /// <param name="positive">The selected Z hemisphere.</param>
    /// <param name="invertGreen">Whether the material declared downward green.</param>
    /// <param name="alpha">The exact expected word, including any byte promotion.</param>
    private static void AssertNormal(Rgba64 pixel, bool positive, bool invertGreen, int alpha)
    {
        double x = -64 / 127f, y = 32 / 127f;
        var z = Math.Sqrt(Math.Max(0, 1 - x * x - y * y)) * (positive ? 1 : -1);
        var limit = 1d / 65535 + 1e-15;
        Assert.InRange(Math.Abs(pixel.R / 65535d * 2 - 1 - x), 0, limit);
        Assert.InRange(Math.Abs(pixel.G / 65535d * 2 - 1 - (invertGreen ? -y : y)), 0, limit);
        Assert.InRange(Math.Abs(pixel.B / 65535d * 2 - 1 - z), 0, limit);
        Assert.Equal((ushort)alpha, pixel.A);
    }

    /// <summary>Creates explicitly interpreted original signed DDS ownership without a produced standard payload.</summary>
    /// <param name="positive">The declared normal hemisphere.</param>
    /// <returns>The immutable signed source image.</returns>
    private static SceneImage SignedImage(bool positive)
    {
        return new SceneImage("signed normal", new SceneImageSource("DDS",
            new SceneTextureDescriptor(4, 4, colorSpace: SceneColorSpace.Linear, bitsPerPixel: 8),
            new SceneImagePayload("DDS", SignedDds()), displayTransforms:
            [new SceneNormalZReconstruction(true, positive, SceneValueProvenance.Authored)]));
    }

    /// <summary>Builds one original BC5S block with signed endpoints that cannot survive an RGBA8 round trip exactly.</summary>
    /// <returns>A complete 4-by-4 signed DDS.</returns>
    private static byte[] SignedDds()
    {
        var bytes = new byte[144];
        "DDS "u8.CopyTo(bytes);
        foreach (var (offset, value) in new (int, uint)[]
                     { (4, 124), (8, 0x1007), (12, 4), (16, 4), (76, 32), (80, 4), (108, 0x1000) })
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
        }

        "BC5S"u8.CopyTo(bytes.AsSpan(84));
        bytes[128] = bytes[129] = 192;
        bytes[136] = bytes[137] = 32;
        return bytes;
    }

    /// <summary>Builds exact little-endian word fixtures.</summary>
    /// <param name="values">Complete RGBA words.</param>
    /// <returns>Owned packed bytes.</returns>
    private static byte[] Words(params ushort[] values)
    {
        var bytes = new byte[values.Length * 2];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(index * 2), values[index]);
        }

        return bytes;
    }

    /// <summary>Declares a normal and a distinct scalar with unequal image dimensions on a drawn triangle.</summary>
    /// <param name="signedAsScalar">Whether to deliberately reuse the signed normal as unsupported scalar input.</param>
    /// <returns>A complete source-material document for real lowering and GLB publication.</returns>
    private static ModelDocument Document(bool signedAsScalar = false)
    {
        var multiply =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero);
        var layers = new[]
        {
            new SceneTextureLayer(SceneTextureLayerRole.Normal, new SceneTextureBinding(0, 0),
                SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One, Vector4.One),
            new SceneTextureLayer(SceneTextureLayerRole.Specular, new SceneTextureBinding(signedAsScalar ? 0 : 1, 0),
                new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green, SceneTextureChannel.Blue,
                    SceneTextureChannel.Green),
                multiply, multiply, Vector4.One, Vector4.One)
        };
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var material = SceneMaterial.FromSource("normal", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, layers, specularFactor: .25f,
            normalGreen: new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored)), state);
        byte[] scalar = [19, 53, 107, 197, 71, 89, 131, 211];
        return new ModelDocument("fixture", "signed BC5 normal", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 0)
                ])
            ],
            [material],
            [
                SignedImage(true),
                new SceneImage("scalar",
                    PngExporter.Encode(new DecodedImage(2, 1, scalar), TestContext.Current.CancellationToken))
            ],
            [new SceneSampler()], units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
