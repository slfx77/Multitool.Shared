namespace Slfx77.Multitool.Core.Caching;

/// <summary>Cheap cache counters suitable for application diagnostics without exposing stored values.</summary>
/// <param name="Count">Current entry count.</param>
/// <param name="Bytes">Estimated resident bytes.</param>
/// <param name="Hits">Successful lookups, including negative-result entries.</param>
/// <param name="Misses">Lookups without an entry.</param>
/// <param name="Evictions">Entries removed by replacement, clearing, or budget enforcement.</param>
public readonly record struct CacheStatistics(int Count, long Bytes, long Hits, long Misses, long Evictions);
