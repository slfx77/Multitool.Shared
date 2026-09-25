// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Discloses omitted explicit transform-channel state, fallback and spline declarations in Blender plans.</summary>
public sealed class BlendChannelStateTests
{
    private static readonly float[] SplineControls = [0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0, 0];

    /// <summary>Every new declaration is a separate dropped feature on its exact source clip and track.</summary>
    /// <param name="kind">The declaration being retained by Core but not yet serialized by Blender.</param>
    [Theory]
    [InlineData("constant")]
    [InlineData("not-driven")]
    [InlineData("fallback")]
    [InlineData("spline")]
    [InlineData("constant-bspline-label")]
    [InlineData("not-driven-bspline-label")]
    public async Task SourceChannelDeclarationsRemainExplicitlyDropped(string kind)
    {
        using var tree = new BlendTestTree();
        var track = kind switch
        {
            "constant-bspline-label" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
                state: SceneAnimationChannelState.Constant, staticValue: [4, 5, 6]),
            "not-driven-bspline-label" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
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
        var source = new ModelDocument(baseline.SourceFormat, baseline.Name, baseline.Scenes, baseline.Nodes, baseline.Meshes,
            animations: [baseline.Animations[0], new SceneAnimation("clip", [], transformTracks: [track])],
            units: baseline.Units, sourceBasis: baseline.SourceBasis);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.Equal("clip", Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(0))).FeatureId);
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(1));
        Assert.Equal(2, rows.Count);
        var suffix = kind is "constant" or "not-driven" or "constant-bspline-label" or "not-driven-bspline-label" ? "state" : kind;
        var declaration = Assert.Single(rows, row => row.FeatureId != "clip");
        Assert.Equal("animation/transform-tracks/0/" + suffix, declaration.FeatureId);
        Assert.All(rows, row => BlendFidelityRows.Expect(row, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b));
        Assert.Same(track, source.Animations[1].TransformTracks[0]);
    }
}
