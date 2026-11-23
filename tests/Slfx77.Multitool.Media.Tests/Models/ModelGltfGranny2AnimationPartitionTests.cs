// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks exact emitted boundaries, actual scan accounting and reusable immutable partition ownership.</summary>
public sealed class ModelGltfGranny2AnimationPartitionTests
{
    private static readonly float[] OrdinaryTimes = [0, .5f, 1];

    /// <summary>Discovery and proof reuse one union without another scan while preserving adjacent Float32 boundaries.</summary>
    [Fact]
    public void RepeatedEnumerationRetainsBoundariesWithoutRechargingKeys()
    {
        var token = TestContext.Current.CancellationToken;
        float[] transformTimes = [1, .5f, 0, .5f];
        float[] morphTimes = [0, MathF.BitIncrement(.5f), 1];
        var clip = new SceneAnimation("partition",
            [new SceneMorphTrack(0, 1, morphTimes, new float[morphTimes.Length])],
            transformTracks: [Track(transformTimes)]);
        var charged = 0;
        var partition = ModelGltfGranny2AnimationPartition.Prepare(clip, 1, count => charged += count, token);
        transformTimes[0] = float.NaN;
        morphTimes[0] = float.NaN;
        (float First, float Last)[] expected = [(0, .5f), (.5f, MathF.BitIncrement(.5f)), (MathF.BitIncrement(.5f), 1)];

        Assert.Equal(expected, partition.Windows(token));
        Assert.Equal(expected, partition.Windows(token));
        Assert.Equal(transformTimes.Length + morphTimes.Length, charged);
    }

    /// <summary>
    ///     Reference-identical immutable buffers skip repeat visits, but copied equal arrays each retain their own
    ///     validation.
    /// </summary>
    [Fact]
    public void RepeatedOwnerDiffersFromEqualIndependentBuffers()
    {
        var token = TestContext.Current.CancellationToken;
        var first = Track(OrdinaryTimes);
        var copy = Track(OrdinaryTimes);
        Assert.NotSame(first.Times, copy.Times);
        var repeated = new SceneAnimation("same owner", [], transformTracks: [first, first]);
        var distinct = new SceneAnimation("distinct owners", [], transformTracks: [first, copy]);
        var sharedWork = 0;
        var distinctWork = 0;

        var shared = ModelGltfGranny2AnimationPartition.Prepare(repeated, 1, count => sharedWork += count, token);
        var independent =
            ModelGltfGranny2AnimationPartition.Prepare(distinct, 1, count => distinctWork += count, token);

        Assert.Equal(shared.Windows(token), independent.Windows(token));
        Assert.Equal(OrdinaryTimes.Length, sharedWork);
        Assert.Equal(OrdinaryTimes.Length * 2, distinctWork);
    }

    /// <summary>A distinct malformed buffer cannot borrow admission from a previously validated equal prefix.</summary>
    /// <param name="invalid">A nonfinite, negative or out-of-window emitted key.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-.25f)]
    [InlineData(1.25f)]
    public void IndependentInvalidBuffersRemainRefused(float invalid)
    {
        var token = TestContext.Current.CancellationToken;
        float[] invalidTimes = [0, invalid, 1];
        var clip = new SceneAnimation("invalid", [], transformTracks: [Track(OrdinaryTimes), Track(invalidTimes)]);
        var charged = 0;
        ModelGltfGranny2AnimationPartition? published = null;

        Assert.Throws<NotSupportedException>(() => published =
            ModelGltfGranny2AnimationPartition.Prepare(clip, 1, count => charged += count, token));

        Assert.Null(published);
        Assert.Equal(OrdinaryTimes.Length + 2, charged);
    }

    /// <summary>Empty and signed-zero keys keep the original zero-duration interval and positive boundary encoding.</summary>
    [Fact]
    public void ZeroDurationRetainsExistingSignedZeroBehavior()
    {
        var token = TestContext.Current.CancellationToken;
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        float[] zeroTimes = [negativeZero, 0];
        var clip = new SceneAnimation("zero", [], transformTracks: [Track(zeroTimes)]);
        var charged = 0;
        var partition =
            ModelGltfGranny2AnimationPartition.Prepare(clip, negativeZero, count => charged += count, token);
        var window = Assert.Single(partition.Windows(token));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(window.First));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(window.Last));
        Assert.Equal(2, charged);
        var empty = ModelGltfGranny2AnimationPartition.Prepare(new SceneAnimation("empty", []), 0,
            _ => throw new InvalidOperationException("There are no keys to charge."), token);
        Assert.Equal(window, Assert.Single(empty.Windows(token)));
    }

    /// <summary>Invalid clip extents refuse before any emitted-key visit is charged.</summary>
    /// <param name="stop">A nonfinite or negative output extent.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1f)]
    public void InvalidExtentDoesNotVisitKeys(float stop)
    {
        var clip = new SceneAnimation("extent", [], transformTracks: [Track(OrdinaryTimes)]);
        var charged = 0;
        Assert.Throws<NotSupportedException>(() => ModelGltfGranny2AnimationPartition.Prepare(clip, stop,
            count => charged += count, TestContext.Current.CancellationToken));
        Assert.Equal(0, charged);
    }

    /// <summary>Repeated values still consume their actual visits and cannot bypass the unchanged per-partition work cap.</summary>
    [Fact]
    public void ActualKeyVisitsRemainBoundedEvenWithOneDistinctValue()
    {
        var token = TestContext.Current.CancellationToken;
        var times = new float[ModelGltfHierarchyProof.MaximumNodePhaseVisits + 1];
        var clip = new SceneAnimation("visit limit", [], transformTracks: [Track(times)]);
        var charged = 0;
        ModelGltfGranny2AnimationPartition? published = null;

        Assert.Throws<NotSupportedException>(() => published =
            ModelGltfGranny2AnimationPartition.Prepare(clip, 1, count => charged += count, token));

        Assert.Null(published);
        Assert.Equal(times.Length, charged);
    }

    /// <summary>Exhausting bounded owner memoization keeps scanning later owners instead of inventing a new rejection limit.</summary>
    [Fact]
    public void OwnerCacheCapacityFallsBackToActualVisits()
    {
        var token = TestContext.Current.CancellationToken;
        var tracks = Enumerable.Range(0, 1025).Select(_ => Track(OrdinaryTimes)).ToList();
        tracks.Add(tracks[^1]);
        var clip = new SceneAnimation("owner capacity", [], transformTracks: tracks);
        var charged = 0;

        var partition = ModelGltfGranny2AnimationPartition.Prepare(clip, 1, count => charged += count, token);

        Assert.Equal(tracks.Count * OrdinaryTimes.Length, charged);
        Assert.Equal(2, partition.Windows(token).Count());
    }

    /// <summary>Callback failure and cancellation preserve completed charges without publishing incomplete boundaries.</summary>
    [Fact]
    public void FailureAndCancellationPreservePublicationAndReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var clip = new SceneAnimation("cancellation", [], transformTracks: [Track(OrdinaryTimes)]);
        var failure = new NotSupportedException("fixture work allowance");
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2AnimationPartition.Prepare(clip, 1, _ => throw failure, token)));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        var cancellation = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGranny2AnimationPartition.Prepare(clip, 1, count =>
            {
                charged += count;
                canceled.Cancel();
            }, canceled.Token));
        Assert.Equal(canceled.Token, cancellation.CancellationToken);
        Assert.Equal(1, charged);
        var partition = ModelGltfGranny2AnimationPartition.Prepare(clip, 1, _ => { }, token);
        Assert.Throws<OperationCanceledException>(() => partition.Windows(canceled.Token).ToArray());
        Assert.Equal(2, partition.Windows(token).Count());
    }

    /// <summary>
    ///     Creates independently owned time buffers without relying on values, schemas or geometry for partition
    ///     admission.
    /// </summary>
    /// <param name="times">Emitted times, including intentionally invalid test inputs.</param>
    /// <returns>A track whose constructor owns a copy of every supplied time.</returns>
    private static SceneTransformTrack Track(float[] times)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, times, new float[times.Length * 3]);
    }
}
