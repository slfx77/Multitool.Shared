// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;
using AlphaMode = SharpGLTF.Schema2.AlphaMode;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks, through the public writer registry and an actual GLB file, the three lowerings that need the writer's
///     coordinated call sites: unread tangents omitted, non-opacity vertex alpha written as one, and missing images
///     omitted instead of refusing the model, a packed scalar companion's missing normal image included.
/// </summary>
/// <remarks>
///     Each test fails without its call-site change. Without the admission edits the writer refuses the model; without
///     the lowering edit the tangent model throws while writing and the grass model is written with its wind weight as
///     COLOR_0 alpha, which the assertions reject; without the draw-selection edit the missing images refuse the model
///     and the orphaned companion image is planned although nothing samples it.
/// </remarks>
public sealed class ModelGlbCoordinatedLoweringTests : IDisposable
{
    private const string Prefix = "mt-model-glb-coordinated-";
    private const string Missing = "no companion matches 'textures\\heart.dds' (lookup key 'textures\\heart.dds')";
    private static readonly SceneElementRef Primitive0 = new(SceneElementKind.Primitive, 0, 0);
    private static readonly SceneElementRef Material0 = new(SceneElementKind.Material, 0);
    private static readonly byte[] Rgba = [200, 100, 50, 0, 10, 20, 30, 31, 255, 128, 64, 255];
    private readonly string _directory = Directory.CreateTempSubdirectory(Prefix).FullName;

    /// <summary>Removes only this test's unique output directory after validating its temporary-root boundary.</summary>
    [SuppressMessage("Sonar", "S3877", Justification = "Recursive cleanup must reject an invalid ownership boundary before changing files.")]
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith(Prefix, StringComparison.Ordinal))
            throw new InvalidOperationException("Refusing to remove a directory outside this test's ownership.");
        Directory.Delete(resolved, true);
    }

    /// <summary>
    ///     A referenced zero tangent under a material without a normal texture is written without TANGENT and without
    ///     morph TANGENT deltas, with Dropped rows. Control: the same primitive under a normal-mapped material is still
    ///     refused.
    /// </summary>
    [Fact]
    public async Task UnreadZeroTangentsAreOmittedFromTheWrittenGlb()
    {
        var source = Document(new SceneMaterial("surface", Vector4.One, unlit: false), TangentPrimitive());

        var (_, result, graph) = await WriteAsync(source, "tangents");

        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.DoesNotContain("TANGENT", output.VertexAccessors.Keys);
        Assert.DoesNotContain("TANGENT", output.GetMorphTargetAccessors(0).Keys);
        Assert.Equal(source.Meshes[0].Primitives[0].MorphTargets[0].PositionDeltas,
            output.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array());
        var tangents = Row(result.Fidelity.Rows, Primitive0, "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Dropped, tangents.Outcome);
        Assert.Equal("geometry.unread-tangents-omitted", tangents.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(result.Fidelity.Rows,
            new SceneElementRef(SceneElementKind.MorphTarget, 0, 0, 0), "geometry/morph-tangent-deltas").Outcome);

        var normalMapped = Document(new SceneMaterial("mapped", Vector4.One, unlit: false)
                { NormalTexture = new SceneTextureBinding(0, 0) }, TangentPrimitive(),
            [new SceneImage("normal", Png())]);
        var refused = await PlanAsync(normalMapped);
        Assert.False(refused.IsSupported);
        Assert.Contains(refused.Limitations, limitation => limitation.StartsWith(
            "Referenced zero tangent directions", StringComparison.Ordinal));
    }

    /// <summary>
    ///     An alpha-tested material whose vertex alpha is a non-opacity weight is written as MASK with COLOR_0 alpha one,
    ///     the ordinary RGB, and a Dropped vertex-alpha row. Control: the same document whose vertex alpha is opacity keeps
    ///     the stored alpha and gets no such row.
    /// </summary>
    [Fact]
    public async Task NonOpacityVertexAlphaIsWrittenAsOne()
    {
        var (_, result, graph) = await WriteAsync(Document(GrassMaterial(false), ColorPrimitive()), "grass");

        var material = Assert.Single(graph.LogicalMaterials);
        Assert.Equal(AlphaMode.MASK, material.Alpha);
        var colors = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives).GetVertexAccessor("COLOR_0")
            .AsVector4Array();
        Assert.Equal(3, colors.Count);
        for (var vertex = 0; vertex < 3; vertex++)
        {
            Assert.Equal(1f, colors[vertex].W);
            Assert.Equal(new Vector3(Rgba[vertex * 4] / 255f, Rgba[vertex * 4 + 1] / 255f, Rgba[vertex * 4 + 2] / 255f),
                new Vector3(colors[vertex].X, colors[vertex].Y, colors[vertex].Z));
        }

        var alpha = Row(result.Fidelity.Rows, Primitive0, ModelGltfPrimitives.VertexAlphaFeatureId);
        Assert.Equal(ModelFidelityOutcome.Dropped, alpha.Outcome);
        Assert.Equal("colors.non-opacity-alpha-omitted", alpha.ReasonCode);
        Assert.Equal("material.vertex-color-rgb-modulation",
            Row(result.Fidelity.Rows, Material0, "render-state/vertex-color-use").ReasonCode);

        var (_, opacityResult, opacityGraph) =
            await WriteAsync(Document(GrassMaterial(true), ColorPrimitive()), "opacity");
        var opacityColors = Assert.Single(Assert.Single(opacityGraph.LogicalMeshes).Primitives)
            .GetVertexAccessor("COLOR_0").AsVector4Array();
        Assert.Equal(0f, opacityColors[0].W);
        Assert.Equal(Rgba[7] / 255f, opacityColors[1].W);
        Assert.DoesNotContain(opacityResult.Fidelity.Rows,
            row => row.FeatureId == ModelGltfPrimitives.VertexAlphaFeatureId);
    }

    /// <summary>
    ///     A material whose base color, normal and specular images do not exist is written untextured, with every
    ///     omitted binding and both images reported as Dropped by name. Control: a resolved base image beside the missing
    ///     normal map is still written and sampled.
    /// </summary>
    [Fact]
    public async Task MissingImagesAreOmittedFromTheWrittenGlb()
    {
        var images = new[] { Unresolved("heart"), Unresolved("heart_n") };
        var (_, result, graph) = await WriteAsync(Document(HeartMaterial(), TrianglePrimitive(), images), "heart");

        Assert.Empty(graph.LogicalImages);
        Assert.Empty(graph.LogicalTextures);
        foreach (var key in new[] { "base-color", "normal", "specular" })
        {
            var row = Row(result.Fidelity.Rows, Material0, "material/bindings/" + key);
            Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
            Assert.Equal("material.unresolved-image-omitted", row.ReasonCode);
            Assert.Contains(Missing, row.Description, StringComparison.Ordinal);
        }

        foreach (var image in new[] { 0, 1 })
        {
            var row = Row(result.Fidelity.Rows, new SceneElementRef(SceneElementKind.Image, image), "draw/image");
            Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
            Assert.Equal("draw.image-unresolved", row.ReasonCode);
        }

        var partial = new[] { new SceneImage("heart", Png()), Unresolved("heart_n") };
        var (partialPlan, partialResult, partialGraph) =
            await WriteAsync(Document(HeartMaterial(), TrianglePrimitive(), partial), "partial");
        Assert.Equal([0], partialPlan.Draw.UsedImageIndices);
        Assert.Single(partialGraph.LogicalImages);
        Assert.NotNull(Assert.Single(partialGraph.LogicalMaterials).FindChannel("BaseColor")?.Texture);
        Assert.Equal(ModelFidelityOutcome.Dropped,
            Row(partialResult.Fidelity.Rows, Material0, "material/bindings/normal").Outcome);
        Assert.DoesNotContain(partialResult.Fidelity.Rows, row => row.FeatureId == "material/bindings/base-color");
    }

    /// <summary>
    ///     A material whose normal map would carry a scalar companion's red channel in its alpha, with the normal image
    ///     missing, is written with its base color only: the existing companion image is neither planned nor embedded,
    ///     its binding is Dropped as carrier-unresolved and its image as unsampled. Control: with the normal image
    ///     resolved, draw selection plans all three images, so the plan assertion cannot pass on a material that never
    ///     packs.
    /// </summary>
    [Fact]
    public async Task PackedCompanionWithoutItsNormalImageIsWrittenWithDroppedRows()
    {
        var images = new[] { new SceneImage("heart", Png()), Unresolved("heart_n"), new SceneImage("heart_s", Png()) };
        var (plan, result, graph) =
            await WriteAsync(Document(PackedMaterial(), TrianglePrimitive(), images), "orphaned-companion");

        Assert.Equal([0], plan.Draw.UsedImageIndices);
        Assert.Single(graph.LogicalImages);
        Assert.Single(graph.LogicalTextures);
        Assert.NotNull(Assert.Single(graph.LogicalMaterials).FindChannel("BaseColor")?.Texture);
        Assert.Equal("material.unresolved-image-omitted",
            Row(result.Fidelity.Rows, Material0, "material/bindings/normal").ReasonCode);
        var companion = Row(result.Fidelity.Rows, Material0, "material/bindings/specular");
        Assert.Equal(ModelFidelityOutcome.Dropped, companion.Outcome);
        Assert.Equal("material.companion-carrier-unresolved", companion.ReasonCode);
        Assert.Contains(Missing, companion.Description, StringComparison.Ordinal);
        Assert.Equal("draw.image-unresolved",
            Row(result.Fidelity.Rows, new SceneElementRef(SceneElementKind.Image, 1), "draw/image").ReasonCode);
        var unsampled = Row(result.Fidelity.Rows, new SceneElementRef(SceneElementKind.Image, 2), "draw/image");
        Assert.Equal(ModelFidelityOutcome.Dropped, unsampled.Outcome);
        Assert.Equal("draw.image-unsampled", unsampled.ReasonCode);

        var resolved = new[]
        {
            new SceneImage("heart", Png()), new SceneImage("heart_n", Png()), new SceneImage("heart_s", Png())
        };
        var control = await PlanAsync(Document(PackedMaterial(), TrianglePrimitive(), resolved));
        Assert.Equal([0, 1, 2], control.Draw.UsedImageIndices);
    }

    /// <summary>
    ///     An orphaned scalar binding is omitted without suppressing the same image used by a retained base-color
    ///     binding. The written GLB keeps that image verbatim, and the fidelity row describes only the omitted use.
    /// </summary>
    [Fact]
    public async Task OrphanedCompanionImageUsedByBaseColorIsRetained()
    {
        var companionPng = Png();
        var images = new[]
        {
            new SceneImage("unused", Png()), Unresolved("heart_n"), new SceneImage("heart_s", companionPng)
        };
        var (plan, result, graph) =
            await WriteAsync(Document(PackedMaterial(2), TrianglePrimitive(), images), "shared-orphaned-companion");

        Assert.Equal([2], plan.Draw.UsedImageIndices);
        var image = Assert.Single(graph.LogicalImages);
        Assert.Equal(companionPng, image.Content.Content.ToArray());
        Assert.Single(graph.LogicalTextures);
        var material = Assert.Single(graph.LogicalMaterials);
        var color = material.FindChannel("BaseColor")!.Value;
        Assert.NotNull(color.Texture);
        Assert.Same(image, color.Texture!.PrimaryImage);
        Assert.Null(material.FindChannel("SpecularFactor")?.Texture);
        var companion = Row(result.Fidelity.Rows, Material0, "material/bindings/specular");
        Assert.Equal(ModelFidelityOutcome.Dropped, companion.Outcome);
        Assert.Equal("material.companion-carrier-unresolved", companion.ReasonCode);
        Assert.DoesNotContain("the companion image is not embedded", companion.Description, StringComparison.Ordinal);
        Assert.Contains("Other retained bindings may still embed the companion image", companion.Description,
            StringComparison.Ordinal);
        Assert.DoesNotContain(result.Fidelity.Rows, row => row.FeatureId == "material/bindings/base-color");
        Assert.DoesNotContain(result.Fidelity.Rows, row =>
            row.Target == new SceneElementRef(SceneElementKind.Image, 2) && row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>Plans the source through the public writer registry without asserting support.</summary>
    /// <param name="source">The source document.</param>
    /// <returns>The writer's plan, supported or not.</returns>
    private static async Task<ModelGlbPlan> PlanAsync(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        return Assert.IsType<ModelGlbPlan>(registry.Plan(source, environment, options, token));
    }

    /// <summary>Writes a real GLB through the public writer registry and reloads it with SharpGLTF validation.</summary>
    /// <param name="source">The source document, which must be admitted.</param>
    /// <param name="name">The output file stem inside this test's directory.</param>
    /// <returns>The admitted plan, the completed evidence and the reloaded graph.</returns>
    private async Task<(ModelGlbPlan Plan, ModelWriteResult Result, ModelRoot Graph)> WriteAsync(ModelDocument source,
        string name)
    {
        var token = TestContext.Current.CancellationToken;
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        var plan = Assert.IsType<ModelGlbPlan>(registry.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var output = Path.Combine(_directory, name + ".glb");
        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        return (plan, result, ModelRoot.Load(output));
    }

    /// <summary>Creates the alpha-tested lit grass material with the given vertex-alpha meaning.</summary>
    /// <param name="alphaIsOpacity">Whether vertex alpha affects opacity.</param>
    /// <returns>A source-form material whose portable fields follow Core's shared derivation.</returns>
    private static SceneMaterial GrassMaterial(bool alphaIsOpacity)
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return SceneMaterial.FromSource("grass",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness),
            new SceneRenderState(new SceneBlendState(replace, replace, false),
                new SceneAlphaTest(SceneCompareFunction.Greater, 92 / 255d, 92),
                vertexColorUse: new SceneVertexColorUse(SceneVertexColorSource.AmbientDiffuse,
                    SceneVertexLightingMode.EmissiveAmbientDiffuse, Vector4.One, alphaIsOpacity)));
    }

    /// <summary>Creates a lit source material whose base color, normal map and alpha specular use images 0 and 1.</summary>
    /// <returns>A source-form material with three projectable layers.</returns>
    private static SceneMaterial HeartMaterial()
    {
        var multiply =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero);
        SceneTextureLayer[] layers =
        [
            new(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0), SceneTextureSwizzle.Identity,
                multiply, multiply, Vector4.One, Vector4.One),
            new(SceneTextureLayerRole.Normal, new SceneTextureBinding(1, 0), SceneTextureSwizzle.Identity, multiply,
                multiply, Vector4.One, Vector4.One),
            new(SceneTextureLayerRole.Specular, new SceneTextureBinding(1, 0), SceneTextureSwizzle.Identity, multiply,
                multiply, Vector4.One, Vector4.One)
        ];
        return SceneMaterial.FromSource("heart",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness, layers));
    }

    /// <summary>
    ///     Creates a lit source material with a selectable base-color image and a normal map on image 1 that packs
    ///     the red channel of a scalar specular companion on image 2.
    /// </summary>
    /// <param name="baseImageIndex">The base-color image, optionally shared with the scalar companion.</param>
    /// <returns>A source-form material whose specular layer selects red as its alpha.</returns>
    private static SceneMaterial PackedMaterial(int baseImageIndex = 0)
    {
        var multiply =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero);
        var red = new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Red, SceneTextureChannel.Red,
            SceneTextureChannel.Red);
        SceneTextureLayer[] layers =
        [
            new(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(baseImageIndex, 0), SceneTextureSwizzle.Identity,
                multiply, multiply, Vector4.One, Vector4.One),
            new(SceneTextureLayerRole.Normal, new SceneTextureBinding(1, 0), SceneTextureSwizzle.Identity, multiply,
                multiply, Vector4.One, Vector4.One),
            new(SceneTextureLayerRole.Specular, new SceneTextureBinding(2, 0), red, multiply, multiply, Vector4.One,
                Vector4.One)
        ];
        return SceneMaterial.FromSource("packed",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness, layers));
    }

    /// <summary>Creates a source-referenced image whose content does not exist.</summary>
    /// <param name="name">The image label.</param>
    /// <returns>An unresolved image with the reader's missing reason.</returns>
    private static SceneImage Unresolved(string name)
    {
        return new SceneImage(name, new SceneImageSource("dds", new SceneTextureDescriptor(), null,
            origin: SceneImageOrigin.SourceReference, missingReason: Missing));
    }

    /// <summary>Encodes one opaque pixel as a valid PNG.</summary>
    /// <returns>The PNG bytes.</returns>
    private static byte[] Png()
    {
        return PngExporter.Encode(new DecodedImage(1, 1, new byte[] { 128, 128, 255, 255 }),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a triangle whose second, referenced vertex has a zero tangent, with one relative morph target.</summary>
    /// <returns>A primitive using material 0 whose tangent basis glTF cannot store.</returns>
    private static ScenePrimitive TangentPrimitive()
    {
        var morph = new SceneMorphTarget("lift", [new Vector3(0, 0, .5f), Vector3.Zero, new Vector3(0, 0, .25f)],
            tangentDeltas: [new Vector3(0, .25f, 0), Vector3.Zero, Vector3.Zero]);
        return new ScenePrimitive("tangents", Vertices(), [0, 1, 2], 0, morphTargets: [morph],
            tangents: new SceneTangents([new Vector4(1, 0, 0, 1), new Vector4(0, 0, 0, 1),
                new Vector4(1, 0, 0, -1)]));
    }

    /// <summary>Creates a triangle whose primary color stream is linear normalized RGBA with wind-weight alpha.</summary>
    /// <returns>A primitive using material 0 with an explicitly selected primary color stream.</returns>
    private static ScenePrimitive ColorPrimitive()
    {
        var stream = new SceneAttributeStream("colors", "fixture.vertex-color", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3, Rgba, true, SceneColorSpace.Linear,
            SceneValueProvenance.Authored);
        return new ScenePrimitive("grass", Vertices(), [0, 1, 2], 0)
        {
            Attributes = [stream],
            PrimaryColorAttributeIndex = 0
        };
    }

    /// <summary>Creates a plain triangle using material 0.</summary>
    /// <returns>A primitive with unit normals and white legacy colors.</returns>
    private static ScenePrimitive TrianglePrimitive()
    {
        return new ScenePrimitive("triangle", Vertices(), [0, 1, 2], 0);
    }

    /// <summary>Creates three vertices with unit normals and distinct UVs.</summary>
    /// <returns>A caller-owned vertex array.</returns>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Creates a drawn document in explicit meter units and glTF basis so coordinate conversion is neutral.</summary>
    /// <param name="material">The only material.</param>
    /// <param name="primitive">The only drawn primitive.</param>
    /// <param name="images">The image domain, empty when omitted.</param>
    /// <returns>An owned source document with one sampler when images are present.</returns>
    private static ModelDocument Document(SceneMaterial material, ScenePrimitive primitive,
        SceneImage[]? images = null)
    {
        return new ModelDocument("fixture", "coordinated lowering", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material], images ?? [],
            images is null ? [] : [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Selects one feature row of one exact element, failing on omission or duplication.</summary>
    /// <param name="rows">The completed rows.</param>
    /// <param name="target">The exact element.</param>
    /// <param name="feature">The exact feature identifier.</param>
    /// <returns>The unique row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, SceneElementRef target, string feature)
    {
        return Assert.Single(rows, row => row.Target == target && row.FeatureId == feature);
    }
}
