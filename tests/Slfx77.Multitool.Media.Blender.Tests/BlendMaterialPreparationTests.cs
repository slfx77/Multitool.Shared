// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Prevents unresolved source material interpretation from being admitted as an opaque Blender surface.</summary>
public sealed class BlendMaterialPreparationTests
{
    private const string Code = "fixture.texture-interpretation-required";

    private const string Reason =
        "Texture selection and alpha classification require the source reader's pixel preparation.";

    /// <summary>Missing and present image content cannot cause the planner to invent a verified material alpha mode.</summary>
    /// <param name="missingImage">Whether source image bytes are explicitly absent.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PlanRejectsUnresolvedMaterialWithPresentOrMissingImage(bool missingImage)
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var document = Document(missingImage, true);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        var error = Assert.Throws<NotSupportedException>(() =>
            writer.Plan(document, environment, BlendTestWriter.Options(), TestContext.Current.CancellationToken));
        Assert.Contains(Code, error.Message, StringComparison.Ordinal);
        Assert.Contains(Reason, error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Resolution, packaging and writing reject a retained internal recipe whose document needs reader preparation.</summary>
    [Fact]
    public async Task RetainedRecipeCannotBypassRequiredPreparation()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = Assert.IsType<BlendWriterEnvironment>(await BlendTestWriter.NullEnvironmentAsync(writer));
        var options = BlendTestWriter.Options();
        var admitted = Assert.IsType<BlendWritePlan>(writer.Plan(Document(false, false), environment, options,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, admitted.Fidelity.PendingCount);
        Assert.Same(admitted.Fidelity,
            ModelBlendWriter.ResolvePlan(admitted, environment, TestContext.Current.CancellationToken));
        var retained = new BlendWritePlan(Document(false, true), environment, options, admitted.Fidelity,
            admitted.Recipe, TestContext.Current.CancellationToken);
        var error = Assert.Throws<NotSupportedException>(() =>
            ModelBlendWriter.ResolvePlan(retained, environment, TestContext.Current.CancellationToken));
        Assert.Contains(Code, error.Message, StringComparison.Ordinal);

        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(retained, Path.Combine(tree.OutputDirectory, "model.blend")),
                TestContext.Current.CancellationToken));
        Assert.Contains(Code, writeError.Message, StringComparison.Ordinal);
        var packageError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            ModelBlendWriter.WritePackageAsync(retained, Path.Combine(tree.OutputDirectory, "model.zip"),
                TestContext.Current.CancellationToken));
        Assert.Contains(Code, packageError.Message, StringComparison.Ordinal);
        var packageRequest = BlenderPackageRequest.FromPlan(retained, retained.Recipe.ImagePacking);
        var directPackageError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlenderPackageWriter.WriteAsync(packageRequest, Path.Combine(tree.OutputDirectory, "direct.zip"),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains(Code, directPackageError.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Builds a textured quad with the same source-image and material identities before and after interpretation.</summary>
    /// <param name="missingImage">Whether the source image retains a missing reason instead of bytes.</param>
    /// <param name="requiresPreparation">Whether texture selection and alpha classification are unresolved.</param>
    /// <returns>A source-form document whose preparation marker is independent of image availability.</returns>
    private static ModelDocument Document(bool missingImage, bool requiresPreparation)
    {
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert,
            [BlendTestScenes.Layer(SceneTextureLayerRole.BaseColor)],
            requiredPreparation: requiresPreparation ? new SceneMaterialPreparationRequirement(Code, Reason) : null);
        var material = SceneMaterial.FromSource("material", source);
        return BlendTestScenes.Single(BlendTestScenes.Quad(materialIndex: 0), materials: [material],
            images: [missingImage ? BlendTestScenes.MissingImage("texture") : BlendTestScenes.PngImage("texture")],
            samplers: [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }
}
