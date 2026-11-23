using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks independent presentation time through real pose publication and flipbook visibility.</summary>
public sealed class ScenePresentationTimeTests
{
    /// <summary>A one-second clip can wrap while an unrelated 0.8192-second flipbook keeps its absolute clock.</summary>
    [Fact]
    public void ClipWrapAndReverseSeekDoNotResetFlipbookPhase()
    {
        var document = Document();
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var frame = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, .1f, 100), 1);
        evaluator.EvaluateClip(pose, 0, .1f, 1.1d, TestContext.Current.CancellationToken);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        Assert.Equal(.1f, pose.SampleTimeSeconds);
        Assert.Equal(1.1d, pose.PresentationTimeSeconds);
        Assert.Equal(1f, pose.AuthoredDurationSeconds);
        Assert.Equal(1f, pose.WorldMatrices.Span[8].M41);
        AssertVisible(presentation, 2);
        evaluator.EvaluateClip(pose, 0, .1f, .1d, TestContext.Current.CancellationToken);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        AssertVisible(presentation, 0);
        Assert.Equal(1f, pose.WorldMatrices.Span[8].M41);
        evaluator.EvaluateClip(pose, 0, .1f, 1.1d, TestContext.Current.CancellationToken);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        AssertVisible(presentation, 2);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        Assert.Equal(0f, pose.SampleTimeSeconds);
        Assert.Equal(0d, pose.PresentationTimeSeconds);
        Assert.Equal(0f, pose.WorldMatrices.Span[8].M41);
        AssertVisible(presentation, 0);
    }

    /// <summary>The original overload retains its exact Float32 time for both clocks, including period-endpoint wrapping.</summary>
    [Fact]
    public void ExistingOverloadKeepsSharedTimeConvention()
    {
        var document = Document();
        var (evaluator, pose) = Rest(document);
        const float time = .8192f;
        evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
        Assert.Equal(time, pose.SampleTimeSeconds);
        Assert.Equal(time, pose.PresentationTimeSeconds);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, .1f, 100), 1), TestContext.Current.CancellationToken);
        AssertVisible(presentation, 0);
        Assert.Equal(.8192d, document.Nodes[0].Presentation!.Flipbook!.PeriodSeconds);
    }

    /// <summary>
    ///     Rejected times, cancellation and numeric failure retain the same complete bank and both previously published
    ///     times.
    /// </summary>
    /// <param name="failure">The independent failure boundary to exercise.</param>
    [Theory]
    [InlineData("negative")]
    [InlineData("nan")]
    [InlineData("infinity")]
    [InlineData("cancel")]
    [InlineData("arithmetic")]
    public void FailedSamplingDoesNotPublishEitherClock(string failure)
    {
        var (evaluator, pose) = Rest(Document());
        evaluator.EvaluateClip(pose, 0, .1f, 1.1d, TestContext.Current.CancellationToken);
        var version = pose.Version;
        var local = pose.LocalMatrices.ToArray();
        var world = pose.WorldMatrices.ToArray();
        var positions = pose.Instances.Select((_, index) => pose.GetWorldPositions(index).ToArray()).ToArray();
        if (failure == "cancel")
        {
            Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, .5f, 2.5,
                new CancellationToken(true)));
        }
        else if (failure == "arithmetic")
        {
            Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 1, 1, 2.5,
                TestContext.Current.CancellationToken));
        }
        else
        {
            var time = failure switch { "negative" => -1d, "nan" => double.NaN, _ => double.PositiveInfinity };
            Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateClip(pose, 0, .5f, time,
                TestContext.Current.CancellationToken));
        }

        Assert.Equal(version, pose.Version);
        Assert.Equal(.1f, pose.SampleTimeSeconds);
        Assert.Equal(1.1d, pose.PresentationTimeSeconds);
        Assert.Equal(local, pose.LocalMatrices.ToArray());
        Assert.Equal(world, pose.WorldMatrices.ToArray());
        for (var index = 0; index < positions.Length; index++)
        {
            Assert.Equal(positions[index], pose.GetWorldPositions(index).ToArray());
        }
    }

    /// <summary>Checks all eight frame masks against one independently expected frame ordinal.</summary>
    /// <param name="presentation">The current complete camera presentation.</param>
    /// <param name="expected">The independently calculated active frame.</param>
    private static void AssertVisible(ScenePresentationWorkspace presentation, int expected)
    {
        for (var index = 0; index < 8; index++)
        {
            Assert.Equal(index == expected, presentation.IsVisible(index));
        }
    }

    /// <summary>Creates eight frames under one animated parent, with an explicit one-second clip and a separate overflow clip.</summary>
    /// <returns>An immutable real scene whose two timing intervals do not divide each other.</returns>
    private static ModelDocument Document()
    {
        var nodes = Enumerable.Range(0, 8).Select(index => new SceneNode("frame", Matrix4x4.Identity,
                meshIndex: 0,
                presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("group", index, 8, .8192))))
            .ToList();
        nodes.Add(new SceneNode("moving parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
            Enumerable.Range(0, 8)));
        return new ModelDocument("fixture", "clocks", [new SceneDefinition("scene", [8])], nodes,
            [new SceneMesh("shared", [Triangle(extent: 2)])], animations:
            [
                new SceneAnimation("one second", [], transformTracks:
                    [new SceneTransformTrack(8, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 10, 0, 0])],
                    durationSeconds: 1),
                new SceneAnimation("overflow", [], transformTracks:
                    [new SceneTransformTrack(8, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, float.MaxValue, 1, 1])])
            ]);
    }
}
