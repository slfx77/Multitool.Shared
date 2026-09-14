**The AWE OMT thumbnail cancellation repair is committed at `646a1f2493fb8f54469fbe6b7d1a7d5a185b02b7`, using unchanged Shared pin `64862fdd784cb682b6be75186b8e60c670f30c70`. The repaired portable suite, Windows GUI build and source/payload correspondence pass.** Production was introduced at `1dd8392`; the follow-up changes test cleanup only.

`OmtThumbnailProducer.Produce` now passes its admitted request token to Shared `ApplicationThumbnailCache.TryOpen`. Previously, the parameterless overload could let a contended cache initialization time out and retain an error before the producer observed cancellation. Later requests using the same cache owner then lost persistent caching. This failure mechanism is established by source review; the old implementation was not executed for comparison.

The new regression holds the actual cache root lease, observes the real producer waiting, then cancels while retaining that lease. It verifies the original cancellation token, no decode or cache publication, unchanged source bytes and no `LastError`. After releasing contention and draining the worker, the same producer and owner persist a successful retry. Reopening the cache must return the exact fitted pixels without calling the decoder. The existing tiny OmCv fixture is reused; no private corpus or payload copies are needed.

The application still borrows its existing source and uses the same bounded leaf snapshot, cache identity, disk budget and decoder. Cancellation remains cooperative at cache admission and existing processing boundaries. Setup and assertion deadlines are hang guards, not cancellation-latency measurements; decoder internals and synchronous filesystem calls are not made interruptible.

| Evidence | Source | Result |
|---|---|---|
| Portable Build1 | `1dd8392` | 25 warnings, 0 errors; 28.92 s SDK / 32.204 s wall. Production CA2016/S8949 removed; new test cleanup RCS1075/S6966 remained at this checkpoint. |
| Ordinary Test1 | `1dd8392` | 637 passed, 191 explicit corpus skips, 0 failures; 9.298 s runner / 14.704 s wall. The new regression executed. |
| Portable Build2 | `646a1f2` | 23 existing warnings, 0 errors; 22.81 s SDK / 25.688 s wall. Both new cleanup diagnostics repaired. |
| Ordinary Test2 | `646a1f2` | 637 passed, 191 explicit corpus skips, 0 failures; 5.801 s runner / 7.436 s wall. Five portable assembly/PDB pairs match source. |
| Windows GUI Build1 | `646a1f2` | 18 existing warnings, 0 errors; 59.43 s SDK / 62.197 s wall. Six assembly/PDB pairs and 641 runtime files totaling 249,115,061 bytes match the recorded source/payload. |

The follow-up replaces the test's synchronous lease disposal and empty cleanup catch with asynchronous disposal and an observed task drain. The production line and regression assertions remain unchanged. These scoped checks close the omitted cache-initialization cancellation forwarding; they do not complete the browser or wider application migration. Current source hashes, the eight-callable review and immutable receipt hashes are recorded in the [validation record](validation/awt-omt-cache-cancellation-20260914.json).

The GUI build verifies the actual current Windows payload; no new native GUI interaction is claimed for this portable adapter repair. [Archive's earlier native pass](awt-archive-batch-20260914.md) remains tied to `622d35aa`; it does not verify current OMT source. Broader warning remediation, private-corpus/platform validation, cache benchmarks and application migration remain open.
