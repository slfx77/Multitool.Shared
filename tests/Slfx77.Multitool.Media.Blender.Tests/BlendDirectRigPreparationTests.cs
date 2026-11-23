// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Protects normal writer fallback and complete native-node observations without running Blender.</summary>
public sealed class BlendDirectRigPreparationTests
{
    /// <summary>Only an ordinary unsupported candidate may fall back; a spent budget is not reset for another route.</summary>
    [Fact]
    public void OrdinaryRefusalCanFallbackButResourcesAndRetirementCannot()
    {
        Assert.True(BlendDirectRigPreparation.CanFallback(new NotSupportedException("geometry not representable")));
        Assert.False(BlendDirectRigPreparation.CanFallback(SceneBoundResourceFailure.Create("work exhausted")));
        using var pending = new MemoryStream();
        var failure = new NotSupportedException("native retirement pending");
        failure.Data[StreamingMediaProcess.RetirementDataKey] = pending;
        Assert.False(BlendDirectRigPreparation.CanFallback(failure));
    }

    /// <summary>An ordinary unskinned plan retains the existing path without executing a native prepass.</summary>
    [Fact]
    public async Task OrdinaryPlanRetainsLegacyRecipe()
    {
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal()));
        Assert.Null(await BlendDirectRigPreparation.TryPrepareAsync(plan, null, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation is authoritative even for a source that would otherwise return the ordinary path.</summary>
    [Fact]
    public async Task CancellationIsNotAnOrdinaryFallback()
    {
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal()));
        var canceled = new CancellationToken(true);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BlendDirectRigPreparation.TryPrepareAsync(plan, null, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
    }

    /// <summary>A measured candidate alone cannot substitute for the public writer's completed preparation.</summary>
    [Fact]
    public async Task BareCandidateCannotPassTheNormalPreparedPackageBoundary()
    {
        using var tree = new BlendTestTree();
        var set = BlendDirectRigDestinationFixture.Prepare();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, set.Source));
        var original = plan.Recipe;
        var bare = new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, original.BindProjections,
            original.GrannySrtPreparation, directRigs: set);
        var unowned = new ModelFidelityReport(plan.Fidelity.Rows.Select(static row => row.IsPending
            ? new ModelFidelityRow(row.Target, row.FeatureId, ModelFidelityOutcome.Converted, "unowned", "Test-only unowned report.")
            : row));
        Assert.Throws<ArgumentException>(() => BlenderPackageRequest.FromPreparedPlan(plan, bare, unowned,
            TestContext.Current.CancellationToken));
    }

    /// <summary>A node report cannot complete before all original nodes have an actual destination observation.</summary>
    [Fact]
    public void WorldObservationRequiresACompleteWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var worlds = new BlendDirectRigWorldBounds(set, token);
        Assert.Throws<InvalidOperationException>(() => worlds.Complete(token));
        var source = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(set.Source, token),
            null, 0, 0, null, SceneSourcePoseBounds.MaximumWorkItems, static _ => { }, token);
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        worlds.Include(source, [binding.EncloseRest(evaluator, token)], token);
        Assert.Equal(set.Source.Nodes.Count, worlds.Complete(token).Count);
        Assert.Throws<ArgumentException>(() => worlds.Include(source, [], token));
    }
}
