namespace Slfx77.Multitool.Core.Caching;

/// <summary>Orders entries by persisted use time, with an invariant filename tie breaker.</summary>
/// <remarks>Digest order is the ordinal order of the lowercase hexadecimal filenames.</remarks>
internal sealed class DiskCacheEntryComparer : IComparer<KeyValuePair<DiskCacheDigest, DiskCacheEntry>>
{
    /// <summary>The shared stateless comparer.</summary>
    public static DiskCacheEntryComparer Instance { get; } = new();

    /// <summary>Compares entries without depending on the current language.</summary>
    public int Compare(KeyValuePair<DiskCacheDigest, DiskCacheEntry> x, KeyValuePair<DiskCacheDigest, DiskCacheEntry> y)
    {
        var time = x.Value.LastUse.CompareTo(y.Value.LastUse);
        return time == 0 ? x.Key.CompareTo(y.Key) : time;
    }
}
