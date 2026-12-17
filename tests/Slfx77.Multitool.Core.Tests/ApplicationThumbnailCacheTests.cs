using Slfx77.Multitool.Core.Caching;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies the shared optional storage owner independently of any game or UI framework.</summary>
public sealed class ApplicationThumbnailCacheTests
{
    /// <summary>Constructing an owner does not access storage, and first use retains the default common budget.</summary>
    [Fact]
    public void StorageIsLazyAndUsesTheSharedApplicationBudget()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "deferred");
        var owner = new ApplicationThumbnailCache("AweMultitool", path);
        Assert.False(Directory.Exists(path));
        Assert.Equal("AweMultitool", owner.ApplicationId);
        var cache = Assert.IsType<ThumbnailDiskCache>(owner.TryOpen());
        Assert.Same(cache, owner.TryOpen());
        Assert.Equal(ThumbnailDiskCache.DefaultMaximumBytes, cache.MaximumBytes);
        Assert.Equal(ThumbnailDiskCache.DefaultMaximumEntries, cache.MaximumEntries);
        Assert.Null(owner.LastError);
    }

    /// <summary>Machine identifiers cannot escape their directory, alias dot paths or use reserved devices.</summary>
    /// <param name="applicationId">An unsafe or invalid identity.</param>
    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("../outside")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("C:")]
    [InlineData("with space")]
    [InlineData("app.")]
    [InlineData("-app")]
    [InlineData("CON")]
    [InlineData("com1")]
    [InlineData("LPT9")]
    public void UnsafeApplicationIdentitiesAreRejected(string applicationId)
    {
        Assert.Throws<ArgumentException>(() => new ApplicationThumbnailCache(applicationId));
    }

    /// <summary>The application component cannot grow without bound, while safe punctuation remains available.</summary>
    [Fact]
    public void ApplicationIdentityLengthIsBounded()
    {
        Assert.NotNull(new ApplicationThumbnailCache(new string('a', 64)));
        Assert.Throws<ArgumentException>(() => new ApplicationThumbnailCache(new string('a', 65)));
        Assert.NotNull(new ApplicationThumbnailCache("Multitool_1-dev"));
    }

    /// <summary>An unusable cache location cannot prevent processing or overwrite the blocking file.</summary>
    [Fact]
    public void UnavailableStorageRemainsOptional()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var blocked = Path.Combine(folder.Root, "blocked");
        File.WriteAllText(blocked, "retained");
        var owner = new ApplicationThumbnailCache("AweMultitool", Path.Combine(blocked, "cache"));
        Assert.Null(owner.TryOpen());
        Assert.NotNull(owner.LastError);
        Assert.False(owner.Clear(TestContext.Current.CancellationToken));
        Assert.Equal("retained", File.ReadAllText(blocked));
    }

    /// <summary>Canceling before clear does not initialize optional storage.</summary>
    [Fact]
    public void CanceledClearDoesNotOpenTheCache()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "deferred");
        var owner = new ApplicationThumbnailCache("AweMultitool", path);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => owner.Clear(cancellation.Token));
        Assert.False(Directory.Exists(path));
    }

    /// <summary>Clear removes persistent entries without invalidating previously returned caller-owned pixels.</summary>
    [Fact]
    public void ClearingDoesNotRetireCallerPixels()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        var cache = Assert.IsType<ThumbnailDiskCache>(owner.TryOpen());
        var key = ThumbnailCacheTestDirectory.Key("retained-artwork");
        Assert.True(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(47), TestContext.Current.CancellationToken));
        var pixels = cache.TryRead(key, TestContext.Current.CancellationToken)!;
        Assert.True(owner.Clear(TestContext.Current.CancellationToken));
        Assert.Null(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.All(pixels.Pixels.ToArray(), value => Assert.Equal((byte)47, value));
    }

    /// <summary>Concurrent producers receive one initialized shared cache instance from the same owner.</summary>
    [Fact]
    public async Task ConcurrentProducersShareOneCacheOwner()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(owner.TryOpen)));
        var cache = Assert.IsType<ThumbnailDiskCache>(results[0]);
        Assert.All(results, result => Assert.Same(cache, result));
    }
}
