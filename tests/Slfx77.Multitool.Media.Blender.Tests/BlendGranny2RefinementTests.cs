// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks source-bound native refinement, protected retention and failure-atomic replacement.</summary>
public sealed class BlendGranny2RefinementTests
{
    private static readonly float[] SourceTimes = [0, 1];
    private static readonly float[] FirstKeys = [.25f, .25f];
    private static readonly float[] SecondKeys = [.75f];

    /// <summary>Later native keys retain earlier samples and exact source owners; repeated keys never replace evidence.</summary>
    [Fact]
    public void RefinementUnionsPriorSamplesAndLoweringUsesFinalBuffers()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation();
        var curve = Raw(1);
        var initial = owner.GetGranny2(curve, token);
        Assert.Equal(0, owner.NativeRevision);
        Assert.Same(initial, owner.RefineGranny2(curve, initial.Samples.Times, token));
        Assert.Equal(0, owner.NativeRevision);
        var first = owner.RefineGranny2(curve, FirstKeys, token);
        Assert.Equal(1, owner.NativeRevision);
        Assert.NotSame(initial, first);
        Assert.Contains(.25f, first.Samples.Times);
        var exactKey = MathF.BitIncrement(.75f);
        var second = owner.RefineGranny2(curve with { }, [.75f, exactKey], token);
        Assert.Equal(2, owner.NativeRevision);
        foreach (var key in first.Samples.Times)
        {
            Assert.Contains(key, second.Samples.Times);
        }

        Assert.Contains(exactKey, second.Samples.Times);
        Assert.Same(second, owner.RefineGranny2(curve, second.Samples.Times, token));
        Assert.Same(second, owner.RefineGranny2(curve, [], token));
        Assert.Equal(2, owner.NativeRevision);
        Assert.Same(curve.SourceAnimation, second.Samples.Clip);
        Assert.Same(curve.MatrixTrack, second.Samples.Track);
        Assert.Same(curve.ClipClock, second.Samples.Clip.Clock);
        Assert.Same(curve.TrackClock, second.Samples.Track.Clock);
        var lowered = BlendAnimationCurves.LowerNative(curve, token, owner);
        Assert.Same(second.Destination.Times, lowered.Times);
        Assert.Same(second.Destination.Values, lowered.Values);
        Assert.DoesNotContain(.25f, initial.Samples.Times);
        Assert.DoesNotContain(.75f, first.Samples.Times);
        Assert.Equal(BlendGrannySrtPreparation.RetainedSize(second), owner.RetainedBytes);
        Assert.Equal(1, owner.Count);
    }

    /// <summary>Ordinary raw and legacy misses cannot evict refined candidates even when every cache slot is protected.</summary>
    [Fact]
    public void ProtectedCandidatesSurviveBothNativeFamiliesEvictionPressure()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation(maximumEntries: 1);
        var curve = Raw(1);
        var refined = owner.RefineGranny2(curve, FirstKeys, token);
        var bytes = owner.RetainedBytes;
        var other = Raw(2);
        var ordinary = owner.GetGranny2(other, token);
        Assert.NotSame(ordinary, owner.GetGranny2(other, token));
        var legacy = Legacy();
        var oldFamily = owner.Get(legacy, token);
        Assert.NotSame(oldFamily, owner.Get(legacy, token));
        Assert.Same(refined, owner.GetGranny2(curve, token));
        Assert.Equal(bytes, owner.RetainedBytes);
        Assert.Equal(1, owner.Count);
        Assert.Equal(1, owner.NativeRevision);
    }

    /// <summary>Protected entries are skipped while the oldest remaining ordinary entry retains normal FIFO eviction.</summary>
    [Fact]
    public void UnprotectedEntriesKeepTheirInsertionOrder()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation(maximumEntries: 2);
        var curve = Raw(1);
        var refined = owner.RefineGranny2(curve, FirstKeys, token);
        var firstCurve = Raw(2);
        var first = owner.GetGranny2(firstCurve, token);
        owner.GetGranny2(Raw(3), token);
        Assert.Same(refined, owner.GetGranny2(curve, token));
        Assert.NotSame(first, owner.GetGranny2(firstCurve, token));
        Assert.Equal(2, owner.Count);
        Assert.Equal(1, owner.NativeRevision);
    }

    /// <summary>Cancellation and callback failures after admitted work preserve all previous candidate state.</summary>
    [Fact]
    public void FailedAndCanceledReplacementPreserveRevisionAndCandidate()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation();
        var curve = Raw(1);
        var retained = owner.RefineGranny2(curve, FirstKeys, token);
        var bytes = owner.RetainedBytes;
        var charged = 0;
        var failure = new InvalidDataException("Fixture work allowance exhausted.");
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => owner.RefineGranny2(curve, SecondKeys, token,
            chargeWork: count =>
            {
                charged += count;
                if (charged > retained.Samples.Times.Count + 2)
                {
                    throw failure;
                }
            })));
        Assert.True(charged > retained.Samples.Times.Count + 2);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Throws<OperationCanceledException>(() => owner.RefineGranny2(curve, SecondKeys, cancellation.Token,
            chargeWork: _ => cancellation.Cancel()));
        Assert.Throws<OperationCanceledException>(() => owner.RefineGranny2(curve, [], cancellation.Token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.RefineGranny2(curve, [float.NaN], token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.RefineGranny2(curve, [MathF.BitIncrement(1)], token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.RefineGranny2(curve,
            [BitConverter.Int32BitsToSingle(int.MinValue)], token));
        Assert.Same(retained, owner.GetGranny2(curve, token));
        Assert.Equal(bytes, owner.RetainedBytes);
        Assert.Equal(1, owner.NativeRevision);
        var recovered = owner.RefineGranny2(curve, SecondKeys, token);
        Assert.Contains(.75f, recovered.Samples.Times);
        foreach (var key in retained.Samples.Times)
        {
            Assert.Contains(key, recovered.Samples.Times);
        }

        Assert.Equal(2, owner.NativeRevision);
    }

    /// <summary>A replacement must fit the protected byte allowance before any old result or ordinary entry is removed.</summary>
    [Fact]
    public void ReplacementByteQuotaFailureIsAtomicAndMarked()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var measured = new BlendGrannySrtPreparation().RefineGranny2(curve, FirstKeys, token);
        var maximum = BlendGrannySrtPreparation.RetainedSize(measured);
        var owner = new BlendGrannySrtPreparation(maximum);
        var retained = owner.RefineGranny2(curve, FirstKeys, token);
        var failure = Assert.Throws<NotSupportedException>(() => owner.RefineGranny2(curve, SecondKeys, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Same(retained, owner.GetGranny2(curve, token));
        Assert.Equal(maximum, owner.RetainedBytes);
        Assert.Equal(1, owner.NativeRevision);
    }

    /// <summary>Entry exhaustion and disabled retention never return an unprotected refined result.</summary>
    [Fact]
    public void ProtectedEntryQuotaRefusesWithoutSilentFallback()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation(maximumEntries: 1);
        var curve = Raw(1);
        var retained = owner.RefineGranny2(curve, FirstKeys, token);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(Assert.Throws<NotSupportedException>(() =>
            owner.RefineGranny2(Raw(2), FirstKeys, token))));
        Assert.Same(retained, owner.GetGranny2(curve, token));
        Assert.Equal(1, owner.NativeRevision);
        foreach (var disabled in new[]
                     { new BlendGrannySrtPreparation(0), new BlendGrannySrtPreparation(maximumEntries: 0) })
        {
            Assert.True(SceneBoundResourceFailure.IsResourceFailure(Assert.Throws<NotSupportedException>(() =>
                disabled.RefineGranny2(curve, FirstKeys, token))));
            Assert.Equal(0, disabled.Count);
            Assert.Equal(0, disabled.RetainedBytes);
            Assert.Equal(0, disabled.NativeRevision);
        }
    }

    /// <summary>Shared tracks and duplicate names preserve separate original clip and clock associations.</summary>
    [Fact]
    public void OriginalClipIdentitySeparatesRefinements()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var otherClip = new SceneAnimation(curve.SourceAnimation!.Name, [],
            matrixTracks: curve.SourceAnimation.MatrixTracks,
            durationSeconds: 1, clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        var other = Assert.Single(BlendAnimationCurves.Enumerate(otherClip));
        var owner = new BlendGrannySrtPreparation();
        var first = owner.RefineGranny2(curve, FirstKeys, token);
        var second = owner.RefineGranny2(other, SecondKeys, token);
        Assert.Same(first, owner.GetGranny2(curve, token));
        Assert.Same(second, owner.GetGranny2(other, token));
        Assert.Same(otherClip, second.Samples.Clip);
        Assert.Same(otherClip.Clock, second.Samples.Clip.Clock);
        Assert.DoesNotContain(.25f, second.Samples.Times);
        Assert.DoesNotContain(.75f, first.Samples.Times);
        Assert.Throws<ArgumentException>(() => owner.RefineGranny2(curve with { SourceTrack = 1 }, SecondKeys, token));
        Assert.Throws<ArgumentException>(() =>
            owner.RefineGranny2(curve with { ClipClock = other.ClipClock }, SecondKeys, token));
        Assert.Equal(2, owner.Count);
        Assert.Equal(2, owner.NativeRevision);
    }

    /// <summary>Old candidates and external live storage are charged together; repeated keys need no replacement reservation.</summary>
    [Fact]
    public void ReplacementPeakIncludesPreviousCandidateAndCallerStorage()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var owner = new BlendGrannySrtPreparation();
        var retained = owner.RefineGranny2(curve, FirstKeys, token);
        var external = SceneGranny2AnimationSampling.MaximumWorkingBytes - owner.RetainedBytes;
        Assert.Same(retained, owner.RefineGranny2(curve, retained.Samples.Times, token, external));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(Assert.Throws<NotSupportedException>(() =>
            owner.RefineGranny2(curve, SecondKeys, token, external))));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(Assert.Throws<NotSupportedException>(() =>
            owner.RefineGranny2(curve, new float[SceneGranny2AnimationSampling.MaximumKeys + 1], token))));
        Assert.Same(retained, owner.GetGranny2(curve, token));
        Assert.Equal(1, owner.NativeRevision);
    }

    /// <summary>Reentrant writes cannot replace a candidate during refinement; current immutable hits remain available.</summary>
    [Fact]
    public void RefinementRejectsConcurrentPreparationAndReplacement()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw(1);
        var other = Raw(2);
        var owner = new BlendGrannySrtPreparation();
        var initial = owner.GetGranny2(curve, token);
        var visited = false;
        owner.RefineGranny2(curve, FirstKeys, token, chargeWork: _ =>
        {
            if (visited)
            {
                return;
            }

            visited = true;
            Assert.Same(initial, owner.GetGranny2(curve, token));
            Assert.Throws<InvalidOperationException>(() => owner.RefineGranny2(curve, SecondKeys, token));
            Assert.Throws<InvalidOperationException>(() => owner.GetGranny2(other, token));
            Assert.Throws<InvalidOperationException>(() => owner.Get(Legacy(), token));
        });
        Assert.True(visited);
        Assert.Equal(1, owner.NativeRevision);
        var checkedMiss = false;
        owner.GetGranny2(other, token, chargeWork: _ =>
        {
            if (checkedMiss)
            {
                return;
            }

            checkedMiss = true;
            Assert.Throws<InvalidOperationException>(() => owner.RefineGranny2(curve, SecondKeys, token));
        });
        Assert.True(checkedMiss);
        Assert.Equal(1, owner.NativeRevision);
    }

    /// <summary>Creates a cheap original source with distinct clip ownership and unchanged one-second native controls.</summary>
    private static BlendAnimationCurve Raw(float translation)
    {
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, SourceTimes, [translation, 0, 0, translation, 0, 0]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var clip = new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(0, source, clock)],
            durationSeconds: 1, clock: clock);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }

    /// <summary>Creates the existing native family to exercise shared cache capacity.</summary>
    private static BlendAnimationCurve Legacy()
    {
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0], [2, 0, 0]), null,
            cancellationToken: TestContext.Current.CancellationToken);
        var clip = new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(0, source)], durationSeconds: 1);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }
}
