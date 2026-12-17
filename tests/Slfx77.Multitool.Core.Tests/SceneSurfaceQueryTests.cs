using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks posed geometric ground/ceiling queries independently of camera physics.</summary>
public sealed class SceneSurfaceQueryTests
{
    /// <summary>Source order, duplicate labels and opposite winding cannot replace the nearest actual surface.</summary>
    [Fact]
    public void NearestSurfacePreservesClosedSegmentAndWorldPlacement()
    {
        var (_, pose) = Rest(Scene([Triangle(7), Triangle(reverse: true)],
            [Matrix4x4.Identity, Matrix4x4.CreateTranslation(20, 0, 0)]));
        var query = new SceneSurfaceQuery(pose, 4, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(0, 0, -2),
            query.Nearest(pose, Vector3.Zero, -Vector3.UnitZ * 3, 2, TestContext.Current.CancellationToken));
        Assert.Null(query.Nearest(pose, Vector3.Zero, -Vector3.UnitZ, 1, TestContext.Current.CancellationToken));
        Assert.Null(query.Nearest(pose, new Vector3(10, 0, 0), -Vector3.UnitZ, 10,
            TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(20, 0, -7),
            query.Nearest(pose, new Vector3(20, 0, -10), Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(0, 0, -2),
            query.Nearest(pose, new Vector3(0, 0, -2), -Vector3.UnitZ, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Alternating pose banks with equal local versions invalidate cached bounds by workspace identity.</summary>
    [Fact]
    public void CurrentAnimatedSurfaceAndBoundsFollowThePublishedPair()
    {
        var source = new ModelDocument("fixture", "floor", [new SceneDefinition("floor", [0])],
            [new SceneNode("floor", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("floor", [Triangle(0)])], animations:
            [
                new SceneAnimation("move", [],
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation,
                            [0, 1], [0, 0, -2, 10, 0, -4])
                    ])
            ]);
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var samples = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(samples, 0, 0, TestContext.Current.CancellationToken);
        var query = new SceneSurfaceQuery(samples.Pose, 1, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(0, 0, -2),
            query.Nearest(samples.Pose, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        var firstPose = samples.Pose;
        var firstVersion = firstPose.Version;
        evaluator.EvaluateClip(samples, 0, 1, TestContext.Current.CancellationToken);
        Assert.NotSame(firstPose, samples.Pose);
        Assert.Equal(firstVersion, samples.Pose.Version);
        Assert.Null(
            query.Nearest(samples.Pose, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(10, 0, -4),
            query.Nearest(samples.Pose, new Vector3(10, 0, 0), -Vector3.UnitZ, 10,
                TestContext.Current.CancellationToken));
        evaluator.EvaluateClip(samples, 0, 0, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(0, 0, -2),
            query.Nearest(samples.Pose, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
    }

    /// <summary>Complete-domain budgets, cancellation and source identity fail explicitly without corrupting the next query.</summary>
    [Fact]
    public void RejectedQueriesLeaveTheCurrentSourceUsable()
    {
        var source = Scene([Triangle(), Triangle(4)]);
        var (_, pose) = Rest(source);
        Assert.Throws<InvalidOperationException>(() =>
            new SceneSurfaceQuery(pose, 1, TestContext.Current.CancellationToken));
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            query.Nearest(pose, Vector3.Zero, -Vector3.UnitZ, 10, cancellation.Token));
        var (_, other) = Rest(Scene([Triangle(), Triangle(4)]));
        Assert.Throws<ArgumentException>(() =>
            query.Nearest(other, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(0, 0, -2),
            query.Nearest(pose, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            query.Nearest(pose, Vector3.Zero, Vector3.Zero, 10, TestContext.Current.CancellationToken));
    }
}
