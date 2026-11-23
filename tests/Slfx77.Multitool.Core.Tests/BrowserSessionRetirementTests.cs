using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retryable browser retirement through public sessions, snapshots, and leases.</summary>
public sealed class BrowserSessionRetirementTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Verifies that concurrent final-lease callers join both the failed attempt and its successful retry.</summary>
    /// <param name="cancelCleanup">Whether the first attempt is canceled instead of faulted.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinalLeaseJoinsAndRetriesFailedOrCanceledCleanup(bool cancelCleanup)
    {
        var failedAttempt = new BrowserSessionRetirementTestAttempt();
        var retryAttempt = new BrowserSessionRetirementTestAttempt();
        var source = new BrowserSessionRetirementTestSource("source", failedAttempt, retryAttempt);
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var lease = session.AcquireCurrent()!;
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(0, source.DisposeCount);

        var first = StartDisposal(lease);
        var joined = Task.CompletedTask;
        var failure = new IOException("first cleanup failed");
        using var cancellation = new CancellationTokenSource();
        try
        {
            await WaitAsync(failedAttempt.Entered);
            joined = StartDisposal(lease);
            Assert.False(first.IsCompleted);
            Assert.False(joined.IsCompleted);
            Assert.Equal(1, source.DisposeCount);
            Assert.Equal(0, source.SuccessfulDisposeCount);
        }
        finally
        {
            if (cancelCleanup)
            {
                await cancellation.CancelAsync();
                failedAttempt.Cancel(cancellation.Token);
            }
            else
            {
                failedAttempt.Fail(failure);
            }
        }

        foreach (var operation in new[] { first, joined })
        {
            var observed = await Record.ExceptionAsync(() => WaitAsync(operation));
            if (cancelCleanup)
            {
                Assert.NotNull(observed);
                Assert.Contains(Flatten(observed), error =>
                    error is OperationCanceledException canceled && canceled.CancellationToken == cancellation.Token);
            }
            else
            {
                AssertContainsFailures(observed, failure);
            }
        }

        var retry = StartDisposal(lease);
        var joinedRetry = Task.CompletedTask;
        try
        {
            await WaitAsync(retryAttempt.Entered);
            joinedRetry = StartDisposal(lease);
            Assert.False(retry.IsCompleted);
            Assert.False(joinedRetry.IsCompleted);
            Assert.Equal(2, source.DisposeCount);
        }
        finally
        {
            retryAttempt.Complete();
        }

        await WaitAsync(Task.WhenAll(retry, joinedRetry));
        await WaitAsync(lease.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(2, source.DisposeCount);
        Assert.Equal(1, source.SuccessfulDisposeCount);
    }

    /// <summary>
    ///     Verifies that an already released nonfinal lease cannot release ownership again or retry another lease's
    ///     cleanup.
    /// </summary>
    [Fact]
    public async Task NonfinalLeaseCannotStealFinalLeaseCleanupRetry()
    {
        var failedAttempt = new BrowserSessionRetirementTestAttempt();
        var failure = new IOException("last owner cleanup failed");
        failedAttempt.Fail(failure);
        var source = new BrowserSessionRetirementTestSource("source", failedAttempt);
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var nonfinal = session.AcquireCurrent()!;
        var final = session.AcquireCurrent()!;

        await WaitAsync(nonfinal.DisposeAsync());
        await WaitAsync(nonfinal.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(0, source.DisposeCount);
        AssertContainsFailures(await Record.ExceptionAsync(() => WaitAsync(final.DisposeAsync())), failure);
        Assert.Equal(1, source.DisposeCount);

        await WaitAsync(nonfinal.DisposeAsync());
        Assert.Equal(1, source.DisposeCount);
        await WaitAsync(final.DisposeAsync());
        await WaitAsync(final.DisposeAsync());
        await WaitAsync(nonfinal.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(2, source.DisposeCount);
        Assert.Equal(1, source.SuccessfulDisposeCount);
    }

    /// <summary>Verifies that publication survives retirement failure and later session work retries the retained source.</summary>
    /// <param name="retryOnClose">Whether closing, instead of replacing again, retries the failed cleanup.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReplacementRetainsFailedCleanupForLaterSessionWork(bool retryOnClose)
    {
        var failedAttempt = new BrowserSessionRetirementTestAttempt();
        var failure = new IOException("previous source cleanup failed");
        failedAttempt.Fail(failure);
        var previous = new BrowserSessionRetirementTestSource("previous", failedAttempt);
        var next = new BrowserSessionRetirementTestSource("next");
        var last = new BrowserSessionRetirementTestSource("last");
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(previous, TestContext.Current.CancellationToken));
        var oldSnapshot = session.Current!;

        AssertContainsFailures(await Record.ExceptionAsync(() =>
            WaitAsync(session.ReplaceAsync(next, TestContext.Current.CancellationToken))), failure);
        Assert.Same(next, session.Current!.Source);
        Assert.True(oldSnapshot.CancellationToken.IsCancellationRequested);
        Assert.False(session.IsCurrent(oldSnapshot));
        Assert.Throws<InvalidOperationException>(() => oldSnapshot.AcquireLease());
        Assert.Equal(1, previous.DisposeCount);
        Assert.Equal(0, next.DisposeCount);

        if (retryOnClose)
        {
            await WaitAsync(session.DisposeAsync());
            Assert.Null(session.Current);
        }
        else
        {
            await WaitAsync(session.ReplaceAsync(last, TestContext.Current.CancellationToken));
            Assert.Same(last, session.Current.Source);
        }

        Assert.Equal(2, previous.DisposeCount);
        Assert.Equal(1, previous.SuccessfulDisposeCount);
        Assert.Equal(1, next.DisposeCount);
        await WaitAsync(session.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(2, previous.DisposeCount);
        Assert.Equal(1, next.DisposeCount);
        Assert.Equal(retryOnClose ? 0 : 1, last.DisposeCount);
    }

    /// <summary>Verifies immediate admission closure, shared concurrent shutdown, and a retry after shutdown cleanup fails.</summary>
    [Fact]
    public async Task ClosingSessionRejectsAdmissionWhileCallersJoinRetryableCleanup()
    {
        var failedAttempt = new BrowserSessionRetirementTestAttempt();
        var retryAttempt = new BrowserSessionRetirementTestAttempt();
        var source = new BrowserSessionRetirementTestSource("source", failedAttempt, retryAttempt);
        var rejected = new BrowserSessionRetirementTestSource("rejected");
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var snapshot = session.Current!;
        var first = StartDisposal(session);
        var joined = Task.CompletedTask;
        var failure = new IOException("shutdown cleanup failed");
        try
        {
            await WaitAsync(failedAttempt.Entered);
            joined = StartDisposal(session);
            Assert.Null(session.Current);
            Assert.False(session.IsCurrent(snapshot));
            Assert.Throws<ObjectDisposedException>(() => session.AcquireCurrent());
            Assert.Throws<InvalidOperationException>(() => snapshot.AcquireLease());
            await Assert.ThrowsAsync<ObjectDisposedException>(() =>
                WaitAsync(session.ReplaceAsync(rejected, TestContext.Current.CancellationToken)));
            Assert.Equal(0, rejected.DisposeCount);
            Assert.False(first.IsCompleted);
            Assert.False(joined.IsCompleted);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            failedAttempt.Fail(failure);
        }

        AssertContainsFailures(await Record.ExceptionAsync(() => WaitAsync(first)), failure);
        AssertContainsFailures(await Record.ExceptionAsync(() => WaitAsync(joined)), failure);
        var retry = StartDisposal(session);
        var joinedRetry = Task.CompletedTask;
        try
        {
            await WaitAsync(retryAttempt.Entered);
            joinedRetry = StartDisposal(session);
            Assert.False(retry.IsCompleted);
            Assert.False(joinedRetry.IsCompleted);
            Assert.Equal(2, source.DisposeCount);
        }
        finally
        {
            retryAttempt.Complete();
        }

        await WaitAsync(Task.WhenAll(retry, joinedRetry));
        await WaitAsync(session.DisposeAsync());
        await WaitAsync(rejected.DisposeAsync());
        Assert.Equal(2, source.DisposeCount);
        Assert.Equal(1, source.SuccessfulDisposeCount);
    }

    /// <summary>Verifies that replacement and shutdown visit every retained failure even when several cleanup attempts fail.</summary>
    [Fact]
    public async Task EveryRetainedSourceIsVisitedDespiteOtherCleanupFailures()
    {
        var firstFailure = new IOException("first source");
        var secondFailure = new IOException("second source");
        var thirdFailure = new IOException("third source");
        var first = new BrowserSessionRetirementTestSource("first",
            FailedAttempt(firstFailure), FailedAttempt(firstFailure), FailedAttempt(firstFailure));
        var second = new BrowserSessionRetirementTestSource("second",
            FailedAttempt(secondFailure), FailedAttempt(secondFailure));
        var third = new BrowserSessionRetirementTestSource("third", FailedAttempt(thirdFailure));
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(first, TestContext.Current.CancellationToken));
        AssertContainsFailures(await Record.ExceptionAsync(() =>
            WaitAsync(session.ReplaceAsync(second, TestContext.Current.CancellationToken))), firstFailure);

        AssertContainsFailures(await Record.ExceptionAsync(() =>
                WaitAsync(session.ReplaceAsync(third, TestContext.Current.CancellationToken))), firstFailure,
            secondFailure);
        Assert.Same(third, session.Current!.Source);
        Assert.Equal(2, first.DisposeCount);
        Assert.Equal(1, second.DisposeCount);

        AssertContainsFailures(await Record.ExceptionAsync(() => WaitAsync(session.DisposeAsync())),
            firstFailure, secondFailure, thirdFailure);
        Assert.Null(session.Current);
        Assert.Equal(3, first.DisposeCount);
        Assert.Equal(2, second.DisposeCount);
        Assert.Equal(1, third.DisposeCount);

        await WaitAsync(session.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(4, first.DisposeCount);
        Assert.Equal(3, second.DisposeCount);
        Assert.Equal(2, third.DisposeCount);
        Assert.Equal(1, first.SuccessfulDisposeCount);
        Assert.Equal(1, second.SuccessfulDisposeCount);
        Assert.Equal(1, third.SuccessfulDisposeCount);
    }

    /// <summary>
    ///     Verifies that releasing the final lease cannot dispose resources while a cancellation callback still uses
    ///     them.
    /// </summary>
    [Fact]
    public async Task SourceCleanupWaitsForCancellationCallbacksAndAllLeaseReleases()
    {
        var source = new BrowserSessionRetirementTestSource("old");
        var next = new BrowserSessionRetirementTestSource("next");
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var lease = session.AcquireCurrent()!;
        var callbackEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var releaseCallback = new ManualResetEventSlim();
        using var registration = lease.Snapshot.CancellationToken.Register(() =>
        {
            callbackEntered.TrySetResult();
            if (!releaseCallback.Wait(Timeout, TestContext.Current.CancellationToken))
            {
                throw new TimeoutException("The test did not release the cancellation callback.");
            }
        });

        var replacement = session.ReplaceAsync(next, TestContext.Current.CancellationToken).AsTask();
        var leaseRelease = Task.CompletedTask;
        try
        {
            await WaitAsync(callbackEntered.Task);
            Assert.Same(next, session.Current!.Source);
            Assert.Equal(0, source.DisposeCount);
            leaseRelease = StartDisposal(lease);
            Assert.Equal(0, source.DisposeCount);
            Assert.False(replacement.IsCompleted);
        }
        finally
        {
            releaseCallback.Set();
        }

        await WaitAsync(Task.WhenAll(replacement, leaseRelease));
        Assert.Equal(1, source.DisposeCount);
        await WaitAsync(lease.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(1, source.DisposeCount);
        Assert.Equal(1, next.DisposeCount);
    }

    /// <summary>
    ///     Verifies preservation of both callback and cleanup errors, followed by a retry that does not replay callback
    ///     failure.
    /// </summary>
    [Fact]
    public async Task CallbackAndCleanupFailuresArePreservedWithoutReplayingCallbackOnRetry()
    {
        var callbackFailure = new InvalidOperationException("callback failed");
        var cleanupFailure = new IOException("cleanup failed");
        var source = new BrowserSessionRetirementTestSource("old", FailedAttempt(cleanupFailure));
        var next = new BrowserSessionRetirementTestSource("next");
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var callbackCalls = 0;
        using var registration = session.Current!.CancellationToken.Register(() =>
        {
            Interlocked.Increment(ref callbackCalls);
            throw callbackFailure;
        });

        AssertContainsFailures(await Record.ExceptionAsync(() =>
                WaitAsync(session.ReplaceAsync(next, TestContext.Current.CancellationToken))), callbackFailure,
            cleanupFailure);
        Assert.Same(next, session.Current.Source);
        Assert.Equal(1, source.DisposeCount);
        Assert.Equal(0, source.SuccessfulDisposeCount);

        await WaitAsync(session.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(1, callbackCalls);
        Assert.Equal(2, source.DisposeCount);
        Assert.Equal(1, source.SuccessfulDisposeCount);
        Assert.Equal(1, next.DisposeCount);
    }

    /// <summary>Verifies that callback failure with a retained reader still permits final-lease cleanup and its retry.</summary>
    [Fact]
    public async Task CallbackFailureWithLiveLeaseDoesNotPreventLaterCleanupRetry()
    {
        var callbackFailure = new InvalidOperationException("callback failed before reader release");
        var cleanupFailure = new IOException("reader cleanup failed");
        var source = new BrowserSessionRetirementTestSource("old", FailedAttempt(cleanupFailure));
        var next = new BrowserSessionRetirementTestSource("next");
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var lease = session.AcquireCurrent()!;
        using var registration = lease.Snapshot.CancellationToken.Register(() => throw callbackFailure);

        AssertContainsFailures(await Record.ExceptionAsync(() =>
            WaitAsync(session.ReplaceAsync(next, TestContext.Current.CancellationToken))), callbackFailure);
        Assert.Equal(0, source.DisposeCount);
        AssertContainsFailures(await Record.ExceptionAsync(() => WaitAsync(lease.DisposeAsync())), cleanupFailure);
        await WaitAsync(lease.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(2, source.DisposeCount);
        Assert.Equal(1, source.SuccessfulDisposeCount);
        Assert.Equal(1, next.DisposeCount);
    }

    /// <summary>
    ///     Verifies that observed leases join cleanup attempts and emit one release observation only after a successful
    ///     retry.
    /// </summary>
    /// <param name="cancelCleanup">Whether the initial wrapped cleanup is canceled instead of faulted.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObservedLeaseRetriesCleanupAndTracesOnlySuccessfulRelease(bool cancelCleanup)
    {
        var failedAttempt = new BrowserSessionRetirementTestAttempt();
        var retryAttempt = new BrowserSessionRetirementTestAttempt();
        var source = new BrowserSessionRetirementTestSource("observed", failedAttempt, retryAttempt);
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var acquisitionCalls = 0;
        var releaseCalls = 0;
        var successfulCleanupsAtTrace = -1;
        var observedLease = new ObservedBrowserLease(session.AcquireCurrent()!, (name, _) =>
        {
            if (name == "native-source-acquired")
            {
                Interlocked.Increment(ref acquisitionCalls);
            }

            if (name != "native-source-released")
            {
                return;
            }

            successfulCleanupsAtTrace = source.SuccessfulDisposeCount;
            Interlocked.Increment(ref releaseCalls);
        });
        await WaitAsync(session.DisposeAsync());
        var first = StartDisposal(observedLease);
        var joined = Task.CompletedTask;
        var failure = new IOException("observed lease cleanup failed");
        using var cancellation = new CancellationTokenSource();
        try
        {
            await WaitAsync(failedAttempt.Entered);
            joined = StartDisposal(observedLease);
            Assert.False(first.IsCompleted);
            Assert.False(joined.IsCompleted);
            Assert.Equal(1, source.DisposeCount);
            Assert.Equal(0, releaseCalls);
        }
        finally
        {
            if (cancelCleanup)
            {
                await cancellation.CancelAsync();
                failedAttempt.Cancel(cancellation.Token);
            }
            else
            {
                failedAttempt.Fail(failure);
            }
        }

        foreach (var operation in new[] { first, joined })
        {
            var observed = await Record.ExceptionAsync(() => WaitAsync(operation));
            if (cancelCleanup)
            {
                Assert.NotNull(observed);
                Assert.Contains(Flatten(observed), error =>
                    error is OperationCanceledException canceled && canceled.CancellationToken == cancellation.Token);
            }
            else
            {
                AssertContainsFailures(observed, failure);
            }
        }

        var retry = StartDisposal(observedLease);
        var joinedRetry = Task.CompletedTask;
        try
        {
            await WaitAsync(retryAttempt.Entered);
            joinedRetry = StartDisposal(observedLease);
            Assert.False(retry.IsCompleted);
            Assert.False(joinedRetry.IsCompleted);
            Assert.Equal(2, source.DisposeCount);
            Assert.Equal(0, releaseCalls);
        }
        finally
        {
            retryAttempt.Complete();
        }

        await WaitAsync(Task.WhenAll(retry, joinedRetry));
        await WaitAsync(observedLease.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(2, source.DisposeCount);
        Assert.Equal(1, source.SuccessfulDisposeCount);
        Assert.Equal(1, acquisitionCalls);
        Assert.Equal(1, releaseCalls);
        Assert.Equal(1, successfulCleanupsAtTrace);
    }

    /// <summary>Verifies that a failing release observation reports once without repeating successful cleanup or tracing.</summary>
    [Fact]
    public async Task ObservedLeaseDoesNotRepeatCleanupOrTraceAfterTraceFailure()
    {
        var source = new BrowserSessionRetirementTestSource("observed");
        var session = new BrowserSession();
        await WaitAsync(session.ReplaceAsync(source, TestContext.Current.CancellationToken));
        var traceFailure = new InvalidOperationException("release trace failed");
        var releaseCalls = 0;
        var successfulCleanupsAtTrace = -1;
        var observedLease = new ObservedBrowserLease(session.AcquireCurrent()!, (name, _) =>
        {
            if (name != "native-source-released")
            {
                return;
            }

            successfulCleanupsAtTrace = source.SuccessfulDisposeCount;
            Interlocked.Increment(ref releaseCalls);
            throw traceFailure;
        });
        await WaitAsync(session.DisposeAsync());

        AssertContainsFailures(await Record.ExceptionAsync(() => WaitAsync(observedLease.DisposeAsync())),
            traceFailure);
        Assert.Equal(1, source.DisposeCount);
        Assert.Equal(1, successfulCleanupsAtTrace);
        await WaitAsync(observedLease.DisposeAsync());
        await WaitAsync(observedLease.DisposeAsync());
        await WaitAsync(session.DisposeAsync());
        Assert.Equal(1, source.DisposeCount);
        Assert.Equal(1, source.SuccessfulDisposeCount);
        Assert.Equal(1, releaseCalls);
    }

    /// <summary>Creates a cleanup attempt that fails immediately when the real source is disposed.</summary>
    /// <param name="failure">The original exception returned by the attempt.</param>
    /// <returns>A completed, failed cleanup gate.</returns>
    private static BrowserSessionRetirementTestAttempt FailedAttempt(Exception failure)
    {
        var attempt = new BrowserSessionRetirementTestAttempt();
        attempt.Fail(failure);
        return attempt;
    }

    /// <summary>Checks original error identity while allowing retirement to aggregate independent failures.</summary>
    /// <param name="observed">The exception returned by retirement.</param>
    /// <param name="expected">The failures that must remain observable.</param>
    private static void AssertContainsFailures(Exception? observed, params Exception[] expected)
    {
        Assert.NotNull(observed);
        var failures = Flatten(observed);
        foreach (var failure in expected)
        {
            Assert.Contains(failures, error => ReferenceEquals(error, failure));
        }
    }

    /// <summary>Exposes independent failures without requiring a particular aggregate nesting shape.</summary>
    /// <param name="failure">A direct or aggregated retirement failure.</param>
    /// <returns>The original exceptions reported by retirement.</returns>
    private static ReadOnlyCollection<Exception> Flatten(Exception failure)
    {
        return failure is AggregateException aggregate
            ? aggregate.Flatten().InnerExceptions
            : new ReadOnlyCollection<Exception>([failure]);
    }

    /// <summary>Invokes a fresh disposal operation and converts only that invocation's value task once.</summary>
    /// <param name="owner">The session or lease whose concurrent or repeated disposal is being exercised.</param>
    /// <returns>The task for this distinct disposal invocation.</returns>
    private static Task StartDisposal(IAsyncDisposable owner)
    {
        var disposal = owner.DisposeAsync();
        return disposal.AsTask();
    }

    /// <summary>Bounds each asynchronous assertion by the test timeout and runner cancellation.</summary>
    /// <param name="operation">The public browser operation or fixture gate.</param>
    /// <returns>The bounded operation.</returns>
    private static Task WaitAsync(Task operation)
    {
        return operation.WaitAsync(Timeout, TestContext.Current.CancellationToken);
    }

    /// <summary>Converts each value task once before applying the test's bounded wait.</summary>
    /// <param name="operation">The public browser operation.</param>
    /// <returns>The bounded operation.</returns>
    private static Task WaitAsync(ValueTask operation)
    {
        return WaitAsync(operation.AsTask());
    }
}
