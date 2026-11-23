// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks retained execution, finite grants and cancellation before any partial publication.</summary>
public sealed class BlendNativePreparationBatchesTests
{
    private static readonly int[] SmallGrants = [2, 2, 2, 2];
    private static readonly int[] AtomicGrants = [3, 2];

    /// <summary>Small slices preserve the exact stack, order and worker instead of calling preparation again.</summary>
    [Fact]
    public async Task SlicesRetainOneStackAndDoNotExecuteAheadOfTheirGrant()
    {
        var visits = new List<int>();
        var grants = new List<int>();
        var entries = 0;
        var result = await BlendNativePreparationBatches.RunAsync(batches =>
        {
            entries++;
            var thread = Environment.CurrentManagedThreadId;
            Span<int> retained = stackalloc int[1];
            retained[0] = 7;
            for (var index = 0; index < 9; index++)
            {
                batches.Charge(1);
                Assert.Equal(thread, Environment.CurrentManagedThreadId);
                visits.Add(index);
                retained[0] += index;
            }

            return retained[0];
        }, TestContext.Current.CancellationToken, 2, (grant, _) =>
        {
            grants.Add(grant);
            Assert.Equal(grants.Count * 2, visits.Count);
            return ValueTask.CompletedTask;
        });
        Assert.Equal(1, entries);
        Assert.Equal(43, result);
        Assert.Equal(Enumerable.Range(0, 9), visits);
        Assert.Equal(SmallGrants, grants);
    }

    /// <summary>A larger atomic operation gets one exact bounded grant, never several prepaid slices.</summary>
    [Fact]
    public async Task LargerAtomicChargesReceiveOneExactGrantAndOversizedChargesRefuse()
    {
        var grants = new List<int>();
        await BlendNativePreparationBatches.RunAsync(batches =>
        {
            batches.Charge(3);
            Assert.Equal(0, batches.RemainingWork);
            batches.Charge(1);
            Assert.Equal(1, batches.RemainingWork);
            var failure = Assert.Throws<NotSupportedException>(() =>
                batches.Charge(SceneSourcePoseBounds.MaximumWorkItems + 1));
            Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
            Assert.Equal(1, batches.RemainingWork);
            return true;
        }, TestContext.Current.CancellationToken, 2, (grant, _) =>
        {
            grants.Add(grant);
            return ValueTask.CompletedTask;
        });
        Assert.Equal(AtomicGrants, grants);
    }

    /// <summary>Cancellation while suspended retires the stack and preserves caller token and failure ownership.</summary>
    [Fact]
    public async Task SuspendedCancellationRetiresWorkerAndPreservesOriginalTokenAndData()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var retainedOwner = new object();
        var visited = 0;
        var retired = false;
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BlendNativePreparationBatches.RunAsync(batches =>
            {
                try
                {
                    batches.Charge(1);
                    visited++;
                    batches.Charge(1);
                    visited++;
                    return true;
                }
                catch (OperationCanceledException error)
                {
                    error.Data["retainedOwner"] = retainedOwner;
                    throw;
                }
                finally
                {
                    retired = true;
                }
            }, cancellation.Token, 1, async (_, _) => { await cancellation.CancelAsync(); }));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Same(retainedOwner, failure.Data["retainedOwner"]);
        Assert.Equal(1, visited);
        Assert.True(retired);
    }

    /// <summary>Either side's genuine fault propagates once; a suspended worker always unwinds before return.</summary>
    /// <param name="driverFails">Whether the scheduling observer or resumed numerical body fails.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FaultsAreNotYieldsAndRetireTheSingleWorker(bool driverFails)
    {
        var expected = new InvalidDataException("terminal preparation failure");
        var entries = 0;
        var retired = false;
        var actual = await Assert.ThrowsAsync<InvalidDataException>(() =>
            BlendNativePreparationBatches.RunAsync<bool>(batches =>
            {
                entries++;
                try
                {
                    batches.Charge(1);
                    batches.Charge(1);
                    throw expected;
                }
                finally
                {
                    retired = true;
                }
            }, TestContext.Current.CancellationToken, 1, (_, _) =>
            {
                if (driverFails)
                {
                    throw expected;
                }

                return ValueTask.CompletedTask;
            }));
        Assert.Same(expected, actual);
        Assert.Equal(1, entries);
        Assert.True(retired);
    }

    /// <summary>A failed grant, cancellation callback and worker unwind all survive the mandatory join.</summary>
    [Fact]
    public async Task DriverAndRetirementFailuresPreserveEveryFaultAndJoinTheWorker()
    {
        var driverFailure = new InvalidDataException("grant observer failed");
        var cancellationFailure = new IOException("cancellation callback failed");
        var workerFailure = new InvalidOperationException("worker retirement failed");
        var retainedOwner = new object();
        workerFailure.Data["retainedOwner"] = retainedOwner;
        using var callbackRan = new ManualResetEventSlim();
        var retired = false;
        var failure = await Assert.ThrowsAsync<AggregateException>(() =>
            BlendNativePreparationBatches.RunAsync<bool>(batches =>
            {
                using var registration = batches.Token.Register(() =>
                {
                    callbackRan.Set();
                    throw cancellationFailure;
                });
                try
                {
                    batches.Charge(1);
                    batches.Charge(1);
                    return true;
                }
                catch (OperationCanceledException)
                {
                    // Keep the callback registered until it has run; its scheduling order is not part of this test.
                    callbackRan.Wait(TestContext.Current.CancellationToken);
                    throw workerFailure;
                }
                finally
                {
                    retired = true;
                }
            }, TestContext.Current.CancellationToken, 1, (_, _) => throw driverFailure));
        var failures = failure.Flatten().InnerExceptions;
        Assert.Equal(3, failures.Count);
        Assert.Contains(driverFailure, failures);
        Assert.Contains(cancellationFailure, failures);
        Assert.Contains(workerFailure, failures);
        Assert.Same(retainedOwner, workerFailure.Data["retainedOwner"]);
        Assert.True(retired);
    }

    /// <summary>A canceled scheduling observer cannot hide the worker's cancellation token or retained ownership.</summary>
    [Fact]
    public async Task CanceledGrantObserverPreservesCallerTokenAndBothFailuresData()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var workerOwner = new object();
        var driverOwner = new object();
        OperationCanceledException? workerFailure = null;
        OperationCanceledException? driverFailure = null;
        var retired = false;
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BlendNativePreparationBatches.RunAsync(batches =>
            {
                try
                {
                    batches.Charge(1);
                    batches.Charge(1);
                    return true;
                }
                catch (OperationCanceledException error)
                {
                    error.Data["workerOwner"] = workerOwner;
                    workerFailure = error;
                    throw;
                }
                finally
                {
                    retired = true;
                }
            }, cancellation.Token, 1, async (_, workerToken) =>
            {
                await cancellation.CancelAsync();
                driverFailure = new OperationCanceledException(workerToken);
                driverFailure.Data["driverOwner"] = driverOwner;
                throw driverFailure;
            }));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Same(workerOwner, failure.Data["workerOwner"]);
        Assert.Same(driverOwner, failure.Data["driverOwner"]);
        var originals = Assert.IsType<AggregateException>(failure.InnerException).InnerExceptions;
        Assert.NotNull(driverFailure);
        Assert.NotNull(workerFailure);
        Assert.Contains(driverFailure, originals);
        Assert.Contains(workerFailure, originals);
        Assert.True(retired);
    }

    /// <summary>One retained phase can outlive the old lifetime cap while each Core query stays bounded and unchanged.</summary>
    [Fact]
    public async Task BatchedOwnerAndPhaseKeepLongTotalsWithoutExhaustingNewQueries()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, [0], token);
        var legacy = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null,
            new BlendGrannySrtPreparation(), 1, token);
        var expected = legacy.Enclose(0, 0, token);
        Assert.Throws<NotSupportedException>(() =>
            legacy.ChargeSelectedWork(SceneSourcePoseBounds.MaximumWorkItems, token));

        var grants = 0;
        var totals = await BlendNativePreparationBatches.RunAsync(batches =>
        {
            var owner = BlendNativeHierarchyPreparation.Create(evaluator, layout, new BlendGrannySrtPreparation(),
                1, batches.Token, batches: batches);
            var phase = owner.PreparePhase(null, batches.Token);
            phase.ChargeSelectedWork(SceneSourcePoseBounds.MaximumWorkItems, batches.Token);
            var actual = phase.Enclose(0, 0, batches.Token);
            Assert.Equal(expected.SourcePose.WorldMatrices[0].Components,
                actual.SourcePose.WorldMatrices[0].Components);
            Assert.Equal(expected.Hierarchy[0].MaximumAbsoluteComponentError,
                actual.Hierarchy[0].MaximumAbsoluteComponentError);
            return (Owner: owner.WorkItems, Phase: phase.WorkItems);
        }, token, 8, (_, _) =>
        {
            grants++;
            return ValueTask.CompletedTask;
        });
        Assert.True(grants > 1);
        Assert.True(totals.Owner > SceneSourcePoseBounds.MaximumWorkItems);
        Assert.True(totals.Phase > SceneSourcePoseBounds.MaximumWorkItems);
    }

    /// <summary>A caller changing native candidates during a yield cannot publish an old phase's evidence.</summary>
    [Fact]
    public async Task RevisionChangesDuringSuspensionStillRefuseStalePublication()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]), null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var animation =
            new SceneAnimation("clip", [], matrixTracks: [new SceneMatrixTrack(0, curve)], durationSeconds: 1);
        var source = Document([animation]);
        var preparation = new BlendGrannySrtPreparation();
        var original = BlendAnimationCurves.Enumerate(animation).Single();
        var inCallback = false;
        var replaced = false;
        BlendNativeHierarchyResult? published = null;
        await Assert.ThrowsAsync<InvalidOperationException>(() => BlendNativePreparationBatches.RunAsync(batches =>
        {
            var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, batches.Token);
            var layout = BlendNativeHierarchyLayout.Create(source, [0], batches.Token);
            var owner = BlendNativeHierarchyPreparation.Create(evaluator, layout, preparation, 1, batches.Token,
                batches: batches);
            published = owner.Analyze((index, _, _, _) =>
            {
                if (index is null)
                {
                    return true;
                }

                inCallback = true;
                owner.ChargeWork(SceneSourcePoseBounds.MaximumWorkItems);
                inCallback = false;
                return true;
            }, batches.Token);
            return published;
        }, token, 8, (_, _) =>
        {
            if (inCallback && !replaced)
            {
                preparation.RefineGranny2(original, [.5f], token);
                replaced = true;
            }

            return ValueTask.CompletedTask;
        }));
        Assert.True(replaced);
        Assert.Null(published);
    }

    /// <summary>Provides one native identity root without renderer or corpus dependencies.</summary>
    private static ModelDocument Document(IReadOnlyList<SceneAnimation>? animations = null)
    {
        return new("fixture", "bounded preparation", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("root", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))
        ], [], animations: animations);
    }
}
