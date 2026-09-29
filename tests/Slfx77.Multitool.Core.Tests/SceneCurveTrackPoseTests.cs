// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks numeric Euler and individual morph curves through direct, transactional pose evaluation.</summary>
public sealed class SceneCurveTrackPoseTests
{
    /// <summary>XYZ rotation applies three independently sampled axes in declared order, including an exact STEP boundary.</summary>
    [Fact]
    public void EulerAxesRetainIndependentKeysAndApplyXThenYThenZ()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz,
            new SceneCurve(1, [0, 2], [0, MathF.PI]), new SceneCurve(1, [0, 4], [0, MathF.PI]),
            new SceneCurve(1, [0, .5f, 3], [0, MathF.PI / 3, -MathF.PI / 2], SceneInterpolation.Step));
        var evaluator = new ScenePoseEvaluator(Single([new SceneAnimation("axes", [], eulerRotationTracks: [track])]),
            token);
        var pose = evaluator.CreateWorkspace(0, token);

        evaluator.EvaluateClip(pose, 0, 1, token);
        Near(RotateXyz(Vector3.UnitX, MathF.PI / 2, MathF.PI / 4, MathF.PI / 3), pose.GetWorldPositions(0).Span[1]);
        Near(RotateXyz(Vector3.UnitY, MathF.PI / 2, MathF.PI / 4, MathF.PI / 3), pose.GetWorldPositions(0).Span[2]);
        var middle = pose.GetWorldPositions(0).ToArray();

        evaluator.EvaluateClip(pose, 0, 3, token);
        Near(RotateXyz(Vector3.UnitX, MathF.PI, 3 * MathF.PI / 4, -MathF.PI / 2), pose.GetWorldPositions(0).Span[1]);
        Near(RotateXyz(Vector3.UnitY, MathF.PI, 3 * MathF.PI / 4, -MathF.PI / 2), pose.GetWorldPositions(0).Span[2]);
        evaluator.EvaluateClip(pose, 0, .25f, token);
        Near(RotateXyz(Vector3.UnitY, MathF.PI / 8, MathF.PI / 16, 0), pose.GetWorldPositions(0).Span[2]);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(middle, pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(middle, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(3, track.Z.Times[2]);
        Assert.Equal(-MathF.PI / 2, track.Z.Values[2]);
    }

    /// <summary>A signed clip clock feeds each controller exactly once, with independent loop and reverse-frequency policies.</summary>
    [Fact]
    public void EulerAndMorphControllersComposeAfterTheClipClock()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(ClockedScene(), token);
        var pose = evaluator.CreateWorkspace(0, token);
        // Clip input .5 becomes -2; Euler wraps -2+3 to 1, while morph maps -(-2) to 2.
        evaluator.EvaluateClip(pose, 0, .5f, 20, token);
        Assert.Equal(5f / 6, pose.GetMorphWeights(0).Span[0]);
        Near(new Vector3(0, 5f / 6, 0), pose.GetWorldPositions(0).Span[0]);
        Near(new Vector3(0, 11f / 6, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(.5f, pose.SampleTimeSeconds);
        Assert.Equal(20, pose.PresentationTimeSeconds);
        var first = pose.GetWorldPositions(0).ToArray();

        // Input 2 becomes 1; Euler wraps 1+3 to 0, while morph maps -1 to weight 1/3.
        evaluator.EvaluateClip(pose, 0, 2, token);
        Assert.Equal(1f / 3, pose.GetMorphWeights(0).Span[0]);
        Near(new Vector3(4f / 3, 0, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateClip(pose, 0, .5f, 20, token);
        Assert.Equal(first, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>
    ///     Euler replaces only authored rotation; scale and translation precede the clip basis, which does not alter
    ///     rest.
    /// </summary>
    [Fact]
    public void ConstantEulerPreservesStaticComponentsAndAppliesBasisLast()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(new Vector3(10, 20, 30), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI),
            new Vector3(2, 3, 4));
        var post = Matrix4x4.CreateScale(2, 1, 1) * Matrix4x4.CreateTranslation(7, 0, 0);
        var clip = new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, post)],
            eulerRotationTracks:
            [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, Held(0), Held(0), Held(MathF.PI / 2))]);
        var source = new ModelDocument("fixture", "basis", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", rest, meshIndex: 0)], [Triangle()], animations: [clip]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);

        evaluator.EvaluateClip(pose, 0, 50, token);
        Near(new Vector3(27, 22, 30), pose.GetWorldPositions(0).Span[1]);
        Near(new Vector3(21, 20, 30), pose.GetWorldPositions(0).Span[2]);
        evaluator.EvaluateRest(pose, token);
        Assert.Null(pose.ClipIndex);
        Assert.Equal(source.Nodes[0].LocalTransform, pose.LocalMatrices.Span[0]);
        Near(new Vector3(8, 20, 30), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Near(new Vector3(27, 22, 30), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Independent target key arrays override only their components, retaining placement-specific rest defaults.</summary>
    [Fact]
    public void IndividualMorphCurvesPreserveUnaddressedDefaultsAndDoNotAccumulate()
    {
        var token = TestContext.Current.CancellationToken;
        var targetX = new SceneMorphTarget("same", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var targetY = new SceneMorphTarget("same", [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY]);
        var targetZ = new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ]);
        var mesh = new SceneMesh("mesh", Triangle(targets: [targetX, targetY, targetZ]).Primitives,
            morphWeights: [.1f, .2f, .3f]);
        var source = new ModelDocument("fixture", "targets", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, morphWeights: [.4f, .5f, .6f]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ], [mesh],
            animations:
            [
                new SceneAnimation("targets", [], morphTargetTracks:
                [
                    new SceneMorphTargetTrack(0, 0, new SceneCurve(1, [0, 2], [0, 2], staticValue: [99])),
                    new SceneMorphTargetTrack(0, 1,
                        new SceneCurve(1, [0, .5f, 1.5f], [0, -1, 2], SceneInterpolation.Step)),
                    new SceneMorphTargetTrack(1, 2, Held(2))
                ])
            ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);

        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(.6f, pose.GetMorphWeights(0).Span[2]);
        Near(new Vector3(1, -1, .6f), pose.GetWorldPositions(0).Span[0]);
        Near(new Vector3(.1f, .2f, 2), pose.GetWorldPositions(1).Span[0]);
        var first = pose.GetWorldPositions(0).ToArray();
        evaluator.EvaluateClip(pose, 0, 2, token);
        Near(new Vector3(2, 2, .6f), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateClip(pose, 0, .25f, token);
        Near(new Vector3(.25f, 0, .6f), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(first, pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateRest(pose, token);
        Near(new Vector3(.4f, .5f, .6f), pose.GetWorldPositions(0).Span[0]);
        Near(new Vector3(.1f, .2f, .3f), pose.GetWorldPositions(1).Span[0]);
        Assert.Equal(.4f, pose.GetMorphWeights(0).Span[0]);
        Assert.Equal(.3f, pose.GetMorphWeights(1).Span[2]);
    }

    /// <summary>Canceled clip and rest requests preserve the last complete new-channel pose and its borrowed output memory.</summary>
    [Fact]
    public void CancellationPreservesEulerAndMorphPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(ClockedScene(), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, 20, token);
        var positions = pose.GetWorldPositions(0);
        var expectedPositions = positions.ToArray();
        var weights = pose.GetMorphWeights(0);
        var expectedWeights = weights.ToArray();
        var matrices = pose.LocalMatrices;
        var expectedMatrices = matrices.ToArray();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 2, 21, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, canceled.Token));
        Assert.Equal(1, pose.Version);
        Assert.Equal(0, pose.ClipIndex);
        Assert.Equal(.5f, pose.SampleTimeSeconds);
        Assert.Equal(20, pose.PresentationTimeSeconds);
        Assert.Equal(expectedMatrices, matrices.ToArray());
        Assert.Equal(expectedWeights, weights.ToArray());
        Assert.Equal(expectedPositions, positions.ToArray());
        Assert.Equal(expectedPositions, pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(2, pose.Version);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(0, pose.GetMorphWeights(0).Span[0]);
    }

    /// <summary>Creates a constant numeric scalar without inventing a key or duration.</summary>
    /// <param name="value">The exact held component.</param>
    /// <returns>A constant scalar suitable for an axis or individual morph target.</returns>
    private static SceneCurve Held(float value)
    {
        return new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [value]);
    }

    /// <summary>Builds one triangle with signed controller times and independent Euler and target clocks.</summary>
    /// <returns>A structurally complete, material-free document for direct pose sampling.</returns>
    private static ModelDocument ClockedScene()
    {
        return Single([
                new SceneAnimation("clocks", [],
                    clock: new SceneAnimationClock(2, -3, -3, 3, SceneAnimationCycle.Clamp),
                    eulerRotationTracks:
                    [
                        new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, Held(0), Held(0),
                            new SceneCurve(1, [0, 4], [0, 2 * MathF.PI]),
                            new SceneAnimationClock(1, 3, 0, 4, SceneAnimationCycle.Loop))
                    ],
                    morphTargetTracks:
                    [
                        new SceneMorphTargetTrack(0, 0, new SceneCurve(1, [-3, 3], [0, 1]),
                            new SceneAnimationClock(-1, 0, -3, 3, SceneAnimationCycle.Clamp))
                    ])
            ],
            Triangle(targets: [new SceneMorphTarget("face", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX])]));
    }

    /// <summary>Applies independent Cartesian axis rotations without using the evaluator's quaternion composition.</summary>
    /// <param name="value">The original point.</param>
    /// <param name="x">The first rotation in radians.</param>
    /// <param name="y">The second rotation in radians.</param>
    /// <param name="z">The final rotation in radians.</param>
    /// <returns>The point after X, then Y, then Z.</returns>
    private static Vector3 RotateXyz(Vector3 value, float x, float y, float z)
    {
        var afterX = new Vector3(value.X, MathF.Cos(x) * value.Y - MathF.Sin(x) * value.Z,
            MathF.Sin(x) * value.Y + MathF.Cos(x) * value.Z);
        var afterY = new Vector3(MathF.Cos(y) * afterX.X + MathF.Sin(y) * afterX.Z, afterX.Y,
            -MathF.Sin(y) * afterX.X + MathF.Cos(y) * afterX.Z);
        return new Vector3(MathF.Cos(z) * afterY.X - MathF.Sin(z) * afterY.Y,
            MathF.Sin(z) * afterY.X + MathF.Cos(z) * afterY.Y, afterY.Z);
    }
}
