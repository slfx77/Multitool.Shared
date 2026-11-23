using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises preparation-to-view ownership transfer using the actual bounded thumbnail loader.</summary>
public sealed class ThumbnailPreparationOwnershipTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>A canceled factory's late loader is never adopted, and its input survives until its worker exits.</summary>
    [Fact]
    public async Task CanceledLatePreparationDrainsWorkerBeforeReleasingInput()
    {
        using var dispatcher = new DispatcherQueue();
        using var releaseWorker = new ManualResetEventSlim();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var returned =
            new TaskCompletionSource<ThumbnailLoader<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var input = new ThumbnailOwnershipTestResource();
        await using var preparation = new OwnedPreparation<ThumbnailLoader<int>>();
        var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, inputOwner: input);
        loader.BeginSession((_, _, token) =>
        {
            using var registration = token.Register(() => canceled.TrySetResult());
            entered.TrySetResult();
            if (!releaseWorker.Wait(WaitLimit, CancellationToken.None))
            {
                throw new TimeoutException("The late preparation's worker was not released.");
            }

            return null;
        }, TestContext.Current.CancellationToken);
        loader.Request(Item());
        var adopted = false;
        var pending = preparation.RunAsync(_ => returned.Task, _ => adopted = true, source.Token);
        try
        {
            await entered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            source.Cancel();
            returned.TrySetResult(loader);
            await canceled.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            Assert.False(adopted);
            Assert.False(pending.IsCompleted);
            Assert.Equal(0, input.Calls);

            releaseWorker.Set();
            Assert.False(await pending.WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
            Assert.False(adopted);
            Assert.Equal(1, input.Calls);
        }
        finally
        {
            source.Cancel();
            returned.TrySetResult(loader);
            releaseWorker.Set();
            await pending.WaitAsync(WaitLimit, CancellationToken.None);
            await loader.DisposeAsync().AsTask().WaitAsync(WaitLimit, CancellationToken.None);
        }
    }

    /// <summary>Failed adoption reports its original error only after requested work and asynchronous input cleanup finish.</summary>
    [Fact]
    public async Task AdoptionFailureWaitsForWorkerAndInputCleanup()
    {
        using var dispatcher = new DispatcherQueue();
        using var entered = new ManualResetEventSlim();
        using var releaseWorker = new ManualResetEventSlim();
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inputStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseInput = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inputCompleted = false;
        var input = new ThumbnailOwnershipTestResource(async () =>
        {
            inputStarted.TrySetResult();
            await releaseInput.Task.ConfigureAwait(false);
            inputCompleted = true;
        });
        await using var preparation = new OwnedPreparation<ThumbnailLoader<int>>();
        var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, inputOwner: input);
        loader.BeginSession((_, _, token) =>
        {
            using var registration = token.Register(() => canceled.TrySetResult());
            entered.Set();
            if (!releaseWorker.Wait(WaitLimit, CancellationToken.None))
            {
                throw new TimeoutException("The failed adoption's worker was not released.");
            }

            return null;
        }, TestContext.Current.CancellationToken);
        var expected = new InvalidOperationException("The view could not attach its prepared thumbnails.");
        var pending = preparation.RunAsync(_ => Task.FromResult(loader), result =>
        {
            result.Request(Item());
            if (!entered.Wait(WaitLimit, TestContext.Current.CancellationToken))
            {
                throw new TimeoutException("The thumbnail request did not start during adoption.");
            }

            throw expected;
        }, TestContext.Current.CancellationToken);
        try
        {
            await canceled.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            Assert.False(pending.IsCompleted);
            Assert.Equal(0, input.Calls);

            releaseWorker.Set();
            await inputStarted.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            Assert.False(pending.IsCompleted);
            Assert.False(inputCompleted);
            Assert.Equal(1, input.Calls);

            releaseInput.TrySetResult();
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                pending.WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
            Assert.Same(expected, failure);
            Assert.True(inputCompleted);
            Assert.Equal(1, input.Calls);
        }
        finally
        {
            releaseWorker.Set();
            releaseInput.TrySetResult();
            try
            {
                await pending.WaitAsync(WaitLimit, CancellationToken.None);
            }
            catch (InvalidOperationException error) when (ReferenceEquals(error, expected))
            {
            }

            await loader.DisposeAsync().AsTask().WaitAsync(WaitLimit, CancellationToken.None);
        }
    }

    /// <summary>Successful adoption leaves the live loader with its view after preparation shutdown, until view disposal.</summary>
    [Fact]
    public async Task SuccessfulAdoptionSurvivesPreparationDisposal()
    {
        using var dispatcher = new DispatcherQueue();
        var input = new ThumbnailOwnershipTestResource();
        await using var preparation = new OwnedPreparation<ThumbnailLoader<int>>();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, inputOwner: input);
        var decoded = 0;
        loader.BeginSession((_, _, _) =>
        {
            Interlocked.Increment(ref decoded);
            return null;
        }, TestContext.Current.CancellationToken);
        ThumbnailLoader<int>? viewLoader = null;

        Assert.True(await preparation.RunAsync(_ => Task.FromResult(loader), result => viewLoader = result,
            TestContext.Current.CancellationToken).WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
        await preparation.DisposeAsync().AsTask().WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        Assert.Same(loader, viewLoader);
        Assert.NotNull(viewLoader);
        Assert.Equal(0, input.Calls);

        viewLoader.Request(Item());
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, decoded);
        Assert.Equal(0, input.Calls);
        await viewLoader.DisposeAsync().AsTask().WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        await preparation.DisposeAsync();
        await viewLoader.DisposeAsync();
        Assert.Equal(1, input.Calls);
    }

    /// <summary>Creates a realized tile whose request must traverse the production loader's worker.</summary>
    /// <returns>A visible source occurrence without existing artwork.</returns>
    private static ThumbnailCacheTestItem Item()
    {
        return new ThumbnailCacheTestItem { Reference = 1, DisplayName = "prepared input", IsRealized = true };
    }
}
