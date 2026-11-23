using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks independent clock publication through the actual paired position/normal evaluator.</summary>
public sealed class SceneSamplePresentationTimeTests
{
    /// <summary>Each complete sample carries the independent double time while the normal channel keeps clip-local time.</summary>
    [Fact]
    public void SamplePairRetainsIndependentTimeAndLegacyOverload()
    {
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(),
            cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(sample, 0, .1f, 1.10000000001, TestContext.Current.CancellationToken);
        Assert.Equal(.1f, sample.Pose.SampleTimeSeconds);
        Assert.Equal(1.10000000001, sample.Pose.PresentationTimeSeconds);
        Assert.Equal(.1f, sample.Normals.SampleTimeSeconds);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        evaluator.EvaluateClip(sample, 0, .25f, TestContext.Current.CancellationToken);
        Assert.Equal(.25d, sample.Pose.PresentationTimeSeconds);
        evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
        Assert.Equal(0d, sample.Pose.PresentationTimeSeconds);
        Assert.Equal(0f, sample.Pose.SampleTimeSeconds);
        Assert.Equal(0f, sample.Normals.SampleTimeSeconds);
    }

    /// <summary>
    ///     A canceled, invalid or arithmetically failed request leaves the active pair, vectors and independent time
    ///     intact.
    /// </summary>
    /// <param name="failure">The real evaluator failure boundary.</param>
    [Theory]
    [InlineData("cancel")]
    [InlineData("invalid")]
    [InlineData("arithmetic")]
    public void FailedPairPreservesPresentationTimeAndVectors(string failure)
    {
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(),
            cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(sample, 0, .25f, 1.1, TestContext.Current.CancellationToken);
        var pose = sample.Pose;
        var normals = sample.Normals;
        var revision = sample.Revision;
        var positions = pose.GetWorldPositions(0).ToArray();
        var directions = normals.GetWorldNormals(0).ToArray();
        if (failure == "cancel")
        {
            Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(sample, 0, .5f, 2.5,
                new CancellationToken(true)));
        }
        else if (failure == "invalid")
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateClip(sample, 0, .5f, double.NaN,
                TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(sample, 1, 1, 2.5,
                TestContext.Current.CancellationToken));
        }

        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(revision, sample.Revision);
        Assert.Equal(.25f, sample.Pose.SampleTimeSeconds);
        Assert.Equal(1.1d, sample.Pose.PresentationTimeSeconds);
        Assert.Equal(positions, sample.Pose.GetWorldPositions(0).ToArray());
        Assert.Equal(directions, sample.Normals.GetWorldNormals(0).ToArray());
    }
}
