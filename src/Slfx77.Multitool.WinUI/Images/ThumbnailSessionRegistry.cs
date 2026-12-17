using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Retains current and draining thumbnail sources until their real caches can become scalar history.</summary>
/// <typeparam name="TReference">The exact source occurrence key used by each existing cache.</typeparam>
/// <remarks>
///     The bookkeeping gate never encloses cache trimming, producer callbacks, cancellation or drain waits.
///     Queries snapshot cache references; completed sources disappear without retaining their decoders in history.
/// </remarks>
internal sealed class ThumbnailSessionRegistry<TReference> where TReference : notnull
{
    private readonly Lock _gate = new();
    private readonly List<ThumbnailSession<TReference>> _retained = [];
    private CacheStatistics _retired;

    /// <summary>Gets individually atomic observations from all retained caches and completed lifetime counters.</summary>
    /// <remarks>
    ///     Membership and retired totals are captured together, so concurrent retirement cannot count a
    ///     source twice. The underlying counters can change independently during enumeration. Time and temporary
    ///     reference storage are linear in the number of retained source sessions.
    /// </remarks>
    internal CacheStatistics Statistics
    {
        get
        {
            var (caches, result) = Snapshot();
            foreach (var cache in caches)
            {
                var current = cache.Statistics;
                result = new CacheStatistics(checked(result.Count + current.Count),
                    checked(result.Bytes + current.Bytes),
                    checked(result.Hits + current.Hits), checked(result.Misses + current.Misses),
                    checked(result.Evictions + current.Evictions));
            }

            return result;
        }
    }

    /// <summary>Registers a new source before it is published or an older source is detached.</summary>
    /// <param name="session">The new owned worker/cache/decoder, registered exactly once.</param>
    internal void Add(ThumbnailSession<TReference> session)
    {
        lock (_gate)
        {
            _retained.Add(session);
        }
    }

    /// <summary>Replaces one successfully drained and cleared source with its final scalar counters.</summary>
    /// <param name="session">A source whose DisposeAsync completed successfully; failed retirement must not call this method.</param>
    /// <remarks>
    ///     Old query snapshots can still read this now-empty cache with its stable final counters. New
    ///     snapshots observe those counters in history instead. Neither path retains a retired decoder in history.
    /// </remarks>
    internal void CompleteRetirement(ThumbnailSession<TReference> session)
    {
        var final = session.Cache.Statistics;
        lock (_gate)
        {
            if (!_retained.Remove(session))
            {
                return;
            }

            _retired = new CacheStatistics(0, 0, checked(_retired.Hits + final.Hits),
                checked(_retired.Misses + final.Misses), checked(_retired.Evictions + final.Evictions));
        }
    }

    /// <summary>Allocates one observed total budget to newer caches, then trims older caches first.</summary>
    /// <param name="targetBytes">Nonnegative combined budget, independent of each cache's configured maximum.</param>
    /// <returns>Actual bytes removed under the cache locks, without subtracting concurrent decoder allocations.</returns>
    /// <remarks>
    ///     Time is linear in retained sessions plus removed entries. Temporary storage is linear in
    ///     retained sessions. Concurrent additions may refill a cache; this method does not suspend workers.
    /// </remarks>
    internal long TrimToBytes(long targetBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(targetBytes);
        var (caches, _) = Snapshot();
        var allowances = new long[caches.Length];
        var remaining = targetBytes;
        for (var index = caches.Length - 1; index >= 0; index--)
        {
            var allowance = Math.Min(remaining, caches[index].Statistics.Bytes);
            allowances[index] = allowance;
            remaining -= allowance;
        }

        long removed = 0;
        for (var index = 0; index < caches.Length; index++)
        {
            removed = checked(removed + caches[index].TrimToBytes(allowances[index]));
        }

        return removed;
    }

    /// <summary>Captures cache identities and already retired counters under one short membership lock.</summary>
    /// <returns>Oldest-first real caches and cumulative history; no decoder or session escapes in the snapshot.</returns>
    private (BoundedLruCache<TReference, ThumbnailContent?>[] Caches, CacheStatistics Retired) Snapshot()
    {
        lock (_gate)
        {
            var caches = new BoundedLruCache<TReference, ThumbnailContent?>[_retained.Count];
            for (var index = 0; index < caches.Length; index++)
            {
                caches[index] = _retained[index].Cache;
            }

            return (caches, _retired);
        }
    }
}
