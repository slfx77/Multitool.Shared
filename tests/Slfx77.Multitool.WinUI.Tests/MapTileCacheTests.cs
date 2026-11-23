// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Maps;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the map's tile cache: least recently used out by bytes, pins never evicted, a trim that keeps only the pins,
///     one content generation, and a byte count that is the sum of the entries.
/// </summary>
/// <remarks>
///     Handles are names; the release callback records each name once as it leaves the cache, which is how a GPU bitmap
///     would be disposed. Near misses: first-in first-out eviction would release the entry a lookup just used, and a
///     coverage test that reordered the cache would keep the entry it only looked at.
/// </remarks>
public sealed class MapTileCacheTests
{
    /// <summary>The handles "a" then "b", in release order.</summary>
    private static readonly string[] AThenB = ["a", "b"];

    /// <summary>Over its byte capacity the cache releases the least recently used entry, not the oldest one added.</summary>
    [Fact]
    public void EvictionIsByBytesLeastRecentlyUsedFirst()
    {
        var released = new List<string>();
        var cache = Create(10, released);
        cache.AddOwned(Key(0), "a", 4, false);
        cache.AddOwned(Key(1), "b", 4, false);
        Assert.True(cache.TryGet(Key(0), out var handle));
        Assert.Equal("a", handle);
        cache.AddOwned(Key(2), "c", 4, false);
        Assert.Equal("b", Assert.Single(released));
        Assert.True(cache.Contains(Key(0)));
        Assert.True(cache.Contains(Key(2)));
        Assert.Equal(8, cache.Bytes);
    }

    /// <summary>A coverage test does not change recency, so the entry it looked at still leaves first.</summary>
    [Fact]
    public void ContainsDoesNotChangeRecency()
    {
        var released = new List<string>();
        var cache = Create(10, released);
        cache.AddOwned(Key(0), "a", 4, false);
        cache.AddOwned(Key(1), "b", 4, false);
        Assert.True(cache.Contains(Key(0)));
        cache.AddOwned(Key(2), "c", 4, false);
        Assert.Equal("a", Assert.Single(released));
    }

    /// <summary>
    ///     Pins are never evicted, and neither is the entry just added: over the capacity, the oldest unpinned entry that
    ///     is not the newest leaves; lowering the capacity then releases every unpinned entry but keeps the pin.
    /// </summary>
    [Fact]
    public void PinsAndTheNewestEntryAreNeverEvicted()
    {
        var released = new List<string>();
        var cache = Create(4, released);
        cache.AddOwned(Key(0), "pin", 4, true);
        cache.AddOwned(Key(1), "a", 4, false);
        Assert.Empty(released);
        Assert.Equal(8, cache.Bytes);
        cache.AddOwned(Key(2), "b", 4, false);
        Assert.Equal("a", Assert.Single(released));
        Assert.True(cache.IsPinned(Key(0)));
        cache.CapacityBytes = 0;
        Assert.Equal(AThenB, released);
        Assert.Equal(4, cache.Bytes);
        Assert.Equal(4, cache.PinnedBytes);
        Assert.True(cache.Contains(Key(0)));
    }

    /// <summary>A trim releases every entry but the pins, empty entries included.</summary>
    [Fact]
    public void ATrimKeepsThePinsOnly()
    {
        var released = new List<string>();
        var cache = Create(100, released);
        cache.AddOwned(Key(0), "pin", 4, true);
        cache.AddOwned(Key(1), "a", 4, false);
        cache.AddOwned(Key(2), null, 0, false);
        cache.AddOwned(Key(3), "b", 4, false);
        cache.TrimToPins();
        Assert.Equal(AThenB, released);
        Assert.Equal(1, cache.Count);
        Assert.True(cache.Contains(Key(0)));
        Assert.Equal(4, cache.Bytes);
        Assert.Equal(cache.PinnedBytes, cache.Bytes);
    }

    /// <summary>The same generation keeps every entry; another one releases them all, the pins too.</summary>
    [Fact]
    public void AGenerationChangeDiscardsTheOldGeneration()
    {
        var released = new List<string>();
        var cache = Create(100, released);
        Assert.True(cache.SetGeneration(1));
        cache.AddOwned(Key(0), "pin", 4, true);
        cache.AddOwned(Key(1), "a", 4, false);
        Assert.False(cache.SetGeneration(1));
        Assert.Empty(released);
        Assert.True(cache.SetGeneration(2));
        Assert.Equal(2, released.Count);
        Assert.Contains("pin", released);
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.Bytes);
        Assert.Equal(0, cache.PinnedBytes);
        Assert.Equal(2, cache.Generation);
    }

    /// <summary>
    ///     Through additions, a replacement, an empty tile, a removal and an eviction, the byte count stays the sum of the
    ///     entries' bytes and the pinned count the sum of the pins'.
    /// </summary>
    [Fact]
    public void TheByteCountIsTheSumOfTheEntries()
    {
        var released = new List<string>();
        var cache = Create(20, released);
        var expected = new Dictionary<MapTileKey, (long Bytes, bool Pinned)>();

        // <summary>Adds or replaces a tile in the cache and records the same byte charge and pin flag in the expected-entry dictionary.</summary>
        // <param name="index">The index used to construct the fixture tile key.</param>
        // <param name="handle">The tile handle, or null for an empty-tile fixture.</param>
        // <param name="bytes">The byte charge supplied to both the cache and expected entry.</param>
        // <param name="pinned">Whether the inserted cache entry is pinned against budget eviction.</param>
        void Add(int index, string? handle, long bytes, bool pinned)
        {
            cache.AddOwned(Key(index), handle, bytes, pinned);
            expected[Key(index)] = (bytes, pinned);
        }

        Add(0, "pin", 3, true);
        Add(1, "a", 5, false);
        Add(2, null, 0, false);
        Add(3, "b", 7, false);
        Add(1, "a2", 2, false);
        Assert.Equal("a", Assert.Single(released));
        Assert.True(cache.Remove(Key(3)));
        expected.Remove(Key(3));
        Add(4, "c", 9, false);
        Add(5, "d", 9, false);
        foreach (var key in expected.Keys.Where(key => !cache.Contains(key)).ToArray())
        {
            expected.Remove(key);
        }

        Assert.Equal(expected.Count, cache.Count);
        Assert.Equal(expected.Values.Sum(static entry => entry.Bytes), cache.Bytes);
        Assert.Equal(expected.Values.Where(static entry => entry.Pinned).Sum(static entry => entry.Bytes),
            cache.PinnedBytes);
        Assert.True(cache.Bytes <= cache.CapacityBytes);
    }

    /// <summary>An empty tile is cached without a handle or bytes; an empty tile with bytes is refused.</summary>
    [Fact]
    public void AnEmptyTileIsCachedWithoutBytes()
    {
        var cache = Create(10, []);
        cache.AddOwned(Key(0), null, 0, false);
        Assert.True(cache.TryGet(Key(0), out var handle));
        Assert.Null(handle);
        Assert.Equal(0, cache.Bytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => cache.AddOwned(Key(1), null, 4, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => cache.AddOwned(Key(1), "a", -1, false));
    }

    /// <summary>The entry count is bounded too, empty entries included.</summary>
    [Fact]
    public void TheEntryCountIsBounded()
    {
        var released = new List<string>();
        var cache = new MapTileCache<MapTileKey, string>(100, 2, released.Add);
        cache.AddOwned(Key(0), "a", 1, false);
        cache.AddOwned(Key(1), null, 0, false);
        cache.AddOwned(Key(2), "b", 1, false);
        Assert.Equal(2, cache.Count);
        Assert.Equal("a", Assert.Single(released));
    }

    /// <summary>Creates a cache whose release callback records names.</summary>
    /// <param name="capacity">The byte capacity.</param>
    /// <param name="released">The list released names are appended to.</param>
    /// <returns>The cache.</returns>
    private static MapTileCache<MapTileKey, string> Create(long capacity, List<string> released)
    {
        return new MapTileCache<MapTileKey, string>(capacity, 1000, released.Add);
    }

    /// <summary>Gets a tile key of level zero.</summary>
    /// <param name="column">The column.</param>
    /// <returns>The key.</returns>
    private static MapTileKey Key(int column)
    {
        return new MapTileKey(0, column, 0);
    }
}
