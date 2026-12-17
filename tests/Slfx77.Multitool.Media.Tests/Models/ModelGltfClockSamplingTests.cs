// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks exact cycle partitioning before source-value bisection.</summary>
public sealed class ModelGltfClockSamplingTests
{
    /// <summary>An exactly mapped Loop interval needs no artificial held-step neighborhood at excluded endpoints.</summary>
    [Fact]
    public void OrdinaryLoopCertificationUsesIncludedOutputInstants()
    {
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        var pieces = ModelGltfClockMap.Enumerate(null, clock, 1, 128, TestContext.Current.CancellationToken,
            (_, _, _) => true);

        var piece = Assert.Single(pieces);
        Assert.Equal(0, piece.OutputStart);
        Assert.Equal(1, piece.OutputStop);
        Assert.Equal(1, piece.Slope);
    }

    /// <summary>Quotients immediately beside positive and negative wraps stay in their actual cycle cells.</summary>
    [Fact]
    public void CycleCellsDoNotRoundAcrossBoundaries()
    {
        Assert.Equal(new BigInteger(1), ModelGltfClockSampling.Cell(Math.BitDecrement(2), 1));
        Assert.Equal(new BigInteger(2), ModelGltfClockSampling.Cell(2, 1));
        Assert.Equal(new BigInteger(-3), ModelGltfClockSampling.Cell(Math.BitDecrement(-2), 1));
        Assert.Equal(new BigInteger(-2), ModelGltfClockSampling.Cell(Math.BitIncrement(-2), 1));
        Assert.Equal(new BigInteger(-1), ModelGltfClockSampling.Cell(-double.Epsilon, 1));
        Assert.Equal(BigInteger.One << 1074, ModelGltfClockSampling.Cell(1, double.Epsilon));
    }

    /// <summary>An isolated descending wrap prefix is a separate monotone range, even when both endpoints map to zero.</summary>
    [Fact]
    public void DescendingLoopPrefixIsSplitBeforeSearchingValues()
    {
        var clip = new SceneAnimationClock(-1, 16777216, 16777216, 16777220, SceneAnimationCycle.Loop);
        var last = MathF.BitDecrement(4);
        var ranges = ModelGltfClockSampling.MonotoneRanges(clip, null, 0, last, 8,
            TestContext.Current.CancellationToken).ToArray();
        Assert.Equal(2, ranges.Length);
        Assert.Equal(0f, ranges[0].First);
        Assert.Equal(16777216f, clip.Map(ranges[0].Last));
        Assert.Equal(MathF.BitIncrement(ranges[0].Last), ranges[1].First);
        Assert.Equal(16777218f, clip.Map(ranges[1].First));
        Assert.Equal(last, ranges[1].Last);
    }

    /// <summary>Nested signed Loop and Reverse clocks produce contiguous, monotone ranges.</summary>
    /// <param name="cycle">The outer cycle policy.</param>
    /// <param name="frequency">The outer clock direction.</param>
    [Theory]
    [InlineData(SceneAnimationCycle.Loop, 1f)]
    [InlineData(SceneAnimationCycle.Loop, -1f)]
    [InlineData(SceneAnimationCycle.Reverse, 1f)]
    [InlineData(SceneAnimationCycle.Reverse, -1f)]
    public void NestedCycleRangesAreMonotone(SceneAnimationCycle cycle, float frequency)
    {
        var clip = new SceneAnimationClock(frequency, 0.25f, -1, 2, cycle);
        var track = new SceneAnimationClock(-2, 0.3f, -0.7f, 0.9f, SceneAnimationCycle.Loop);
        var last = MathF.BitDecrement(8);
        var ranges = ModelGltfClockSampling.MonotoneRanges(clip, track, 0, last, 128,
            TestContext.Current.CancellationToken).ToArray();
        Assert.NotEmpty(ranges);
        Assert.Equal(0f, ranges[0].First);
        Assert.Equal(last, ranges[^1].Last);
        for (var index = 0; index < ranges.Length; index++)
        {
            var range = ranges[index];
            if (index > 0)
            {
                Assert.Equal(MathF.BitIncrement(ranges[index - 1].Last), range.First);
            }

            var firstValue = ModelGltfClockSampling.Map(clip, track, range.First);
            var lastValue = ModelGltfClockSampling.Map(clip, track, range.Last);
            var firstBits = BitConverter.SingleToInt32Bits(range.First);
            var lastBits = BitConverter.SingleToInt32Bits(range.Last);
            for (var sample = 0; sample <= 32; sample++)
            {
                var seconds =
                    BitConverter.Int32BitsToSingle(firstBits + (int)((long)(lastBits - firstBits) * sample / 32));
                Assert.InRange(ModelGltfClockSampling.Map(clip, track, seconds),
                    MathF.Min(firstValue, lastValue), MathF.Max(firstValue, lastValue));
            }
        }
    }

    /// <summary>Cancellation and a finite range budget stop traversal before an unbounded repeating scan.</summary>
    [Fact]
    public void CycleTraversalHonorsCancellationAndBudget()
    {
        var clock = new SceneAnimationClock(1, 0, 0, 0.001f, SceneAnimationCycle.Loop);
        Assert.Throws<NotSupportedException>(() => ModelGltfClockSampling.MonotoneRanges(clock, null, 0, 1, 4,
            TestContext.Current.CancellationToken).ToArray());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfClockSampling.MonotoneRanges(clock, null, 0, 1, 4,
            cancellation.Token).ToArray());
    }
}
