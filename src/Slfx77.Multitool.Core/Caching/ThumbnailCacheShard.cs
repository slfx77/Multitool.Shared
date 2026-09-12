namespace Slfx77.Multitool.Core.Caching;

/// <summary>Holds one bounded LRU catalog; its disk lease protects every access.</summary>
/// <param name="directory">The validated shard directory beneath the cache root.</param>
internal sealed class ThumbnailCacheShard(string directory)
{
    /// <summary>The shard directory under the cache's validated root.</summary>
    public string Directory { get; } = directory;
    /// <summary>The last clean mutation token incorporated into this catalog.</summary>
    public Guid Epoch { get; set; }
    /// <summary>Metadata indexed by digest filename.</summary>
    public Dictionary<string, ThumbnailCacheEntry> Entries { get; } = new(StringComparer.Ordinal);
    /// <summary>Metadata ordered from least to most recently used.</summary>
    public SortedSet<ThumbnailCacheEntry> Order { get; } = new(new ThumbnailCacheEntryComparer());
    /// <summary>The combined lengths of committed entry files.</summary>
    public long Bytes { get; private set; }
    /// <summary>The latest use time recorded in the current catalog.</summary>
    public long LastUse { get; private set; }

    /// <summary>Adds or replaces metadata after its corresponding file operation succeeds.</summary>
    public void Set(ThumbnailCacheEntry entry)
    {
        Remove(entry.Name);
        Entries.Add(entry.Name, entry);
        Order.Add(entry);
        Bytes += entry.Length;
        LastUse = Math.Max(LastUse, entry.LastUse);
    }

    /// <summary>Removes one metadata record without deleting a file.</summary>
    public void Remove(string name)
    {
        if (!Entries.Remove(name, out var entry)) return;
        Order.Remove(entry);
        Bytes -= entry.Length;
    }

    /// <summary>Forgets metadata before a bounded recovery scan.</summary>
    public void Reset()
    {
        Epoch = Guid.Empty;
        Entries.Clear();
        Order.Clear();
        Bytes = 0;
        LastUse = 0;
    }
}
