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
///     whole model converts; <c>ModelGlbCoordinatedLoweringTests</c> writes such a model through the writer.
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
    ///     A scalar specular companion that normal preparation packs into the normal image's alpha keeps refusing when its
    ///     own image is missing, because omitting only one of the pair would misroute existing data.
    /// </summary>
    [Fact]
    public void PackedCompanionWithAMissingImageStillRefuses()
    {
        var multiply = Multiply();
        var redSpecular = new SceneTextureLayer(SceneTextureLayerRole.Specular, new SceneTextureBinding(2, 0),
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Red, SceneTextureChannel.Red,
                SceneTextureChannel.Red), multiply, multiply, Vector4.One, Vector4.One);
        var material = SceneMaterial.FromSource("packed", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness,
            [new SceneTextureLayer(SceneTextureLayerRole.Normal, new SceneTextureBinding(1, 0),
                SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One, Vector4.One), redSpecular]));
        var document = new ModelDocument("fixture", "packed companion", [new SceneDefinition("scene", [])], [], [],
            [material], [Resolved("heart"), Resolved("heart_n"), Unresolved("heart_s")],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);

        var plan = ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Equal("material.unresolved-companion-unavailable",
            Assert.Single(plan.Limitations, row => row.FeatureId == "material/normal-companion").ReasonCode);
        Assert.DoesNotContain(plan.Fidelity, row => row.ReasonCode == "material.unresolved-image-omitted");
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
