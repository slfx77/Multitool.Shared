# Thumbnail memory-cache observation and pressure trimming

`ThumbnailLoader<TReference>` exposes its existing caches through
`CacheStatistics` and `TrimCacheToBytes(long targetBytes)`. No second decoded cache
or application diagnostics dependency is introduced. These two members may run
on any thread; session changes, requests and disposal remain UI-thread operations.

The original three-argument constructor is retained. The overload accepts optional
`maximumCacheEntries` and `maximumCacheBytes`, defaulting to 1,024 entries and
32 MiB per source. Both limits must be positive. The 512-request queue and the
independent 512 MiB per-application persistent thumbnail budget are unchanged.
BMT may explicitly select its existing 2,048-entry / 64 MiB memory limits.

Statistics include every current, detached and failed-retirement source cache.
After successful worker drain and cache clearing, its final hit, miss and eviction
counters move into scalar lifetime history, releasing the registry's decoder and
source references. Membership and history are captured together to avoid double
counting during retirement. Each cache counter is individually atomic; concurrent
lookups, decoding and eviction do not form a transactional aggregate snapshot.
Negative results cost at least one byte. Pixel and diagnostic charges remain the
existing `ThumbnailContent.EstimatedCacheBytes` values.

Trimming allocates a combined target to newer sources first and trims older
caches first. It returns the sum of bytes actually removed under each cache's
lock. Concurrent decoding may refill a cache; sessions published after the
observation are outside that call. Zero trims each observed cache to zero while
its lock is held. Trimming does not dispatch, decode, cancel sources, acquire
browser leases, or clear realized bitmap/selection state. The registry gate only
protects membership and scalar history; no worker wait or application callback
runs under it.

Failed drain remains failed and retains its source/cache registration. Queries
and pressure trims do not retry cleanup. Successful final disposal leaves zero
resident entries/bytes and readable cumulative counters; a later trim returns
zero. The owning application must keep failed source retirement observable before
releasing its source or window resources, as with the existing loader lifecycle.

Portable tests execute the production loader, worker, tile and cache bookkeeping
with only Windows dispatch/bitmap boundaries substituted. The existing native
failure and retirement probes separately exercise the real WinUI path. Consumer
diagnostics registration and BMT gallery adoption require a deliberate tested
submodule update by the BMT session; this Shared extension does not move its pin.
