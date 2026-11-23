using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks coherent positions, normals and layer identity through shared sample publication.</summary>
public sealed class SceneSampleLayerTests
{
    /// <summary>A blend keeps normal matrices coherent with the final geometry and restores rest without accumulation.</summary>
    [Fact]
    public void LayeredPairPublishesGeometryNormalsAndClocksTogether()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(), cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        SceneAnimationLayer[] layers = [new(0, 0), new(0, 1)];
        evaluator.EvaluateLayers(sample, layers, 8.125, token);
        Assert.Equal(new Vector3(1, 0, 0), sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(Vector3.UnitX, sample.Normals.GetWorldNormals(0).Span[1]);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        Assert.True(sample.Normals.IsLayeredPose);
        Assert.Equal(layers, sample.Pose.AnimationLayers);
        Assert.Equal(8.125, sample.Pose.PresentationTimeSeconds);
        evaluator.EvaluateRest(sample, token);
        Assert.False(sample.Normals.IsLayeredPose);
        Assert.Empty(sample.Pose.AnimationLayers);
        Assert.Equal(new Vector3(2, 0, 0), sample.Pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>A failed or canceled blend cannot replace the active pose/normal pair or its submitted layer identities.</summary>
    /// <param name="failure">The production validation or deformation failure to exercise.</param>
    [Theory]
    [InlineData("cancel")]
    [InlineData("clip")]
    [InlineData("arithmetic")]
    public void FailedBlendKeepsThePreviousCompleteSample(string failure)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(), cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(sample, [new SceneAnimationLayer(0, .25f)], 3.25, token);
        var pose = sample.Pose;
        var normals = sample.Normals;
        var revision = sample.Revision;
        var positions = pose.GetWorldPositions(0).ToArray();
        if (failure == "cancel")
        {
            Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateLayers(sample,
                [new SceneAnimationLayer(0, 1)], 4, new CancellationToken(true)));
        }
        else if (failure == "clip")
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateLayers(sample,
                [new SceneAnimationLayer(2, 1)], 4, token));
        }
        else
        {
            Assert.Throws<ArithmeticException>(() => evaluator.EvaluateLayers(sample,
                [new SceneAnimationLayer(1, 1)], 4, token));
        }

        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(revision, sample.Revision);
        Assert.Equal(positions, sample.Pose.GetWorldPositions(0).ToArray());
        Assert.Equal(3.25, sample.Pose.PresentationTimeSeconds);
        Assert.Equal(new SceneAnimationLayer(0, .25f), Assert.Single(sample.Pose.AnimationLayers));
    }

    /// <summary>An empty blend advances presentation effects while retaining rest geometry.</summary>
    [Fact]
    public void EmptyLayerSetKeepsIndependentPresentationTime()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(), cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(sample, [], 7.5, token);
        Assert.True(sample.Pose.IsLayeredPose);
        Assert.Equal(7.5, sample.Pose.PresentationTimeSeconds);
        Assert.Empty(sample.Pose.AnimationLayers);
        Assert.Equal(new Vector3(2, 0, 0), sample.Pose.GetWorldPositions(0).Span[1]);
    }
}
