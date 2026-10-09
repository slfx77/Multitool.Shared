# Neversoft PAK companion integration

Application runtime: `dc909ca597f4fbceca9d4c1bf9d2657bc99846a8`.
Recorded and working Shared pin: `09f6610ca10afb936c926e3ad578a0fbe92de201`.
The [machine receipt](nmt-pak-companions-20261009.json) records nine committed
source paths, five built payloads, eight unchanged original fixture hashes,
commands, results, cleanup and the independent GUI oracle.

## Implemented and integrated

GUI and CLI PAK routes reuse the existing retained archive input, Shared child
leases, serialized cursors and ordered retryable retirement. Primary preparation
occurs once; raw parser fields use a 64 KiB cache. Raw PAK/PAB payloads use Shared
borrowed ranges and bounded staged publication instead of entry-sized arrays.
Failed replacement preserves the prior output. Preparation retires before the
companion and primary streams; jobs remain usable after root admission closes.

The existing LE, GC, Xen and PS3 layout interpretation, both sentinels,
concatenated tables, compact/full records, names, collisions, typed metadata,
offset/range preflight, RIFF/WAVE renaming and entry/callback cancellation remain.
GUI ZIP-before-PAK and CUT-before-PAK precedence is preserved. CLI primary probe
failures retain the raw-data message and exit 1 before the PAK banner; listing
continues after banner-observer cancellation, then extraction observes the token.
GUI and CLI execute the same existing archive operation.

Companion path/presence is captured during listing using the existing greater-than-32-byte
rule. Listing does not open or decode PAB/MPK. Its original physical handle opens
on first nonempty extraction and is retained thereafter. This is explicitly not
a listing-time byte snapshot. Deflate and LZSS wrappers retain their existing
whole-file buffering; they are not claimed as fully streamed.

## Acceptance evidence

- Full-profile Windows builds pass: initial **349 warnings/0 errors**, final
  **344/0** after clearing five findings by making deliberately noncancellable calls explicit.
- Coherent portable-target application/test build passes **942/0**. Eleven new
  test findings were repaired; one remaining constant-array finding required a
  further test-only correction. Final test-only build passes **622/0**, with no
  changed-file findings. Existing diagnostic debt remains.
- **126 focused cases pass**, with 29 explicit/environment-gated skips. The four
  selected original-pair cases subsequently pass explicitly without skips.
  Final rebuilt new tests pass **25 default plus four original cases**. These are
  **130 distinct passing cases**, not a sum of repeated runs.
- Originals cover THAW PS2 raw PAB subtraction, GC mixed APK/MPK residency, P8
  Deflate and THAW LZSS Xen pairs. New tests also exercise bounded short reads,
  source leases, serialized jobs, retry order, deferred companion opening,
  preflight failure, late EOF, preserved destinations, empty/zero-size entries,
  exact RIFF naming and first/final callback cancellation. Original tests remain
  unchanged.
- **Ten actual GUI checks pass** with the original PS2 `dbgq` and GC `z_world`
  pairs. All **15 outputs / 267,836 bytes** match independently parsed ranges and
  hashes. Primary retention during listing, deferred companion opening, retention
  after extraction, replacement retirement and original-byte preservation pass.
  Normal shutdown reports **exit 0**, empty stderr and all four handles released.
- Scoped post-build WinUI review found no new actionable caller issue: preparation
  runs off the UI thread, every failed/rejected candidate remains reachable,
  job leases precede queueing and cleanup follows worker/callback completion.

The [actual GUI capture](../../../NeversoftMultitool/TestOutput/pak-companion-20261009/archive-pak-extracted.png)
shows the ten-entry GameCube listing after extraction. It is archive integration
evidence, not model or animation rendering evidence.

## Storage, ownership and remaining gates

The 15 disposable exports were individually containment/hash checked and removed;
empty directories remain. Five build logs were compressed losslessly, verified by
decoded SHA-256, then their original files were individually removed. Approximately
**0.31 MiB** of component evidence remains, with no corpus or built-payload copies.
Owned build/test/GUI jobs ended and the checkout's named compiler server is absent.

Four inherited staged deletions, unrelated application source/README/research,
Shared dirt and peer-owned Worlds work remain preserved. No Shared runtime/pin,
Bethesda source/pin/process, WSL, backup, push or publication change was made.

Remaining gates include compressed-wrapper buffering, companion replacement
before first opening, loaded GUI cancellation/failure races, wider format/corpus
coverage, richer fidelity, quality/licensing and clean recursive/platform/publish
validation. This component does not complete NMT or the six-milestone program.
