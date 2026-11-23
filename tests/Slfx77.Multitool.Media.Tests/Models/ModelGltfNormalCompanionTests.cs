// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;
using ModelRoot = SharpGLTF.Schema2.ModelRoot;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks explicit scalar-channel routing through real writer admission, pixels, final bindings, and publication.</summary>
public sealed class ModelGltfNormalCompanionTests
{
    private const long ImageBudget = 128L * 1024 * 1024;

    /// <summary>Saved GLB keeps the static Phong coefficient in HDR color and independently packs its red mask.</summary>
    /// <param name="lightingModel">The source lighting model permitting approximate PBR conversion.</param>
    [Theory]
    [InlineData(SceneLightingModel.Phong)]
    [InlineData(SceneLightingModel.BlinnPhong)]
    public async Task HighPhongStrengthSurvivesPublicationWithIndependentScalarMask(SceneLightingModel lightingModel)
    {
        var color = new Vector3(.5f, .25f, 1f);
        var source = Fixture(SceneTextureChannel.Red, lightingModel: lightingModel, specularFactor: 3,
            specularColor: color, clampSpecular: false);
        var original = source.Materials[0];
        var registry = new ModelWriterRegistry([new ModelGlbWriter(ImageBudget)]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(source, environment, options, TestContext.Current.CancellationToken);
        const string prefix = "mt-phong-companion-";
        var directory = Directory.CreateTempSubdirectory(prefix).FullName;
        try
        {
            var output = Path.Combine(directory, "phong.glb");
            var result = await registry.WriteAsync(new ModelWriteRequest(plan, output),
                TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            var graph = ModelRoot.Load(output);
            var material = Assert.Single(graph.LogicalMaterials);
            var json = JsonNode.Parse(graph.GetJsonPreview())!;
            var extension = json["materials"]![0]!["extensions"]!["KHR_materials_specular"]!;
            Assert.Equal(1f, extension["specularFactor"]?.GetValue<float>() ?? 1f);
            Assert.Equal(1.5f, extension["specularColorFactor"]![0]!.GetValue<float>());
            Assert.Equal(.75f, extension["specularColorFactor"]![1]!.GetValue<float>());
            Assert.Equal(3f, extension["specularColorFactor"]![2]!.GetValue<float>());
            var scalar = material.FindChannel("SpecularFactor")!.Value;
            Assert.Equal(new Rgba32(19, 53, 107, 19), Pixel(scalar.Texture!.PrimaryImage.Content.Content.ToArray()));
            var normal = material.FindChannel("Normal")!.Value;
            Assert.NotSame(normal.Texture!.PrimaryImage, scalar.Texture.PrimaryImage);
            Assert.Equal(new Rgba32(11, 233, 33, 44), Pixel(normal.Texture.PrimaryImage.Content.Content.ToArray()));
            Assert.Contains(result.Fidelity.Rows, row => row.FeatureId == "material/source/specular-factor" &&
                                                         row.Outcome == ModelFidelityOutcome.Degraded);
            Assert.Equal(0, result.Fidelity.PendingCount);
            Assert.Same(original, source.Materials[0]);
            Assert.Equal(3f, original.Source!.SpecularFactor);
            Assert.Equal(color, original.Source.SpecularColor);
            Assert.Equal(SceneTextureChannel.Red, original.Layers[1].Swizzle.Alpha);
            Assert.Equal(new Rgba32(19, 53, 107, 197), Pixel(source.Images[1].CopyContent()));
        }
        finally
        {
            var resolved = Path.GetFullPath(directory);
            var temporaryRoot = Path.GetFullPath(Path.GetTempPath())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Assert.StartsWith(temporaryRoot, resolved, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(prefix, Path.GetFileName(resolved), StringComparison.Ordinal);
            Directory.Delete(resolved, true);
        }
    }

    /// <summary>
    ///     Selected companion samples reach alpha while normal RGB, scalar factors, and original declarations remain
    ///     independent.
    /// </summary>
    /// <param name="channel">The declared scalar selector, with values chosen to differ from the normal's channels.</param>
    /// <param name="expectedAlpha">The exact selected byte or declared constant.</param>
    [Theory]
    [InlineData(SceneTextureChannel.Red, 19)]
    [InlineData(SceneTextureChannel.Green, 53)]
    [InlineData(SceneTextureChannel.Blue, 107)]
    [InlineData(SceneTextureChannel.Zero, 0)]
    [InlineData(SceneTextureChannel.One, 255)]
    public void SelectedChannelReachesIndependentSpecularAlpha(SceneTextureChannel channel, byte expectedAlpha)
    {
        var source = Fixture(channel);
        var originalMaterial = source.Materials[0];
        var originalLayer = originalMaterial.Layers[1];
        var originalImages = source.Images.Select(image => image.CopyContent()).ToArray();
        var strict = SceneMaterialSummary.Derive(originalMaterial.Name, originalMaterial.Source!,
            originalMaterial.RenderState);
        Assert.Null(strict.Material.SpecularTexture);
        Assert.Contains(strict.Issues, issue => issue.Feature == "layers/1");

        var plan = Plan(source);
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        var material = Assert.Single(result.Document.Materials);
        var normal = Assert.IsType<SceneTextureBinding>(material.NormalTexture);
        var scalar = Assert.IsType<SceneTextureBinding>(material.SpecularTexture);
        Assert.NotEqual(normal.ImageIndex, scalar.ImageIndex);
        Assert.Equal(.25f, material.SpecularFactor);
        Assert.Equal(new Rgba32(11, 233, 33, 44),
            Pixel(result.Document.Images[normal.ImageIndex].CopyContent()));
        Assert.Equal(new Rgba32(19, 53, 107, expectedAlpha),
            Pixel(result.Document.Images[scalar.ImageIndex].CopyContent()));
        Assert.Equal(2, result.Document.Images.Count);
        Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "specular-map.channel-to-alpha" &&
                                                     row.Outcome == ModelFidelityOutcome.Converted &&
                                                     row.Target == new SceneElementRef(SceneElementKind.Material, 0));
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Same(originalMaterial, source.Materials[0]);
        Assert.Same(originalLayer, source.Materials[0].Layers[1]);
        Assert.Equal(channel, originalLayer.Swizzle.Alpha);
        Assert.Equal(new SceneTextureBinding(1, 0), originalLayer.Binding);
        Assert.Equal(SceneValueProvenance.Authored, source.Materials[0].NormalGreen!.Provenance);
        Assert.Equal(source.SourceIdentity, result.Document.SourceIdentity);
        Assert.Equal(source.SourceProvenance, result.Document.SourceProvenance);
        for (var index = 0; index < originalImages.Length; index++)
        {
            Assert.Equal(originalImages[index], source.Images[index].CopyContent());
        }
    }

    /// <summary>
    ///     Actual GLB readback preserves unequal dimensions and independent sampling without rewriting another RGB
    ///     consumer of the original companion.
    /// </summary>
    [Fact]
    public async Task RegisteredWriterPreservesUnequalExtentsSamplingAndIndependentSpecularColor()
    {
        var scalarBinding = new SceneTextureBinding(1, 1)
        {
            Transform = new SceneTextureTransform(new Vector2(.25f, .125f), new Vector2(2, .5f))
        };
        var scalarBytes = PngExporter.Encode(new DecodedImage(2, 1,
            new byte[] { 19, 53, 107, 197, 71, 89, 131, 211 }), TestContext.Current.CancellationToken);
        var source = Fixture(SceneTextureChannel.Red, true, scalarBinding,
            scalarImage: new SceneImage("two scalar samples", scalarBytes));
        var registry = new ModelWriterRegistry([new ModelGlbWriter(ImageBudget)]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var directory = Directory.CreateTempSubdirectory("mt-normal-companion-").FullName;
        try
        {
            var output = Path.Combine(directory, "companion.glb");
            var result = await registry.WriteAsync(new ModelWriteRequest(plan, output),
                TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            var graph = ModelRoot.Load(output);
            var material = Assert.Single(graph.LogicalMaterials);
            var normal = material.FindChannel("Normal")!.Value;
            var scalar = material.FindChannel("SpecularFactor")!.Value;
            var color = material.FindChannel("SpecularColor")!.Value;
            Assert.NotSame(normal.Texture!.PrimaryImage, scalar.Texture!.PrimaryImage);
            Assert.NotSame(scalar.Texture.PrimaryImage, color.Texture!.PrimaryImage);
            Assert.Equal(new Rgba32(11, 233, 33, 44), Pixel(normal.Texture.PrimaryImage.Content.Content.ToArray()));
            using var scalarPixels = Image.Load<Rgba32>(scalar.Texture.PrimaryImage.Content.Content.ToArray());
            using var normalPixels = Image.Load<Rgba32>(normal.Texture.PrimaryImage.Content.Content.ToArray());
            using var colorPixels = Image.Load<Rgba32>(color.Texture.PrimaryImage.Content.Content.ToArray());
            Assert.Equal((1, 1), (normalPixels.Width, normalPixels.Height));
            Assert.Equal((2, 1), (scalarPixels.Width, scalarPixels.Height));
            Assert.Equal((2, 1), (colorPixels.Width, colorPixels.Height));
            Assert.Equal(new Rgba32(19, 53, 107, 19), scalarPixels[0, 0]);
            Assert.Equal(new Rgba32(71, 89, 131, 71), scalarPixels[1, 0]);
            Assert.Equal(new Rgba32(71, 89, 131, 211), colorPixels[1, 0]);
            Assert.Equal(new Rgba32(19, 53, 107, 197), Pixel(color.Texture.PrimaryImage.Content.Content.ToArray()));
            var json = JsonNode.Parse(graph.GetJsonPreview())!;
            var scalarInfo = json["materials"]![0]!["extensions"]!["KHR_materials_specular"]!["specularTexture"]!;
            var transform = scalarInfo["extensions"]!["KHR_texture_transform"]!;
            Assert.Equal(.25f, transform["offset"]![0]!.GetValue<float>());
            Assert.Equal(.125f, transform["offset"]![1]!.GetValue<float>());
            Assert.Equal(2f, transform["scale"]![0]!.GetValue<float>());
            Assert.Equal(.5f, transform["scale"]![1]!.GetValue<float>());
            var scalarTexture = json["textures"]![scalarInfo["index"]!.GetValue<int>()]!;
            var scalarSampler = json["samplers"]![scalarTexture["sampler"]!.GetValue<int>()]!;
            Assert.Equal(33071, scalarSampler["wrapS"]!.GetValue<int>());
            Assert.Equal(33071, scalarSampler["wrapT"]!.GetValue<int>());
            Assert.Equal(.25f,
                json["materials"]![0]!["extensions"]!["KHR_materials_specular"]!["specularFactor"]!.GetValue<float>());
            Assert.Equal("models/companion.fixture",
                json["extras"]!["multitoolSource"]!["relativePath"]!.GetValue<string>());
            Assert.Equal(new string('b', 64), json["extras"]!["multitoolSource"]!["sha256"]!.GetValue<string>());
            Assert.Equal(new Rgba32(19, 53, 107, 197), Pixel(source.Images[1].CopyContent()));
            Assert.Equal(SceneTextureChannel.Red, source.Materials[0].Layers[1].Swizzle.Alpha);
            Assert.Equal(0, result.Fidelity.PendingCount);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    ///     Different sampling operations remain independent after scalar selection, instead of blocking or merging.
    /// </summary>
    /// <param name="differentUv">Selects a UV offset mismatch instead of a sampler identity mismatch.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DifferentSamplingRemainsIndependent(bool differentUv)
    {
        var binding = differentUv
            ? new SceneTextureBinding(1, 0) { Transform = new SceneTextureTransform(new Vector2(.25f, 0), Vector2.One) }
            : new SceneTextureBinding(1, 1);
        var source = Fixture(SceneTextureChannel.Red, specularBinding: binding);

        var plan = ModelGltfMaterials.Plan(source, 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Null(plan.NormalMapPlan!.Specular);
        var result = ModelGltfLowering.Apply(Plan(source), ImageBudget, TestContext.Current.CancellationToken);
        var scalar = result.Document.Materials[0].SpecularTexture!.Value;
        Assert.Equal(binding.SamplerIndex, scalar.SamplerIndex);
        Assert.Equal(binding.Transform, scalar.Transform);
        Assert.NotEqual(result.Document.Materials[0].NormalTexture!.Value.ImageIndex, scalar.ImageIndex);
        Assert.Equal(new Rgba32(19, 53, 107, 19), Pixel(result.Document.Images[scalar.ImageIndex].CopyContent()));
        Assert.Equal(binding, source.Materials[0].Layers[1].Binding);
    }

    /// <summary>Already ordinary alpha maps remain separate and keep their independent sampler instead of requesting a merge.</summary>
    [Fact]
    public void IdentityAlphaCompanionRemainsIndependent()
    {
        var source = Fixture(SceneTextureChannel.Alpha, specularBinding: new SceneTextureBinding(1, 1));
        var materialPlan = ModelGltfMaterials.Plan(source, 0, TestContext.Current.CancellationToken);
        Assert.True(materialPlan.IsSupported);
        Assert.Null(materialPlan.NormalMapPlan!.Specular);

        var result = ModelGltfLowering.Apply(Plan(source), ImageBudget, TestContext.Current.CancellationToken);

        var material = Assert.Single(result.Document.Materials);
        var normal = material.NormalTexture!.Value;
        var scalar = material.SpecularTexture!.Value;
        Assert.NotEqual(normal.ImageIndex, scalar.ImageIndex);
        Assert.NotEqual(normal.SamplerIndex, scalar.SamplerIndex);
        Assert.Equal(new Rgba32(11, 233, 33, 44), Pixel(result.Document.Images[normal.ImageIndex].CopyContent()));
        Assert.Equal(new Rgba32(19, 53, 107, 197), Pixel(result.Document.Images[scalar.ImageIndex].CopyContent()));
        Assert.DoesNotContain(result.Fidelity.Rows, row => row.FeatureId == "specular-map/alpha");
    }

    /// <summary>Companion routing does not turn unknown game normal interpretation into verified evidence.</summary>
    [Fact]
    public void UnknownGreenRemainsExplicitAfterIndependentScalarConversion()
    {
        var source = Fixture(SceneTextureChannel.Red, greenProvenance: SceneValueProvenance.Unknown);
        var result = ModelGltfLowering.Apply(Plan(source), ImageBudget, TestContext.Current.CancellationToken);
        Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "normal-map.green-unknown" &&
                                                     row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "specular-map.channel-to-alpha");
    }

    /// <summary>Scalar conversion copies all sixteen source bits, keeps RGB and leaves another consumer's alpha unchanged.</summary>
    [Fact]
    public void FullWidthScalarRemainsIndependentOfByteNormal()
    {
        ushort[] words = [19, 4097, 60003, 197, 71, 8195, 40001, 211];
        var original = Rgba16DdsFixture.Dds(2, 1, words);
        var descriptor = new SceneTextureDescriptor(2, 1, bitsPerPixel: 64, channels: SceneTextureChannels.Rgba,
            alphaMeaning: SceneAlphaMeaning.Straight, layout: "linear");
        var source = Fixture(SceneTextureChannel.Green, true,
            scalarImage: new SceneImage("wide scalar", new SceneImageSource("DDS", descriptor,
                new SceneImagePayload("DDS", original))));
        var result = ModelGltfLowering.Apply(Plan(source), ImageBudget, TestContext.Current.CancellationToken);
        var material = result.Document.Materials[0];
        var scalarBytes = result.Document.Images[material.SpecularTexture!.Value.ImageIndex].CopyContent();
        Assert.Equal(16, scalarBytes[24]);
        using var scalar = Image.Load<Rgba64>(scalarBytes);
        using var color =
            Image.Load<Rgba64>(result.Document.Images[material.SpecularColorTexture!.Value.ImageIndex].CopyContent());
        Assert.Equal((2, 1), (scalar.Width, scalar.Height));
        Assert.Equal(new Rgba64(19, 4097, 60003, 4097), scalar[0, 0]);
        Assert.Equal(new Rgba64(71, 8195, 40001, 8195), scalar[1, 0]);
        Assert.Equal(new Rgba64(19, 4097, 60003, 197), color[0, 0]);
        Assert.Equal(new Rgba64(71, 8195, 40001, 211), color[1, 0]);
        Assert.Equal(new Rgba32(11, 233, 33, 44),
            Pixel(result.Document.Images[material.NormalTexture!.Value.ImageIndex].CopyContent()));
        Assert.Equal(original, source.Images[1].Source!.Original!.CopyContent());
        Assert.Equal(0, result.Fidelity.PendingCount);
    }

    /// <summary>Both component widths admit exactly input plus output storage and reject cancellation before copying.</summary>
    [Fact]
    public void ScalarAlphaRequiresExactBudgetAndHonorsPreCancellation()
    {
        var layer = Layer(SceneTextureLayerRole.Specular, new SceneTextureBinding(1, 0), SceneTextureChannel.Green);
        var plan = new ModelGltfScalarAlphaPlan(0, 1, layer);
        byte[] bytes = [19, 53, 107, 197];
        var source = new DecodedImage(1, 1, bytes);
        byte[] wide = [19, 0, 1, 16, 107, 0, 197, 0];
        var source16 = new Rgba16Image(1, 1, wide);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => ModelGltfScalarAlpha.Apply(plan, source, 7, token));
        Assert.Throws<InvalidDataException>(() => ModelGltfScalarAlpha.Apply(plan, source16, 15, token));
        Assert.Equal(new byte[] { 19, 53, 107, 53 },
            ModelGltfScalarAlpha.Apply(plan, source, 8, token).Pixels.ToArray());
        var result16 = ModelGltfScalarAlpha.Apply(plan, source16, 16, token);
        Assert.Equal((ushort)4097, BinaryPrimitives.ReadUInt16LittleEndian(result16.Pixels.Span[6..]));
        Assert.Equal(wide.AsSpan(0, 6).ToArray(), result16.Pixels.Span[..6].ToArray());
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfScalarAlpha.Apply(plan, source, 8, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfScalarAlpha.Apply(plan, source16, 16, canceled.Token));
        Assert.Equal(new byte[] { 19, 53, 107, 197 }, bytes);
        Assert.Equal(new byte[] { 19, 0, 1, 16, 107, 0, 197, 0 }, wide);
    }

    /// <summary>
    ///     Creates independent image samples with authored scalar selection and no filename-based codec or game
    ///     inference.
    /// </summary>
    /// <param name="channel">The source scalar selector.</param>
    /// <param name="includeSpecularColor">Whether scalar RGB also has an independent color consumer.</param>
    /// <param name="specularBinding">Optional different sampling for the scalar layer.</param>
    /// <param name="greenProvenance">Evidence for the explicitly retained downward normal convention.</param>
    /// <param name="scalarImage">Optional owned scalar image with discriminating dimensions or component precision.</param>
    /// <param name="lightingModel">The declared source lighting model.</param>
    /// <param name="specularFactor">The original source scalar before writer conversion.</param>
    /// <param name="specularColor">Optional original source RGB factor.</param>
    /// <param name="clampSpecular">Whether the source scalar multiplication clamps its intermediate result.</param>
    /// <returns>A drawn triangle with exact source identities and small owned PNG inputs.</returns>
    private static ModelDocument Fixture(SceneTextureChannel channel, bool includeSpecularColor = false,
        SceneTextureBinding? specularBinding = null,
        SceneValueProvenance greenProvenance = SceneValueProvenance.Authored, SceneImage? scalarImage = null,
        SceneLightingModel lightingModel = SceneLightingModel.Lambert, float specularFactor = .25f,
        Vector3? specularColor = null, bool clampSpecular = true)
    {
        var layers = new List<SceneTextureLayer>
        {
            Layer(SceneTextureLayerRole.Normal, new SceneTextureBinding(0, 0), SceneTextureChannel.Alpha),
            Layer(SceneTextureLayerRole.Specular, specularBinding ?? new SceneTextureBinding(1, 0), channel,
                clampSpecular)
        };
        if (includeSpecularColor)
        {
            layers.Add(Layer(SceneTextureLayerRole.SpecularColor, new SceneTextureBinding(1, 0),
                SceneTextureChannel.Alpha));
        }

        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var material = SceneMaterial.FromSource("explicit companion", new SceneMaterialSource(Vector4.One, false,
            lightingModel, layers, specularColor: specularColor, specularFactor: specularFactor,
            normalGreen: new SceneNormalGreenConvention(SceneNormalGreen.Down, greenProvenance)), state);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var normal = PngExporter.Encode(new DecodedImage(1, 1, new byte[] { 11, 22, 33, 44 }),
            TestContext.Current.CancellationToken);
        var scalar = PngExporter.Encode(new DecodedImage(1, 1, new byte[] { 19, 53, 107, 197 }),
            TestContext.Current.CancellationToken);
        return new ModelDocument("fixture", "normal companion", [new SceneDefinition("scene", [0])],
                [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
                [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
                [material], [new SceneImage("normal", normal), scalarImage ?? new SceneImage("scalar", scalar)],
                [
                    new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                    new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge)
                ],
                sourceIdentity: "source:generation:2/occurrence:9",
                units: new SceneUnits(1, SceneValueProvenance.Authored),
                sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored))
            { SourceProvenance = new SceneSourceProvenance("models/companion.fixture", new string('b', 64)) };
    }

    /// <summary>Declares ordinary scalar multiplication and changes only the source scalar selector.</summary>
    /// <param name="role">The independent material role.</param>
    /// <param name="binding">The original image and sampling identity.</param>
    /// <param name="channel">The alpha output selector; RGB remains identity.</param>
    /// <param name="clamp">Whether the source multiplication clamps its intermediate result.</param>
    /// <returns>An immutable source-layer occurrence.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureChannel channel, bool clamp = true)
    {
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: clamp);
        return new SceneTextureLayer(role, binding,
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green, SceneTextureChannel.Blue,
                channel),
            multiply, multiply, Vector4.One, Vector4.One);
    }

    /// <summary>Plans against the actual registered writer's supported image budget without decoding or changing the source.</summary>
    /// <param name="source">The exact source document.</param>
    /// <returns>The real GLB admission result.</returns>
    private static ModelGlbPlan Plan(ModelDocument source)
    {
        return ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(ImageBudget), ImageBudget), new ModelConvertOptions(),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Independently decodes a prepared or retained PNG for direct channel comparisons.</summary>
    /// <param name="bytes">The complete single-pixel encoded image.</param>
    /// <returns>The decoded RGBA sample.</returns>
    private static Rgba32 Pixel(byte[] bytes)
    {
        using var image = Image.Load<Rgba32>(bytes);
        return image[0, 0];
    }
}
