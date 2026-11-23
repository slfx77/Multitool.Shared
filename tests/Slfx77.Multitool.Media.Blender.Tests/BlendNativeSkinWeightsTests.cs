// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks actual destination memberships independently of the retained native four-slot source.</summary>
public sealed class BlendNativeSkinWeightsTests
{
    private static readonly int[] Repeated = [3, 1, 3, 2];
    private static readonly int[] Ordered = [0, 1, 2, 3];
    private static readonly byte[] Original = [64, 128, 32, 31];

    /// <summary>Duplicate source slots merge only in the destination and are inserted in palette order.</summary>
    [Fact]
    public void GroupsRetainRawOwnershipAndMergeDestinationDuplicates()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Repeated, Original);
        var owner = BlendNativeSkinWeights.Prepare(raw, raw, 1, 4, token);
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[4];
        var count = owner.CopyGroups(0, groups, token);

        Assert.Equal(3, count);
        Assert.Equal(1, groups[0].Joint);
        Assert.Equal(2, groups[1].Joint);
        Assert.Equal(3, groups[2].Joint);
        Assert.Equal(raw.Weights[1], groups[0].Weight);
        Assert.Equal(raw.Weights[3], groups[1].Weight);
        Assert.Equal((float)((double)raw.Weights[0] + raw.Weights[2]), groups[2].Weight);
        Assert.Same(raw, owner.Source);
        Assert.Same(raw, owner.Emitted);
        Assert.Equal(Original, raw.Granny2FourWeightBytes);
        Assert.Equal(Repeated, raw.JointIndices);
        Assert.Equal(4, raw.InfluencesPerVertex);
    }

    /// <summary>Clamping and exact zero-sum omission follow emitted package values without changing original bytes.</summary>
    [Fact]
    public void EmittedClampsAndCancellationsRemainSeparateFromNativeSource()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Ordered, Original);
        var emitted = new SceneSkinInfluences(4, [2, 0, 1, 2], [1, -1, 2, -1]);
        var owner = BlendNativeSkinWeights.Prepare(raw, emitted, 1, 4, token);
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[4];
        Assert.Equal(2, owner.CopyGroups(0, groups, token));
        Assert.Equal(new BlendNativeSkinGroup(0, 0), groups[0]);
        Assert.Equal(new BlendNativeSkinGroup(1, 1), groups[1]);
        Assert.Same(emitted, owner.Emitted);
        Assert.Equal(Original, owner.Source.Granny2FourWeightBytes);
        Assert.Equal(-1, emitted.Weights[1]);
        Assert.Equal(2, emitted.Weights[2]);
    }

    /// <summary>Destination grouping uses binary64 lane accumulation before its one mandatory Float32 store.</summary>
    [Fact]
    public void DuplicateAccumulationDoesNotRoundAfterEachSourceLane()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Ordered, Original);
        var emitted = new SceneSkinInfluences(4, [0, 0, 0, 0], [1, MathF.Pow(2, -24), MathF.Pow(2, -24), -1]);
        var owner = BlendNativeSkinWeights.Prepare(raw, emitted, 1, 4, token);
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[4];
        Assert.Equal(1, owner.CopyGroups(0, groups, token));
        Assert.Equal(MathF.Pow(2, -23), groups[0].Weight);
    }

    /// <summary>Zero source rows create no groups; partial weight sums are not silently normalized by the projection.</summary>
    [Fact]
    public void ZeroAndPartialRowsPreserveActualDestinationBranches()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse([0, 1, 2, 3, 3, 2, 1, 0],
            [0, 0, 0, 0, 64, 0, 0, 0]);
        var owner = BlendNativeSkinWeights.Prepare(raw, raw, 2, 4, token);
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[4];
        Assert.Equal(0, owner.CopyGroups(0, groups, token));
        Assert.Equal(1, owner.CopyGroups(1, groups, token));
        Assert.Equal(3, groups[0].Joint);
        Assert.Equal(raw.Weights[4], groups[0].Weight);
        Assert.InRange(groups[0].Weight, .25f, .26f);
    }

    /// <summary>Original zero-weight slots are validated even though Blender would omit their memberships.</summary>
    [Fact]
    public void OriginalAndEmittedDomainsAreValidatedIndependently()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Ordered, Original);
        var foreignZero = SceneSkinInfluences.FromGranny2FourWeightSse([0, 1, 2, 9], [255, 0, 0, 0]);
        Assert.Throws<ArgumentException>(() => BlendNativeSkinWeights.Prepare(foreignZero, raw, 1, 4, token));
        Assert.Throws<ArgumentException>(() => BlendNativeSkinWeights.Prepare(raw, foreignZero, 1, 4, token));
        Assert.Throws<ArgumentException>(() => BlendNativeSkinWeights.Prepare(raw, raw, 2, 4, token));
        var ordinary = new SceneSkinInfluences(4, Ordered, raw.Weights);
        Assert.Throws<ArgumentException>(() => BlendNativeSkinWeights.Prepare(ordinary, raw, 1, 4, token));
        var overflow = new SceneSkinInfluences(4, [0, 0, 0, 0], [float.MaxValue, float.MaxValue, 0, 0]);
        Assert.Throws<NotSupportedException>(() => BlendNativeSkinWeights.Prepare(raw, overflow, 1, 4, token));
    }

    /// <summary>
    ///     Persistent work and cancellation are checked before blocks; failed calls preserve earlier owners and output
    ///     buffers.
    /// </summary>
    [Fact]
    public void AccountingAndCancellationDoNotPublishPartialGroups()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Ordered, Original);
        var charged = 0;
        var owner = BlendNativeSkinWeights.Prepare(raw, raw, 1, 4, token, count => charged += count);
        Assert.Equal(1, charged);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Throws<OperationCanceledException>(() => BlendNativeSkinWeights.Prepare(raw, raw, 1, 4,
            cancellation.Token, _ => cancellation.Cancel()));
        var sentinels = new BlendNativeSkinGroup[4];
        Array.Fill(sentinels, new BlendNativeSkinGroup(123, .5f));
        Assert.Throws<OperationCanceledException>(() => owner.CopyGroups(0, sentinels, cancellation.Token));
        Assert.All(sentinels, group => Assert.Equal(new BlendNativeSkinGroup(123, .5f), group));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.CopyGroups(1, sentinels, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.CopyGroups(0, new BlendNativeSkinGroup[3], token));
        Assert.Equal(4, owner.CopyGroups(0, sentinels, token));
    }
}
