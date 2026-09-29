// SPDX-License-Identifier: 0BSD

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
    public void SelectedChannelReachesPreparedNormalAndSpecularBindings(SceneTextureChannel channel, byte expectedAlpha)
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
        Assert.Equal(normal, Assert.IsType<SceneTextureBinding>(material.SpecularTexture));
        Assert.Equal(.25f, material.SpecularFactor);
        Assert.Equal(new Rgba32(11, 233, 33, expectedAlpha),
            Pixel(result.Document.Images[normal.ImageIndex].CopyContent()));
        Assert.Single(result.Document.Images);
        Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "normal-map.scalar-packed" &&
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
            Assert.Equal(originalImages[index], source.Images[index].CopyContent());
    }

    /// <summary>
    ///     Actual GLB readback uses the packed image for scalar alpha without rewriting an independent RGB use of that
    ///     companion.
    /// </summary>
    [Fact]
    public async Task RegisteredWriterPublishesPackedScalarAndRetainsIndependentSpecularColor()
    {
        var source = Fixture(SceneTextureChannel.Red, true);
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
            Assert.Same(normal.Texture!.PrimaryImage, scalar.Texture!.PrimaryImage);
            Assert.NotSame(normal.Texture.PrimaryImage, color.Texture!.PrimaryImage);
            Assert.Equal(new Rgba32(11, 233, 33, 19), Pixel(normal.Texture.PrimaryImage.Content.Content.ToArray()));
            Assert.Equal(new Rgba32(19, 53, 107, 197), Pixel(color.Texture.PrimaryImage.Content.Content.ToArray()));
            var json = JsonNode.Parse(graph.GetJsonPreview())!;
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
    ///     Different sampling operations cannot silently be merged, even when both independent images decode
    ///     successfully.
    /// </summary>
    /// <param name="differentUv">Selects a UV offset mismatch instead of a sampler identity mismatch.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IncompatibleSamplingBlocksPacking(bool differentUv)
    {
        var binding = differentUv
            ? new SceneTextureBinding(1, 0) { Transform = new SceneTextureTransform(new Vector2(.25f, 0), Vector2.One) }
            : new SceneTextureBinding(1, 1);
        var source = Fixture(SceneTextureChannel.Red, specularBinding: binding);

        var plan = ModelGltfMaterials.Plan(source, 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, row => row.ReasonCode == "normal-map.incompatible-sampling");
        Assert.Throws<NotSupportedException>(() => ModelGltfMaterials.Apply(plan, value => value, 2,
            TestContext.Current.CancellationToken));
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
        Assert.DoesNotContain(result.Fidelity.Rows, row => row.FeatureId == "normal-map/specular-alpha");
    }

    /// <summary>Companion routing does not turn unknown game normal interpretation into verified evidence.</summary>
    [Fact]
    public void UnknownGreenRemainsExplicitAfterCompanionPacking()
    {
        var source = Fixture(SceneTextureChannel.Red, greenProvenance: SceneValueProvenance.Unknown);
        var result = ModelGltfLowering.Apply(Plan(source), ImageBudget, TestContext.Current.CancellationToken);
        Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "normal-map.green-unknown" &&
                                                     row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "normal-map.scalar-packed");
    }

    /// <summary>
    ///     Creates independent image samples with authored scalar selection and no filename-based codec or game
    ///     inference.
    /// </summary>
    /// <param name="channel">The source scalar selector.</param>
    /// <param name="includeSpecularColor">Whether scalar RGB also has an independent color consumer.</param>
    /// <param name="specularBinding">Optional different sampling for the scalar layer.</param>
    /// <param name="greenProvenance">Evidence for the explicitly retained downward normal convention.</param>
    /// <returns>A drawn triangle with exact source identities and small owned PNG inputs.</returns>
    private static ModelDocument Fixture(SceneTextureChannel channel, bool includeSpecularColor = false,
        SceneTextureBinding? specularBinding = null,
        SceneValueProvenance greenProvenance = SceneValueProvenance.Authored)
    {
        var layers = new List<SceneTextureLayer>
        {
            Layer(SceneTextureLayerRole.Normal, new SceneTextureBinding(0, 0), SceneTextureChannel.Alpha),
            Layer(SceneTextureLayerRole.Specular, specularBinding ?? new SceneTextureBinding(1, 0), channel)
        };
        if (includeSpecularColor)
            layers.Add(Layer(SceneTextureLayerRole.SpecularColor, new SceneTextureBinding(1, 0),
                SceneTextureChannel.Alpha));
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var material = SceneMaterial.FromSource("explicit companion", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, layers, specularFactor: .25f,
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
                [material], [new SceneImage("normal", normal), new SceneImage("scalar", scalar)],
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
    /// <returns>An immutable source-layer occurrence.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureChannel channel)
    {
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero);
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
