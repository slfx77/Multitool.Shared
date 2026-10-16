// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that material planning omits every ordinary binding whose image content does not exist, reporting each as
///     Dropped by name, instead of refusing the material, and that the image predicate matches the image planner.
/// </summary>
/// <remarks>
///     The gate-2 missing-companion samples reference Fallout 3 textures the game does not ship (for example
///     fxharoldheart01's HaroldsHeart.dds and HaroldsHeart_n.dds). Draw selection plans none of those images, so the
///     whole model converts; <c>ModelGlbCoordinatedLoweringTests</c> writes such a model through the writer. A packed
///     scalar companion follows the same rule (Bethesda owner ruling D-2, 2026-10-14: write with a Dropped row instead
///     of refusing): a missing companion leaves the normal map unpacked, and a missing normal map leaves the existing
///     companion without a carrier, so its binding is omitted too.
/// </remarks>
public sealed class ModelGltfUnresolvedImageTests
{
    private const string Missing = "no companion matches 'textures\\heart.dds' (lookup key 'textures\\heart.dds')";

    /// <summary>
    ///     A base color and a normal map whose alpha is the specular strength, all on missing images, are omitted with
    ///     Dropped binding and layer rows naming the image and its missing reason; no normal preparation remains, and
    ///     nothing reads tangents. Control: the old planner kept these bindings, so the omission assertions fail there.
    /// </summary>
    [Fact]
    public void MissingImagesAreOmittedWithNamedDroppedRows()
    {
        var document = Document(true, true);

        var plan = ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations.Select(row => row.Description)));
        Assert.Null(plan.PortableMaterial.Texture);
        Assert.Null(plan.PortableMaterial.NormalTexture);
        Assert.Null(plan.PortableMaterial.SpecularTexture);
        Assert.Null(plan.NormalMapPlan);
        foreach (var (key, image, name) in new[]
                 {
                     ("base-color", 0, "heart"), ("normal", 1, "heart_n"), ("specular", 1, "heart_n")
                 })
        {
            var row = Row(plan.Fidelity, "material/bindings/" + key);
            Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
            Assert.Equal("material.unresolved-image-omitted", row.ReasonCode);
            Assert.Contains("samples image " + image + " '" + name + "' (unresolved content: " + Missing + ")",
                row.Description, StringComparison.Ordinal);
        }

        foreach (var layer in new[] { 0, 1, 2 })
            Assert.Equal("material.unresolved-layer-omitted",
                Row(plan.Fidelity, "material/source/layers/" + layer).ReasonCode);
        Assert.False(ModelGltfMaterials.ReadsTangents(document, 0));
    }

    /// <summary>
    ///     Only the missing image's bindings are omitted: with a resolved base and a missing normal map, the base binding
    ///     and its projected layer row stay, and the normal and specular bindings are dropped. Control: with every image
    ///     resolved nothing is dropped.
    /// </summary>
    [Fact]
    public void OnlyBindingsOfMissingImagesAreOmitted()
    {
        var token = TestContext.Current.CancellationToken;
        var partial = ModelGltfMaterials.Plan(Document(false, true), 0, token);
        var complete = ModelGltfMaterials.Plan(Document(false, false), 0, token);

        Assert.True(partial.IsSupported, string.Join(" ", partial.Limitations.Select(row => row.Description)));
        Assert.Equal(new SceneTextureBinding(0, 0), partial.PortableMaterial.Texture);
        Assert.Equal("material.layer-projected", Row(partial.Fidelity, "material/source/layers/0").ReasonCode);
        Assert.Null(partial.PortableMaterial.NormalTexture);
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(partial.Fidelity, "material/bindings/normal").Outcome);
        Assert.DoesNotContain(partial.Fidelity, row => row.FeatureId == "material/bindings/base-color");

        Assert.DoesNotContain(complete.Fidelity, row => row.ReasonCode == "material.unresolved-image-omitted");
        Assert.Equal(new SceneTextureBinding(1, 0), complete.PortableMaterial.NormalTexture);
        Assert.NotNull(complete.NormalMapPlan);
    }

    /// <summary>
    ///     A scalar specular companion whose own image is missing is omitted with Dropped binding and layer rows, and the
    ///     normal map is written alone, without packing. Control: with the companion resolved the same material packs it
    ///     (the normal-map plan carries image 2 and the layer is routed), so the omission assertions cannot pass on a
    ///     material that never packed; the former refusal fails the support assertion.
    /// </summary>
    [Fact]
    public void PackedCompanionWithAMissingImageIsDroppedAndTheNormalMapStays()
    {
        var token = TestContext.Current.CancellationToken;
        var document = PackedDocument(false, true);

        var plan = ModelGltfMaterials.Plan(document, 0, token);
        var packed = ModelGltfMaterials.Plan(PackedDocument(false, false), 0, token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations.Select(row => row.Description)));
        Assert.Equal(new SceneTextureBinding(1, 0), plan.PortableMaterial.NormalTexture);
        Assert.Null(plan.PortableMaterial.SpecularTexture);
        Assert.Null(Assert.IsType<ModelGltfNormalMapPlan>(plan.NormalMapPlan).Specular);
        var binding = Row(plan.Fidelity, "material/bindings/specular");
        Assert.Equal(ModelFidelityOutcome.Dropped, binding.Outcome);
        Assert.Equal("material.unresolved-image-omitted", binding.ReasonCode);
        Assert.Contains("samples image 2 'heart_s' (unresolved content: " + Missing + ")", binding.Description,
            StringComparison.Ordinal);
        var layer = Row(plan.Fidelity, "material/source/layers/1");
        Assert.Equal(ModelFidelityOutcome.Dropped, layer.Outcome);
        Assert.Equal("material.unresolved-layer-omitted", layer.ReasonCode);
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId == "normal-map/specular-alpha");
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId == "material/bindings/normal");
        Assert.True(ModelGltfMaterials.ReadsTangents(document, 0));

        Assert.Equal(new SceneTextureBinding(2, 0),
            Assert.IsType<ModelGltfNormalMapPlan>(packed.NormalMapPlan).Specular);
        Assert.Equal("material.scalar-channel-routed", Row(packed.Fidelity, "material/source/layers/1").ReasonCode);
        Assert.DoesNotContain(packed.Fidelity, row => row.FeatureId == "material/bindings/specular");
    }

    /// <summary>
    ///     A scalar specular companion whose normal image is missing has no carrier: glTF's specular texture reads alpha
    ///     and only normal preparation routes the declared red channel there. The normal binding is Dropped as unresolved
    ///     and the existing companion's binding as carrier-unresolved, naming both images; neither is kept. Control: the
    ///     near miss of binding the companion directly would keep a specular texture on image 2, which the null assertion
    ///     rejects, and the former refusal fails the support assertion.
    /// </summary>
    [Fact]
    public void PackedCompanionWithAMissingNormalImageIsDroppedWithItsCarrier()
    {
        var document = PackedDocument(true, false);

        var plan = ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations.Select(row => row.Description)));
        Assert.Null(plan.PortableMaterial.NormalTexture);
        Assert.Null(plan.PortableMaterial.SpecularTexture);
        Assert.Null(plan.NormalMapPlan);
        Assert.Equal("material.unresolved-image-omitted", Row(plan.Fidelity, "material/bindings/normal").ReasonCode);
        var companion = Row(plan.Fidelity, "material/bindings/specular");
        Assert.Equal(ModelFidelityOutcome.Dropped, companion.Outcome);
        Assert.Equal("material.companion-carrier-unresolved", companion.ReasonCode);
        Assert.Contains("samples image 2 'heart_s' (original SHA-256 ", companion.Description, StringComparison.Ordinal);
        Assert.Contains("normal image 1 'heart_n' (unresolved content: " + Missing + ")", companion.Description,
            StringComparison.Ordinal);
        Assert.Equal("material.unresolved-layer-omitted", Row(plan.Fidelity, "material/source/layers/0").ReasonCode);
        var layer = Row(plan.Fidelity, "material/source/layers/1");
        Assert.Equal(ModelFidelityOutcome.Dropped, layer.Outcome);
        Assert.Equal("material.companion-layer-omitted", layer.ReasonCode);
        Assert.Contains("samples image 2 'heart_s' ", layer.Description, StringComparison.Ordinal);
        Assert.False(ModelGltfMaterials.ReadsTangents(document, 0));
    }

    /// <summary>
    ///     The predicate the material planner uses recognizes exactly the images the image planner refuses as unresolved:
    ///     a missing original, but not present original bytes, legacy PNG content or a derived image.
    /// </summary>
    [Fact]
    public void UnresolvedPredicateMatchesTheImagePlanner()
    {
        var token = TestContext.Current.CancellationToken;
        var missing = Unresolved("heart");
        var derived = new SceneImage("derived", new SceneImageSource("dds", new SceneTextureDescriptor(), null,
            derivation: new SceneImageDerivation("fixture-recipe", [0], reason: "produced"),
            origin: SceneImageOrigin.Derived, missingReason: "no original"));

        Assert.True(ModelGltfImages.IsUnresolved(missing));
        var plan = ModelGltfImages.Plan(missing, 0, token);
        Assert.False(plan.IsSupported);
        Assert.StartsWith("Image content is unresolved: " + Missing, plan.Description, StringComparison.Ordinal);
        Assert.False(ModelGltfImages.IsUnresolved(Resolved("present")));
        Assert.False(ModelGltfImages.IsUnresolved(new SceneImage("legacy", new byte[] { 1 })));
        Assert.False(ModelGltfImages.IsUnresolved(derived));
        Assert.DoesNotContain("unresolved", ModelGltfImages.Plan(derived, 0, token).Description,
            StringComparison.Ordinal);
        Assert.Equal("'heart' (unresolved content: " + Missing + ")", ModelGltfImages.Identity(missing));
    }

    /// <summary>
    ///     Creates a lit source material whose normal map (layer 0, image 1) packs the red channel of a separate scalar
    ///     specular companion (layer 1, image 2), the shape of a red-channel specular map beside a two-channel normal map.
    /// </summary>
    /// <param name="missingNormal">Whether the normal image's content is missing.</param>
    /// <param name="missingCompanion">Whether the companion image's content is missing.</param>
    /// <returns>A document with the material and three images; image 0 is not sampled.</returns>
    private static ModelDocument PackedDocument(bool missingNormal, bool missingCompanion)
    {
        var multiply = Multiply();
        var redSpecular = new SceneTextureLayer(SceneTextureLayerRole.Specular, new SceneTextureBinding(2, 0),
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Red, SceneTextureChannel.Red,
                SceneTextureChannel.Red), multiply, multiply, Vector4.One, Vector4.One);
        var material = SceneMaterial.FromSource("packed", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness,
            [new SceneTextureLayer(SceneTextureLayerRole.Normal, new SceneTextureBinding(1, 0),
                SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One, Vector4.One), redSpecular]));
        return new ModelDocument("fixture", "packed companion", [new SceneDefinition("scene", [])], [], [],
            [material], [Resolved("heart"), missingNormal ? Unresolved("heart_n") : Resolved("heart_n"),
                missingCompanion ? Unresolved("heart_s") : Resolved("heart_s")],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>Creates a lit source material with a base color, a normal map and its alpha specular on two images.</summary>
    /// <param name="missingBase">Whether the base image's content is missing.</param>
    /// <param name="missingNormal">Whether the normal image's content is missing.</param>
    /// <returns>A document with one material and the two images.</returns>
    private static ModelDocument Document(bool missingBase, bool missingNormal)
    {
        var multiply = Multiply();
        SceneTextureLayer[] layers =
        [
            new(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0), SceneTextureSwizzle.Identity,
                multiply, multiply, Vector4.One, Vector4.One),
            new(SceneTextureLayerRole.Normal, new SceneTextureBinding(1, 0), SceneTextureSwizzle.Identity, multiply,
                multiply, Vector4.One, Vector4.One),
            new(SceneTextureLayerRole.Specular, new SceneTextureBinding(1, 0), SceneTextureSwizzle.Identity, multiply,
                multiply, Vector4.One, Vector4.One)
        ];
        var material = SceneMaterial.FromSource("heart",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness, layers,
                normalGreen: new SceneNormalGreenConvention(SceneNormalGreen.Up, SceneValueProvenance.Authored)));
        var baseImage = missingBase ? Unresolved("heart") : Resolved("heart");
        var normalImage = missingNormal ? Unresolved("heart_n") : Resolved("heart_n");
        return new ModelDocument("fixture", "unresolved images", [new SceneDefinition("scene", [])], [], [],
            [material], [baseImage, normalImage], [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>Creates a source-referenced image whose content does not exist.</summary>
    /// <param name="name">The image label.</param>
    /// <returns>An unresolved image with the BMT-style missing reason.</returns>
    private static SceneImage Unresolved(string name)
    {
        return new SceneImage(name, new SceneImageSource("dds", new SceneTextureDescriptor(), null,
            origin: SceneImageOrigin.SourceReference, missingReason: Missing));
    }

    /// <summary>Creates a source-referenced image with present original bytes.</summary>
    /// <param name="name">The image label.</param>
    /// <returns>A resolved image; its bytes are never decoded by material planning.</returns>
    private static SceneImage Resolved(string name)
    {
        return new SceneImage(name, new SceneImageSource("dds", new SceneTextureDescriptor(),
            new SceneImagePayload("dds", new byte[] { 1, 2 }), origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>Creates the sampled-channel multiplication every projectable layer uses.</summary>
    /// <returns>Source channel times accumulator.</returns>
    private static SceneBlendEquation Multiply()
    {
        return new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
            SceneBlendTerm.Zero);
    }

    /// <summary>Selects one material-0 feature row, failing on omission or duplication.</summary>
    /// <param name="rows">The planned rows.</param>
    /// <param name="feature">The exact feature identifier.</param>
    /// <returns>The unique row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.Target == new SceneElementRef(SceneElementKind.Material, 0) &&
                                          row.FeatureId == feature);
    }
}
