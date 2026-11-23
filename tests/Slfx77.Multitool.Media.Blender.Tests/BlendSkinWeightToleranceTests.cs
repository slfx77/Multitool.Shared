// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Admits animated skins whose Float32 weights sum to one only within storage tolerance, reporting Blender's
///     armature normalization as a bounded relative position change instead of hiding or refusing it.
/// </summary>
public sealed class BlendSkinWeightToleranceTests
{
    private const string Refusal =
        "Animated Blender weights must sum exactly to one; source weights are never silently normalized.";

    /// <summary>Sums one Float32 step either side of one are admitted, written unchanged, and reported as Approximated.</summary>
    [Fact]
    public async Task Float32SumsWithinToleranceAdmitWithARelativePositionRow()
    {
        // Vertex 1 sums to 1 - 2^-24 and vertex 2 to 1 + 2^-24; vertex 0 sums to exactly one.
        float[] weights = [.75f, .25f, .25f, MathF.BitDecrement(.75f), .5f, MathF.BitIncrement(.5f)];
        var source = BlendQuaternionSkinAnimationTests.SkinDocument(SceneSkinBindMode.InverseBind, weights: weights);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/weightNormalization");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.WeightsArmatureNormalized);
        var step = Math.Pow(2, -24);
        Assert.NotNull(row.Bounds);
        Assert.Equal("ratio", row.Bounds.Unit);
        // The larger relative change is at s = 1 - 2^-24: |1 - 1/s| = 2^-24 / (1 - 2^-24).
        Assert.Equal(step / (1 - step), row.Bounds.ObservedError);
        Assert.Equal(Math.Pow(2, -12) / (1 - Math.Pow(2, -12)), row.Bounds.MaximumError);
        Assert.Contains("of 2 vertices", row.Description, StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        Assert.Equal([0, 1],
            package.Root.GetProperty("animations").EnumerateArray()
                .Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        Assert.Equal(weights, package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights")));
        Assert.Equal(weights, source.Meshes[0].Primitives[0].SkinInfluences!.Weights);
    }

    /// <summary>The allowance scales with the positive lanes: a 2^-16 deviation passes over two lanes and fails over one.</summary>
    /// <param name="twoLanes">Whether the deviation is spread over two positive lanes rather than carried by one.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AllowanceCountsPositiveLanes(bool twoLanes)
    {
        // Both sums are 1 - 2^-16 exactly: twice 1/2 - 2^-17, or one lane of 1 - 2^-16.
        var half = .5f - 1f / 131_072;
        float[] weights = twoLanes ? [.75f, .25f, half, half, .5f, .5f] : [.75f, .25f, 1 - 1f / 65_536, 0, .5f, .5f];
        var source = BlendQuaternionSkinAnimationTests.SkinDocument(SceneSkinBindMode.InverseBind, weights: weights);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var clip = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()),
            row => row.FeatureId == "clip");
        if (twoLanes)
        {
            BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves);
            var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/weightNormalization");
            Assert.Equal(Math.Pow(2, -16) / (1 - Math.Pow(2, -16)), row.Bounds!.ObservedError);
            return;
        }

        BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
        Assert.Contains(Refusal, clip.Description, StringComparison.Ordinal);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Primitive(), "skin/weightNormalization"));
    }

    /// <summary>
    ///     A deliberate partial skin (a vertex weighted 0.5 in total) keeps the existing refusal text and writes no
    ///     action.
    /// </summary>
    [Fact]
    public async Task PartialWeightsStillRefuse()
    {
        var source = BlendQuaternionSkinAnimationTests.SkinDocument(SceneSkinBindMode.InverseBind,
            weights: [.75f, .25f, .25f, .25f, .5f, .5f]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        foreach (var index in new[] { 0, 1 })
        {
            var clip = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(index)),
                row => row.FeatureId == "clip");
            BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
            Assert.Contains(Refusal, clip.Description, StringComparison.Ordinal);
        }

        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Primitive(), "skin/weightNormalization"));
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.False(package.Root.TryGetProperty("animations", out var clips) && clips.GetArrayLength() != 0);
    }

    /// <summary>Control: sums of exactly one are admitted as before, with no normalization row.</summary>
    [Fact]
    public async Task ExactSumsAreUnchanged()
    {
        var source = BlendQuaternionSkinAnimationTests.SkinDocument(SceneSkinBindMode.InverseBind);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Primitive(), "skin/weightNormalization"));
    }

    /// <summary>The allowance is 64 Float32 ulps of 1.0 per positive lane, capped at 32 lanes (2^-12).</summary>
    [Fact]
    public void AllowanceIsSixtyFourUlpsPerPositiveLaneUpToTwoToTheMinusTwelve()
    {
        var ulp = (double)(MathF.BitIncrement(1f) - 1f);
        Assert.Equal(0d, BlendAnimationSkinAdmission.WeightSumTolerance(0));
        Assert.Equal(64 * ulp, BlendAnimationSkinAdmission.WeightSumTolerance(1));
        Assert.Equal(4 * 64 * ulp, BlendAnimationSkinAdmission.WeightSumTolerance(4));
        Assert.Equal(Math.Pow(2, -12), BlendAnimationSkinAdmission.WeightSumTolerance(32));
        Assert.Equal(Math.Pow(2, -12), BlendAnimationSkinAdmission.WeightSumTolerance(65_536));
        Assert.Equal(Math.Pow(2, -12), BlendAnimationSkinAdmission.MaximumWeightSumDeviation);
        Assert.True(BlendAnimationSkinAdmission.MaximumWeightSumDeviation < .5);
    }
}
