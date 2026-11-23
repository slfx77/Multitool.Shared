// SPDX-License-Identifier: 0BSD
// Owned AWE adaptation; see Browsing/NOTICE.md in Core for source provenance.

using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises complete catalog-load retirement and retained final-lease cleanup through real sessions.</summary>
public sealed class BrowserSourceLoadRetirementTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Preserves initial load errors while cleanup-only retries share faults, cancellation, and eventual success.</summary>
    /// <param name="cancelCleanup">Whether unsuccessful cleanup attempts cancel instead of faulting.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CleanupRetriesPreserveOriginalErrorsAndReplacementResult(bool cancelCleanup)
    {
        var initialAttempt = new BrowserSessionRetirementTestAttempt();
        var retryAttempt = new BrowserSessionRetirementTestAttempt();
        var finalAttempt = new BrowserSessionRetirementTestAttempt();
        var source = new BrowserSessionRetirementTestSource("old", initialAttempt, retryAttempt, finalAttempt);
        var replacement = new BrowserSessionRetirementTestSource("replacement");
        await using var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var owner = new BrowserSourceLoad();
        var oldWork = NewCompletion();
        var oldCalls = 0;
        var currentCalls = 0;
        try
        {
            var old = owner.EnsureAsync(session.Current!, _ =>
            {
                oldCalls++;
                return oldWork.Task;
            });
            await WaitAsync(session.ReplaceAsync(replacement, TestContext.Current.CancellationToken));
            var currentSnapshot = session.Current!;
            var current = owner.EnsureAsync(currentSnapshot, _ =>
            {
                currentCalls++;
                return Task.CompletedTask;
            });
            await WaitAsync(current);
            var loadFailure = new InvalidDataException("original catalog failure");
            var initialFailure = new IOException("initial cleanup failure");
            var retryFailure = new IOException("current cleanup failure");
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            oldWork.SetException(loadFailure);
            await WaitAsync(initialAttempt.Entered);
            FinishFailure(initialAttempt, cancelCleanup, initialFailure, cancellation.Token);
            var original = await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(old));
            Assert.Same(loadFailure, original.InnerExceptions[0]);
            if (cancelCleanup)
            {
                Assert.Equal(cancellation.Token,
                    Assert.IsAssignableFrom<OperationCanceledException>(original.InnerExceptions[1]).CancellationToken);
            }
            else
            {
                Assert.Same(initialFailure, original.InnerExceptions[1]);
            }

            var retry = owner.RetryCleanupAsync();
            await WaitAsync(retryAttempt.Entered);
            Assert.Same(retry, owner.RetryCleanupAsync());
            Assert.False(owner.IsRetired);
            Assert.Equal(2, source.DisposeCount);
            FinishFailure(retryAttempt, cancelCleanup, retryFailure, cancellation.Token);
            if (cancelCleanup)
            {
                var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WaitAsync(retry));
                Assert.Equal(cancellation.Token, canceled.CancellationToken);
                Assert.True(retry.IsCanceled);
            }
            else
            {
                Assert.Same(retryFailure, await Assert.ThrowsAsync<IOException>(() => WaitAsync(retry)));
            }

            Assert.Same(current,
                owner.EnsureAsync(currentSnapshot, _ => throw new InvalidOperationException("reload")));

            var disposal = StartDisposal(owner);
            await WaitAsync(finalAttempt.Entered);
            Assert.Same(disposal, StartDisposal(owner));
            var cleanup = owner.RetryCleanupAsync();
            Assert.False(disposal.IsCompleted);
            Assert.False(cleanup.IsCompleted);
            Assert.False(owner.IsRetired);
            Assert.Throws<ObjectDisposedException>(() =>
            {
                _ = owner.EnsureAsync(currentSnapshot, _ => Task.CompletedTask);
            });
            finalAttempt.Complete();
            await WaitAsync(Task.WhenAll(disposal, cleanup));
            Assert.True(owner.IsRetired);
            await WaitAsync(owner.DisposeAsync());
            await WaitAsync(owner.RetryCleanupAsync());
            Assert.Equal(3, source.DisposeCount);
            Assert.Equal(1, source.SuccessfulDisposeCount);
            Assert.Equal(1, oldCalls);
            Assert.Equal(1, currentCalls);
            Assert.Equal(0, replacement.DisposeCount);
            Assert.Same(original, await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(old)));
        }
        finally
        {
            oldWork.TrySetResult();
            initialAttempt.Complete();
            retryAttempt.Complete();
            finalAttempt.Complete();
        }
    }

    /// <summary>
    ///     Closing waits for obsolete callbacks and their complete lease cleanup, then retries only current cleanup
    ///     errors.
    /// </summary>
    [Fact]
    public async Task DisposalDrainsSupersededOuterLoadsAndRetriesLateFailures()
    {
        var initialAttempt = new BrowserSessionRetirementTestAttempt();
        var retryAttempt = new BrowserSessionRetirementTestAttempt();
        var firstSource = new BrowserSessionRetirementTestSource("first", initialAttempt, retryAttempt);
        var secondSource = new BrowserSessionRetirementTestSource("second");
        var currentSource = new BrowserSessionRetirementTestSource("current");
        await using var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(firstSource, TestContext.Current.CancellationToken));
        var owner = new BrowserSourceLoad();
        var firstWork = NewCompletion();
        var secondWork = NewCompletion();
        try
        {
            var first = owner.EnsureAsync(session.Current!, _ => firstWork.Task);
            await WaitAsync(session.ReplaceAsync(secondSource, TestContext.Current.CancellationToken));
            var secondSnapshot = session.Current!;
            var second = owner.EnsureAsync(secondSnapshot, _ => secondWork.Task);
            await WaitAsync(session.ReplaceAsync(currentSource, TestContext.Current.CancellationToken));
            var currentSnapshot = session.Current!;
            await WaitAsync(owner.EnsureAsync(currentSnapshot, _ => Task.CompletedTask));

            var disposal = StartDisposal(owner);
            Assert.Same(disposal, StartDisposal(owner));
            Assert.False(disposal.IsCompleted);
            Assert.False(owner.IsRetired);
            Assert.Throws<ObjectDisposedException>(() =>
            {
                _ = owner.EnsureAsync(currentSnapshot, _ => Task.CompletedTask);
            });
            secondWork.SetResult();
            var cancellation = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WaitAsync(second));
            Assert.Equal(secondSnapshot.CancellationToken, cancellation.CancellationToken);
            Assert.Equal(1, secondSource.DisposeCount);
            Assert.False(disposal.IsCompleted);

            var loadFailure = new InvalidDataException("old load failure");
            var initialFailure = new IOException("old lease cleanup failure");
            var retryFailure = new IOException("current retirement failure");
            firstWork.SetException(loadFailure);
            await WaitAsync(initialAttempt.Entered);
            Assert.False(first.IsCompleted);
            Assert.False(disposal.IsCompleted);
            initialAttempt.Fail(initialFailure);
            await WaitAsync(retryAttempt.Entered);
            var original = await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(first));
            Assert.Equal(new Exception[] { loadFailure, initialFailure }, original.InnerExceptions);
            Assert.False(disposal.IsCompleted);
            Assert.False(owner.IsRetired);
            retryAttempt.Fail(retryFailure);
            Assert.Same(retryFailure, await Assert.ThrowsAsync<IOException>(() => WaitAsync(disposal)));
            Assert.False(owner.IsRetired);

            await WaitAsync(owner.DisposeAsync());
            Assert.True(owner.IsRetired);
            await WaitAsync(owner.DisposeAsync());
            Assert.Equal(3, firstSource.DisposeCount);
            Assert.Equal(1, firstSource.SuccessfulDisposeCount);
            Assert.Equal(1, secondSource.DisposeCount);
            Assert.Equal(0, currentSource.DisposeCount);
        }
        finally
        {
            firstWork.TrySetResult();
            secondWork.TrySetResult();
            initialAttempt.Complete();
            retryAttempt.Complete();
        }
    }

    /// <summary>A retry already in progress incorporates a newly retained lease when disposal finishes draining its load.</summary>
    [Fact]
    public async Task DisposalEnrollsLateFailureInActiveCleanupWithoutRepeatingOtherLeases()
    {
        var firstInitialFailure = new IOException("first initial cleanup");
        var secondInitialFailure = new IOException("second initial cleanup");
        var firstRetry = new BrowserSessionRetirementTestAttempt();
        var secondRetry = new BrowserSessionRetirementTestAttempt();
        var firstSource =
            new BrowserSessionRetirementTestSource("first", FailedAttempt(firstInitialFailure), firstRetry);
        var secondSource =
            new BrowserSessionRetirementTestSource("second", FailedAttempt(secondInitialFailure), secondRetry);
        await using var session = new BrowserSession();
        var owner = new BrowserSourceLoad();
        var firstWork = NewCompletion();
        var secondWork = NewCompletion();
        try
        {
            await WaitAsync(session.ReplaceAsync(firstSource, TestContext.Current.CancellationToken));
            var first = owner.EnsureAsync(session.Current!, _ => firstWork.Task);
            await WaitAsync(session.ReplaceAsync(secondSource, TestContext.Current.CancellationToken));
            var second = owner.EnsureAsync(session.Current!, _ => secondWork.Task);
            await WaitAsync(session.DisposeAsync());
            firstWork.SetException(new InvalidDataException("first load"));
            await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(first));

            var retry = owner.RetryCleanupAsync();
            await WaitAsync(firstRetry.Entered);
            var disposal = StartDisposal(owner);
            secondWork.SetException(new InvalidDataException("second load"));
            await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(second));
            await WaitAsync(secondRetry.Entered);
            Assert.Same(retry, owner.RetryCleanupAsync());
            Assert.Same(disposal, StartDisposal(owner));
            Assert.False(retry.IsCompleted);
            Assert.False(disposal.IsCompleted);
            Assert.Equal(2, firstSource.DisposeCount);
            Assert.Equal(2, secondSource.DisposeCount);
            var firstFailure = new IOException("first current cleanup");
            var secondFailure = new IOException("second current cleanup");
            firstRetry.Fail(firstFailure);
            secondRetry.Fail(secondFailure);
            var errors = await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(disposal));
            Assert.Equal(2, errors.InnerExceptions.Count);
            Assert.Contains(firstFailure, errors.InnerExceptions);
            Assert.Contains(secondFailure, errors.InnerExceptions);
            Assert.Same(errors, await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(retry)));
            Assert.False(owner.IsRetired);

            await WaitAsync(owner.DisposeAsync());
            await WaitAsync(owner.RetryCleanupAsync());
            Assert.True(owner.IsRetired);
            Assert.Equal(3, firstSource.DisposeCount);
            Assert.Equal(3, secondSource.DisposeCount);
            Assert.Equal(1, firstSource.SuccessfulDisposeCount);
            Assert.Equal(1, secondSource.SuccessfulDisposeCount);
        }
        finally
        {
            firstWork.TrySetResult();
            secondWork.TrySetResult();
            firstRetry.Complete();
            secondRetry.Complete();
        }
    }

    /// <summary>An empty successful retry cannot cache away a failure retained by a subsequently completed load.</summary>
    [Fact]
    public async Task EmptyRetryDoesNotForgetCleanupFromAnOlderLoad()
    {
        var cleanupFailure = new IOException("late cleanup");
        var oldSource = new BrowserSessionRetirementTestSource("old", FailedAttempt(cleanupFailure));
        await using var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(oldSource, TestContext.Current.CancellationToken));
        var owner = new BrowserSourceLoad();
        var oldWork = NewCompletion();
        try
        {
            var old = owner.EnsureAsync(session.Current!, _ => oldWork.Task);
            await WaitAsync(session.ReplaceAsync(new BrowserSessionRetirementTestSource("current"),
                TestContext.Current.CancellationToken));
            var currentSnapshot = session.Current!;
            var current = owner.EnsureAsync(currentSnapshot, _ => Task.CompletedTask);
            await WaitAsync(current);
            await WaitAsync(owner.RetryCleanupAsync());
            Assert.Equal(0, oldSource.DisposeCount);
            Assert.False(owner.IsRetired);
            oldWork.SetException(new InvalidDataException("old catalog"));
            await Assert.ThrowsAsync<AggregateException>(() => WaitAsync(old));
            await WaitAsync(owner.RetryCleanupAsync());
            Assert.Same(current,
                owner.EnsureAsync(currentSnapshot, _ => throw new InvalidOperationException("reload")));
            Assert.False(owner.IsRetired);
            await WaitAsync(owner.DisposeAsync());
            Assert.True(owner.IsRetired);
            Assert.Equal(2, oldSource.DisposeCount);
            Assert.Equal(1, oldSource.SuccessfulDisposeCount);
        }
        finally
        {
            oldWork.TrySetResult();
        }
    }

    /// <summary>A synchronously reentrant close sees the already published outer task and shares its drain.</summary>
    [Fact]
    public async Task ReentrantDisposalDrainsPublishedAdmissionWithoutReplayingLoad()
    {
        var source = new BrowserSessionRetirementTestSource("source");
        await using var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var snapshot = session.Current!;
        var owner = new BrowserSourceLoad();
        var work = NewCompletion();
        Task? disposal = null;
        var calls = 0;
        try
        {
            var load = owner.EnsureAsync(snapshot, _ =>
            {
                calls++;
                disposal = StartDisposal(owner);
                Assert.Same(disposal, StartDisposal(owner));
                Assert.False(disposal.IsCompleted);
                return work.Task;
            });
            Assert.NotNull(disposal);
            Assert.False(owner.IsRetired);
            Assert.Throws<ObjectDisposedException>(() => { _ = owner.EnsureAsync(snapshot, _ => Task.CompletedTask); });
            work.SetResult();
            await WaitAsync(Task.WhenAll(load, disposal));
            Assert.True(owner.IsRetired);
            Assert.Equal(1, calls);
            Assert.Equal(0, source.DisposeCount);
            await WaitAsync(session.DisposeAsync());
            Assert.Equal(1, source.DisposeCount);
            Assert.Equal(1, source.SuccessfulDisposeCount);
        }
        finally
        {
            work.TrySetResult();
        }
    }

    /// <summary>Retirement observes original load faults without replaying them after all leases were released.</summary>
    [Fact]
    public async Task DisposalDoesNotReplayHistoricalLoadFailure()
    {
        await using var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(new BrowserSessionRetirementTestSource("source"),
            TestContext.Current.CancellationToken));
        var owner = new BrowserSourceLoad();
        var work = NewCompletion();
        try
        {
            var load = owner.EnsureAsync(session.Current!, _ => work.Task);
            var disposal = StartDisposal(owner);
            var failure = new InvalidDataException("catalog failed without cleanup failure");
            work.SetException(failure);
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidDataException>(() => WaitAsync(load)));
            await WaitAsync(disposal);
            await WaitAsync(owner.DisposeAsync());
            await WaitAsync(owner.RetryCleanupAsync());
            Assert.True(owner.IsRetired);
        }
        finally
        {
            work.TrySetResult();
        }
    }

    /// <summary>Converts one disposal invocation exactly once before comparing or sharing its task.</summary>
    /// <param name="owner">The loader whose current retirement attempt is requested.</param>
    /// <returns>The shared disposal task.</returns>
    private static Task StartDisposal(BrowserSourceLoad owner)
    {
        var disposal = owner.DisposeAsync();
        return disposal.AsTask();
    }

    /// <summary>Creates a completion signal whose continuations do not execute inside fixture transitions.</summary>
    /// <returns>A manually completed load callback.</returns>
    private static TaskCompletionSource NewCompletion()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Creates an immediately failing cleanup attempt.</summary>
    /// <param name="failure">The exact cleanup error to preserve.</param>
    /// <returns>A configured sequential source-cleanup attempt.</returns>
    private static BrowserSessionRetirementTestAttempt FailedAttempt(Exception failure)
    {
        var attempt = new BrowserSessionRetirementTestAttempt();
        attempt.Fail(failure);
        return attempt;
    }

    /// <summary>Settles one controlled cleanup using the requested unsuccessful terminal state.</summary>
    /// <param name="attempt">The pending cleanup.</param>
    /// <param name="cancel">Whether cancellation replaces faulting.</param>
    /// <param name="failure">The fault used when cancellation is not selected.</param>
    /// <param name="token">The canceled token used for cleanup cancellation.</param>
    private static void FinishFailure(BrowserSessionRetirementTestAttempt attempt, bool cancel, Exception failure,
        CancellationToken token)
    {
        if (cancel)
        {
            attempt.Cancel(token);
        }
        else
        {
            attempt.Fail(failure);
        }
    }

    /// <summary>Bounds an asynchronous ownership transition by the test's lifetime.</summary>
    /// <param name="operation">The operation to await.</param>
    /// <returns>The bounded wait.</returns>
    private static Task WaitAsync(Task operation)
    {
        return operation.WaitAsync(Timeout, TestContext.Current.CancellationToken);
    }

    /// <summary>Bounds an asynchronous ownership transition by the test's lifetime.</summary>
    /// <param name="operation">The operation to await.</param>
    /// <returns>The bounded wait.</returns>
    private static Task WaitAsync(ValueTask operation)
    {
        return WaitAsync(operation.AsTask());
    }
}
