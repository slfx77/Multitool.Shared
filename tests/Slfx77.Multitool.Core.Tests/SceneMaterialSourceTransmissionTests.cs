// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks exact source transmission, red-channel summary projection and animated layer identity through
///     composition.
/// </summary>
public sealed class SceneMaterialSourceTransmissionTests
{
    /// <summary>Only the transmission red channel contributes; alpha and refraction remain independently authored.</summary>
    [Fact]
    public void RedChannelProjectionPreservesFactorBindingAndIndependentAppearance()
    {
        var binding = Binding();
        var layer = Layer(SceneTextureLayerRole.Transmission, binding,
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Alpha,
                SceneTextureChannel.Green, SceneTextureChannel.One),
            new Vector4(.75f, 12, -7, 3), new Vector4(2, -3, 4, 5));
        var source = new SceneMaterialSource(new Vector4(.25f, .5f, .75f, .375f), false,
            SceneLightingModel.MetallicRoughness, [layer], indexOfRefraction: 1.25f, transmissionFactor: .5f);
        var summary = SceneMaterialSummary.Derive("glass", source);

        Assert.Same(source, summary.Material.Source);
        Assert.Equal(.5f, source.TransmissionFactor);
        Assert.Equal(.75f, summary.Material.TransmissionFactor);
        Assert.Equal(binding, summary.Material.TransmissionTexture);
        Assert.Equal(.375f, summary.Material.BaseColor.W);
        Assert.Equal(1.25f, summary.Material.IndexOfRefraction);
        var sample = new Vector4(.25f, .8f, .9f, .1f);
        Assert.Equal(layer.Evaluate(sample, new Vector4(.5f)).X,
            sample.X * summary.Material.TransmissionFactor);
        Assert.DoesNotContain(summary.Issues, issue => issue.Feature is "transmission-factor" ||
                                                       issue.Feature.StartsWith("layers/", StringComparison.Ordinal));
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>A modulation map does not invent an engine transmission factor when the source leaves it undeclared.</summary>
    [Fact]
    public void UndeclaredFactorRemainsAbsentWithZeroPortableModulation()
    {
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [Layer(SceneTextureLayerRole.Transmission, Binding())]);
        var summary = SceneMaterialSummary.Derive("undeclared", source);

        Assert.Null(source.TransmissionFactor);
        Assert.Equal(0f, summary.Material.TransmissionFactor);
        Assert.Equal(Binding(), summary.Material.TransmissionTexture);
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>Finite source values outside the portable domain remain exact and produce explicit summary limitations.</summary>
    /// <param name="factor">The exact source transmission declaration.</param>
    /// <param name="portable">The clipped ordinary material value.</param>
    [Theory]
    [InlineData(-2f, 0f)]
    [InlineData(3f, 1f)]
    public void SourceRangeIsRetainedWithAnExplicitClippedSummary(float factor, float portable)
    {
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            transmissionFactor: factor);
        var summary = SceneMaterialSummary.Derive("range", source);

        Assert.Equal(factor, source.TransmissionFactor);
        Assert.Equal(portable, summary.Material.TransmissionFactor);
        Assert.Contains(summary.Issues, issue => issue.Feature == "transmission-factor");
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Unsupported channel remapping or repeated role occurrences remain exact source layers with an explicit
    ///     lowering issue.
    /// </summary>
    /// <param name="remapChannel">Whether to test a green source channel instead of repeated transmission occurrences.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsupportedProjectionDoesNotChooseAnApproximateTransmissionMap(bool remapChannel)
    {
        var layer = Layer(SceneTextureLayerRole.Transmission, Binding(), remapChannel
            ? new SceneTextureSwizzle(SceneTextureChannel.Green, SceneTextureChannel.Green,
                SceneTextureChannel.Blue, SceneTextureChannel.Alpha)
            : null);
        SceneTextureLayer[] layers = remapChannel ? [layer] : [layer, layer];
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            layers, transmissionFactor: .625f);
        var summary = SceneMaterialSummary.Derive("unsupported", source);

        Assert.Null(summary.Material.TransmissionTexture);
        Assert.Equal(.625f, summary.Material.TransmissionFactor);
        Assert.Equal(layers, summary.Material.Layers);
        Assert.Contains(summary.Issues, issue => issue.Feature.StartsWith("layers/", StringComparison.Ordinal));
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Composition retains absent and exact static factors while rebasing image, sampler and animated layer
    ///     occurrence identities.
    /// </summary>
    /// <param name="factor">An absent, active or out-of-range retained source factor.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(.625f)]
    [InlineData(-3f)]
    public void CompositionRetainsStaticTransmissionAndAnimatedTextureOccurrence(float? factor)
    {
        var binding = Binding();
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [Layer(SceneTextureLayerRole.BaseColor, binding), Layer(SceneTextureLayerRole.Transmission, binding)],
            transmissionFactor: factor);
        var material = SceneMaterial.FromSource("animated glass", source);
        var curve = new SceneCurve(1, [0, 1], [.25f, .75f]);
        var clip = new SceneAnimation("texture motion", [], propertyTracks:
            [new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 1), curve)]);
        var document = Document(material, clip);
        var result = ModelSceneComposer.Compose("combined",
            [
                new ModelScenePlacement("leading", Document(new SceneMaterial("ordinary", Vector4.One)),
                    Matrix4x4.Identity),
                new ModelScenePlacement("first", document, Matrix4x4.Identity),
                new ModelScenePlacement("second", document, Matrix4x4.CreateTranslation(5, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);

        foreach (var placement in result.Placements.Skip(1))
        {
            var composed = result.Document.Materials[placement.MaterialOffset];
            Assert.NotEqual(0, placement.ImageOffset);
            Assert.NotEqual(0, placement.SamplerOffset);
            Assert.Equal(factor, composed.Source!.TransmissionFactor);
            Assert.Equal(material.TransmissionFactor, composed.TransmissionFactor);
            Assert.Equal(SceneTextureLayerRole.Transmission, composed.Layers[1].Role);
            Assert.Equal(binding with { ImageIndex = placement.ImageOffset, SamplerIndex = placement.SamplerOffset },
                composed.Layers[1].Binding);
            Assert.Equal(composed.Layers[1].Binding, composed.TransmissionTexture);
            var track = Assert.Single(result.Document.Animations[placement.AnimationOffset].PropertyTracks);
            Assert.Equal(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, placement.MaterialOffset, 1),
                track.Target);
            Assert.Same(curve, track.Curve);
        }

        Assert.Equal(result.Placements[1].MaterialOffset, result.Placements[2].MaterialOffset);
        Assert.Equal(binding, source.Layers[1].Binding);
        Assert.Equal(factor, source.TransmissionFactor);
        SceneValidation.ValidateStructure(result.Document, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a nondefault UV binding shared by the base and transmission layer occurrence fixtures.</summary>
    /// <returns>An immutable binding that samples UV1 with an authored offset and scale.</returns>
    private static SceneTextureBinding Binding()
    {
        return new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.25f, .5f), new Vector2(2, -1))
                { TextureCoordinateOverride = 1 }
        };
    }

    /// <summary>Creates explicit sample-times-accumulator algebra without role-inferred equations or clamping.</summary>
    /// <param name="role">The retained material channel role.</param>
    /// <param name="binding">The complete image, sampler and coordinate identity.</param>
    /// <param name="swizzle">Optional source channel selection; absence uses identity.</param>
    /// <param name="constant">Optional sample-channel multipliers.</param>
    /// <param name="scale">Optional result-channel multipliers.</param>
    /// <returns>An exact ordered source layer.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureSwizzle? swizzle = null, Vector4? constant = null, Vector4? scale = null)
    {
        var equation = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One,
            SceneBlendInput.DestinationColor), SceneBlendTerm.Zero, clamp: false);
        return new SceneTextureLayer(role, binding, swizzle ?? SceneTextureSwizzle.Identity,
            equation, equation, scale ?? Vector4.One, constant ?? Vector4.One);
    }

    /// <summary>Wraps the material in a valid UV0/UV1 triangle and optional layer animation without decoding image content.</summary>
    /// <param name="material">The exact summary and source declaration being exercised.</param>
    /// <param name="animation">Optional animated texture layer occurrence.</param>
    /// <returns>A small structurally valid source document with one image and sampler.</returns>
    private static ModelDocument Document(SceneMaterial material, SceneAnimation? animation = null)
    {
        var primitive = new ScenePrimitive("triangle", ScenePoseTestScenes.Vertices(), [0, 1, 2], 0,
            additionalTextureCoordinates: [new SceneTextureCoordinates([Vector2.Zero, Vector2.UnitX, Vector2.UnitY])]);
        var image = new SceneImage("pixel", Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg=="));
        return new ModelDocument("transmission.fixture", "transmission", [new SceneDefinition("scene", [0])],
            [new SceneNode("triangle", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("triangle", [primitive])],
            [material], [image], [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)],
            animation is null ? [] : [animation]);
    }
}
