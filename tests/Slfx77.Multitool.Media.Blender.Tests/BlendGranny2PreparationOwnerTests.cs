// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks shared native preparation ownership, strong raw-source identity and bounded retention.</summary>
public sealed class BlendGranny2PreparationOwnerTests
{
    private static readonly float[] SourceTimes = [0, 1];

    /// <summary>Actual channel lowering borrows the same candidate arrays used by hierarchy comparison.</summary>
    [Fact]
    public void LoweringReusesTheSourceBoundCandidateBuffers()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var owner = new BlendGrannySrtPreparation();
        var candidate = owner.GetGranny2(curve, token);
        var lowered = BlendAnimationCurves.LowerNative(curve, token, owner);
        Assert.Same(candidate, owner.GetGranny2(curve with { }, token));
        Assert.Same(candidate.Destination.Times, lowered.Times);
        Assert.Same(candidate.Destination.Values, lowered.Values);
        Assert.Same(candidate.Destination.SegmentInterpolations, lowered.SegmentInterpolations);
        Assert.Same(curve.SourceAnimation, candidate.Samples.Clip);
        Assert.Equal(1, owner.Count);
        Assert.Equal(BlendGrannySrtPreparation.RetainedSize(candidate), owner.RetainedBytes);
    }

    /// <summary>
    ///     Duplicate labels and shared track objects do not merge independent original clips or bypass binding
    ///     validation.
    /// </summary>
    [Fact]
    public void OriginalClipAndChannelShapeRemainPartOfTheCacheIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var owner = new BlendGrannySrtPreparation();
        var first = owner.GetGranny2(curve, token);
        var secondClip = new SceneAnimation(curve.SourceAnimation!.Name, [],
            matrixTracks: curve.SourceAnimation.MatrixTracks, durationSeconds: 1);
        var second = owner.GetGranny2(Assert.Single(BlendAnimationCurves.Enumerate(secondClip)), token);
        Assert.NotSame(first, second);
        Assert.Same(secondClip, second.Samples.Clip);
        Assert.Throws<ArgumentException>(() => owner.GetGranny2(curve with { SourceTrack = 1 }, token));
        Assert.Throws<ArgumentException>(() => owner.GetGranny2(curve with { Node = 1 }, token));
        Assert.Throws<ArgumentException>(() => owner.GetGranny2(curve with { Property = "Translation" }, token));
        Assert.Throws<ArgumentException>(() => owner.GetGranny2(curve with { SourceAnimation = null }, token));
        Assert.Same(first, owner.GetGranny2(curve, token));
        Assert.Equal(2, owner.Count);
    }

    /// <summary>Both native families share one oldest-first entry and byte allowance.</summary>
    [Fact]
    public void LegacyAndRawCandidatesShareRetentionLimits()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = Raw(2);
        var legacy = Legacy(3);
        var owner = new BlendGrannySrtPreparation(maximumEntries: 1);
        var first = owner.Get(legacy, token);
        var second = owner.GetGranny2(raw, token);
        Assert.Equal(1, owner.Count);
        Assert.Equal(BlendGrannySrtPreparation.RetainedSize(second), owner.RetainedBytes);
        Assert.NotSame(first, owner.Get(legacy, token));
        Assert.NotSame(second, owner.GetGranny2(raw, token));
        Assert.Equal(1, owner.Count);

        var tooSmall = new BlendGrannySrtPreparation(1);
        Assert.NotSame(tooSmall.GetGranny2(raw, token), tooSmall.GetGranny2(raw, token));
        Assert.Equal(0, tooSmall.Count);
        Assert.Equal(0, tooSmall.RetainedBytes);
    }

    /// <summary>Canceled hits and invalid preparation never evict the last successful candidate.</summary>
    [Fact]
    public void CancellationAndFailurePreserveTheRetainedOwner()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var owner = new BlendGrannySrtPreparation(maximumEntries: 1);
        var result = owner.GetGranny2(curve, token);
        var bytes = owner.RetainedBytes;
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => owner.GetGranny2(curve, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => owner.GetGranny2(Raw(2), canceled.Token));
        Assert.Throws<ArgumentException>(() => owner.GetGranny2(curve with { PlaybackDurationSeconds = .5f }, token));
        Assert.Same(result, owner.GetGranny2(curve, token));
        Assert.Equal(bytes, owner.RetainedBytes);
        Assert.Equal(1, owner.Count);
    }

    /// <summary>A phase's live buffers and persistent accounting apply on retained hits as well as conversion misses.</summary>
    [Fact]
    public void RetainedHitsPreserveExternalWorkAndMemoryAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var owner = new BlendGrannySrtPreparation();
        var result = owner.GetGranny2(curve, token);
        var charged = 0;
        Assert.Same(result, owner.GetGranny2(curve, token, chargeWork: count => charged += count));
        Assert.Equal(result.Samples.Times.Count, charged);
        Assert.Throws<NotSupportedException>(() => owner.GetGranny2(curve, token,
            SceneGranny2AnimationSampling.MaximumWorkingBytes));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Throws<OperationCanceledException>(() => owner.GetGranny2(curve, cancellation.Token,
            chargeWork: _ => cancellation.Cancel()));
        Assert.Same(result, owner.GetGranny2(curve, token));
    }

    /// <summary>Creates exact original raw ownership with a cheap constant source and one-second playback window.</summary>
    /// <param name="translation">Authored X translation.</param>
    /// <returns>The production enumerator's native channel.</returns>
    private static BlendAnimationCurve Raw(float translation)
    {
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, SourceTimes, [translation, 0, 0, translation, 0, 0]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var clip = new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(0, source)], durationSeconds: 1);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }

    /// <summary>Creates the existing native family to exercise shared eviction without changing its conversion behavior.</summary>
    /// <param name="translation">Authored X translation.</param>
    /// <returns>The unchanged legacy channel context.</returns>
    private static BlendAnimationCurve Legacy(float translation)
    {
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0], [translation, 0, 0]), null,
            cancellationToken: TestContext.Current.CancellationToken);
        var clip = new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(0, source)], durationSeconds: 1);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }
}
