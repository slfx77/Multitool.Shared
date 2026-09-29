using Slfx77.Multitool.Core.Caching;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source cancellation reaches cache initialization without disabling optional storage for other callers.</summary>
public sealed class ApplicationThumbnailCacheCancellationTests
{
    /// <summary>Checks canceled first use creates no storage and leaves the owner available for a later source.</summary>
    [Fact]
    public void PreCanceledOpenDoesNotInitializeOrPoisonOwner()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "deferred");
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", path);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() => owner.TryOpen(canceled.Token));

        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.False(Directory.Exists(path));
        Assert.Null(owner.LastError);
        Assert.NotNull(owner.TryOpen(TestContext.Current.CancellationToken));
    }

    /// <summary>Checks caller cancellation remains observable after another caller has initialized storage.</summary>
    [Fact]
    public void PreCanceledOpenDoesNotReturnPublishedInstance()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", folder.Root);
        var original = Assert.IsType<ThumbnailDiskCache>(owner.TryOpen());
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<OperationCanceledException>(() => owner.TryOpen(canceled.Token));

        Assert.Same(original, owner.TryOpen());
        Assert.Null(owner.LastError);
    }

    /// <summary>Checks canceling an initializer while its root lease is held allows the same owner to initialize later.</summary>
    [Fact]
    public async Task RootLeaseCancellationDoesNotPoisonOwner()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", folder.Root);
        using var held = HoldRootLease(folder.Root);
        await using var attempt = new ThumbnailCacheInitializationAttempt<ThumbnailDiskCache?>(
            owner.TryOpen, TestContext.Current.CancellationToken);
        Assert.True(attempt.WaitUntilBlocked());

        attempt.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => attempt.Completion);

        Assert.Equal(attempt.Token, error.CancellationToken);
        Assert.Null(owner.LastError);
        Assert.False(File.Exists(Path.Combine(folder.Root, ".configuration")));
        held.Dispose();
        var cache = Assert.IsType<ThumbnailDiskCache>(owner.TryOpen(TestContext.Current.CancellationToken));
        Assert.Equal(ThumbnailDiskCache.DefaultMaximumBytes, cache.MaximumBytes);
        Assert.Same(cache, owner.TryOpen());
    }

    /// <summary>Checks a waiting caller can cancel without canceling the producer already initializing the same owner.</summary>
    [Fact]
    public async Task CancelingWaiterDoesNotCancelActiveInitializer()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", folder.Root);
        using var held = HoldRootLease(folder.Root);
        await using var initializer = new ThumbnailCacheInitializationAttempt<ThumbnailDiskCache?>(
            owner.TryOpen, TestContext.Current.CancellationToken);
        Assert.True(initializer.WaitUntilBlocked());
        await using var waiter = new ThumbnailCacheInitializationAttempt<ThumbnailDiskCache?>(
            owner.TryOpen, TestContext.Current.CancellationToken);
        Assert.True(waiter.WaitUntilBlocked());

        waiter.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter.Completion);

        Assert.Equal(waiter.Token, error.CancellationToken);
        Assert.False(initializer.Completion.IsCompleted);
        Assert.Null(owner.LastError);
        held.Dispose();
        var cache = Assert.IsType<ThumbnailDiskCache>(await initializer.Completion);
        Assert.Same(cache, owner.TryOpen());
    }

    /// <summary>Checks an uncanceled waiter can initialize after the first producer cancels its own attempt.</summary>
    [Fact]
    public async Task WaitingProducerTakesOverCanceledInitialization()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", folder.Root);
        using var held = HoldRootLease(folder.Root);
        await using var initializer = new ThumbnailCacheInitializationAttempt<ThumbnailDiskCache?>(
            owner.TryOpen, TestContext.Current.CancellationToken);
        Assert.True(initializer.WaitUntilBlocked());
        await using var successor = new ThumbnailCacheInitializationAttempt<ThumbnailDiskCache?>(
            owner.TryOpen, TestContext.Current.CancellationToken);
        Assert.True(successor.WaitUntilBlocked());

        initializer.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => initializer.Completion);
        held.Dispose();

        var cache = Assert.IsType<ThumbnailDiskCache>(await successor.Completion);
        Assert.Same(cache, owner.TryOpen());
        Assert.Null(owner.LastError);
    }

    /// <summary>Checks Clear forwards cancellation into its first cache open while leaving future use available.</summary>
    [Fact]
    public async Task ClearCancelsDuringInitialization()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", folder.Root);
        using var held = HoldRootLease(folder.Root);
        await using var attempt = new ThumbnailCacheInitializationAttempt<bool>(owner.Clear,
            TestContext.Current.CancellationToken);
        Assert.True(attempt.WaitUntilBlocked());

        attempt.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => attempt.Completion);

        Assert.Null(owner.LastError);
        held.Dispose();
        Assert.True(owner.Clear(TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Checks real storage initialization failures remain retained even after the blocking filesystem state is
    ///     repaired.
    /// </summary>
    [Fact]
    public void StorageFailureRemainsRetainedAfterCancellationChange()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var blocked = Path.Combine(folder.Root, "blocked");
        File.WriteAllText(blocked, "preserved until fixture repair");
        var path = Path.Combine(blocked, "cache");
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", path);
        Assert.Null(owner.TryOpen(TestContext.Current.CancellationToken));
        var originalError = Assert.IsType<string>(owner.LastError);
        File.Delete(blocked);
        Directory.CreateDirectory(blocked);

        Assert.Null(owner.TryOpen(TestContext.Current.CancellationToken));
        Assert.Equal(originalError, owner.LastError);
        Assert.False(Directory.Exists(path));
        Assert.NotNull(new ApplicationThumbnailCache("NeversoftMultitool", path).TryOpen());
    }

    /// <summary>Holds the actual cache root lease to force initialization into production's cancelable admission wait.</summary>
    /// <param name="directory">The private test cache directory.</param>
    /// <returns>An exclusive handle released before a succeeding initialization is expected.</returns>
    private static FileStream HoldRootLease(string directory)
    {
        return new FileStream(Path.Combine(directory, ".lease"), FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None);
    }
}
