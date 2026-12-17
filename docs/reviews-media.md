# Shared Media callable review

Current-source note, September 27, 2026: this is the historical September 9
inventory below. PCM loop extraction at `ccd30fa` changes `WaveExporter` and
adds `PcmWaveLoopPlan`; the old WAVE fingerprints do not certify those current
bodies or the new tests. This is a historical review, not a requirement to refresh
callable hashes for routine edits. Review changed behavior and run the relevant
tests under the [current verification workflow](verification.md#current-source-change-workflow).

Scope: production source in `src/Slfx77.Multitool.Media`, reviewed on
2026-09-09. These are source-derived bounds, not benchmark results. The exact
callable IDs and source fingerprints are retained in `reviews/media.json`.
Tests and imported dependency implementations are outside this review.

The current authored surface contains 21 callable bodies: two WAVE methods,
four glTF exporter methods, one document constructor and fourteen stream
adapter callables. No operators or local functions are present. The predicate
lambda inside `ValidateStem` belongs to that enclosing method under the
inventory policy. `GltfDocument.Model`, `SourceFormat`, `SourceName` and
`Intent` use compiler-generated auto-property getters; each returns one stored
reference/value in O(1) time and space. They have no separate authored body or
inventory ID. `GltfExportIntent` has no authored callable.

## Cost conventions

Input objects, existing graph buffers and caller-owned destination storage are
not counted as newly allocated auxiliary memory. New output arrays and their
overlap with temporary buffers are stated explicitly. Bounds describe
successful work or the prefix executed before a failure/cancellation. A
dependency that blocks indefinitely has no wall-clock bound supplied by this
review. Ordinary fixed-width arithmetic, indexing and reference assignment
are O(1); runtime initialization/JIT costs are not measured.

* `C`: stable channel count, validated in `[1,32]`.
* `N`: total accepted interleaved PCM samples; frames are `N/C`.
* `R`: source read calls, including the final zero return. Each positive read
  supplies at least one complete frame, so `R <= N/C + 1` on success.
* `n`: one conversion block's sample count, at most `4096*C`.
* `F`: `sourceFormat` character count; `L`: output stem character count;
  `P`: supplied plus normalized directory/path character counts, including
  any current-directory contribution for a relative path. Both forms count:
  normalization may collapse a long input or expand a short relative one.
* `G`: the complete caller-owned SharpGLTF graph, including its buffers,
  images, extensions and metadata; no vertex-count-only model is assumed.
* `A`: adapter operations issued while serializing; `W`: total bytes written,
  including rewrites; `B`: final encoded bytes; `H`: destination high-water
  storage during encoding. `W` and `H` need not equal `B` for arbitrary seek,
  overwrite or truncate patterns.
* `T_GL(G)` and `S_GL(G)`: SharpGLTF encoder time and peak auxiliary memory,
  excluding the instrumented destination operations. These remain symbolic:
  this pass reviews the application boundary, not SharpGLTF internals.
* `T_op` / `S_op`: time / peak memory attributable to the concrete source,
  stream or filesystem operation. Sums of `T_op` include every operation;
  peak memory uses simultaneously live allocations rather than adding every
  transient allocation made over the whole run.

The managed dependency is exactly `SharpGLTF.Core` 1.0.6 in central package
versions. Stream implementations and audio decoders are selected by callers;
they may buffer, decode, seek expensively, block, throw or ignore cancellation.

## WAVE

| Callable | Time | New auxiliary space | Derivation |
| --- | --- | --- | --- |
| `WaveExporter.ConvertSamples` | O(n) | O(1) | One finite check, clamp, scale, rounding and little-endian int16 write per sample. The caller supplies correctly sized input/output arrays. It neither copies nor allocates the arrays. |
| `WaveExporter.ExportAsync` | O(C + N + R) locally, plus every source read/property and destination operation | O(C) locally, plus source/destination work | One initialization and two work arrays precede a read/convert/write loop. Each accepted sample is converted once; only the 44-byte header is rewritten at completion. |

`ExportAsync` allocates a `float[4096*C]`, `byte[8192*C]` and a 44-byte header:
`24576*C + 44` payload bytes, at most 786,476, plus array/async-state overhead.
This is independent of recording duration. Source and destination buffering
are additional, so it is not a bound on total process memory. The written WAVE
region is `44 + 2*N` bytes. The destination may already contain a prefix or
trailing data: this method writes at its initial position and does not truncate
the stream. Successful PCM data must fit the RIFF uint32 length
constraint. A source which never returns zero eventually reaches that size
check if its reads keep returning valid positive counts; a blocked read is
not bounded by that check.

The method assumes `Channels`/`SampleRate` remain stable across repeated
property reads and that `ReadAsync` honors the interface's complete-frame
contract. It rejects negative, oversized and non-frame-aligned results.
Decoder cost is the sum of `R` calls, not assumed O(N) merely because the
returned PCM length is N. Each block write, the initial/header-patch writes,
capability/position queries and position assignments retain their own stream
costs. Normalized samples are clipped; nonfinite values become silence.

The caller retains both objects. The exporter does not dispose or flush
them. Cancellation is checked between blocks and passed to asynchronous I/O;
it cannot force a noncooperative decoder/stream to return. Failure can leave
partial WAVE data or a partially patched header, and no exception-path seek
restoration is promised. Those behaviors affect ownership and recovery,
not the successful streaming-space bound.

## glTF document and exporter

| Callable | Time | New auxiliary space | Derivation |
| --- | --- | --- | --- |
| `GltfDocument` constructor | O(F) worst case | O(1) | Whitespace validation may scan the format identifier. Source name is null-checked only; neither label is copied. The fixed two-value enum check and field assignments do not traverse G. |
| `GltfExporter.ValidateStem` | O(L) | O(L) worst case | The predicate tests at most L characters against a fixed invalid-character set. `Split('.')` traverses and materializes all components before selecting the first; many dots can allocate O(L) entries. Reserved-name checks have fixed-size comparison targets. |
| `GltfExporter.Write` | O(1 + A) boundary work + `T_GL(G)` + sum of destination operation costs | O(1) wrapper + `S_GL(G)` + destination peak allocation | Creates one forwarding wrapper and calls the encoder once. Each encoder operation runs through that wrapper. Explicit flush, cancellation checks and conditional disposal add their respective costs. |
| `GltfExporter.Encode` | `Write` cost + O(B) final array copy; memory-stream growth/write work is separate | O(H + B) buffers + `S_GL(G)` | A memory stream owns temporary encoding storage; `ToArray` allocates and copies the final B bytes before the stream is disposed. The caller-owned graph remains shared. |
| `GltfExporter.Save` | O(P + L + A) boundary/path work + `T_GL(G)` + stream/filesystem costs | O(P + L) path bookkeeping + `S_GL(G)` + file-stream/dependency buffers | Validates paths, creates one adjacent temporary, encodes once, flushes, then performs one move. Cleanup conditionally deletes an uncommitted temporary. |

For `Encode`, H means peak memory-stream capacity. A conventional output
pattern with O(B) total writes and O(B) high-water length adds O(B) time/space
through `MemoryStream`; this pattern is an explicit condition, not a proof
about arbitrary SharpGLTF extension behavior. More generally, preserve the
sum of memory-stream operation costs as a function of W, growth and seeking.
`ToArray` contributes O(B) copying even if no capacity growth occurred.

For `Save`, temporary disk space grows to the file's H high-water size,
normally the final B bytes. The old destination may coexist until publication;
its already-existing storage is not counted as a new managed allocation.
Directory creation, opening, buffered writes, durable file flush, close,
rename and cleanup are delegated operations. Same-directory publication is
one `File.Move`; atomicity/durability and blocking duration depend on the
underlying filesystem. A conflicting existing output with `overwrite=false`
is rejected at that final move, after encoding work has already happened.

The document must remain stable during encoding. `Write` can leave a partial
stream on error. Once its wrapper exists, `leaveOpen=false` requests disposal
on success or failure; argument validation occurs before wrapper creation.
Encoder CPU work between stream calls is synchronous and cannot be preempted
by this cancellation boundary. The final cancellation check in `Save` precedes
the commit and does not undo an already completed move. Flush/dispose/delete
failures may propagate; this review does not assume cleanup always succeeds.

## Stream adapter: each authored callable

These entries separate constant forwarding work from the destination's cost.
An arbitrarily implemented stream property is not assumed constant-time.

| Callable | Local time / space | Delegated operation and relevant input |
| --- | --- | --- |
| `CancellationWriteStream` constructor | O(1) / O(1) | Retains destination, ownership flag and token; the implicit `Stream` base constructor is input-size independent but not re-reviewed here. No destination operation is issued. |
| `CanRead.get` | O(1) / O(1) | Returns `false`; never queries the destination. |
| `CanSeek.get` | O(1) / O(1) | One destination `CanSeek` getter: add `T_CanSeek`, `S_CanSeek`. |
| `CanWrite.get` | O(1) / O(1) | One destination `CanWrite` getter: add `T_CanWrite`, `S_CanWrite`. |
| `Length.get` | O(1) / O(1) | One destination `Length` getter: add `T_Length`, `S_Length`; no file scan is performed by this wrapper. |
| `Position.get` | O(1) / O(1) | One destination `Position` getter: add `T_PositionGet`, `S_PositionGet`. |
| `Position.set` | O(1) / O(1) | One destination setter for the requested offset: add `T_PositionSet`, `S_PositionSet`. No wrapper cancellation check. |
| `Flush` | O(1) / O(1) | Token check then destination flush: add `T_Flush`, `S_Flush`, potentially dependent on pending bytes. |
| `Read(byte[],int,int)` | O(1) / O(1) | Immediately throws; it neither validates/traverses the supplied byte range nor delegates a read. |
| `Seek` | O(1) / O(1) | Token check then destination seek using offset/origin: add `T_Seek`, `S_Seek`. |
| `SetLength` | O(1) / O(1) | Token check then destination length change: add `T_SetLength`, `S_SetLength`, possibly dependent on old/requested lengths. |
| `Write(byte[],int,int)` | O(1) / O(1) | Token check then one destination array-range write of b bytes: add `T_WriteArray(b)`, `S_WriteArray(b)`. The wrapper makes no buffer copy. |
| `Write(ReadOnlySpan<byte>)` | O(1) / O(1) | Token check then one destination span write of b bytes: add `T_WriteSpan(b)`, `S_WriteSpan(b)`. The wrapper makes no buffer copy. |
| `Dispose(bool)` | O(1) / O(1) | Calls destination `Dispose` only when `disposing && !leaveOpen`, then the base implementation. Add costs of those executed calls, including any destination flush/cleanup. |

All forwarding calls propagate destination validation, disposal and I/O
exceptions. Cancellation guards only the operations shown above; the property
getters and `Position.set` do not add token checks. Inherited asynchronous
`Stream` methods have no authored body in this project and are outside these
21 entries; do not infer their behavior solely from the synchronous overrides.

## Verification and remaining evidence

The glTF regression fixture checks hierarchy, skin, morph target, transform
and morph animation, unlit extension and native extras through write/read.
Other focused cases cover cancellation during writes, stream ownership,
existing-output protection and invalid names. The final shared build passed
with zero warnings/errors and the Media suite passed all eight tests. These establish behavior for
the tested cases; they do not measure throughput or prove the external
encoder's asymptotic cost. No empirical hotspot optimization is claimed by
this review. The review-check gate verifies identity/fingerprint completeness,
not mathematical correctness of the bounds. A matching source fingerprint
also does not verify a changed runtime, dependency version, audio decoder or
stream implementation: recheck the corresponding assumptions if those change,
even when this project's authored body is unchanged.

The ledger is bound to
`TestOutput/devtools-final-cleanup/shared/inventory.json`: that authoritative
inventory was complete, with 256 callables across eight project/framework
evaluations and no documentation/partial audit findings. Binding verified
each Media source file's exact SHA-256 before retaining its method hashes.
The explicit Media-only slice `TestOutput/media-review-inventory.json` passed
`review-check --ledger reviews/media.json` with exit code 0, covering all 21
authored Media callables. This is not a claim that all 256 shared callables
have completed complexity review.
