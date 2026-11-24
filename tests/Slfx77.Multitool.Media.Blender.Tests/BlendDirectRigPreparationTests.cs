// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Protects the planned direct route and its package boundary without running Blender.</summary>
public sealed class BlendDirectRigPreparationTests
{
    /// <summary>
    ///     Only an ordinary unsupported construction is restated as a refusal of the planned route; a resource
    ///     failure or a refusal awaiting process retirement propagates unchanged.
    /// </summary>
    [Fact]
    public void OnlyAnOrdinaryRefusalIsRestatedOnThePlannedRoute()
    {
        Assert.True(BlendDirectRigPreparation.IsOrdinaryRefusal(new NotSupportedException("not representable")));
        Assert.False(BlendDirectRigPreparation.IsOrdinaryRefusal(SceneBoundResourceFailure.Create("work exhausted")));
        using var pending = new MemoryStream();
        var failure = new NotSupportedException("native retirement pending");
        failure.Data[StreamingMediaProcess.RetirementDataKey] = pending;
        Assert.False(BlendDirectRigPreparation.IsOrdinaryRefusal(failure));
    }

    /// <summary>An ordinary plan is not on the direct route, so direct preparation refuses it.</summary>
    [Fact]
    public async Task OrdinaryPlanIsNotOnTheDirectRoute()
    {
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal()));
        Assert.Equal(BlendExportRoute.Ordinary, plan.Route);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.FeatureId == BlendExportRouteSelection.Feature);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            BlendDirectRigPreparation.PrepareAsync(plan, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation is authoritative before the route is even examined.</summary>
    [Fact]
    public async Task CancellationPrecedesTheRouteCheck()
    {
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal()));
        var canceled = new CancellationToken(true);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BlendDirectRigPreparation.PrepareAsync(plan, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
    }

    /// <summary>
    ///     A source the direct importer accepts is planned on the direct route, and the plan states it in one Metadata
    ///     row; a native source it does not accept is planned on the matrix-controller route and says so.
    /// </summary>
    [Fact]
    public async Task PlanningStatesTheRouteTheWriteWillTake()
    {
        using var tree = new BlendTestTree();
        var direct = Assert.IsType<BlendWritePlan>(
            await BlendTestWriter.PlanAsync(tree, BlendDirectRigDestinationFixture.Prepare().Source));
        Assert.Equal(BlendExportRoute.DirectActions, direct.Route);
        var directRow = Assert.Single(direct.Fidelity.Rows,
            static row => row.FeatureId == BlendExportRouteSelection.Feature);
        Assert.Equal((ModelFidelityOutcome.Metadata, BlendExportRouteSelection.DirectReason),
            (directRow.Outcome!.Value, directRow.ReasonCode));
        Assert.Equal(SceneElementKind.Document, directRow.Target.Kind);

        var matrix = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, UnskinnedNative()));
        Assert.Equal(BlendExportRoute.MatrixControllers, matrix.Route);
        Assert.Contains("not editable bone actions", Assert.Single(matrix.Fidelity.Rows,
            static row => row.ReasonCode == BlendExportRouteSelection.MatrixReason).Description,
            StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            BlendDirectRigPreparation.PrepareAsync(matrix, TestContext.Current.CancellationToken));
    }

    /// <summary>A measured candidate alone cannot substitute for the public writer's own direct preparation.</summary>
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
            ? new ModelFidelityRow(row.Target, row.FeatureId, ModelFidelityOutcome.Converted, "unowned",
                "Test-only unowned report.")
            : row));
        Assert.Throws<ArgumentException>(() => BlenderPackageRequest.FromPreparedPlan(plan, bare, unowned,
            TestContext.Current.CancellationToken));
    }

    /// <summary>A node report cannot complete before every original node has a destination observation.</summary>
    /// <remarks>The world bound is no longer reached by the writer; this test leaves with the type.</remarks>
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

    /// <summary>
    ///     An unskinned raw native triangle with one Granny 2 clip: native, but not a direct-rig source, having no
    ///     skin.
    /// </summary>
    internal static ModelDocument UnskinnedNative()
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0f, 1f], [0, 0, 0, 1f / 8192f, 0, 0]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var node = new SceneNode("root", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), meshIndex: 0);
        return new ModelDocument("granny2", "raw native route", [new SceneDefinition("scene", [0])], [node],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            animations: [new SceneAnimation("move", [], matrixTracks: [new SceneMatrixTrack(0, raw)],
                durationSeconds: 1)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
