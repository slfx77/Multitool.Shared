// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Distinguishes retained transform declarations from unsupported or entirely undriven Blender clips.</summary>
public sealed class BlendChannelStateTests
{
    private static readonly float[] SplineControls = [0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0, 0];

    /// <summary>Constants, fallbacks and source splines accompany native curves; driver-free clips retain dropped rows.</summary>
    /// <param name="kind">The source declaration whose state governs native curve admission.</param>
    [Theory]
    [InlineData("constant")]
    [InlineData("not-driven")]
    [InlineData("fallback")]
    [InlineData("spline")]
    [InlineData("constant-bspline-label")]
    [InlineData("not-driven-bspline-label")]
    public async Task SourceChannelDeclarationsReflectActualCurveAdmission(string kind)
    {
        using var tree = new BlendTestTree();
        var track = kind switch
        {
            "constant-bspline-label" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
                SceneInterpolation.BSpline,
                state: SceneAnimationChannelState.Constant, staticValue: [4, 5, 6]),
            "not-driven-bspline-label" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
                SceneInterpolation.BSpline,
                state: SceneAnimationChannelState.NotDriven),
            "constant" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
                state: SceneAnimationChannelState.Constant, staticValue: [4, 5, 6]),
            "not-driven" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
                state: SceneAnimationChannelState.NotDriven),
            "fallback" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3],
                staticValue: [40, 50, 60]),
            _ => new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
                spline: new SceneBSplineCurve(3, 3, 0, 1, SplineControls))
        };
        var baseline = BlendTestScenes.Animated();
        var source = new ModelDocument(baseline.SourceFormat, baseline.Name, baseline.Scenes, baseline.Nodes,
            baseline.Meshes,
            animations: [baseline.Animations[0], new SceneAnimation("clip", [], transformTracks: [track])],
            units: baseline.Units, sourceBasis: baseline.SourceBasis);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.Equal("clip", Assert.Single(BlendOrdinaryClipRows.Animation(plan)).FeatureId);
        BlendOrdinaryClipRows.ExpectPlanned(plan);
        var rows = BlendOrdinaryClipRows.Animation(plan, 1);
        Assert.Equal(kind == "spline" ? 3 : 2, rows.Count);
        var suffix = kind is "constant" or "not-driven" or "constant-bspline-label" or "not-driven-bspline-label"
            ? "state"
            : kind;
        var declaration = Assert.Single(rows, row => row.FeatureId.EndsWith("/" + suffix, StringComparison.Ordinal));
        Assert.Equal("animation/transform-tracks/0/" + suffix, declaration.FeatureId);
        if (kind is "constant" or "constant-bspline-label" or "fallback" or "spline")
        {
            BlendFidelityRows.Expect(Assert.Single(rows, row => row.FeatureId == "clip"),
                ModelFidelityOutcome.Converted, "animation-native-curves");
            BlendFidelityRows.Expect(declaration, ModelFidelityOutcome.Metadata, "animation-source-metadata");
            BlendOrdinaryClipRows.ExpectPlanned(plan, 1);
        }
        else
        {
            Assert.All(rows,
                row => BlendFidelityRows.Expect(row, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b));
            BlendOrdinaryClipRows.ExpectNone(plan, 1);
        }

        Assert.Same(track, source.Animations[1].TransformTracks[0]);
    }
}
