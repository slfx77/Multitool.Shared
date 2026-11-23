using System.Collections.Concurrent;
using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Worlds;

/// <summary>Deterministic ownership boundaries used by complete presenter operations; no window or GPU is allocated.</summary>
public sealed class WorldSceneCompositionOwnerTests
{
    private static readonly int[] ExpectedReplacementCalls = [19];

    /// <summary>Gets the current test cancellation token used to bound asynchronous fixture waits.</summary>
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    /// <summary>
    ///     Replacement drains the cancellation-ignoring worker and runs only the latest queued presentation without
    ///     overlap.
    /// </summary>
    [Fact]
    public async Task ReplacementWaitsForIgnoringCancellationWorkerAndOnlyLatestQueuedActionRuns()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var entered = Signal();
        var canceled = Signal();
        var release = Signal();
        var active = 0;
        var maximum = 0;
        var calls = new List<int>();
        var first = owner.PresentAsync(async token =>
        {
            using var registration = token.Register(() => canceled.TrySetResult(true));
            active++;
            maximum = Math.Max(maximum, active);
            entered.SetResult(true);
            try
            {
                await Wait(release.Task);
                return true;
            }
            finally
            {
                active--;
            }
        }, TestToken);
        await Wait(entered.Task);
        var queued = new List<Task<bool>>();
        for (var index = 0; index < 20; index++)
        {
            var identity = index;
            queued.Add(owner.PresentAsync(_ =>
            {
                active++;
                maximum = Math.Max(maximum, active);
                calls.Add(identity);
                active--;
                return Task.FromResult(true);
            }, TestToken));
        }

        await Wait(canceled.Task);
        Assert.Empty(calls);
        Assert.False(first.IsCompleted);
        release.SetResult(true);
        Assert.False(await Wait(first));
        var results = await Wait(Task.WhenAll(queued));
        Assert.All(results[..^1], result => Assert.False(result));
        Assert.True(results[^1]);
        Assert.Equal(ExpectedReplacementCalls, calls);
        Assert.Equal(1, maximum);
    }

    /// <summary>Clear waits for source exit, and the next presentation waits for the entire clear continuation.</summary>
    [Fact]
    public async Task ClearWaitsForSourceExitAndSerializesItsEntireNativeContinuation()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var entered = Signal();
        var release = Signal();
        var clearEntered = Signal();
        var clearRelease = Signal();
        var sourceExited = false;
        var clearExited = false;
        var nextStarted = false;
        var first = owner.PresentAsync(async _ =>
        {
            entered.SetResult(true);
            await Wait(release.Task);
            sourceExited = true;
            return true;
        }, TestToken);
        await Wait(entered.Task);
        var clear = owner.ClearAsync(async _ =>
        {
            Assert.True(sourceExited);
            clearEntered.SetResult(true);
            await Wait(clearRelease.Task);
            clearExited = true;
        });
        Assert.False(clear.IsCompleted);
        Assert.False(clearEntered.Task.IsCompleted);
        release.SetResult(true);
        await Wait(clearEntered.Task);
        var next = owner.PresentAsync(_ =>
        {
            Assert.True(clearExited);
            nextStarted = true;
            return Task.FromResult(true);
        }, TestToken);
        Assert.False(nextStarted);
        clearRelease.SetResult(true);
        await Wait(clear);
        Assert.False(await Wait(first));
        Assert.True(await Wait(next));
    }

    /// <summary>A queued clear superseded by a later presentation never invokes its destructive action.</summary>
    [Fact]
    public async Task SupersededQueuedClearCannotEraseTheLaterPresentation()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var entered = Signal();
        var release = Signal();
        var cleared = false;
        var first = owner.PresentAsync(async _ =>
        {
            entered.SetResult(true);
            await Wait(release.Task);
            return true;
        }, TestToken);
        await Wait(entered.Task);
        var clear = owner.ClearAsync(_ =>
        {
            cleared = true;
            return Task.CompletedTask;
        });
        var latest = owner.PresentAsync(_ => Task.FromResult(true), TestToken);
        release.SetResult(true);
        await Wait(clear);
        Assert.False(await Wait(first));
        Assert.True(await Wait(latest));
        Assert.False(cleared);
    }

    /// <summary>
    ///     A skipped clear joins its earlier source and native retirement but completes independently of the later
    ///     presentation.
    /// </summary>
    /// <param name="nativeFirst">Whether native retirement completes before the earlier source worker.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SupersededClearDrainsEarlierSourceAndNativeRetirementButNotLaterPresentation(bool nativeFirst)
    {
        await using var owner = new WorldSceneCompositionOwner();
        var sourceEntered = Signal();
        var sourceRelease = Signal();
        var nativeRelease = Signal();
        var laterEntered = Signal();
        var laterRelease = Signal();
        var cleared = false;
        var first = owner.PresentAsync(async _ =>
        {
            sourceEntered.SetResult(true);
            await Wait(sourceRelease.Task);
            return true;
        }, TestToken);
        await Wait(sourceEntered.Task);
        var clear = owner.ClearAsync(_ =>
            {
                cleared = true;
                return Task.CompletedTask;
            },
            () => Wait(nativeRelease.Task));
        var later = owner.PresentAsync(async _ =>
        {
            Assert.True(nativeRelease.Task.IsCompletedSuccessfully);
            laterEntered.SetResult(true);
            await Wait(laterRelease.Task);
            return true;
        }, TestToken);
        try
        {
            Assert.False(clear.IsCompleted);
            if (nativeFirst)
            {
                nativeRelease.SetResult(true);
                Assert.False(clear.IsCompleted);
                Assert.False(first.IsCompleted);
                Assert.False(laterEntered.Task.IsCompleted);
            }

            sourceRelease.SetResult(true);
            Assert.False(await Wait(first));
            if (!nativeFirst)
            {
                Assert.False(clear.IsCompleted);
                Assert.False(laterEntered.Task.IsCompleted);
                nativeRelease.SetResult(true);
            }

            await Wait(clear);
            await Wait(laterEntered.Task);
            Assert.False(later.IsCompleted);
            Assert.False(cleared);
        }
        finally
        {
            sourceRelease.TrySetResult(true);
            nativeRelease.TrySetResult(true);
            laterRelease.TrySetResult(true);
        }

        Assert.True(await Wait(later));
    }

    /// <summary>
    ///     A skipped clear preserves its native-capture failure after source exit without waiting for the later
    ///     presentation to finish.
    /// </summary>
    [Fact]
    public async Task FaultedSkippedClearWaitsEarlierSourceButDoesNotWaitLaterPresentation()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var entered = Signal();
        var release = Signal();
        var laterEntered = Signal();
        var laterRelease = Signal();
        var exited = false;
        var first = owner.PresentAsync(async _ =>
        {
            entered.SetResult(true);
            await Wait(release.Task);
            exited = true;
            return true;
        }, TestToken);
        await Wait(entered.Task);
        var clear = owner.ClearAsync(_ => Task.CompletedTask,
            () => throw new InvalidOperationException("entry-time native capture failure"));
        var later = owner.PresentAsync(async _ =>
        {
            laterEntered.SetResult(true);
            await Wait(laterRelease.Task);
            return true;
        }, TestToken);
        try
        {
            Assert.False(clear.IsCompleted);
            release.SetResult(true);
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => Wait(clear));
            Assert.Equal("entry-time native capture failure", failure.Message);
            Assert.True(exited);
            await Wait(laterEntered.Task);
            Assert.False(later.IsCompleted);
        }
        finally
        {
            release.TrySetResult(true);
            laterRelease.TrySetResult(true);
        }

        Assert.False(await Wait(first));
        Assert.True(await Wait(later));
    }

    /// <summary>
    ///     Reentrant presentation waits for captured retirement, then displays its new scene without the superseded clear
    ///     running.
    /// </summary>
    [Fact]
    public async Task ReentrantRetirementStartsAfterAdmissionAndNeverClearsItsLaterPresentation()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var retirement = Signal();
        Task<bool>? later = null;
        var shown = "old native";
        var cleared = false;
        var clear = owner.ClearAsync(_ =>
        {
            cleared = true;
            return Task.CompletedTask;
        }, () =>
        {
            // This models the controller's synchronous capture/detachment before asynchronous retirement.
            Assert.Equal("old native", shown);
            shown = "detached";
            later = owner.PresentAsync(_ =>
            {
                Assert.True(retirement.Task.IsCompletedSuccessfully);
                shown = "new native";
                return Task.FromResult(true);
            }, TestToken);
            return Wait(retirement.Task);
        });
        Assert.NotNull(later);
        Assert.Equal("detached", shown);
        Assert.False(clear.IsCompleted);
        Assert.False(later.IsCompleted);
        retirement.SetResult(true);
        await Wait(clear);
        Assert.True(await Wait(later));
        Assert.Equal("new native", shown);
        Assert.False(cleared);
    }

    /// <summary>Reentrant disposal joins native clear retirement even when the queued clear action is canceled.</summary>
    [Fact]
    public async Task ReentrantDisposalIncludesClearRetirementAfterItsQueuedActionIsCanceled()
    {
        var owner = new WorldSceneCompositionOwner();
        var retirement = Signal();
        Task? disposal = null;
        var clearRan = false;
        var clear = owner.ClearAsync(_ =>
        {
            clearRan = true;
            return Task.CompletedTask;
        }, () =>
        {
            var disposalAttempt = owner.DisposeAsync();
            disposal = disposalAttempt.AsTask();
            return Wait(retirement.Task);
        });
        Assert.NotNull(disposal);
        Assert.False(disposal.IsCompleted);
        Assert.False(clear.IsCompleted);
        retirement.SetResult(true);
        await Wait(clear);
        await Wait(disposal);
        Assert.False(clearRan);
        var joinAttempt = owner.DisposeAsync();
        Assert.Same(disposal, joinAttempt.AsTask());
    }

    /// <summary>Clear-action and native-retirement failures are reported together only after both operations finish.</summary>
    [Fact]
    public async Task IndependentClearAndNativeFailuresAreReportedOnlyAfterBothDrain()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var actionEntered = Signal();
        var retirement = Signal();
        var clear = owner.ClearAsync(_ =>
        {
            actionEntered.SetResult(true);
            throw new InvalidOperationException("clear action failed");
        }, () => Wait(retirement.Task));
        await Wait(actionEntered.Task);
        Assert.False(clear.IsCompleted);
        retirement.SetException(new ArgumentException("native retirement failed"));
        var failure = await Assert.ThrowsAsync<AggregateException>(() => Wait(clear));
        Assert.Equal(2, failure.InnerExceptions.Count);
        Assert.Contains(failure.InnerExceptions, item => item.Message == "clear action failed");
        Assert.Contains(failure.InnerExceptions, item => item.Message == "native retirement failed");
    }

    /// <summary>Disposal rejects new work, shares its pending task and waits for an admitted source that ignores cancellation.</summary>
    [Fact]
    public async Task DisposalClosesAdmissionAndDrainsIgnoringCancellationSource()
    {
        var owner = new WorldSceneCompositionOwner();
        var entered = Signal();
        var canceled = Signal();
        var release = Signal();
        var exited = false;
        var request = owner.PresentAsync(async token =>
        {
            using var registration = token.Register(() => canceled.TrySetResult(true));
            entered.SetResult(true);
            await Wait(release.Task);
            exited = true;
            return true;
        }, TestToken);
        await Wait(entered.Task);
        var disposalAttempt = owner.DisposeAsync();
        var disposal = disposalAttempt.AsTask();
        var joinAttempt = owner.DisposeAsync();
        Assert.Same(disposal, joinAttempt.AsTask());
        await Wait(canceled.Task);
        Assert.False(disposal.IsCompleted);
        Assert.False(exited);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            owner.PresentAsync(_ => Task.FromResult(true), TestToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => owner.ClearAsync(_ => Task.CompletedTask));
        release.SetResult(true);
        await Wait(disposal);
        Assert.True(exited);
        Assert.False(await Wait(request));
    }

    /// <summary>Successful presentation retains a distinct linked token that is canceled when its external lifetime ends.</summary>
    [Fact]
    public async Task SelectionTokenRemainsAliveAfterPresentationUntilExternalLifetimeEnds()
    {
        await using var owner = new WorldSceneCompositionOwner();
        using var external = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var retained = CancellationToken.None;
        Assert.True(await owner.PresentAsync(token =>
        {
            retained = token;
            return Task.FromResult(true);
        }, external.Token));
        Assert.True(retained.CanBeCanceled);
        Assert.NotEqual(external.Token, retained);
        Assert.False(retained.IsCancellationRequested);
        var canceled = Signal();
        using var registration = retained.Register(() => canceled.TrySetResult(true));
        await external.CancelAsync();
        await Wait(canceled.Task);
        Assert.True(retained.IsCancellationRequested);
    }

    /// <summary>A later presentation cancels the token retained by the completed previous presentation.</summary>
    [Fact]
    public async Task ReplacementCancelsTheCompletedPresentationsRetainedToken()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var retained = CancellationToken.None;
        Assert.True(await owner.PresentAsync(token =>
        {
            retained = token;
            return Task.FromResult(true);
        }, TestToken));
        Assert.True(await owner.PresentAsync(_ => Task.FromResult(true), TestToken));
        Assert.True(retained.IsCancellationRequested);
    }

    /// <summary>External cancellation completes a queued presentation as unaccepted without invoking its factory.</summary>
    [Fact]
    public async Task ExternalCancellationOfQueuedPresentationNeverInvokesItsFactory()
    {
        await using var owner = new WorldSceneCompositionOwner();
        using var external = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var entered = Signal();
        var release = Signal();
        var queuedStarted = false;
        var first = owner.PresentAsync(async _ =>
        {
            entered.SetResult(true);
            await Wait(release.Task);
            return true;
        }, TestToken);
        await Wait(entered.Task);
        var queued = owner.PresentAsync(_ =>
        {
            queuedStarted = true;
            return Task.FromResult(true);
        }, external.Token);
        await external.CancelAsync();
        Assert.False(await Wait(queued));
        Assert.False(queuedStarted);
        release.SetResult(true);
        Assert.False(await Wait(first));
    }

    /// <summary>A reentrant presentation supersedes its caller but starts only after the outer callback returns.</summary>
    [Fact]
    public async Task ReentrantPresentationIsRegisteredBeforeTheEarlierCallbackReturns()
    {
        await using var owner = new WorldSceneCompositionOwner();
        Task<bool>? nested = null;
        var nestedStarted = false;
        var outerReturned = false;
        var outer = owner.PresentAsync(_ =>
        {
            nested = owner.PresentAsync(_ =>
            {
                Assert.True(outerReturned);
                nestedStarted = true;
                return Task.FromResult(true);
            }, TestToken);
            Assert.False(nestedStarted);
            outerReturned = true;
            return Task.FromResult(true);
        }, TestToken);
        Assert.False(await Wait(outer));
        Assert.NotNull(nested);
        Assert.True(await Wait(nested));
        Assert.True(nestedStarted);
    }

    /// <summary>A failing cancellation callback is reported after source exit and retained on repeated disposal joins.</summary>
    [Fact]
    public async Task CancellationCallbackFailureIsReportedAfterDrainAndRemainsOnRetry()
    {
        var owner = new WorldSceneCompositionOwner();
        var entered = Signal();
        var release = Signal();
        var callback = Signal();
        var exited = false;
        var request = owner.PresentAsync(async token =>
        {
            using var registration = token.Register(() =>
            {
                callback.TrySetResult(true);
                throw new InvalidOperationException("injected composition cancellation failure");
            });
            entered.SetResult(true);
            await Wait(release.Task);
            exited = true;
            return true;
        }, TestToken);
        await Wait(entered.Task);
        var shutdownAttempt = owner.DisposeAsync();
        var shutdown = shutdownAttempt.AsTask();
        await Wait(callback.Task);
        Assert.False(shutdown.IsCompleted);
        release.SetResult(true);
        var failure = await Assert.ThrowsAnyAsync<Exception>(() => Wait(shutdown));
        Assert.True(exited);
        Assert.Contains("injected composition cancellation failure", failure.ToString(), StringComparison.Ordinal);
        var joinAttempt = owner.DisposeAsync();
        Assert.Same(shutdown, joinAttempt.AsTask());
        Assert.False(await Wait(request));
    }

    /// <summary>Shutdown requested by a cancellation callback includes the registered replacement without starting it.</summary>
    [Fact]
    public async Task ReentrantShutdownFromCancellationIncludesTheAlreadyRegisteredReplacement()
    {
        var owner = new WorldSceneCompositionOwner();
        var entered = Signal();
        var release = Signal();
        var shutdownPublished = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var nextStarted = false;
        var first = owner.PresentAsync(async token =>
        {
            using var registration =
                token.Register(() => shutdownPublished.TrySetResult(owner.DisposeAsync().AsTask()));
            entered.SetResult(true);
            await Wait(release.Task);
            return true;
        }, TestToken);
        await Wait(entered.Task);
        var next = owner.PresentAsync(_ =>
        {
            nextStarted = true;
            return Task.FromResult(true);
        }, TestToken);
        var shutdown = await Wait(shutdownPublished.Task);
        Assert.False(shutdown.IsCompleted);
        Assert.False(nextStarted);
        release.SetResult(true);
        await Wait(shutdown);
        Assert.False(await Wait(first));
        Assert.False(await Wait(next));
        Assert.False(nextStarted);
    }

    /// <summary>Serialized recomposition shares one real model-cache miss instead of loading the same model concurrently.</summary>
    [Fact]
    public async Task ActualComposerCannotDuplicateAnInFlightCacheMissAcrossRecomposition()
    {
        await using var owner = new WorldSceneCompositionOwner();
        var content = new GatedContent();
        var document = new WorldSceneDocument(new MapCoordinateSpace("owner", null, "units"), Vector3.UnitZ,
            SceneUnits.Unknown, new Bounds3(new Vector3(-1), new Vector3(1)))
        {
            Instances = [new WorldSceneInstance(1, "same model", Matrix4x4.Identity)], Content = content
        };
        var presentation = new WorldScenePresentation(
            new WorldEntry("owner", "owner", WorldEntryKind.Exterior, "group", WorldCapabilities.Scene3D, 1), document);
        var plan = WorldSceneCompositionPlan.Create(document, cancellationToken: TestToken);
        var cache = new ConcurrentDictionary<string, ModelDocument?>(StringComparer.Ordinal);

        // <summary>Runs the actual composer with the shared fixture cache and reports whether its one model is missing.</summary>
        // <param name="token">Selection token passed through task scheduling and composition.</param>
        async Task<bool> Compose(CancellationToken token)
        {
            var result = await Task.Run(() => WorldSceneModelComposer.ComposeAsync(presentation, plan, content,
                null, false, cache, token), token);
            return result.MissingCount == 1;
        }

        var first = owner.PresentAsync(Compose, TestToken);
        await Wait(content.Entered.Task);
        var next = owner.PresentAsync(Compose, TestToken);
        Assert.Equal(1, content.Calls);
        Assert.False(next.IsCompleted);
        content.Release.SetResult(true);
        Assert.False(await Wait(first));
        Assert.True(await Wait(next));
        Assert.Equal(1, content.Calls);
        Assert.Equal(1, content.MaximumActive);
        Assert.Equal(0, content.Active);
    }

    /// <summary>Creates a Boolean completion signal whose continuations run asynchronously.</summary>
    private static TaskCompletionSource<bool> Signal()
    {
        return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Waits for a fixture task with a ten-second timeout and the current test cancellation token.</summary>
    /// <param name="task">Task to join without replacing its failure.</param>
    private static Task Wait(Task task)
    {
        return task.WaitAsync(TimeSpan.FromSeconds(10), TestToken);
    }

    /// <summary>Waits for a fixture result with a ten-second timeout and the current test cancellation token.</summary>
    /// <param name="task">Task whose result is returned.</param>
    /// <typeparam name="T">Result type preserved by the bounded wait.</typeparam>
    private static Task<T> Wait<T>(Task<T> task)
    {
        return task.WaitAsync(TimeSpan.FromSeconds(10), TestToken);
    }

    /// <summary>Intentionally ignores cancellation until the test releases its real source read.</summary>
    private sealed class GatedContent : IWorldSceneContentProvider
    {
        private int _active;
        private int _calls;
        private int _maximumActive;
        internal TaskCompletionSource<bool> Entered { get; } = Signal();
        internal TaskCompletionSource<bool> Release { get; } = Signal();

        /// <summary>Reads the total number of entered model-load calls with volatile visibility.</summary>
        internal int Calls => Volatile.Read(ref _calls);

        /// <summary>Reads the number of model loads still waiting or completing.</summary>
        internal int Active => Volatile.Read(ref _active);

        /// <summary>Reads the largest observed number of concurrent model-load calls.</summary>
        internal int MaximumActive => Volatile.Read(ref _maximumActive);

        /// <summary>
        ///     Records entry and peak concurrency, waits for the release signal and returns a missing model while always
        ///     decrementing the active count.
        /// </summary>
        /// <param name="modelKey">Unused model identity; every call is gated and returns no model.</param>
        /// <param name="cancellationToken">Intentionally ignored selection token; the gate wait uses the test token and timeout.</param>
        public async ValueTask<ModelDocument?> LoadModelAsync(string modelKey,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            var active = Interlocked.Increment(ref _active);
            var prior = Volatile.Read(ref _maximumActive);
            while (active > prior)
            {
                var observed = Interlocked.CompareExchange(ref _maximumActive, active, prior);
                if (observed == prior)
                {
                    break;
                }

                prior = observed;
            }

            Entered.TrySetResult(true);
            try
            {
                await Wait(Release.Task);
                return null;
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }

        /// <summary>Completes immediately with no decoded sprite.</summary>
        /// <param name="spriteKey">Unused sprite identity.</param>
        /// <param name="cancellationToken">Unused token; no loading work is scheduled.</param>
        public ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<DecodedImage?>(null);
        }
    }
}
