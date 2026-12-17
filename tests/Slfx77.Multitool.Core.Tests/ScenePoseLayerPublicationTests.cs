using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Layer admission, numeric budgets and atomic publication preserve existing borrowed poses on failure.</summary>
public sealed class ScenePoseLayerPublicationTests
{
    /// <summary>Conflicting matrix/component ownership rejects before publication; zero-weight conflicts contribute nothing.</summary>
    [Fact]
    public void ConflictingMatrixAndComponentsRejectInAdmissionAndSampling()
    {
        var source = Single(
        [
            new SceneAnimation("matrix", [], matrixTracks:
            [
                new SceneMatrixTrack(0, [0], [Matrix4x4.CreateTranslation(20, 0, 0)],
                    SceneMatrixInterpolation.LinearClamped)
            ]),
            new SceneAnimation("component", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0], [2, 2, 2])])
        ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0)], 7, TestContext.Current.CancellationToken);
        var matrices = pose.LocalMatrices;
        var layers = pose.AnimationLayers;
        SceneAnimationLayer[] conflict = [new(0, 0), new(1, 0)];
        Assert.Throws<NotSupportedException>(() =>
            ScenePoseEvaluator.ValidateLayers(source, conflict, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() =>
            evaluator.EvaluateLayers(pose, conflict, 8, TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Equal(7, pose.PresentationTimeSeconds);
        Assert.Equal(20, matrices.Span[0].M41);
        Assert.Equal(new SceneAnimationLayer(0, 0), Assert.Single(layers));
        ScenePoseEvaluator.ValidateLayers(source, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0, 0)],
            TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0, 0)], 9,
            TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(21, 0, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Independent matrix and component targets remain legal and compose through the existing hierarchy.</summary>
    [Fact]
    public void MatrixParentAndComponentChildComposeWithoutConflict()
    {
        var source = new ModelDocument("fixture", "hierarchy", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("parent", Matrix4x4.Identity, [1]),
                new SceneNode("child", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)
            ], [Triangle()],
            animations:
            [
                new SceneAnimation("matrix", [], matrixTracks:
                [
                    new SceneMatrixTrack(0, [0], [Matrix4x4.CreateTranslation(20, 0, 0)],
                        SceneMatrixInterpolation.LinearClamped)
                ]),
                new SceneAnimation("component", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Scale, [0], [2, 2, 2])])
            ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        SceneAnimationLayer[] layers = [new(0, 0), new(1, 0)];
        ScenePoseEvaluator.ValidateLayers(source, layers, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, layers, 1, TestContext.Current.CancellationToken);
        Near(new Vector3(22, 0, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>
    ///     The complete workspace budget includes two layer arrays, ownership flags, per-property weights and morph
    ///     scratch.
    /// </summary>
    [Fact]
    public void AnimatedPayloadBudgetIncludesEveryNumericScratchBank()
    {
        var target = new SceneMorphTarget("face", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = Single([new SceneAnimation("morph", [new SceneMorphTrack(0, 1, [0], [1])])],
            Triangle(targets: [target]));
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        // Two banks each contain: 168 node bytes, 36 positions, 12 layer bytes, 40 blend weights,
        // one ownership byte, four morph-output bytes and four morph-scratch bytes.
        Assert.Equal(530, pose.BufferByteCount);
        Assert.Equal(1, pose.MaxAnimationLayers);
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.CreateWorkspace(0, 529, TestContext.Current.CancellationToken));
        var expanded = evaluator.CreateWorkspace(0, 554, TestContext.Current.CancellationToken, 2);
        Assert.Equal(554, expanded.BufferByteCount);
        Assert.Equal(2, expanded.MaxAnimationLayers);
        evaluator.EvaluateLayers(expanded, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(0, 0)], 1,
            TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.CreateWorkspace(0, 1000,
            TestContext.Current.CancellationToken, 0));
    }

    /// <summary>Invalid layer requests and exceeded capacity cannot replace a completed sample or its copied identity.</summary>
    /// <param name="time">Candidate clip-local sample time.</param>
    /// <param name="weight">Candidate layer weight.</param>
    [Theory]
    [InlineData(-1, 1)]
    [InlineData(float.NaN, 1)]
    [InlineData(float.PositiveInfinity, 1)]
    [InlineData(0, -1)]
    [InlineData(0, float.NaN)]
    [InlineData(0, float.PositiveInfinity)]
    public void InvalidLayerValuesLeavePublishedIdentityUntouched(float time, float weight)
    {
        var source = Single([
            new SceneAnimation("clip", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [2, 0, 0])])
        ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 3)], 4, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateLayers(pose,
            [new SceneAnimationLayer(0, time, weight)], 5, TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Equal(new SceneAnimationLayer(0, 3), Assert.Single(pose.AnimationLayers));
        Assert.Equal(4, pose.PresentationTimeSeconds);
        Assert.Equal(new Vector3(3, 0, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Cancellation, capacity, foreign ownership and invalid clocks are rejected without losing the previous result.</summary>
    [Fact]
    public void CanceledOrInvalidRequestsDoNotAdvancePublication()
    {
        var source = Single([
            new SceneAnimation("clip", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [2, 0, 0])])
        ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 3)], 4, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 4)], 5, canceled.Token));
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateLayers(pose,
            [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(0, 1)], 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(1, 0)], 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.EvaluateLayers(pose, [], double.NaN, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            new ScenePoseEvaluator(source).EvaluateLayers(pose, [], 0, TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Equal(new SceneAnimationLayer(0, 3), Assert.Single(pose.AnimationLayers));
    }

    /// <summary>A failure during final deformation cannot publish earlier modified nodes or replace the layer list.</summary>
    [Fact]
    public void LateDeformationFailureRetainsPriorNumericAndLayerViews()
    {
        var target = new SceneMorphTarget("overflow", [new Vector3(float.MaxValue, 0, 0), Vector3.Zero, Vector3.Zero]);
        var source = new ModelDocument("fixture", "failure", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("first", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
                new SceneNode("second", Matrix4x4.Identity, meshIndex: 1)
            ], [Triangle(), Triangle(targets: [target])], animations:
            [
                new SceneAnimation("translation", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [99, 0, 0])]),
                new SceneAnimation("bad morph", [new SceneMorphTrack(1, 1, [0], [2])])
            ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f)], 3, TestContext.Current.CancellationToken);
        var positions = pose.GetWorldPositions(0);
        var layers = pose.AnimationLayers;
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateLayers(pose,
            [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0)], 4, TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Equal(49.5f, positions.Span[0].X);
        Assert.Equal(new SceneAnimationLayer(0, 0, .5f), Assert.Single(layers));
        Assert.Equal(3, pose.PresentationTimeSeconds);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.False(pose.IsLayeredPose);
        Assert.Empty(pose.AnimationLayers);
    }

    /// <summary>Empty layer evaluation keeps an independent effect clock and exact authored rest matrices.</summary>
    [Fact]
    public void EmptyLayersPublishRestGeometryWithAnExplicitLayeredClock()
    {
        var evaluator = new ScenePoseEvaluator(Single());
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [], 123.5, TestContext.Current.CancellationToken);
        Assert.True(pose.IsLayeredPose);
        Assert.Empty(pose.AnimationLayers);
        Assert.Equal(123.5, pose.PresentationTimeSeconds);
        Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[0]);
    }
}
