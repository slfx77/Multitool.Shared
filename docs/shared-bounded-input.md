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
  preserving a total input larger than 64 KiB. Later `ModelInstancesTests03`
  passes the four corrected encoded-input cases and fifteen placement/preparation
  cases. `ModelInstancesWindows01` passes with zero warnings/errors; the actual
  native GUI inspection and normal closure are recorded in `ModelInstancesGui01`.
- Two lightweight test-correction attempts remain as configuration failures:
  `Correction01` rejected contradictory analyzer settings before compilation;
  `Correction02` correctly used Fast but lacked that profile's separate reference
  outputs. Neither ran tests or changed the retained application/Media payload.
  Do not expand this workaround or copy reference outputs. Resume the normal
  `TestRefresh` builds have now passed. Earlier passing reader tests remain valid.
- Follow-up `ModelInstancesPortable01` builds application runtime `9e3bfc2a`
  with zero warnings/errors, including the separate GLB placement-count repair.
  The test build then times out before compilation at 4 GiB admission; the
  corrected input fixture and new count tests were pending at that checkpoint,
  then passed in `ModelInstancesTests03`. The test cleanup removes three new
  constant-array warnings; sixteen existing test warnings remain. Those checks
  retain their original dependency hashes.
- The first receipt, `BoundedInputAwePortable01`, built Media then stopped because
  the consumer Media test project lacked restore assets. It is preserved.
- New tests cover forward-only short reads, exact/zero/overflow budgets,
  cancellation including EOF, borrowed ownership, original exceptions, seekable
  cursor semantics and allocation ceilings. The actual ASE integration fixture
  covers BOM-sensitive hashes, exact archive occurrences, raw source retention,
  companion identity, geometry/coverage parity, no primary reopen and remaining
  aggregate-budget rejection; its corrected document cases now pass.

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
are in [the AWE visual review](awe-visual-review-20260930.html#model-instances).
Clean recursive builds, Linux/macOS runs and release publishes are separate
outstanding acceptance work.

## Fingerprinted text streaming

Canonical runtime `5c9ac390`, analyzer correction `2c36dde5`, removes the other
whole-file duplication in `SourceFileRead.ReadAllText`. AWE's existing ordinary
ASE parser and donor index already use this helper. AWE adoption `9f12960` pins
source-identical Shared `8ecc8b7c`; the component is authored in canonical Shared.

Tracked text reads now hash raw bytes while `StreamReader` decodes them, using
fixed 64 KiB raw buffers instead of keeping a complete raw byte array beside
the decoded text. The parser still needs the complete string, so this remains
O(decoded text) storage. Strict ordinary fingerprint identity/framing, UTF-8
defaults, BOM detection and malformed-sequence replacement remain unchanged.
Short reads coalesce before encoding detection. Captured positive file extents,
growth/truncation behavior and the `Array.MaxLength` admission guard are retained;
zero-length handles read to EOF. Null-fingerprint callers retain `File.ReadAllText`.

Cancellation is checked around every raw read. Read failure/cancellation publishes
no partial entry and leaves borrowed inputs open. File entry points close their
own handles. As before, cancellation during the final transcript publication can
occur after the complete entry was appended. Synchronous source reads still
depend on the source returning; this is not an asynchronous filesystem redesign.

`StreamedTextPortable02` passes Full incremental Media/test builds and all **129**
focused source-read/fingerprint cases with no failures/skips. The single new
S3236 diagnostic in the first run is corrected without changing parameter names.
Existing warnings remain; unchanged Core/Processing/SharpGLTF hashes are retained.
This is component acceptance, not a clean recursive or release build.

`StreamedTextAllocation01` compares the previous byte-array-plus-reader path with
the actual new DLL on one generated 4 MiB + 1 byte UTF-8 input, including a BOM
and malformed ending. Two warmup pairs precede three alternating measured pairs.
Every result preserves exact decoded text, independently framed fingerprints and
file-handle release. Allocation falls from **21,025,224 bytes** to
**16,995,432–17,002,336 bytes**, about **19.1%**. Input generation, transcript
creation/completion, assertions and result records are outside the measurement.
These are current-thread managed allocations, not peak RSS or timings. Both
compilation and measurement use ordinary 4 GiB admission.

The [allocation receipt](validation/streamed-text-allocation-20260930.json) and
[focused callable review](complexity/shared-streamed-text.json) retain source and
payload identities. AWE `StreamedTextAwePortable01` passes Full Media/application/test
compilation (201/0/16 existing warnings, zero errors); its initial invalid interior
wildcard filter ran no tests. The corrected runner `StreamedTextAweTests01` passes
all **132** affected ASE parser/appearance/donor/source cases without failures or
skips, reusing those built binaries. `StreamedTextAweWindows01` passes Full Windows
Release with zero warnings/errors. `StreamedTextAweCapture01` renders the retained
synthetic ASE through the production native CLI; all 480x320 pixels match baseline
`RenderingFoundationAweSceneCapture01`. The three interactive instance screenshots
use earlier pin `527ee4ad`; this new capture checks the text-reader path. All
owned checks are terminal, with ordinary admission and no payload copies.
The numerical Core payload is unchanged, but canonical Media is now built at
`2c36dde5`. The former Media02 script's assumption that only one IO file changed
is obsolete; numerical attribution must use this recorded payload and confirm
normalized-source equivalence before drawing new conclusions.
