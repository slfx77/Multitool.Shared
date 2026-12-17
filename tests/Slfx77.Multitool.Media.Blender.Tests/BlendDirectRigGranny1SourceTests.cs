// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the pure Granny 1 direct-route candidate check and the plan it selects, without starting Blender.</summary>
public sealed class BlendDirectRigGranny1SourceTests
{
    /// <summary>The synthetic split rig is a candidate, enters the native branch and is planned on the direct route.</summary>
    [Fact]
    public void SplitRigIsADirectCandidate()
    {
        var token = TestContext.Current.CancellationToken;
        var source = BlendDirectRigGranny1Fixture.Source();
        Assert.Null(BlendDirectRigGranny1Source.Refusal(source, token));
        Assert.True(BlendDirectRigSet.SupportsSource(source, token));
        var layout = BlendNativeAdmission.TryCreateLayout(source, token);
        Assert.NotNull(layout);
        Assert.Equal(BlendExportRoute.DirectActions, BlendExportRouteSelection.Select(source, layout, token));
    }

    /// <summary>
    ///     Each refused variant names its reason and keeps the ordinary route: no native layout, so no route row and
    ///     today's ordinary rows.
    /// </summary>
    /// <param name="variant">The single change to the candidate.</param>
    /// <param name="reason">A phrase the refusal contains.</param>
    [Theory]
    [InlineData("row varying by 1e-5", "Scale/shear row 0 varies by")]
    [InlineData("repeated knot", "repeated knots")]
    [InlineData("degree 0", "degree 0")]
    [InlineData("clock", "has a clock")]
    [InlineData("coverage from 0.1", "does not cover the clip")]
    [InlineData("non-identity intermediate node", "non-identity local matrix")]
    [InlineData("mesh under a joint", "draws a mesh")]
    public void RefusedVariantKeepsTheOrdinaryRouteWithItsReason(string variant, string reason)
    {
        var token = TestContext.Current.CancellationToken;
        var source = variant switch
        {
            "row varying by 1e-5" => BlendDirectRigGranny1Fixture.Source(heldVariation: 1e-5f),
            "repeated knot" => BlendDirectRigGranny1Fixture.Source(knots: [0, .01f, .01f, 1]),
            "degree 0" => BlendDirectRigGranny1Fixture.Source(translationDegree: 0),
            "clock" => BlendDirectRigGranny1Fixture.Source(clock: true),
            "coverage from 0.1" => BlendDirectRigGranny1Fixture.Source(knots: [.1f, .2f, .3f, 1]),
            "non-identity intermediate node" =>
                BlendDirectRigGranny1Fixture.Source(splitLocal: Matrix4x4.CreateTranslation(0, 1, 0)),
            _ => BlendDirectRigGranny1Fixture.Source(meshBelowJoint: true)
        };

        var refusal = BlendDirectRigGranny1Source.Refusal(source, token);

        Assert.NotNull(refusal);
        Assert.Contains(reason, refusal, StringComparison.Ordinal);
        Assert.False(BlendDirectRigSet.SupportsSource(source, token));
        Assert.Null(BlendNativeAdmission.TryCreateLayout(source, token));
        Assert.Equal(BlendExportRoute.Ordinary, BlendExportRouteSelection.Select(source, null, token));
    }

    /// <summary>
    ///     A non-candidate is planned exactly as before: the ordinary route, its converted clip row and the s13
    ///     granny-srt rows of each track, named animation/matrix-tracks/{k}/granny-srt/{part}.
    /// </summary>
    [Fact]
    public async Task NonCandidateKeepsTodaysOrdinaryRows()
    {
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(
            await BlendTestWriter.PlanAsync(tree, BlendDirectRigGranny1Fixture.Source(heldVariation: 1e-5f)));
        Assert.Equal(BlendExportRoute.Ordinary, plan.Route);
        Assert.Null(plan.NativeLayout);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.FeatureId == BlendExportRouteSelection.Feature);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            static row => row.FeatureId == BlendDirectRigGranny1Source.HeldFeature);
        var clip = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == "clip");
        Assert.Equal((ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves),
            (clip.Outcome!.Value, clip.ReasonCode));
        Assert.Contains(plan.Fidelity.Rows, static row => IsTrackGrannySrtRow(row));
        Assert.Contains(plan.Fidelity.Rows,
            static row => row.FeatureId == "animation/matrix-tracks/0/granny-srt/components");
    }

    /// <summary>Whether a row is one of the s13 per-track rows; the direct held row is not.</summary>
    private static bool IsTrackGrannySrtRow(ModelFidelityRow row)
    {
        return row.FeatureId.StartsWith("animation/matrix-tracks/", StringComparison.Ordinal) &&
               row.FeatureId.Contains("/granny-srt/", StringComparison.Ordinal);
    }

    /// <summary>
    ///     The candidate plans the direct route with no sampled s13 lowering and no granny-srt rows; its pending rows
    ///     are exactly the ones the direct preparation resolves.
    /// </summary>
    [Fact]
    public async Task CandidatePlanHasOnlyTheRowsTheDirectPreparationResolves()
    {
        using var tree = new BlendTestTree();
        var source = BlendDirectRigGranny1Fixture.Source();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, source));

        Assert.Equal(BlendExportRoute.DirectActions, plan.Route);
        var route = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == BlendExportRouteSelection.Feature);
        Assert.Equal((ModelFidelityOutcome.Metadata, BlendExportRouteSelection.DirectReason),
            (route.Outcome!.Value, route.ReasonCode));
        Assert.Equal(0, plan.Recipe.GrannySrtPreparation.Count);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => IsTrackGrannySrtRow(row));
        Assert.All(plan.Fidelity.Rows.Where(static row => row.IsPending),
            static row => Assert.Equal(BlendNativeFidelity.PendingReason, row.ReasonCode));

        var expected = new List<(SceneElementKind Kind, int? Index, string Feature)>();
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            expected.Add((SceneElementKind.Node, node, "transform"));
            expected.Add((SceneElementKind.Node, node, BlendSavedPoseRows.WorldFeature));
        }

        expected.Add((SceneElementKind.Skin, 0, "bind"));
        expected.Add((SceneElementKind.Animation, 0, "clip"));
        expected.Add((SceneElementKind.Animation, 0, BlendDirectRigGranny1Source.HeldFeature));
        expected.Add((SceneElementKind.Animation, 0, "animation/matrix-tracks/0/components"));
        expected.Add((SceneElementKind.Animation, 0, "animation/matrix-tracks/1/components"));
        foreach (var feature in new[]
                 {
                     BlendSavedPoseRows.PositionFeature, BlendSavedPoseRows.NormalFeature,
                     BlendSavedPoseRows.AmplitudeFeature, BlendSavedPoseRows.ZeroFeature
                 })
        {
            expected.Add((SceneElementKind.Document, null, feature));
            expected.Add((SceneElementKind.Animation, 0, feature));
        }

        var pending = plan.Fidelity.Rows.Where(static row => row.IsPending)
            .Select(static row => (row.Target.Kind, row.Target.Index, row.FeatureId)).ToList();
        Assert.Equal(Ordered(expected), Ordered(pending));
    }

    /// <summary>Orders row identities so two lists compare as sets.</summary>
    private static List<(SceneElementKind Kind, int? Index, string Feature)> Ordered(
        IEnumerable<(SceneElementKind Kind, int? Index, string Feature)> rows)
    {
        return rows.OrderBy(static row => row.Kind).ThenBy(static row => row.Index ?? -1)
            .ThenBy(static row => row.Feature, StringComparer.Ordinal).ToList();
    }

    /// <summary>The seam rule accepts spans that meet within 1e-6 of max(1, |end|) and refuses a wider gap.</summary>
    [Fact]
    public void SeamRuleAcceptsHalfAMillionthAndRefusesTwoMillionths()
    {
        var token = TestContext.Current.CancellationToken;
        (float, float, double[])[] Spans(double start) =>
            [(0f, .5f, new double[] { 0, .25, 1 }), (.5f, 1f, new[] { start, 1.5, 2 })];

        Assert.Null(BlendDirectRigGranny1Channels.SeamRefusal(Spans(1 + 5e-7), 1, token));
        var refusal = BlendDirectRigGranny1Channels.SeamRefusal(Spans(1 + 2e-6), 1, token);
        Assert.NotNull(refusal);
        Assert.Contains("do not meet at 0.5 s", refusal, StringComparison.Ordinal);
    }

    /// <summary>The held scale/shear statement names the largest variation, track and row.</summary>
    [Fact]
    public void HeldScaleVariationIsMeasuredFromTheFirstControl()
    {
        var token = TestContext.Current.CancellationToken;
        var (variation, track, row) = BlendDirectRigGranny1Source.HeldVariation(
            BlendDirectRigGranny1Fixture.Source().Animations[0], token);
        Assert.Equal((double)(1 + 2e-7f) - 1, variation);
        Assert.InRange(variation, 2.3e-7, 2.5e-7);
        Assert.Equal((0, 0), (track, row));
        var none = BlendDirectRigGranny1Source.HeldVariation(new SceneAnimation("empty", [], durationSeconds: 1), token);
        Assert.Equal((0d, -1, -1), none);
    }

    /// <summary>The direct saved-pose request carries the Granny 1 knot times and asks for corner normals.</summary>
    [Fact]
    public void DirectRequestCarriesKnotTimesAndNormals()
    {
        var request = BlendSavedPoseRequest.FromSource(BlendDirectRigGranny1Fixture.Source(), null,
            TestContext.Current.CancellationToken);
        Assert.Equal(BlendExportRoute.DirectActions, request.Route);
        Assert.True(request.Normals);
        var times = Assert.Single(request.Clips).Times;
        foreach (var knot in BlendDirectRigGranny1Fixture.Knots)
        {
            Assert.Contains(knot, times);
        }
    }

    /// <summary>On the direct route each clip's normal row is pending its sample; the rest normal row is not measured.</summary>
    [Fact]
    public void DirectClipNormalRowIsPendingItsSample()
    {
        ModelFidelityRow Phase(SceneElementRef target, BlendExportRoute route) =>
            BlendSavedPoseRows.Phase(BlendNativeFidelity.Pending(target, BlendSavedPoseRows.NormalFeature, "Fixture."),
                route, 1);

        var clip = Phase(new SceneElementRef(SceneElementKind.Animation, 0), BlendExportRoute.DirectActions);
        Assert.Equal((ModelFidelityOutcome.Degraded, "direct-geometry-normal-sample-pending"),
            (clip.Outcome!.Value, clip.ReasonCode));
        Assert.Equal(BlendFidelityBounds.AngleMaximumDegrees, clip.Bounds!.MaximumError);
        Assert.Null(clip.Bounds.ObservedError);
        var rest = Phase(new SceneElementRef(SceneElementKind.Document), BlendExportRoute.DirectActions);
        Assert.Equal((ModelFidelityOutcome.Metadata, "direct-geometry-normal-unmeasured"),
            (rest.Outcome!.Value, rest.ReasonCode));
        Assert.Null(rest.Bounds);
        var matrix = Phase(new SceneElementRef(SceneElementKind.Animation, 0), BlendExportRoute.MatrixControllers);
        Assert.Equal((ModelFidelityOutcome.Metadata, "native-geometry-normal-unmeasured"),
            (matrix.Outcome!.Value, matrix.ReasonCode));
    }

    /// <summary>The metadata guard of a direct Granny 1 write accepts any Blender 5.0 or newer and refuses 4.5.</summary>
    [Fact]
    public void RuntimeGuardAcceptsAnyBlenderFromFive()
    {
        var token = TestContext.Current.CancellationToken;
        var source = BlendDirectRigGranny1Fixture.Source();
        var layout = BlendNativeAdmission.TryCreateLayout(source, token);
        BlendGrannyRuntimeAdmission.RequireCandidate(source, new Version(5, 3, 0, 0), layout, token);
        BlendGrannyRuntimeAdmission.RequireCandidate(source, new Version(5, 1, 0, 0), layout, token);
        Assert.Throws<NotSupportedException>(() =>
            BlendGrannyRuntimeAdmission.RequireCandidate(source, new Version(4, 5), layout, token));
    }
}
