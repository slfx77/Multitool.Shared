using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks absolute animation samples against independent coordinates and duration-aware Hermite values.</summary>
public sealed class ScenePoseAnimationTests
{
    /// <summary>Translation/rotation/scale compose in source order, and same-name clip switching resets untouched channels.</summary>
    [Fact]
    public void LinearRotationStepScaleAndDuplicateClipNamesRetainExactTargets()
    {
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", new SceneTrs(new Vector3(10, 20, 30), Quaternion.Identity, new Vector3(2, 3, 4)), meshIndex: 0),
             new SceneNode("same", new SceneTrs(new Vector3(50, 0, 0), Quaternion.Identity, Vector3.One), meshIndex: 0)], [Triangle()],
            animations: [new SceneAnimation("same", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 4, 0, 0]),
                 new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2], [0, 0, 0, 1, 0, 0, 1, 0]),
                 new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 2], [2, 3, 4, 4, 5, 6], SceneInterpolation.Step)]),
                new SceneAnimation("same", [], transformTracks:
                [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 4], [50, 0, 0, 54, 0, 0])])]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 1, cancellationToken: TestContext.Current.CancellationToken);
        Near(new Vector3(2, 2, 0), pose.GetWorldPositions(0).Span[1]);
        Near(new Vector3(-1, 0, 0), pose.GetWorldPositions(0).Span[2]);
        Assert.Equal(new Vector3(51, 0, 0), pose.GetWorldPositions(1).Span[1]);
        evaluator.EvaluateClip(pose, 1, 1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, pose.ClipIndex);
        Near(new Vector3(12, 20, 30), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(new Vector3(52, 0, 0), pose.GetWorldPositions(1).Span[1]);
        evaluator.EvaluateClip(pose, 0, 2, cancellationToken: TestContext.Current.CancellationToken);
        Near(Vector3.Zero, pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateClip(pose, 0, 1, cancellationToken: TestContext.Current.CancellationToken);
        Near(new Vector3(2, 2, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Nonuniform consecutive intervals scale the outgoing/incoming derivatives independently.</summary>
    /// <param name="time">Absolute sample time.</param>
    /// <param name="expected">Hand-computed translation X, including endpoint holds.</param>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 5.5f)]
    [InlineData(2.5f, 6.3125f)]
    [InlineData(5, 10)]
    [InlineData(12, 10)]
    public void CubicTranslationUsesActualIntervalAndKeepsAuthoredDuration(float time, float expected)
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [1, 3, 7],
            [0, 0, 0, 2, 0, 0, 4, 0, 0,
             -2, 0, 0, 6, 0, 0, 2, 0, 0,
             -2, 0, 0, 10, 0, 0, 0, 0, 0], SceneInterpolation.CubicSpline);
        var source = Single([new SceneAnimation("same", [], transformTracks: [track], durationSeconds: 20)]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, time, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, pose.GetWorldPositions(0).Span[0].X);
        Assert.Equal(time, pose.SampleTimeSeconds);
        Assert.Equal(20, pose.AuthoredDurationSeconds);
        Assert.Equal(4, track.Values[6]);
        Assert.Equal(-2, track.Values[9]);
    }

    /// <summary>Cubic quaternion normalization applies after Hermite sampling; unitizing the tangents gives a different point.</summary>
    [Fact]
    public void CubicQuaternionKeepsDerivativeMagnitude()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [1, 3],
            [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 2, 0,
             0, 0, 0, -1, 0, 0, 1, 0, 0, 0, 0, 0], SceneInterpolation.CubicSpline);
        var source = Single([new SceneAnimation("same", [], transformTracks: [track])]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 2, cancellationToken: TestContext.Current.CancellationToken);
        // Raw midpoint z=1,w=.75 normalizes to z=.8,w=.6.
        Near(new Vector3(-.28f, .96f, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(2, track.Values[10]);
    }

    /// <summary>Linear quaternion interpolation follows the short arc even when the later source key has the opposite sign.</summary>
    [Fact]
    public void AntipodalLinearKeysDoNotCollapseTheRotation()
    {
        var source = Single([new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2], [0, 0, 0, 1, 0, 0, 0, -1])])]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Every target of a twelve-target cubic vector contributes; weights need not be clamped to zero through one.</summary>
    [Fact]
    public void CubicMorphSamplesAllTargetsWithThreeSecondTangents()
    {
        const int count = 12;
        var values = new float[2 * 3 * count];
        for (var target = 0; target < count; target++)
        {
            values[count + target] = target / 16f;
            values[2 * count + target] = 1;
            values[3 * count + target] = -.5f;
            values[4 * count + target] = target / 8f;
        }
        var targets = Enumerable.Range(0, count).Select(index =>
            new SceneMorphTarget("same", Enumerable.Repeat(new Vector3(index + 1, 0, 0), 3)));
        var track = new SceneMorphTrack(0, count, [1, 4], values, SceneInterpolation.CubicSpline);
        var source = Single([new SceneAnimation("same", [track])], Triangle(targets: targets));
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 2.5f, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1.59375f, pose.GetMorphWeights(0).Span[11]);
        // sum((i+1)*(3*i/32 + 9/16)), i=0..11 = 97.5.
        Assert.Equal(97.5f, pose.GetWorldPositions(0).Span[0].X);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(pose.GetMorphWeights(0).ToArray(), weight => Assert.Equal(0, weight));
        Assert.Equal(Vector3.Zero, pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(1, track.Weights[2 * count]);
    }

    /// <summary>The matrix policy owns exact key boundaries and extrapolation even beyond an authored clip duration.</summary>
    /// <param name="policy">Explicit source policy.</param>
    /// <param name="time">Absolute sample time.</param>
    /// <param name="expected">Expected translation X from the source's three matrices.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey, 3, 20)]
    [InlineData(SceneMatrixInterpolation.NextKey, 1, 20)]
    [InlineData(SceneMatrixInterpolation.NextKey, 3, 50)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, 9, 50)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, 9, 110)]
    public void MatrixPoliciesDoNotLoopOrClampToAuthoredDuration(SceneMatrixInterpolation policy, float time, float expected)
    {
        var track = new SceneMatrixTrack(0, [1, 3, 5],
            [Matrix4x4.CreateTranslation(10, 0, 0), Matrix4x4.CreateTranslation(20, 0, 0), Matrix4x4.CreateTranslation(50, 0, 0)], policy);
        var source = Single([new SceneAnimation("same", [], matrixTracks: [track], durationSeconds: 2)]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, time, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, pose.GetWorldPositions(0).Span[0].X);
        Assert.Equal(2, pose.AuthoredDurationSeconds);
        Assert.Equal(time, pose.SampleTimeSeconds);
    }
}
