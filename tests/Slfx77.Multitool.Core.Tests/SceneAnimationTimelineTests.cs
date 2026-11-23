// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks independently timed clips against actual composed poses, bounded ownership and caller-owned clocks.</summary>
public sealed class SceneAnimationTimelineTests
{
    /// <summary>Float32 rounding immediately before an independent loop boundary cannot sample the excluded endpoint.</summary>
    [Fact]
    public void LoopRoundingRemainsInsideTheInterval()
    {
        var timeline = new SceneAnimationTimeline(Source(), [new SceneAnimationTimelineClip(0, 1, true)],
            TestContext.Current.CancellationToken);
        var layers = new SceneAnimationLayer[1];
        timeline.Sample(double.BitDecrement(1), layers, TestContext.Current.CancellationToken);
        Assert.Equal(MathF.BitDecrement(1), layers[0].TimeSeconds);
        timeline.Sample(1, layers, TestContext.Current.CancellationToken);
        Assert.Equal(0, layers[0].TimeSeconds);
    }

    /// <summary>Two placed actors loop at their own ends, and seeking backward reconstructs the same geometry.</summary>
    [Fact]
    public void ComposedPlacementsLoopIndependentlyAndReplayWithoutAccumulation()
    {
        var token = TestContext.Current.CancellationToken;
        var composition = ModelSceneComposer.Compose("actors",
            [
                new ModelScenePlacement("short", Source(duration: 1), Matrix4x4.CreateTranslation(10, 0, 0)),
                new ModelScenePlacement("long", Source(duration: 2), Matrix4x4.CreateTranslation(20, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: token);
        var first = composition.Placements[0];
        var second = composition.Placements[1];
        var timeline = new SceneAnimationTimeline(composition.Document,
        [
            new SceneAnimationTimelineClip(first.AnimationOffset, 1, true),
            new SceneAnimationTimelineClip(second.AnimationOffset, 2, true)
        ], token);
        var evaluator = new ScenePoseEvaluator(composition.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var layers = new SceneAnimationLayer[2];

        timeline.Sample(1.5, layers, token);
        Assert.Equal(new SceneAnimationLayer(first.AnimationOffset, .5f), layers[0]);
        Assert.Equal(new SceneAnimationLayer(second.AnimationOffset, 1.5f), layers[1]);
        evaluator.EvaluateLayers(pose, layers, 1.5, token);
        Assert.Equal(12, pose.WorldMatrices.Span[first.NodeOffset].Translation.X);
        Assert.Equal(26, pose.WorldMatrices.Span[second.NodeOffset].Translation.X);
        var positions = pose.Instances.Select((_, index) => pose.GetWorldPositions(index).ToArray()).ToArray();
        Assert.Equal(2, positions.Length);

        timeline.Sample(.25, layers, token);
        evaluator.EvaluateLayers(pose, layers, .25, token);
        Assert.Equal(11, pose.WorldMatrices.Span[first.NodeOffset].Translation.X);
        Assert.Equal(21, pose.WorldMatrices.Span[second.NodeOffset].Translation.X);
        timeline.Sample(2, layers, token);
        evaluator.EvaluateLayers(pose, layers, 2, token);
        Assert.Equal(10, pose.WorldMatrices.Span[first.NodeOffset].Translation.X);
        Assert.Equal(20, pose.WorldMatrices.Span[second.NodeOffset].Translation.X);

        timeline.Sample(1.5, layers, token);
        evaluator.EvaluateLayers(pose, layers, 1.5, token);
        for (var index = 0; index < positions.Length; index++)
        {
            Assert.Equal(positions[index], pose.GetWorldPositions(index).ToArray());
        }

        Assert.Equal(1.5, pose.PresentationTimeSeconds);
    }

    /// <summary>Explicit playback intervals override clip metadata; an absent interval forwards absolute time unchanged.</summary>
    [Fact]
    public void ExplicitIntervalsClampOrLoopWithoutInferringAuthoredDuration()
    {
        var timeline = new SceneAnimationTimeline(Source(4, 2),
        [
            new SceneAnimationTimelineClip(0, 1), new SceneAnimationTimelineClip(1, null),
            new SceneAnimationTimelineClip(2, 0), new SceneAnimationTimelineClip(3, 3, true)
        ], TestContext.Current.CancellationToken);
        var layers = new SceneAnimationLayer[4];
        timeline.Sample(4.5, layers, TestContext.Current.CancellationToken);
        Assert.Equal(
        [
            new SceneAnimationLayer(0, 1), new SceneAnimationLayer(1, 4.5f), new SceneAnimationLayer(2, 0),
            new SceneAnimationLayer(3, 1.5f)
        ], layers);
    }

    /// <summary>Configured weights reach the pose mixer without losing zero-weight identity or the authored rest remainder.</summary>
    /// <param name="weight">Normal contribution of the sampled translation.</param>
    /// <param name="expectedX">Independent weighted position halfway through the four-unit clip.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(.25f, .5f)]
    [InlineData(1, 2)]
    public void WeightsReachActualPoseEvaluation(float weight, float expectedX)
    {
        var source = Source();
        var token = TestContext.Current.CancellationToken;
        var timeline =
            new SceneAnimationTimeline(source, [new SceneAnimationTimelineClip(0, 1, weight: weight)], token);
        var layers = new SceneAnimationLayer[1];
        timeline.Sample(.5, layers, token);
        Assert.Equal(new SceneAnimationLayer(0, .5f, weight), Assert.Single(layers));
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose, layers, .5, token);
        Assert.Equal(expectedX, pose.GetWorldPositions(0).Span[0].X);
    }

    /// <summary>
    ///     The descriptor list is copied while the exact immutable document and caller-owned sample buffer remain
    ///     reusable.
    /// </summary>
    [Fact]
    public void SnapshotsSelectionInCallerOrderAndDoesNotRetainSampleStorage()
    {
        var source = Source(2);
        var first = new SceneAnimationTimelineClip(1, 2, true, .25f);
        var second = new SceneAnimationTimelineClip(0, null);
        var selection = new List<SceneAnimationTimelineClip> { first, second };
        var timeline = new SceneAnimationTimeline(source, selection, TestContext.Current.CancellationToken);
        selection.Clear();
        selection.Add(new SceneAnimationTimelineClip(0, 0));
        Assert.Same(source, timeline.Document);
        Assert.Equal([first, second], timeline.Clips);
        Assert.Equal(1, second.Weight);
        Assert.False(second.Loop);
        Assert.Null(second.IntervalEndSeconds);

        var buffer = new SceneAnimationLayer[2];
        timeline.Sample(2.5, buffer, TestContext.Current.CancellationToken);
        var original = buffer.ToArray();
        Array.Fill(buffer, new SceneAnimationLayer(99, 99));
        timeline.Sample(2.5, buffer, TestContext.Current.CancellationToken);
        Assert.Equal(original, buffer);
        Assert.Equal(new SceneAnimationLayer(1, .5f, .25f), buffer[0]);
        Assert.Equal(new SceneAnimationLayer(0, 2.5f), buffer[1]);
    }

    /// <summary>Invalid index, interval and weight domains are rejected before descriptors enter a timeline.</summary>
    /// <param name="index">Requested document-relative index.</param>
    /// <param name="end">Requested finite nonnegative interval end, when present.</param>
    /// <param name="loop">Whether a positive interval is required for repetition.</param>
    /// <param name="weight">Requested finite nonnegative blend weight.</param>
    [Theory]
    [InlineData(-1, 1f, false, 1f)]
    [InlineData(0, -1f, false, 1f)]
    [InlineData(0, float.NaN, false, 1f)]
    [InlineData(0, float.PositiveInfinity, false, 1f)]
    [InlineData(0, float.NegativeInfinity, false, 1f)]
    [InlineData(0, 1f, false, -1f)]
    [InlineData(0, 1f, false, float.NaN)]
    [InlineData(0, 1f, false, float.PositiveInfinity)]
    [InlineData(0, 1f, false, float.NegativeInfinity)]
    public void RejectsInvalidDescriptorDomains(int index, float? end, bool loop, float weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationTimelineClip(index, end, loop, weight));
    }

    /// <summary>Looping requires an explicit positive end instead of inferring a period from the source keys.</summary>
    [Fact]
    public void RejectsLoopingWithoutPositiveInterval()
    {
        Assert.Throws<ArgumentException>(() => new SceneAnimationTimelineClip(0, null, true));
        Assert.Throws<ArgumentException>(() => new SceneAnimationTimelineClip(0, 0, true));
    }

    /// <summary>Selection admission uses exact indices, rejects duplicates and nulls, and permits no selected clips.</summary>
    [Fact]
    public void RejectsInvalidSelectionsAndAcceptsEmptyTimeline()
    {
        var source = Source();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => new SceneAnimationTimeline(null!, [], token));
        Assert.Throws<ArgumentNullException>(() => new SceneAnimationTimeline(source, null!, token));
        Assert.Throws<ArgumentNullException>(() => new SceneAnimationTimeline(source, [null!], token));
        Assert.Throws<ArgumentException>(() => new SceneAnimationTimeline(source,
            [new SceneAnimationTimelineClip(0, 1), new SceneAnimationTimelineClip(0, 2)], token));
        Assert.Throws<ArgumentException>(() =>
            new SceneAnimationTimeline(source, [new SceneAnimationTimelineClip(1, 1)], token));
        var empty = new SceneAnimationTimeline(source, [], token);
        Assert.Empty(empty.Clips);
        empty.Sample(double.MaxValue, [], token);
    }

    /// <summary>The row limit admits its exact boundary and stops a lazy producer at the first excess item with disposal.</summary>
    [Fact]
    public void BoundsLazySelectionEnumerationAndDisposesProducer()
    {
        var count = SceneAnimationTimeline.MaximumClips;
        Assert.Equal(4096, count);
        var source = Source(count + 1);
        var observed = 0;
        var disposed = false;
        var timeline = new SceneAnimationTimeline(source,
            ObserveClips(count, _ => observed++, () => disposed = true), TestContext.Current.CancellationToken);
        Assert.Equal(count, timeline.Clips.Count);
        Assert.Equal(count, observed);
        Assert.True(disposed);
        observed = 0;
        disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationTimeline(source,
            ObserveClips(count + 2, _ => observed++, () => disposed = true), TestContext.Current.CancellationToken));
        Assert.Equal(count + 1, observed);
        Assert.True(disposed);
    }

    /// <summary>Cancellation interrupts lazy selection and prevents a canceled sample from changing its destination.</summary>
    [Fact]
    public void CancellationStopsEnumerationAndPreservesSampleBuffer()
    {
        var source = Source(2);
        using var cancellation = new CancellationTokenSource();
        var observed = 0;
        var disposed = false;
        Assert.ThrowsAny<OperationCanceledException>(() => new SceneAnimationTimeline(source,
            ObserveClips(2, _ =>
            {
                observed++;
                cancellation.Cancel();
            }, () => disposed = true), cancellation.Token));
        Assert.Equal(1, observed);
        Assert.True(disposed);
        observed = 0;
        Assert.ThrowsAny<OperationCanceledException>(() => new SceneAnimationTimeline(source,
            ObserveClips(2, _ => observed++, () => { }), cancellation.Token));
        Assert.Equal(0, observed);

        var timeline = new SceneAnimationTimeline(source, [new SceneAnimationTimelineClip(0, 1)],
            TestContext.Current.CancellationToken);
        SceneAnimationLayer[] destination = [new(77, 88)];
        Assert.ThrowsAny<OperationCanceledException>(() => timeline.Sample(.5, destination, cancellation.Token));
        Assert.Equal(new SceneAnimationLayer(77, 88), Assert.Single(destination));
    }

    /// <summary>Invalid caller time is rejected without overwriting an existing layer.</summary>
    /// <param name="seconds">An invalid presentation-clock value.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void RejectsInvalidPresentationTimeWithoutWriting(double seconds)
    {
        var timeline = new SceneAnimationTimeline(Source(), [new SceneAnimationTimelineClip(0, 1)],
            TestContext.Current.CancellationToken);
        SceneAnimationLayer[] destination = [new(77, 88)];
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            timeline.Sample(seconds, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new SceneAnimationLayer(77, 88), Assert.Single(destination));
    }

    /// <summary>
    ///     A destination must match the complete selected layer count; neither an undersized nor oversized buffer is
    ///     modified.
    /// </summary>
    [Fact]
    public void RequiresExactDestinationLength()
    {
        var timeline = new SceneAnimationTimeline(Source(2),
            [new SceneAnimationTimelineClip(0, 1), new SceneAnimationTimelineClip(1, 1)],
            TestContext.Current.CancellationToken);
        foreach (var count in new[] { 0, 1, 3 })
        {
            var destination = Enumerable.Repeat(new SceneAnimationLayer(77, 88), count).ToArray();
            var before = destination.ToArray();
            Assert.Throws<ArgumentException>(() =>
                timeline.Sample(.5, destination, TestContext.Current.CancellationToken));
            Assert.Equal(before, destination);
        }
    }

    /// <summary>
    ///     Double-range elapsed time is legal when every local position remains representable after explicit looping or
    ///     clamping.
    /// </summary>
    [Fact]
    public void ReducesLargeDoubleTimeBeforeConvertingToLayerTime()
    {
        var timeline = new SceneAnimationTimeline(Source(3),
        [
            new SceneAnimationTimelineClip(0, 3, true), new SceneAnimationTimelineClip(1, 2),
            new SceneAnimationTimelineClip(2, float.MaxValue)
        ], TestContext.Current.CancellationToken);
        var layers = new SceneAnimationLayer[3];
        timeline.Sample(double.MaxValue, layers, TestContext.Current.CancellationToken);
        Assert.Equal(
            [new SceneAnimationLayer(0, 2), new SceneAnimationLayer(1, 2), new SceneAnimationLayer(2, float.MaxValue)],
            layers);
    }

    /// <summary>An unbounded later clip rejects unrepresentable local time before an earlier valid clip can overwrite output.</summary>
    [Fact]
    public void RejectsUnrepresentableLocalTimeBeforeWritingAnyLayer()
    {
        var timeline = new SceneAnimationTimeline(Source(2),
            [new SceneAnimationTimelineClip(0, 1), new SceneAnimationTimelineClip(1, null)],
            TestContext.Current.CancellationToken);
        SceneAnimationLayer[] destination = [new(77, 88), new(99, 111)];
        var before = destination.ToArray();
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.Sample((double)float.MaxValue * 2,
            destination, TestContext.Current.CancellationToken));
        Assert.Equal(before, destination);
        timeline.Sample(float.MaxValue, destination, TestContext.Current.CancellationToken);
        Assert.Equal(new SceneAnimationLayer(0, 1), destination[0]);
        Assert.Equal(new SceneAnimationLayer(1, float.MaxValue), destination[1]);
    }

    /// <summary>Creates exact-index clips translating one triangle at four units per second with explicit duration.</summary>
    /// <param name="count">Number of independent, identically named source animation indices.</param>
    /// <param name="duration">End time shared by each clip's two translation keys and authored interval.</param>
    /// <returns>A reusable owned model with independently selectable clips.</returns>
    private static ModelDocument Source(int count = 1, float duration = 1)
    {
        return Single(
            Enumerable.Range(0, count).Select(_ => new SceneAnimation("idle", [], transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, duration],
                        [0, 0, 0, 4 * duration, 0, 0])
                ],
                durationSeconds: duration)));
    }

    /// <summary>Observes only requested lazy rows and signals producer disposal after success, rejection or cancellation.</summary>
    /// <param name="count">Available row count; consumers may stop before exhausting it.</param>
    /// <param name="onRow">Callback invoked immediately before each row is yielded.</param>
    /// <param name="onDispose">Callback invoked when the active iterator leaves its protected scope.</param>
    /// <returns>Distinct clip indices in ascending order.</returns>
    private static IEnumerable<SceneAnimationTimelineClip> ObserveClips(int count, Action<int> onRow, Action onDispose)
    {
        try
        {
            for (var index = 0; index < count; index++)
            {
                onRow(index);
                yield return new SceneAnimationTimelineClip(index, 1);
            }
        }
        finally
        {
            onDispose();
        }
    }
}
