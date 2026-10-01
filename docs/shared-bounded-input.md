# Shared bounded encoded input

September 30, 2026. This closes one Milestone 3 buffering extraction, not AWE's
complete model migration or the program's release gates.

Canonical implementation: `07ebd04a`. AWE runtime: `e7d78c0`, exact scoped Shared
pin `527ee4ad`. The three adopted Shared files are source-identical to the
canonical commit. Existing numerical writer changes remain outside this pin.

`SourceFileRead.ReadToEndBytes` now owns the common encoded-input algorithm.
AWE's existing ASE entry point delegates to it, covering primary models,
appearance preparation, donor inputs and retained encoded companions. Existing
Granny model/animation and encoded-texture callers also benefit through that
entry point. Format interpretation, strict ASE UTF-8 handling, source-byte hashes,
native raw retention and aggregate companion budgets remain application-owned.

- Readable seekable inputs use the existing validated-extent path and one final
  payload allocation. Oversized declared extents are rejected before reading.
- Forward-only inputs fill bounded chunks across short reads and create one
  final contiguous payload. They never query position/length or seek. No chunk
  request exceeds 64 KiB; overflow consumes at most one extra logical byte.
- Cancellation is checked between reads, around EOF and during final copying.
  Synchronous blocked reads still depend on the source returning. The helper
  leaves the borrowed stream open on success, cancellation and failure.
- Forward-only accumulation is still O(n) temporary storage plus the O(n)
  required output. This removes growing-buffer copies; it does not claim that
  retained model inputs or their decoded text have become constant-memory streams.

Compatibility details: the internal budget error keeps `NotSupportedException`
but now uses Shared's format-neutral message. Seekable inputs additionally reject
truncation or growth during the read, consistent with Shared's existing contract.
Public commands, options and serialized fields are unchanged.

## Validation

`BoundedInputAwePortable02` completes the locked test-project restore and all
four incremental Full-analysis Release builds. Media has 201 existing warnings,
Media.Tests 254, AWE zero, and AWE.Tests 16; no new-helper or new-test findings.
The canonical numerical Media payload and unchanged consumer dependencies retain
their hashes throughout this run. These are component builds with unchanged
references reused, not clean recursive or publish acceptance.

- Shared input tests: **55 passed**, none failed or skipped.
- AWE affected readers/cache tests: **121 passed, 2 failed**, none skipped. Both
  new theory cases supplied one ASE field larger than the existing 65,536-character
  census limit. Test-only correction `0f63985` splits it into two fields while
  preserving a total input larger than 64 KiB. Rebuilding/rerunning that fixture
  and refreshing the Windows application remain pending.
- Two lightweight test-correction attempts remain as configuration failures:
  `Correction01` rejected contradictory analyzer settings before compilation;
  `Correction02` correctly used Fast but lacked that profile's separate reference
  outputs. Neither ran tests or changed the retained application/Media payload.
  Do not expand this workaround or copy reference outputs. Resume the normal
  `TestRefresh` build when 4 GiB is available; only the four corrected fixture
  cases need rerunning. Earlier passing reader tests remain valid.
- Follow-up `ModelInstancesPortable01` builds application runtime `9e3bfc2a`
  with zero warnings/errors, including the separate GLB placement-count repair.
  The test build then times out before compilation at 4 GiB admission; the
  corrected input fixture and new count tests remain pending. Existing consumer
  and canonical numerical dependency hashes are unchanged. Resume normal Full
  test compilation rather than rebuilding the already-passing application again.
- The first receipt, `BoundedInputAwePortable01`, built Media then stopped because
  the consumer Media test project lacked restore assets. It is preserved.
- New tests cover forward-only short reads, exact/zero/overflow budgets,
  cancellation including EOF, borrowed ownership, original exceptions, seekable
  cursor semantics and allocation ceilings. The actual ASE integration fixture
  covers BOM-sensitive hashes, exact archive occurrences, raw source retention,
  companion identity, geometry/coverage parity, no primary reopen and remaining
  aggregate-budget rejection; its two corrected document cases await rerun.

## Allocation measurement

`BoundedInputAllocation01` compares the previous exact growing-buffer algorithm
against the adopted Shared DLL on a generated **4 MiB + 1 byte** payload. Two
warmups per source/reader precede three alternating paired trials. Every measured
output has identical bytes/SHA-256 and leaves the borrowed stream open.

| Input | Previous allocated bytes | Shared allocated bytes | Reduction |
| --- | ---: | ---: | ---: |
| Seekable | 20,971,832 | 4,194,336 | About 80% |
| Forward-only | 20,971,832 | 8,392,400 | About 60% |

These are `GC.GetAllocatedBytesForCurrentThread` measurements around the reader,
excluding fixture creation and validation. They are neither peak working-set nor
wall-time measurements. All three trials give the same totals. The probe uses an
explicit **1 GiB allocation-only admission override**, with 1,932,992,512 bytes
available at admission; compilation retains its ordinary 4 GiB requirement.
Loaded consumer Media is `527ee4ad`, SHA-256
`53919649eddb5c4849905ea2b809b20e4fcaecf130ecb05459956a5829c69436`.
The small committed [allocation receipt](validation/bounded-input-allocation-20260930.json)
and [callable review](complexity/shared-bounded-input.json) record exact scope.

No UI layout changes are part of this extraction. The latest actual GUI captures
remain in [the AWE visual review](awe-visual-review-20260930.html#native-commands).
Clean recursive builds, Linux/macOS runs and release publishes are separate
outstanding acceptance work.
