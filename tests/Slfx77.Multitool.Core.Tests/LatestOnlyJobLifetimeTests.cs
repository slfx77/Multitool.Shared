using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Concurrency;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded latest-only preparation and complete asynchronous retirement across replacement and reentrancy.</summary>
public sealed class LatestOnlyJobLifetimeTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     One worker bounds pixel-producing preparation while obsolete queued requests retire without entering their
    ///     factory.
    /// </summary>
    [Fact]
    public async Task SinglePreparationSlotSkipsSupersededQueuedRequest()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new ConcurrentQueue<string>();
        var applied = new ConcurrentQueue<int>();
        var old = job.RunOnContextAsync(async _ =>
        {
            calls.Enqueue("old-start");
            try
            {
                return await release.Task.WaitAsync(token);
            }
            finally
            {
                calls.Enqueue("old-end");
            }
        }, applied.Enqueue, token);
        var skipped = job.RunOnContextAsync(_ =>
        {
            calls.Enqueue("skipped");
            return Task.FromResult(2);
        }, applied.Enqueue, token);
        var current = job.RunOnContextAsync(_ =>
        {
            calls.Enqueue("current");
            return Task.FromResult(3);
        }, applied.Enqueue, token);
        try
        {
            await skipped.WaitAsync(Deadline, token);
            Assert.Equal("old-start", Assert.Single(calls));
            Assert.False(old.IsCompleted);
            Assert.False(current.IsCompleted);
            release.SetResult(1);
            await Task.WhenAll(old, current).WaitAsync(Deadline, token);
            Assert.Collection(calls, value => Assert.Equal("old-start", value),
                value => Assert.Equal("old-end", value), value => Assert.Equal("current", value));
            Assert.Equal(3, Assert.Single(applied));
        }
        finally
        {
            release.TrySetResult(1);
            await Task.WhenAll(old, skipped, current).WaitAsync(Deadline, CancellationToken.None);
        }
    }

    /// <summary>Default context preparation starts inline, overlaps after cancellation and remains owned through shutdown.</summary>
    [Fact]
    public async Task ShutdownDrainsCanceledPredecessorAndRestartedContextPreparation()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob();
        var releaseOld = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseNew = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = Environment.CurrentManagedThreadId;
        var context = SynchronizationContext.Current;
        var oldStarted = false;
        var newStarted = false;
        var applied = new ConcurrentQueue<int>();
        var old = job.RunOnContextAsync(_ =>
        {
            Assert.Equal(thread, Environment.CurrentManagedThreadId);
            Assert.Same(context, SynchronizationContext.Current);
            oldStarted = true;
            return releaseOld.Task;
        }, applied.Enqueue, token);
        Assert.True(oldStarted);
        job.Cancel();
        var current = job.RunOnContextAsync(_ =>
        {
            Assert.Equal(thread, Environment.CurrentManagedThreadId);
            Assert.Same(context, SynchronizationContext.Current);
            newStarted = true;
            return releaseNew.Task;
        }, applied.Enqueue, token);
        try
        {
            Assert.True(newStarted);
            var retirement = job.DisposeAsync().AsTask();
            Assert.False(retirement.IsCompleted);
            releaseNew.SetResult(2);
            await current.WaitAsync(Deadline, token);
            Assert.False(retirement.IsCompleted);
            Assert.False(old.IsCompleted);
            releaseOld.SetException(new IOException("The canceled predecessor finished with a decode failure."));
            await Task.WhenAll(old, retirement).WaitAsync(Deadline, token);
            Assert.Empty(applied);
            await job.DisposeAsync();
        }
        finally
        {
            releaseOld.TrySetResult(1);
            releaseNew.TrySetResult(2);
            await Task.WhenAll(old, current).WaitAsync(Deadline, CancellationToken.None);
        }
    }

    /// <summary>
    ///     Both disposal entry points prevent context and worker factories from starting, without changing the legacy
    ///     silent-rejection contract.
    /// </summary>
    /// <param name="synchronousFirst">Whether synchronous disposal closes admission before asynchronous retirement.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetiredJobSilentlyRejectsNewContextAndWorkerRequests(bool synchronousFirst)
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        if (synchronousFirst)
        {
            job.Dispose();
        }

        await job.DisposeAsync();
        var entered = 0;
        var published = 0;
        await job.RunOnContextAsync(_ =>
        {
            Interlocked.Increment(ref entered);
            return Task.FromResult(1);
        }, _ => Interlocked.Increment(ref published), token).WaitAsync(Deadline, token);
        await job.RunAsync(_ => Interlocked.Increment(ref entered),
            _ => Interlocked.Increment(ref published), token).WaitAsync(Deadline, token);
        Assert.Equal(0, Volatile.Read(ref entered));
        Assert.Equal(0, Volatile.Read(ref published));
    }

    /// <summary>Concurrent shutdown calls cancel a queued factory and both await the admitted cancellation-ignoring worker.</summary>
    [Fact]
    public async Task ConcurrentShutdownDrainsRunningAndQueuedAdmissions()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstShutdownEntered = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondShutdownEntered = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queuedEntered = false;
        var applied = new ConcurrentQueue<int>();
        var old = job.RunOnContextAsync(_ => release.Task, applied.Enqueue, token);
        var queued = job.RunOnContextAsync(_ =>
        {
            queuedEntered = true;
            return Task.FromResult(2);
        }, applied.Enqueue, token);
        var first = Task.Run(() =>
        {
            var retirement = job.DisposeAsync().AsTask();
            firstShutdownEntered.SetResult(retirement);
            return retirement;
        }, token);
        var second = Task.Run(() =>
        {
            var retirement = job.DisposeAsync().AsTask();
            secondShutdownEntered.SetResult(retirement);
            return retirement;
        }, token);
        try
        {
            var firstRetirement = await firstShutdownEntered.Task.WaitAsync(Deadline, token);
            var secondRetirement = await secondShutdownEntered.Task.WaitAsync(Deadline, token);
            await queued.WaitAsync(Deadline, token);
            Assert.False(queuedEntered);
            Assert.False(firstRetirement.IsCompleted);
            Assert.False(secondRetirement.IsCompleted);
            release.SetResult(1);
            await Task.WhenAll(old, first, second).WaitAsync(Deadline, token);
            Assert.Empty(applied);
            await job.DisposeAsync();
        }
        finally
        {
            release.TrySetResult(1);
            await Task.WhenAll(old, queued, first, second).WaitAsync(Deadline, CancellationToken.None);
        }
    }

    /// <summary>
    ///     A predecessor callback may close the job while its replacement is being admitted; neither request escapes the
    ///     drain.
    /// </summary>
    [Fact]
    public async Task ReentrantShutdownDuringReplacementCancellationRetainsBothRequests()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        // Inline completion deliberately makes the predecessor retire inside its own cancellation callback.
        var release = new TaskCompletionSource<int>();
        var reentered = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = new ConcurrentQueue<int>();
        var old = Task.CompletedTask;
        var replacement = Task.CompletedTask;
        var oldCancellation = CancellationToken.None;
        var replacementEntered = false;
        var retirementPendingInsideAdmission = false;
        var context = SynchronizationContext.Current;
        try
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(null);
                old = job.RunOnContextAsync(current =>
                {
                    oldCancellation = current;
                    return release.Task;
                }, applied.Enqueue, token);
                using var registration = oldCancellation.Register(() =>
                {
                    release.SetResult(1);
                    Assert.True(old.IsCompleted);
                    var retirement = job.DisposeAsync().AsTask();
                    // Only the newly admitted replacement remains: it must already belong to this drain.
                    retirementPendingInsideAdmission = !retirement.IsCompleted;
                    reentered.SetResult(retirement);
                });
                replacement = job.RunOnContextAsync(_ =>
                {
                    replacementEntered = true;
                    return Task.FromResult(2);
                }, applied.Enqueue, token);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(context);
            }

            var retirement = await reentered.Task.WaitAsync(Deadline, token);
            Assert.True(retirementPendingInsideAdmission);
            Assert.False(replacementEntered);
            await Task.WhenAll(old, replacement, retirement).WaitAsync(Deadline, token);
            Assert.Empty(applied);
        }
        finally
        {
            release.TrySetResult(1);
            await Task.WhenAll(old, replacement).WaitAsync(Deadline, CancellationToken.None);
        }
    }

    /// <summary>A throwing cancellation callback is reported only after the active request has stopped and released its slot.</summary>
    [Fact]
    public async Task ShutdownCancellationFailureDoesNotSkipDrainage()
    {
        var token = TestContext.Current.CancellationToken;
        var job = new LatestOnlyJob(1);
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new IOException("Cancellation callback failed.");
        var applied = new ConcurrentQueue<int>();
        var run = job.RunOnContextAsync(async current =>
        {
            using var registration = current.Register(() => throw failure);
            return await release.Task.WaitAsync(token);
        }, applied.Enqueue, token);
        var retirement = job.DisposeAsync().AsTask();
        try
        {
            Assert.False(retirement.IsCompleted);
            Assert.False(run.IsCompleted);
            release.SetResult(1);
            await run.WaitAsync(Deadline, token);
            var observed = await Assert.ThrowsAsync<AggregateException>(() => retirement.WaitAsync(Deadline, token));
            Assert.Contains(failure, observed.Flatten().InnerExceptions);
            Assert.Empty(applied);
            var entered = false;
            await job.RunOnContextAsync(_ =>
            {
                entered = true;
                return Task.FromResult(2);
            }, applied.Enqueue, token).WaitAsync(Deadline, token);
            Assert.False(entered);
            var repeated = await Assert.ThrowsAsync<AggregateException>(() => job.DisposeAsync().AsTask());
            Assert.Same(observed, repeated);
        }
        finally
        {
            release.TrySetResult(1);
            await run.WaitAsync(Deadline, CancellationToken.None);
            _ = await Record.ExceptionAsync(() => retirement.WaitAsync(Deadline, CancellationToken.None));
        }
    }

    /// <summary>Current decode and publication failures reach their caller and return the bounded slot for later requests.</summary>
    [Fact]
    public async Task CurrentFailuresDoNotPoisonBoundedPreparation()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var decodeFailure = new InvalidDataException("Current decode failed.");
        var applyFailure = new IOException("Current publication failed.");
        var applied = new ConcurrentQueue<int>();
        var observedDecode = await Assert.ThrowsAsync<InvalidDataException>(() => job.RunOnContextAsync(
            _ => Task.FromException<int>(decodeFailure), applied.Enqueue, token));
        Assert.Same(decodeFailure, observedDecode);
        var observedApply = await Assert.ThrowsAsync<IOException>(() => job.RunOnContextAsync(
            _ => Task.FromResult(2), _ => throw applyFailure, token));
        Assert.Same(applyFailure, observedApply);
        await job.RunOnContextAsync(_ => Task.FromResult(3), applied.Enqueue, token).WaitAsync(Deadline, token);
        Assert.Equal(3, Assert.Single(applied));
    }
}
