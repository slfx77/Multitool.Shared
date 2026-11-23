// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks final sampled-image retention and original-index fidelity after actual normal-map lowering.</summary>
public sealed class ModelGltfNormalOutputTests
{
    private const long ImageBudget = 128L * 1024 * 1024;

    /// <summary>A normal-only rewrite removes the initial PNG and reports conversion of the original image's pixels.</summary>
    [Fact]
    public async Task NormalOnlyRewriteOmitsOriginalAndResolvesPixelsAsConverted()
    {
        var source = Fixture(false);
        var originalBytes = source.Images[0].CopyContent();
        var plan = Plan(source);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        var image = Assert.Single(result.Document.Images);
        var material = Assert.Single(result.Document.Materials);
        Assert.Null(material.Texture);
        var normal = Assert.IsType<SceneTextureBinding>(material.NormalTexture);
        Assert.Equal(0, normal.ImageIndex);
        Assert.Equal(new Rgba32(11, 233, 33, 44), await Pixel(image));
        Assert.Equal(originalBytes, source.Images[0].CopyContent());
        Assert.Null(source.Images[0].Source);
        var pixels = Assert.Single(result.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Image, 0) && row.FeatureId == "pixels");
        Assert.Equal(ModelFidelityOutcome.Converted, pixels.Outcome);
        Assert.Equal("image.only-derived-output", pixels.ReasonCode);
        Assert.Equal(0, result.Fidelity.PendingCount);
    }

    /// <summary>A base-color use keeps the exact initial PNG while its normal use receives a separate changed image.</summary>
    [Fact]
    public async Task SharedBaseAndNormalImageKeepsOriginalAndResolvesPixelsAsExact()
    {
        var source = Fixture(true);
        var originalBytes = source.Images[0].CopyContent();
        var plan = Plan(source);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Document.Images.Count);
        var material = Assert.Single(result.Document.Materials);
        var baseColor = Assert.IsType<SceneTextureBinding>(material.Texture);
        var normal = Assert.IsType<SceneTextureBinding>(material.NormalTexture);
        Assert.NotEqual(baseColor.ImageIndex, normal.ImageIndex);
        Assert.Equal(originalBytes, result.Document.Images[baseColor.ImageIndex].CopyContent());
        Assert.Equal(new Rgba32(11, 233, 33, 44), await Pixel(result.Document.Images[normal.ImageIndex]));
        Assert.Equal(originalBytes, source.Images[0].CopyContent());
        Assert.Null(source.Images[0].Source);
        var pixels = Assert.Single(result.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Image, 0) && row.FeatureId == "pixels");
        Assert.Equal(ModelFidelityOutcome.Exact, pixels.Outcome);
        Assert.Equal("image.png-preserved", pixels.ReasonCode);
        Assert.Equal(0, result.Fidelity.PendingCount);
    }

    /// <summary>Creates one drawn triangle with a legacy PNG and explicitly declared downward normal green.</summary>
    /// <param name="includeBaseColor">Whether the same source image also supplies the material's ordinary base color.</param>
    /// <returns>A structurally complete source with projectable layers and no inferred image color transfer.</returns>
    private static ModelDocument Fixture(bool includeBaseColor)
    {
        var layers = new List<SceneTextureLayer>();
        if (includeBaseColor)
        {
            layers.Add(Layer(SceneTextureLayerRole.BaseColor));
        }

        layers.Add(Layer(SceneTextureLayerRole.Normal));
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var material = SceneMaterial.FromSource("sampled", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, layers,
            normalGreen: new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored)), state);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var png = PngExporter.Encode(new DecodedImage(1, 1, new byte[] { 11, 22, 33, 44 }),
            TestContext.Current.CancellationToken);
        return new ModelDocument("fixture", "normal output", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
            [material], [new SceneImage("shared pixels", png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Uses the existing directly projectable source modulation algebra for a declared map role.</summary>
    /// <param name="role">The explicit base-color or normal role.</param>
    /// <returns>A layer sampling original image zero without channel or sampling reinterpretation.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role)
    {
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero);
        return new SceneTextureLayer(role, new SceneTextureBinding(0, 0), SceneTextureSwizzle.Identity, multiply,
            multiply, Vector4.One, Vector4.One);
    }

    /// <summary>Runs the real writer admission before exercising document lowering.</summary>
    /// <param name="source">The source document retained throughout the conversion.</param>
    /// <returns>An admitted source-bound GLB plan.</returns>
    private static ModelGlbPlan Plan(ModelDocument source)
    {
        var writer = new ModelGlbWriter(ImageBudget);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(writer, ImageBudget),
            new ModelConvertOptions(), TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        return plan;
    }

    /// <summary>Decodes the actual prepared PNG to check its retained and converted channel values.</summary>
    /// <param name="image">The single-pixel output image.</param>
    /// <returns>The independently decoded RGBA sample.</returns>
    private static async Task<Rgba32> Pixel(SceneImage image)
    {
        using var stream = new MemoryStream(image.CopyContent(), false);
        using var decoded = await Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);
        return decoded[0, 0];
    }
}
