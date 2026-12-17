using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Concurrency;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks reusable cancellation drains, captured admission boundaries, and cancellation-callback reentrancy.</summary>
public sealed class LatestOnlyJobDrainTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>A drain retains superseded work while leaving requests admitted after its snapshot independently usable.</summary>
    /// <param name="cancelFirst">Whether an earlier cancellation has already removed the current publication owner.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DrainWaitsForSupersededWorkButNotNewerRequests(bool cancelFirst)
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob();
        var releaseOld = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCurrent = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseNew = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = new ConcurrentQueue<int>();
        var old = job.RunOnContextAsync(_ => releaseOld.Task, applied.Enqueue, token);
        var current = job.RunOnContextAsync(_ => releaseCurrent.Task, applied.Enqueue, token);
        var newer = Task.CompletedTask;
        try
        {
            if (cancelFirst)
            {
                job.Cancel();
            }

            var drain = job.CancelAndDrainAsync();
            Assert.False(drain.IsCompleted);
            releaseCurrent.SetResult(2);
            await current.WaitAsync(Deadline, token);
            Assert.False(drain.IsCompleted);
            Assert.False(old.IsCompleted);

            var newerToken = CancellationToken.None;
            newer = job.RunOnContextAsync(cancellation =>
            {
                newerToken = cancellation;
                return releaseNew.Task;
            }, applied.Enqueue, token);
            releaseOld.SetException(new IOException("The superseded decoder failed while retiring."));
            await Task.WhenAll(old, drain).WaitAsync(Deadline, token);
            Assert.False(newer.IsCompleted);
            Assert.False(newerToken.IsCancellationRequested);
            Assert.Empty(applied);
            releaseNew.SetResult(3);
            await newer.WaitAsync(Deadline, token);
            Assert.Equal(3, Assert.Single(applied));
        }
        finally
        {
            releaseOld.TrySetResult(1);
            releaseCurrent.TrySetResult(2);
            releaseNew.TrySetResult(3);
            await Task.WhenAll(old, current, newer).WaitAsync(Deadline, CancellationToken.None);
        }
    }

    /// <summary>Canceling the queued current request drains its running predecessor and preserves the same worker slot.</summary>
    [Fact]
    public async Task DrainSkipsQueuedPreparationAndPreservesBoundedAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = new ConcurrentQueue<int>();
        var queuedEntered = false;
        var old = job.RunOnContextAsync(_ => release.Task, applied.Enqueue, token);
        var queued = job.RunOnContextAsync(_ =>
        {
            queuedEntered = true;
            return Task.FromResult(2);
        }, applied.Enqueue, token);
        try
        {
            var drain = job.CancelAndDrainAsync();
            await queued.WaitAsync(Deadline, token);
            Assert.False(queuedEntered);
            Assert.False(drain.IsCompleted);
            release.SetResult(1);
            await Task.WhenAll(old, drain).WaitAsync(Deadline, token);
            Assert.Empty(applied);
            await job.RunOnContextAsync(_ => Task.FromResult(3), applied.Enqueue, token).WaitAsync(Deadline, token);
            Assert.Equal(3, Assert.Single(applied));
        }
        finally
        {
            release.TrySetResult(1);
            await Task.WhenAll(old, queued).WaitAsync(Deadline, CancellationToken.None);
        }
    }

    /// <summary>Callbacks can reenter drainage, admit a new request and finish the old one without extending the first drain.</summary>
    [Fact]
    public async Task ReentrantCancellationPreservesNewAdmissionAndCapturedDrain()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        // Inline completion exercises retirement inside the cancellation callback while the admission lock is held.
        var releaseOld = new TaskCompletionSource<int>();
        var releaseNew = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var newStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = new ConcurrentQueue<int>();
        var old = Task.CompletedTask;
        var newer = Task.CompletedTask;
        var nestedDrain = Task.CompletedTask;
        var drain = Task.CompletedTask;
        var newCancellation = CancellationToken.None;
        var context = SynchronizationContext.Current;
        try
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(null);
                var oldCancellation = CancellationToken.None;
                old = job.RunOnContextAsync(cancellation =>
                {
                    oldCancellation = cancellation;
                    return releaseOld.Task;
                }, applied.Enqueue, token);
                using var registration = oldCancellation.Register(() =>
                {
                    nestedDrain = job.CancelAndDrainAsync();
                    newer = job.RunOnContextAsync(cancellation =>
                    {
                        newCancellation = cancellation;
                        newStarted.SetResult();
                        return releaseNew.Task;
                    }, applied.Enqueue, token);
                    releaseOld.SetResult(1);
                    Assert.True(old.IsCompleted);
                });
                drain = job.CancelAndDrainAsync();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(context);
            }

            await Task.WhenAll(old, drain, nestedDrain, newStarted.Task).WaitAsync(Deadline, token);
            Assert.False(newer.IsCompleted);
            Assert.False(newCancellation.IsCancellationRequested);
            Assert.Empty(applied);
            releaseNew.SetResult(2);
            await newer.WaitAsync(Deadline, token);
            Assert.Equal(2, Assert.Single(applied));
        }
        finally
        {
            releaseOld.TrySetResult(1);
            releaseNew.TrySetResult(2);
            await Task.WhenAll(old, newer).WaitAsync(Deadline, CancellationToken.None);
        }
    }

    /// <summary>Callback failures are delayed until captured work retires and do not close future admission.</summary>
    [Fact]
    public async Task CancellationFailureIsReportedAfterDrainWithoutRetiringTheJob()
    {
        var token = TestContext.Current.CancellationToken;
        await using var job = new LatestOnlyJob(1);
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new IOException("Cancellation callback failed.");
        var applied = new ConcurrentQueue<int>();
        var run = job.RunOnContextAsync(async cancellation =>
        {
            using var registration = cancellation.Register(() => throw failure);
            return await release.Task.WaitAsync(token);
        }, applied.Enqueue, token);
        var drain = job.CancelAndDrainAsync();
        try
        {
            Assert.False(drain.IsCompleted);
            Assert.False(run.IsCompleted);
            release.SetResult(1);
            await run.WaitAsync(Deadline, token);
            var observed = await Assert.ThrowsAsync<AggregateException>(() => drain.WaitAsync(Deadline, token));
            Assert.Contains(failure, observed.Flatten().InnerExceptions);
            Assert.Empty(applied);
            await job.RunOnContextAsync(_ => Task.FromResult(2), applied.Enqueue, token).WaitAsync(Deadline, token);
            Assert.Equal(2, Assert.Single(applied));
            await job.CancelAndDrainAsync().WaitAsync(Deadline, token);
        }
        finally
        {
            release.TrySetResult(1);
            await run.WaitAsync(Deadline, CancellationToken.None);
            _ = await Record.ExceptionAsync(() => drain.WaitAsync(Deadline, CancellationToken.None));
        }
    }
}
