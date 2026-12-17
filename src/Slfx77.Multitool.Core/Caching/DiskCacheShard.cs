namespace Slfx77.Multitool.Core.Caching;

/// <summary>Holds one bounded catalog; its disk lease protects every access.</summary>
/// <param name="directory">The validated shard directory beneath the cache root.</param>
/// <remarks>
///     An entry costs one dictionary slot keyed by its 32-byte digest: no filename string, record object or ordered-set
///     node. Use order is computed only when entries must be removed.
/// </remarks>
internal sealed class DiskCacheShard(string directory)
{
    /// <summary>The shard directory under the cache's validated root.</summary>
    public string Directory { get; } = directory;

    /// <summary>The last clean mutation token incorporated into this catalog.</summary>
    public Guid Epoch { get; set; }

    /// <summary>Metadata indexed by entry digest.</summary>
    public Dictionary<DiskCacheDigest, DiskCacheEntry> Entries { get; } = new();

    /// <summary>The number of committed entries.</summary>
    public int Count => Entries.Count;

    /// <summary>The combined lengths of committed entry files.</summary>
    public long Bytes { get; private set; }

    /// <summary>The latest use time recorded in the current catalog.</summary>
    public long LastUse { get; private set; }

    /// <summary>Adds or replaces metadata after its corresponding file operation succeeds.</summary>
    public void Set(DiskCacheDigest digest, DiskCacheEntry entry)
    {
        Remove(digest);
        Entries.Add(digest, entry);
        Bytes += entry.Length;
        LastUse = Math.Max(LastUse, entry.LastUse);
    }

    /// <summary>Removes one metadata record without deleting a file.</summary>
    public void Remove(DiskCacheDigest digest)
    {
        if (Entries.Remove(digest, out var entry))
        {
            Bytes -= entry.Length;
        }
    }

    /// <summary>The largest committed entry length, or zero for an empty shard.</summary>
    /// <returns>The length in bytes.</returns>
    public long LargestEntry()
    {
        var largest = 0L;
        foreach (var entry in Entries.Values)
        {
            largest = Math.Max(largest, entry.Length);
        }

        return largest;
    }

    /// <summary>Copies the entries from least to most recently used, ties broken by digest.</summary>
    /// <returns>A new array the caller may consume while removing entries.</returns>
    public KeyValuePair<DiskCacheDigest, DiskCacheEntry>[] OrderedByUse()
    {
        var ordered = Entries.ToArray();
        Array.Sort(ordered, DiskCacheEntryComparer.Instance);
        return ordered;
    }

    /// <summary>Forgets metadata before a bounded recovery scan.</summary>
    public void Reset()
    {
        Epoch = Guid.Empty;
        Entries.Clear();
        Bytes = 0;
        LastUse = 0;
    }
}
