# Neversoft retained compressed PRE integration

Runtime: `1a564a47d0f4e60ed1541a781f59a636b4151db8`.
Recorded and working Shared pin: `09f6610ca10afb936c926e3ad578a0fbe92de201`, unchanged.
The [machine receipt](nmt-compressed-pre-20261009.json) binds all 11 final source hashes
and newline-normalized committed blobs, four actual payload hashes, two fixture hashes,
commands, evidence hashes and cleanup. This validates scoped source and the actual
consumer built with preserved working-tree changes; clean recursive/release qualification remains open.

## Implemented behavior

Compressed PRE v2/v3/v4 GUI and CLI routes retain the original input through Shared
child leases, serialized cursor access and retryable retirement. Metadata retains its
original grammar, names, checksums, reserved fields, padding and zero-size behavior.
Raw entries use Shared bounded ranges/staged copying; compressed entries use one
exact-size LZSS state machine shared with the existing span API, a 4 KiB history ring
and fixed 64 KiB input/output buffers. The complete stored range is drained before
publication, retaining trailing-byte tolerance and detection of unavailable stored bytes.
Declared output, overlap/ring-wrap semantics and exact truncation errors remain.
Preflight, duplicates, entry/callback cancellation, CLI banners/counts/exit behavior
and independent Archive selection remain. Existing `DecodeToEnd` is unchanged.

## Recorded acceptance

- Full portable application/tests first pass: **932 warnings/0 errors**. One new
  xUnit2031 finding was repaired with the predicate `Assert.Single` overload;
  final incremental portable build: **622/0**. No test failed during this component.
- Final Full Windows build: **344/0**. Final portable and Windows logs contain no
  diagnostics in the 11 scoped paths; unrelated existing diagnostic debt remains.
- [Focused results](../../../NeversoftMultitool/TestOutput/compressed-pre-20261009/tests-1-result.json):
  **121 passed / 0 failed / 18 skipped**, including source capture, CLI compatibility,
  span/stream LZSS, QB/GBA callers and existing PAK wrapper checks.
  [Explicit original-Ware result](../../../NeversoftMultitool/TestOutput/compressed-pre-20261009/corpus-1-result.json):
  **one passed**, giving **122 distinct passes**, not a sum of repeated checks.
- [Eight actual GUI checks pass](../../../NeversoftMultitool/TestOutput/compressed-pre-20261009/gui-results.json).
  Original Ware is **580,612 bytes / 33 entries / one compressed entry**; the independent
  **176-byte synthetic v4** has two entries. All **35 outputs / 604,231 bytes** match
  independent parsing/LZSS hashes. Both inputs remain unchanged and are released.
- GUI PID **58564** exits **0**, stderr **0 bytes**. The [actual capture](../../../NeversoftMultitool/TestOutput/compressed-pre-20261009/archive-compressed-pre-extracted.png)
  was viewed and shows the final Archive listing after extraction, not Models/rendering.

## Cleanup and remaining scope

All 35 exports were individually verified and removed. Three build logs were
losslessly compressed and hash-verified: **1,496,510 to 50,134 bytes**; original logs
were individually removed. [Storage evidence](../../../NeversoftMultitool/TestOutput/compressed-pre-20261009/storage.json)
records **252,947 bytes (about 0.24 MiB)** remaining. Compiler PID **52592** stopped
gracefully through its exact named pipe; all owned build/test/GUI sessions are terminal.
Inherited dirt and four staged deletions remain; no Shared runtime/pin was changed.

Whole-archive wrappers, BON1 image decoding, DDX buffering, loaded GUI partial-failure
and cancellation/picker races, dynamic localization, broader fidelity, quality/licensing,
clean recursive/platform and release gates remain open. This does not complete NMT.
