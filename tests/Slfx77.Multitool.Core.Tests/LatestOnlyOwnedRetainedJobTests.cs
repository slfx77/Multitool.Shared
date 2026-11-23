// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Concurrency;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises owning admission, exact input retention and explicit retries through the existing scheduler.</summary>
public sealed class LatestOnlyOwnedRetainedJobTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>A canceled queued input retires without taking a slot while its original active predecessor drains.</summary>
    /// <returns>Completion after queued, active and cleanup ownership have all been observed and released.</returns>
    [Fact]
    public async Task QueuedCancellationRetainsInputThroughIndependentCleanup()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
        var releaseAction = Signal();
        var cleanupEntered = Signal();
        var releaseCleanup = Signal();
        var firstOwner = new MediaInputLeaseTestResource("active", new List<string>());
        var queuedOwner = new MediaInputLeaseTestResource("queued", new List<string>(), async _ =>
        {
            cleanupEntered.TrySetResult();
            await releaseCleanup.Task.WaitAsync(token);
        });
        var first = job.RunOwnedRetainedOnContextAsync(_ => releaseAction.Task, firstOwner, token);
        var queuedEntered = false;
        var queued = job.RunOwnedRetainedOnContextAsync(_ =>
        {
            queuedEntered = true;
            return Task.CompletedTask;
        }, queuedOwner, source.Token);
        try
        {
            Assert.True(job.HasRetainedInputs);
            Assert.False(queuedEntered);
            Assert.Equal(0, firstOwner.Calls);
            await source.CancelAsync();
            await cleanupEntered.Task.WaitAsync(Deadline, token);
            Assert.True(job.HasRetainedInputs);
            Assert.False(queued.IsCompleted);
            releaseAction.TrySetResult();
            await first.WaitAsync(Deadline, token);
            var successorEntered = false;
            await job.RunOwnedRetainedOnContextAsync(_ =>
            {
                successorEntered = true;
                return Task.CompletedTask;
            }, sourceLifetime: token).WaitAsync(Deadline, token);
            Assert.True(successorEntered);
            Assert.True(job.HasRetainedInputs);
            releaseCleanup.TrySetResult();
            await queued.WaitAsync(Deadline, token);
            Assert.False(queuedEntered);
            Assert.False(job.HasRetainedInputs);
            Assert.Equal(1, firstOwner.Calls);
            Assert.Equal(1, queuedOwner.Calls);
        }
        finally
        {
            releaseAction.TrySetResult();
            releaseCleanup.TrySetResult();
            await ObserveAsync(Task.WhenAll(first, queued));
        }
    }

    /// <summary>An actual final browser lease remains reachable after cleanup failure without replaying model preparation.</summary>
    /// <returns>
    ///     Completion after explicit source cleanup retry succeeds while original request and shutdown failures remain
    ///     unchanged.
    /// </returns>
    [Fact]
    public async Task FinalBrowserLeaseFailureRequiresExplicitRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var firstAttempt = new BrowserSessionRetirementTestAttempt();
        var retryAttempt = new BrowserSessionRetirementTestAttempt();
        var source = new BrowserSessionRetirementTestSource("original", firstAttempt, retryAttempt);
        await using var session = new BrowserSession();
        var job = new LatestOnlyJob(1);
        await session.ReplaceAsync(source, token);
        var lease = session.AcquireCurrent()!;
        var releaseAction = Signal();
        var actions = 0;
        var failure = new IOException("Original final source cleanup failed.");
        var run = job.RunOwnedRetainedOnContextAsync(_ =>
        {
            actions++;
            return releaseAction.Task;
        }, lease, lease.Snapshot.CancellationToken);
        var shutdown = Task.CompletedTask;
        var retry = Task.CompletedTask;
        try
        {
            await session.ReplaceAsync(new BrowserSessionRetirementTestSource("replacement"), token);
            releaseAction.TrySetResult();
            await firstAttempt.Entered.WaitAsync(Deadline, token);
            firstAttempt.Fail(failure);
            Assert.Same(failure, await Record.ExceptionAsync(() => run.WaitAsync(Deadline, token)));
            Assert.True(job.HasRetainedInputs);
            await job.RunOwnedRetainedOnContextAsync(_ => Task.CompletedTask, sourceLifetime: token);
            Assert.Equal(1, source.DisposeCount);
            shutdown = CaptureShutdown(job);
            Assert.Same(failure, await Record.ExceptionAsync(() => shutdown.WaitAsync(Deadline, token)));
            retry = job.RetryRetainedInputCleanupAsync();
            await retryAttempt.Entered.WaitAsync(Deadline, token);
            Assert.True(job.HasRetainedInputs);
            Assert.Same(retry, job.RetryRetainedInputCleanupAsync());
            retryAttempt.Complete();
            await retry.WaitAsync(Deadline, token);
            Assert.False(job.HasRetainedInputs);
            Assert.Equal(2, source.DisposeCount);
            Assert.Equal(1, source.SuccessfulDisposeCount);
            Assert.Equal(1, actions);
            Assert.Same(shutdown, CaptureShutdown(job));
            Assert.Same(failure, await Record.ExceptionAsync(() => run));
            Assert.Same(failure, await Record.ExceptionAsync(() => shutdown));
        }
        finally
        {
            releaseAction.TrySetResult();
            firstAttempt.Complete();
            retryAttempt.Complete();
            await ObserveAsync(run);
            await ObserveAsync(retry);
            await ObserveAsync(job.RetryRetainedInputCleanupAsync());
            await ObserveAsync(CaptureShutdown(job));
        }
    }

    /// <summary>Closed owning admission drains inputs on the caller context and preserves independent failure identities.</summary>
    /// <param name="failCleanup">Whether the first cleanup fails before a successful explicit retry.</param>
    /// <returns>Completion after a reentrant fresh drain and cleanup retry have settled without changing historical shutdown.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClosedAdmissionOwnsCleanupAndJoinsReentrantDrain(bool failCleanup)
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var shutdown = CaptureShutdown(job);
        await shutdown;
        var context = SynchronizationContext.Current;
        var releaseCleanup = Signal();
        var failure = new IOException("Original closed-input cleanup failure.");
        var drain = Task.CompletedTask;
        var owner = new MediaInputLeaseTestResource("closed", new List<string>(), async attempt =>
        {
            Assert.Same(context, SynchronizationContext.Current);
            if (attempt == 1)
            {
                drain = job.CancelAndDrainAsync();
            }

            await releaseCleanup.Task.WaitAsync(token);
            Assert.Same(context, SynchronizationContext.Current);
            if (failCleanup && attempt == 1)
            {
                throw failure;
            }
        });
        var actions = 0;
        var run = job.RunOwnedRetainedOnContextAsync(_ =>
        {
            actions++;
            return Task.CompletedTask;
        }, owner, new CancellationToken(true));
        try
        {
            Assert.Equal(0, actions);
            Assert.Equal(1, owner.Calls);
            Assert.True(job.HasRetainedInputs);
            Assert.False(run.IsCompleted);
            Assert.False(drain.IsCompleted);
            releaseCleanup.TrySetResult();
            var observed = await Record.ExceptionAsync(() => run.WaitAsync(Deadline, token));
            if (failCleanup)
            {
                var aggregate = Assert.IsType<AggregateException>(observed);
                Assert.IsType<ObjectDisposedException>(aggregate.InnerExceptions[0]);
                Assert.Same(failure, aggregate.InnerExceptions[1]);
                Assert.Same(failure, await Record.ExceptionAsync(() => drain.WaitAsync(Deadline, token)));
                Assert.True(job.HasRetainedInputs);
                Assert.Equal(1, owner.Calls);
                await job.RetryRetainedInputCleanupAsync().WaitAsync(Deadline, token);
                Assert.Equal(2, owner.Calls);
            }
            else
            {
                Assert.IsType<ObjectDisposedException>(observed);
                await drain.WaitAsync(Deadline, token);
                Assert.Equal(1, owner.Calls);
            }

            Assert.False(job.HasRetainedInputs);
            Assert.Equal(0, actions);
            Assert.Same(shutdown, CaptureShutdown(job));
            var borrowed = new MediaInputLeaseTestResource("borrowed", new List<string>());
            Assert.Throws<ObjectDisposedException>(() =>
            {
                _ = job.RunRetainedOnContextAsync(_ => Task.CompletedTask, borrowed, token);
            });
            Assert.Equal(0, borrowed.Calls);
            await borrowed.DisposeAsync();
        }
        finally
        {
            releaseCleanup.TrySetResult();
            await ObserveAsync(run);
            await ObserveAsync(drain);
            await ObserveAsync(job.RetryRetainedInputCleanupAsync());
        }
    }

    /// <summary>Duplicate input rejection never disposes an owner's admitted input or changes the original selection.</summary>
    /// <param name="closeFirst">Whether shutdown has already closed admission around that original active input.</param>
    /// <returns>Completion after only the admitted action releases the input once.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DuplicateOwnedInputKeepsItsOriginalOwner(bool closeFirst)
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var releaseAction = Signal();
        var owner = new MediaInputLeaseTestResource("original", new List<string>());
        var retainedToken = CancellationToken.None;
        var run = job.RunOwnedRetainedOnContextAsync(selection =>
        {
            retainedToken = selection;
            return releaseAction.Task;
        }, owner, token);
        var shutdown = Task.CompletedTask;
        try
        {
            if (closeFirst)
            {
                shutdown = CaptureShutdown(job);
            }

            Assert.Throws<ArgumentException>(() =>
            {
                _ = job.RunOwnedRetainedOnContextAsync(
                    _ => throw new InvalidOperationException("Unexpected duplicate action."),
                    owner, token);
            });
            Assert.Equal(closeFirst, retainedToken.IsCancellationRequested);
            Assert.Equal(0, owner.Calls);
            Assert.True(job.HasRetainedInputs);
            if (closeFirst)
            {
                Assert.Throws<ObjectDisposedException>(() =>
                {
                    _ = job.RunRetainedOnContextAsync(_ => Task.CompletedTask, owner, token);
                });
            }

            releaseAction.TrySetResult();
            await run.WaitAsync(Deadline, token);
            await shutdown.WaitAsync(Deadline, token);
            Assert.False(job.HasRetainedInputs);
            Assert.Equal(1, owner.Calls);
            if (!closeFirst)
            {
                var readmitted = false;
                await job.RunOwnedRetainedOnContextAsync(_ =>
                {
                    readmitted = true;
                    return Task.CompletedTask;
                }, owner, token);
                Assert.True(readmitted);
                Assert.False(job.HasRetainedInputs);
                Assert.Equal(2, owner.Calls);
            }
        }
        finally
        {
            releaseAction.TrySetResult();
            await ObserveAsync(run);
            await ObserveAsync(CaptureShutdown(job));
        }
    }

    /// <summary>A fresh drain joins both an explicit retry and a later closed input's initial cleanup.</summary>
    /// <returns>Completion after both independent owner groups retire while the original shutdown result stays unchanged.</returns>
    [Fact]
    public async Task ClosedCleanupAndExistingRetryRemainIndependentlyRetained()
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob();
        var retryEntered = Signal();
        var releaseRetry = Signal();
        var releaseClosed = Signal();
        var failure = new IOException("Original admitted input failure.");
        var firstOwner = new MediaInputLeaseTestResource("retry", new List<string>(), attempt =>
        {
            if (attempt == 1)
            {
                return ValueTask.FromException(failure);
            }

            retryEntered.TrySetResult();
            return new ValueTask(releaseRetry.Task);
        });
        var closedOwner =
            new MediaInputLeaseTestResource("closed", new List<string>(), _ => new ValueTask(releaseClosed.Task));
        var initial = Task.CompletedTask;
        var retry = Task.CompletedTask;
        var closed = Task.CompletedTask;
        var drain = Task.CompletedTask;
        try
        {
            initial = job.RunOwnedRetainedOnContextAsync(_ => Task.CompletedTask, firstOwner, token);
            Assert.Same(failure, await Record.ExceptionAsync(() => initial));
            var shutdown = CaptureShutdown(job);
            Assert.Same(failure, await Record.ExceptionAsync(() => shutdown));
            retry = job.RetryRetainedInputCleanupAsync();
            await retryEntered.Task.WaitAsync(Deadline, token);
            closed = job.RunOwnedRetainedOnContextAsync(
                _ => throw new InvalidOperationException("Unexpected closed action."),
                closedOwner, token);
            drain = job.CancelAndDrainAsync();
            Assert.True(job.HasRetainedInputs);
            Assert.False(drain.IsCompleted);
            releaseClosed.TrySetResult();
            await Assert.ThrowsAsync<ObjectDisposedException>(() => closed.WaitAsync(Deadline, token));
            Assert.True(job.HasRetainedInputs);
            Assert.False(drain.IsCompleted);
            releaseRetry.TrySetResult();
            await retry.WaitAsync(Deadline, token);
            await drain.WaitAsync(Deadline, token);
            Assert.False(job.HasRetainedInputs);
            Assert.Equal(2, firstOwner.Calls);
            Assert.Equal(1, closedOwner.Calls);
            Assert.Same(shutdown, CaptureShutdown(job));
        }
        finally
        {
            releaseRetry.TrySetResult();
            releaseClosed.TrySetResult();
            await ObserveAsync(initial);
            await ObserveAsync(closed);
            await ObserveAsync(retry);
            await ObserveAsync(drain);
            await ObserveAsync(job.RetryRetainedInputCleanupAsync());
            await ObserveAsync(CaptureShutdown(job));
        }
    }

    /// <summary>A null action remains a programmer error without transferring a unique caller-owned input.</summary>
    /// <returns>Completion after the still-caller-owned input is explicitly released by that caller.</returns>
    [Fact]
    public async Task InvalidActionDoesNotTransferInputOwnership()
    {
        await using var job = new LatestOnlyJob();
        var owner = new MediaInputLeaseTestResource("caller", new List<string>());
        Assert.Throws<ArgumentNullException>(() =>
        {
            _ = job.RunOwnedRetainedOnContextAsync(null!, owner, TestContext.Current.CancellationToken);
        });
        Assert.False(job.HasRetainedInputs);
        Assert.Equal(0, owner.Calls);
        await owner.DisposeAsync();
    }

    /// <summary>Creates a deterministic suspension without inline continuation reentrancy from the test signal itself.</summary>
    /// <returns>A fresh asynchronously continued completion signal.</returns>
    private static TaskCompletionSource Signal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Converts one fresh disposal value to its stable historical shutdown task exactly once.</summary>
    /// <param name="job">The existing scheduler whose shutdown result is being compared.</param>
    /// <returns>The actual task underlying this disposal value.</returns>
    private static Task CaptureShutdown(LatestOnlyJob job)
    {
        var retirement = job.DisposeAsync();
        return retirement.AsTask();
    }

    /// <summary>Drains controlled work after its gates are released without masking an earlier assertion failure.</summary>
    /// <param name="work">The terminal or already-unblocked test work.</param>
    /// <returns>Completion after observing its original success, cancellation or failure.</returns>
    private static async Task ObserveAsync(Task work)
    {
        await work.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }
}
