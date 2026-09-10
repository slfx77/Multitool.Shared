using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks owner identity, checked allocation and preservation of the last complete sample after failure.</summary>
public sealed class ScenePosePublicationTests
{
    /// <summary>An arithmetic failure after earlier instances were written cannot publish their partial new pose.</summary>
    [Fact]
    public void LateDeformationFailureLeavesBorrowedPublishedViewsAndVersionUnchanged()
    {
        var target = new SceneMorphTarget("same", Enumerable.Repeat(new Vector3(float.MaxValue, 0, 0), 3));
        var source = new SceneDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
             new SceneNode("same", Matrix4x4.Identity, meshIndex: 1)], [Triangle(), Triangle(targets: [target])],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(1, 1, [0, 1], [0, 2])],
                transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 99, 0, 0])])]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(pose.HasPose);
        Assert.Empty(pose.LocalMatrices.ToArray());
        Assert.Throws<InvalidOperationException>(() => pose.GetWorldPositions(0));
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        var matrices = pose.LocalMatrices;
        var positions = pose.GetWorldPositions(0);
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 0, 1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Null(pose.ClipIndex);
        Assert.Equal(Matrix4x4.Identity, matrices.Span[0]);
        Assert.Equal(Vector3.UnitX, positions.Span[1]);
        Assert.Equal(0, pose.GetMorphWeights(1).Span[0]);
        evaluator.EvaluateClip(pose, 0, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, pose.Version);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Cancellation and wrong-owner requests leave the exact current pose available for reuse.</summary>
    [Fact]
    public void CancellationAndForeignWorkspaceAreRejectedWithoutPublication()
    {
        var source = Single([new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 2, 0, 0])])]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .5f, cancellationToken: TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 1, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.CreateWorkspace(0, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => new ScenePoseEvaluator(source, canceled.Token));
        Assert.Throws<ArgumentException>(() => new ScenePoseEvaluator(source, cancellationToken: TestContext.Current.CancellationToken).EvaluateRest(pose, TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Equal(.5f, pose.SampleTimeSeconds);
        Assert.Equal(new Vector3(2, 0, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, pose.Version);
    }

    /// <summary>The payload budget accounts for both banks and rejects even one byte below the exact required amount.</summary>
    [Fact]
    public void ExactPayloadBudgetIncludesBothInstanceBuffers()
    {
        var evaluator = new ScenePoseEvaluator(Single());
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        // Two banks: one local+world matrix and authored TRS (64+64+40), plus three float3 positions.
        Assert.Equal(408, pose.BufferByteCount);
        Assert.Throws<InvalidOperationException>(() => evaluator.CreateWorkspace(0, 407, cancellationToken: TestContext.Current.CancellationToken));
        var exact = evaluator.CreateWorkspace(0, 408, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(exact, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(Vector3.UnitX, exact.GetWorldPositions(0).Span[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.CreateWorkspace(0, -1, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A mathematically zero cubic quaternion is reported rather than silently replaced with identity.</summary>
    [Fact]
    public void UndefinedCubicRotationDoesNotReplaceLastPose()
    {
        var source = Single([new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
                [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0,
                 0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0], SceneInterpolation.CubicSpline)])]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 0, 1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Invalid absolute times are admission errors, including infinities and negative values.</summary>
    /// <param name="seconds">The rejected absolute time.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void InvalidSampleTimesDoNotAdvanceVersion(float seconds)
    {
        var evaluator = new ScenePoseEvaluator(Single([new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [0, 0, 0])])]));
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateClip(pose, 0, seconds, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
    }
}
