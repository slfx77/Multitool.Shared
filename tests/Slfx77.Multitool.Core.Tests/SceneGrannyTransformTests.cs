// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained nonuniform controls through shared pose publication, composition and inspection.</summary>
public sealed class SceneGrannyTransformTests
{
    /// <summary>The two-control quadratic is an independent 4t-squared translation, including final extrapolation.</summary>
    [Fact]
    public void TranslationUsesSourceCurveAndRepeatedSamplingDoesNotAccumulate()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(2, 3, [0, 1], [0, 0, 0, 4, 8, 12], 1);
        var track = Track(SceneTransformProperty.Translation, curve);
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("source", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        foreach (var seconds in new[] { .5f, 2, 0, .5f })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            Near(new Vector3(4, 8, 12) * seconds * seconds, pose.GetWorldPositions(0).Span[0]);
        }

        Assert.Empty(track.Times);
        Assert.Empty(track.Values);
        Assert.Same(curve, track.GrannyCurve);
    }

    /// <summary>Signed scale preserves full geometry, and a failed later sample cannot replace the published pose.</summary>
    [Fact]
    public void ScaleAndFailedPublicationPreserveComponentSemantics()
    {
        var token = TestContext.Current.CancellationToken;
        var scale = new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, -1, 4, 9]);
        var motion = new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, float.MaxValue, 0, 0]);
        var clips = new[]
        {
            new SceneAnimation("scale", [], transformTracks: [Track(SceneTransformProperty.Scale, scale)]),
            new SceneAnimation("overflow", [], transformTracks: [Track(SceneTransformProperty.Translation, motion)])
        };
        var evaluator = new ScenePoseEvaluator(Single(clips), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .25f, token);
        Near(new Vector3(.5f, 0, 0), pose.GetWorldPositions(0).Span[1]);
        Near(new Vector3(0, 2.5f, 0), pose.GetWorldPositions(0).Span[2]);
        var published = pose.GetWorldPositions(0).ToArray();
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 1, 2, token));
        Assert.Equal(published, pose.GetWorldPositions(0).ToArray());
        Assert.Throws<OperationCanceledException>(() =>
            evaluator.EvaluateClip(pose, 0, 1, new CancellationToken(true)));
        Assert.Equal(published, pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateClip(pose, 0, 1, token);
        Near(-Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>At-or-after ownership remains exact through pose evaluation, including the first duplicate control.</summary>
    [Fact]
    public void InclusiveSelectionReachesTheActualPose()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(0, 3, [0, 1, 1, 2],
            [0, 0, 0, 10, 0, 0, 20, 0, 0, 30, 0, 0],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var evaluator = new ScenePoseEvaluator(Single([
            new SceneAnimation("inclusive", [],
                transformTracks: [Track(SceneTransformProperty.Translation, curve)])
        ]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(10, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateClip(pose, 0, MathF.BitIncrement(1), token);
        Assert.Equal(30, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.Equal(0, pose.LocalMatrices.Span[0].M41);
    }

    /// <summary>Explicit clocks select source time without replacing the curve's own nonzero origin or terminal span.</summary>
    [Fact]
    public void ClockMapsSourceTimeAndUnclockedExtentUsesTheLastKnot()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(2, 3, [2, 3], [0, 0, 0, 4, 0, 0], 1);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.Granny,
            new SceneAnimationClock(1, 2, 2, 3, SceneAnimationCycle.Clamp), grannyCurve: curve);
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("clock", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M41);
        var unclocked = new SceneAnimation("extent", [],
            transformTracks: [Track(SceneTransformProperty.Translation, curve)]);
        Assert.Equal(3, SceneClockConversion.PlaybackWindow(unclocked, token).Seconds);
    }

    /// <summary>Repeated placements retarget node identities while sharing the exact immutable source payload.</summary>
    [Fact]
    public void CompositionPreservesCurveIdentityAndDumpPreservesRawControls()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(2, 3, [.1f, .2f, .2f, .4f],
            [0, 0, 0, 1, 2, 3, -1, -2, -3, 4, 5, 6], .3f);
        var source = Single([
            new SceneAnimation("same", [], transformTracks: [Track(SceneTransformProperty.Translation, curve)])
        ]);
        var composed = ModelSceneComposer.Compose("placements",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: token);
        foreach (var placement in composed.Placements)
        {
            var track = Assert.Single(composed.Document.Animations[placement.AnimationOffset].TransformTracks);
            Assert.Equal(placement.NodeOffset, track.NodeIndex);
            Assert.Same(curve, track.GrannyCurve);
        }

        using var dump = ModelDumpJsonTestHelper.Dump(source);
        var encoded = dump.RootElement.GetProperty("document").GetProperty("animations")[0]
            .GetProperty("transformTracks")[0].GetProperty("grannyCurve");
        Assert.Equal(2, encoded.GetProperty("degree").GetInt32());
        Assert.Equal(.3f, encoded.GetProperty("curveDurationSeconds").GetSingle());
        ModelDumpJsonTestHelper.Singles(curve.Times.ToArray(), encoded.GetProperty("times"));
        ModelDumpJsonTestHelper.Singles(curve.ControlPoints.ToArray(), encoded.GetProperty("controlPoints"));
    }

    /// <summary>Competing payloads, incorrect vector domains and a missing source curve never fall back to linear sampling.</summary>
    [Fact]
    public void InvalidPayloadDeclarationsFailBeforePlayback()
    {
        var curve = new SceneGrannyCurve(0, 3, [0], [1, 2, 3]);
        SceneTransformTrack[] invalid =
        [
            new(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.Granny),
            new(0, SceneTransformProperty.Translation, [0], [1, 2, 3], grannyCurve: curve),
            new(0, SceneTransformProperty.Rotation, [], [], SceneInterpolation.Granny, grannyCurve: curve),
            new(0, SceneTransformProperty.Rotation, [], [], SceneInterpolation.Granny,
                grannyCurve: new SceneGrannyCurve(1, 4, [0], [0, 0, 0, 1])),
            new(0, SceneTransformProperty.Translation, [0], [], SceneInterpolation.Granny, grannyCurve: curve),
            new(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.Granny, grannyCurve: curve,
                spline: new SceneBSplineCurve(0, 3, 0, 1, [1f, 2, 3])),
            new(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.Granny, grannyCurve: curve,
                state: SceneAnimationChannelState.Constant, staticValue: [1, 2, 3])
        ];
        foreach (var track in invalid)
        {
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
                Single([new SceneAnimation("invalid", [], transformTracks: [track])]),
                TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Builds one exact-node keyed component without creating ordinary synthetic keys.</summary>
    /// <param name="property">The declared component matching the curve width.</param>
    /// <param name="curve">Original owned source data.</param>
    /// <returns>A track borrowing only immutable source state.</returns>
    private static SceneTransformTrack Track(SceneTransformProperty property, SceneGrannyCurve curve)
    {
        return new SceneTransformTrack(0, property, [], [], SceneInterpolation.Granny, grannyCurve: curve);
    }
}
