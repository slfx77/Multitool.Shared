using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks shared immutable-input ownership through decoder replacement, final drain, retries and concurrent
///     release.
/// </summary>
public sealed class MediaInputOwnerLeaseTests
{
    /// <summary>The original no-lease path still snapshots and disposes prerequisites once in their supplied order.</summary>
    [Fact]
    public async Task RootWithoutLeasesRetainsOrderedSnapshotBehavior()
    {
        var history = new List<string>();
        var file = new MediaInputLeaseTestResource("file", history);
        var source = new MediaInputLeaseTestResource("source", history);
        IAsyncDisposable[] prerequisites = [file, source];
        var owner = new MediaInputOwner(prerequisites);
        prerequisites[0] = source;
        await owner.DisposeAsync();
        await owner.DisposeAsync();
        Assert.Equal(["file", "source"], history);
        Assert.Equal(1, file.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Throws<ObjectDisposedException>(() => owner.AcquireLease());
    }

    /// <summary>Root release completes promptly while two decoder leases keep the original prepared input alive.</summary>
    [Fact]
    public async Task RootReleaseWaitsForNeitherLeaseButLastLeaseRetiresInput()
    {
        var history = new List<string>();
        var file = new MediaInputLeaseTestResource("file", history);
        var owner = new MediaInputOwner(file);
        var native = owner.AcquireLease();
        var replacement = owner.AcquireLease();
        var rootRelease = owner.DisposeAsync();
        Assert.True(rootRelease.IsCompletedSuccessfully);
        await rootRelease;
        Assert.Equal(0, file.Calls);
        Assert.Throws<ObjectDisposedException>(() => owner.AcquireLease());
        await native.DisposeAsync();
        await native.DisposeAsync();
        await owner.DisposeAsync();
        Assert.Equal(0, file.Calls);
        await replacement.DisposeAsync();
        await replacement.DisposeAsync();
        await native.DisposeAsync();
        await owner.DisposeAsync();
        Assert.Equal(1, file.Calls);
    }

    /// <summary>Releasing leases before the root does not retire input still owned by the active root.</summary>
    [Fact]
    public async Task RootRemainsAnOwnerAfterEveryExistingLeaseReleases()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        var owner = new MediaInputOwner(source);
        var first = owner.AcquireLease();
        await first.DisposeAsync();
        var second = owner.AcquireLease();
        await second.DisposeAsync();
        Assert.Empty(history);
        await owner.DisposeAsync();
        Assert.Equal(1, source.Calls);
        await first.DisposeAsync();
        await second.DisposeAsync();
        Assert.Equal(1, source.Calls);
    }

    /// <summary>The source snapshot cannot retire until the last decoder lease's prepared-file drain actually finishes.</summary>
    [Fact]
    public async Task LastLeaseWaitsForDrainBeforeReleasingLaterPrerequisites()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var history = new List<string>();
        var file = new MediaInputLeaseTestResource("file", history, _ =>
        {
            started.SetResult();
            return new ValueTask(drain.Task);
        });
        var source = new MediaInputLeaseTestResource("source", history);
        var owner = new MediaInputOwner(file, source);
        var lease = owner.AcquireLease();
        await owner.DisposeAsync();
        var retirement = lease.DisposeAsync().AsTask();
        try
        {
            await started.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(retirement.IsCompleted);
            Assert.Equal(1, file.Calls);
            Assert.Equal(0, source.Calls);
            var rootRelease = owner.DisposeAsync();
            Assert.True(rootRelease.IsCompletedSuccessfully);
            await rootRelease;
        }
        finally
        {
            drain.TrySetResult();
        }

        await retirement.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["file", "source"], history);
    }

    /// <summary>
    ///     Failed final lease retirement preserves the failed prerequisite and later source while previously released
    ///     references stay inert.
    /// </summary>
    [Fact]
    public async Task FinalLeaseRetriesOnlyUnfinishedPrerequisites()
    {
        var history = new List<string>();
        var expected = new IOException("Decoder still owns the prepared file.");
        var decoder = new MediaInputLeaseTestResource("decoder", history);
        var file = new MediaInputLeaseTestResource("file", history,
            attempt => attempt == 1 ? ValueTask.FromException(expected) : ValueTask.CompletedTask);
        var source = new MediaInputLeaseTestResource("source", history);
        var owner = new MediaInputOwner(decoder, file, source);
        var first = owner.AcquireLease();
        var last = owner.AcquireLease();
        await owner.DisposeAsync();
        await first.DisposeAsync();
        Assert.Same(expected, await Assert.ThrowsAsync<IOException>(() => last.DisposeAsync().AsTask()));
        Assert.Equal(["decoder", "file"], history);
        await owner.DisposeAsync();
        await first.DisposeAsync();
        Assert.Equal(1, file.Calls);
        Assert.Equal(0, source.Calls);
        Assert.Throws<ObjectDisposedException>(() => owner.AcquireLease());
        await last.DisposeAsync();
        Assert.Equal(["decoder", "file", "file", "source"], history);
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(2, file.Calls);
        Assert.Equal(1, source.Calls);
    }

    /// <summary>The original root-owned no-lease path remains retryable after a prerequisite failure.</summary>
    [Fact]
    public async Task RootRetirementFailureStillSupportsRetry()
    {
        var history = new List<string>();
        var file = new MediaInputLeaseTestResource("file", history,
            attempt => attempt == 1 ? ValueTask.FromException(new IOException("retry")) : ValueTask.CompletedTask);
        var source = new MediaInputLeaseTestResource("source", history);
        var owner = new MediaInputOwner(file, source);
        await Assert.ThrowsAsync<IOException>(() => owner.DisposeAsync().AsTask());
        Assert.Equal(0, source.Calls);
        await owner.DisposeAsync();
        Assert.Equal(["file", "file", "source"], history);
    }

    /// <summary>Canceled final disposal retains its prerequisite and allows a later explicit retry on the same lease.</summary>
    [Fact]
    public async Task CanceledFinalLeaseRetirementRemainsRetryable()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var history = new List<string>();
        var file = new MediaInputLeaseTestResource("file", history,
            attempt => attempt == 1 ? ValueTask.FromCanceled(canceled.Token) : ValueTask.CompletedTask);
        var owner = new MediaInputOwner(file);
        var lease = owner.AcquireLease();
        await owner.DisposeAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lease.DisposeAsync().AsTask());
        Assert.Equal(canceled.Token, error.CancellationToken);
        await lease.DisposeAsync();
        Assert.Equal(2, file.Calls);
    }

    /// <summary>Concurrent release calls on the final lease share one pending attempt and never decrement its reference twice.</summary>
    [Fact]
    public async Task RepeatedFinalLeaseReleaseSharesTheActualDrain()
    {
        var drain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var history = new List<string>();
        var file = new MediaInputLeaseTestResource("file", history, _ => new ValueTask(drain.Task));
        var owner = new MediaInputOwner(file);
        var lease = owner.AcquireLease();
        await owner.DisposeAsync();
        var retirement = lease.DisposeAsync().AsTask();
        try
        {
            for (var count = 0; count < 16; count++)
            {
                Assert.Same(retirement, lease.DisposeAsync().AsTask());
            }
        }
        finally
        {
            drain.TrySetResult();
        }

        await retirement.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, file.Calls);
        await lease.DisposeAsync();
        Assert.Equal(1, file.Calls);
    }

    /// <summary>
    ///     Root retirement and acquisition share one boundary: either a live lease retains input or acquisition fails
    ///     before release.
    /// </summary>
    [Fact]
    public async Task AcquireRacingRootDisposalCannotReturnAnUnretainedLease()
    {
        for (var iteration = 0; iteration < 32; iteration++)
        {
            var history = new List<string>();
            var file = new MediaInputLeaseTestResource("file", history);
            var owner = new MediaInputOwner(file);
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var acquire = Task.Run(async () =>
            {
                await start.Task.WaitAsync(TestContext.Current.CancellationToken);
                try
                {
                    return owner.AcquireLease();
                }
                catch (ObjectDisposedException)
                {
                    return null;
                }
            }, TestContext.Current.CancellationToken);
            var retire = Task.Run(async () =>
            {
                await start.Task.WaitAsync(TestContext.Current.CancellationToken);
                await owner.DisposeAsync();
            }, TestContext.Current.CancellationToken);
            start.SetResult();
            await Task.WhenAll(acquire, retire).WaitAsync(TestContext.Current.CancellationToken);
            if (await acquire is { } lease)
            {
                Assert.Equal(0, file.Calls);
                await lease.DisposeAsync();
            }

            Assert.Equal(1, file.Calls);
            Assert.Throws<ObjectDisposedException>(() => owner.AcquireLease());
        }
    }
}
