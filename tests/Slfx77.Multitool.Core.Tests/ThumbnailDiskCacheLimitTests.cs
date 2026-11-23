using Slfx77.Multitool.Core.Caching;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ThumbnailCacheLimitFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Verifies the recorded limit: its compatibility with strict earlier builds, lowering, raising, Off, and the
///     read-side adoption of a limit, an Off or a canceled clear written by another instance.
/// </summary>
public sealed class ThumbnailDiskCacheLimitTests
{
    private const long SmallBytes = 1024 + 16 * 1000;

    /// <summary>
    ///     A folder at the default keeps opening in the strict constructor every earlier build uses; another limit does
    ///     not.
    /// </summary>
    [Fact]
    public void DefaultRecordStaysCompatibleAndOtherLimitsAreAdoptedOnlyByOpen()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        Assert.NotNull(ThumbnailDiskCache.Open(folder.Root, Token));
        var defaults = Record(ThumbnailDiskCache.DefaultMaximumBytes, ThumbnailDiskCache.DefaultMaximumEntries);
        Assert.Equal(defaults, ReadRecord(folder.Root));
        Assert.NotNull(new ThumbnailDiskCache(folder.Root, cancellationToken: Token));
        ThumbnailDiskCache.ApplyLimit(folder.Root, ThumbnailCacheLimit.Default, null, Token);
        Assert.Equal(defaults, ReadRecord(folder.Root));
        Assert.NotNull(new ThumbnailDiskCache(folder.Root, cancellationToken: Token));

        ThumbnailDiskCache.ApplyLimit(folder.Root, ThumbnailCacheLimit.FromSteps(64), null, Token);
        Assert.Equal(Record(1024L * 1024 * 1024, 32768), ReadRecord(folder.Root));
        Assert.Throws<InvalidDataException>(() => new ThumbnailDiskCache(folder.Root, cancellationToken: Token));
        var adopted = Assert.IsType<ThumbnailDiskCache>(ThumbnailDiskCache.Open(folder.Root, Token));
        Assert.Equal(1024L * 1024 * 1024, adopted.MaximumBytes);
        Assert.Equal(32768, adopted.MaximumEntries);
    }

    /// <summary>
    ///     Off is recorded as zero bytes and entries; nothing opens, and strict builds refuse the folder without
    ///     corrupting it.
    /// </summary>
    [Fact]
    public void OffIsRecordedAsZeroAndNoInstanceOpens()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        ThumbnailDiskCache.ApplyLimit(folder.Root, ThumbnailCacheLimit.Off, null, Token);
        Assert.Equal(Record(0, 0), ReadRecord(folder.Root));
        Assert.Null(ThumbnailDiskCache.Open(folder.Root, Token));
        Assert.Throws<InvalidDataException>(() => new ThumbnailDiskCache(folder.Root, cancellationToken: Token));
        Assert.Equal(Record(0, 0), ReadRecord(folder.Root));
    }

    /// <summary>A record declaring another shard count is refused rather than adopted.</summary>
    [Fact]
    public void AnotherShardLayoutIsRefused()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        File.WriteAllBytes(Path.Combine(folder.Root, ".configuration"),
            Record(ThumbnailDiskCache.DefaultMaximumBytes, ThumbnailDiskCache.DefaultMaximumEntries, 8));
        Assert.Throws<InvalidDataException>(() => ThumbnailDiskCache.Open(folder.Root, Token));
    }

    /// <summary>Lowering removes the entries used longest ago, by recorded use time, and reports exact progress.</summary>
    /// <remarks>Near misses: store order would keep keys[2], and keeping the newest file name is unrelated to use.</remarks>
    [Fact]
    public void LoweringRemovesTheEntriesUsedLongestAgo()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root, SmallBytes, 64, Token);
        var keys = KeysInShard(0, 3, "lower");
        foreach (var key in keys)
        {
            Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(key, ThumbnailCacheTestDirectory.Image(4), Token));
        }

        var now = DateTime.UtcNow;
        File.SetLastWriteTimeUtc(folder.Entry(keys[0]), now.AddDays(-3));
        File.SetLastWriteTimeUtc(folder.Entry(keys[1]), now.AddDays(-1));
        File.SetLastWriteTimeUtc(folder.Entry(keys[2]), now.AddDays(-2));
        var progress = new ThumbnailCacheTestProgress();

        ThumbnailDiskCache.ApplyLimit(folder.Root, SmallBytes, 16, progress, Token);

        Assert.Equal(new[] { new ThumbnailCacheProgress(1, 2), new ThumbnailCacheProgress(2, 2) }, progress.Reports);
        Assert.Equal(Path.GetFileName(folder.Entry(keys[1])),
            Path.GetFileName(Assert.Single(EntryFiles(folder.Root, 0))));
        Assert.Null(cache.TryRead(keys[0], Token));
        Assert.Equal(16, cache.MaximumEntries);
        Assert.NotNull(cache.TryRead(keys[1], Token));
        Assert.Null(cache.TryRead(keys[2], Token));
    }

    /// <summary>Raising removes nothing and takes effect at once for an instance opened at the old limit.</summary>
    [Fact]
    public void RaisingRemovesNothingAndTakesEffectAtOnce()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root, SmallBytes, 32, Token);
        var keys = KeysInShard(4, 3, "raise");
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(keys[0], ThumbnailCacheTestDirectory.Image(1), Token));
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(keys[1], ThumbnailCacheTestDirectory.Image(2), Token));
        Assert.Equal(ThumbnailStoreOutcome.Full, cache.Store(keys[2], ThumbnailCacheTestDirectory.Image(3), Token));
        var progress = new ThumbnailCacheTestProgress();

        ThumbnailDiskCache.ApplyLimit(folder.Root, SmallBytes, 64, progress, Token);

        Assert.Empty(progress.Reports);
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(keys[2], ThumbnailCacheTestDirectory.Image(3), Token));
        Assert.All(keys, key => Assert.NotNull(cache.TryRead(key, Token)));
    }

    /// <summary>
    ///     A lowering canceled before it reaches a shard is finished by another instance's next read there, from its
    ///     current catalog and without a rescan, so that instance never serves above the new limit.
    /// </summary>
    /// <remarks>Near miss: adopting the limit only on a rescan would serve shard1[0], whose shard the change never reached.</remarks>
    [Fact]
    public void CanceledLoweringIsFinishedByAnotherInstancesNextRead()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var writer = new ThumbnailDiskCache(folder.Root, SmallBytes, 32, Token);
        var reader = new ThumbnailDiskCache(folder.Root, SmallBytes, 32, Token);
        var shard0 = KeysInShard(0, 2, "cancel0");
        var shard1 = KeysInShard(1, 2, "cancel1");
        foreach (var key in shard0.Concat(shard1))
        {
            Assert.Equal(ThumbnailStoreOutcome.Stored, writer.Store(key, ThumbnailCacheTestDirectory.Image(6), Token));
        }

        foreach (var key in shard0.Concat(shard1))
        {
            Assert.NotNull(reader.TryRead(key, Token));
        }

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var progress = new ThumbnailCacheTestProgress(1, cancellation);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            ThumbnailDiskCache.ApplyLimit(folder.Root, SmallBytes, 16, progress, cancellation.Token));

        Assert.Equal(Record(SmallBytes, 16), ReadRecord(folder.Root));
        Assert.Single(EntryFiles(folder.Root, 0));
        Assert.Equal(2, EntryFiles(folder.Root, 1).Length);
        var scans = reader.RecoveryScans;
        Assert.Null(reader.TryRead(shard1[0], Token));
        Assert.NotNull(reader.TryRead(shard1[1], Token));
        Assert.Single(EntryFiles(folder.Root, 1));
        Assert.Equal(scans, reader.RecoveryScans);
    }

    /// <summary>A store adopts a limit lowered elsewhere and refuses instead of filling to the stale quota.</summary>
    /// <remarks>Near miss: the stale two-per-shard quota would have stored keys[1].</remarks>
    [Fact]
    public void StoreAdoptsALimitLoweredElsewhere()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root, SmallBytes, 32, Token);
        var keys = KeysInShard(2, 2, "adopt");
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(keys[0], ThumbnailCacheTestDirectory.Image(1), Token));

        ThumbnailDiskCache.ApplyLimit(folder.Root, SmallBytes, 16, null, Token);

        Assert.Equal(ThumbnailStoreOutcome.Full, cache.Store(keys[1], ThumbnailCacheTestDirectory.Image(2), Token));
        Assert.Equal(16, cache.MaximumEntries);
        Assert.Single(EntryFiles(folder.Root, 2));
    }

    /// <summary>
    ///     After Off is recorded, an instance opened earlier serves nothing, stores nothing and touches nothing, even
    ///     though the canceled removal left entry files behind; turning it on again then starts empty.
    /// </summary>
    /// <remarks>Near miss: an instance trusting its current catalog would serve keys5[0], whose file is still on disk.</remarks>
    [Fact]
    public void OffIsHonoredAfterACanceledRemovalAndOnAgainStartsEmpty()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root, cancellationToken: Token);
        var keys0 = KeysInShard(0, 2, "off0");
        var keys5 = KeysInShard(5, 1, "off5");
        foreach (var key in keys0.Concat(keys5))
        {
            Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(key, ThumbnailCacheTestDirectory.Image(8), Token));
        }

        Assert.NotNull(cache.TryRead(keys5[0], Token));
        var entry = folder.Entry(keys5[0]);
        var state = Path.Combine(Path.GetDirectoryName(entry)!, ".state");
        var pixels = File.ReadAllBytes(entry);
        var stamped = File.GetLastWriteTimeUtc(entry);
        var marker = File.ReadAllBytes(state);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        Assert.ThrowsAny<OperationCanceledException>(() => ThumbnailDiskCache.ApplyLimit(folder.Root,
            ThumbnailCacheLimit.Off, new ThumbnailCacheTestProgress(1, cancellation), cancellation.Token));

        Assert.Equal(Record(0, 0), ReadRecord(folder.Root));
        Assert.Null(cache.TryRead(keys5[0], Token));
        Assert.True(cache.IsOff);
        Assert.Equal(ThumbnailStoreOutcome.Off,
            cache.Store(KeysInShard(9, 1, "off9")[0], ThumbnailCacheTestDirectory.Image(9), Token));
        Assert.Equal(pixels, File.ReadAllBytes(entry));
        Assert.Equal(stamped, File.GetLastWriteTimeUtc(entry));
        Assert.Equal(marker, File.ReadAllBytes(state));
        Assert.False(Directory.Exists(Path.Combine(folder.Root, "09")));
        Assert.Null(ThumbnailDiskCache.Open(folder.Root, Token));

        ThumbnailDiskCache.ApplyLimit(folder.Root, ThumbnailCacheLimit.Default, null, Token);

        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
        Assert.Null(cache.TryRead(keys5[0], Token));
        Assert.False(cache.IsOff);
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(keys5[0], ThumbnailCacheTestDirectory.Image(8), Token));
    }

    /// <summary>A clear canceled inside a shard invalidates another instance's catalog for that shard only.</summary>
    /// <remarks>Near miss: a clear that deleted files without marking the shard would leave the reader counting three.</remarks>
    [Fact]
    public void CanceledClearInvalidatesAnotherInstancesCatalog()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var writer = new ThumbnailDiskCache(folder.Root, cancellationToken: Token);
        var reader = new ThumbnailDiskCache(folder.Root, cancellationToken: Token);
        var keys0 = KeysInShard(0, 2, "clear0");
        var keys1 = KeysInShard(1, 1, "clear1");
        foreach (var key in keys0.Concat(keys1))
        {
            Assert.Equal(ThumbnailStoreOutcome.Stored, writer.Store(key, ThumbnailCacheTestDirectory.Image(3), Token));
        }

        foreach (var key in keys0.Concat(keys1))
        {
            Assert.NotNull(reader.TryRead(key, Token));
        }

        Assert.Equal(3, reader.MeasureUsage(Token).PictureCount);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            writer.Clear(new ThumbnailCacheTestProgress(1, cancellation), cancellation.Token));

        var remaining = Directory.GetFiles(folder.Root, "*.thumb", SearchOption.AllDirectories);
        Assert.Equal(2, remaining.Length);
        var usage = reader.MeasureUsage(Token);
        Assert.Equal(remaining.Length, usage.PictureCount);
        Assert.Equal(remaining.Sum(path => new FileInfo(path).Length), usage.PictureBytes);
        Assert.Single(keys0, key => reader.TryRead(key, Token) is not null);
        Assert.NotNull(reader.TryRead(keys1[0], Token));
    }

    /// <summary>A hit records use at most once a day: repeated hits write nothing, an old entry's hit writes its time.</summary>
    /// <remarks>Near miss: the former per-hit recency rewrote the state marker on every read.</remarks>
    [Fact]
    public void HitsWithinADayWriteNoRecency()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root, cancellationToken: Token);
        var key = ThumbnailCacheTestDirectory.Key("recency");
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(key, ThumbnailCacheTestDirectory.Image(2), Token));
        var entry = folder.Entry(key);
        var state = Path.Combine(Path.GetDirectoryName(entry)!, ".state");
        var stamped = File.GetLastWriteTimeUtc(entry);
        var marker = File.ReadAllBytes(state);
        Assert.NotNull(cache.TryRead(key, Token));
        Assert.NotNull(cache.TryRead(key, Token));
        Assert.Equal(stamped, File.GetLastWriteTimeUtc(entry));
        Assert.Equal(marker, File.ReadAllBytes(state));

        File.SetLastWriteTimeUtc(entry, DateTime.UtcNow.AddDays(-2));
        var fresh = new ThumbnailDiskCache(folder.Root, cancellationToken: Token);
        Assert.NotNull(fresh.TryRead(key, Token));
        Assert.InRange(File.GetLastWriteTimeUtc(entry), DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(1));
    }

    /// <summary>Usage equals the saved files and reports Nearly full and Full by part.</summary>
    [Fact]
    public void UsageCountsTheFilesAndReportsFullParts()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root, SmallBytes, 32, Token);
        var first = KeysInShard(3, 2, "usage");
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(first[0], ThumbnailCacheTestDirectory.Image(1), Token));
        var usage = cache.MeasureUsage(Token);
        Assert.Equal((1L, 84L, 0, ThumbnailCacheState.Ready),
            (usage.PictureCount, usage.PictureBytes, usage.FullParts, usage.State));
        Assert.Equal(cache.StoragePath, usage.StoragePath);
        Assert.Equal((SmallBytes, 32), (usage.LimitBytes, usage.EntryBound));
        Assert.Equal(ThumbnailStoreOutcome.Stored, cache.Store(first[1], ThumbnailCacheTestDirectory.Image(1), Token));
        usage = cache.MeasureUsage(Token);
        Assert.Equal((1, ThumbnailCacheState.NearlyFull), (usage.FullParts, usage.State));
        for (var shard = 0; shard < 16; shard++)
        {
            if (shard == 3)
            {
                continue;
            }

            foreach (var key in KeysInShard(shard, 2, "fill"))
            {
                Assert.Equal(ThumbnailStoreOutcome.Stored,
                    cache.Store(key, ThumbnailCacheTestDirectory.Image(1), Token));
            }
        }

        usage = cache.MeasureUsage(Token);
        Assert.Equal((32L, 16, ThumbnailCacheState.Full), (usage.PictureCount, usage.FullParts, usage.State));
        Assert.Equal(
            Directory.GetFiles(folder.Root, "*.thumb", SearchOption.AllDirectories)
                .Sum(path => new FileInfo(path).Length),
            usage.PictureBytes);
    }
}
