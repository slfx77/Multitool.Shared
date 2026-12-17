// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Concurrency;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained preview cancellation, exact input ownership and explicit cleanup retries.</summary>
public sealed class LatestOnlyRetainedJobTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>Preparation and cleanup keep the calling context while the selected token survives both.</summary>
    /// <returns>Completion after the retained token is explicitly canceled and its one input release is observed.</returns>
    [Fact]
    public async Task CompletedPreparationRetainsItsTokenThroughContextBoundCleanup()
    {
        var testToken = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var releaseAction = Signal();
        var cleanupEntered = Signal();
        var releaseCleanup = Signal();
        var callingThread = Environment.CurrentManagedThreadId;
        var callingContext = SynchronizationContext.Current;
        var retainedToken = CancellationToken.None;
        var owner = new MediaInputLeaseTestResource("input", new List<string>(), async _ =>
        {
            Assert.Same(callingContext, SynchronizationContext.Current);
            Assert.False(retainedToken.IsCancellationRequested);
            cleanupEntered.TrySetResult();
            await releaseCleanup.Task.WaitAsync(testToken);
            Assert.Same(callingContext, SynchronizationContext.Current);
        });
        var entered = false;
        var run = job.RunRetainedOnContextAsync(async token =>
        {
            entered = true;
            retainedToken = token;
            Assert.Equal(callingThread, Environment.CurrentManagedThreadId);
            Assert.Same(callingContext, SynchronizationContext.Current);
            await releaseAction.Task.WaitAsync(testToken);
            Assert.Same(callingContext, SynchronizationContext.Current);
        }, owner, testToken);
        try
        {
            Assert.True(entered);
            Assert.Equal(0, owner.Calls);
            releaseAction.SetResult();
            await cleanupEntered.Task.WaitAsync(Deadline, testToken);
            Assert.False(run.IsCompleted);
            Assert.False(retainedToken.IsCancellationRequested);
            releaseCleanup.SetResult();
            await run.WaitAsync(Deadline, testToken);
            Assert.Equal(1, owner.Calls);
            Assert.False(retainedToken.IsCancellationRequested);
            var cancellations = 0;
            using var registration = retainedToken.Register(() => Interlocked.Increment(ref cancellations));
            await job.CancelAndDrainAsync().WaitAsync(Deadline, testToken);
            Assert.True(retainedToken.IsCancellationRequested);
            Assert.Equal(1, cancellations);
            Assert.Equal(1, owner.Calls);
        }
        finally
        {
            releaseAction.TrySetResult();
            releaseCleanup.TrySetResult();
            await ObserveAsync(run);
        }
    }

    /// <summary>A superseded queued action still releases its transferred owner without entering preparation.</summary>
    /// <returns>Completion after the running input drains and the surviving request executes once.</returns>
    [Fact]
    public async Task SupersededQueuedActionRetiresItsOwnerWithoutExecuting()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var release = Signal();
        var firstOwner = new MediaInputLeaseTestResource("first", new List<string>());
        var skippedOwner = new MediaInputLeaseTestResource("queued", new List<string>());
        var lastOwner = new MediaInputLeaseTestResource("last", new List<string>());
        var first = job.RunRetainedOnContextAsync(_ => release.Task, firstOwner, token);
        var skippedEntered = false;
        var skipped = job.RunRetainedOnContextAsync(_ =>
        {
            skippedEntered = true;
            return Task.CompletedTask;
        }, skippedOwner, token);
        var lastEntered = false;
        var last = job.RunRetainedOnContextAsync(_ =>
        {
            lastEntered = true;
            return Task.CompletedTask;
        }, lastOwner, token);
        try
        {
            await skipped.WaitAsync(Deadline, token);
            Assert.False(skippedEntered);
            Assert.Equal(1, skippedOwner.Calls);
            Assert.False(lastEntered);
            Assert.Equal(0, firstOwner.Calls);
            release.SetResult();
            await Task.WhenAll(first, last).WaitAsync(Deadline, token);
            Assert.True(lastEntered);
            Assert.Equal(1, firstOwner.Calls);
            Assert.Equal(1, lastOwner.Calls);
        }
        finally
        {
            release.TrySetResult();
            await ObserveAsync(Task.WhenAll(first, skipped, last));
        }
    }

    /// <summary>The single preparation slot includes the initial owner release and also bounds ordinary requests.</summary>
    /// <returns>Completion after cleanup permits the later ordinary preparation to enter.</returns>
    [Fact]
    public async Task InputCleanupHoldsTheSharedSlotUntilItActuallyFinishes()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var cleanupEntered = Signal();
        var releaseCleanup = Signal();
        var owner = new MediaInputLeaseTestResource("input", new List<string>(), _ =>
        {
            cleanupEntered.TrySetResult();
            return new ValueTask(releaseCleanup.Task);
        });
        var first = job.RunRetainedOnContextAsync(_ => Task.CompletedTask, owner, token);
        await cleanupEntered.Task.WaitAsync(Deadline, token);
        var ordinaryEntered = false;
        var published = false;
        var next = job.RunOnContextAsync(_ =>
        {
            ordinaryEntered = true;
            Assert.True(releaseCleanup.Task.IsCompletedSuccessfully);
            return Task.FromResult(true);
        }, value => published = value, token);
        try
        {
            Assert.False(first.IsCompleted);
            Assert.False(ordinaryEntered);
            Assert.False(next.IsCompleted);
            releaseCleanup.SetResult();
            await Task.WhenAll(first, next).WaitAsync(Deadline, token);
            Assert.True(ordinaryEntered);
            Assert.True(published);
            Assert.Equal(1, owner.Calls);
        }
        finally
        {
            releaseCleanup.TrySetResult();
            await ObserveAsync(Task.WhenAll(first, next));
        }
    }

    /// <summary>Failed input cleanup is retained without eager retries and remains explicitly retryable after shutdown.</summary>
    /// <returns>Completion after two distinct original failures and one successful owner-only retry.</returns>
    [Fact]
    public async Task FailedCleanupRequiresExplicitRetryAndNeverReplaysTheAction()
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var initialFailure = new IOException("Initial input release failed.");
        var retryFailure = new IOException("Explicit input retry failed.");
        var context = SynchronizationContext.Current;
        var owner = new MediaInputLeaseTestResource("input", new List<string>(), attempt =>
        {
            Assert.Same(context, SynchronizationContext.Current);
            return attempt switch
            {
                1 => ValueTask.FromException(initialFailure),
                2 => ValueTask.FromException(retryFailure),
                _ => ValueTask.CompletedTask
            };
        });
        var actions = 0;
        var first = job.RunRetainedOnContextAsync(_ =>
        {
            actions++;
            return Task.CompletedTask;
        }, owner, token);
        try
        {
            Assert.Same(initialFailure, await Assert.ThrowsAsync<IOException>(() => first.WaitAsync(Deadline, token)));
            await job.RunRetainedOnContextAsync(_ => Task.CompletedTask, sourceLifetime: token)
                .WaitAsync(Deadline, token);
            Assert.Equal(1, owner.Calls);
            var shutdown = CaptureRetirement(job);
            Assert.Same(initialFailure,
                await Assert.ThrowsAsync<IOException>(() => shutdown.WaitAsync(Deadline, token)));
            Assert.Equal(1, owner.Calls);
            Assert.Same(retryFailure, await Assert.ThrowsAsync<IOException>(() =>
                job.RetryRetainedInputCleanupAsync().WaitAsync(Deadline, token)));
            Assert.Equal(2, owner.Calls);
            await job.RetryRetainedInputCleanupAsync().WaitAsync(Deadline, token);
            await job.RetryRetainedInputCleanupAsync().WaitAsync(Deadline, token);
            Assert.Equal(3, owner.Calls);
            Assert.Equal(1, actions);
            Assert.Same(initialFailure, await Assert.ThrowsAsync<IOException>(() => first.WaitAsync(Deadline, token)));
            Assert.Same(shutdown, CaptureRetirement(job));
            Assert.Same(initialFailure,
                await Assert.ThrowsAsync<IOException>(() => shutdown.WaitAsync(Deadline, token)));
        }
        finally
        {
            await ObserveAsync(job.RetryRetainedInputCleanupAsync());
            await ObserveAsync(CaptureRetirement(job));
        }
    }

    /// <summary>Retained and ordinary requests replace one another under the same publication identity.</summary>
    /// <returns>
    ///     Completion after the stale ordinary result is suppressed and the retained successor is canceled by an ordinary
    ///     one.
    /// </returns>
    [Fact]
    public async Task OrdinaryAndRetainedRequestsShareReplacementAndDrainBoundaries()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var releaseOrdinary = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ordinaryToken = CancellationToken.None;
        var retainedToken = CancellationToken.None;
        var applied = new ConcurrentQueue<int>();
        var ordinary = job.RunOnContextAsync(current =>
        {
            ordinaryToken = current;
            return releaseOrdinary.Task;
        }, applied.Enqueue, token);
        var retained = job.RunRetainedOnContextAsync(current =>
        {
            retainedToken = current;
            return Task.CompletedTask;
        }, sourceLifetime: token);
        try
        {
            Assert.True(ordinaryToken.IsCancellationRequested);
            releaseOrdinary.SetResult(1);
            await Task.WhenAll(ordinary, retained).WaitAsync(Deadline, token);
            Assert.Empty(applied);
            Assert.False(retainedToken.IsCancellationRequested);
            await job.RunOnContextAsync(_ => Task.FromResult(2), applied.Enqueue, token).WaitAsync(Deadline, token);
            Assert.True(retainedToken.IsCancellationRequested);
            Assert.Equal(2, Assert.Single(applied));
        }
        finally
        {
            releaseOrdinary.TrySetResult(1);
            await ObserveAsync(Task.WhenAll(ordinary, retained));
        }
    }

    /// <summary>A selected preview remains linked to its source after preparation and input release finish.</summary>
    /// <returns>Completion after source cancellation reaches the retained token and a later clear drains it.</returns>
    [Fact]
    public async Task ExternalSourceCancellationRemainsConnectedAfterPreparation()
    {
        var token = TestContext.Current.CancellationToken;
        using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
        await using var job = new LatestOnlyJob();
        var selectedToken = CancellationToken.None;
        var owner = new MediaInputLeaseTestResource("source", new List<string>());
        await job.RunRetainedOnContextAsync(current =>
        {
            selectedToken = current;
            return Task.CompletedTask;
        }, owner, source.Token).WaitAsync(Deadline, token);
        var notified = Signal();
        var cancellations = 0;
        using var registration = selectedToken.Register(() =>
        {
            Interlocked.Increment(ref cancellations);
            notified.TrySetResult();
        });

        await source.CancelAsync();
        await notified.Task.WaitAsync(Deadline, token);
        await job.CancelAndDrainAsync().WaitAsync(Deadline, token);

        Assert.True(selectedToken.IsCancellationRequested);
        Assert.Equal(1, cancellations);
        Assert.Equal(1, owner.Calls);
    }

    /// <summary>Clear captures its old work before a cancellation callback admits an independent new selection.</summary>
    /// <returns>Completion after the captured drain finishes without canceling or awaiting the callback's successor.</returns>
    [Fact]
    public async Task ReentrantClearAndAdmissionDoNotExtendTheOriginalDrain()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var releaseOld = Signal();
        var releaseNew = Signal();
        var newStarted = Signal();
        var callbackFinished = Signal();
        var oldToken = CancellationToken.None;
        var newToken = CancellationToken.None;
        var oldOwner = new MediaInputLeaseTestResource("old", new List<string>());
        var newOwner = new MediaInputLeaseTestResource("new", new List<string>());
        var old = job.RunRetainedOnContextAsync(current =>
        {
            oldToken = current;
            return releaseOld.Task;
        }, oldOwner, token);
        var newer = Task.CompletedTask;
        var nestedDrain = Task.CompletedTask;
        using var registration = oldToken.Register(() =>
        {
            nestedDrain = job.CancelAndDrainAsync();
            newer = job.RunRetainedOnContextAsync(current =>
            {
                newToken = current;
                newStarted.TrySetResult();
                return releaseNew.Task;
            }, newOwner, token);
            releaseOld.TrySetResult();
            callbackFinished.TrySetResult();
        });
        var drain = job.CancelAndDrainAsync();
        try
        {
            await callbackFinished.Task.WaitAsync(Deadline, token);
            await Task.WhenAll(old, drain, nestedDrain, newStarted.Task).WaitAsync(Deadline, token);
            Assert.False(newer.IsCompleted);
            Assert.False(newToken.IsCancellationRequested);
            Assert.Equal(1, oldOwner.Calls);
            Assert.Equal(0, newOwner.Calls);
            releaseNew.SetResult();
            await newer.WaitAsync(Deadline, token);
            Assert.Equal(1, newOwner.Calls);
        }
        finally
        {
            releaseOld.TrySetResult();
            releaseNew.TrySetResult();
            await ObserveAsync(Task.WhenAll(old, newer, drain, nestedDrain));
        }
    }

    /// <summary>Shutdown reentered during replacement cancels and owns the already admitted replacement too.</summary>
    /// <returns>Completion after both original owners retire and the prepublished shutdown task settles.</returns>
    [Fact]
    public async Task ReplacementCancellationCanReenterShutdownWithoutLosingOwners()
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var releaseOld = Signal();
        var reentered = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldToken = CancellationToken.None;
        var firstOwner = new MediaInputLeaseTestResource("first", new List<string>());
        var replacementOwner = new MediaInputLeaseTestResource("replacement", new List<string>());
        var first = job.RunRetainedOnContextAsync(current =>
        {
            oldToken = current;
            return releaseOld.Task;
        }, firstOwner, token);
        using var registration = oldToken.Register(() =>
        {
            reentered.TrySetResult(CaptureRetirement(job));
            releaseOld.TrySetResult();
        });
        var replacementEntered = false;
        var replacement = job.RunRetainedOnContextAsync(_ =>
        {
            replacementEntered = true;
            return Task.CompletedTask;
        }, replacementOwner, token);
        try
        {
            var shutdown = await reentered.Task.WaitAsync(Deadline, token);
            await Task.WhenAll(first, replacement, shutdown).WaitAsync(Deadline, token);
            Assert.False(replacementEntered);
            Assert.Equal(1, firstOwner.Calls);
            Assert.Equal(1, replacementOwner.Calls);
            Assert.Same(shutdown, CaptureRetirement(job));
        }
        finally
        {
            releaseOld.TrySetResult();
            await ObserveAsync(Task.WhenAll(first, replacement));
            await ObserveAsync(CaptureRetirement(job));
        }
    }

    /// <summary>A held cancellation callback and uncooperative action both remain in the clear's drain.</summary>
    /// <returns>Completion after the original callback error is reported without releasing an active input early.</returns>
    [Fact]
    public async Task CancellationFailureWaitsForCallbacksAndAcceptedWork()
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var releaseAction = Signal();
        var callbackEntered = Signal();
        using var releaseCallback = new ManualResetEventSlim();
        var failure = new IOException("Retained playback cancellation failed.");
        var retainedToken = CancellationToken.None;
        var owner = new MediaInputLeaseTestResource("input", new List<string>());
        var run = job.RunRetainedOnContextAsync(current =>
        {
            retainedToken = current;
            return releaseAction.Task;
        }, owner, token);
        using var registration = retainedToken.Register(() =>
        {
            callbackEntered.TrySetResult();
            releaseCallback.Wait(token);
            throw failure;
        });
        var drain = job.CancelAndDrainAsync();
        try
        {
            await callbackEntered.Task.WaitAsync(Deadline, token);
            Assert.False(drain.IsCompleted);
            Assert.False(run.IsCompleted);
            Assert.Equal(0, owner.Calls);
            releaseCallback.Set();
            Assert.False(drain.IsCompleted);
            releaseAction.SetResult();
            var observed = await Record.ExceptionAsync(() => drain.WaitAsync(Deadline, token));
            Assert.NotNull(observed);
            if (observed is AggregateException aggregate)
            {
                Assert.Contains(failure, aggregate.Flatten().InnerExceptions);
            }
            else
            {
                Assert.Same(failure, observed);
            }

            await ObserveAsync(run);
            Assert.Equal(1, owner.Calls);
        }
        finally
        {
            releaseCallback.Set();
            releaseAction.TrySetResult();
            await ObserveAsync(Task.WhenAll(run, drain));
            await ObserveAsync(CaptureRetirement(job));
        }
    }

    /// <summary>
    ///     Closed retained admission leaves ownership with its caller while ordinary requests retain their silent
    ///     contract.
    /// </summary>
    /// <returns>Completion after rejecting new work and explicitly releasing the still-caller-owned input.</returns>
    [Fact]
    public async Task RejectedRetainedAdmissionDoesNotTakeItsInputOwner()
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob();
        await job.DisposeAsync();
        var owner = new MediaInputLeaseTestResource("rejected", new List<string>());
        var entered = false;
        await Assert.ThrowsAsync<ObjectDisposedException>(() => job.RunRetainedOnContextAsync(_ =>
        {
            entered = true;
            return Task.CompletedTask;
        }, owner, token));
        await job.RunOnContextAsync(_ =>
        {
            entered = true;
            return Task.FromResult(true);
        }, _ => entered = true, token);
        Assert.False(entered);
        Assert.Equal(0, owner.Calls);
        await owner.DisposeAsync();
        Assert.Equal(1, owner.Calls);
    }

    /// <summary>Current action errors retain identity, obsolete errors are suppressed, and both release their inputs.</summary>
    /// <param name="supersede">Whether another admitted selection makes the original failure obsolete.</param>
    /// <returns>Completion after the original action fails and its transferred input is released exactly once.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActionFailurePolicyPreservesCurrentIdentityAndObsoleteCleanup(bool supersede)
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var release = Signal();
        var failure = new IOException("Original retained preparation failed.");
        var owner = new MediaInputLeaseTestResource("input", new List<string>());
        var run = job.RunRetainedOnContextAsync(async _ =>
        {
            await release.Task.WaitAsync(token);
            throw failure;
        }, owner, token);
        var next = supersede
            ? job.RunRetainedOnContextAsync(_ => Task.CompletedTask, sourceLifetime: token)
            : Task.CompletedTask;
        try
        {
            release.SetResult();
            if (supersede)
            {
                await run.WaitAsync(Deadline, token);
            }
            else
            {
                Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => run.WaitAsync(Deadline, token)));
            }

            await next.WaitAsync(Deadline, token);
            Assert.Equal(1, owner.Calls);
        }
        finally
        {
            release.TrySetResult();
            await ObserveAsync(Task.WhenAll(run, next));
        }
    }

    /// <summary>Unrelated cancellation remains the current action's exact error rather than silently ending its selection.</summary>
    /// <returns>Completion after observing the foreign cancellation and then draining the retained selection.</returns>
    [Fact]
    public async Task ForeignCancellationPreservesItsOriginalFailureIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        using var foreign = new CancellationTokenSource();
        await foreign.CancelAsync();
        await using var job = new LatestOnlyJob();
        var failure = new OperationCanceledException("An unrelated operation was canceled.", foreign.Token);
        var owner = new MediaInputLeaseTestResource("input", new List<string>());

        var run = job.RunRetainedOnContextAsync(_ => Task.FromException(failure), owner, token);
        var observed = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Deadline, token));

        Assert.Same(failure, observed);
        Assert.Equal(1, owner.Calls);
    }

    /// <summary>
    ///     Obsolete action errors cannot hide cleanup failures, while current action and cleanup causes are both
    ///     retained.
    /// </summary>
    /// <param name="supersede">Whether another selection makes the action error obsolete before it is thrown.</param>
    /// <returns>Completion after the original run and drain report their exact causes and explicit cleanup succeeds.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CleanupFailureSurvivesBothCurrentAndObsoleteActionFailures(bool supersede)
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var release = Signal();
        var actionFailure = new IOException("Original action failed.");
        var cleanupFailure = new IOException("Original cleanup failed independently.");
        var owner = new MediaInputLeaseTestResource("input", new List<string>(), attempt =>
            attempt == 1 ? ValueTask.FromException(cleanupFailure) : ValueTask.CompletedTask);
        var run = job.RunRetainedOnContextAsync(async _ =>
        {
            await release.Task.WaitAsync(token);
            throw actionFailure;
        }, owner, token);
        var next = supersede
            ? job.RunRetainedOnContextAsync(_ => Task.CompletedTask, sourceLifetime: token)
            : Task.CompletedTask;
        try
        {
            release.SetResult();
            var observed = await Record.ExceptionAsync(() => run.WaitAsync(Deadline, token));
            if (supersede)
            {
                Assert.Same(cleanupFailure, observed);
            }
            else
            {
                var aggregate = Assert.IsType<AggregateException>(observed);
                Assert.Collection(aggregate.InnerExceptions,
                    error => Assert.Same(actionFailure, error),
                    error => Assert.Same(cleanupFailure, error));
            }

            await next.WaitAsync(Deadline, token);
            var drain = job.CancelAndDrainAsync();
            Assert.Same(cleanupFailure, await Assert.ThrowsAsync<IOException>(() => drain.WaitAsync(Deadline, token)));
            Assert.Equal(1, owner.Calls);
            await job.RetryRetainedInputCleanupAsync().WaitAsync(Deadline, token);
            Assert.Equal(2, owner.Calls);
        }
        finally
        {
            release.TrySetResult();
            await ObserveAsync(Task.WhenAll(run, next));
            await ObserveAsync(job.RetryRetainedInputCleanupAsync());
            await ObserveAsync(CaptureRetirement(job));
        }
    }

    /// <summary>Clearing current selection identity cannot let a successor overtake its still-running cancellation callback.</summary>
    /// <param name="retainedSuccessor">Whether the successor uses retained rather than ordinary context preparation.</param>
    /// <returns>Completion after callback release allows exactly one successor action to enter.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdmissionAfterCancelWaitsForRetainedCancellationCallbacks(bool retainedSuccessor)
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var selectedToken = CancellationToken.None;
        await job.RunRetainedOnContextAsync(current =>
        {
            selectedToken = current;
            return Task.CompletedTask;
        }, sourceLifetime: token).WaitAsync(Deadline, token);
        var callbackEntered = Signal();
        using var releaseCallback = new ManualResetEventSlim();
        using var registration = selectedToken.Register(() =>
        {
            callbackEntered.TrySetResult();
            releaseCallback.Wait(token);
        });
        job.Cancel();
        var next = Task.CompletedTask;
        var entered = 0;
        try
        {
            await callbackEntered.Task.WaitAsync(Deadline, token);
            next = retainedSuccessor
                ? job.RunRetainedOnContextAsync(_ =>
                {
                    Interlocked.Increment(ref entered);
                    return Task.CompletedTask;
                }, sourceLifetime: token)
                : job.RunOnContextAsync(_ =>
                {
                    Interlocked.Increment(ref entered);
                    return Task.FromResult(true);
                }, _ => { }, token);
            Assert.Equal(0, Volatile.Read(ref entered));
            Assert.False(next.IsCompleted);
            releaseCallback.Set();
            await next.WaitAsync(Deadline, token);
            Assert.Equal(1, Volatile.Read(ref entered));
        }
        finally
        {
            releaseCallback.Set();
            await ObserveAsync(next);
        }
    }

    /// <summary>
    ///     A still-owned input cannot transfer again, including after a failed release, and rejection leaves current
    ///     selection intact.
    /// </summary>
    /// <param name="cleanupFailed">Whether the original action has finished but its first input release failed.</param>
    /// <returns>Completion after verifying synchronous rejection and explicitly releasing the original ownership.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DuplicateInputOwnerIsRejectedBeforeChangingTheCurrentRequest(bool cleanupFailed)
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var release = Signal();
        var failure = new IOException("The original input remains owned.");
        var owner = new MediaInputLeaseTestResource("input", new List<string>(), attempt =>
            cleanupFailed && attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var selectedToken = CancellationToken.None;
        var run = job.RunRetainedOnContextAsync(current =>
        {
            selectedToken = current;
            return cleanupFailed ? Task.CompletedTask : release.Task;
        }, owner, token);
        try
        {
            if (cleanupFailed)
            {
                Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => run.WaitAsync(Deadline, token)));
            }

            var entered = false;
            var rejection = Assert.Throws<ArgumentException>(() =>
            {
                _ = job.RunRetainedOnContextAsync(_ =>
                {
                    entered = true;
                    return Task.CompletedTask;
                }, owner, token);
            });
            Assert.Equal("inputOwner", rejection.ParamName);
            Assert.False(entered);
            Assert.False(selectedToken.IsCancellationRequested);
            Assert.Equal(cleanupFailed ? 1 : 0, owner.Calls);
            if (cleanupFailed)
            {
                await job.RetryRetainedInputCleanupAsync().WaitAsync(Deadline, token);
                Assert.Equal(2, owner.Calls);
            }
            else
            {
                release.SetResult();
                await run.WaitAsync(Deadline, token);
                Assert.Equal(1, owner.Calls);
            }
        }
        finally
        {
            release.TrySetResult();
            await ObserveAsync(run);
            await ObserveAsync(job.RetryRetainedInputCleanupAsync());
            await ObserveAsync(CaptureRetirement(job));
        }
    }

    /// <summary>Concurrent explicit retries share one owner attempt and a later clear waits for that captured retry.</summary>
    /// <returns>Completion after successful retry leaves the old drain's initial cleanup failure unchanged.</returns>
    [Fact]
    public async Task ClearIncludesAnAlreadyRunningExplicitCleanupRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob();
        var retryEntered = Signal();
        var releaseRetry = Signal();
        var failure = new IOException("Initial release failed.");
        var owner = new MediaInputLeaseTestResource("input", new List<string>(), attempt =>
        {
            if (attempt == 1)
            {
                return ValueTask.FromException(failure);
            }

            retryEntered.TrySetResult();
            return new ValueTask(releaseRetry.Task);
        });
        var run = job.RunRetainedOnContextAsync(_ => Task.CompletedTask, owner, token);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => run.WaitAsync(Deadline, token)));
        var retry = job.RetryRetainedInputCleanupAsync();
        var drain = Task.CompletedTask;
        try
        {
            await retryEntered.Task.WaitAsync(Deadline, token);
            Assert.Same(retry, job.RetryRetainedInputCleanupAsync());
            drain = job.CancelAndDrainAsync();
            Assert.False(drain.IsCompleted);
            Assert.Equal(2, owner.Calls);
            releaseRetry.SetResult();
            await retry.WaitAsync(Deadline, token);
            Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => drain.WaitAsync(Deadline, token)));
            await job.RetryRetainedInputCleanupAsync().WaitAsync(Deadline, token);
            Assert.Equal(2, owner.Calls);
        }
        finally
        {
            releaseRetry.TrySetResult();
            await ObserveAsync(Task.WhenAll(retry, drain));
            await ObserveAsync(job.RetryRetainedInputCleanupAsync());
            await ObserveAsync(CaptureRetirement(job));
        }
    }

    /// <summary>Captures one fresh disposal ValueTask as its underlying task without consuming the same ValueTask twice.</summary>
    /// <param name="job">The retained owner whose stable shutdown task is being observed.</param>
    /// <returns>The task for this newly requested disposal value, preserving the owner's shutdown task identity.</returns>
    private static Task CaptureRetirement(LatestOnlyJob job)
    {
        return job.DisposeAsync().AsTask();
    }

    /// <summary>Creates a deterministic suspension point whose completion never runs another test stage inline.</summary>
    /// <returns>A fresh signal owned by the current test.</returns>
    private static TaskCompletionSource Signal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Drains a released test operation without allowing a secondary failure to hide the original assertion.</summary>
    /// <param name="task">An already admitted operation whose controlled gates have been released.</param>
    /// <returns>Completion after observing its terminal state, with a bounded cleanup wait.</returns>
    private static async Task ObserveAsync(Task task)
    {
        _ = await Record.ExceptionAsync(() => task.WaitAsync(Deadline, CancellationToken.None));
    }
}
