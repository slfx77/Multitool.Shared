namespace Slfx77.Multitool.Core.Caching;

/// <summary>A storage format's fixed rule for a full shard and for persisting recency; never a user switch.</summary>
/// <param name="RefuseWhenFull">
///     True: a store that does not fit its shard is refused and nothing is evicted. False: least-recently used entries
///     are evicted to make room.
/// </param>
/// <param name="RecencyResolution">
///     A hit rewrites an entry's use time only when the recorded time is at least this old. Zero rewrites it on every
///     hit.
/// </param>
internal sealed record DiskCachePolicy(bool RefuseWhenFull, TimeSpan RecencyResolution)
{
    /// <summary>Waveforms: evict the least recently used entry and record every hit (the original rule).</summary>
    public static DiskCachePolicy Evicting { get; } = new(false, TimeSpan.Zero);

    /// <summary>Thumbnails: stop saving at the limit and record use at most once a day per entry.</summary>
    public static DiskCachePolicy Refusing { get; } = new(true, TimeSpan.FromDays(1));
}
