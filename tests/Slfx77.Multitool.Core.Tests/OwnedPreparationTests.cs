using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies actual resource ownership when preparation outlives selection or shutdown.</summary>
public sealed class OwnedPreparationTests
{
    /// <summary>A newer accepted result survives while an older factory ignoring cancellation is released exactly once.</summary>
    [Fact]
    public async Task NewSelectionDisposesLateOldResultWithoutDisposingAcceptedResult()
    {
        await using var jobs = new OwnedPreparation<TestOwnedResource>();
        var oldResult = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldOwner = new TestOwnedResource();
        var newOwner = new TestOwnedResource();
        TestOwnedResource? accepted = null;
        var old = jobs.RunAsync(_ => oldResult.Task, value => accepted = value, TestContext.Current.CancellationToken);
        Assert.True(await jobs.RunAsync(_ => Task.FromResult(newOwner), value => accepted = value,
            TestContext.Current.CancellationToken));
        oldResult.SetResult(oldOwner);
        Assert.False(await old);
        Assert.Same(newOwner, accepted);
        Assert.Equal(1, oldOwner.DisposeCount);
        Assert.Equal(0, newOwner.DisposeCount);
        await newOwner.DisposeAsync();
    }

    /// <summary>Source cancellation rejects a late owner even if the factory does not observe its token.</summary>
    [Fact]
    public async Task SourceCancellationDisposesReturnedOwner()
    {
        await using var jobs = new OwnedPreparation<TestOwnedResource>();
        using var source = new CancellationTokenSource();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new TestOwnedResource();
        var adopted = false;
        var pending = jobs.RunAsync(_ => returned.Task, _ => adopted = true, source.Token);
        source.Cancel();
        returned.SetResult(owner);
        Assert.False(await pending);
        Assert.False(adopted);
        Assert.Equal(1, owner.DisposeCount);
    }

    /// <summary>Shutdown does not return until an uncancellable factory's result finishes its asynchronous cleanup.</summary>
    [Fact]
    public async Task ShutdownDrainsLateResultAndItsAsyncDisposal()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDisposal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposalStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new TestOwnedResource(async () =>
        {
            disposalStarted.SetResult();
            await releaseDisposal.Task;
        });
        var pending = jobs.RunAsync(_ => returned.Task, _ => throw new InvalidOperationException("Must not adopt."),
            TestContext.Current.CancellationToken);
        var shutdown = jobs.DisposeAsync().AsTask();
        try
        {
            Assert.False(shutdown.IsCompleted);
            await Assert.ThrowsAsync<ObjectDisposedException>(() =>
                jobs.RunAsync(_ => Task.FromResult(owner), _ => { }, TestContext.Current.CancellationToken));
            returned.SetResult(owner);
            await disposalStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.False(shutdown.IsCompleted);
        }
        finally
        {
            returned.TrySetResult(owner);
            releaseDisposal.TrySetResult();
        }

        await shutdown.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(await pending);
        await jobs.DisposeAsync();
        Assert.Equal(1, owner.DisposeCount);
    }

    /// <summary>A failed synchronous adoption retains no resource and reports the original failure.</summary>
    [Fact]
    public async Task AdoptionFailureDisposesTheUntransferredOwner()
    {
        await using var jobs = new OwnedPreparation<TestOwnedResource>();
        var owner = new TestOwnedResource();
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => jobs.RunAsync(
            _ => Task.FromResult(owner), _ => throw new InvalidOperationException("attach failed"),
            TestContext.Current.CancellationToken));
        Assert.Equal("attach failed", failure.Message);
        Assert.Equal(1, owner.DisposeCount);
    }

    /// <summary>A superseded factory failure cannot fail the newer request or cause its resource to be discarded.</summary>
    [Fact]
    public async Task StaleFactoryFailureIsNotPublishedAsCurrentFailure()
    {
        await using var jobs = new OwnedPreparation<TestOwnedResource>();
        var old = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = jobs.RunAsync(_ => old.Task, _ => { }, TestContext.Current.CancellationToken);
        var owner = new TestOwnedResource();
        Assert.True(await jobs.RunAsync(_ => Task.FromResult(owner), _ => { }, TestContext.Current.CancellationToken));
        old.SetException(new IOException("old read failed"));
        Assert.False(await pending);
        Assert.Equal(0, owner.DisposeCount);
        await owner.DisposeAsync();
    }

    /// <summary>Cleanup errors from discarded resources are observable instead of silently leaking temporary files.</summary>
    [Fact]
    public async Task DiscardCleanupFailureReachesTheOwningRequest()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new TestOwnedResource(() => Task.FromException(new IOException("delete failed")));
        var pending = jobs.RunAsync(_ => returned.Task, _ => { }, TestContext.Current.CancellationToken);
        jobs.Cancel();
        returned.SetResult(owner);
        var failure = await Assert.ThrowsAsync<IOException>(() => pending);
        Assert.Equal("delete failed", failure.Message);
        Assert.Equal(1, owner.DisposeCount);
        var shutdownFailure = await Assert.ThrowsAsync<IOException>(() => jobs.DisposeAsync().AsTask());
        Assert.Equal("delete failed", shutdownFailure.Message);
        Assert.Equal(2, owner.DisposeCount);
    }

    /// <summary>Discarded cleanup is retried without replaying preparation or reclaiming an accepted result.</summary>
    [Fact]
    public async Task DiscardedOwnerCleanupRetryDoesNotReplayPreparationOrDisposeAcceptedOwner()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var originalFailure = new IOException("first delete failed");
        var cleanupCalls = 0;
        var factoryCalls = 0;
        var adoptionCalls = 0;
        var staleOwner = new TestOwnedResource(() => ++cleanupCalls == 1
            ? Task.FromException(originalFailure)
            : Task.CompletedTask);
        var acceptedOwner = new TestOwnedResource();
        var pending = jobs.RunAsync(_ =>
            {
                factoryCalls++;
                return returned.Task;
            }, _ => throw new InvalidOperationException("Must not adopt stale result."),
            TestContext.Current.CancellationToken);
        Assert.True(await jobs.RunAsync(_ =>
        {
            factoryCalls++;
            return Task.FromResult(acceptedOwner);
        }, _ => adoptionCalls++, TestContext.Current.CancellationToken));
        returned.SetResult(staleOwner);
        Assert.Same(originalFailure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.Equal(1, staleOwner.DisposeCount);
        Assert.Throws<InvalidOperationException>(() =>
        {
            _ = jobs.RunAsync(_ =>
            {
                factoryCalls++;
                return Task.FromResult(new TestOwnedResource());
            }, _ => adoptionCalls++, TestContext.Current.CancellationToken);
        });
        Assert.Equal(2, factoryCalls);
        Assert.Equal(0, acceptedOwner.DisposeCount);

        var shutdown = jobs.DisposeAsync().AsTask();
        await shutdown;
        Assert.Same(shutdown, jobs.DisposeAsync().AsTask());
        Assert.Equal(2, staleOwner.DisposeCount);
        Assert.Equal(0, acceptedOwner.DisposeCount);
        Assert.Equal(2, factoryCalls);
        Assert.Equal(1, adoptionCalls);
        await acceptedOwner.DisposeAsync();
    }

    /// <summary>A first late cleanup failure is reported once, then concurrent explicit retries share one release.</summary>
    [Fact]
    public async Task ShutdownRetainsLateCleanupFailureAndSharesAnExplicitRetry()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var retryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRetry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var originalFailure = new IOException("late delete failed");
        var cleanupCalls = 0;
        var factoryCalls = 0;
        var adoptionCalls = 0;
        Task? reentrantShutdown = null;
        using var registration = new CancellationTokenSource();
        CancellationTokenRegistration callback = default;
        var owner = new TestOwnedResource(async () =>
        {
            if (++cleanupCalls == 1)
            {
                throw originalFailure;
            }

            retryStarted.SetResult();
            await releaseRetry.Task;
        });
        var pending = jobs.RunAsync(token =>
        {
            factoryCalls++;
            callback = token.Register(() => reentrantShutdown = jobs.DisposeAsync().AsTask());
            return returned.Task;
        }, _ => adoptionCalls++, registration.Token);
        var shutdown = jobs.DisposeAsync().AsTask();
        Assert.Same(shutdown, reentrantShutdown);
        Assert.False(shutdown.IsCompleted);
        returned.SetResult(owner);
        Assert.Same(originalFailure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.Same(originalFailure, await Assert.ThrowsAsync<IOException>(() => shutdown));
        Assert.Equal(1, owner.DisposeCount);

        var retry = jobs.DisposeAsync().AsTask();
        try
        {
            await retryStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.NotSame(shutdown, retry);
            Assert.Same(retry, jobs.DisposeAsync().AsTask());
            Assert.False(retry.IsCompleted);
            Assert.Equal(2, owner.DisposeCount);
        }
        finally
        {
            releaseRetry.TrySetResult();
            callback.Dispose();
        }

        await retry.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Same(retry, jobs.DisposeAsync().AsTask());
        Assert.Equal(2, owner.DisposeCount);
        Assert.Equal(1, factoryCalls);
        Assert.Equal(0, adoptionCalls);
    }

    /// <summary>A failed explicit shutdown still retains the exact owner until a later cleanup succeeds.</summary>
    [Fact]
    public async Task FailedShutdownCleanupRemainsRetryableWithoutReplayingAdoption()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var originalFailure = new IOException("delete still fails");
        var cleanupCalls = 0;
        var owner = new TestOwnedResource(() => ++cleanupCalls < 3
            ? Task.FromException(originalFailure)
            : Task.CompletedTask);
        var pending = jobs.RunAsync(_ => returned.Task, _ => throw new InvalidOperationException("Must not adopt."),
            TestContext.Current.CancellationToken);
        jobs.Cancel();
        returned.SetResult(owner);
        Assert.Same(originalFailure, await Assert.ThrowsAsync<IOException>(() => pending));
        var failedShutdown = jobs.DisposeAsync().AsTask();
        Assert.Same(originalFailure, await Assert.ThrowsAsync<IOException>(() => failedShutdown));
        Assert.Equal(2, owner.DisposeCount);

        var retry = jobs.DisposeAsync().AsTask();
        Assert.NotSame(failedShutdown, retry);
        await retry;
        Assert.Equal(3, owner.DisposeCount);
        Assert.Same(retry, jobs.DisposeAsync().AsTask());
        Assert.Equal(3, owner.DisposeCount);
    }

    /// <summary>A caller's existing holder is the sole retry owner after a successful failed-cleanup handoff.</summary>
    [Fact]
    public async Task FailedCleanupHandoffTransfersExactOwnerBeforeReentrantShutdown()
    {
        var retained = new RetainedAsyncDisposal();
        OwnedPreparation<TestOwnedResource>? jobs = null;
        TestOwnedResource? transferredOwner = null;
        Exception? transferredFailure = null;
        Task? shutdown = null;
        var calls = 0;
        var originalFailure = new IOException("cleanup transferred");
        var owner = new TestOwnedResource(() => ++calls == 1
            ? Task.FromException(originalFailure)
            : Task.CompletedTask);
        jobs = new OwnedPreparation<TestOwnedResource>((failedOwner, failure) =>
        {
            transferredOwner = failedOwner;
            transferredFailure = failure;
            retained.RetainFailed(failedOwner);
            shutdown = jobs!.DisposeAsync().AsTask();
        });
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = jobs.RunAsync(_ => returned.Task, _ => throw new InvalidOperationException("Must not adopt."),
            TestContext.Current.CancellationToken);
        jobs.Cancel();
        returned.SetResult(owner);
        Assert.Same(originalFailure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.Same(owner, transferredOwner);
        Assert.Same(originalFailure, transferredFailure);
        Assert.NotNull(shutdown);
        Assert.Same(originalFailure, await Assert.ThrowsAsync<IOException>(() => shutdown));
        Assert.Same(shutdown, jobs.DisposeAsync().AsTask());
        Assert.Equal(1, owner.DisposeCount);
        Assert.True(retained.HasPending);

        await retained.RetryFailedAsync();
        Assert.False(retained.HasPending);
        Assert.Equal(2, owner.DisposeCount);
        Assert.Same(shutdown, jobs.DisposeAsync().AsTask());
        Assert.Equal(2, owner.DisposeCount);
    }

    /// <summary>Throwing transfer cannot drop the result or replace its original cleanup failure.</summary>
    [Fact]
    public async Task ThrowingFailedCleanupHandoffKeepsOwnerLocallyForRetry()
    {
        var transferFailure = new InvalidOperationException("retirement transfer failed");
        var cleanupFailure = new IOException("cleanup failed");
        var transferCalls = 0;
        var cleanupCalls = 0;
        var jobs = new OwnedPreparation<TestOwnedResource>((_, _) =>
        {
            transferCalls++;
            throw transferFailure;
        });
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new TestOwnedResource(() => ++cleanupCalls == 1
            ? Task.FromException(cleanupFailure)
            : Task.CompletedTask);
        var pending = jobs.RunAsync(_ => returned.Task, _ => throw new InvalidOperationException("Must not adopt."),
            TestContext.Current.CancellationToken);
        jobs.Cancel();
        returned.SetResult(owner);
        var reported = await Assert.ThrowsAsync<AggregateException>(() => pending);
        Assert.Collection(reported.InnerExceptions,
            error => Assert.Same(cleanupFailure, error), error => Assert.Same(transferFailure, error));
        Assert.Equal(1, owner.DisposeCount);
        await jobs.DisposeAsync();
        Assert.Equal(2, owner.DisposeCount);
        Assert.Equal(1, transferCalls);
    }

    /// <summary>Recovering a late owner cannot clear an independent cancellation callback failure from shutdown.</summary>
    [Fact]
    public async Task CleanupRetryPreservesIndependentShutdownCancellationFailure()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellationFailure = new InvalidOperationException("shutdown cancellation failed");
        var cleanupFailure = new IOException("late cleanup failed");
        var calls = 0;
        var owner = new TestOwnedResource(() => ++calls == 1
            ? Task.FromException(cleanupFailure)
            : Task.CompletedTask);
        CancellationTokenRegistration callback = default;
        var pending = jobs.RunAsync(token =>
        {
            callback = token.Register(() => throw cancellationFailure);
            return returned.Task;
        }, _ => throw new InvalidOperationException("Must not adopt."), TestContext.Current.CancellationToken);
        var shutdown = jobs.DisposeAsync().AsTask();
        returned.SetResult(owner);
        Assert.Same(cleanupFailure, await Assert.ThrowsAsync<IOException>(() => pending));
        var original = await Assert.ThrowsAsync<AggregateException>(() => shutdown);
        Assert.Contains(cancellationFailure, original.Flatten().InnerExceptions);
        Assert.Contains(cleanupFailure, original.Flatten().InnerExceptions);
        var retry = jobs.DisposeAsync().AsTask();
        var remaining = await Assert.ThrowsAsync<AggregateException>(() => retry);
        Assert.Contains(cancellationFailure, remaining.Flatten().InnerExceptions);
        Assert.DoesNotContain(cleanupFailure, remaining.Flatten().InnerExceptions);
        Assert.Equal(2, owner.DisposeCount);
        Assert.Same(retry, jobs.DisposeAsync().AsTask());
        callback.Dispose();
    }

    /// <summary>A sole shutdown cancellation preserves its task status/token and leaves the exact owner retryable.</summary>
    [Fact]
    public async Task SoleShutdownCancellationPreservesTokenAndRetainedRetry()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var calls = 0;
        var owner = new TestOwnedResource(() => ++calls switch
        {
            1 => Task.FromException(new IOException("initial cleanup failed")),
            2 => Task.FromException(new OperationCanceledException(cancellation.Token)),
            _ => Task.CompletedTask
        });
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = jobs.RunAsync(_ => returned.Task, _ => throw new InvalidOperationException("Must not adopt."),
            TestContext.Current.CancellationToken);
        jobs.Cancel();
        returned.SetResult(owner);
        await Assert.ThrowsAsync<IOException>(() => pending);
        var shutdown = jobs.DisposeAsync().AsTask();
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => shutdown);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.True(shutdown.IsCanceled);
        Assert.Equal(2, owner.DisposeCount);
        await jobs.DisposeAsync();
        Assert.Equal(3, owner.DisposeCount);
    }

    /// <summary>A token canceled before admission never calls the resource factory.</summary>
    [Fact]
    public async Task InitiallyCancelledRequestDoesNotAllocate()
    {
        await using var jobs = new OwnedPreparation<TestOwnedResource>();
        using var source = new CancellationTokenSource();
        source.Cancel();
        var called = false;
        Assert.False(await jobs.RunAsync(_ =>
        {
            called = true;
            return Task.FromResult(new TestOwnedResource());
        }, _ => { }, source.Token));
        Assert.False(called);
    }

    /// <summary>A cancellation callback may begin shutdown while another request is being admitted.</summary>
    [Fact]
    public async Task ReentrantShutdownDrainsTheSupersededOwnerAndRejectsNewFactory()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var oldResult = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldOwner = new TestOwnedResource();
        Task? shutdown = null;
        CancellationTokenRegistration registration = default;
        var old = jobs.RunAsync(token =>
        {
            registration = token.Register(() => shutdown = jobs.DisposeAsync().AsTask());
            return oldResult.Task;
        }, _ => throw new InvalidOperationException("Must not adopt."), TestContext.Current.CancellationToken);
        var newFactoryCalled = false;
        try
        {
            var next = jobs.RunAsync(_ =>
            {
                newFactoryCalled = true;
                return Task.FromResult(new TestOwnedResource());
            }, _ => { }, TestContext.Current.CancellationToken);
            Assert.NotNull(shutdown);
            Assert.False(shutdown.IsCompleted);
            Assert.False(await next);
            Assert.False(newFactoryCalled);
        }
        finally
        {
            oldResult.TrySetResult(oldOwner);
        }

        Assert.False(await old);
        await jobs.DisposeAsync();
        registration.Dispose();
        Assert.Equal(1, oldOwner.DisposeCount);
    }

    /// <summary>Throwing cancellation callbacks settle the unpublished factory task while shutdown still drains old resources.</summary>
    [Fact]
    public async Task ThrowingReentrantCancellationStillSettlesEveryTrackedOperation()
    {
        var jobs = new OwnedPreparation<TestOwnedResource>();
        var oldResult = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new TestOwnedResource();
        Task? shutdown = null;
        CancellationTokenRegistration registration = default;
        var old = jobs.RunAsync(token =>
        {
            registration = token.Register(() =>
            {
                shutdown = jobs.DisposeAsync().AsTask();
                throw new InvalidOperationException("cancel failed");
            });
            return oldResult.Task;
        }, _ => { }, TestContext.Current.CancellationToken);
        try
        {
            var failed = await Assert.ThrowsAsync<AggregateException>(() => jobs.RunAsync(
                _ => throw new InvalidOperationException("Factory must not run."), _ => { },
                TestContext.Current.CancellationToken));
            Assert.Contains("cancel failed", failed.ToString(), StringComparison.Ordinal);
            Assert.NotNull(shutdown);
            Assert.False(shutdown.IsCompleted);
        }
        finally
        {
            oldResult.TrySetResult(owner);
        }

        Assert.False(await old);
        await Assert.ThrowsAsync<AggregateException>(() => jobs.DisposeAsync().AsTask());
        registration.Dispose();
        Assert.Equal(1, owner.DisposeCount);
    }
}
