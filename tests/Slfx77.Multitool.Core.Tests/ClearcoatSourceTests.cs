// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Preserves static source clearcoat while existing property tracks animate other material layers.</summary>
public sealed class ClearcoatSourceTests
{
    /// <summary>Intensity uses red, roughness uses green, and the independent normal map uses unmodified RGB.</summary>
    [Fact]
    public void SummaryProjectsIndependentClearcoatChannels()
    {
        var intensity = Layer(SceneTextureLayerRole.Clearcoat, new SceneTextureBinding(0, 2),
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Alpha,
                SceneTextureChannel.Green, SceneTextureChannel.One),
            new Vector4(.75f, 12, -7, 3), new Vector4(2, -3, 4, 5));
        var roughness = Layer(SceneTextureLayerRole.ClearcoatRoughness, new SceneTextureBinding(1, 0),
            new SceneTextureSwizzle(SceneTextureChannel.Alpha, SceneTextureChannel.Green,
                SceneTextureChannel.One, SceneTextureChannel.Red),
            new Vector4(-3, .5f, 7, 9));
        var normal = Layer(SceneTextureLayerRole.ClearcoatNormal, new SceneTextureBinding(2, 1),
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green,
                SceneTextureChannel.Blue, SceneTextureChannel.One));
        var source = new SceneMaterialSource(new Vector4(.2f, .4f, .6f, .8f), false,
            SceneLightingModel.MetallicRoughness, [intensity, roughness, normal],
            roughnessFactor: .125f, normalScale: 3, clearcoatFactor: .5f,
            clearcoatRoughnessFactor: .8f, clearcoatNormalScale: -2);
        var summary = SceneMaterialSummary.Derive("coated", source);
        var material = summary.Material;
        Assert.Same(source, material.Source);
        Assert.Equal(.75f, material.ClearcoatFactor);
        Assert.Equal(.4f, material.ClearcoatRoughnessFactor);
        Assert.Equal(-2f, material.ClearcoatNormalScale);
        Assert.Equal(intensity.Binding, material.ClearcoatTexture);
        Assert.Equal(roughness.Binding, material.ClearcoatRoughnessTexture);
        Assert.Equal(normal.Binding, material.ClearcoatNormalTexture);
        Assert.Equal(.125f, material.RoughnessFactor);
        Assert.Equal(3f, material.NormalScale);
        Assert.Null(material.NormalTexture);
        var sample = new Vector4(.25f, .5f, .875f, .125f);
        Assert.Equal(intensity.Evaluate(sample, new Vector4(.5f)).X, sample.X * material.ClearcoatFactor);
        Assert.Equal(roughness.Evaluate(sample, new Vector4(.8f)).Y, sample.Y * material.ClearcoatRoughnessFactor);
        Assert.DoesNotContain(summary.Issues, issue => issue.Feature.StartsWith("layers/", StringComparison.Ordinal));
        SceneValidation.ValidateStructure(ClearcoatMaterialTests.Document(material),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Undeclared source scalars retain their absence and map declarations do not infer nonzero intensity.</summary>
    [Fact]
    public void MissingFactorsRemainAbsentWithPortableDefaults()
    {
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
        [
            Layer(SceneTextureLayerRole.Clearcoat, new SceneTextureBinding(0, 0)),
            Layer(SceneTextureLayerRole.ClearcoatRoughness, new SceneTextureBinding(1, 1)),
            Layer(SceneTextureLayerRole.ClearcoatNormal, new SceneTextureBinding(2, 2))
        ]);
        var material = SceneMaterial.FromSource("undeclared", source);
        Assert.Null(source.ClearcoatFactor);
        Assert.Null(source.ClearcoatRoughnessFactor);
        Assert.Null(source.ClearcoatNormalScale);
        Assert.Equal(0f, material.ClearcoatFactor);
        Assert.Equal(0f, material.ClearcoatRoughnessFactor);
        Assert.Equal(1f, material.ClearcoatNormalScale);
        Assert.NotNull(material.ClearcoatTexture);
        Assert.NotNull(material.ClearcoatRoughnessTexture);
        Assert.NotNull(material.ClearcoatNormalTexture);
        SceneValidation.ValidateStructure(ClearcoatMaterialTests.Document(material),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Exact out-of-range source factors remain inspectable, with explicit portable clipping issues.</summary>
    /// <param name="factor">The original intensity and roughness value.</param>
    /// <param name="portable">The independently expected portable factor.</param>
    [Theory]
    [InlineData(-2f, 0f)]
    [InlineData(3f, 1f)]
    public void SourceRangeRemainsExactWhileSummaryReportsClipping(float factor, float portable)
    {
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            clearcoatFactor: factor, clearcoatRoughnessFactor: factor, clearcoatNormalScale: factor);
        var summary = SceneMaterialSummary.Derive("range", source);
        Assert.Equal(factor, source.ClearcoatFactor);
        Assert.Equal(factor, source.ClearcoatRoughnessFactor);
        Assert.Equal(factor, source.ClearcoatNormalScale);
        Assert.Equal(portable, summary.Material.ClearcoatFactor);
        Assert.Equal(portable, summary.Material.ClearcoatRoughnessFactor);
        Assert.Equal(factor, summary.Material.ClearcoatNormalScale);
        Assert.Contains(summary.Issues, issue => issue.Feature == "clearcoat-factor");
        Assert.Contains(summary.Issues, issue => issue.Feature == "clearcoat-roughness-factor");
        SceneValidation.ValidateStructure(ClearcoatMaterialTests.Document(summary.Material),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Nonfinite source declarations fail immediately instead of entering retained material state.</summary>
    /// <param name="value">The nonfinite source scalar supplied independently to each field.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void SourceRejectsNonfiniteScalars(float value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness, clearcoatFactor: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness, clearcoatRoughnessFactor: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness, clearcoatNormalScale: value));
    }

    /// <summary>Unrepresentable channel algebra retains source layers with an issue instead of inventing a map.</summary>
    /// <param name="role">The clearcoat role whose consumed channel is deliberately remapped.</param>
    [Theory]
    [InlineData(SceneTextureLayerRole.Clearcoat)]
    [InlineData(SceneTextureLayerRole.ClearcoatRoughness)]
    [InlineData(SceneTextureLayerRole.ClearcoatNormal)]
    public void UnsupportedChannelProjectionRetainsExactSource(SceneTextureLayerRole role)
    {
        var layer = Layer(role, new SceneTextureBinding(0, 0),
            new SceneTextureSwizzle(SceneTextureChannel.Green, SceneTextureChannel.Red,
                SceneTextureChannel.Blue, SceneTextureChannel.Alpha));
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [layer], clearcoatFactor: .5f, clearcoatRoughnessFactor: .75f);
        var summary = SceneMaterialSummary.Derive("unsupported", source);
        Assert.Same(layer, Assert.Single(summary.Material.Layers));
        Assert.Null(summary.Material.ClearcoatTexture);
        Assert.Null(summary.Material.ClearcoatRoughnessTexture);
        Assert.Null(summary.Material.ClearcoatNormalTexture);
        Assert.Contains(summary.Issues, issue => issue.Feature.StartsWith("layers/", StringComparison.Ordinal));
        SceneValidation.ValidateStructure(ClearcoatMaterialTests.Document(summary.Material),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Composition and base-layer animation retain original clearcoat scalars, map occurrences and UV transforms.</summary>
    /// <param name="intensity">An absent, ordinary or out-of-range source intensity.</param>
    /// <param name="roughness">An independently retained source roughness.</param>
    /// <param name="normalScale">The independently retained source normal-map scale.</param>
    [Theory]
    [InlineData(null, null, null)]
    [InlineData(.625f, .375f, -2f)]
    [InlineData(-3f, 2f, 0f)]
    public void ExistingOtherMapAnimationPreservesStaticClearcoat(float? intensity, float? roughness,
        float? normalScale)
    {
        var token = TestContext.Current.CancellationToken;
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.25f, .5f), new Vector2(2, -1))
                { TextureCoordinateOverride = 1 }
        };
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
        [
            Layer(SceneTextureLayerRole.BaseColor, binding),
            Layer(SceneTextureLayerRole.Clearcoat, binding with { ImageIndex = 1 }),
            Layer(SceneTextureLayerRole.ClearcoatRoughness, binding with { SamplerIndex = 1 }),
            Layer(SceneTextureLayerRole.ClearcoatNormal, binding with { ImageIndex = 2, SamplerIndex = 2 })
        ], clearcoatFactor: intensity, clearcoatRoughnessFactor: roughness, clearcoatNormalScale: normalScale);
        var material = SceneMaterial.FromSource("animated base", source);
        var curve = new SceneCurve(1, [0, 1], [.25f, .75f]);
        var animation = new SceneAnimation("base texture motion", [], propertyTracks:
            [new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 0), curve)]);
        var document = ClearcoatMaterialTests.Document(material, animation);
        var result = ModelSceneComposer.Compose("composed",
        [
            new ModelScenePlacement("leading", ClearcoatMaterialTests.Document(
                new SceneMaterial("ordinary", Vector4.One)), Matrix4x4.Identity),
            new ModelScenePlacement("first", document, Matrix4x4.Identity),
            new ModelScenePlacement("second", document, Matrix4x4.CreateTranslation(5, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        var placement = result.Placements[1];
        var composed = result.Document.Materials[placement.MaterialOffset];
        Assert.Equal(3, placement.ImageOffset);
        Assert.Equal(3, placement.SamplerOffset);
        Assert.Equal(placement.MaterialOffset, result.Placements[2].MaterialOffset);
        Assert.Equal(intensity, composed.Source!.ClearcoatFactor);
        Assert.Equal(roughness, composed.Source.ClearcoatRoughnessFactor);
        Assert.Equal(normalScale, composed.Source.ClearcoatNormalScale);
        Assert.Equal(material.ClearcoatFactor, composed.ClearcoatFactor);
        Assert.Equal(material.ClearcoatRoughnessFactor, composed.ClearcoatRoughnessFactor);
        Assert.Equal(material.ClearcoatNormalScale, composed.ClearcoatNormalScale);
        Assert.Equal(binding with { ImageIndex = 4, SamplerIndex = 3 }, composed.ClearcoatTexture);
        Assert.Equal(binding with { ImageIndex = 3, SamplerIndex = 4 }, composed.ClearcoatRoughnessTexture);
        Assert.Equal(binding with { ImageIndex = 5, SamplerIndex = 5 }, composed.ClearcoatNormalTexture);
        var track = Assert.Single(result.Document.Animations[placement.AnimationOffset].PropertyTracks);
        Assert.Equal(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, placement.MaterialOffset, 0),
            track.Target);
        Assert.Same(curve, track.Curve);
        SceneValidation.ValidateStructure(result.Document, token);
        var evaluator = new ScenePoseEvaluator(result.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, placement.AnimationOffset, .5f, token);
        Assert.Equal(.5f, pose.GetTextureLayerTransform(placement.MaterialOffset, 0).Offset.X);
        for (var index = 1; index < 4; index++)
        {
            Assert.Equal(binding.Transform!.Value, pose.GetTextureLayerTransform(placement.MaterialOffset, index));
        }

        Assert.Equal(intensity, pose.Document.Materials[placement.MaterialOffset].Source!.ClearcoatFactor);
        Assert.Equal(binding, source.Layers[0].Binding);
        Assert.Equal(normalScale, source.ClearcoatNormalScale);
    }

    /// <summary>Defines exact sampled-channel modulation without deriving algebra from a role.</summary>
    /// <param name="role">The retained source purpose.</param>
    /// <param name="binding">The complete sampling identity.</param>
    /// <param name="swizzle">Optional explicit channel mapping.</param>
    /// <param name="constant">Optional sampled-channel multipliers.</param>
    /// <param name="scale">Optional result-channel multipliers.</param>
    /// <returns>A source occurrence that preserves all unused channels.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureSwizzle? swizzle = null, Vector4? constant = null, Vector4? scale = null)
    {
        var equation = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One,
            SceneBlendInput.DestinationColor), SceneBlendTerm.Zero, clamp: false);
        return new SceneTextureLayer(role, binding, swizzle ?? SceneTextureSwizzle.Identity,
            equation, equation, scale ?? Vector4.One, constant ?? Vector4.One);
    }
}
