// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks route-specific image interpretation and honest fidelity rows without launching Blender.</summary>
public sealed class BlendAdmissionPremultipliedTexelTests
{
    /// <summary>
    ///     The portable base sample alone uses PREMUL; tests, equations, and disabled or absent blends preserve
    ///     stored channels. Unsupported equations retain their existing portable fallback.
    /// </summary>
    /// <param name="kind">The material's route fixture.</param>
    /// <param name="premultiplied">Whether the base sample must use PREMUL.</param>
    [Theory]
    [InlineData("portable-blend", true)]
    [InlineData("portable-additive", true)]
    [InlineData("disabled-alpha-test", true)]
    [InlineData("render-state-max", true)]
    [InlineData("render-state-destination-alpha", true)]
    [InlineData("portable-blend-alpha-test", false)]
    [InlineData("portable-additive-alpha-test", false)]
    [InlineData("render-state-over", false)]
    [InlineData("render-state-disabled", false)]
    [InlineData("portable-mask", false)]
    [InlineData("alpha-test", false)]
    [InlineData("opaque", false)]
    public async Task BaseColorRowReportsItsDrawnRoute(string kind, bool premultiplied)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            Document(Material(kind), Png(SceneAlphaMeaning.Premultiplied)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "textures/baseColor");

        BlendFidelityRows.Expect(row, premultiplied ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Exact,
            premultiplied ? BlendReasonCodes.TexturePremultipliedPortable : BlendReasonCodes.TextureSlot);
        Assert.Contains(premultiplied ? "Loaded PREMUL" : "Loaded CHANNEL_PACKED", row.Description,
            StringComparison.Ordinal);
        if (premultiplied)
        {
            Assert.NotNull(row.Bounds);
            Assert.Equal("color", row.Bounds.Domain);
            Assert.Equal("normalized", row.Bounds.Unit);
            Assert.Equal(1d / 255, row.Bounds.MaximumError);
            Assert.Null(row.Bounds.ObservedError);
            Assert.False(row.Bounds.IsWithinLimit);
            Assert.Contains("no established rendered error bound", row.Description, StringComparison.Ordinal);
        }
        else
        {
            Assert.Null(row.Bounds);
        }
    }

    /// <summary>
    ///     One image may supply both PREMUL base color and independent color/data slots; admission classifies each
    ///     use without globally changing that source image's interpretation.
    /// </summary>
    [Fact]
    public async Task SharedImageKeepsNonBaseAndDataSamplesPacked()
    {
        using var tree = new BlendTestTree();
        var material = new SceneMaterial("mixed", Vector4.One, Binding(), SceneAlphaMode.Blend, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            EmissiveTexture = Binding(),
            SpecularColorTexture = Binding(),
            NormalTexture = Binding(),
            MetallicRoughnessTexture = Binding(),
            SpecularTexture = Binding(),
            OcclusionTexture = Binding()
        };
        var plan = await BlendTestWriter.PlanAsync(tree, Document(material, Png(SceneAlphaMeaning.Premultiplied)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "textures/baseColor"),
            ModelFidelityOutcome.Degraded, BlendReasonCodes.TexturePremultipliedPortable);
        foreach (var slot in new[]
                     { "emissive", "specularColor", "normal", "metallicRoughness", "specular", "occlusion" })
        {
            var row = Assert.Single(plan.Fidelity.Rows, row => row.Target == BlendFidelityRows.Material() &&
                                                               row.FeatureId == "textures/" + slot);
            BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact, BlendReasonCodes.TextureSlot);
            Assert.Contains("Loaded CHANNEL_PACKED", row.Description, StringComparison.Ordinal);
        }

        Assert.Equal(BlendPremultipliedTexels.ChannelPacked, BlendPremultipliedTexels.Mode(
            Png(SceneAlphaMeaning.Premultiplied), BlenderPackageImagePacking.Original,
            BlendImageAlphaRoute.PortableBlend, true, true));
    }

    /// <summary>Only an explicit declaration of associated alpha can select PREMUL.</summary>
    /// <param name="meaning">A non-premultiplied alpha declaration.</param>
    [Theory]
    [InlineData(SceneAlphaMeaning.Unknown)]
    [InlineData(SceneAlphaMeaning.Opaque)]
    [InlineData(SceneAlphaMeaning.Straight)]
    [InlineData(SceneAlphaMeaning.Coverage)]
    [InlineData(SceneAlphaMeaning.Auxiliary)]
    public async Task OtherAlphaMeaningsPreserveStoredChannels(SceneAlphaMeaning meaning)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document(Material("portable-blend"), Png(meaning)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "textures/baseColor");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact, BlendReasonCodes.TextureSlot);
        Assert.Contains("Loaded CHANNEL_PACKED", row.Description, StringComparison.Ordinal);
    }

    /// <summary>The stored standard or produced payload's descriptor overrides the original in both directions.</summary>
    /// <param name="derived">Selects a produced PNG rather than a lossless standard DDS.</param>
    /// <param name="payloadPremultiplied">Whether only the stored payload declares premultiplied alpha.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PackedPayloadDescriptorHasPrecedence(bool derived, bool payloadPremultiplied)
    {
        using var tree = new BlendTestTree();
        var sourceMeaning = payloadPremultiplied ? SceneAlphaMeaning.Straight : SceneAlphaMeaning.Premultiplied;
        var payloadMeaning = payloadPremultiplied ? SceneAlphaMeaning.Premultiplied : SceneAlphaMeaning.Straight;
        var image = RepackedImage(sourceMeaning, payloadMeaning, derived);
        var plan = await BlendTestWriter.PlanAsync(tree, Document(Material("portable-blend"), image));
        Assert.Equal(derived ? BlendReasonCodes.ImageDerived : BlendReasonCodes.ImageStandardPayload,
            BlendFidelityRows.Single(plan, BlendFidelityRows.Image(), "packing").ReasonCode);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "textures/baseColor");
        Assert.Contains(payloadPremultiplied ? "Loaded PREMUL" : "Loaded CHANNEL_PACKED", row.Description,
            StringComparison.Ordinal);
        Assert.Equal(payloadPremultiplied ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Exact, row.Outcome);
    }

    /// <summary>Missing and legacy images carry no usable premultiplication declaration.</summary>
    [Fact]
    public async Task MissingAndLegacyImagesNeverClaimPremultipliedLoading()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            Document(Material("portable-blend"), BlendTestScenes.MissingImage("absent")));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "textures/baseColor");
        Assert.Contains("no datablock loads", row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("Loaded PREMUL", row.Description, StringComparison.Ordinal);
        var legacy = new SceneImage("legacy", BlendTestPng.Create(200, 120, 40));
        Assert.False(BlendPremultipliedTexels.DeclaresPremultiplied(legacy, BlenderPackageImagePacking.LegacyPng));
    }

    /// <summary>
    ///     Explicit layer algebra reads stored channels even on base-color roles. Modulation, replacement,
    ///     cross-channel alpha, constants and scales cannot establish a portable-only sample use from the role.
    /// </summary>
    /// <param name="kind">The explicit layer algebra.</param>
    [Theory]
    [InlineData("replace")]
    [InlineData("modulate")]
    [InlineData("cross-alpha")]
    [InlineData("alpha-one")]
    [InlineData("scaled")]
    public async Task ExplicitLayerEquationsKeepStoredChannels(string kind)
    {
        using var tree = new BlendTestTree();
        var equation = kind == "modulate"
            ? new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero)
            : new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var swizzle = kind switch
        {
            "cross-alpha" => new SceneTextureSwizzle(SceneTextureChannel.Alpha, SceneTextureChannel.Green,
                SceneTextureChannel.Blue, SceneTextureChannel.Red),
            "alpha-one" => new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green,
                SceneTextureChannel.Blue, SceneTextureChannel.One),
            _ => SceneTextureSwizzle.Identity
        };
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, Binding(), swizzle, equation, equation,
            kind == "scaled" ? new Vector4(2, 2, 2, .5f) : Vector4.One, Vector4.One, kind == "scaled");
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, [layer]);
        var material = SceneMaterial.FromSource("layered", source, new SceneRenderState(Over(true)));
        var plan = await BlendTestWriter.PlanAsync(tree, Document(material, Png(SceneAlphaMeaning.Premultiplied)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "layers/0");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact, BlendReasonCodes.LayerBaseColor);
        Assert.Contains("Loaded CHANNEL_PACKED: explicit layer swizzles and color/alpha equations", row.Description,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Loaded PREMUL", row.Description, StringComparison.Ordinal);

        // Hand-authored manifests may retain a portable alpha mode beside source layers. The route helper still
        // refuses portable-only image interpretation even before structural source-summary validation.
        var portable = new SceneMaterial("layered portable", Vector4.One, Binding(), SceneAlphaMode.Blend)
            { Source = source };
        var route = BlendPremultipliedTexels.Route(portable);
        Assert.NotEqual(BlendImageAlphaRoute.PortableBlend, route);
        Assert.Equal(BlendPremultipliedTexels.ChannelPacked, BlendPremultipliedTexels.Mode(
            Png(SceneAlphaMeaning.Premultiplied), BlenderPackageImagePacking.Original, route, true));
    }

    /// <summary>One quad, one material, one image and one repeat sampler.</summary>
    private static ModelDocument Document(SceneMaterial material, SceneImage image)
    {
        return BlendTestScenes.Single(BlendTestScenes.Quad(materialIndex: 0), materials: [material], images: [image],
            samplers: [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>The first image through the first sampler.</summary>
    private static SceneTextureBinding Binding()
    {
        return new SceneTextureBinding(0, 0);
    }

    /// <summary>A synthetic PNG with an explicit alpha declaration; pixels are retained unchanged.</summary>
    private static SceneImage Png(SceneAlphaMeaning meaning)
    {
        return new SceneImage("declared", new SceneImageSource("png",
            new SceneTextureDescriptor(1, 1, alphaMeaning: meaning),
            new SceneImagePayload("png", BlendTestPng.Create(200, 120, 40)),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>Uses the retained synthetic DDX/DDS fixture or a produced PNG to distinguish original and stored declarations.</summary>
    private static SceneImage RepackedImage(SceneAlphaMeaning sourceMeaning, SceneAlphaMeaning payloadMeaning,
        bool derived)
    {
        var sourceDescriptor = new SceneTextureDescriptor(1, 1, alphaMeaning: sourceMeaning);
        var descriptor = new SceneTextureDescriptor(1, 1, alphaMeaning: payloadMeaning);
        if (derived)
        {
            return new SceneImage("produced", new SceneImageSource("ddx", sourceDescriptor, null,
                derivation: new SceneImageDerivation("fixture", [],
                    payload: new SceneImagePayload("png", BlendTestPng.Create(200, 120, 40)),
                    descriptor: descriptor), origin: SceneImageOrigin.Derived));
        }

        var original = BlendTestScenes.DdxStandardImage("ddx").Source!;
        return new SceneImage("standard", new SceneImageSource("ddx", sourceDescriptor, original.Original,
            standardPayload: new SceneStandardImagePayload(original.StandardPayload!.Payload, descriptor,
                "Synthetic descriptor precedence fixture.", "Retained DDX/DDS test bytes."),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>Builds a material whose actual blend or test behavior discriminates the image-loading routes.</summary>
    private static SceneMaterial Material(string kind)
    {
        return kind switch
        {
            "portable-blend" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Blend),
            "portable-additive" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Additive),
            "portable-blend-alpha-test" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Blend)
                { RenderState = new SceneRenderState(alphaTest: Test(true)) },
            "portable-additive-alpha-test" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Additive)
                { RenderState = new SceneRenderState(alphaTest: Test(true)) },
            "disabled-alpha-test" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Blend)
                { RenderState = new SceneRenderState(alphaTest: Test(false)) },
            "portable-mask" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Mask),
            "opaque" => new SceneMaterial(kind, Vector4.One, Binding()),
            "alpha-test" => new SceneMaterial(kind, Vector4.One, Binding())
                { RenderState = new SceneRenderState(alphaTest: Test(true)) },
            "render-state-over" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Blend)
                { RenderState = new SceneRenderState(Over(true)) },
            "render-state-disabled" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Blend)
                { RenderState = new SceneRenderState(Over(false)) },
            "render-state-max" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Blend)
            {
                RenderState = new SceneRenderState(new SceneBlendState(
                    new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, SceneBlendOperation.Max),
                    new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, SceneBlendOperation.Max)))
            },
            "render-state-destination-alpha" => new SceneMaterial(kind, Vector4.One, Binding(), SceneAlphaMode.Blend)
            {
                RenderState = new SceneRenderState(new SceneBlendState(
                    new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha),
                        new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationAlpha)),
                    new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero)))
            },
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown route fixture.")
        };
    }

    /// <summary>A retained threshold with controllable enablement.</summary>
    private static SceneAlphaTest Test(bool enabled)
    {
        return new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5, 128, enabled);
    }

    /// <summary>The source-alpha over equation with controllable enablement.</summary>
    private static SceneBlendState Over(bool enabled)
    {
        var equation = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha),
            new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha));
        return new SceneBlendState(equation, equation, enabled);
    }
}
