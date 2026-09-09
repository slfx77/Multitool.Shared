using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies bounded visible-work priority and source-safe cancellation and disposal.</summary>
public sealed class NewestFirstWorkerTests
{
    /// <summary>Keeps the newest two waiting tiles and processes them ahead of older visible work.</summary>
    [Fact]
    public async Task WaitingWorkIsBoundedAndNewestVisibleRequestsRunFirst()
    {
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var processed = new ConcurrentQueue<int>();
        var discarded = new ConcurrentQueue<int>();
        await using var worker = new NewestFirstWorker<int>((item, token) =>
        {
            if (item == 0) { entered.SetResult(); release.Wait(token); }
            processed.Enqueue(item);
            if (item == 2) finished.SetResult();
        }, capacity: 2, discarded.Enqueue);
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
        finally { release.Set(); }
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal([0, 3, 2], processed.ToArray());
    }

    /// <summary>Retains source access until an uncancellable decode finishes while rejecting further work.</summary>
    [Fact]
    public async Task ShutdownCancelsPendingWorkAndDrainsSourceAccessBeforeReturning()
    {
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var discarded = new ConcurrentQueue<int>();
        var sourceReads = 0;
        var worker = new NewestFirstWorker<int>((_, _) =>
        {
            entered.SetResult();
            release.Wait(TestContext.Current.CancellationToken);
            Interlocked.Increment(ref sourceReads);
        }, discard: discarded.Enqueue);
        worker.Enqueue(1);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        worker.Enqueue(2);
        var token = worker.CancellationToken;
        var shutdown = worker.DisposeAsync().AsTask();
        try
        {
            Assert.True(token.IsCancellationRequested);
            Assert.False(shutdown.IsCompleted);
            Assert.False(worker.Enqueue(3));
            Assert.Equal(0, Volatile.Read(ref sourceReads));
        }
        finally { release.Set(); }
        await shutdown.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(1, sourceReads);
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
            if (item == 1) throw new InvalidDataException("decode");
            finished.SetResult();
        }, discard: _ => { failed.SetResult(); throw new InvalidOperationException("reset"); });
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
        var worker = new NewestFirstWorker<int>((_, _) => { });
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
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new NewestFirstWorker<int>((_, _) => { });
        using var registration = worker.CancellationToken.Register(() =>
        {
            entered.SetResult();
            release.Wait(TestContext.Current.CancellationToken);
        });
        var cancel = Task.Run(worker.Cancel, TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var dispose = worker.DisposeAsync().AsTask();
        try { Assert.False(dispose.IsCompleted); }
        finally { release.Set(); }
        await Task.WhenAll(cancel, dispose).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(worker.CancellationToken.IsCancellationRequested);
    }
}
