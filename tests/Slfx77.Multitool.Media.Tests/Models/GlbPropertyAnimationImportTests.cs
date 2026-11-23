// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks imported property channels against literal curves and poses after real GLB serialization.</summary>
public sealed class GlbPropertyAnimationImportTests
{
    private const string ColorPointer = "/materials/0/pbrMetallicRoughness/baseColorFactor";
    private const string StrengthPointer = "/materials/0/extensions/KHR_materials_emissive_strength/emissiveStrength";
    private const string VisibilityPointer = "/nodes/0/extensions/KHR_node_visibility/visible";

    private const string TransmissionTexturePointer =
        "/materials/0/extensions/KHR_materials_transmission/transmissionTexture";

    private static readonly Vector4 RestColor = new(.25f, .375f, .5f, .625f);

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");

    /// <summary>Combined RGBA pointers split into exact RGB and alpha curves without merging equal material labels.</summary>
    /// <param name="mode">The original interpolation, including derivative-bearing cubic keys.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public async Task BaseColorAndAlphaRetainCurvesAndMaterialIdentity(SceneInterpolation mode)
    {
        var rgb = Curve([.2f, .3f, .4f], [.6f, .5f, .8f], mode);
        var alpha = Curve([.3f], [.7f], mode);
        var other = Curve([.9f], [.1f], mode);
        var source = Document([Material(), Material()],
        [
            new SceneAnimation("same", [], propertyTracks:
            [
                Track(ScenePropertyKind.MaterialBaseColor, rgb), Track(ScenePropertyKind.MaterialAlpha, alpha),
                Track(ScenePropertyKind.MaterialAlpha, other, 1)
            ]),
            new SceneAnimation("same", [],
                propertyTracks: [Track(ScenePropertyKind.MaterialAlpha, new SceneCurve(1, [0, 2], [.8f, .4f]))])
        ]);
        var bytes = await Encode(source);
        var imported = Read(bytes);
        Array.Fill(bytes, (byte)0);
        Assert.Equal(3, imported.Materials.Count); // The final material is the importer's explicit glTF default.
        Assert.Equal(imported.Materials[0].Name, imported.Materials[1].Name);
        Assert.Equal(2, imported.Animations.Count);
        Assert.Equal(imported.Animations[0].Name, imported.Animations[1].Name);
        AssertCurve(rgb, Property(imported, ScenePropertyKind.MaterialBaseColor));
        AssertCurve(alpha, Property(imported, ScenePropertyKind.MaterialAlpha));
        AssertCurve(other, Property(imported, ScenePropertyKind.MaterialAlpha, 1));
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var time in new[] { 0, .125f, .5f, 1, 1.75f, 2 })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var expected = Expected(rgb, time).Concat(Expected(alpha, time)).ToArray();
            var actual = pose.GetMaterial(0).BaseColor;
            Close(expected, [actual.X, actual.Y, actual.Z, actual.W]);
            Close(Expected(other, time), [pose.GetMaterial(1).BaseColor.W]);
            Assert.Equal(new Vector3(RestColor.X, RestColor.Y, RestColor.Z),
                new Vector3(pose.GetMaterial(1).BaseColor.X, pose.GetMaterial(1).BaseColor.Y,
                    pose.GetMaterial(1).BaseColor.Z));
        }

        evaluator.EvaluateClip(pose, 1, 1, TestContext.Current.CancellationToken);
        Close([.6], [pose.GetMaterial(0).BaseColor.W]);
        Assert.Equal(RestColor, pose.GetMaterial(1).BaseColor);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(RestColor, pose.GetMaterial(0).BaseColor);
        Assert.Equal(RestColor, pose.GetMaterial(1).BaseColor);
    }

    /// <summary>Independent lighting factors keep their numeric widths, keys, tangents and between-key appearance.</summary>
    /// <param name="mode">The complete source interpolation policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public async Task LightingPropertiesRetainNumericChannels(SceneInterpolation mode)
    {
        var emission = Curve([.1f, .3f, .5f], [.6f, .4f, .2f], mode);
        var strength = Curve([1f], [3f], mode);
        var specular = Curve([.2f, .4f, .6f], [.8f, .7f, .5f], mode);
        var source = Document([Material()], [
            new SceneAnimation("lighting", [], propertyTracks:
            [
                Track(ScenePropertyKind.MaterialEmissiveColor, emission),
                Track(ScenePropertyKind.MaterialEmissiveStrength, strength),
                Track(ScenePropertyKind.MaterialSpecularColor, specular)
            ])
        ]);
        var imported = Read(await Encode(source));
        AssertCurve(emission, Property(imported, ScenePropertyKind.MaterialEmissiveColor));
        AssertCurve(strength, Property(imported, ScenePropertyKind.MaterialEmissiveStrength));
        AssertCurve(specular, Property(imported, ScenePropertyKind.MaterialSpecularColor));
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var time in new[] { .125f, .5f, 1.25f, 1.875f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var actual = pose.GetMaterial(0);
            Close(Expected(emission, time), [actual.EmissiveColor.X, actual.EmissiveColor.Y, actual.EmissiveColor.Z]);
            Close(Expected(strength, time), [actual.EmissiveStrength]);
            Close(Expected(specular, time), [actual.SpecularColor.X, actual.SpecularColor.Y, actual.SpecularColor.Z]);
            Assert.Equal(RestColor, actual.BaseColor);
        }
    }

    /// <summary>Equal bindings in different map roles retain independent transform targets, rather than aliasing by image.</summary>
    /// <param name="mode">The transform interpolation to retain, including every cubic derivative.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public async Task EqualTextureBindingsKeepPerRoleTransformIdentity(SceneInterpolation mode)
    {
        SceneTextureLayerRole[] roles =
        [
            SceneTextureLayerRole.BaseColor, SceneTextureLayerRole.Normal,
            SceneTextureLayerRole.Occlusion, SceneTextureLayerRole.MetallicRoughness,
            SceneTextureLayerRole.Specular, SceneTextureLayerRole.Glow, SceneTextureLayerRole.SpecularColor
        ];
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.125f, -.25f), new Vector2(.5f, 2), .25f)
                { TextureCoordinateOverride = 1 }
        };
        var material = SceneMaterial.FromSource("same", new SceneMaterialSource(RestColor, false,
                SceneLightingModel.MetallicRoughness,
                roles.Select(role => Layer(role, binding)), emissiveColor: new Vector3(.1f, .2f, .3f),
                specularColor: new Vector3(.3f, .4f, .5f)),
            new SceneRenderState(
                new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                    new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false),
                new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .375)));
        var tracks = new List<ScenePropertyTrack>();
        for (var layer = 0; layer < roles.Length; layer++)
        {
            tracks.Add(Track(ScenePropertyKind.LayerOffsetU, Curve([layer - 1f], [layer + 1f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerOffsetV, Curve([.25f], [-.5f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerScaleU, Curve([1f], [-1f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerScaleV, Curve([2f], [.5f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerRotation, Curve([.25f * layer], [.25f * layer + 1], mode),
                layer: layer));
        }

        var imported =
            Read(await Encode(Document([material], [new SceneAnimation("maps", [], propertyTracks: tracks)])));
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        for (var sourceLayer = 0; sourceLayer < roles.Length; sourceLayer++)
        {
            var role = roles[sourceLayer];
            var importedLayer = Assert.Single(imported.Materials[0].Layers.Select((value, index) => (value, index)),
                pair => pair.value.Role == role).index;
            Assert.Equal(0, imported.Materials[0].Layers[importedLayer].Binding.ImageIndex);
            foreach (var track in tracks.Where(track => track.Target.LayerIndex == sourceLayer))
            {
                AssertCurve(track.Curve, Property(imported, track.Target.Kind, layer: importedLayer));
            }

            foreach (var time in new[] { .125f, .75f, 1.5f, 1.875f })
            {
                evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
                var actual = pose.GetTextureLayerTransform(0, importedLayer);
                var expected = tracks.Where(track => track.Target.LayerIndex == sourceLayer)
                    .SelectMany(track => Expected(track.Curve, time)).ToArray();
                Close(expected, [actual.Offset.X, actual.Offset.Y, actual.Scale.X, actual.Scale.Y, actual.Rotation]);
                Assert.Equal(1, actual.TextureCoordinateOverride);
            }
        }

        Assert.Equal(roles.Length * 5, imported.Animations[0].PropertyTracks.Count);
        Assert.Equal(roles.Length, roles.Select(role => Assert.Single(
            imported.Materials[0].Layers.Select((value, index) => (value, index)),
            pair => pair.value.Role == role).index).Distinct().Count());
    }

    /// <summary>Creating source-layer identities for UV animation preserves standard raster and lighting declarations.</summary>
    /// <param name="doubleSided">The original glTF face-culling policy.</param>
    /// <param name="alphaMode">The original opaque, cutout or blended coverage policy.</param>
    [Theory]
    [InlineData(false, SceneAlphaMode.Opaque)]
    [InlineData(true, SceneAlphaMode.Opaque)]
    [InlineData(false, SceneAlphaMode.Mask)]
    [InlineData(true, SceneAlphaMode.Mask)]
    [InlineData(false, SceneAlphaMode.Blend)]
    [InlineData(true, SceneAlphaMode.Blend)]
    public async Task AnimatedUvSourceRetainsRasterAndLightingFactors(bool doubleSided, SceneAlphaMode alphaMode)
    {
        var encoded = await Encode(UvDocument());
        var imported = Read(GlbImportFixture.Edit(encoded, json =>
        {
            var material = json["materials"]![0]!;
            material["doubleSided"] = doubleSided;
            material["alphaMode"] = alphaMode switch
            {
                SceneAlphaMode.Opaque => "OPAQUE", SceneAlphaMode.Mask => "MASK", SceneAlphaMode.Blend => "BLEND",
                _ => throw new ArgumentOutOfRangeException(nameof(alphaMode))
            };
            if (alphaMode == SceneAlphaMode.Mask)
            {
                material["alphaCutoff"] = .375;
            }

            var pbr = material["pbrMetallicRoughness"]!;
            pbr["metallicFactor"] = .375;
            pbr["roughnessFactor"] = .625;
            var texture = pbr["baseColorTexture"]!["index"]!.GetValue<int>();
            material["normalTexture"] = new JsonObject { ["index"] = texture, ["scale"] = .75 };
            material["occlusionTexture"] = new JsonObject { ["index"] = texture, ["strength"] = .25 };
            var extensions = material["extensions"] ??= new JsonObject();
            extensions["KHR_materials_ior"] = new JsonObject { ["ior"] = 1.75 };
            extensions["KHR_materials_specular"] = new JsonObject
            {
                ["specularFactor"] = .375, ["specularColorFactor"] = new JsonArray(.25, .5, .75)
            };
            AddExtension(json, "KHR_materials_ior");
            AddExtension(json, "KHR_materials_specular");
        }));
        var result = imported.Materials[0];
        Assert.NotNull(result.Source);
        Assert.Null(result.Source.TransmissionFactor);
        Assert.Equal(doubleSided, result.DoubleSided);
        Assert.Equal(doubleSided ? SceneCullMode.None : SceneCullMode.Back, result.RenderState!.Cull);
        Assert.Equal(SceneFaceWinding.CounterClockwise, result.RenderState.FrontFace);
        Assert.Equal(alphaMode, result.AlphaMode);
        if (alphaMode == SceneAlphaMode.Mask)
        {
            Assert.Equal(.375f, result.AlphaCutoff);
        }

        Assert.False(result.Unlit);
        Assert.Equal(SceneLightingModel.MetallicRoughness, result.LightingModel);
        Assert.Equal(RestColor, result.BaseColor);
        Assert.Equal(.375f, result.MetallicFactor);
        Assert.Equal(.625f, result.RoughnessFactor);
        Assert.Equal(.75f, result.NormalScale);
        Assert.Equal(.25f, result.OcclusionStrength);
        Assert.Equal(1.75f, result.IndexOfRefraction);
        Assert.Equal(.375f, result.SpecularFactor);
        Assert.Equal(new Vector3(.25f, .5f, .75f), result.SpecularColorFactor);
        Assert.Equal(result.MetallicFactor, result.Source.MetallicFactor);
        Assert.Equal(result.NormalScale, result.Source.NormalScale);
        Assert.Equal(result.OcclusionStrength, result.Source.OcclusionStrength);
        Assert.Equal(result.IndexOfRefraction, result.Source.IndexOfRefraction);
        var layer = Assert.Single(result.Layers.Select((value, index) => (value, index)),
            pair => pair.value.Role == SceneTextureLayerRole.BaseColor).index;
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .75f, TestContext.Current.CancellationToken);
        Close([-.25, 0],
            [pose.GetTextureLayerTransform(0, layer).Offset.X, pose.GetTextureLayerTransform(0, layer).Offset.Y]);
    }

    /// <summary>Animating a base map retains transmission factors and independently declared transmission maps.</summary>
    /// <param name="factor">The authored transmission factor, including a dormant map's zero factor.</param>
    /// <param name="hasMap">Whether the material declares a transmission texture occurrence.</param>
    [Theory]
    [InlineData(.5f, false)]
    [InlineData(0f, true)]
    [InlineData(.5f, true)]
    public async Task AnimatedBaseUvRetainsTransmission(float factor, bool hasMap)
    {
        var encoded = await Encode(UvDocument());
        var imported = Read(GlbImportFixture.Edit(encoded, json =>
        {
            var material = json["materials"]![0]!;
            var extension = new JsonObject { ["transmissionFactor"] = factor };
            if (hasMap)
            {
                extension["transmissionTexture"] = new JsonObject
                {
                    ["index"] = material["pbrMetallicRoughness"]!["baseColorTexture"]!["index"]!.GetValue<int>()
                };
            }

            (material["extensions"] ??= new JsonObject())["KHR_materials_transmission"] = extension;
            AddExtension(json, "KHR_materials_transmission");
        }));
        var material = imported.Materials[0];
        Assert.NotNull(material.Source);
        Assert.Equal(factor, material.TransmissionFactor);
        Assert.Equal(factor, material.Source.TransmissionFactor);
        if (hasMap)
        {
            var layer = Assert.Single(material.Layers, layer => layer.Role == SceneTextureLayerRole.Transmission);
            Assert.Equal(material.Texture!.Value with { Transform = null }, material.TransmissionTexture!.Value);
            Assert.Equal(material.TransmissionTexture, layer.Binding);
        }
        else
        {
            Assert.Null(material.TransmissionTexture);
            Assert.DoesNotContain(material.Layers, layer => layer.Role == SceneTextureLayerRole.Transmission);
        }

        var baseLayer = Assert.Single(material.Layers.Select((value, index) => (value, index)),
            pair => pair.value.Role == SceneTextureLayerRole.BaseColor).index;
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .75f, TestContext.Current.CancellationToken);
        Close([-.25, 0], [
            pose.GetTextureLayerTransform(0, baseLayer).Offset.X,
            pose.GetTextureLayerTransform(0, baseLayer).Offset.Y
        ]);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(material.Layers[baseLayer].Binding.Transform ?? SceneTextureTransform.Identity,
            pose.GetTextureLayerTransform(0, baseLayer));
    }

    /// <summary>
    ///     Transmission and base-map occurrences keep independent UV curves even when their image and sampler bindings
    ///     match.
    /// </summary>
    /// <param name="mode">The authored interpolation, including full cubic tangent triples.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public async Task TransmissionUvCurvesRetainIndependentOccurrencesAndRestValues(SceneInterpolation mode)
    {
        var imported = Read(await TransmissionUvFixture(mode));
        var material = imported.Materials[0];
        Assert.NotNull(material.Source);
        Assert.Equal(.375f, material.TransmissionFactor);
        Assert.Equal(.375f, material.Source.TransmissionFactor);
        Assert.Equal(material.Texture, material.TransmissionTexture);
        Assert.Null(material.NormalTexture);
        Assert.Equal(2, material.Layers.Count);
        Assert.Equal(10, imported.Animations[0].PropertyTracks.Count);
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        SceneTextureLayerRole[] roles = [SceneTextureLayerRole.BaseColor, SceneTextureLayerRole.Transmission];
        for (var sourceLayer = 0; sourceLayer < roles.Length; sourceLayer++)
        {
            var role = roles[sourceLayer];
            var layer = Assert.Single(material.Layers.Select((value, index) => (value, index)),
                pair => pair.value.Role == role).index;
            Assert.Equal(material.Texture, material.Layers[layer].Binding);
            var tracks = TransmissionUvTracks(mode).Where(track => track.Target.LayerIndex == sourceLayer).ToArray();
            foreach (var track in tracks)
            {
                AssertCurve(track.Curve, Property(imported, track.Target.Kind, layer: layer));
            }

            foreach (var time in new[] { 0, .125f, .75f, 1.5f, 1.875f, 2 })
            {
                evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
                var actual = pose.GetTextureLayerTransform(0, layer);
                Close(tracks.SelectMany(track => Expected(track.Curve, time)).ToArray(),
                    [actual.Offset.X, actual.Offset.Y, actual.Scale.X, actual.Scale.Y, actual.Rotation]);
                Assert.Equal(1, actual.TextureCoordinateOverride);
            }

            evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
            var rest = pose.GetTextureLayerTransform(0, layer);
            Close([.125, -.25, .5, 2, .25], [rest.Offset.X, rest.Offset.Y, rest.Scale.X, rest.Scale.Y, rest.Rotation]);
            Assert.Equal(1, rest.TextureCoordinateOverride);
        }
    }

    /// <summary>Supporting transmission texture animation does not accept malformed maps or pointer owners.</summary>
    /// <param name="failure">The invalid map declaration or pointer applied to an otherwise valid transmission fixture.</param>
    [Theory]
    [InlineData("missing-map")]
    [InlineData("missing-index")]
    [InlineData("invalid-index")]
    [InlineData("nonobject-map")]
    [InlineData("missing-transform-owner")]
    [InlineData("invalid-component")]
    [InlineData("invalid-width")]
    public async Task MalformedAnimatedTransmissionMapsAreRejected(string failure)
    {
        var encoded = await TransmissionUvFixture(SceneInterpolation.Linear);
        var changed = GlbImportFixture.Edit(encoded, json =>
        {
            var transmission = json["materials"]![0]!["extensions"]!["KHR_materials_transmission"]!.AsObject();
            var texture = transmission["transmissionTexture"]!.AsObject();
            var pointer = TransmissionTexturePointer + "/extensions/KHR_texture_transform/rotation";
            switch (failure)
            {
                case "missing-map": transmission.Remove("transmissionTexture"); break;
                case "missing-index": texture.Remove("index"); break;
                case "invalid-index": texture["index"] = 999; break;
                case "nonobject-map": transmission["transmissionTexture"] = 17; break;
                case "missing-transform-owner":
                    texture["extensions"]!.AsObject().Remove("KHR_texture_transform"); break;
                case "invalid-component":
                    PointerChannel(json, pointer)["target"]!["extensions"]!["KHR_animation_pointer"]!["pointer"] =
                        TransmissionTexturePointer + "/extensions/KHR_texture_transform/offset/2"; break;
                case "invalid-width":
                    var samplers = json["animations"]![0]!["samplers"]!;
                    var offset = PointerChannel(json,
                        TransmissionTexturePointer + "/extensions/KHR_texture_transform/offset");
                    samplers[PointerChannel(json, pointer)["sampler"]!.GetValue<int>()]!["output"] =
                        samplers[offset["sampler"]!.GetValue<int>()]!["output"]!.GetValue<int>();
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        });
        AssertRejected(changed);
    }

    /// <summary>Transmission factor animation remains a declared unsupported capability rather than losing its scalar channel.</summary>
    [Fact]
    public async Task TransmissionFactorAnimationRemainsExplicitlyUnsupported()
    {
        var encoded = await TransmissionUvFixture(SceneInterpolation.Linear);
        var changed = GlbImportFixture.Edit(encoded, json => PointerChannel(json,
                    TransmissionTexturePointer + "/extensions/KHR_texture_transform/rotation")["target"]!["extensions"]!
                ["KHR_animation_pointer"]!["pointer"] =
            "/materials/0/extensions/KHR_materials_transmission/transmissionFactor");
        var failure = Assert.Throws<NotSupportedException>(() => Read(changed));
        Assert.Contains("transmissionFactor", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Reconstructing a native matrix and post-transform clip keeps its associated standard property channels.</summary>
    [Fact]
    public async Task NativeMatrixAndBasisClipRetainsPropertiesAndIndependentPoses()
    {
        var alpha = new SceneCurve(1, [0, 2], [.25f, .75f]);
        var source = Document([Material(), Material()], [
            new SceneAnimation("mixed", [],
                transformTracks:
                [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 2], [2, 0, 0, 6, 0, 0])],
                durationSeconds: 2, propertyTracks: [Track(ScenePropertyKind.MaterialAlpha, alpha)])
        ]);
        var imported = Read(AddNativeMatrixAndBasis(await Encode(source)));
        var clip = Assert.Single(imported.Animations);
        Assert.Equal("mixed", clip.Name);
        Assert.Equal(2f, clip.DurationSeconds);
        var matrix = Assert.Single(clip.MatrixTracks);
        Assert.Equal(0, matrix.NodeIndex);
        Assert.Equal(SceneMatrixInterpolation.LinearClamped, matrix.Interpolation);
        Assert.Equal(new float[] { 0, 2 }, matrix.Times);
        Assert.Equal(Matrix4x4.CreateTranslation(4, 0, 0), matrix.Matrices[1]);
        Assert.Equal(1, Assert.Single(clip.TransformBases).NodeIndex);
        AssertCurve(alpha, Property(imported, ScenePropertyKind.MaterialAlpha));
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var time in new[] { .25f, .75f, 1.25f, 1.75f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var first = Vector3.Transform(Vector3.Zero, pose.WorldMatrices.Span[0]);
            var second = Vector3.Transform(Vector3.Zero, pose.WorldMatrices.Span[1]);
            Close([2 * time, 0, 0], [first.X, first.Y, first.Z]);
            Close([5 + 2 * time, 5 + time, 5], [second.X, second.Y, second.Z]);
            Close([.25 + .25 * time], [pose.GetMaterial(0).BaseColor.W]);
        }
    }

    /// <summary>Node visibility retains exact occurrence identity, STEP transition times, and clean return to rest.</summary>
    [Fact]
    public async Task VisibilityAndMaterialAnimationShareOneClipWithoutIdentityLoss()
    {
        var visibility = new SceneCurve(1, [0, .5f, 1.5f], [1, 0, 1], SceneInterpolation.Step);
        var imported = Read(await Encode(Document([Material(), Material()], [
            new SceneAnimation("combined", [], propertyTracks:
            [
                Track(ScenePropertyKind.MaterialAlpha, new SceneCurve(1, [0, 2], [.25f, .75f])),
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0), visibility)
            ])
        ])));
        Assert.Equal(imported.Nodes[0].Name, imported.Nodes[1].Name);
        AssertCurve(visibility, Property(imported, ScenePropertyKind.NodeVisibility));
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var time in new[] { 0, .499f, .5f, 1, 1.499f, 1.5f, 1.875f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            Assert.Equal(time < .5f || time >= 1.5f, pose.IsNodeVisible(0));
            Assert.True(pose.IsNodeVisible(1));
            Close([.25 + .25 * time], [pose.GetMaterial(0).BaseColor.W]);
        }

        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.True(pose.IsNodeVisible(0));
        Assert.Equal(RestColor, pose.GetMaterial(0).BaseColor);
    }

    /// <summary>An authored hidden rest state survives import and is restored after a clip temporarily makes the node visible.</summary>
    [Fact]
    public async Task HiddenRestVisibilityRemainsIndependentOfAnimatedValues()
    {
        var encoded = await Encode(Document([Material()], [
            new SceneAnimation("visibility", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, [0, 2], [1, 0], SceneInterpolation.Step))
            ])
        ]));
        var imported = Read(GlbImportFixture.Edit(encoded,
            json => json["nodes"]![0]!["extensions"]!["KHR_node_visibility"]!["visible"] = false));
        Assert.False(imported.Nodes[0].Visible);
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.False(pose.IsNodeVisible(0));
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        Assert.True(pose.IsNodeVisible(0));
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.False(pose.IsNodeVisible(0));
    }

    /// <summary>Unsupported or invalid pointer paths cannot silently disappear from an otherwise drawable animated input.</summary>
    /// <param name="targetPath">The deliberately unsupported or invalid target identity.</param>
    [Theory]
    [InlineData("/materials/0/pbrMetallicRoughness/metallicFactor")]
    [InlineData("/materials/99/pbrMetallicRoughness/baseColorFactor")]
    [InlineData("/materials/-1/pbrMetallicRoughness/baseColorFactor")]
    [InlineData("/materials/same/pbrMetallicRoughness/baseColorFactor")]
    [InlineData("materials/0/pbrMetallicRoughness/baseColorFactor")]
    [InlineData("/materials/0/pbrMetallicRoughness/baseColorFactor/0")]
    [InlineData("/nodes/0/translation")]
    public async Task InvalidPointerTargetsAreRejected(string targetPath)
    {
        var encoded = await Encode(Document([Material()], [
            new SceneAnimation("alpha", [], propertyTracks:
                [Track(ScenePropertyKind.MaterialAlpha, new SceneCurve(1, [0, 2], [.25f, .75f]))])
        ]));
        var changed = GlbImportFixture.Edit(encoded, json =>
            PointerChannel(json, ColorPointer)["target"]!["extensions"]!
                ["KHR_animation_pointer"]!["pointer"] = targetPath);
        AssertRejected(changed);
    }

    /// <summary>Channel widths, owning fields and binary visibility interpolation are validated before publishing a scene.</summary>
    /// <param name="failure">The single malformed declaration applied to otherwise valid binary storage.</param>
    [Theory]
    [InlineData("scalar-width")]
    [InlineData("color-width")]
    [InlineData("pointer-node")]
    [InlineData("pointer-path")]
    [InlineData("pointer-value")]
    [InlineData("missing-extension-owner")]
    [InlineData("duplicate-target")]
    [InlineData("visibility-linear")]
    public async Task MalformedPointerChannelsDoNotPublishPartialAnimation(string failure)
    {
        var encoded = await Encode(Document([Material()], [
            new SceneAnimation("malformed", [], propertyTracks:
            [
                Track(ScenePropertyKind.MaterialAlpha, new SceneCurve(1, [0, 2], [.25f, .75f])),
                Track(ScenePropertyKind.MaterialEmissiveStrength, new SceneCurve(1, [0, 2], [1f, 2f])),
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, [0, 2], [1f, 0f], SceneInterpolation.Step))
            ])
        ]));
        var changed = GlbImportFixture.Edit(encoded, json =>
        {
            var color = PointerChannel(json, ColorPointer);
            var strength = PointerChannel(json, StrengthPointer);
            var samplers = json["animations"]![0]!["samplers"]!;
            switch (failure)
            {
                case "scalar-width":
                    samplers[strength["sampler"]!.GetValue<int>()]!["output"] =
                        samplers[color["sampler"]!.GetValue<int>()]!["output"]!.GetValue<int>();
                    break;
                case "color-width":
                    samplers[color["sampler"]!.GetValue<int>()]!["output"] =
                        samplers[strength["sampler"]!.GetValue<int>()]!["output"]!.GetValue<int>();
                    break;
                case "pointer-node": color["target"]!["node"] = 0; break;
                case "pointer-path": color["target"]!["path"] = "translation"; break;
                case "pointer-value": color["target"]!["extensions"]!["KHR_animation_pointer"]!["pointer"] = 17; break;
                case "missing-extension-owner":
                    json["materials"]![0]!["extensions"]!.AsObject()
                        .Remove("KHR_materials_emissive_strength"); break;
                case "duplicate-target": json["animations"]![0]!["channels"]!.AsArray().Add(color.DeepClone()); break;
                case "visibility-linear":
                    samplers[PointerChannel(json, VisibilityPointer)["sampler"]!.GetValue<int>()]!["interpolation"] =
                        "LINEAR"; break;
            }
        });
        AssertRejected(changed);
    }

    /// <summary>Builds an owned curve with small nonzero derivatives so cubic import cannot pass by dropping tangent triples.</summary>
    private static SceneCurve Curve(float[] start, float[] end, SceneInterpolation mode)
    {
        if (mode != SceneInterpolation.CubicSpline)
        {
            return new SceneCurve(start.Length, [0, 2], start.Concat(end), mode);
        }

        var values = new List<float>(start.Length * 6);
        values.AddRange(Enumerable.Repeat(0f, start.Length));
        values.AddRange(start);
        values.AddRange(Enumerable.Repeat(.075f, start.Length));
        values.AddRange(Enumerable.Repeat(-.05f, start.Length));
        values.AddRange(end);
        values.AddRange(Enumerable.Repeat(0f, start.Length));
        return new SceneCurve(start.Length, [0, 2], values, mode);
    }

    /// <summary>Creates an ordinary blended PBR material with distinct rest lighting factors.</summary>
    private static SceneMaterial Material()
    {
        return new SceneMaterial("same", RestColor, alphaMode: SceneAlphaMode.Blend, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, MetallicFactor = .25f, RoughnessFactor = .75f,
            EmissiveFactor = new Vector3(.125f, .25f, .375f), EmissiveStrength = 2,
            SpecularColorFactor = new Vector3(.5f, .625f, .75f)
        };
    }

    /// <summary>Defines exact multiplicative map algebra, preserving each independently addressed role.</summary>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding)
    {
        var equation =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero, clamp: false);
        return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, equation, equation, Vector4.One,
            Vector4.One);
    }

    /// <summary>Retains an exact material and optional layer occurrence without using labels as identities.</summary>
    private static ScenePropertyTrack Track(ScenePropertyKind kind, SceneCurve curve, int material = 0, int layer = -1)
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(kind, material, layer), curve);
    }

    /// <summary>Creates one ordinary glTF-compatible source map whose horizontal offset animates independently.</summary>
    private static ModelDocument UvDocument()
    {
        var material = SceneMaterial.FromSource("UV surface", new SceneMaterialSource(RestColor, false,
                SceneLightingModel.MetallicRoughness,
                [Layer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0))]),
            new SceneRenderState(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false)));
        return Document([material], [
            new SceneAnimation("UV", [], propertyTracks:
                [Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 2], [-1, 1]), layer: 0)])
        ]);
    }

    /// <summary>
    ///     Creates a transmission-pointer input independently of the transmission writer by relocating an ordinary
    ///     normal-map occurrence.
    /// </summary>
    /// <param name="mode">The interpolation retained unchanged in the binary animation accessors.</param>
    /// <returns>An owned GLB containing equal base/transmission bindings with distinct curves.</returns>
    private static async Task<byte[]> TransmissionUvFixture(SceneInterpolation mode)
    {
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.125f, -.25f), new Vector2(.5f, 2), .25f)
                { TextureCoordinateOverride = 1 }
        };
        var material = SceneMaterial.FromSource("transmitting surface",
            new SceneMaterialSource(RestColor, false, SceneLightingModel.MetallicRoughness,
                [Layer(SceneTextureLayerRole.BaseColor, binding), Layer(SceneTextureLayerRole.Normal, binding)]),
            new SceneRenderState(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false)));
        var encoded = await Encode(Document([material],
            [new SceneAnimation("maps", [], propertyTracks: TransmissionUvTracks(mode))]));
        return GlbImportFixture.Edit(encoded, json =>
        {
            var source = json["materials"]![0]!.AsObject();
            var texture = source["normalTexture"]!.DeepClone().AsObject();
            texture.Remove("scale");
            source.Remove("normalTexture");
            (source["extensions"] ??= new JsonObject())["KHR_materials_transmission"] = new JsonObject
            {
                ["transmissionFactor"] = .375,
                ["transmissionTexture"] = texture
            };
            foreach (var channel in json["animations"]![0]!["channels"]!.AsArray())
            {
                var extension = channel!["target"]!["extensions"]!["KHR_animation_pointer"]!;
                var pointer = extension["pointer"]!.GetValue<string>();
                const string original = "/materials/0/normalTexture";
                if (pointer.StartsWith(original + "/", StringComparison.Ordinal))
                {
                    extension["pointer"] = TransmissionTexturePointer + pointer[original.Length..];
                }
            }

            AddExtension(json, "KHR_materials_transmission");
        });
    }

    /// <summary>
    ///     Defines distinct two-key curves for every transform component on two independently addressed texture
    ///     occurrences.
    /// </summary>
    /// <param name="mode">The interpolation applied to both occurrences.</param>
    /// <returns>Ten ordered scalar curves, five for each layer.</returns>
    private static IReadOnlyList<ScenePropertyTrack> TransmissionUvTracks(SceneInterpolation mode)
    {
        var tracks = new List<ScenePropertyTrack>();
        for (var layer = 0; layer < 2; layer++)
        {
            tracks.Add(Track(ScenePropertyKind.LayerOffsetU, Curve([layer - 1f], [layer + 1f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerOffsetV, Curve([layer + .25f], [layer - .5f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerScaleU, Curve([layer + 1f], [layer - 1f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerScaleV, Curve([layer + 2f], [layer + .5f], mode), layer: layer));
            tracks.Add(Track(ScenePropertyKind.LayerRotation, Curve([.25f * layer], [.25f * layer + 1], mode),
                layer: layer));
        }

        return tracks;
    }

    /// <summary>Marks a fixture's newly authored extension without duplicating existing declarations.</summary>
    private static void AddExtension(JsonObject root, string name)
    {
        var used = (root["extensionsUsed"] ??= new JsonArray()).AsArray();
        if (!used.Any(item => item!.GetValue<string>() == name))
        {
            used.Add(JsonValue.Create(name));
        }
    }

    /// <summary>Adds independently encoded matrix keys and basis metadata to an actual property-animation GLB.</summary>
    /// <remarks>Existing binary views remain untouched; one aligned MAT4 view is appended to the only BIN chunk.</remarks>
    private static byte[] AddNativeMatrixAndBasis(byte[] encoded)
    {
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(encoded.AsSpan(12));
        var originalBinaryLength = BinaryPrimitives.ReadInt32LittleEndian(encoded.AsSpan(20 + jsonLength));
        float[] first = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
        float[] last = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 4, 0, 0, 1];
        var changed = GlbImportFixture.Edit(encoded, json =>
        {
            var views = json["bufferViews"]!.AsArray();
            var outputView = views.Count;
            views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = originalBinaryLength, ["byteLength"] = 128 });
            var accessors = json["accessors"]!.AsArray();
            var outputAccessor = accessors.Count;
            accessors.Add(new JsonObject
            {
                ["bufferView"] = outputView, ["componentType"] = 5126, ["count"] = 2, ["type"] = "MAT4"
            });
            json["buffers"]![0]!["byteLength"] = originalBinaryLength + 128;
            var sampler =
                json["animations"]![0]!["samplers"]![PointerChannel(json, ColorPointer)["sampler"]!.GetValue<int>()]!;
            var matrixClip = new JsonObject
            {
                ["clip"] = 0, ["animation"] = 0, ["name"] = "mixed", ["duration"] = 2,
                ["tracks"] = new JsonArray(new JsonObject
                {
                    ["node"] = 0, ["input"] = sampler["input"]!.GetValue<int>(), ["output"] = outputAccessor,
                    ["interpolation"] = "LINEAR_CLAMPED"
                })
            };
            var basisClip = new JsonObject
            {
                ["clip"] = 0, ["animation"] = 0, ["name"] = "mixed", ["duration"] = 2,
                ["bases"] = new JsonArray(new JsonObject
                {
                    ["node"] = 1,
                    ["postTransform"] = new JsonArray(1, .5, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 3, 4, 5, 1)
                })
            };
            var extras = json["extras"] ??= new JsonObject();
            extras["multitoolMatrixAnimations"] = new JsonObject
                { ["version"] = 1, ["clips"] = new JsonArray(matrixClip) };
            extras["multitoolTransformBases"] = new JsonObject
                { ["version"] = 1, ["clips"] = new JsonArray(basisClip) };
        });
        var result = new byte[changed.Length + 128];
        changed.CopyTo(result, 0);
        var binaryHeader = 20 + BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(12));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8), result.Length);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(binaryHeader), originalBinaryLength + 128);
        var offset = changed.Length;
        foreach (var value in first.Concat(last))
        {
            BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(offset), value);
            offset += sizeof(float);
        }

        return result;
    }

    /// <summary>Creates visible, separated triangle placements with equal names and independent material ordinals.</summary>
    private static ModelDocument Document(IReadOnlyList<SceneMaterial> materials, SceneAnimation[] animations)
    {
        var meshes = new List<SceneMesh>();
        var nodes = new List<SceneNode>();
        for (var index = 0; index < materials.Count; index++)
        {
            var primitive = new ScenePrimitive("same",
                [
                    new SceneVertex(new Vector3(-.8f, -.8f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(new Vector3(.8f, -.8f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                    new SceneVertex(new Vector3(0, .8f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                ], [0, 1, 2], index,
                additionalTextureCoordinates:
                [new SceneTextureCoordinates([Vector2.Zero, Vector2.UnitX, Vector2.UnitY])]);
            meshes.Add(new SceneMesh("same", [primitive]));
            nodes.Add(new SceneNode("same",
                new SceneTrs(new Vector3(index * 2, 0, 0), Quaternion.Identity, Vector3.One), meshIndex: index));
        }

        return new ModelDocument("fixture", "imported property animation",
            [new SceneDefinition("scene", Enumerable.Range(0, nodes.Count))], nodes, meshes,
            materials, [new SceneImage("image", Png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)], animations,
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: new SceneSourceBasis(Vector3.UnitY,
                Vector3.UnitZ,
                SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored));
    }

    /// <summary>
    ///     Runs the maintained planner and writer, reading complete output before deleting the uniquely owned temporary
    ///     directory.
    /// </summary>
    private static async Task<byte[]> Encode(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-property-import-").FullName;
        try
        {
            var path = Path.Combine(directory, "animated.glb");
            Assert.Equal(ModelItemOutcome.Converted,
                (await writer.WriteAsync(new ModelWriteRequest(plan, path), token)).Outcome);
            return await File.ReadAllBytesAsync(path, token);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Reads owned source data with stable provenance through the application-facing importer.</summary>
    private static ModelDocument Read(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "property fixture", "fixture:properties",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Resolves one exact document property independently of channel order or equal source labels.</summary>
    private static SceneCurve Property(ModelDocument document, ScenePropertyKind kind, int material = 0, int layer = -1)
    {
        return Assert.Single(document.Animations[0].PropertyTracks,
            track => track.Target == new ScenePropertyTarget(kind, material, layer)).Curve;
    }

    /// <summary>Checks exact widths, key grids, interpolation and tangent storage before checking sampled poses.</summary>
    private static void AssertCurve(SceneCurve expected, SceneCurve actual)
    {
        Assert.Equal(expected.ComponentCount, actual.ComponentCount);
        Assert.Equal(expected.Interpolation, actual.Interpolation);
        Assert.Equal(expected.Times, actual.Times);
        Close(expected.Values.Select(value => (double)value).ToArray(), actual.Values.ToArray());
    }

    /// <summary>Independently samples the fixture's two-key numeric curves using the glTF interpolation equations.</summary>
    private static double[] Expected(SceneCurve curve, float seconds)
    {
        var width = curve.ComponentCount;
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var start = cubic ? width : 0;
        var end = cubic ? width * 4 : width;
        var u = Math.Clamp(seconds / 2d, 0, 1);
        if (curve.Interpolation == SceneInterpolation.Step && u < 1)
        {
            u = 0;
        }

        return Enumerable.Range(0, width).Select(component =>
        {
            var a = curve.Values[start + component];
            var b = curve.Values[end + component];
            if (!cubic)
            {
                return a * (1 - u) + b * u;
            }

            var u2 = u * u;
            var u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * a + (u3 - 2 * u2 + u) * 2 * curve.Values[width * 2 + component] +
                   (-2 * u3 + 3 * u2) * b + (u3 - u2) * 2 * curve.Values[width * 3 + component];
        }).ToArray();
    }

    /// <summary>Compares complete vectors with a small allowance for Float32 writer/importer storage.</summary>
    private static void Close(double[] expected, float[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.True(Math.Abs(expected[index] - actual[index]) <= .000005,
                $"Component {index}: expected {expected[index]}, imported {actual[index]}.");
        }
    }

    /// <summary>Finds the serialized channel by its actual pointer, without assuming exporter channel order.</summary>
    private static JsonNode PointerChannel(JsonObject json, string pointer)
    {
        return Assert.Single(json["animations"]![0]!["channels"]!.AsArray(), channel =>
            channel!["target"]!["extensions"]?["KHR_animation_pointer"]?["pointer"]?.GetValue<string>() == pointer)!;
    }

    /// <summary>Requires an explicit semantic or unsupported-capability error, rather than a silently incomplete document.</summary>
    private static void AssertRejected(byte[] bytes)
    {
        var failure = Record.Exception(() => Read(bytes));
        Assert.NotNull(failure);
        Assert.True(failure is InvalidDataException or NotSupportedException,
            $"Expected a declared import failure, received {failure.GetType().Name}: {failure.Message}");
    }
}
