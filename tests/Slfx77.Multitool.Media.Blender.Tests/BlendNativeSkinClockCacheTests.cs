// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Fixture = Slfx77.Multitool.Media.Blender.Tests.BlendNativeSkinClockCellsTests.Fixture;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks actual pose reuse against independently prepared owners without caching vertex results.</summary>
public sealed class BlendNativeSkinClockCacheTests
{
    private static readonly int[] Slots = [0, 1, 0, 0];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly byte[] MixedBytes = [128, 127, 0, 0];
    private static readonly BlendNativeSkinGroup[] Groups = [new(0, 1), new(1, 0)];
    private static readonly BlendNativeSkinGroup[] MixedGroups = [new(0, 128f / 255), new(1, 127f / 255)];
    private static readonly int[] FourSlots = [0, 1, 2, 3];
    private static readonly byte[] FourBytes = [64, 64, 64, 63];
    private static readonly BlendNativeSkinGroup[] FourGroups =
        [new(0, 64f / 255), new(1, 64f / 255), new(2, 64f / 255), new(3, 63f / 255)];
    private static readonly float[] RequestedKey = [.25f];

    [Fact]
    public void ReuseRecomputesDifferentPositionsWeightsAndAllErrorLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var cached = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        _ = Query(cached, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, token);
        var retention = cached.Phase.RetainedBytes;
        var before = cached.Phase.WorkItems;
        var original = new Vector3(2, -3, 5);
        var written = new Vector3(2.001f, -3, 5);
        var actual = Query(cached, Slots, MixedBytes, MixedGroups, original, written, token);
        var reusedWork = cached.Phase.WorkItems - before;
        var fresh = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        before = fresh.Phase.WorkItems;
        var expected = Query(fresh, Slots, MixedBytes, MixedGroups, original, written, token);
        Assert.Equal(expected.Bound, actual.Bound);
        Assert.Equal(expected.Errors, actual.Errors);
        Assert.Equal(expected.Diagnostic, actual.Diagnostic);
        Assert.InRange(reusedWork, 1, fresh.Phase.WorkItems - before - 1);
        Assert.Equal(retention, cached.Phase.RetainedBytes);
        Assert.Equal(0, cached.Preparation.NativeRevision);
    }

    [Theory]
    [InlineData("source-order")]
    [InlineData("inactive-source")]
    [InlineData("group-order")]
    [InlineData("group-count")]
    public void ExactOrderedSupportChangesRequireFreshEvidence(string change)
    {
        var token = TestContext.Current.CancellationToken;
        var cached = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        _ = Query(cached, Slots, Bytes, Groups, Vector3.One, Vector3.One, token);
        int[] slots = change switch
        {
            "source-order" => [1, 0, 0, 0],
            "inactive-source" => [0, 1, 1, 0],
            _ => Slots
        };
        BlendNativeSkinGroup[] groups = change switch
        {
            "group-order" => [new(1, 0), new(0, 1)],
            "group-count" => [new(0, 1)],
            _ => Groups
        };
        var before = cached.Phase.WorkItems;
        var actual = Query(cached, slots, Bytes, groups, Vector3.One, Vector3.One, token);
        var work = cached.Phase.WorkItems - before;
        var fresh = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        before = fresh.Phase.WorkItems;
        var expected = Query(fresh, slots, Bytes, groups, Vector3.One, Vector3.One, token);
        Assert.Equal(expected.Bound, actual.Bound);
        Assert.Equal(expected.Errors, actual.Errors);
        Assert.Equal(fresh.Phase.WorkItems - before, work);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CacheHitUsesCurrentCancellationAndPropagatesItsObserverFailure(bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        using var oldQuery = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var currentQuery = CancellationTokenSource.CreateLinkedTokenSource(token);
        var active = false;
        var failure = new ArithmeticException("Current observer failed during cached point execution.");
        var fixture = BlendNativeSkinClockCellsTests.Create(count =>
        {
            if (active && count == 9) // Actual source point execution, after the cached cell lookup.
            {
                if (cancel)
                {
                    currentQuery.Cancel();
                }
                else
                {
                    throw failure;
                }
            }
        }, jointCount: 2);
        _ = Query(fixture, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, oldQuery.Token);
        oldQuery.Cancel();
        // A canceled earlier query must not poison reuse by a live current caller.
        _ = Query(fixture, Slots, MixedBytes, MixedGroups, Vector3.One, Vector3.One, currentQuery.Token);
        B[] errors = [B.Exact(11), B.Exact(13), B.Exact(17)];
        var expected = errors.ToArray();
        var diagnostic = default(BlendNativePositionDiagnostic);
        var before = fixture.Phase.WorkItems;
        active = true;
        var caught = Record.Exception(() => fixture.Palette.RefineClockCells(fixture.Window.SourcePose,
            0, Slots, Bytes, Groups, Vector3.One, Vector3.One, 7, 0, 1e6, errors, ref diagnostic, currentQuery.Token));
        if (cancel)
        {
            Assert.IsAssignableFrom<OperationCanceledException>(caught);
        }
        else
        {
            Assert.Same(failure, caught);
        }
        Assert.Equal(expected, errors);
        Assert.Equal(default, diagnostic);
        Assert.True(fixture.Phase.WorkItems > before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANewWindowOrBindingCannotReuseAnEarlierQuery(bool newBinding)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        var baselineBytes = fixture.Phase.RetainedBytes;
        _ = Query(fixture, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, token);
        Assert.True(fixture.Phase.RetainedBytes > baselineBytes);
        var work = fixture.Phase.WorkItems;
        if (newBinding)
        {
            var binding = BlendArmatureSceneBinding.Prepare(fixture.Binding.Layout, fixture.Binding.StaticBounds, token,
                count => fixture.Phase.ChargeSelectedWork(count, token));
            fixture = fixture with { Binding = binding, Palette = binding.Enclose(fixture.Window, token) };
        }
        else
        {
            var window = fixture.Phase.Enclose(.5f, .75f, token);
            Assert.Equal(baselineBytes, fixture.Phase.RetainedBytes);
            fixture = fixture with { Window = window, Palette = fixture.Binding.Enclose(window, token) };
        }
        Assert.True(fixture.Phase.WorkItems > work);
        var before = fixture.Phase.WorkItems;
        var actual = Query(fixture, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, token);
        var rebuilt = fixture.Phase.WorkItems - before;
        var fresh = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        before = fresh.Phase.WorkItems;
        var expected = Query(fresh, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, token);
        Assert.Equal(expected.Bound, actual.Bound);
        Assert.Equal(expected.Errors, actual.Errors);
        Assert.Equal(fresh.Phase.WorkItems - before, rebuilt);
    }

    [Fact]
    public void InsufficientOptionalRetentionStreamsWithoutChangingTheProofOrWorkLimit()
    {
        var token = TestContext.Current.CancellationToken;
        // Four 251-node branches share one identity ancestor: each complete chain has 252 nodes,
        // below the 256-node limit. Fourteen 1,005-node cells exceed the unchanged 256 MiB phase cap,
        // while one streamed cell and the required 128 MiB native sampler still fit.
        var streaming = BlendNativeSkinClockCellsTests.Create(jointCount: 4, ancestorCount: 250,
            separateAncestry: true);
        var baselineBytes = streaming.Phase.RetainedBytes;
        var before = streaming.Phase.WorkItems;
        var actual = Query(streaming, FourSlots, FourBytes, FourGroups, Vector3.One, Vector3.One, token);
        var firstWork = streaming.Phase.WorkItems - before;
        Assert.Equal(baselineBytes, streaming.Phase.RetainedBytes);
        before = streaming.Phase.WorkItems;
        var repeated = Query(streaming, FourSlots, FourBytes, FourGroups, Vector3.One, Vector3.One, token);
        Assert.Equal(firstWork, streaming.Phase.WorkItems - before);
        Assert.Equal(actual.Errors, repeated.Errors);
        var independent = BlendNativeSkinClockCellsTests.Create(jointCount: 4, ancestorCount: 250,
            separateAncestry: true);
        var expected = Query(independent, FourSlots, FourBytes, FourGroups, Vector3.One, Vector3.One, token);
        Assert.Equal(expected.Bound, actual.Bound);
        Assert.Equal(expected.Errors, actual.Errors);
        Assert.InRange(streaming.Phase.WorkItems, 1, SceneSourcePoseBounds.MaximumWorkItems);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ObserverReentryCannotEvictTheActiveCachedWindow(bool explicitRelease)
    {
        var token = TestContext.Current.CancellationToken;
        var active = false;
        Fixture? fixture = null;
        fixture = BlendNativeSkinClockCellsTests.Create(count =>
        {
            if (active && count == 9)
            {
                if (explicitRelease)
                {
                    fixture!.Phase.ReleaseOptionalClockCells();
                }
                else
                {
                    fixture!.Phase.Enclose(.5f, .75f, token);
                }
            }
        }, jointCount: 2);
        _ = Query(fixture, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, token);
        active = true;
        Assert.Throws<InvalidOperationException>(() => Query(fixture, Slots, Bytes, Groups, Vector3.One, Vector3.One, token));
        active = false;
        Assert.True(double.IsFinite(Query(fixture, Slots, Bytes, Groups, Vector3.One, Vector3.One, token).Bound));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequiredNativeKeyRefinementEvictsOptionalCellsWithoutRefundingWork(bool deferredBatch)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        // Include destination preparation's separate 8 MiB reservation, not only the phase's 16 MiB.
        // The native sampler's unchanged 128 MiB limit admits required work but not optional cells.
        const long retainedContextBytes = 102L * 1024 * 1024;
        const long destinationBytes = 4096L + SceneGranny2AnimationSampling.MaximumKeys * 128L;
        var owner = BlendNativeHierarchyPreparation.Create(fixture.Evaluator, fixture.Binding.Layout,
            fixture.Preparation, 1, token, retainedContextBytes);
        var binding = BlendArmatureSceneBinding.Prepare(owner.Layout, fixture.Binding.StaticBounds, token, owner.ChargeWork);
        var curve = BlendAnimationCurves.Enumerate(owner.Source.Animations[0]).First();
        var candidate = fixture.Preparation.GetGranny2(curve, token);
        Assert.DoesNotContain(.25f, candidate.Samples.Times);
        var coordinatorBytes = 8192L + owner.Source.Nodes.Count * (2L * sizeof(double)) +
            192L * 16 + SceneGranny2AnimationSampling.MaximumKeys * 16L;
        // Each original track has two translation controls (two times/six values). Refinement retains
        // its prior samples, reserves 64 KiB plus both channel headers and the raw curve, then merges
        // one key. The first replacement adds 140 bytes before the second track is prepared.
        var samplerBytes = 4096L + (candidate.Samples.Times.Count + candidate.Samples.Values.Count) * sizeof(float) +
            64 * 1024L + 2 * 32 + 256 + 8 * sizeof(float) +
            (candidate.Samples.Times.Count + RequestedKey.Length) * 512L + 140;
        var attempts = 0;
        BlendNativeHierarchyPhase? retainedPhase = null;
        long baselineBytes = 0;
        var workBeforeRefinement = 0;
        var phaseWorkBeforeRefinement = 0;
        var result = owner.AnalyzeRefined((index, first, last, window) =>
        {
            if (index is null || attempts > 1)
            {
                return true;
            }
            if (first.Equals(last))
            {
                return !first.Equals(.25f);
            }
            if (first < .5f || (deferredBatch && last > .75f))
            {
                return false;
            }
            var phase = window.MotionOwner!;
            baselineBytes = phase.RetainedBytes;
            var requiredBytes = retainedContextBytes + coordinatorBytes + baselineBytes +
                fixture.Preparation.RetainedBytes + destinationBytes;
            Assert.True(requiredBytes + samplerBytes <= SceneGranny2AnimationSampling.MaximumWorkingBytes);
            var current = fixture with { Phase = phase, Binding = binding, Window = window, Palette = binding.Enclose(window, token) };
            _ = Query(current, Slots, Bytes, Groups, Vector3.One, Vector3.One, token);
            Assert.True(phase.RetainedBytes > baselineBytes);
            Assert.True(requiredBytes + phase.RetainedBytes - baselineBytes > SceneGranny2AnimationSampling.MaximumWorkingBytes);
            Assert.Throws<NotSupportedException>(() => owner.RefineNative(0, RequestedKey, phase.RetainedBytes, token));
            Assert.Equal(0, owner.NativeRevision);
            retainedPhase = phase;
            if (deferredBatch)
            {
                owner.ChargeWork(SceneSourcePoseBounds.MaximumWorkItems / 64);
            }
            workBeforeRefinement = owner.WorkItems;
            phaseWorkBeforeRefinement = phase.WorkItems;
            return true;
        }, index =>
        {
            if (index == 0)
            {
                attempts++;
            }
        }, token);
        Assert.Equal(2, attempts);
        Assert.NotNull(retainedPhase);
        Assert.Equal(baselineBytes, retainedPhase.RetainedBytes);
        Assert.Equal(phaseWorkBeforeRefinement, retainedPhase.WorkItems);
        Assert.True(owner.WorkItems > workBeforeRefinement);
        Assert.Equal(2, result.NativeRevision); // Each of the two original tracks gains the requested key.
        Assert.Contains(.25f, fixture.Preparation.GetGranny2(curve, token).Samples.Times);
        result.RequireCurrentPreparation(fixture.Preparation);
    }

    private static (double Bound, B[] Errors, BlendNativePositionDiagnostic Diagnostic) Query(Fixture fixture,
        int[] slots, byte[] bytes, BlendNativeSkinGroup[] groups, Vector3 original, Vector3 written, CancellationToken token)
    {
        B[] errors = [B.FromBounds(-1e6, 1e6), B.FromBounds(-1e6, 1e6), B.FromBounds(-1e6, 1e6)];
        var diagnostic = default(BlendNativePositionDiagnostic);
        var bound = fixture.Palette.RefineClockCells(fixture.Window.SourcePose, 0, slots, bytes, groups,
            original, written, 7, 0, 1e6, errors, ref diagnostic, token);
        Assert.True(double.IsFinite(bound) && bound < 1e6);
        return (bound, errors, diagnostic);
    }
}
