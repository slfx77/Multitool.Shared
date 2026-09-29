// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks original component curves through actual transactional pose and layered geometry.</summary>
public sealed class SceneSourceCubicPoseTests
{
    /// <summary>Normalized Hermite tangents are not multiplied by seconds as glTF cubic derivatives are.</summary>
    [Fact]
    public void HermiteUsesNormalizedTangentsForTransformAndMorph()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2],
            [0, 0, 0, 0, 0, 0, 8, 0, 0, -4, 0, 0, 4, 0, 0, 0, 0, 0], SceneInterpolation.Hermite);
        var morph = new SceneMorphTrack(0, 1, [0, 2], [0, 0, 8, -4, 4, 0], SceneInterpolation.Hermite);
        var source = Single([
            new SceneAnimation("normalized", [morph], transformTracks: [track]),
            new SceneAnimation("per second",
                [new SceneMorphTrack(0, 1, morph.Times, morph.Weights, SceneInterpolation.CubicSpline)],
                transformTracks:
                [new SceneTransformTrack(0, track.Property, track.Times, track.Values, SceneInterpolation.CubicSpline)])
        ], MorphMesh());
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Near(new Vector3(3.5f, 0, 3.5f), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 1, .5f)], 1, token);
        Near(new Vector3(1.75f, 0, 1.75f), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateClip(pose, 1, 1, token);
        Near(new Vector3(5, 0, 5), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(8, track.Values[6]);
        Assert.Equal(-4, morph.Weights[3]);
    }

    /// <summary>
    ///     Unequal spacing and distinct continuity/bias drive analytic scalar and vector curves from one existing
    ///     controller clock.
    /// </summary>
    [Fact]
    public void TbcUsesNamedParametersUnequalIntervalsAndExplicitBoundaries()
    {
        var token = TestContext.Current.CancellationToken;
        SceneTbcParameters[] parameters = [new(0, 0, 0), new(.2f, .5f, -.25f), new(0, 0, 0)];
        var clock = new SceneAnimationClock(2, 0, 0, 2, SceneAnimationCycle.Clamp);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1.25f, 2],
            [1, 0, 0, 4, 0, 0, -2, 0, 0], SceneInterpolation.Tbc, clock,
            tbcParameters: parameters, tbcEndpoints: new SceneTbcEndpointTangents([3, 0, 0], [-6, 0, 0]));
        var morph = new SceneMorphTrack(0, 1, track.Times, [1, 4, -2], SceneInterpolation.Tbc, clock,
            parameters, new SceneTbcEndpointTangents([3], [-6]));
        var evaluator =
            new ScenePoseEvaluator(
                Single([new SceneAnimation("source", [morph], transformTracks: [track])], MorphMesh()), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .3125f, token);
        Near(new Vector3(3.5078125f, 0, 3.5078125f), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateClip(pose, 0, .8125f, token);
        Near(new Vector3(1.7359375f, 0, 1.7359375f), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .3125f, .5f)], .3125, token);
        Near(new Vector3(1.75390625f, 0, 1.75390625f), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateClip(pose, 0, .3125f, token);
        Near(new Vector3(3.5078125f, 0, 3.5078125f), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(.5f, track.TbcParameters![1].Continuity);
        Assert.Equal(-.25f, track.TbcParameters[1].Bias);
    }

    /// <summary>Single-key source curves hold the authored value; unused tangents and TBC parameters never invent motion.</summary>
    /// <param name="tbc">Whether the source declares TBC rather than normalized Hermite.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneKeyHoldsWithoutInventingEndpointSamples(bool tbc)
    {
        var token = TestContext.Current.CancellationToken;
        var track = tbc
            ? new SceneTransformTrack(0, SceneTransformProperty.Translation, [1], [7, 0, 0], SceneInterpolation.Tbc,
                tbcParameters: [new SceneTbcParameters(2, 3, 4)])
            : new SceneTransformTrack(0, SceneTransformProperty.Translation, [1],
                [99, 99, 99, 7, 0, 0, -99, -99, -99], SceneInterpolation.Hermite);
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("held", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        foreach (var time in new[] { 0f, 1, 10 })
        {
            evaluator.EvaluateClip(pose, 0, time, token);
            Near(new Vector3(7, 0, 0), pose.GetWorldPositions(0).Span[0]);
        }
    }

    /// <summary>Hermite quaternion components normalize only after interpolation without claiming NIF Squad semantics.</summary>
    [Fact]
    public void HermiteQuaternionComponentsNormalizeTheSampleOnly()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
        [
            0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0
        ], SceneInterpolation.Hermite);
        var evaluator = new ScenePoseEvaluator(Single([new SceneAnimation("components", [], transformTracks: [track])]),
            token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(1, track.Values[7]);
        Assert.Equal(1, track.Values[18]);
    }

    /// <summary>
    ///     Nonrepresentable TBC derivatives and canceled sampling leave the last published geometry and source identity
    ///     intact.
    /// </summary>
    [Fact]
    public void TbcFailureAndCancellationRetainPublishedPose()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1, 2],
            [0, 0, 0, 1, 0, 0, 2, 0, 0], SceneInterpolation.Tbc,
            tbcParameters:
            [
                new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(float.MaxValue, float.MaxValue, float.MaxValue),
                new SceneTbcParameters(0, 0, 0)
            ],
            tbcEndpoints: new SceneTbcEndpointTangents([1, 0, 0], [1, 0, 0]));
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("invalid sample", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var version = pose.Version;
        var points = pose.GetWorldPositions(0).ToArray();
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 0, .5f, token));
        Assert.Throws<ArithmeticException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .5f)], .5, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 0, canceled.Token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(points, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>Supplies one real morph target whose scalar weight is directly visible in world Z.</summary>
    /// <returns>A triangle with one full-domain unit-Z target and no inferred rest weights.</returns>
    private static SceneMesh MorphMesh()
    {
        return Triangle(targets:
            [new SceneMorphTarget("height", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])]);
    }
}
