// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises recipe ownership and the actual writer's guarded final publication with a stubbed native process.</summary>
public sealed class ModelBlendNativeOwnershipTests
{
    private static readonly int[] Root = [0];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Values = [0, 0, 0, 1, 0, 0];
    private static readonly float[] AddedKey = [.25f];
    private static readonly byte[] BlenderBytes = "BLENDER-v500"u8.ToArray();
    private static readonly byte[] ExistingBytes = [3, 1, 4, 1, 5];

    /// <summary>FromPlan retains exact completed owners and rejects a plan rebound to another source or scale.</summary>
    [Fact]
    public void RecipeAndPackageRetainExactHierarchyOwners()
    {
        var token = TestContext.Current.CancellationToken;
        var plan = Prepare(BlendTestDocuments.UnlocatedEnvironment());
        var request = BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking);
        Assert.Same(plan.Recipe.NativeHierarchyResult, request.NativeHierarchyResult);
        Assert.Same(plan.Recipe.NativeHierarchyLayout, request.NativeHierarchyLayout);
        Assert.Same(plan.Recipe.GrannySrtPreparation, request.GrannySrtPreparation);
        Assert.Null(request.StaticArmatureBounds);
        var otherSource = BlendTestScenes.Minimal();
        var foreign = new BlendWritePlan(otherSource, plan.BlendEnvironment, plan.Options, plan.Fidelity, plan.Recipe,
            token);
        Assert.Throws<ArgumentException>(() => BlenderPackageRequest.FromPlan(foreign, plan.Recipe.ImagePacking));
        var rescaled = new BlendWritePlan(plan.Document, plan.BlendEnvironment, BlendTestWriter.Options(2),
            plan.Fidelity, plan.Recipe, token);
        Assert.Throws<ArgumentException>(() => BlenderPackageRequest.FromPlan(rescaled, plan.Recipe.ImagePacking));
        var original = plan.Recipe;
        Assert.Throws<ArgumentException>(() => new BlendRecipe(original.RootMatrix, original.RootScale,
            original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials,
            nativeHierarchyLayout: original.NativeHierarchyLayout));
        Assert.Throws<ArgumentException>(() => new BlendRecipe(original.RootMatrix, original.RootScale * 2,
            original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials,
            grannySrtPreparation: original.GrannySrtPreparation,
            nativeHierarchyLayout: original.NativeHierarchyLayout,
            nativeHierarchyResult: original.NativeHierarchyResult));
        Assert.Throws<ArgumentException>(() => new BlendRecipe(original.RootMatrix, original.RootScale,
            original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials,
            nativeHierarchyLayout: original.NativeHierarchyLayout,
            nativeHierarchyResult: original.NativeHierarchyResult));
    }

    /// <summary>The writer carries exact transform evidence through packaging, receipt resolution and final publication.</summary>
    [Fact]
    public async Task WriterPreservesCompletedReportAndPublishesCurrentRevision()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var executable = tree.CreateExecutable("stub");
        var plan = Prepare(BlendTestDocuments.LocatedEnvironment(executable));
        string? packagePath = null;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, package, staged, _) =>
            {
                packagePath = package;
                Assert.True(File.Exists(package));
                File.WriteAllBytes(staged, BlenderBytes);
                return Task.FromResult(new BlenderRunResult("", "", null));
            }
        };
        var path = Path.Combine(tree.OutputDirectory, "complete.blend");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Same(plan.Fidelity, result.Fidelity);
        Assert.Equal(BlenderBytes, await File.ReadAllBytesAsync(path, token));
        Assert.False(File.Exists(packagePath));
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(tree.OutputDirectory)));
    }

    /// <summary>
    ///     A changed candidate after packaging cannot overwrite an existing final output, including from the last
    ///     progress callback.
    /// </summary>
    /// <param name="duringProgress">Whether replacement occurs after the process returns, during its final memory observation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WriterRejectsLateRefinementBeforeFinalPublication(bool duringProgress)
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var executable = tree.CreateExecutable("stub");
        var plan = Prepare(BlendTestDocuments.LocatedEnvironment(executable), true);
        var path = Path.Combine(tree.OutputDirectory, "existing.blend");
        await File.WriteAllBytesAsync(path, ExistingBytes, token);
        string? packagePath = null;
        string? stagedPath = null;
        var changed = false;

        // <summary>Refines the captured plan with the additional Granny key and records that late candidate replacement occurred.</summary>
        void Refine()
        {
            plan.Recipe.GrannySrtPreparation.RefineGranny2(Raw(), AddedKey, token);
            changed = true;
        }

        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, package, staged, _) =>
            {
                packagePath = package;
                stagedPath = staged;
                File.WriteAllBytes(staged, BlenderBytes);
                if (!duringProgress)
                {
                    Refine();
                }

                return Task.FromResult(new BlenderRunResult("", "", new MediaProcessMemoryUsage(null, 2, 3, 4)));
            }
        };
        var progress = new BlendTestProgress(update =>
        {
            if (duringProgress && update.Phase == "blender")
            {
                Refine();
            }
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path, progress), token));
        Assert.True(changed);
        Assert.Equal(ExistingBytes, await File.ReadAllBytesAsync(path, token));
        Assert.False(File.Exists(packagePath));
        Assert.False(File.Exists(stagedPath));
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(tree.OutputDirectory)));
    }

    /// <summary>Native recipes for source skins require all static receipt identities before package construction.</summary>
    [Fact]
    public void SkinnedRecipeRequiresCompleteExactStaticOwners()
    {
        var token = TestContext.Current.CancellationToken;
        var source = BlendTestScenes.Skinned(Matrix4x4.Identity);
        var original = BlendAdmission
            .Plan(source, BlendTestDocuments.UnlocatedEnvironment(), BlendTestWriter.Options(), token).Recipe;
        var layout =
            BlendNativeHierarchyLayout.Create(source, Enumerable.Range(0, source.Nodes.Count).ToArray(), token);
        var preparation = original.GrannySrtPreparation;
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token), layout,
            preparation, 1, token);
        var hierarchy = owner.Analyze(static (_, _, _, _) => true, token);
        Assert.Throws<ArgumentException>(() => new BlendRecipe(original.RootMatrix, original.RootScale,
            original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, grannySrtPreparation: preparation,
            nativeHierarchyLayout: layout, nativeHierarchyResult: hierarchy));
        var matrices = source.Skins[0].JointNodeIndices
            .Select(static _ => SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)).ToArray();
        var receipt = BlendArmatureStaticBounds.Create(source, 0, 1, matrices, matrices, token);
        BlendArmatureStaticBounds[] receipts = [receipt];
        var recipe = new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, grannySrtPreparation: preparation,
            nativeHierarchyLayout: layout, staticArmatureBounds: receipts, nativeHierarchyResult: hierarchy);
        Assert.Same(receipt, Assert.Single(recipe.StaticArmatureBounds!));
        Assert.Null(Assert.Single(recipe.BindProjections));
        receipts[0] = BlendArmatureStaticBounds.Create(source, 0, 2, matrices, matrices, token);
        Assert.Same(receipt, Assert.Single(recipe.StaticArmatureBounds!));
        Assert.Throws<ArgumentException>(() => new BlendRecipe(original.RootMatrix, original.RootScale,
            original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, grannySrtPreparation: preparation,
            nativeHierarchyLayout: layout, staticArmatureBounds: receipts, nativeHierarchyResult: hierarchy));
    }

    /// <summary>Combines actual complete hierarchy evidence with the ordinary production plan's unchanged feature decisions.</summary>
    private static BlendWritePlan Prepare(BlendWriterEnvironment environment, bool overwrite = false)
    {
        var token = TestContext.Current.CancellationToken;
        var source = BlendTestScenes.Minimal();
        var plan = BlendAdmission.Plan(source, environment, BlendTestDocuments.Options(overwrite: overwrite), token);
        var original = plan.Recipe;
        var layout = BlendNativeHierarchyLayout.Create(source, Root, token);
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token), layout,
            original.GrannySrtPreparation, 1, token);
        var hierarchy = owner.Analyze(static (_, _, _, _) => true, token);
        var rows = plan.Fidelity.Rows.Where(static row => row.FeatureId != "transform/world-composition").ToList();
        rows.AddRange(hierarchy.MaximumAbsoluteComponentErrors.Select((error, node) => new ModelFidelityRow(
            new SceneElementRef(SceneElementKind.Node, node), "transform/world-composition",
            ModelFidelityOutcome.Approximated,
            BlendReasonCodes.NodeWorldCompositionBounded, "Complete transform-only fixture evidence.",
            new ModelFidelityBounds("output world", "matrix-component", Math.Max(1, error), error))));
        var recipe = new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, original.BindProjections,
            original.GrannySrtPreparation, layout, nativeHierarchyResult: hierarchy);
        return new BlendWritePlan(source, environment, plan.Options, new ModelFidelityReport(rows, token), recipe,
            token);
    }

    /// <summary>Creates native source ownership used only to exercise revision invalidation after package completion.</summary>
    private static BlendAnimationCurve Raw()
    {
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, Times, Values), null,
            null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var clip = new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(0, source)],
            durationSeconds: 1);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }
}
