// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises complete clearcoat writing, resource collection, composition and existing property animation.</summary>
public sealed class ClearcoatGlbRoundtripTests
{
    /// <summary>Neither production planning nor direct construction may invent the basis of a coat-only normal map.</summary>
    /// <param name="vertexNormals">Whether the primitive emits NORMAL, with TANGENT omitted in the complementary case.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CoatOnlyNormalMapRequiresBothNormalAndTangent(bool vertexNormals)
    {
        var token = TestContext.Current.CancellationToken;
        var source = BasisDocument(vertexNormals, !vertexNormals, false);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows,
            value => value.ReasonCode == "material.clearcoat-normal-basis-unsupported");
        Assert.Equal(new SceneElementRef(SceneElementKind.Primitive, 0, 0), row.Target);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Throws<InvalidDataException>(() => ModelGltfPrimitives.Apply(source, source.Meshes[0].Primitives[0],
            row.Target, 1, false, null, token));
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, token));
    }

    /// <summary>A resolved base normal map permits the existing basis-generation path for both export entry points.</summary>
    [Fact]
    public async Task BaseNormalMapAllowsClearcoatWithoutAuthoredBasis()
    {
        var source = BasisDocument(false, false, true);
        var direct = ClearcoatGlbImportTests.Read(GlbImportFixture.Encode(source));
        ClearcoatGlbImportTests.AssertAppearance(source, 0, direct, 0);
        var planned = ClearcoatGlbImportTests.Read(await Encode(source));
        ClearcoatGlbImportTests.AssertAppearance(source, 0, planned, 0);
        Assert.NotNull(planned.Materials[0].NormalTexture);
        Assert.NotNull(planned.Materials[0].ClearcoatNormalTexture);
    }

    /// <summary>An invalid unused mesh does not block the production writer's selected valid draw or leak into its output.</summary>
    [Fact]
    public async Task ClearcoatBasisAdmissionDoesNotInspectUnselectedMeshes()
    {
        var selected = BasisDocument(true, true, false);
        var unused = BasisDocument(true, false, false);
        var source = new ModelDocument("fixture", "selected coat basis", selected.Scenes, selected.Nodes,
            [selected.Meshes[0], unused.Meshes[0]], selected.Materials, selected.Images, selected.Samplers);
        var restored = ClearcoatGlbImportTests.Read(await Encode(source));
        Assert.Single(restored.Meshes);
        Assert.NotNull(restored.Meshes[0].Primitives[0].Tangents);
        ClearcoatGlbImportTests.AssertAppearance(selected, 0, restored, 0);
    }

    /// <summary>A coat-only normal map consumes the authored tangent basis, so invalid tangents cannot be discarded.</summary>
    [Fact]
    public void CoatNormalMapPreventsUnreadTangentOmission()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = ClearcoatGlbImportTests.Document(new SceneMaterial("coat normal", Vector4.One, unlit: false)
        {
            ClearcoatFactor = .5f,
            ClearcoatNormalTexture = new SceneTextureBinding(0, 0)
        });
        var original = fixture.Meshes[0].Primitives[0];
        var primitive = new ScenePrimitive("invalid consumed tangent", original.Vertices, original.Indices, 0,
            tangents: new SceneTangents([new Vector4(1, 0, 0, 1), new Vector4(0, 0, 0, 1), new Vector4(1, 0, 0, 1)]));
        var document = new ModelDocument("fixture", "coat tangent reader", fixture.Scenes, fixture.Nodes,
            [new SceneMesh("mesh", [primitive])], fixture.Materials, fixture.Images, fixture.Samplers);
        var target = new SceneElementRef(SceneElementKind.Primitive, 0, 0);

        Assert.Null(document.Materials[0].NormalTexture);
        var plan = ModelGltfPrimitives.PlanDetailed(document, primitive, target, 1, false, null, token);
        Assert.False(plan.IsSupported);
        Assert.Equal("geometry.tangent-basis-unsupported",
            Assert.Single(plan.Fidelity, row => row.Target == target && row.FeatureId == "geometry/tangents")
                .ReasonCode);
        Assert.DoesNotContain(plan.Fidelity, row => row.ReasonCode == "geometry.unread-tangents-omitted");
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfPrimitives.Apply(document, primitive, target, 1, false, null, token));
    }

    /// <summary>An inactive scale that glTF cannot encode is reported rather than silently discarded.</summary>
    [Fact]
    public async Task UnboundNormalScaleIsExplicitlyUnsupported()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ClearcoatGlbImportTests.Document(new SceneMaterial("unbound scale", Vector4.One, unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness, ClearcoatNormalScale = .5f });
        Assert.Throws<NotSupportedException>(() => GlbImportFixture.Encode(source));
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "material.clearcoat-normal-scale-unbound");
    }

    /// <summary>
    ///     Real encoded material fields and repeated import preserve all six values and four independent resource
    ///     identities.
    /// </summary>
    [Fact]
    public void AllClearcoatValuesAndResourcesSurviveRepeatedRoundtrip()
    {
        var source = ClearcoatGlbImportTests.Document(ClearcoatGlbImportTests.CoatedMaterial());
        var bytes = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Contains(ClearcoatGlbImportTests.Extension, graph.ExtensionsUsed);
        Assert.Equal(4, graph.LogicalImages.Count);
        Assert.Equal(4, graph.LogicalTextureSamplers.Count);
        var material = JsonNode.Parse(graph.GetJsonPreview())!["materials"]![0]!;
        var coat = material["extensions"]![ClearcoatGlbImportTests.Extension]!;
        Assert.Equal(.625f, coat["clearcoatFactor"]!.GetValue<float>());
        Assert.Equal(.375f, coat["clearcoatRoughnessFactor"]!.GetValue<float>());
        Assert.Equal(-2f, coat["clearcoatNormalTexture"]!["scale"]!.GetValue<float>());
        Assert.Equal(17, coat["clearcoatTexture"]!["texCoord"]!.GetValue<int>());
        Assert.Equal(0,
            coat["clearcoatTexture"]!["extensions"]!["KHR_texture_transform"]!["texCoord"]!.GetValue<int>());
        Assert.Equal(1, coat["clearcoatRoughnessTexture"]!["texCoord"]!.GetValue<int>());
        Assert.Equal(1,
            coat["clearcoatNormalTexture"]!["extensions"]!["KHR_texture_transform"]!["texCoord"]!.GetValue<int>());
        Assert.Null(material["normalTexture"]);

        var restored = ClearcoatGlbImportTests.Read(bytes);
        Array.Fill(bytes, (byte)0);
        ClearcoatGlbImportTests.AssertAppearance(source, 0, restored, 0);
        var second = ClearcoatGlbImportTests.Read(GlbImportFixture.Encode(restored));
        ClearcoatGlbImportTests.AssertAppearance(source, 0, second, 0);
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices, second.Meshes[0].Primitives[0].Vertices);
        Assert.Equal(source.Meshes[0].Primitives[0].Indices, second.Meshes[0].Primitives[0].Indices);
        Assert.Equal(source.Meshes[0].Primitives[0].Tangents!.Values, second.Meshes[0].Primitives[0].Tangents!.Values);
    }

    /// <summary>The production planner collects coat-only images after composition and retains repeated source placements.</summary>
    [Fact]
    public async Task ComposedSourceMaterialCollectsAllClearcoatImages()
    {
        var token = TestContext.Current.CancellationToken;
        var leading = ClearcoatGlbImportTests.Document(ClearcoatGlbImportTests.OrdinaryMaterial());
        var coated = ClearcoatGlbImportTests.Document(SourceMaterial());
        var composition = ModelSceneComposer.Compose("coated placements",
        [
            new ModelScenePlacement("leading", leading, Matrix4x4.Identity),
            new ModelScenePlacement("first", coated, Matrix4x4.CreateTranslation(2, 0, 0)),
            new ModelScenePlacement("second", coated, Matrix4x4.CreateTranslation(4, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        var placement = composition.Placements[1];
        Assert.Equal(placement.MaterialOffset, composition.Placements[2].MaterialOffset);
        var restored = ClearcoatGlbImportTests.Read(await Encode(composition.Document));
        var materialIndex = Assert.Single(restored.Materials.Select((value, index) => (value, index)),
            item => item.value.Name == "coated source").index;
        ClearcoatGlbImportTests.AssertAppearance(composition.Document, placement.MaterialOffset, restored,
            materialIndex);
        var material = restored.Materials[materialIndex];
        Assert.Equal(3, new[]
        {
            material.ClearcoatTexture!.Value.ImageIndex,
            material.ClearcoatRoughnessTexture!.Value.ImageIndex, material.ClearcoatNormalTexture!.Value.ImageIndex
        }.Distinct().Count());
        var evaluator = new ScenePoseEvaluator(restored, token);
        var pose = evaluator.CreateWorkspace(restored.DefaultSceneIndex, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(3, pose.Instances.Count);
    }

    /// <summary>
    ///     Existing base-map motion and new coat-map motion retain every static clearcoat factor and other map
    ///     occurrence.
    /// </summary>
    /// <param name="animateCoat">Whether the moving occurrence is coat roughness rather than the existing base-color map.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TextureAnimationRetainsStaticClearcoatAndIndependentRoles(bool animateCoat)
    {
        var token = TestContext.Current.CancellationToken;
        var role = animateCoat ? SceneTextureLayerRole.ClearcoatRoughness : SceneTextureLayerRole.BaseColor;
        var sourceMaterial = SourceMaterial();
        var sourceLayer = Assert.Single(sourceMaterial.Layers.Select((value, index) => (value, index)),
            item => item.value.Role == role).index;
        var curve = new SceneCurve(1, [0, 2], [.125f, .625f]);
        var animation = new SceneAnimation("map rotation", [], propertyTracks:
            [new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerRotation, 0, sourceLayer), curve)]);
        var source = ClearcoatGlbImportTests.Document(sourceMaterial, animation);
        var bytes = await Encode(source);
        var root = JsonNode.Parse(ModelRoot.ParseGLB(bytes).GetJsonPreview())!;
        var channel = Assert.Single(root["animations"]![0]!["channels"]!.AsArray())!;
        var prefix = animateCoat
            ? "/materials/0/extensions/KHR_materials_clearcoat/clearcoatRoughnessTexture"
            : "/materials/0/pbrMetallicRoughness/baseColorTexture";
        Assert.Equal(prefix + "/extensions/KHR_texture_transform/rotation",
            channel["target"]!["extensions"]!["KHR_animation_pointer"]!["pointer"]!.GetValue<string>());

        var restored = ClearcoatGlbImportTests.Read(bytes);
        ClearcoatGlbImportTests.AssertAppearance(source, 0, restored, 0);
        var actual = restored.Materials[0];
        Assert.NotNull(actual.Source);
        Assert.Equal(.625f, actual.Source.ClearcoatFactor);
        Assert.Equal(.375f, actual.Source.ClearcoatRoughnessFactor);
        Assert.Equal(-2f, actual.Source.ClearcoatNormalScale);
        Assert.Equal(4, actual.Layers.Count);
        var target = Assert.Single(actual.Layers.Select((value, index) => (value, index)),
            item => item.value.Role == role).index;
        var importedTrack = Assert.Single(restored.Animations[0].PropertyTracks);
        Assert.Equal(new ScenePropertyTarget(ScenePropertyKind.LayerRotation, 0, target), importedTrack.Target);
        Assert.Equal(curve.Times, importedTrack.Curve.Times);
        Assert.Equal(curve.Values, importedTrack.Curve.Values);
        var evaluator = new ScenePoseEvaluator(restored, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(.375f, pose.GetTextureLayerTransform(0, target).Rotation);
        for (var index = 0; index < actual.Layers.Count; index++)
        {
            if (index != target)
            {
                Assert.Equal(actual.Layers[index].Binding.Transform ?? SceneTextureTransform.Identity,
                    pose.GetTextureLayerTransform(0, index));
            }
        }

        var second = ClearcoatGlbImportTests.Read(await Encode(restored));
        ClearcoatGlbImportTests.AssertAppearance(source, 0, second, 0);
        Assert.Equal(curve.Values, Assert.Single(second.Animations[0].PropertyTracks).Curve.Values);
    }

    /// <summary>Texture-transform support does not silently admit a new clearcoat scalar-animation contract.</summary>
    [Fact]
    public async Task ClearcoatScalarAnimationRemainsExplicitlyUnsupported()
    {
        var material = SourceMaterial();
        var clip = new SceneAnimation("scalar refusal", [], propertyTracks:
        [
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerRotation, 0, 0),
                new SceneCurve(1, [0, 1], [.25f, .75f]))
        ]);
        var bytes = await Encode(ClearcoatGlbImportTests.Document(material, clip));
        bytes = GlbImportFixture.Edit(bytes, root =>
            root["animations"]![0]!["channels"]![0]!["target"]!["extensions"]!["KHR_animation_pointer"]!["pointer"] =
                "/materials/0/extensions/KHR_materials_clearcoat/clearcoatFactor");
        Assert.Throws<NotSupportedException>(() => ClearcoatGlbImportTests.Read(bytes));
    }

    /// <summary>Retains the complete portable fixture through exact multiplicative source layers for ordinary writer lowering.</summary>
    /// <returns>A source-derived clearcoat material with explicit opaque raster behavior.</returns>
    private static SceneMaterial SourceMaterial()
    {
        var material = ClearcoatGlbImportTests.CoatedMaterial();
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: false);
        var layers = new[]
        {
            Layer(SceneTextureLayerRole.BaseColor, material.Texture!.Value),
            Layer(SceneTextureLayerRole.Clearcoat, material.ClearcoatTexture!.Value),
            Layer(SceneTextureLayerRole.ClearcoatRoughness, material.ClearcoatRoughnessTexture!.Value),
            Layer(SceneTextureLayerRole.ClearcoatNormal, material.ClearcoatNormalTexture!.Value)
        };
        return SceneMaterial.FromSource("coated source", new SceneMaterialSource(material.BaseColor, false,
                SceneLightingModel.MetallicRoughness, layers, roughnessFactor: material.RoughnessFactor,
                clearcoatFactor: material.ClearcoatFactor, clearcoatRoughnessFactor: material.ClearcoatRoughnessFactor,
                clearcoatNormalScale: material.ClearcoatNormalScale),
            new SceneRenderState(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                    new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false),
                cull: SceneCullMode.Back, frontFace: SceneFaceWinding.CounterClockwise));

        // <summary>Builds a source texture layer with identity swizzling, unit factors and the captured unclamped multiplicative equations.</summary>
        // <param name="role">The material channel assigned to this layer.</param>
        // <param name="binding">The original texture occurrence retained by the layer.</param>
        // <returns>A layer for ordinary writer lowering of the clearcoat fixture.</returns>
        SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding)
        {
            return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One,
                Vector4.One);
        }
    }

    /// <summary>Changes only explicit normal and tangent availability on the existing complete clearcoat fixture.</summary>
    /// <param name="vertexNormals">Whether the primitive emits vertex normals rather than flat shading.</param>
    /// <param name="tangents">Whether the primitive retains its authored tangent domain.</param>
    /// <param name="baseNormal">Whether a resolved base normal map independently supplies the permitted generation path.</param>
    /// <returns>A complete source with exactly one selected lit primitive.</returns>
    private static ModelDocument BasisDocument(bool vertexNormals, bool tangents, bool baseNormal)
    {
        var fixture = ClearcoatGlbImportTests.Document(new SceneMaterial("coat basis", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatFactor = .5f,
            ClearcoatNormalTexture = new SceneTextureBinding(1, 1),
            NormalTexture = baseNormal ? new SceneTextureBinding(0, 0) : null
        });
        var original = fixture.Meshes[0].Primitives[0];
        var primitive = new ScenePrimitive("coat basis", original.Vertices, original.Indices, 0,
            tangents: tangents ? original.Tangents : null,
            normalMode: vertexNormals ? SceneNormalMode.Vertex : SceneNormalMode.Flat);
        return new ModelDocument("fixture", "coat basis", fixture.Scenes, fixture.Nodes,
            [new SceneMesh("mesh", [primitive])], fixture.Materials, fixture.Images, fixture.Samplers);
    }

    /// <summary>Runs the actual planner and writer and reads complete output before retiring its uniquely owned directory.</summary>
    /// <param name="source">The exact composed or animated source document.</param>
    /// <returns>The actual GLB bytes produced by the normal application writer.</returns>
    private static async Task<byte[]> Encode(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-clearcoat-roundtrip-").FullName;
        try
        {
            var path = Path.Combine(directory, "coated.glb");
            Assert.Equal(ModelItemOutcome.Converted,
                (await writer.WriteAsync(new ModelWriteRequest(plan, path), token)).Outcome);
            return await File.ReadAllBytesAsync(path, token);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
