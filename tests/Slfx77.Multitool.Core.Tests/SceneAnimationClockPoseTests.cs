// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks authored clocks through actual single/layer pose evaluation, independently of exporter metadata.</summary>
public sealed class SceneAnimationClockPoseTests
{
    /// <summary>One clip clock feeds independent transform, morph and matrix controllers without losing signed key origins.</summary>
    [Fact]
    public void ClipAndControllerClocksComposeAcrossAllChannelKinds()
    {
        var token = TestContext.Current.CancellationToken;
        var target = new SceneMorphTarget("face", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var transform = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 4],
            [0, 0, 0, 4, 0, 0], clock: new SceneAnimationClock(1, 3, 0, 4, SceneAnimationCycle.Loop));
        var morph = new SceneMorphTrack(0, 1, [-3, 3], [0, 1],
            clock: new SceneAnimationClock(-1, 0, -3, 3, SceneAnimationCycle.Clamp));
        var matrix = new SceneMatrixTrack(1, [-2, 2],
            [Matrix4x4.CreateTranslation(10, 0, 0), Matrix4x4.CreateTranslation(14, 0, 0)],
            SceneMatrixInterpolation.LinearClamped,
            clock: new SceneAnimationClock(.5f, 0, -2, 2, SceneAnimationCycle.Clamp));
        var source = new ModelDocument("fixture", "clocks", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("trs", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
                new SceneNode("matrix", Matrix4x4.Identity, meshIndex: 0)
            ], [Triangle(targets: [target])],
            animations:
            [
                new SceneAnimation("clip", [morph], transformTracks: [transform], matrixTracks: [matrix],
                    clock: new SceneAnimationClock(2, -3, -3, 3, SceneAnimationCycle.Clamp))
            ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);

        evaluator.EvaluateClip(pose, 0, .5f, 20, token);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M41);
        Assert.Equal(11, pose.LocalMatrices.Span[1].M41);
        Assert.Equal(5f / 6, pose.GetMorphWeights(0).Span[0]);
        Assert.Equal(.5f, pose.SampleTimeSeconds);
        Assert.Equal(20, pose.PresentationTimeSeconds);
        var positions = pose.GetWorldPositions(0).ToArray();
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .5f)], 20, token);
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(11, pose.LocalMatrices.Span[1].M41);
        evaluator.EvaluateClip(pose, 0, 2, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(-3, morph.Times[0]);
        Assert.Equal(-2, matrix.Times[0]);
    }

    /// <summary>Signed rotation keys and a nonzero source phase produce the expected quaternion sample.</summary>
    [Fact]
    public void RotationUsesTheAuthoredClipClock()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Single([
            new SceneAnimation("turn", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [-2, 0], [0, 0, 0, 1, 0, 0, 1, 0])],
                clock: new SceneAnimationClock(1, -1, -2, 0, SceneAnimationCycle.Clamp))
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0)], 0, token);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Basis-composed layer sampling uses the same controller clocks as ordinary single-clip sampling.</summary>
    [Fact]
    public void BasisLayersApplyClocksBeforeAffinePostTransforms()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Single([
            new SceneAnimation("basis", [], transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 2, 0, 0],
                        clock: new SceneAnimationClock(1, 1, 0, 2, SceneAnimationCycle.Reverse))
                ],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(10, 0, 0))],
                clock: new SceneAnimationClock(2, 0, 0, 2, SceneAnimationCycle.Clamp))
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .25f, token);
        Assert.Equal(11.5f, pose.GetWorldPositions(0).Span[0].X);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .25f)], .25, token);
        Assert.Equal(11.5f, pose.GetWorldPositions(0).Span[0].X);
    }

    /// <summary>Matrix curves inherit signed-time admission from their clip without changing standalone legacy admission.</summary>
    [Fact]
    public void MatrixCurveAcceptsSignedKeysOnlyWithItsExplicitClockContext()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, [-2, 0],
            [Matrix4x4.CreateTranslation(2, 0, 0), Matrix4x4.CreateTranslation(4, 0, 0)],
            SceneMatrixInterpolation.LinearClamped);
        Assert.Throws<InvalidDataException>(() => new SceneMatrixCurve(track, token));
        var source = Single([
            new SceneAnimation("matrix", [], matrixTracks: [track],
                clock: new SceneAnimationClock(1, -1, -2, 0, SceneAnimationCycle.Clamp))
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.Equal(3, pose.LocalMatrices.Span[0].M41);
    }

    /// <summary>
    ///     Timeline selection preserves input authority and leaves authored clock mapping to the pose evaluator exactly
    ///     once.
    /// </summary>
    [Fact]
    public void TimelineDoesNotApplyAnAuthoredClockTwice()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Single([
            new SceneAnimation("clock", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 10], [0, 0, 0, 10, 0, 0])],
                clock: new SceneAnimationClock(2, 1, 0, 10, SceneAnimationCycle.Clamp))
        ]);
        var timeline = new SceneAnimationTimeline(source, [new SceneAnimationTimelineClip(0, null)], token);
        var layers = new SceneAnimationLayer[1];
        timeline.Sample(1, layers, token);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose, layers, 1, token);
        Assert.Equal(1, layers[0].TimeSeconds);
        Assert.Equal(3, pose.LocalMatrices.Span[0].M41);
    }

    /// <summary>
    ///     Event-only and clock-only clips retain rest geometry without inventing driven channels; old invalid empty
    ///     clips remain invalid.
    /// </summary>
    [Fact]
    public void SourceOnlyClipsKeepGeometryAtRest()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Single([
            new SceneAnimation("events", [],
                events: [new SceneAnimationEvent(-1, ""), new SceneAnimationEvent(0, "sound:\r\n")]),
            new SceneAnimation("held clock", [], clock: new SceneAnimationClock(0, 0, -4, -4, SceneAnimationCycle.Loop))
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateClip(pose, 1, 12, token);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Single([new SceneAnimation("empty", [])]), token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Single([
            new SceneAnimation("negative", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [-1], [0, 0, 0])])
        ]), token));
    }
}
