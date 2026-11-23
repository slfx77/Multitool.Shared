// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>
///     Checks passive resource retention, independent cleanup and explicit failed-only retry through real disposal
///     handles.
/// </summary>
public sealed class RetainedAsyncDisposalTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>Ownership alone never releases active resources, and independent handles can retire concurrently.</summary>
    /// <returns>Completion after both actual resource cleanups finish independently.</returns>
    [Fact]
    public async Task OwningIsPassiveAndIndependentResourcesCanRetireConcurrently()
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        var firstEntered = Signal();
        var secondEntered = Signal();
        var releaseFirst = Signal();
        var releaseSecond = Signal();
        var first = new RetainedAsyncDisposalTestResource(async _ =>
        {
            firstEntered.TrySetResult();
            await releaseFirst.Task.WaitAsync(token);
        });
        var second = new RetainedAsyncDisposalTestResource(async _ =>
        {
            secondEntered.TrySetResult();
            await releaseSecond.Task.WaitAsync(token);
        });
        var firstHandle = retained.Own(first)!;
        var secondHandle = retained.Own(second)!;
        Assert.True(retained.HasPending);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.Equal(0, first.Calls);
        Assert.Equal(0, second.Calls);
        var firstCleanup = firstHandle.DisposeAsync().AsTask();
        var secondCleanup = secondHandle.DisposeAsync().AsTask();
        try
        {
            await Task.WhenAll(firstEntered.Task, secondEntered.Task).WaitAsync(Deadline, token);
            Assert.True(retained.HasPending);
            releaseFirst.TrySetResult();
            await firstCleanup.WaitAsync(Deadline, token);
            Assert.False(secondCleanup.IsCompleted);
            Assert.True(retained.HasPending);
            releaseSecond.TrySetResult();
            await secondCleanup.WaitAsync(Deadline, token);
            Assert.False(retained.HasPending);
            await firstHandle.DisposeAsync();
            await secondHandle.DisposeAsync();
            Assert.Equal(1, first.Calls);
            Assert.Equal(1, second.Calls);
        }
        finally
        {
            releaseFirst.TrySetResult();
            releaseSecond.TrySetResult();
            await ObserveAsync(Task.WhenAll(firstCleanup, secondCleanup));
        }
    }

    /// <summary>Failed and canceled actual cleanup retains its original failure and owner until an explicit retry succeeds.</summary>
    /// <param name="cancelCleanup">Whether the first resource attempt throws the exact caller's cancellation.</param>
    /// <returns>Completion after retry succeeds without repeating already successful disposal.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedCleanupPreservesOriginalCauseUntilExplicitRetry(bool cancelCleanup)
    {
        var token = TestContext.Current.CancellationToken;
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Exception failure = cancelCleanup
            ? new OperationCanceledException(canceled.Token)
            : new IOException("Original resource cleanup failed.");
        var resource = new RetainedAsyncDisposalTestResource(attempt =>
            attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var retained = new RetainedAsyncDisposal();
        var handle = retained.Own(resource)!;
        var initial = handle.DisposeAsync().AsTask();

        Assert.Same(failure, await Record.ExceptionAsync(() => initial.WaitAsync(Deadline, token)));
        Assert.True(retained.HasPending);
        Assert.Equal(1, resource.Calls);

        await retained.RetryFailedAsync().WaitAsync(Deadline, token);

        Assert.False(retained.HasPending);
        Assert.Equal(2, resource.Calls);
        await handle.DisposeAsync();
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.Equal(2, resource.Calls);
        Assert.Same(failure, await Record.ExceptionAsync(() => initial));
    }

    /// <summary>
    ///     A resource callback joining its own handle sees the already published attempt instead of starting duplicate
    ///     cleanup.
    /// </summary>
    /// <returns>Completion after reentrant and concurrent callers observe one actual release.</returns>
    [Fact]
    public async Task ReentrantAndConcurrentHandleCallsJoinThePublishedAttempt()
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        var release = Signal();
        IAsyncDisposable? handle = null;
        Task? reentrant = null;
        var resource = new RetainedAsyncDisposalTestResource(_ =>
        {
            var reentrantDisposal = handle!.DisposeAsync();
            reentrant = reentrantDisposal.AsTask();
            return new ValueTask(release.Task);
        });
        handle = retained.Own(resource)!;
        var firstDisposal = handle.DisposeAsync();
        var first = firstDisposal.AsTask();
        var concurrentDisposal = handle.DisposeAsync();
        var concurrent = concurrentDisposal.AsTask();
        try
        {
            Assert.NotNull(reentrant);
            Assert.False(first.IsCompleted);
            Assert.False(reentrant.IsCompleted);
            Assert.False(concurrent.IsCompleted);
            Assert.Equal(1, resource.Calls);
            Assert.True(retained.HasPending);
        }
        finally
        {
            release.TrySetResult();
            await Task.WhenAll(first, concurrent, reentrant ?? Task.CompletedTask).WaitAsync(Deadline, token);
        }

        Assert.False(retained.HasPending);
    }

    /// <summary>
    ///     Failed-only retry is published before callbacks and excludes both existing active resources and newly owned
    ///     resources.
    /// </summary>
    /// <returns>Completion after the retry and separately requested active-resource releases settle.</returns>
    [Fact]
    public async Task RetryJoinsReentrantlyAndDoesNotReleaseActiveOrNewResources()
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        var failure = new IOException("First cleanup failed.");
        var releaseRetry = Signal();
        Task? reentrantRetry = null;
        IAsyncDisposable? newHandle = null;
        var active = new RetainedAsyncDisposalTestResource();
        var added = new RetainedAsyncDisposalTestResource();
        var activeHandle = retained.Own(active)!;
        var failed = new RetainedAsyncDisposalTestResource(attempt =>
        {
            if (attempt == 1)
            {
                return ValueTask.FromException(failure);
            }

            newHandle = retained.Own(added);
            reentrantRetry = retained.RetryFailedAsync();
            return new ValueTask(releaseRetry.Task);
        });
        var failedHandle = retained.Own(failed)!;
        Assert.Same(failure, await Record.ExceptionAsync(() => failedHandle.DisposeAsync().AsTask()));
        var retry = retained.RetryFailedAsync();
        try
        {
            Assert.Same(retry, retained.RetryFailedAsync());
            Assert.Same(retry, reentrantRetry);
            Assert.Equal(2, failed.Calls);
            Assert.Equal(0, active.Calls);
            Assert.Equal(0, added.Calls);
            Assert.NotNull(newHandle);
            Assert.True(retained.HasPending);
        }
        finally
        {
            releaseRetry.TrySetResult();
            await retry.WaitAsync(Deadline, token);
            await activeHandle.DisposeAsync();
            if (newHandle is not null)
            {
                await newHandle.DisposeAsync();
            }
        }

        Assert.False(retained.HasPending);
        Assert.Equal(1, active.Calls);
        Assert.Equal(1, added.Calls);
        Assert.Equal(2, failed.Calls);
    }

    /// <summary>One retry failure cannot prevent another independently failed owner from receiving its own cleanup attempt.</summary>
    /// <param name="bothFailRetry">Whether the retry must preserve two independent original failures.</param>
    /// <returns>Completion after every resource eventually retires without redisposing the successful sibling.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetryAttemptsEveryFailedOwnerAndRetainsOnlyUnfinishedOnes(bool bothFailRetry)
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        var firstFailure = new IOException("First resource failed.");
        var secondFailure = new IOException("Second resource failed.");
        var first = new RetainedAsyncDisposalTestResource(attempt =>
            attempt <= 2 ? ValueTask.FromException(firstFailure) : ValueTask.CompletedTask);
        var secondFailureAttempts = bothFailRetry ? 2 : 1;
        var second = new RetainedAsyncDisposalTestResource(attempt =>
            attempt <= secondFailureAttempts ? ValueTask.FromException(secondFailure) : ValueTask.CompletedTask);
        var firstHandle = retained.Own(first)!;
        var secondHandle = retained.Own(second)!;
        Assert.Same(firstFailure, await Record.ExceptionAsync(() => firstHandle.DisposeAsync().AsTask()));
        Assert.Same(secondFailure, await Record.ExceptionAsync(() => secondHandle.DisposeAsync().AsTask()));

        var retryFailure = await Record.ExceptionAsync(() => retained.RetryFailedAsync().WaitAsync(Deadline, token));
        if (bothFailRetry)
        {
            var aggregate = Assert.IsType<AggregateException>(retryFailure);
            Assert.Equal(2, aggregate.InnerExceptions.Count);
            Assert.Contains(firstFailure, aggregate.InnerExceptions);
            Assert.Contains(secondFailure, aggregate.InnerExceptions);
        }
        else
        {
            Assert.Same(firstFailure, retryFailure);
        }

        Assert.Equal(2, first.Calls);
        Assert.Equal(2, second.Calls);
        Assert.True(retained.HasPending);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.Equal(3, first.Calls);
        Assert.Equal(bothFailRetry ? 3 : 2, second.Calls);
        Assert.False(retained.HasPending);
    }

    /// <summary>Duplicate original ownership is rejected without disposing or replacing the first handle's resource.</summary>
    /// <returns>Completion after the sole original handle releases the resource once.</returns>
    [Fact]
    public async Task DuplicateOwnershipDoesNotTransferOrReleaseTheResource()
    {
        var retained = new RetainedAsyncDisposal();
        var resource = new RetainedAsyncDisposalTestResource();
        var handle = retained.Own(resource)!;

        Assert.Throws<ArgumentException>(() => retained.Own(resource));

        Assert.Equal(0, resource.Calls);
        Assert.True(retained.HasPending);
        await handle.DisposeAsync();
        Assert.Equal(1, resource.Calls);
        Assert.False(retained.HasPending);
    }

    /// <summary>A missing optional input creates no handle, pending work or cleanup attempt.</summary>
    /// <returns>Completion after the empty failed-only retry succeeds.</returns>
    [Fact]
    public async Task NullOptionalOwnershipDoesNotCreatePendingWork()
    {
        var retained = new RetainedAsyncDisposal();

        Assert.Null(retained.Own(null));
        Assert.False(retained.HasPending);
        await retained.RetryFailedAsync().WaitAsync(Deadline, TestContext.Current.CancellationToken);
        Assert.False(retained.HasPending);
    }

    /// <summary>An actual final browser lease remains available for explicit source cleanup retry after source replacement.</summary>
    /// <returns>Completion after the original source cleanup succeeds without affecting the replacement session.</returns>
    [Fact]
    public async Task FinalBrowserLeaseFailureRetainsTheActualSourceForRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var firstAttempt = new BrowserSessionRetirementTestAttempt();
        var retryAttempt = new BrowserSessionRetirementTestAttempt();
        var original = new BrowserSessionRetirementTestSource("original", firstAttempt, retryAttempt);
        await using var session = new BrowserSession();
        var retained = new RetainedAsyncDisposal();
        await session.ReplaceAsync(original, token);
        var lease = session.AcquireCurrent()!;
        var handle = retained.Own(lease)!;
        var replacement = new BrowserSessionRetirementTestSource("replacement");
        await session.ReplaceAsync(replacement, token);
        var cleanup = handle.DisposeAsync().AsTask();
        var retry = Task.CompletedTask;
        try
        {
            await firstAttempt.Entered.WaitAsync(Deadline, token);
            var failure = new IOException("Original browser source final release failed.");
            firstAttempt.Fail(failure);
            Assert.Same(failure, await Record.ExceptionAsync(() => cleanup.WaitAsync(Deadline, token)));
            Assert.True(retained.HasPending);
            Assert.Equal(1, original.DisposeCount);
            Assert.Equal(0, replacement.DisposeCount);
            retry = retained.RetryFailedAsync();
            await retryAttempt.Entered.WaitAsync(Deadline, token);
            Assert.True(retained.HasPending);
            retryAttempt.Complete();
            await retry.WaitAsync(Deadline, token);
            Assert.False(retained.HasPending);
            Assert.Equal(2, original.DisposeCount);
            Assert.Equal(1, original.SuccessfulDisposeCount);
            Assert.Same(replacement, session.Current!.Source);
            Assert.Same(failure, await Record.ExceptionAsync(() => cleanup));
        }
        finally
        {
            firstAttempt.Complete();
            retryAttempt.Complete();
            await ObserveAsync(cleanup);
            await ObserveAsync(retry);
            await ObserveAsync(retained.RetryFailedAsync());
        }
    }

    /// <summary>
    ///     The original action starts immediately on its caller context and retains its input through the complete
    ///     asynchronous body.
    /// </summary>
    /// <returns>Completion after the body and its one actual cleanup have settled.</returns>
    [Fact]
    public async Task OwnedActionRunsImmediatelyAndCleanupWaitsForItsCompleteBody()
    {
        var token = TestContext.Current.CancellationToken;
        var context = SynchronizationContext.Current;
        var retained = new RetainedAsyncDisposal();
        var release = Signal();
        var actions = 0;
        var completedBody = false;
        var resource = new RetainedAsyncDisposalTestResource(_ =>
        {
            Assert.True(completedBody);
            Assert.Same(context, SynchronizationContext.Current);
            return ValueTask.CompletedTask;
        });
        var execution = retained.RunOwnedAsync(async () =>
        {
            actions++;
            Assert.Same(context, SynchronizationContext.Current);
            await release.Task.WaitAsync(token);
            completedBody = true;
        }, resource);
        try
        {
            Assert.Equal(1, actions);
            Assert.False(execution.IsCompleted);
            Assert.Equal(0, resource.Calls);
            Assert.True(retained.HasPending);
            await retained.RetryFailedAsync().WaitAsync(Deadline, token);
            Assert.Equal(0, resource.Calls);
        }
        finally
        {
            release.TrySetResult();
            await execution.WaitAsync(Deadline, token);
        }

        Assert.False(retained.HasPending);
        Assert.Equal(1, resource.Calls);
        Assert.Equal(1, actions);
    }

    /// <summary>A synchronous original body cancellation keeps its exact cause and token while the input still retires once.</summary>
    /// <returns>Completion after observing original cancellation and successful input cleanup.</returns>
    [Fact]
    public async Task OwnedActionCancellationPreservesItsExactCauseAndToken()
    {
        var retained = new RetainedAsyncDisposal();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var failure = new OperationCanceledException(cancellation.Token);
        var resource = new RetainedAsyncDisposalTestResource();
        var actions = 0;

        var execution = retained.RunOwnedAsync(() =>
        {
            actions++;
            throw failure;
        }, resource);

        var actual = await Record.ExceptionAsync(() => execution);
        Assert.Same(failure, actual);
        Assert.Equal(cancellation.Token, Assert.IsAssignableFrom<OperationCanceledException>(actual).CancellationToken);
        Assert.Equal(1, actions);
        Assert.Equal(1, resource.Calls);
        Assert.False(retained.HasPending);
    }

    /// <summary>Independent body failure and cleanup cancellation both survive, and explicit retry never replays the body.</summary>
    /// <returns>Completion after the retained resource succeeds on its second actual cleanup attempt.</returns>
    [Fact]
    public async Task OwnedActionAndCleanupFailuresBothSurviveWithoutActionReplay()
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var bodyFailure = new IOException("Original body failed.");
        var cleanupFailure = new OperationCanceledException(cancellation.Token);
        var resource = new RetainedAsyncDisposalTestResource(attempt => attempt == 1
            ? ValueTask.FromException(cleanupFailure)
            : ValueTask.CompletedTask);
        var actions = 0;

        var execution = retained.RunOwnedAsync(() =>
        {
            actions++;
            return Task.FromException(bodyFailure);
        }, resource);

        var failure = await Assert.ThrowsAsync<AggregateException>(() => execution.WaitAsync(Deadline, token));
        Assert.Collection(failure.InnerExceptions,
            actual => Assert.Same(bodyFailure, actual), actual => Assert.Same(cleanupFailure, actual));
        Assert.True(retained.HasPending);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.False(retained.HasPending);
        Assert.Equal(1, actions);
        Assert.Equal(2, resource.Calls);
        Assert.Same(failure, await Record.ExceptionAsync(() => execution));
    }

    /// <summary>Successful processing remains completed when its only failure is retryable original input cleanup.</summary>
    /// <returns>Completion after cleanup succeeds independently without executing the processing body again.</returns>
    [Fact]
    public async Task CleanupOnlyFailurePreservesItsOriginalCauseAndCompletedAction()
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        var failure = new IOException("Original cleanup failed.");
        var resource = new RetainedAsyncDisposalTestResource(attempt => attempt == 1
            ? ValueTask.FromException(failure)
            : ValueTask.CompletedTask);
        var actions = 0;

        var execution = retained.RunOwnedAsync(() =>
        {
            actions++;
            return Task.CompletedTask;
        }, resource);

        Assert.Same(failure, await Record.ExceptionAsync(() => execution.WaitAsync(Deadline, token)));
        Assert.True(retained.HasPending);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.Equal(1, actions);
        Assert.Equal(2, resource.Calls);
        Assert.False(retained.HasPending);
    }

    /// <summary>Invalid action validation leaves the original resource caller-owned rather than acquiring or retiring it.</summary>
    /// <returns>Completion after the caller independently transfers and releases the untouched resource.</returns>
    [Fact]
    public async Task InvalidActionDoesNotTransferItsInput()
    {
        var retained = new RetainedAsyncDisposal();
        var resource = new RetainedAsyncDisposalTestResource();

        Assert.Throws<ArgumentNullException>(() => { _ = retained.RunOwnedAsync(null!, resource); });

        Assert.Equal(0, resource.Calls);
        Assert.False(retained.HasPending);
        await retained.Own(resource)!.DisposeAsync();
        Assert.Equal(1, resource.Calls);
        Assert.False(retained.HasPending);
    }

    /// <summary>An externally failed ordered owner transfers passively and retries its real cursor before its source.</summary>
    /// <returns>
    ///     Completion after one explicit retry retires the original dependency graph without replaying successful
    ///     cleanup.
    /// </returns>
    [Fact]
    public async Task ExternallyFailedOwnerTransfersPassivelyAndRetriesSourceLast()
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        var failure = new IOException("The external cursor close failed.");
        var order = new List<string>();
        var cursor = new RetainedAsyncDisposalTestResource(attempt =>
        {
            order.Add(attempt == 1 ? "cursor-failed" : "cursor");
            return attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask;
        });
        var source = new RetainedAsyncDisposalTestResource(_ =>
        {
            order.Add("source");
            return ValueTask.CompletedTask;
        });
        var owner = new MediaInputOwner(cursor, source);
        var externalAttempt = owner.DisposeAsync().AsTask();
        Assert.Same(failure, await Record.ExceptionAsync(() => externalAttempt.WaitAsync(Deadline, token)));
        Assert.Equal(1, cursor.Calls);
        Assert.Equal(0, source.Calls);
        Assert.False(retained.HasPending);

        retained.RetainFailed(owner);

        Assert.True(retained.HasPending);
        Assert.Equal(1, cursor.Calls);
        Assert.Equal(0, source.Calls);
        Assert.Equal(new[] { "cursor-failed" }, order);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.False(retained.HasPending);
        Assert.Equal(2, cursor.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Equal(new[] { "cursor-failed", "cursor", "source" }, order);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        await owner.DisposeAsync();
        Assert.Equal(2, cursor.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Same(failure, await Record.ExceptionAsync(() => externalAttempt));
    }

    /// <summary>
    ///     Both admission routes reject the same retained identity without cleanup or replacing its original
    ///     registration.
    /// </summary>
    /// <param name="failedAdmission">Whether the externally failed resource enters the failed-only retry snapshot immediately.</param>
    /// <returns>Completion after the valid original route releases the resource without duplicate attempts.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedRetentionRejectsDuplicatesAcrossBothAdmissionRoutes(bool failedAdmission)
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new IOException("The caller already observed failed cleanup.");
        var resource = new RetainedAsyncDisposalTestResource(attempt =>
            attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        Assert.Same(failure, await Record.ExceptionAsync(() => resource.DisposeAsync().AsTask()));
        var retained = new RetainedAsyncDisposal();
        IAsyncDisposable? handle = null;
        if (failedAdmission)
        {
            retained.RetainFailed(resource);
        }
        else
        {
            handle = retained.Own(resource);
        }

        Assert.Equal("owner", Assert.Throws<ArgumentException>(() => retained.RetainFailed(resource)).ParamName);
        Assert.Equal("owner", Assert.Throws<ArgumentException>(() => retained.Own(resource)).ParamName);
        Assert.Equal(1, resource.Calls);
        Assert.True(retained.HasPending);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.Equal(failedAdmission ? 2 : 1, resource.Calls);
        Assert.Equal(!failedAdmission, retained.HasPending);
        if (handle is not null)
        {
            await handle.DisposeAsync();
        }

        Assert.Equal(2, resource.Calls);
        Assert.False(retained.HasPending);
    }

    /// <summary>Null failed ownership is rejected before the collection acquires any resource or cleanup work.</summary>
    [Fact]
    public void FailedRetentionRejectsNullWithoutPendingWork()
    {
        var retained = new RetainedAsyncDisposal();

        Assert.Equal("owner", Assert.Throws<ArgumentNullException>(() => retained.RetainFailed(null!)).ParamName);

        Assert.False(retained.HasPending);
    }

    /// <summary>
    ///     A failure transferred during an active retry waits for the next snapshot while existing active ownership stays
    ///     untouched.
    /// </summary>
    /// <returns>Completion after two explicit retry passes and the separately requested active-resource cleanup.</returns>
    [Fact]
    public async Task FailedTransferDuringRetryWaitsForNextSnapshotAndLeavesActiveInputAlone()
    {
        var token = TestContext.Current.CancellationToken;
        var retained = new RetainedAsyncDisposal();
        var failure = new IOException("External cleanup failed before transfer.");
        var releaseRetry = Signal();
        Task? reentrantRetry = null;
        var active = new RetainedAsyncDisposalTestResource();
        var activeHandle = retained.Own(active)!;
        var added = new RetainedAsyncDisposalTestResource(attempt =>
            attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        Assert.Same(failure, await Record.ExceptionAsync(() => added.DisposeAsync().AsTask()));
        var first = new RetainedAsyncDisposalTestResource(attempt =>
        {
            if (attempt == 1)
            {
                return ValueTask.FromException(failure);
            }

            retained.RetainFailed(added);
            reentrantRetry = retained.RetryFailedAsync();
            return new ValueTask(releaseRetry.Task);
        });
        Assert.Same(failure, await Record.ExceptionAsync(() => first.DisposeAsync().AsTask()));
        retained.RetainFailed(first);

        var retry = retained.RetryFailedAsync();
        try
        {
            Assert.Same(retry, retained.RetryFailedAsync());
            Assert.Same(retry, reentrantRetry);
            Assert.False(retry.IsCompleted);
            Assert.Equal(2, first.Calls);
            Assert.Equal(1, added.Calls);
            Assert.Equal(0, active.Calls);
            Assert.True(retained.HasPending);
        }
        finally
        {
            releaseRetry.TrySetResult();
            await ObserveAsync(retry.WaitAsync(Deadline, token));
        }

        await retry.WaitAsync(Deadline, token);
        Assert.Equal(2, first.Calls);
        Assert.Equal(1, added.Calls);
        Assert.Equal(0, active.Calls);
        Assert.True(retained.HasPending);
        await retained.RetryFailedAsync().WaitAsync(Deadline, token);
        Assert.Equal(2, first.Calls);
        Assert.Equal(2, added.Calls);
        Assert.Equal(0, active.Calls);
        Assert.True(retained.HasPending);
        await activeHandle.DisposeAsync();
        Assert.Equal(1, active.Calls);
        Assert.False(retained.HasPending);
    }

    /// <summary>Creates an asynchronous cleanup gate without timing-dependent sleeps or additional resource abstractions.</summary>
    /// <returns>A completion marker controlled by the current test.</returns>
    private static TaskCompletionSource Signal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Drains a test-controlled task during finally while preserving the primary assertion failure.</summary>
    /// <param name="task">The already-started cleanup that must finish before the test exits.</param>
    /// <returns>Completion after observing success, cancellation or failure.</returns>
    private static async Task ObserveAsync(Task task)
    {
        await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }
}
