// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks candidate-key subdivision without replacing complete window acceptance or native refusal.</summary>
public sealed class BlendNativeKeySubdivisionTests
{
    /// <summary>Irregular emitted keys reach their actual chords without inserting arbitrary dyadic samples.</summary>
    [Fact]
    public void IrregularCandidateChordsAreCoveredWithoutResampling()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, preparation, curve) = Prepare([.3f, .7f]);
        var candidate = preparation.GetGranny2(curve, token);
        var revision = preparation.NativeRevision;
        var probes = new List<float>();
        var covering = new List<(float First, float Last)>();
        var result = owner.AnalyzeRefined((index, first, last, _) =>
        {
            if (index is null)
            {
                return true;
            }

            if (first.Equals(last))
            {
                // The old dyadic path probes .5 here and would ask for an unnecessary new source key.
                Assert.Contains(first, candidate.Samples.Times);
                probes.Add(first);
                return true;
            }

            if (candidate.Destination.TryCreateMotion(first, last, owner.ChargeWork, token) is null)
            {
                return false;
            }

            covering.Add((first, last));
            return true;
        }, static _ => { }, token);

        Assert.Equal(new[] { .3f, .7f }, probes);
        Assert.Equal(new[] { (0f, .3f), (.3f, .7f), (.7f, 1f) }, covering);
        Assert.Equal(4, result.AcceptedWindowCount);
        Assert.Equal(revision, preparation.NativeRevision);
        Assert.Same(candidate, preparation.GetGranny2(curve, token));
        result.RequireCurrentPreparation(preparation);
    }

    /// <summary>A passing whole clip stays whole even when it contains many native candidate keys.</summary>
    [Fact]
    public void AcceptedParentDoesNotForceKeySubdivision()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, preparation, _) = Prepare([.1f, .3f, .7f, .9f]);
        var visits = new List<(float First, float Last)>();
        var result = owner.AnalyzeRefined((index, first, last, _) =>
        {
            if (index is not null)
            {
                visits.Add((first, last));
            }

            return true;
        }, static _ => { }, token);
        Assert.Equal(new[] { (0f, 1f) }, visits);
        Assert.Equal(2, result.AcceptedWindowCount);
        Assert.Equal(1, preparation.NativeRevision);
    }

    /// <summary>Only strictly interior original output seconds are selected, with deterministic ties.</summary>
    [Theory]
    [InlineData(0f, 1f, .25f)]
    [InlineData(.25f, 1f, .75f)]
    [InlineData(0f, .75f, .25f)]
    [InlineData(.25f, .75f, null)]
    [InlineData(0f, .25f, null)]
    public void NativeKeySearchExcludesEndpoints(float first, float last, float? expected)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, _) = Prepare([.25f, .75f]);
        var phase = owner.PreparePhase(0, token);
        var before = owner.WorkItems;
        Assert.Equal(expected, phase.FindNativeKeySplit(first, last, token));
        Assert.True(owner.WorkItems > before);
    }

    /// <summary>Adjacent stored output instants keep the existing two-singleton coverage rule.</summary>
    [Fact]
    public void AdjacentOutputInstantsHaveNoInteriorSplit()
    {
        var token = TestContext.Current.CancellationToken;
        var first = .3f;
        var last = MathF.BitIncrement(first);
        var (owner, _, _) = Prepare([first, last]);
        var phase = owner.PreparePhase(0, token);
        Assert.Null(phase.FindNativeKeySplit(first, last, token));
    }

    /// <summary>Track order does not change ties, and a key absent from another track still requests real refinement.</summary>
    /// <param name="reverseTracks">Reverses which independent native track already samples the earlier key.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndependentTracksKeepExactKeyMembership(bool reverseTracks)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, preparation, _) = Prepare(reverseTracks ? [.375f] : [.625f],
            reverseTracks ? [.625f] : [.375f]);
        var phase = owner.PreparePhase(0, token);
        var split = Assert.IsType<float>(phase.FindNativeKeySplit(0, 1, token));
        Assert.Equal(.375f, split);
        Assert.True(phase.Enclose(split, split, token).HasAbsentNativeSample);
        var revision = preparation.NativeRevision;
        owner.RefineNative(0, [split], phase.RetainedBytes, token);
        Assert.Equal(revision + 1, preparation.NativeRevision);
        var refreshed = owner.PreparePhase(0, token);
        Assert.False(refreshed.Enclose(split, split, token).HasAbsentNativeSample);
    }

    /// <summary>Native keys are already playback seconds and are not remapped through a source clock a second time.</summary>
    [Fact]
    public void ReversedClockKeepsExactOutputKey()
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new SceneAnimationClock(-1, 1, 0, 2, SceneAnimationCycle.Clamp);
        var (owner, preparation, curve) = Prepare([.3f], clock: clock);
        var phase = owner.PreparePhase(0, token);
        var split = Assert.IsType<float>(phase.FindNativeKeySplit(0, 1, token));
        Assert.Equal(BitConverter.SingleToInt32Bits(.3f), BitConverter.SingleToInt32Bits(split));
        Assert.NotEqual(split, clock.Map(split));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(owner.Source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, split, token);
        var destination = preparation.GetGranny2(curve, token).Destination.Enclose(split, split, token);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(pose.WorldMatrices.Span[0][lane / 4, lane % 4],
                destination.Components[lane].Low, destination.Components[lane].High);
        }
    }

    /// <summary>Search work is admitted before visits and cannot reset the persistent complete-scene budget.</summary>
    [Fact]
    public void NativeKeySearchPreservesWorkFailureAndCandidate()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, preparation, curve) = Prepare([.3f, .7f]);
        var phase = owner.PreparePhase(0, token);
        var candidate = preparation.GetGranny2(curve, token);
        owner.ChargeWork(checked((int)(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems)));
        var failure = Assert.Throws<NotSupportedException>(() => phase.FindNativeKeySplit(0, 1, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, owner.WorkItems);
        Assert.Same(candidate, preparation.GetGranny2(curve, token));
    }

    /// <summary>Cancellation stops lookup before work, and candidate replacement invalidates borrowed timelines.</summary>
    [Fact]
    public void NativeKeySearchRejectsCancellationAndStaleRevision()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, preparation, curve) = Prepare([.3f, .7f]);
        var phase = owner.PreparePhase(0, token);
        var before = owner.WorkItems;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => phase.FindNativeKeySplit(0, 1, cancellation.Token));
        Assert.Equal(before, owner.WorkItems);
        preparation.RefineGranny2(curve, [.6f], token);
        Assert.Throws<InvalidOperationException>(() => phase.FindNativeKeySplit(0, 1, token));
        Assert.Equal(before, owner.WorkItems);
    }

    /// <summary>Creates one original nonlinear native source and exact emitted candidates at requested output keys.</summary>
    /// <param name="keys">Additional source sample times; these are real destination controls, not mocked boundaries.</param>
    /// <param name="secondKeys">Optional independent native child timeline for cross-track selection.</param>
    /// <param name="clock">Optional original clip clock, separate from sampled output keys.</param>
    /// <returns>A persistent coordinator, candidate owner and original native curve.</returns>
    private static (BlendNativeHierarchyPreparation Owner, BlendGrannySrtPreparation Preparation, BlendAnimationCurve
        Curve)
        Prepare(IReadOnlyList<float> keys, IReadOnlyList<float>? secondKeys = null, SceneAnimationClock? clock = null)
    {
        var token = TestContext.Current.CancellationToken;
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 2], [0, 0, 0, 1, 0, 0, 1, 0]), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var tracks = new List<SceneMatrixTrack> { new(0, native) };
        var nodes = new List<SceneNode>
        {
            new("root", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), secondKeys is null ? [] : [1])
        };
        if (secondKeys is not null)
        {
            tracks.Add(new SceneMatrixTrack(1, native));
            nodes.Add(new SceneNode("child", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24)));
        }

        var clip = new SceneAnimation("irregular", [], matrixTracks: tracks, durationSeconds: 1, clock: clock);
        var source = new ModelDocument("fixture", "native key subdivision", [new SceneDefinition("scene", [0])],
            nodes, [], animations: [clip]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, secondKeys is null ? [0] : [0, 1], token);
        var preparation = new BlendGrannySrtPreparation();
        var curves = BlendAnimationCurves.Enumerate(clip).ToArray();
        var curve = curves[0];
        preparation.GetGranny2(curve, token);
        preparation.RefineGranny2(curve, keys, token);
        if (secondKeys is not null)
        {
            preparation.GetGranny2(curves[1], token);
            preparation.RefineGranny2(curves[1], secondKeys, token);
        }

        return (BlendNativeHierarchyPreparation.Create(evaluator, layout, preparation, 1, token), preparation, curve);
    }
}
