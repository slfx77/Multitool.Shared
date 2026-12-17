using Slfx77.Multitool.Core.Caching;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ThumbnailCacheLimitFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies the application owner's limit, Off, clear, usage, companions, retry and in-process sharing.</summary>
public sealed class ApplicationThumbnailCacheLimitTests
{
    /// <summary>Two owners of one folder in one process share one opened cache, so neither rescans after the other's writes.</summary>
    /// <remarks>Near miss: separate instances would count each other's store as a foreign mutation and rescan.</remarks>
    [Fact]
    public void OwnersOfOneFolderShareOneOpenedCache()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var first = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        var second = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        var cache = Assert.IsType<ThumbnailDiskCache>(first.TryOpen(Token));
        Assert.Same(cache, second.TryOpen(Token));
        var keys = KeysInShard(7, 2, "shared");
        Assert.True(cache.TryStore(keys[0], ThumbnailCacheTestDirectory.Image(1), Token));
        var scans = cache.RecoveryScans;
        Assert.True(second.TryOpen(Token)!.TryStore(keys[1], ThumbnailCacheTestDirectory.Image(2), Token));
        Assert.NotNull(cache.TryRead(keys[1], Token));
        Assert.Equal(scans, cache.RecoveryScans);
    }

    /// <summary>
    ///     Off makes TryOpen return null for every producer, a cache handed out earlier serves nothing, and a limit set
    ///     through another owner turns the same instance back on.
    /// </summary>
    [Fact]
    public void OffStopsEveryProducerAndAnotherOwnerTurnsItBackOn()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("NeversoftMultitool", folder.Root);
        var published = Assert.IsType<ThumbnailDiskCache>(owner.TryOpen(Token));
        var key = ThumbnailCacheTestDirectory.Key("producer");
        Assert.True(published.TryStore(key, ThumbnailCacheTestDirectory.Image(5), Token));

        var off = owner.ApplyLimit(ThumbnailCacheLimit.Off, null, Token);

        Assert.True(off.Succeeded);
        Assert.Null(owner.TryOpen(Token));
        Assert.Null(published.TryRead(key, Token));
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
        Assert.Equal(ThumbnailCacheState.Off, owner.MeasureUsage(Token).State);
        Assert.Null(new ApplicationThumbnailCache("NeversoftMultitool", folder.Root).TryOpen(Token));

        Assert.True(new ApplicationThumbnailCache("NeversoftMultitool", folder.Root)
            .ApplyLimit(ThumbnailCacheLimit.Default, null, Token).Succeeded);

        Assert.Same(published, owner.TryOpen(Token));
        Assert.Null(published.TryRead(key, Token));
        Assert.True(published.TryStore(key, ThumbnailCacheTestDirectory.Image(5), Token));
    }

    /// <summary>An unopened second owner can turn off an already-published cache before its next read or store.</summary>
    /// <remarks>The changing owner has no published cache to refresh, as with a setting written by another process.</remarks>
    [Fact]
    public void AnotherOwnersOffIsObservedByTheNextTryOpen()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        var published = Assert.IsType<ThumbnailDiskCache>(owner.TryOpen(Token));
        var settings = new ApplicationThumbnailCache("AweMultitool", folder.Root);

        Assert.True(settings.ApplyLimit(ThumbnailCacheLimit.Off, null, Token).Succeeded);
        Assert.Null(owner.TryOpen(Token));
        Assert.True(published.IsOff);

        Assert.True(settings.ApplyLimit(ThumbnailCacheLimit.Default, null, Token).Succeeded);
        Assert.Same(published, owner.TryOpen(Token));
        Assert.False(published.IsOff);
    }

    /// <summary>A retained open failure is retried by a limit change and by Clear, the user's two storage actions.</summary>
    /// <param name="clear">Whether to retry through Clear instead of a limit change.</param>
    /// <remarks>Near miss: TryOpen alone keeps the failure (the earlier contract, still pinned elsewhere).</remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UserActionsRetryARetainedOpenFailure(bool clear)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var blocked = Path.Combine(folder.Root, "blocked");
        File.WriteAllText(blocked, "blocks the cache folder");
        var owner = new ApplicationThumbnailCache("AweMultitool", Path.Combine(blocked, "cache"));
        Assert.Null(owner.TryOpen(Token));
        File.Delete(blocked);
        Assert.Null(owner.TryOpen(Token));

        var result = clear ? owner.Clear(null, Token) : owner.ApplyLimit(ThumbnailCacheLimit.Default, null, Token);

        Assert.True(result.Succeeded);
        Assert.Null(owner.LastError);
        Assert.NotNull(owner.TryOpen(Token));
    }

    /// <summary>An unreadable record is Unavailable until Clear removes the entries and writes the default record.</summary>
    [Fact]
    public void ClearRepairsAnUnreadableRecord()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("before-damage");
        Assert.True(new ThumbnailDiskCache(folder.Root, cancellationToken: Token)
            .TryStore(key, ThumbnailCacheTestDirectory.Image(3), Token));
        File.WriteAllBytes(Path.Combine(folder.Root, ".configuration"), new byte[28]);
        var owner = new ApplicationThumbnailCache("OregonTrailViewer", folder.Root);
        Assert.Null(owner.TryOpen(Token));
        var usage = owner.MeasureUsage(Token);
        Assert.Equal(ThumbnailCacheState.Unavailable, usage.State);
        Assert.Equal(1, usage.PictureCount);

        var result = owner.Clear(null, Token);

        Assert.True(result.Succeeded);
        Assert.Equal(Record(ThumbnailDiskCache.DefaultMaximumBytes, ThumbnailDiskCache.DefaultMaximumEntries),
            ReadRecord(folder.Root));
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
        Assert.NotNull(owner.TryOpen(Token));
    }

    /// <summary>
    ///     Companions are cleared by Clear and by Off, not by another limit, and a failing one never hides the pixel
    ///     result.
    /// </summary>
    [Fact]
    public void CompanionsFollowClearAndOffAndReportFailuresSeparately()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("BethesdaMultitool", folder.Root);
        var failing = new RecordingCompanion(new IOException("manifest locked"));
        var working = new RecordingCompanion(null);
        owner.AddCompanion(failing);
        owner.AddCompanion(working);
        owner.AddCompanion(working);

        var cleared = owner.Clear(null, Token);
        Assert.True(cleared.Succeeded);
        Assert.Equal("manifest locked", cleared.CompanionError);
        Assert.Equal((1, 1), (failing.Calls, working.Calls));

        Assert.True(owner.ApplyLimit(ThumbnailCacheLimit.FromSteps(64), null, Token).Succeeded);
        Assert.Equal((1, 1), (failing.Calls, working.Calls));

        var off = owner.ApplyLimit(ThumbnailCacheLimit.Off, null, Token);
        Assert.True(off.Succeeded);
        Assert.Equal("manifest locked", off.CompanionError);
        Assert.Equal((2, 2), (failing.Calls, working.Calls));
    }

    /// <summary>Measuring a folder that does not exist yet reports the default limit and creates nothing.</summary>
    [Fact]
    public void MeasuringAMissingFolderCreatesNothing()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "not-yet");
        var owner = new ApplicationThumbnailCache("AweMultitool", path);
        Assert.Equal(path, owner.TryGetStoragePath());
        var usage = owner.MeasureUsage(Token);
        Assert.Equal((ThumbnailCacheState.Ready, ThumbnailDiskCache.DefaultMaximumBytes, 0L),
            (usage.State, usage.LimitBytes, usage.PictureCount));
        Assert.Equal(path, usage.StoragePath);
        Assert.False(Directory.Exists(path));
    }

    /// <summary>Counts clears and optionally fails, as an application store written after its pixels would.</summary>
    /// <param name="failure">The failure to throw, or null to succeed.</param>
    private sealed class RecordingCompanion(Exception? failure) : IThumbnailCacheCompanion
    {
        /// <summary>The number of clear requests.</summary>
        public int Calls { get; private set; }

        /// <summary>Counts the request, then throws the configured failure.</summary>
        public bool Clear(CancellationToken cancellationToken)
        {
            Calls++;
            if (failure is not null)
            {
                throw failure;
            }

            return true;
        }
    }
}
