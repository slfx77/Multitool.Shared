using Slfx77.Multitool.Core.Caching;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies cache identity, negative results, eviction order, and simultaneous memory-pressure trimming.</summary>
public sealed class BoundedLruCacheTests
{
    /// <summary>Remembers missing previews without exempting them from entry and byte budgets.</summary>
    [Fact]
    public void NegativeResultsAreCachedAndCountTowardBothLimits()
    {
        var cache = new BoundedLruCache<string, byte[]?>(2, 10, payload => payload?.LongLength ?? 0);
        Assert.False(cache.TryGet("missing", out _));
        cache.Set("missing", null);
        Assert.True(cache.TryGet("missing", out var value));
        Assert.Null(value);
        Assert.Equal(new CacheStatistics(1, 1, 1, 1, 0), cache.Statistics);
        cache.Set("another", null);
        cache.Set("latest", null);
        Assert.False(cache.Contains("missing"));
        Assert.Equal(2, cache.Statistics.Count);
    }

    /// <summary>Preserves the recently viewed tile and exposes released bytes when memory pressure trims the cache.</summary>
    [Fact]
    public void BytePressureEvictsTheLeastRecentlyViewedEntry()
    {
        var cache = new BoundedLruCache<string, byte[]>(10, 8, value => value.LongLength);
        cache.Set("old", new byte[3]);
        cache.Set("viewed", new byte[3]);
        Assert.True(cache.TryGet("old", out _));
        cache.Set("new", new byte[3]);
        Assert.True(cache.Contains("old"));
        Assert.False(cache.Contains("viewed"));
        Assert.Equal(6, cache.Statistics.Bytes);
        Assert.Equal(3, cache.TrimToBytes(3));
        Assert.True(cache.Contains("new"));
        cache.Clear();
        Assert.Equal(0, cache.Statistics.Bytes);
        Assert.Equal(0, cache.Statistics.Count);
        Assert.Equal(3, cache.Statistics.Evictions);
    }

    /// <summary>Invalidates an older payload even when its replacement cannot fit within the cache budget.</summary>
    [Fact]
    public void OversizedReplacementCannotReturnTheStaleFormerValue()
    {
        var cache = new BoundedLruCache<string, byte[]>(10, 8, value => value.LongLength);
        cache.Set("changing", new byte[3]);
        Assert.False(cache.Set("changing", new byte[9]));
        Assert.False(cache.Contains("changing"));
        Assert.Equal(0, cache.Statistics.Bytes);
    }

    /// <summary>Keeps entry and byte accounting consistent while independent readers, writers, and trimmers run.</summary>
    [Fact]
    public async Task ConcurrentUseAndTrimmingPreserveBounds()
    {
        var cache = new BoundedLruCache<int, byte[]>(12, 32, value => value.LongLength);
        await Task.WhenAll(Enumerable.Range(0, 4).Select(worker => Task.Run(() =>
        {
            for (var index = 0; index < 200; index++)
            {
                var key = worker * 200 + index;
                cache.Set(key, new byte[4]);
                cache.TryGet(key, out _);
                if (index % 7 == 0)
                {
                    cache.TrimToBytes(16);
                }
            }
        }, TestContext.Current.CancellationToken)));
        Assert.InRange(cache.Statistics.Count, 0, 8);
        Assert.InRange(cache.Statistics.Bytes, 0, 32);
        Assert.Equal(cache.Statistics.Count * 4, cache.Statistics.Bytes);
    }
}
