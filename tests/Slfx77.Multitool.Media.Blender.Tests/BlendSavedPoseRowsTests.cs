// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks the rows a sampled matrix-controller write packages before Blender runs and the rows its measurement
///     publishes, on a small unskinned raw native triangle, without starting Blender.
/// </summary>
public sealed class BlendSavedPoseRowsTests
{
    /// <summary>
    ///     Before sampling, the clip position row and the world row of the node that carries the mesh are pending the
    ///     sample with the fixed position limit and no observation; the rest position, normal, amplitude and
    ///     zero-normal rows are not measured, so they are Metadata without bounds; nothing is pending and no
    ///     geometry row is Degraded except the one pending its sample.
    /// </summary>
    [Fact]
    public async Task MatrixRouteRowsArePendingTheSampleOrUnmeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var (plan, preparation) = await PrepareAsync(token);
        var report = preparation.ResolveFidelity(token);

        Assert.Equal(0, report.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Select(static row => (row.Target, row.FeatureId)),
            report.Rows.Select(static row => (row.Target, row.FeatureId)));
        var clip = Row(report, BlendSavedPoseRows.PositionFeature, SceneElementKind.Animation, 0);
        Assert.Equal((ModelFidelityOutcome.Degraded, "native-geometry-position-sample-pending"),
            (clip.Outcome!.Value, clip.ReasonCode));
        Assert.Null(clip.Bounds!.ObservedError);
        Assert.Equal(BlendFidelityBounds.PositionMaximumMeters, clip.Bounds.MaximumError);
        (string Feature, SceneElementKind Kind, int? Index, string Reason)[] unmeasured =
        [
            (BlendSavedPoseRows.PositionFeature, SceneElementKind.Document, null,
                "native-geometry-rest-position-unmeasured"),
            (BlendSavedPoseRows.NormalFeature, SceneElementKind.Document, null, "native-geometry-normal-unmeasured"),
            (BlendSavedPoseRows.NormalFeature, SceneElementKind.Animation, 0, "native-geometry-normal-unmeasured"),
            (BlendSavedPoseRows.AmplitudeFeature, SceneElementKind.Animation, 0,
                "native-geometry-normal-amplitude-unmeasured"),
            (BlendSavedPoseRows.ZeroFeature, SceneElementKind.Animation, 0, "native-geometry-zero-normals-unmeasured")
        ];
        foreach (var (feature, kind, index, reason) in unmeasured)
        {
            var row = Row(report, feature, kind, index);
            Assert.Equal((ModelFidelityOutcome.Metadata, reason), (row.Outcome!.Value, row.ReasonCode));
            Assert.Null(row.Bounds);
            Assert.StartsWith("Not measured: ", row.Description, StringComparison.Ordinal);
            Assert.Contains("Nothing here is known to be wrong", row.Description, StringComparison.Ordinal);
        }

        Assert.Equal("native-world-composition-sample-pending",
            Row(report, BlendSavedPoseRows.WorldFeature, SceneElementKind.Node, 0).ReasonCode);
        Assert.DoesNotContain(report.Rows, static row => row.Outcome == ModelFidelityOutcome.Approximated &&
                                                         row.FeatureId.StartsWith("geometry/native-",
                                                             StringComparison.Ordinal));
        Assert.Same(clip, Assert.Single(report.Rows, static row => row.Outcome == ModelFidelityOutcome.Degraded &&
                                                                   row.FeatureId.StartsWith("geometry/native-",
                                                                       StringComparison.Ordinal)));
        preparation.Require(report, token);
        var substituted = new ModelFidelityReport(report.Rows.Select(row => ReferenceEquals(row, clip)
            ? new ModelFidelityRow(row.Target, row.FeatureId, ModelFidelityOutcome.Approximated,
                "native-geometry-position-bounded", "Proof evidence.", BlendFidelityBounds.Position(1, 0))
            : row), token);
        Assert.Throws<ArgumentException>(() => preparation.Require(substituted, token));
    }

    /// <summary>
    ///     Within the limit, the measured clip row becomes Approximated with the measured distance and the pending
    ///     world row states the file's worst distance; every identity and every other row is kept.
    /// </summary>
    [Fact]
    public async Task MeasurementWithinTheLimitPublishesApproximatedRows()
    {
        var token = TestContext.Current.CancellationToken;
        var (plan, preparation) = await PrepareAsync(token);
        var report = preparation.ResolveFidelity(token);
        var check = BlendSavedPoseAcceptance.CreateForMatrixControllers(plan.Document, plan.Options.Scale,
            plan.Recipe.GrannySrtPreparation, token);
        Assert.Equal(BlendExportRoute.MatrixControllers, check.Route);
        Assert.Equal(BlendSavedPoseRequest.MatrixRouteName, check.Request.RouteName);

        var measured = BlendSavedPoseStub.Measured(check, .0001f).Resolve(report, token);

        Assert.Equal(report.Rows.Select(static row => (row.Target, row.FeatureId)),
            measured.Rows.Select(static row => (row.Target, row.FeatureId)));
        var clip = Row(measured, BlendSavedPoseRows.PositionFeature, SceneElementKind.Animation, 0);
        Assert.Equal((ModelFidelityOutcome.Approximated, "native-geometry-position-sampled"),
            (clip.Outcome!.Value, clip.ReasonCode));
        Assert.InRange(clip.Bounds!.ObservedError!.Value, .000099, .000101);
        var world = Row(measured, BlendSavedPoseRows.WorldFeature, SceneElementKind.Node, 0);
        Assert.Equal((ModelFidelityOutcome.Approximated, "native-world-composition-sampled"),
            (world.Outcome!.Value, world.ReasonCode));
        Assert.Equal(Row(report, BlendSavedPoseRows.NormalFeature, SceneElementKind.Animation, 0),
            Row(measured, BlendSavedPoseRows.NormalFeature, SceneElementKind.Animation, 0));
    }

    /// <summary>Beyond the limit, the clip and world rows become Degraded with the measured distance.</summary>
    [Fact]
    public async Task MeasurementBeyondTheLimitPublishesDegradedRows()
    {
        var token = TestContext.Current.CancellationToken;
        var (plan, preparation) = await PrepareAsync(token);
        var check = BlendSavedPoseAcceptance.CreateForMatrixControllers(plan.Document, plan.Options.Scale,
            plan.Recipe.GrannySrtPreparation, token);
        var measurement = BlendSavedPoseStub.Measured(check, .001f);

        var measured = measurement.Resolve(preparation.ResolveFidelity(token), token);

        var clip = Row(measured, BlendSavedPoseRows.PositionFeature, SceneElementKind.Animation, 0);
        Assert.Equal((ModelFidelityOutcome.Degraded, "native-geometry-saved-position-exceeded"),
            (clip.Outcome!.Value, clip.ReasonCode));
        Assert.False(clip.Bounds!.IsWithinLimit);
        Assert.Equal("native-world-composition-saved-position-exceeded",
            Row(measured, BlendSavedPoseRows.WorldFeature, SceneElementKind.Node, 0).ReasonCode);
        Assert.Contains("1 of 1 clip(s) exceed the limit", measurement.Degradation, StringComparison.Ordinal);
    }

    /// <summary>The matrix schedule holds the source knots, the native keys and 32 steps between keys.</summary>
    [Fact]
    public async Task MatrixScheduleCoversEveryKeyAndTheStepsBetween()
    {
        var token = TestContext.Current.CancellationToken;
        var (plan, _) = await PrepareAsync(token);
        var request = BlendSavedPoseRequest.FromMatrixControllers(plan.Document, plan.Recipe.GrannySrtPreparation,
            token);
        var times = Assert.Single(request.Clips).Times;
        Assert.Equal(0f, times[0]);
        Assert.Equal(1f, times[^1]);
        Assert.Contains(.5f, times);
        Assert.True(times.Length >= 33);
    }

    /// <summary>
    ///     Only a weighted joint and its ancestors, or an unskinned mesh node and its ancestors, place compared
    ///     vertices; an unweighted joint and a skinned mesh carrier do not.
    /// </summary>
    [Fact]
    public void PlacingNodesFollowWeightedJointsAndUnskinnedMeshes()
    {
        SceneNode[] nodes =
        [
            new("root", Matrix4x4.Identity, children: [1, 2]),
            new("weighted", Matrix4x4.Identity),
            new("unweighted", Matrix4x4.Identity),
            new("carrier", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
            new("prop parent", Matrix4x4.Identity, children: [5]),
            new("prop", Matrix4x4.Identity, meshIndex: 1),
            new("loose", Matrix4x4.Identity)
        ];
        var influences = new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1], [1f, 0f, 1f, 0f, 1f, 0f]);
        var document = new ModelDocument("test", "placing", [new SceneDefinition("scene", [0, 3, 4, 6])], nodes,
        [
            new SceneMesh("skinned", [new ScenePrimitive("skinned", BlendTestDocuments.Triangle(), [0, 1, 2],
                skinInfluences: influences)]),
            new SceneMesh("prop", [new ScenePrimitive("prop", BlendTestDocuments.Triangle(), [0, 1, 2])])
        ], skins: [new SceneSkin("skin", [1, 2], [Matrix4x4.Identity, Matrix4x4.Identity])]);

        var placing = BlendSavedPoseRows.PlacingNodes(document, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { true, true, false, false, true, true, false }, placing);
    }

    /// <summary>Plans the unskinned native triangle and prepares it without a native process.</summary>
    private static async Task<(BlendWritePlan Plan, BlendNativeSampledPreparation Preparation)> PrepareAsync(
        CancellationToken token)
    {
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(
            await BlendTestWriter.PlanAsync(tree, BlendDirectRigPreparationTests.UnskinnedNative()));
        Assert.Equal(BlendExportRoute.MatrixControllers, plan.Route);
        return (plan, BlendNativeWriterPreparation.PrepareSampledWithoutNativeProcess(plan, token));
    }

    private static ModelFidelityRow Row(ModelFidelityReport report, string feature, SceneElementKind kind, int? index)
    {
        return Assert.Single(report.Rows, row => row.FeatureId == feature && row.Target.Kind == kind &&
                                                 row.Target.Index == index);
    }
}
