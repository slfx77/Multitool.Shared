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

## Source-load retirement refresh — November 16, 2026

All 14 authored methods/accessors in `BrowserSnapshot` and `BrowserSourceLoad`
were reviewed at the identities below. Their bodies still match the implementation
qualified by the [October 8 retirement checkpoint](validation/preview-retirement-20261008.md)
after newline normalization. That behavioral evidence is reused. No concrete
Shared defect was found; a consumer must separately test its opening/retirement
authority before further reads or publication.

Snapshot construction, acquire/release and retirement-attempt admission use O(1)
local bookkeeping. Retirement adds cancellation callbacks and source cleanup,
which have no enforced deadline. Admission closes first; callbacks drain before
final ownership is assigned, and failed disposal remains retryable.

`EnsureAsync`/`CompleteAsync` use expected amortized O(1) bookkeeping plus load
and lease cleanup; exact-snapshot joiners share completion through that cleanup.
Disposal walks A admitted loads in O(A) work/storage. `RetryCleanupAsync` costs
expected O(F+V+U) per call for retained failures, enrolled leases and new leases;
repeated overlapping calls can accumulate quadratic bookkeeping.
`CompleteCleanupAsync` is expected amortized O(1) per lease, with O(E) final
error aggregation. Collection capacity follows historical peaks. Provider
payloads, tasks, callbacks, locks and scheduling add their own costs; callbacks
must not await their enclosing retirement task.

Raw SHA-256: `BrowserSourceLoad.cs`
`b2a852eb03f66c1550de7beb5d3a28a8ecceda02e9388fe4e09acec002e941ab`;
`BrowserSnapshot.cs`
`d3dde1bf8d09ce588c049f1b496e1b978a4529473dfde98b9db7b44f0fb3e7ef`.
No source change, new build/test, or measured-performance claim accompanies this review.
