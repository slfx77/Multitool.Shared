using Slfx77.Multitool.Core.Playback;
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
        await using var jobs = new OwnedPreparation<TestOwnedResource>();
        var returned = new TaskCompletionSource<TestOwnedResource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new TestOwnedResource(() => Task.FromException(new IOException("delete failed")));
        var pending = jobs.RunAsync(_ => returned.Task, _ => { }, TestContext.Current.CancellationToken);
        jobs.Cancel();
        returned.SetResult(owner);
        var failure = await Assert.ThrowsAsync<IOException>(() => pending);
        Assert.Equal("delete failed", failure.Message);
        Assert.Equal(1, owner.DisposeCount);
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
