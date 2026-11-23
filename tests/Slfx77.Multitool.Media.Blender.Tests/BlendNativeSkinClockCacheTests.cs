// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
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
    private static readonly byte[] AdmissionBytes = [192, 63, 0, 0];
    private static readonly int[] OtherInactiveSlots = [0, 1, 1, 0];

    [Fact]
    public void ProductionAdmissionReusesACompleteCoverBeforeFullWindowPointWork()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = BlendNativeSkinClockCellsTests.Create(jointCount: 2);
        fixture = WithWeights(fixture, Slots, AdmissionBytes, token);
        var fullWindowWork = 0;
        var first = Admit(fixture, Vector3.Zero, Vector3.Zero, .2, count =>
        {
            fullWindowWork += count;
            fixture.Phase.ChargeSelectedWork(count, token);
        }, token);
        Assert.InRange(first.Bound, 0, .2);
        Assert.True(fullWindowWork > 0);
        var retained = fixture.Phase.RetainedBytes;
        fixture = WithWeights(fixture, Slots, MixedBytes, token);
        var original = new Vector3(2, -3, 5);
        var written = new Vector3(2.001f, -3, 5);
        var before = fixture.Phase.WorkItems;
        var actual = Admit(fixture, original, written, .2,
            static _ => throw new InvalidOperationException(
                "A complete admitting cover must precede full-window contraction."), token);
        var reusedWork = fixture.Phase.WorkItems - before;
        var fresh = WithWeights(BlendNativeSkinClockCellsTests.Create(jointCount: 2), Slots, MixedBytes, token);
        before = fresh.Phase.WorkItems;
        var expected = Admit(fresh, original, written, .2, count => fresh.Phase.ChargeSelectedWork(count, token),
            token);
        Assert.Equal(expected.Bound, actual.Bound);
        Assert.Equal(expected.Errors, actual.Errors);
        Assert.Equal(expected.Diagnostic, actual.Diagnostic);
        Assert.InRange(reusedWork, 1, fresh.Phase.WorkItems - before - 1);
        Assert.Equal(retained, fixture.Phase.RetainedBytes);
        Assert.Equal(0, fixture.Preparation.NativeRevision);
    }

    [Fact]
    public void ProductionCacheAdmissionUsesCellNormsRatherThanTheDiagnosticHullNorm()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = BlendNativeSkinClockCellsTests.Create(turnAxes: true);
        var first = Admit(fixture, Vector3.Zero, Vector3.Zero, .04,
            count => fixture.Phase.ChargeSelectedWork(count, token), token);
        var actual = Admit(fixture, Vector3.Zero, Vector3.Zero, .04,
            static _ => throw new InvalidOperationException("The completed eight-cell cover should admit."), token);
        Assert.Equal(first.Bound, actual.Bound);
        Assert.Equal(first.Errors, actual.Errors);
        Assert.InRange(actual.Bound, .03, .04);
        Assert.True(BlendNativeSkinPositionBounds.DisplacementNorm(actual.Errors) > .04);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProductionCacheMissDoesNotEvictAnotherBindingOrOrderedSupport(bool differentBinding)
    {
        var token = TestContext.Current.CancellationToken;
        var original = WithWeights(BlendNativeSkinClockCellsTests.Create(jointCount: 2), Slots, MixedBytes, token);
        _ = Admit(original, Vector3.Zero, Vector3.Zero, .2,
            count => original.Phase.ChargeSelectedWork(count, token), token);
        var requested = original;
        if (differentBinding)
        {
            var binding = BlendArmatureSceneBinding.Prepare(original.Binding.Layout, original.Binding.StaticBounds,
                token,
                count => original.Phase.ChargeSelectedWork(count, token));
            requested = original with { Binding = binding, Palette = binding.Enclose(original.Window, token) };
        }
        else
        {
            requested = WithWeights(original, OtherInactiveSlots, MixedBytes, token);
        }

        var retained = original.Phase.RetainedBytes;
        var fallback = new InvalidOperationException("Ordinary contraction remains authoritative on a lookup miss.");
        Assert.Same(fallback, Record.Exception(() => Admit(requested, Vector3.Zero, Vector3.Zero, .2,
            _ => throw fallback, token)));
        Assert.Equal(retained, original.Phase.RetainedBytes);
        var resumed = Admit(original, Vector3.Zero, Vector3.Zero, .2,
            static _ => throw new InvalidOperationException("The earlier exact entry must remain retained."), token);
        Assert.InRange(resumed.Bound, 0, .2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProductionLookupDoesNotConstructMissingCellsOrAdmitAnIncompleteCover(bool retainOneCell)
    {
        var token = TestContext.Current.CancellationToken;
        var pointCalls = 0;
        var armed = false;
        var fixture = BlendNativeSkinClockCellsTests.Create(count =>
        {
            if (armed && count == 9)
            {
                pointCalls++;
            }
        }, jointCount: 2);
        fixture = WithWeights(fixture, Slots, MixedBytes, token);
        if (retainOneCell)
        {
            var cache = fixture.Phase.BeginClockCellQuery(fixture.Window, token);
            try
            {
                void Charge(int count)
                {
                    fixture.Phase.ChargeSelectedWork(count, token);
                }

                var selection = cache.Select(fixture.Binding, fixture.Phase, fixture.Window, Slots, MixedGroups, Charge,
                    token);
                Assert.NotNull(selection);
                var selected = fixture.Phase.EncloseSelected(fixture.Window, selection, .5f, .625f, Charge, token);
                var palette =
                    fixture.Binding.EncloseSelected(fixture.Window, selected.Hierarchy, MixedGroups, Charge, token);
                cache.Retain(.5f, .625f, selected.Source, palette, Charge, token);
            }
            finally
            {
                fixture.Phase.EndClockCellQuery();
            }
        }

        var retained = fixture.Phase.RetainedBytes;
        var fallback = new InvalidOperationException("Missing cover must reach the ordinary pipeline.");
        armed = true;
        Assert.Same(fallback, Record.Exception(() => Admit(fixture, Vector3.Zero, Vector3.Zero, .2,
            _ => throw fallback, token)));
        Assert.Equal(0, pointCalls);
        Assert.Equal(retained, fixture.Phase.RetainedBytes);
    }

    [Fact]
    public void NonAdmittingCachedCoverRetainsTheOrdinaryRefusalResult()
    {
        var token = TestContext.Current.CancellationToken;
        var cached = BlendNativeSkinClockCellsTests.Create();
        _ = Admit(cached, Vector3.Zero, Vector3.Zero, .2,
            count => cached.Phase.ChargeSelectedWork(count, token), token);
        var fallbackWork = 0;
        var actual = Admit(cached, Vector3.One, Vector3.One, 0, count =>
        {
            fallbackWork += count;
            cached.Phase.ChargeSelectedWork(count, token);
        }, token);
        var fresh = BlendNativeSkinClockCellsTests.Create();
        var expected = Admit(fresh, Vector3.One, Vector3.One, 0,
            count => fresh.Phase.ChargeSelectedWork(count, token), token);
        Assert.True(actual.Bound > 0);
        Assert.True(fallbackWork > 0);
        Assert.Equal(expected.Bound, actual.Bound);
        Assert.Equal(expected.Errors, actual.Errors);
        Assert.Equal(expected.Diagnostic, actual.Diagnostic);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EarlyCoverUsesTheActualCallerOutputMatrices(bool sourceOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = BlendNativeSkinClockCellsTests.Create();
        _ = Admit(fixture, Vector3.Zero, Vector3.Zero, .2,
            count => fixture.Phase.ChargeSelectedWork(count, token), token);
        var shifted = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(100, 0, 0));
        var fallback = new InvalidOperationException("Changed output space must not reuse a cached vertex result.");
        B[] errors = [B.Exact(11), B.Exact(13), B.Exact(17), B.Exact(19)];
        var expected = errors.ToArray();
        Assert.Same(fallback, Record.Exception(() => BlendNativeSkinPositionBounds.EncloseForAdmission(fixture.Weights,
            0, Vector3.Zero, Vector3.Zero, fixture.Window.SourcePose.SkinMatrices[0], fixture.Palette,
            sourceOutput ? shifted : fixture.Window.Output.IdealSourceTransform,
            sourceOutput ? fixture.Binding.MeshWorld : BlendMatrixEnvelope.FromAffine(shifted), errors, .2, out _,
            token,
            fixture.Window.SourcePose, 0, _ => throw fallback)));
        Assert.Equal(expected, errors);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("observer")]
    [InlineData("resource")]
    public void ProductionCacheAdmissionPreservesCurrentFailureAndAtomicOutputs(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        using var previous = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var current = CancellationTokenSource.CreateLinkedTokenSource(token);
        var armed = false;
        Exception failure = mode == "resource"
            ? SceneBoundResourceFailure.Create("Actual proof owner refused work.")
            : new ArithmeticException("Actual proof observer failed.");
        var fixture = BlendNativeSkinClockCellsTests.Create(count =>
        {
            if (armed && count == 9)
            {
                if (mode == "cancel")
                {
                    current.Cancel();
                }
                else
                {
                    throw failure;
                }
            }
        });
        _ = Admit(fixture, Vector3.Zero, Vector3.Zero, .2,
            count => fixture.Phase.ChargeSelectedWork(count, previous.Token), previous.Token);
        previous.Cancel();
        _ = Admit(fixture, Vector3.One, Vector3.One, .2,
            static _ => throw new InvalidOperationException("The current token must replace the earlier token."),
            current.Token);
        B[] errors = [B.Exact(11), B.Exact(13), B.Exact(17), B.Exact(19)];
        var expected = errors.ToArray();
        var before = fixture.Phase.WorkItems;
        armed = true;
        var caught = Record.Exception(() => BlendNativeSkinPositionBounds.EncloseForAdmission(fixture.Weights,
            0, Vector3.One, Vector3.One, fixture.Window.SourcePose.SkinMatrices[0], fixture.Palette,
            fixture.Window.Output.IdealSourceTransform, fixture.Binding.MeshWorld, errors, .2, out _, current.Token,
            fixture.Window.SourcePose, 0,
            static _ => throw new InvalidOperationException("Unexpected full-window fallback.")));
        if (mode == "cancel")
        {
            Assert.IsAssignableFrom<OperationCanceledException>(caught);
        }
        else
        {
            Assert.Same(failure, caught);
        }

        Assert.Equal(expected, errors);
        Assert.True(fixture.Phase.WorkItems > before);
    }

    [Fact]
    public void ProductionCacheAdmissionCannotPublishAfterNativeRevisionChanges()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = BlendNativeSkinClockCellsTests.Create();
        _ = Admit(fixture, Vector3.Zero, Vector3.Zero, .2,
            count => fixture.Phase.ChargeSelectedWork(count, token), token);
        var curve = BlendAnimationCurves.Enumerate(fixture.Evaluator.Document.Animations[0]).First();
        fixture.Preparation.RefineGranny2(curve, [.6f], token);
        B[] errors = [B.Exact(11), B.Exact(13), B.Exact(17)];
        var expected = errors.ToArray();
        Assert.Throws<InvalidOperationException>(() => BlendNativeSkinPositionBounds.EncloseForAdmission(
            fixture.Weights,
            0, Vector3.Zero, Vector3.Zero, fixture.Window.SourcePose.SkinMatrices[0], fixture.Palette,
            fixture.Window.Output.IdealSourceTransform, fixture.Binding.MeshWorld, errors, .2, out _, token,
            fixture.Window.SourcePose, 0));
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void ProductionCacheAdmissionCannotReleaseEvidenceFromItsObserver()
    {
        var token = TestContext.Current.CancellationToken;
        var armed = false;
        BlendNativeHierarchyPhase? phase = null;
        var fixture = BlendNativeSkinClockCellsTests.Create(count =>
        {
            if (armed && count == 9)
            {
                phase!.ReleaseOptionalClockCells();
            }
        });
        phase = fixture.Phase;
        _ = Admit(fixture, Vector3.Zero, Vector3.Zero, .2,
            count => phase.ChargeSelectedWork(count, token), token);
        var retained = phase.RetainedBytes;
        armed = true;
        Assert.Throws<InvalidOperationException>(() => Admit(fixture, Vector3.One, Vector3.One, .2,
            static _ => throw new InvalidOperationException("Unexpected full-window fallback."), token));
        Assert.Equal(retained, phase.RetainedBytes);
        armed = false;
        Assert.InRange(Admit(fixture, Vector3.One, Vector3.One, .2,
                static _ => throw new InvalidOperationException("The query guard must be released after failure."),
                token)
            .Bound, 0, .2);
    }

    [Fact]
    public void ProductionCacheAdmissionCannotReplaceThePersistentRemainingAllowance()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = BlendNativeSkinClockCellsTests.Create();
        _ = Admit(fixture, Vector3.Zero, Vector3.Zero, .2,
            count => fixture.Phase.ChargeSelectedWork(count, token), token);
        fixture.Phase.ChargeSelectedWork(
            checked((int)(SceneSourcePoseBounds.MaximumWorkItems - fixture.Phase.WorkItems - 16)), token);
        B[] errors = [B.Exact(11), B.Exact(13), B.Exact(17)];
        var expected = errors.ToArray();
        var failure = Assert.Throws<NotSupportedException>(() => BlendNativeSkinPositionBounds.EncloseForAdmission(
            fixture.Weights, 0, Vector3.One, Vector3.One, fixture.Window.SourcePose.SkinMatrices[0], fixture.Palette,
            fixture.Window.Output.IdealSourceTransform, fixture.Binding.MeshWorld, errors, .2, out _, token,
            fixture.Window.SourcePose, 0));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal(expected, errors);
        Assert.InRange(fixture.Phase.WorkItems, SceneSourcePoseBounds.MaximumWorkItems - 16,
            SceneSourcePoseBounds.MaximumWorkItems);
    }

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
        Assert.Throws<InvalidOperationException>(() =>
            Query(fixture, Slots, Bytes, Groups, Vector3.One, Vector3.One, token));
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
        var binding =
            BlendArmatureSceneBinding.Prepare(owner.Layout, fixture.Binding.StaticBounds, token, owner.ChargeWork);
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
        long workBeforeRefinement = 0;
        long phaseWorkBeforeRefinement = 0;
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
            var current = fixture with
            {
                Phase = phase, Binding = binding, Window = window, Palette = binding.Enclose(window, token)
            };
            _ = Query(current, Slots, Bytes, Groups, Vector3.One, Vector3.One, token);
            Assert.True(phase.RetainedBytes > baselineBytes);
            Assert.True(requiredBytes + phase.RetainedBytes - baselineBytes >
                        SceneGranny2AnimationSampling.MaximumWorkingBytes);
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

    private static Fixture WithWeights(Fixture fixture, int[] slots, byte[] bytes, CancellationToken token)
    {
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(slots, bytes);
        return fixture with
        {
            Weights = BlendNativeSkinWeights.Prepare(influences, influences, 1, fixture.Weights.JointCount, token)
        };
    }

    private static (double Bound, B[] Errors, BlendNativePositionDiagnostic Diagnostic) Admit(Fixture fixture,
        Vector3 original, Vector3 written, double allowance, Action<int> fullWindowWork, CancellationToken token)
    {
        var errors = new B[3];
        var bound = BlendNativeSkinPositionBounds.EncloseForAdmission(fixture.Weights, 0, original, written,
            fixture.Window.SourcePose.SkinMatrices[0], fixture.Palette, fixture.Window.Output.IdealSourceTransform,
            fixture.Binding.MeshWorld, errors, allowance, out var diagnostic, token, fixture.Window.SourcePose, 0,
            fullWindowWork);
        return (bound, errors, diagnostic);
    }

    private static (double Bound, B[] Errors, BlendNativePositionDiagnostic Diagnostic) Query(Fixture fixture,
        int[] slots, byte[] bytes, BlendNativeSkinGroup[] groups, Vector3 original, Vector3 written,
        CancellationToken token)
    {
        B[] errors = [B.FromBounds(-1e6, 1e6), B.FromBounds(-1e6, 1e6), B.FromBounds(-1e6, 1e6)];
        var diagnostic = default(BlendNativePositionDiagnostic);
        var bound = fixture.Palette.RefineClockCells(fixture.Window.SourcePose, 0, slots, bytes, groups,
            original, written, 7, 0, 1e6, errors, ref diagnostic, token);
        Assert.True(double.IsFinite(bound) && bound < 1e6);
        return (bound, errors, diagnostic);
    }
}
