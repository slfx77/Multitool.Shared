using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies bounded visible-work priority and source-safe cancellation and disposal.</summary>
public sealed class NewestFirstWorkerTests
{
    /// <summary>Suspended production keeps its lane busy while a separate lane can make progress.</summary>
    [Fact]
    public async Task AsyncProductionHoldsItsLaneUntilTheSourceFinishes()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var otherLaneFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var discarded = new ConcurrentQueue<int>();
        var completed = new ConcurrentQueue<int>();
        var testToken = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds(10);
        await using var worker = NewestFirstWorker<int>.CreateAsync(async (item, _) =>
        {
            if (item == 1)
            {
                entered.SetResult();
                await release.Task.WaitAsync(testToken);
            }

            completed.Enqueue(item);
        }, discard: discarded.Enqueue);
        await using var otherLane = NewestFirstWorker<int>.CreateAsync((_, _) =>
        {
            otherLaneFinished.SetResult();
            return ValueTask.CompletedTask;
        });

        Task shutdown;
        try
        {
            Assert.True(worker.Enqueue(1));
            await entered.Task.WaitAsync(timeout, testToken);
            Assert.True(worker.Enqueue(2));
            Assert.True(otherLane.Enqueue(3));
            await otherLaneFinished.Task.WaitAsync(timeout, testToken);
            Assert.Equal(1, worker.InFlight);
            Assert.Equal(1, worker.PendingCount);
            Assert.Empty(completed);
            shutdown = worker.DisposeAsync().AsTask();
            Assert.True(worker.CancellationToken.IsCancellationRequested);
            Assert.False(shutdown.IsCompleted);
            Assert.False(worker.Enqueue(4));
        }
        finally
        {
            release.TrySetResult();
        }

        await shutdown.WaitAsync(timeout, testToken);
        Assert.Equal([1], completed.ToArray());
        Assert.Equal([2], discarded.ToArray());
        Assert.Equal(0, worker.InFlight);
    }

    /// <summary>Rejects self-disposal even when the producer has suspended and resumed.</summary>
    [Fact]
    public async Task AsyncProducerCannotDisposeItsOwnWorkerAfterAwaiting()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var outcome = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var testToken = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds(10);
        NewestFirstWorker<int>? worker = null;
        worker = NewestFirstWorker<int>.CreateAsync(async (_, _) =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(testToken);
            outcome.SetResult(await Record.ExceptionAsync(() => worker!.DisposeAsync().AsTask()));
        });

        try
        {
            Assert.True(worker.Enqueue(1));
            await entered.Task.WaitAsync(timeout, testToken);
            release.SetResult();
            Assert.IsType<InvalidOperationException>(await outcome.Task.WaitAsync(timeout, testToken));
        }
        finally
        {
            release.TrySetResult();
            await worker.DisposeAsync().AsTask().WaitAsync(timeout, testToken);
        }
    }

    /// <summary>Keeps the newest two waiting tiles and processes them ahead of older visible work.</summary>
    [Fact]
    public async Task WaitingWorkIsBoundedAndNewestVisibleRequestsRunFirst()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var processed = new ConcurrentQueue<int>();
        var discarded = new ConcurrentQueue<int>();
        await using var worker = new NewestFirstWorker<int>((item, token) =>
        {
            if (item == 0)
            {
                entered.SetResult();
                release.Task.WaitAsync(token).GetAwaiter().GetResult();
            }

            processed.Enqueue(item);
            if (item == 2)
            {
                finished.SetResult();
            }
        }, 2, discarded.Enqueue);
        Assert.True(worker.Enqueue(0));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        try
        {
            worker.Enqueue(1);
            worker.Enqueue(2);
            worker.Enqueue(3);
            Assert.Equal(2, worker.PendingCount);
            Assert.Equal([1], discarded.ToArray());
        }
        finally
        {
            release.TrySetResult();
        }

        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal([0, 3, 2], processed.ToArray());
    }

    /// <summary>Retains source access until an uncancellable decode finishes while rejecting further work.</summary>
    [Fact]
    public async Task ShutdownCancelsPendingWorkAndDrainsSourceAccessBeforeReturning()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var discarded = new ConcurrentQueue<int>();
        var sourceReads = new ConcurrentQueue<int>();
        await using var worker = new NewestFirstWorker<int>((_, _) =>
        {
            entered.SetResult();
            release.Task.WaitAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            sourceReads.Enqueue(1);
        }, discard: discarded.Enqueue);
        Task shutdown;
        try
        {
            worker.Enqueue(1);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            worker.Enqueue(2);
            var token = worker.CancellationToken;
            shutdown = worker.DisposeAsync().AsTask();
            Assert.True(token.IsCancellationRequested);
            Assert.False(shutdown.IsCompleted);
            Assert.False(worker.Enqueue(3));
            Assert.Empty(sourceReads);
        }
        finally
        {
            // Release the deliberately uncancellable callback even when an assertion or start wait fails.
            release.TrySetResult();
        }

        await shutdown.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Single(sourceReads);
        Assert.Equal([2], discarded.ToArray());
        Assert.True(worker.CancellationToken.IsCancellationRequested);
        worker.Dispose();
        await worker.DisposeAsync();
    }

    /// <summary>Isolates both decoder and reset failures so a later valid tile can still load.</summary>
    [Fact]
    public async Task DecodeAndResetFaultsDoNotAbandonLaterRequests()
    {
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var worker = new NewestFirstWorker<int>((item, _) =>
        {
            if (item == 1)
            {
                throw new InvalidDataException("decode");
            }

            finished.SetResult();
        }, discard: _ =>
        {
            failed.SetResult();
            throw new InvalidOperationException("reset");
        });
        worker.Enqueue(1);
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        worker.Enqueue(2);
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(2, worker.Failures);
        Assert.Equal("reset", worker.LastError);
    }

    /// <summary>Reports a cancellation callback failure without leaking the worker or its synchronization objects.</summary>
    [Fact]
    public async Task ThrowingCancellationCallbackDoesNotPreventDrainOrRepeatedDisposal()
    {
        await using var worker = new NewestFirstWorker<int>((_, _) => { });
        using var registration = worker.CancellationToken.Register(() => throw new InvalidOperationException("cancel"));
        await worker.DisposeAsync();
        Assert.Equal(1, worker.Failures);
        Assert.Contains("cancel", worker.LastError, StringComparison.Ordinal);
        worker.Dispose();
        Assert.False(worker.Enqueue(1));
    }

    /// <summary>Prevents a second disposer from releasing cancellation state while the first callback still uses it.</summary>
    [Fact]
    public async Task ConcurrentDisposalWaitsForCancellationCallbacksToReleaseTheirResources()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var worker = new NewestFirstWorker<int>((_, _) => { });
        using var registration = worker.CancellationToken.Register(() =>
        {
            entered.SetResult();
            release.Task.WaitAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        });
        var cancel = Task.Run(worker.Cancel, TestContext.Current.CancellationToken);
        Task dispose;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            dispose = worker.DisposeAsync().AsTask();
            Assert.False(dispose.IsCompleted);
        }
        finally
        {
            release.TrySetResult();
        }

        await Task.WhenAll(cancel, dispose).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(worker.CancellationToken.IsCancellationRequested);
    }
}
