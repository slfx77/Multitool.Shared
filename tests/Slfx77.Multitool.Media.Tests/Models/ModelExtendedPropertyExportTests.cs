// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks serialized lighting and source-layer property animation without changing static surface interpretation.</summary>
public sealed class ModelExtendedPropertyExportTests
{
    private static readonly Vector4 Rest = new(.25f, .375f, .5f, .625f);

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");

    /// <summary>Each ordinary lighting target uses its exact JSON pointer and retains all unrelated static factors and maps.</summary>
    /// <param name="kind">The independent lighting property.</param>
    /// <param name="defaults">Whether the initial value normally omits a default-valued extension field.</param>
    [Theory]
    [InlineData(ScenePropertyKind.MaterialEmissiveColor, false)]
    [InlineData(ScenePropertyKind.MaterialEmissiveColor, true)]
    [InlineData(ScenePropertyKind.MaterialEmissiveStrength, false)]
    [InlineData(ScenePropertyKind.MaterialEmissiveStrength, true)]
    [InlineData(ScenePropertyKind.MaterialSpecularColor, false)]
    [InlineData(ScenePropertyKind.MaterialSpecularColor, true)]
    public async Task LightingPropertiesRetainIndependentFactorsAndTextures(ScenePropertyKind kind, bool defaults)
    {
        var material = LitMaterial(defaults);
        var scalar = kind == ScenePropertyKind.MaterialEmissiveStrength;
        var specular = kind == ScenePropertyKind.MaterialSpecularColor;
        var curve = scalar ? new SceneCurve(1, [0, 2], [1, 9])
            : specular ? new SceneCurve(3, [0, 2], [.5f, 1.25f, 2, 4, 3, 5])
            : new SceneCurve(3, [0, 2], [.125f, .25f, .375f, .625f, .5f, .25f]);
        var source = Document(material, new SceneAnimation("lighting", [], propertyTracks: [Track(kind, curve)]));
        var graph = await Export(source);
        var sampler = Sampler(graph, Pointer(kind));
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        var output = json["materials"]![0]!;
        if (kind == ScenePropertyKind.MaterialEmissiveStrength)
        {
            Assert.NotNull(output["extensions"]!["KHR_materials_emissive_strength"]);
        }

        if (kind == ScenePropertyKind.MaterialSpecularColor)
        {
            Assert.NotNull(output["extensions"]!["KHR_materials_specular"]);
        }

        Assert.NotNull(output["emissiveTexture"]);
        Assert.NotNull(output["extensions"]!["KHR_materials_specular"]!["specularColorTexture"]);
        Assert.Equal(Rest.X, output["pbrMetallicRoughness"]!["baseColorFactor"]![0]!.GetValue<float>());
        Assert.Equal(.25f, output["pbrMetallicRoughness"]!["metallicFactor"]!.GetValue<float>());
        Assert.Equal(.625f, output["pbrMetallicRoughness"]!["roughnessFactor"]!.GetValue<float>());
        for (var index = 0; index <= 16; index++)
        {
            var time = index / 8f;
            AssertSample(graph, sampler, time, scalar ? [1 + 4d * time]
                : specular ? [.5 + 1.75 * time, 1.25 + .875 * time, 2 + 1.5 * time]
                : [.125 + .25 * time, .25 + .125 * time, .375 - .0625 * time]);
        }

        Assert.Equal(defaults ? Vector3.Zero : new Vector3(.125f, .25f, .375f), material.EmissiveFactor);
        Assert.Equal(defaults ? 1 : 3, material.EmissiveStrength);
        Assert.Equal(defaults ? Vector3.One : new Vector3(.5f, .625f, .75f), material.SpecularColorFactor);
        Assert.Same(material, source.Materials[0]);
        Assert.Equal(scalar ? 1 : 3, curve.ComponentCount);
    }

    /// <summary>An animated extension creates its enclosing object even when static factors and maps would otherwise omit it.</summary>
    /// <param name="strength">Whether the animation addresses scalar emissive strength instead of RGB specular color.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DefaultOnlyLightingExtensionRemainsAddressable(bool strength)
    {
        var material = new SceneMaterial("default lit", Rest, unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness };
        var kind = strength ? ScenePropertyKind.MaterialEmissiveStrength : ScenePropertyKind.MaterialSpecularColor;
        var curve = strength
            ? new SceneCurve(1, [0, 2], [1, 5])
            : new SceneCurve(3, [0, 2], [1, 1, 1, .25f, .5f, .75f]);
        var graph = await Export(Document(material,
            new SceneAnimation("default extension", [], propertyTracks: [Track(kind, curve)])));
        var sampler = Sampler(graph, Pointer(kind));
        var output = JsonNode.Parse(graph.GetJsonPreview())!["materials"]![0]!;
        var extension = output["extensions"]![strength ? "KHR_materials_emissive_strength" : "KHR_materials_specular"];
        Assert.NotNull(extension);
        if (strength)
        {
            Assert.Equal(1, extension["emissiveStrength"]?.GetValue<float>() ?? 1);
        }
        else
        {
            var value = extension["specularColorFactor"]?.AsArray();
            AssertClose([1, 1, 1],
                value is null ? [1, 1, 1] : value.Select(node => (double)node!.GetValue<float>()).ToArray());
            Assert.Null(extension["specularColorTexture"]);
        }

        Assert.Null(output["emissiveTexture"]);
        AssertSample(graph, sampler, 1, strength ? [3] : [.625, .75, .875]);
    }

    /// <summary>Color, strength and specular curves retain separate interpolation and independent controller clocks.</summary>
    [Fact]
    public async Task LightingChannelsKeepSeparateClocksAndCubicDerivatives()
    {
        var color = new SceneCurve(3, [0, 2],
            [0, 0, 0, .25f, .375f, .5f, .125f, 0, -.125f, -.125f, 0, .125f, .75f, .375f, .25f, 0, 0, 0],
            SceneInterpolation.CubicSpline);
        var strength = new SceneCurve(1, [0, 1, 2], [1, 5, 3], SceneInterpolation.Step);
        var specular = new SceneCurve(3, [0, .5f, 2], [.25f, .5f, .75f, .75f, .25f, .5f, .5f, .75f, .25f]);
        var clip = new SceneAnimation("clocked lighting", [],
            clock: new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Reverse),
            propertyTracks:
            [
                Track(ScenePropertyKind.MaterialEmissiveColor, color),
                Track(ScenePropertyKind.MaterialEmissiveStrength, strength), Track(
                    ScenePropertyKind.MaterialSpecularColor, specular,
                    new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Clamp))
            ]);
        var source = Document(LitMaterial(false), clip);
        var graph = await Export(source);
        Assert.Equal(3, Assert.Single(graph.LogicalAnimations).Channels.Count);
        var colorSampler = Sampler(graph, Pointer(ScenePropertyKind.MaterialEmissiveColor));
        var strengthSampler = Sampler(graph, Pointer(ScenePropertyKind.MaterialEmissiveStrength));
        var specularSampler = Sampler(graph, Pointer(ScenePropertyKind.MaterialSpecularColor));
        Assert.Equal("CUBICSPLINE", colorSampler["interpolation"]!.GetValue<string>());
        Assert.Equal("STEP", strengthSampler["interpolation"]!.GetValue<string>());
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        for (var index = 0; index <= 128; index++)
        {
            var time = index / 32f;
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var value = pose.GetMaterial(0);
            AssertSample(graph, colorSampler, time,
                [value.EmissiveColor.X, value.EmissiveColor.Y, value.EmissiveColor.Z]);
            AssertSample(graph, strengthSampler, time, [value.EmissiveStrength]);
            AssertSample(graph, specularSampler, time,
                [value.SpecularColor.X, value.SpecularColor.Y, value.SpecularColor.Z]);
        }

        Assert.Equal(4, graph.LogicalAnimations[0].Duration);
        Assert.Equal(SceneInterpolation.CubicSpline, color.Interpolation);
        Assert.Equal(SceneInterpolation.Step, strength.Interpolation);
    }

    /// <summary>Source layer tint and replacement algebra apply to animated factors just as they apply to the static summary.</summary>
    /// <param name="replace">Whether the sampled texture replaces the incoming material factor.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceLayerProjectionPreservesAnimatedRgbAndAlpha(bool replace)
    {
        var layer = Layer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0), replace,
            new Vector4(.5f, .25f, .75f, .5f));
        var material = SourceMaterial([layer]);
        var color = new SceneCurve(3, [0, 2], [.25f, .5f, .75f, 1.5f, .25f, .5f]);
        var alpha = new SceneCurve(1, [0, 1, 2], [.25f, .75f, .5f]);
        var source = Document(material, new SceneAnimation("source factors", [], propertyTracks:
            [Track(ScenePropertyKind.MaterialBaseColor, color), Track(ScenePropertyKind.MaterialAlpha, alpha)]));
        var graph = await Export(source);
        var sampler = Sampler(graph, "/materials/0/pbrMetallicRoughness/baseColorFactor");
        var outputMaterial = JsonNode.Parse(graph.GetJsonPreview())!["materials"]![0]!;
        Assert.Equal("MASK", outputMaterial["alphaMode"]!.GetValue<string>());
        Assert.Equal(.375f, outputMaterial["alphaCutoff"]!.GetValue<float>());
        Assert.NotNull(outputMaterial["pbrMetallicRoughness"]!["baseColorTexture"]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        Vector4[] textureSamples = [Vector4.Zero, Vector4.One, new(.2f, .4f, .6f, .8f)];
        for (var index = 0; index <= 32; index++)
        {
            var time = index / 16f;
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var factor = Sample(graph, sampler, time);
            foreach (var texture in textureSamples)
            {
                var expected = layer.Evaluate(texture, pose.GetMaterial(0).BaseColor);
                AssertClose([expected.X, expected.Y, expected.Z, expected.W],
                    [texture.X * factor[0], texture.Y * factor[1], texture.Z * factor[2], texture.W * factor[3]]);
            }
        }

        Assert.Same(layer, source.Materials[0].Source!.Layers[0]);
        Assert.Equal(Rest, material.Source!.BaseColor);
    }

    /// <summary>
    ///     Independent source UV components retain their grids, signed scales and rotation through standard texture
    ///     transforms.
    /// </summary>
    [Fact]
    public async Task TextureTransformComponentsRetainIndependentSamples()
    {
        var layer = Layer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0));
        var source = Document(SourceMaterial([layer]), new SceneAnimation("UV components", [], propertyTracks:
        [
            Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [1, -1]), layer: 0),
            Track(ScenePropertyKind.LayerOffsetV, new SceneCurve(1, [0, 1, 2], [.5f, .25f, -.5f]), layer: 0),
            Track(ScenePropertyKind.LayerScaleU, new SceneCurve(1, [0, 2], [1, -2]), layer: 0),
            Track(ScenePropertyKind.LayerScaleV, new SceneCurve(1, [0, .5f, 2], [1, 0, .5f]), layer: 0),
            Track(ScenePropertyKind.LayerRotation, new SceneCurve(1, [0, 2], [0, -1]), layer: 0)
        ]));
        var graph = await Export(source);
        const string path = "/materials/0/pbrMetallicRoughness/baseColorTexture/extensions/KHR_texture_transform/";
        var offset = Sampler(graph, path + "offset");
        var scale = Sampler(graph, path + "scale");
        var rotation = Sampler(graph, path + "rotation");
        Assert.Equal(3, Assert.Single(graph.LogicalAnimations).Channels.Count);
        var transform =
            JsonNode.Parse(graph.GetJsonPreview())!["materials"]![0]!["pbrMetallicRoughness"]!["baseColorTexture"]!
                ["extensions"]!["KHR_texture_transform"];
        Assert.NotNull(transform);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        for (var index = 0; index <= 64; index++)
        {
            var time = index / 32f;
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var value = pose.GetTextureLayerTransform(0, 0);
            AssertSample(graph, offset, time, [value.Offset.X, value.Offset.Y]);
            AssertSample(graph, scale, time, [value.Scale.X, value.Scale.Y]);
            AssertSample(graph, rotation, time, [value.Rotation]);
        }

        Assert.Null(layer.Binding.Transform);
        Assert.Equal(5, source.Animations[0].PropertyTracks.Count);
    }

    /// <summary>
    ///     A partially animated transform retains its other component and authored scale, rotation and coordinate
    ///     selection.
    /// </summary>
    [Fact]
    public async Task PartialTextureTransformRetainsRestComponents()
    {
        var rest = new SceneTextureTransform(new Vector2(1, -2), new Vector2(-.5f, 2), .25f)
            { TextureCoordinateOverride = 1 };
        var binding = new SceneTextureBinding(0, 0) { Transform = rest };
        var source = Document(SourceMaterial([Layer(SceneTextureLayerRole.BaseColor, binding)]),
            new SceneAnimation("one UV component", [],
                propertyTracks: [Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [-1, 3]), layer: 0)]));
        var graph = await Export(source);
        var sampler = Sampler(graph,
            "/materials/0/pbrMetallicRoughness/baseColorTexture/extensions/KHR_texture_transform/offset");
        var transform =
            JsonNode.Parse(graph.GetJsonPreview())!["materials"]![0]!["pbrMetallicRoughness"]!["baseColorTexture"]!
                ["extensions"]!["KHR_texture_transform"]!;
        Assert.Equal(-.5f, transform["scale"]![0]!.GetValue<float>());
        Assert.Equal(2, transform["scale"]![1]!.GetValue<float>());
        Assert.Equal(.25f, transform["rotation"]!.GetValue<float>());
        Assert.Equal(1, transform["texCoord"]!.GetValue<int>());
        foreach (var time in new[] { 0, .5f, 1, 1.5f, 2 })
        {
            AssertSample(graph, sampler, time, [-1 + 2d * time, -2]);
        }

        Assert.Equal(rest, source.Materials[0].Layers[0].Binding.Transform);
    }

    /// <summary>Equal image bindings do not merge distinct source roles or their independently animated transform occurrences.</summary>
    [Fact]
    public async Task EqualBindingsAcrossDifferentRolesRetainOccurrenceIdentity()
    {
        SceneTextureBinding binding = new(0, 0);
        SceneTextureLayer[] layers =
        [
            Layer(SceneTextureLayerRole.BaseColor, binding), Layer(SceneTextureLayerRole.Glow, binding),
            Layer(SceneTextureLayerRole.SpecularColor, binding), Layer(SceneTextureLayerRole.Transmission, binding)
        ];
        var material = SceneMaterial.FromSource("equal bindings", new SceneMaterialSource(Rest, false,
            SceneLightingModel.MetallicRoughness, layers,
            emissiveColor: new Vector3(.25f, .5f, .75f), specularColor: new Vector3(.5f, .625f, .75f),
            transmissionFactor: .625f), SourceMaterial([]).RenderState);
        var source = Document(material, new SceneAnimation("occurrences", [], propertyTracks:
        [
            Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [0, 2]), layer: 0),
            Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [2, -2]), layer: 1),
            Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [-1, 1]), layer: 2),
            Track(ScenePropertyKind.LayerOffsetV, new SceneCurve(1, [0, 2], [.25f, -.75f]), layer: 3)
        ]));
        var graph = await Export(source);
        var baseColor = Sampler(graph,
            "/materials/0/pbrMetallicRoughness/baseColorTexture/extensions/KHR_texture_transform/offset");
        var emission = Sampler(graph, "/materials/0/emissiveTexture/extensions/KHR_texture_transform/offset");
        var specular = Sampler(graph,
            "/materials/0/extensions/KHR_materials_specular/specularColorTexture/extensions/KHR_texture_transform/offset");
        var transmission = Sampler(graph,
            "/materials/0/extensions/KHR_materials_transmission/transmissionTexture/extensions/KHR_texture_transform/offset");
        Assert.Equal(4, Assert.Single(graph.LogicalAnimations).Channels.Count);
        var transmissionRest =
            JsonNode.Parse(graph.GetJsonPreview())!["materials"]![0]!["extensions"]!["KHR_materials_transmission"]!;
        Assert.Equal(.625f, transmissionRest["transmissionFactor"]!.GetValue<float>());
        Assert.NotNull(transmissionRest["transmissionTexture"]);
        foreach (var time in new[] { 0, .5f, 1, 1.5f, 2 })
        {
            AssertSample(graph, baseColor, time, [time, 0]);
            AssertSample(graph, emission, time, [2 - 2d * time, 0]);
            AssertSample(graph, specular, time, [-1 + time, 0]);
            AssertSample(graph, transmission, time, [0, .25 - .5 * time]);
        }

        Assert.All(source.Materials[0].Layers, layer => Assert.Equal(binding, layer.Binding));
        Assert.Equal([0, 1, 2, 3], source.Animations[0].PropertyTracks.Select(track => track.Target.LayerIndex));
        Assert.Equal(.625f, source.Materials[0].Source!.TransmissionFactor);
    }

    /// <summary>
    ///     Ambiguous repeated source roles cannot select one equal binding by coincidence and silently animate a
    ///     different occurrence.
    /// </summary>
    [Fact]
    public async Task DuplicateSourceRoleRefusesCompleteWrite()
    {
        var layer = Layer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0));
        var source = Document(SourceMaterial([layer, layer]), new SceneAnimation("duplicate role", [], propertyTracks:
            [Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [0, 1]), layer: 1)]));
        await AssertRefused(source);
        Assert.Equal(2, source.Materials[0].Layers.Count);
        Assert.Equal(1, source.Animations[0].PropertyTracks[0].Target.LayerIndex);
    }

    /// <summary>A unary normal green-channel conversion remains valid when its sampling coordinates animate.</summary>
    [Fact]
    public async Task UnaryNormalPreparationRetainsAnimatedSampling()
    {
        var material = SceneMaterial.FromSource("normal", new SceneMaterialSource(Rest, false,
                SceneLightingModel.MetallicRoughness,
                [Layer(SceneTextureLayerRole.Normal, new SceneTextureBinding(0, 0))],
                normalGreen: new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored)),
            SourceMaterial([]).RenderState);
        var source = Document(material, new SceneAnimation("normal UV", [], propertyTracks:
            [Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [-1, 1]), layer: 0)]));
        var materialPlan = ModelGltfMaterials.Plan(source, 0, TestContext.Current.CancellationToken);
        Assert.True(materialPlan.IsSupported);
        Assert.True(materialPlan.NormalMapPlan!.RequiresPixelChanges);
        Assert.Null(materialPlan.NormalMapPlan.Specular);
        var graph = await Export(source);
        var sampler = Sampler(graph, "/materials/0/normalTexture/extensions/KHR_texture_transform/offset");
        foreach (var time in new[] { 0, .5f, 1, 1.5f, 2 })
        {
            AssertSample(graph, sampler, time, [-1 + time, 0]);
        }

        Assert.Equal(Png, source.Images[0].CopyContent());
        Assert.Equal(SceneNormalGreen.Down, material.NormalGreen!.Green);
    }

    /// <summary>
    ///     Independent normal and scalar images preserve separately animated source sampling domains even when their
    ///     original image bindings are equal.
    /// </summary>
    /// <param name="layerIndex">The normal or specular source occurrence being independently animated.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task IndependentNormalSpecularPreparationRetainsAnimatedSampling(int layerIndex)
    {
        var ordinary = Layer(SceneTextureLayerRole.Specular, new SceneTextureBinding(0, 0));
        var scalar = new SceneTextureLayer(SceneTextureLayerRole.Specular, ordinary.Binding,
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green, SceneTextureChannel.Blue,
                SceneTextureChannel.Red),
            ordinary.ColorOp, ordinary.AlphaOp, Vector4.One, Vector4.One);
        var material = SceneMaterial.FromSource("packed maps", new SceneMaterialSource(Rest, false,
                SceneLightingModel.MetallicRoughness,
                [Layer(SceneTextureLayerRole.Normal, new SceneTextureBinding(0, 0)), scalar], specularFactor: .25f,
                normalGreen: new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored)),
            SourceMaterial([]).RenderState);
        var source = Document(material, new SceneAnimation("packed UV", [], propertyTracks:
            [Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [0, 1]), layer: layerIndex)]));
        var materialPlan = ModelGltfMaterials.Plan(source, 0, TestContext.Current.CancellationToken);
        Assert.True(materialPlan.IsSupported);
        Assert.Null(materialPlan.NormalMapPlan!.Specular);
        Assert.NotNull(materialPlan.ScalarAlphaPlan);
        var graph = await Export(source);
        var path = layerIndex == 0
            ? "/materials/0/normalTexture/extensions/KHR_texture_transform/offset"
            : "/materials/0/extensions/KHR_materials_specular/specularTexture/extensions/KHR_texture_transform/offset";
        var sampler = Sampler(graph, path);
        foreach (var time in new[] { 0, .5f, 1, 1.5f, 2 })
        {
            AssertSample(graph, sampler, time, [time * .5f, 0]);
        }

        var output = Assert.Single(graph.LogicalMaterials);
        Assert.NotSame(output.FindChannel("Normal")!.Value.Texture!.PrimaryImage,
            output.FindChannel("SpecularFactor")!.Value.Texture!.PrimaryImage);
        Assert.Equal(Png, source.Images[0].CopyContent());
    }

    /// <summary>Static HDR emission splitting cannot be reused as an independent animated color or strength conversion.</summary>
    /// <param name="strength">Whether the independent source controller changes the multiplier.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CoupledHdrEmissionNormalizationRefusesIndependentAnimation(bool strength)
    {
        var material = SceneMaterial.FromSource("HDR source", new SceneMaterialSource(Rest, false,
            SceneLightingModel.MetallicRoughness,
            emissiveColor: new Vector3(2, 1, .5f), emissiveMultiplier: 3), SourceMaterial([]).RenderState);
        var curve = strength
            ? new SceneCurve(1, [0, 2], [1, 5])
            : new SceneCurve(3, [0, 2], [1, .5f, .25f, .5f, .25f, .125f]);
        var source = Document(material, new SceneAnimation("coupled emission", [], propertyTracks:
        [
            Track(strength ? ScenePropertyKind.MaterialEmissiveStrength : ScenePropertyKind.MaterialEmissiveColor,
                curve)
        ]));
        // The current static writer already refuses this normalization; adding animation must not bypass that decision.
        Assert.False(ModelGltfMaterials.Plan(source, 0, TestContext.Current.CancellationToken).IsSupported);
        await AssertRefused(source);
        Assert.Equal(new Vector3(2, 1, .5f), material.Source!.EmissiveColor);
        Assert.Equal(3, material.Source.EmissiveMultiplier);
    }

    /// <summary>
    ///     Invalid lighting domains and incompatible unlit interpretation refuse complete publication rather than
    ///     clamping values.
    /// </summary>
    /// <param name="failure">The invalid range or material interpretation.</param>
    [Theory]
    [InlineData("negative emission")]
    [InlineData("HDR emission color")]
    [InlineData("negative strength")]
    [InlineData("negative specular")]
    [InlineData("unlit emission")]
    [InlineData("cubic negative strength")]
    public async Task UnsupportedLightingBehaviorRefusesBeforePublishing(string failure)
    {
        var kind = failure.Contains("strength", StringComparison.Ordinal) ? ScenePropertyKind.MaterialEmissiveStrength
            : failure == "negative specular" ? ScenePropertyKind.MaterialSpecularColor
            : ScenePropertyKind.MaterialEmissiveColor;
        var curve = failure switch
        {
            "negative strength" => new SceneCurve(1, [0, 2], [1, -.1f]),
            "cubic negative strength" => new SceneCurve(1, [0, 2], [0, 1, -4, 4, 1, 0], SceneInterpolation.CubicSpline),
            "HDR emission color" => new SceneCurve(3, [0, 2], [.2f, .3f, .4f, 1.5f, .3f, .4f]),
            "unlit emission" => new SceneCurve(3, [0, 2], [.2f, .3f, .4f, .4f, .5f, .6f]),
            _ => new SceneCurve(3, [0, 2], [.2f, .3f, .4f, -.1f, .3f, .4f])
        };
        var material = failure == "unlit emission" ? new SceneMaterial("unlit", Rest) : LitMaterial(false);
        var source = Document(material,
            new SceneAnimation("refused lighting", [], propertyTracks: [Track(kind, curve)]));
        await AssertRefused(source);
        Assert.Same(curve, source.Animations[0].PropertyTracks[0].Curve);
    }

    /// <summary>Cancellation before a lighting write leaves no partial output and retains original maps and source samples.</summary>
    [Fact]
    public async Task CanceledLightingWritePreservesSource()
    {
        var material = LitMaterial(false);
        var curve = new SceneCurve(1, [0, 2], [1, 9]);
        var source = Document(material,
            new SceneAnimation("cancel", [],
                propertyTracks: [Track(ScenePropertyKind.MaterialEmissiveStrength, curve)]));
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var directory = Directory.CreateTempSubdirectory("multitool-lighting-cancel-").FullName;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(directory, "cancel.glb")),
                    cancellation.Token));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal([1f, 9], curve.Values);
        Assert.Same(material, source.Materials[0]);
    }

    /// <summary>
    ///     Static black emission omits only an inactive multiplier and records its exact source value in the saved
    ///     report.
    /// </summary>
    /// <param name="strength">The original independent scalar.</param>
    /// <param name="mapped">Whether a real emissive texture must remain bound.</param>
    /// <param name="black">Whether the color is exactly black.</param>
    /// <param name="omitted">Whether this source requires an inactive-scalar retention row.</param>
    [Theory]
    [InlineData(0f, false, true, true)]
    [InlineData(3f, false, true, true)]
    [InlineData(3f, true, true, true)]
    [InlineData(1f, false, true, false)]
    [InlineData(3f, false, false, false)]
    public async Task StaticEmissionOmissionRetainsSourceScalar(float strength, bool mapped, bool black, bool omitted)
    {
        var material = new SceneMaterial("static emission", Rest, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            EmissiveFactor = black ? Vector3.Zero : new Vector3(.125f, .25f, .375f),
            EmissiveStrength = strength,
            EmissiveTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };
        var source = Document(material);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        var resolved = ModelGlbWriter.ResolvePlan(plan, plan.Environment, TestContext.Current.CancellationToken);
        var graph = await Export(source);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        var output = json["materials"]![0]!;
        const string extension = "KHR_materials_emissive_strength";
        if (black)
        {
            Assert.Null(output["extensions"]?[extension]);
            Assert.DoesNotContain(extension, graph.ExtensionsUsed);
        }
        else
        {
            Assert.Equal(strength, output["extensions"]![extension]!["emissiveStrength"]!.GetValue<float>());
        }

        Assert.Equal(mapped, output["emissiveTexture"] is not null);
        var channel = graph.LogicalMaterials[0].FindChannel("Emissive")!.Value;
        Assert.Equal(material.EmissiveFactor * strength,
            new Vector3(channel.Color.X, channel.Color.Y, channel.Color.Z) * channel.GetFactor("EmissiveStrength"));
        const string reason = "material.inactive-emissive-strength";
        var rows = json["extras"]!["multitoolFidelity"]!["rows"]!.AsArray();
        if (omitted)
        {
            var row = Assert.Single(resolved.Rows, item => item.ReasonCode == reason);
            var saved = Assert.Single(rows, item => item!["reasonCode"]!.GetValue<string>() == reason)!;
            Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
            Assert.Equal("material/ordinary-fields", row.FeatureId);
            Assert.Equal(plan.Fidelity.Rows.Count, resolved.Rows.Count);
            Assert.DoesNotContain(resolved.Rows, item => item.Target == row.Target &&
                                                         item.FeatureId == "material/ordinary-fields" &&
                                                         item.Outcome == ModelFidelityOutcome.Exact);
            Assert.Equal(0, row.Target.Index);
            Assert.Equal(row.Description, saved["description"]!.GetValue<string>());
            Assert.Contains(FormattableString.Invariant($"emissive strength {strength:R} "), row.Description);
        }
        else
        {
            Assert.DoesNotContain(resolved.Rows, item => item.ReasonCode == reason);
            Assert.DoesNotContain(rows, item => item!["reasonCode"]!.GetValue<string>() == reason);
        }

        Assert.Same(material, source.Materials[0]);
        Assert.Equal(strength, material.EmissiveStrength);
    }

    /// <summary>Any source clip preserves the original black rest multiplier and its independent sampled property.</summary>
    /// <param name="kind">An emissive factor, emissive multiplier, or unrelated material property.</param>
    [Theory]
    [InlineData(ScenePropertyKind.MaterialEmissiveColor)]
    [InlineData(ScenePropertyKind.MaterialEmissiveStrength)]
    [InlineData(ScenePropertyKind.MaterialBaseColor)]
    public async Task AnimatedBlackEmissionKeepsItsOriginalStrength(ScenePropertyKind kind)
    {
        var material = new SceneMaterial("animated black", Rest, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            EmissiveFactor = Vector3.Zero, EmissiveStrength = 3
        };
        var curve = kind switch
        {
            ScenePropertyKind.MaterialEmissiveStrength => new SceneCurve(1, [0, 2], [3, 5]),
            ScenePropertyKind.MaterialEmissiveColor => new SceneCurve(3, [0, 2], [0, 0, 0, .25f, .5f, .75f]),
            _ => new SceneCurve(3, [0, 2], [1, 1, 1, .5f, .5f, .5f])
        };
        var graph = await Export(Document(material,
            new SceneAnimation("preserved rest", [], propertyTracks: [Track(kind, curve)])));
        var output = JsonNode.Parse(graph.GetJsonPreview())!;
        Assert.Equal(3, output["materials"]![0]!["extensions"]!["KHR_materials_emissive_strength"]!
            ["emissiveStrength"]!.GetValue<float>());
        Assert.DoesNotContain(output["extras"]!["multitoolFidelity"]!["rows"]!.AsArray(),
            item => item!["reasonCode"]!.GetValue<string>() == "material.inactive-emissive-strength");
        var pointer = kind == ScenePropertyKind.MaterialBaseColor
            ? "/materials/0/pbrMetallicRoughness/baseColorFactor"
            : Pointer(kind);
        double[] expected = kind switch
        {
            ScenePropertyKind.MaterialEmissiveStrength => [4],
            ScenePropertyKind.MaterialEmissiveColor => [.125, .25, .375],
            _ => [.75, .75, .75, Rest.W]
        };
        AssertSample(graph, Sampler(graph, pointer), 1, expected);
        Assert.Equal(3, material.EmissiveStrength);
    }

    /// <summary>Creates an ordinary lit surface with independent maps and optional default-valued lighting factors.</summary>
    private static SceneMaterial LitMaterial(bool defaults)
    {
        return new SceneMaterial("lit", Rest, alphaMode: SceneAlphaMode.Blend, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, MetallicFactor = .25f, RoughnessFactor = .625f,
            EmissiveFactor = defaults ? Vector3.Zero : new Vector3(.125f, .25f, .375f),
            EmissiveStrength = defaults ? 1 : 3,
            SpecularColorFactor = defaults ? Vector3.One : new Vector3(.5f, .625f, .75f),
            EmissiveTexture = new SceneTextureBinding(0, 0), SpecularColorTexture = new SceneTextureBinding(0, 0)
        };
    }

    /// <summary>Creates exact source factors and declared mask state without inventing engine defaults.</summary>
    private static SceneMaterial SourceMaterial(IEnumerable<SceneTextureLayer> layers)
    {
        return SceneMaterial.FromSource("source",
            new SceneMaterialSource(Rest, false, SceneLightingModel.MetallicRoughness, layers),
            new SceneRenderState(
                new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                    new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false),
                new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .375)));
    }

    /// <summary>Creates exact sample-times-prior or replacement algebra with an explicit constant tint.</summary>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding,
        bool replace = false, Vector4? tint = null)
    {
        var equation = new SceneBlendEquation(
            replace
                ? SceneBlendTerm.One
                : new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
            SceneBlendTerm.Zero, clamp: false);
        return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, equation, equation, Vector4.One,
            tint ?? Vector4.One);
    }

    /// <summary>Creates a property track retaining its independent controller clock.</summary>
    private static ScenePropertyTrack Track(ScenePropertyKind kind, SceneCurve curve, SceneAnimationClock? clock = null,
        int layer = -1)
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(kind, 0, layer), curve, clock);
    }

    /// <summary>Creates a drawable document with a valid owned PNG and authored coordinate interpretation.</summary>
    private static ModelDocument Document(SceneMaterial material, SceneAnimation? clip = null)
    {
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            additionalTextureCoordinates:
            [
                new SceneTextureCoordinates(
                    [new Vector2(.125f, .25f), new Vector2(.5f, .25f), new Vector2(.125f, .75f)])
            ]);
        return new ModelDocument("fixture", "extended properties", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])], [material], [new SceneImage("image", Png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)], clip is null ? [] : [clip],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: new SceneSourceBasis(Vector3.UnitY,
                Vector3.UnitZ,
                SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Maps each tested ordinary factor to its standard material animation pointer.</summary>
    private static string Pointer(ScenePropertyKind kind)
    {
        return kind switch
        {
            ScenePropertyKind.MaterialEmissiveColor => "/materials/0/emissiveFactor",
            ScenePropertyKind.MaterialEmissiveStrength =>
                "/materials/0/extensions/KHR_materials_emissive_strength/emissiveStrength",
            ScenePropertyKind.MaterialSpecularColor =>
                "/materials/0/extensions/KHR_materials_specular/specularColorFactor",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    /// <summary>Obtains an ordinary writer plan with its matching environment.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Writes and reloads one actual GLB while cleaning only its uniquely owned temporary directory.</summary>
    private static async Task<ModelRoot> Export(ModelDocument source)
    {
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-extended-properties-").FullName;
        try
        {
            var path = Path.Combine(directory, "properties.glb");
            Assert.Equal(ModelItemOutcome.Converted,
                (await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken))
                .Outcome);
            return ModelRoot.Load(path);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Checks that unsupported behavior prevents any partial model file from being created.</summary>
    private static async Task AssertRefused(ModelDocument source)
    {
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        Assert.NotEmpty(plan.Limitations);
        var directory = Directory.CreateTempSubdirectory("multitool-extended-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "refused.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Resolves exactly one serialized pointer to its animation sampler without using writer internals.</summary>
    private static JsonNode Sampler(ModelRoot graph, string pointer)
    {
        var clip = JsonNode.Parse(graph.GetJsonPreview())!["animations"]![0]!;
        var channel = Assert.Single(clip["channels"]!.AsArray(), candidate =>
            candidate!["target"]!["extensions"]?["KHR_animation_pointer"]?["pointer"]?.GetValue<string>() == pointer)!;
        return clip["samplers"]![channel["sampler"]!.GetValue<int>()]!;
    }

    /// <summary>Compares sampled accessor values with independently computed expected components.</summary>
    private static void AssertSample(ModelRoot graph, JsonNode sampler, float time, double[] expected)
    {
        AssertClose(expected, Sample(graph, sampler, time));
    }

    /// <summary>Checks a complete vector with the property lowering's bounded numeric allowance.</summary>
    private static void AssertClose(double[] expected, double[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var component = 0; component < expected.Length; component++)
        {
            Assert.True(Math.Abs(expected[component] - actual[component]) <= .000005,
                $"Component {component}: expected {expected[component]}, serialized {actual[component]}.");
        }
    }

    /// <summary>Evaluates serialized scalar or vector accessors using independent standard interpolation equations.</summary>
    private static double[] Sample(ModelRoot graph, JsonNode sampler, float time)
    {
        var times = graph.LogicalAccessors[sampler["input"]!.GetValue<int>()].AsScalarArray();
        var accessorIndex = sampler["output"]!.GetValue<int>();
        var type = JsonNode.Parse(graph.GetJsonPreview())!["accessors"]![accessorIndex]!["type"]!.GetValue<string>();
        var accessor = graph.LogicalAccessors[accessorIndex];
        var values = type switch
        {
            "SCALAR" => accessor.AsScalarArray().Select(value => new double[] { value }).ToArray(),
            "VEC2" => accessor.AsVector2Array().Select(value => new double[] { value.X, value.Y }).ToArray(),
            "VEC3" => accessor.AsVector3Array().Select(value => new double[] { value.X, value.Y, value.Z }).ToArray(),
            "VEC4" => accessor.AsVector4Array().Select(value => new double[] { value.X, value.Y, value.Z, value.W })
                .ToArray(),
            _ => throw new InvalidDataException("Unexpected property accessor width.")
        };
        var mode = sampler["interpolation"]?.GetValue<string>() ?? "LINEAR";
        var cubic = mode == "CUBICSPLINE";
        var left = 0;
        while (left + 1 < times.Count && time >= times[left + 1])
        {
            left++;
        }

        if (time <= times[0] || left == times.Count - 1 || mode == "STEP")
        {
            return values[cubic ? left * 3 + 1 : left];
        }

        var duration = (double)times[left + 1] - times[left];
        var u = (time - times[left]) / duration;
        var a = values[cubic ? left * 3 + 1 : left];
        var b = values[cubic ? (left + 1) * 3 + 1 : left + 1];
        if (!cubic)
        {
            return Enumerable.Range(0, a.Length).Select(index => a[index] * (1 - u) + b[index] * u).ToArray();
        }

        return Enumerable.Range(0, a.Length).Select(index =>
                (2 * u * u * u - 3 * u * u + 1) * a[index] +
                (u * u * u - 2 * u * u + u) * values[left * 3 + 2][index] * duration +
                (-2 * u * u * u + 3 * u * u) * b[index] +
                (u * u * u - u * u) * values[(left + 1) * 3][index] * duration)
            .ToArray();
    }
}
