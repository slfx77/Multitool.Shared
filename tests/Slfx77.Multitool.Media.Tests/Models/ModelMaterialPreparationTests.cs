// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Prevents unresolved reader interpretation from becoming an ordinary GLB alpha or texture decision.</summary>
public sealed class ModelMaterialPreparationTests
{
    private const string Code = "fixture.texture-interpretation-required";

    private const string Reason =
        "Texture selection and alpha classification require the source reader's pixel preparation.";

    /// <summary>
    ///     Both document and direct material planning reject the requirement before inspecting present or missing image
    ///     pixels.
    /// </summary>
    /// <param name="missingImage">Whether the source image has an explicit missing reason instead of encoded bytes.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PlanRejectsUnresolvedMaterialWithPresentOrMissingImage(bool missingImage)
    {
        var document = Document(missingImage, true);
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);

        var error = Assert.Throws<NotSupportedException>(() =>
            writer.Plan(document, environment, new ModelConvertOptions(), TestContext.Current.CancellationToken));
        Assert.Contains(Code, error.Message, StringComparison.Ordinal);
        Assert.Contains(Reason, error.Message, StringComparison.Ordinal);
        var materialError = Assert.Throws<NotSupportedException>(() =>
            ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken));
        Assert.Contains(Code, materialError.Message, StringComparison.Ordinal);
    }

    /// <summary>Resolution and writing recheck the document even when a retained internal recipe claims it was admitted.</summary>
    [Fact]
    public async Task RetainedRecipeCannotBypassRequiredPreparation()
    {
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var options = new ModelConvertOptions();
        var admitted = Assert.IsType<ModelGlbPlan>(writer.Plan(Document(false, false, true), environment, options,
            TestContext.Current.CancellationToken));
        Assert.True(admitted.IsSupported, string.Join(" ", admitted.Limitations));
        var retained = new ModelGlbPlan(Document(false, true, true), (ModelGlbEnvironment)environment, options,
            admitted.Coordinates, admitted.Layers, admitted.Draw,
            admitted.Materials.ToDictionary(pair => pair.Key, pair => pair.Value),
            admitted.Images.ToDictionary(pair => pair.Key, pair => pair.Value), admitted.AffineNodes,
            admitted.Fidelity, admitted.Limitations, TestContext.Current.CancellationToken);
        var resolveError = Assert.Throws<NotSupportedException>(() =>
            ModelGlbWriter.ResolvePlan(retained, environment, TestContext.Current.CancellationToken));
        Assert.Contains(Code, resolveError.Message, StringComparison.Ordinal);

        var directory = Path.Combine(Path.GetTempPath(), "mt-unprepared-glb-" + Guid.NewGuid().ToString("N"));
        var output = Path.Combine(directory, "model.glb");
        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(retained, output), TestContext.Current.CancellationToken));
        Assert.Contains(Code, writeError.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(directory));
    }

    /// <summary>Builds one source-textured triangle with a retained encoded image, without invoking an image decoder.</summary>
    /// <param name="missingImage">Whether the retained source image is explicitly absent.</param>
    /// <param name="requiresPreparation">Whether source texture choice and alpha interpretation are still pending.</param>
    /// <param name="validImage">Whether the image is the valid one-pixel PNG used by the writer publication fixtures.</param>
    /// <returns>An owned, structurally valid document with the same indexed resources in both states.</returns>
    private static ModelDocument Document(bool missingImage, bool requiresPreparation, bool validImage = false)
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity, equation, equation, Vector4.One, Vector4.One);
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, [layer],
            requiredPreparation: requiresPreparation ? new SceneMaterialPreparationRequirement(Code, Reason) : null);
        var material = SceneMaterial.FromSource("material", source);
        var image = validImage
            ? new SceneImage("texture", Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg=="))
            : new SceneImage("texture", new SceneImageSource("fixture-encoded", new SceneTextureDescriptor(1, 1),
                missingImage ? null : new SceneImagePayload("fixture-encoded", [1, 2, 3]),
                missingReason: missingImage ? "The source texture is absent." : null));
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("fixture", "pending material", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
            [material], [image], [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
