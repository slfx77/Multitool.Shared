# Browser lifecycle and cache complexity review

Reviewer: Codex `/root/bethesda_audit`, 2026-09-09. Scope: every authored callable in `BrowserLease`, `BrowserSession`, `BrowserSnapshot`, `NewestFirstWorker`, `BoundedLruCache`, and `CacheStatistics`, including private helpers and explicit accessors. `AssetSelection` has a separate review. Exact method identities and source fingerprints are recorded in `reviews/browser-lifecycle.json` after the final inventory.

These are source-derived operation bounds. Tests support lifecycle behavior; they do not establish asymptotic complexity or a wall-clock response limit. A configured queue/cache capacity is an input bound, not a reason to label all loops constant-time.

## Variables and external costs

- `q`: pending requests at shutdown; `q ≤ C`, the configured worker capacity. `r`: processed/dequeued requests over a finite observed run; `w`: empty-queue wakeups. A worker may live indefinitely, so its whole lifetime has no finite bound without these variables.
- `c`: registered cancellation callbacks; `K`: their aggregate execution cost; `P`: processing callback cost; `D`: discard callback cost; `M`: exception-message getter cost. These callbacks may block, allocate, throw, or perform I/O. Their time and space are external to the scheduler's bookkeeping.
- `F`: source disposal cost, including any awaited resource cleanup. A live lease can postpone disposal indefinitely; retirement cancels work but does not force a consumer to release its lease.
- `n`: resident cache entries; `e ≤ n`: entries removed by one call. `h` and `v` bound key hashing and equality costs. Expected dictionary lookup assumes well-distributed stable hashes; collision chains can require `n` comparisons. Dictionary growth adds occasional linear copying/allocation, amortized across additions.
- Lock acquisition, task/thread scheduling, blocked waits, OS handle operations, and garbage collection are external wall-clock costs. Fixed generic type sizes are assumed for copying keys and values; referenced source/payload graphs are retained rather than deep-copied.

## Ownership operations

Snapshot construction, lease acquisition, current-source reads, and current-generation checks touch fixed metadata. They use constant additional space per snapshot or lease. Final lease release adds `F`; non-final or repeated lease disposal is constant work. Retirement and session replacement add cancellation registration traversal `O(c)`, callback cost `K`, and final-source cleanup when eligible. Failure aggregation may require `O(c)` space. Publishing a replacement precedes retirement of the old snapshot; an old callback failure does not transfer the new source back to the caller.

Per-call constant metadata does not imply bounded total resource memory: outstanding leases can retain multiple retired sources and their payloads. No source enumeration or decoding occurs in these ownership methods.

## Worker operations

Enqueue inserts one linked-list node and may remove exactly one oldest node; it invokes an eviction callback outside the queue lock. The bookkeeping is constant time/space per request, plus `D` and possible `M`. Initialization creates synchronization objects and one long-running task; its worker thread/stack and scheduling are runtime costs.

For a finite run, dequeue and wake bookkeeping is `O(r + w + q)`. Processing/discard callbacks add their actual aggregate costs. Shutdown copies the remaining queue into an array, clears its linked list, and visits each discarded request, using `O(q)` transient storage. Synchronous and asynchronous disposal both wait for cancellation callbacks and the active worker to finish; neither can bound a callback that ignores cancellation. The atomic counter and error-reference accessors are constant work. Error recording retains a message reference, not the exception object graph.

## Cache operations

Lookup, membership, and one-node removal have expected `O(h + v)` dictionary work and worst-case `O(h + n·v)` collision work. Linked-list recency changes are constant. Insert first measures the payload outside the lock, may remove an existing value, evicts up to `e` old entries, and adds one node. Expected amortized work is `O((e + 1)·(h + v))` plus the size callback; an individual dictionary resize adds `O(n)` time and transient space. Collision-heavy insert/eviction can require `O((e + 1)·(h + n·v))` work.

Trimming is expected `O(e·(h + v))`; clearing is the `e = n` case. Neither shrinks the dictionary's allocated buckets, so retained metadata follows the historical dictionary capacity, including its growth allowance, and is `O(C)` for the configured entry limit `C`. Trimming removes references without disposing values. The byte budget is an application-provided estimate; negative/zero estimates are charged one byte and a single oversized value is rejected after any old value for its key has been removed. Statistics copies five individually atomic counters and is not a transactional snapshot of them.

Behavioral checks: `BrowserSessionTests`, `NewestFirstWorkerTests`, and `BoundedLruCacheTests`. The worker fixture cleanup now releases gates even when startup waits/assertions fail, and workers are disposed before the fixture scope ends. Application acceptance separately demonstrated same-path thumbnail replacement, empty-source clearing, and source replacement disposing the native dialogue player.
