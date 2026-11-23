// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneMaterialLayerStackFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks how a layer stack's base layer projects into ordinary fields and how everything else is reported.</summary>
public sealed class SceneMaterialLayerStackSummaryTests
{
    private const string Prefix = "layer-stack/";

    /// <summary>
    ///     A Multiply tint projects the texture with BaseColor = source rgb times tint rgb and the source's alpha
    ///     (0.75, not 0.5625, because a tint never changes alpha); the derived material validates.
    /// </summary>
    [Fact]
    public void MultiplyTintProjectsTextureAndFactor()
    {
        var tint = new SceneMaterialLayerTint(new Vector4(0.5f, 0.25f, 1, 0.75f),
            SceneMaterialLayerTintOperation.Multiply);
        var layer = new SceneMaterialLayer([Input(SceneMaterialLayerInputRole.BaseColor, Texture(0))], tint);
        var source = new SceneMaterialSource(new Vector4(0.5f, 1, 0.5f, 0.75f), false,
            SceneLightingModel.MetallicRoughness) { LayerStack = Stack([layer]) };

        var summary = SceneMaterialSummary.Derive("tinted", source, OpaqueState());

        Assert.Equal(new SceneTextureBinding(0, 0), summary.Material.Texture);
        Assert.Equal(new Vector4(0.25f, 0.25f, 0.5f, 0.75f), summary.Material.BaseColor);
        Assert.Empty(summary.Issues);
        Assert.Same(source, summary.Material.Source);
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     A Lerp tint with alpha 0.5 yields the tint issue and no texture; the identity Lerp with alpha 0, which most
    ///     Starfield layer-0 materials declare, projects exactly.
    /// </summary>
    [Fact]
    public void LerpTintBlocksTheTextureUnlessItIsTheIdentity()
    {
        var source = new Vector4(0.5f, 1, 0.5f, 1);

        // <summary>Derives a summary for one textured layer with fixed gray Lerp tint RGB and the requested tint alpha.</summary>
        // <param name="alpha">The tint interpolation amount to compare with the zero-alpha identity.</param>
        // <returns>The ordinary material projection and its reported losses.</returns>
        SceneMaterialSummary Derive(float alpha)
        {
            var tint = new SceneMaterialLayerTint(new Vector4(0.761f, 0.761f, 0.761f, alpha),
                SceneMaterialLayerTintOperation.Lerp);
            var layer = new SceneMaterialLayer([Input(SceneMaterialLayerInputRole.BaseColor, Texture(0))], tint);
            return SceneMaterialSummary.Derive("lerp",
                new SceneMaterialSource(source, false, SceneLightingModel.MetallicRoughness)
                {
                    LayerStack = Stack([layer])
                }, OpaqueState());
        }

        var blocked = Derive(0.5f);
        Assert.Null(blocked.Material.Texture);
        Assert.Equal(source, blocked.Material.BaseColor);
        Assert.Equal(Prefix + "layers/0/tint", Assert.Single(blocked.Issues).Feature);
        var identity = Derive(0);
        Assert.Equal(new SceneTextureBinding(0, 0), identity.Material.Texture);
        Assert.Equal(source, identity.Material.BaseColor);
        Assert.Empty(identity.Issues);
    }

    /// <summary>
    ///     Separate red roughness and metalness maps need packing; one image read through green and blue projects with
    ///     unit factors; a roughness map alone projects with zero metalness; constants become the factors.
    /// </summary>
    [Fact]
    public void RoughnessAndMetalnessProjectOnlyAsOnePackedImage()
    {
        // <summary>Derives a summary for one opaque layer containing the supplied roughness and metalness inputs.</summary>
        // <param name="inputs">The separate, packed or constant input declarations under comparison.</param>
        // <returns>The material projection and packing issues.</returns>
        SceneMaterialSummary Derive(params SceneMaterialLayerInput[] inputs)
        {
            return SceneMaterialSummary.Derive("orm", Source(Stack([Layer(inputs)])), OpaqueState());
        }

        var separate = Derive(Input(SceneMaterialLayerInputRole.Roughness, Texture(1, Select(SceneTextureChannel.Red))),
            Input(SceneMaterialLayerInputRole.Metalness, Texture(2, Select(SceneTextureChannel.Red))));
        Assert.Null(separate.Material.MetallicRoughnessTexture);
        Assert.Equal(Prefix + "layers/0/orm", Assert.Single(separate.Issues).Feature);

        var packed = Derive(Input(SceneMaterialLayerInputRole.Roughness, Texture(1, Select(SceneTextureChannel.Green))),
            Input(SceneMaterialLayerInputRole.Metalness, Texture(1, Select(SceneTextureChannel.Blue))));
        Assert.Equal(new SceneTextureBinding(1, 0), packed.Material.MetallicRoughnessTexture);
        Assert.Equal(1f, packed.Material.RoughnessFactor);
        Assert.Equal(1f, packed.Material.MetallicFactor);
        Assert.Empty(packed.Issues);

        var roughOnly = Derive(Input(SceneMaterialLayerInputRole.Roughness,
            Texture(1, Select(SceneTextureChannel.Green))));
        Assert.Equal(new SceneTextureBinding(1, 0), roughOnly.Material.MetallicRoughnessTexture);
        Assert.Equal(0f, roughOnly.Material.MetallicFactor);
        Assert.Empty(roughOnly.Issues);

        var constants = Derive(Input(SceneMaterialLayerInputRole.Roughness, Linear(0.25f)),
            Input(SceneMaterialLayerInputRole.Metalness, Linear(0.5f)));
        Assert.Null(constants.Material.MetallicRoughnessTexture);
        Assert.Equal(0.25f, constants.Material.RoughnessFactor);
        Assert.Equal(0.5f, constants.Material.MetallicFactor);
        Assert.Empty(constants.Issues);
    }

    /// <summary>
    ///     Each blend, each layer nothing references and each untyped feature yields exactly one issue, in that order;
    ///     a blend's issue names its rule and provenance. Control: referencing layer 3 removes its unused issue.
    /// </summary>
    [Fact]
    public void OneIssuePerBlendUnusedLayerAndUntypedFeature()
    {
        var layers = new[] { ColorLayer(0, 0, 0), ColorLayer(1, 0, 0), ColorLayer(0, 1, 0), ColorLayer(0, 0, 1) };
        SceneMaterialSummaryIssue[] features =
        [
            new("emissivity", "LayeredEmissivity is not typed."), new("translucency", "Translucency is not typed.")
        ];

        // <summary>Derives the four-layer fixture with two blends and two untyped features, varying only the layer selected by the second blend.</summary>
        // <param name="secondLayer">The index consumed by the second base-color blend.</param>
        // <returns>The summary used to check issue order and unused-layer reporting.</returns>
        SceneMaterialSummary Derive(int secondLayer)
        {
            var stack = new SceneMaterialLayerStack(layers,
            [
                Blend(1, Maskless(0.5f), Channel(SceneMaterialLayerChannel.BaseColor)),
                Blend(secondLayer, Maskless(0.25f), Channel(SceneMaterialLayerChannel.BaseColor))
            ], Rule(), untypedFeatures: features);
            return SceneMaterialSummary.Derive("stack", Source(stack), OpaqueState());
        }

        var summary = Derive(2);
        string[] expected =
        [
            Prefix + "blends/0", Prefix + "blends/1", Prefix + "layers/3/unused", Prefix + "untyped/emissivity",
            Prefix + "untyped/translucency"
        ];
        Assert.Equal(expected, summary.Issues.Select(issue => issue.Feature));
        Assert.Contains("'test.engine.blender/Linear' (Assumed)", summary.Issues[0].Description,
            StringComparison.Ordinal);
        Assert.Equal("Translucency is not typed.", summary.Issues[4].Description);
        Assert.DoesNotContain(Derive(3).Issues, issue => issue.Feature == Prefix + "layers/3/unused");
    }

    /// <summary>
    ///     An XY normal encoding needs normal-map preparation and projects nothing; UnsignedXyz projects with the
    ///     layer's normal scale.
    /// </summary>
    [Fact]
    public void XyNormalEncodingNeedsPreparation()
    {
        var signed = Source(Stack([
            Layer(Input(SceneMaterialLayerInputRole.Normal, Texture(1)) with
            {
                NormalEncoding = SceneNormalEncoding.SignedXyReconstructZ
            })
        ]));
        var blocked = SceneMaterialSummary.Derive("signed", signed, OpaqueState());
        Assert.Null(blocked.Material.NormalTexture);
        Assert.Equal(Prefix + "layers/0/normal-encoding", Assert.Single(blocked.Issues).Feature);

        var unsigned = Source(Stack([
            new SceneMaterialLayer([Input(SceneMaterialLayerInputRole.Normal, Texture(1))])
            {
                NormalScale = 0.825f
            }
        ]));
        var projected = SceneMaterialSummary.Derive("unsigned", unsigned, OpaqueState());
        Assert.Equal(new SceneTextureBinding(1, 0), projected.Material.NormalTexture);
        Assert.Equal(0.825f, projected.Material.NormalScale);
        Assert.Empty(projected.Issues);
    }

    /// <summary>
    ///     Under an alpha test, coverage from another image than the base color needs packing; coverage read from the
    ///     base color image's alpha does not, and an opaque material does not test coverage at all.
    /// </summary>
    [Fact]
    public void CoverageFromAnotherImageNeedsPacking()
    {
        // <summary>Derives a single-layer summary with fixed base-color texture and explicit coverage from the supplied opacity sample.</summary>
        // <param name="opacity">The source coverage sample to compare with the base-color image.</param>
        // <param name="state">The opaque or alpha-test render state.</param>
        // <returns>The projected material and any coverage-packing issue.</returns>
        SceneMaterialSummary Derive(SceneMaterialLayerSample opacity, SceneRenderState state)
        {
            var layer = Layer(Input(SceneMaterialLayerInputRole.BaseColor, Texture(0)),
                Input(SceneMaterialLayerInputRole.Opacity, opacity));
            return SceneMaterialSummary.Derive("coverage",
                Source(new SceneMaterialLayerStack([layer], [], Rule(), new SceneMaterialLayerOpacity(0, Rule()))),
                state);
        }

        var other = Derive(Texture(1, Select(SceneTextureChannel.Red)), MaskState());
        Assert.Equal(Prefix + "opacity", Assert.Single(other.Issues).Feature);
        Assert.Equal(SceneAlphaMode.Mask, other.Material.AlphaMode);
        Assert.Empty(Derive(Texture(0, Select(SceneTextureChannel.Alpha)), MaskState()).Issues);
        Assert.Empty(Derive(Texture(1, Select(SceneTextureChannel.Red)), OpaqueState()).Issues);
    }

    /// <summary>A declared channel factor beside a stack is reported and the ordinary field takes the stack's value.</summary>
    [Fact]
    public void ChannelFactorsBesideAStackAreReported()
    {
        var stack = Stack([Layer(Input(SceneMaterialLayerInputRole.Roughness, Linear(0.25f)))]);
        var declared = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            roughnessFactor: 0.5f) { LayerStack = stack };
        var summary = SceneMaterialSummary.Derive("declared", declared, OpaqueState());
        Assert.Equal(Prefix + "source-factors/roughnessFactor", Assert.Single(summary.Issues).Feature);
        Assert.Equal(0.25f, summary.Material.RoughnessFactor);
        Assert.Empty(SceneMaterialSummary.Derive("undeclared", Source(stack), OpaqueState()).Issues);
    }

    /// <summary>
    ///     A constant base color in sRGB projects as its linear value, rounded once; an unknown space has no value and
    ///     is reported instead.
    /// </summary>
    [Fact]
    public void ConstantBaseColorProjectsItsLinearValue()
    {
        var srgb = Source(Stack([
            Layer(Input(SceneMaterialLayerInputRole.BaseColor,
                SceneMaterialLayerSample.Constant(new Vector4(0.5f, 0.25f, 1, 0.5f), SceneColorSpace.Srgb)))
        ]));
        var linear = SceneMaterialSummary.Derive("srgb", srgb, OpaqueState());
        Assert.Null(linear.Material.Texture);
        Assert.Equal((float)Math.Pow((0.5 + 0.055) / 1.055, 2.4), linear.Material.BaseColor.X);
        Assert.Equal((float)Math.Pow((0.25 + 0.055) / 1.055, 2.4), linear.Material.BaseColor.Y);
        Assert.Equal(1f, linear.Material.BaseColor.Z);
        Assert.Equal(1f, linear.Material.BaseColor.W);
        Assert.Empty(linear.Issues);

        var unknown = Source(Stack([
            Layer(Input(SceneMaterialLayerInputRole.BaseColor,
                SceneMaterialLayerSample.Constant(new Vector4(0.5f), SceneColorSpace.Unknown)))
        ]));
        var reported = SceneMaterialSummary.Derive("unknown", unknown, OpaqueState());
        Assert.Equal(Prefix + "layers/0/base-color", Assert.Single(reported.Issues).Feature);
        Assert.Equal(Vector4.One, reported.Material.BaseColor);
    }

    /// <summary>
    ///     Every feature no ordinary field carries is reported under the stack prefix, so a consumer that does not know
    ///     the prefix blocks on it; the ColorEmissive input masks are reported like any other.
    /// </summary>
    [Fact]
    public void EveryStackLimitationCarriesThePrefix()
    {
        var emissiveMask = new SceneMaterialLayerMask(0.75f, new SceneMaterialLayerMaskRemap(-0.25f, 1))
        {
            Texture = Texture(1, Select(SceneTextureChannel.Red)),
            Rule = Rule("test.engine.blender/EmissiveMaskSource")
        };
        var layer = Layer(Input(SceneMaterialLayerInputRole.BaseColor, Texture(0)) with { Mask = emissiveMask },
            Input(SceneMaterialLayerInputRole.Emissive, Texture(2)) with { Mask = emissiveMask },
            Input(SceneMaterialLayerInputRole.Height, Linear(1)),
            Input(SceneMaterialLayerInputRole.Transmission, Linear(0.5f)),
            Input(SceneMaterialLayerInputRole.Other, Linear(1)) with { SourceSlot = 9 },
            Input(SceneMaterialLayerInputRole.Occlusion, Texture(1, Select(SceneTextureChannel.Green))));
        var summary = SceneMaterialSummary.Derive("everything",
            Source(new SceneMaterialLayerStack([layer, ColorLayer(1, 1, 1)], [], Rule(),
                untypedFeatures: [new SceneMaterialSummaryIssue("decal", "Decal settings are not typed.")])),
            OpaqueState());

        string[] expected =
        [
            Prefix + "layers/0/base-color/mask", Prefix + "layers/0/occlusion", Prefix + "layers/0/emissive",
            Prefix + "layers/0/height", Prefix + "layers/0/transmission", Prefix + "layers/0/other/4",
            Prefix + "layers/1/unused", Prefix + "untyped/decal"
        ];
        Assert.Equal(expected, summary.Issues.Select(issue => issue.Feature));
        Assert.Null(summary.Material.Texture);
        Assert.Null(summary.Material.EmissiveTexture);
        Assert.Equal(Vector3.Zero, summary.Material.EmissiveFactor);
    }
}
