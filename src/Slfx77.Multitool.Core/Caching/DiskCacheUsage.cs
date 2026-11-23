namespace Slfx77.Multitool.Core.Caching;

/// <summary>One measurement of a cache folder's committed entries against its recorded quota.</summary>
/// <param name="Quota">The quota in force when the measurement finished, or Off.</param>
/// <param name="Bytes">The committed entry file lengths.</param>
/// <param name="Count">The committed entries.</param>
/// <param name="FullShards">
///     Shards that cannot take another entry of their largest stored size, or are at their entry
///     bound.
/// </param>
internal sealed record DiskCacheUsage(DiskCacheQuota Quota, long Bytes, long Count, int FullShards);
