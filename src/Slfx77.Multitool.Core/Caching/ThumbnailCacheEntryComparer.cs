namespace Slfx77.Multitool.Core.Caching;

/// <summary>Orders entries by persisted use time, with an invariant filename tie breaker.</summary>
internal sealed class ThumbnailCacheEntryComparer : IComparer<ThumbnailCacheEntry>
{
    /// <summary>Compares entries without depending on the current language.</summary>
    public int Compare(ThumbnailCacheEntry? x, ThumbnailCacheEntry? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        var time = x.LastUse.CompareTo(y.LastUse);
        return time == 0 ? StringComparer.Ordinal.Compare(x.Name, y.Name) : time;
    }
}
