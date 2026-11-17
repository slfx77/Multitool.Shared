# Bounded GLB preparation

This Milestone 3 increment extends the existing source-read and scene-import
implementations. It does not change GLB geometry, materials, animation, source
identity, or exporter policy.

Shared's synchronous `SceneGlbImporter.Read` borrows the supplied memory through
`BorrowedMemoryReadStream`. It no longer clones the complete GLB before parsing.
The caller keeps that memory alive and unchanged during the call; the resulting
scene owns its numeric data, encoded images and metadata. SharpGLTF still allocates
its own binary chunk. This removes one full-input allocation, not all temporary
parser storage. Input, JSON, collection and decoded-content budgets still apply.

AWE's Models, model thumbnails and native CLI capture use the existing bounded
`SourceFileRead` implementation. They check Shared's default 256 MiB input limit
before allocating the source buffer, with cancellation between reads of at most
64 KiB. The same limit previously failed later, inside scene import. The original
`InvalidDataException` budget message is preserved. Thumbnail fingerprints still
record the exact complete bytes delivered to the decoder.

Raw model export and compatibility capture retain their separate size policy;
they do not inherit the native-preview limit. Prepared exports and unsupported
feature fallbacks retain original GLB bytes without re-encoding. Raw preparation
still materializes one contiguous source buffer; this increment does not claim
streaming raw export or interruptible SharpGLTF schema validation.

Shared runtime **3b7bfa0** passes portable Release and **120/120** selected import,
admission and bounded-read cases. An independently authored GLB with an unused
BIN chunk measured **8,388,640** additional allocated bytes for **8,388,604**
additional source bytes. This permits SharpGLTF's one BIN allocation and catches
regression to the removed second source-sized copy. Slice boundaries, non-array
memory, post-import owner disposal, images, metadata and animated/morphed positions
also pass. Build diagnostics are 106 existing warnings, none in changed files.
Receipts: `TestOutput/archive-waveform-20260914/BoundedGlbSharedBuild01` and
`BoundedGlbSharedTests01`.

AWE source **9fcce69**, tested adoption **150c111**, pins exactly
`3b7bfa0902ec5c27095f30e1a9bdefd8a6b8a96e`. Portable Release passes with 37
existing warnings and none in changed files. **106/106** selected native GLB,
thumbnail, export-operation/job and capture-command cases pass. The new cases
confirm early oversized-file failure with less than 16 MiB test-thread allocation,
handle release, exact thumbnail transcript, and retained export/fallback bytes
after replacing the original file. Receipts: `BoundedGlbAweBuild01` and
`BoundedGlbAweTests01` beside the Shared receipts above. Windows GUI Release also
passes with zero warnings/errors (`BoundedGlbAweGui01`, including actual payload
hashes). Compiled, not launched for this component. Current checks are recorded in
[WORKING-STATE](../WORKING-STATE.md).
Other applications retain their existing pins. The six-milestone program and
TB1–TB6 remain incomplete.

## Streamed deferred raw exports

Shared **d30f97b** adds `GltfExporter.SaveEncodedAsync` over the existing
`StagedStreamExport` implementation. It borrows the current input cursor through
completion, checks the exact expected length and EOF, copies through one 64 KiB
buffer, and atomically publishes only successful output. Failure preserves prior
output and removes owned staging files. Existing graph and memory overloads stay
available; this adds no second GLB encoder or application-specific copy loop.

AWE adoption **f357737** routes deferred raw-GLB export through this API, retaining
one opened file until copying and publication complete. The existing 12-byte
magic/version/length check is shared with preview preparation. Raw export still
uses header-only admission, exact source bytes and the original zero triangle
count; native import limits do not apply. Delete sharing permits atomic output
back to the source path without truncating the input. Prepared scenes and native
preview requests retain their existing encoding paths. The caller's job still
owns source leases and per-item failure accounting.

This path uses O(n) IO for n encoded bytes and a fixed 64 KiB copy buffer plus a
12-byte header and fixed stream/staging state. It no longer needs an input-sized
byte array. Compatibility capture and explicitly retained raw preview preparations
still need their existing source buffers; they are outside this export change.

Shared Release passes with 106 existing warnings and no changed-file warning.
All **38** selected stream/export/fingerprint cases pass, including the fourteen
new stream-publication cases. Receipts: `StreamGlbSharedBuild01` and
`StreamGlbSharedTests01` in the same receipt directory above. AWE Release at
**f357737** passes with 37 existing warnings and no changed-file warning. All
**76** selected raw-export, model operation/job, preparation and capture-command
cases pass. The thirteen new application cases cover same-file output, explicit
replacement, malformed headers before directory creation, released handles,
opaque payloads and a 16 MiB file generated/verified through bounded buffers.
Existing job tests confirm partial failures retain successful outputs and source
relative paths. Receipts: `StreamGlbAweBuild01` and `StreamGlbAweTests01`.
Windows GUI Release passes with zero warnings/errors (`StreamGlbAweGui01`, with
actual payload hashes). Compiled, not launched for this component. All source and
pin changes are committed; all associated build/test handles are terminal.

## Memory cursor review — November 16, 2026

This source-only review covers every authored callable in
`Core/IO/BorrowedMemoryReadStream.cs` and `Core/IO/RetainedMemoryRangeStream.cs`.
The earlier nested-PKR qualification records the same borrowed-stream hash but
does not supply this complete callable review. No new build or test was run.
No correctness defect was found within the documented caller contract.

Let `q` be the requested destination size, `k` the bytes available up to `q`,
and `N` the declared slice length. Bounds exclude caller-owned storage and
runtime scheduling. A custom memory manager's span acquisition is an additional
external cost; neither cursor copies its input during construction.

| Authored callable group | Time and auxiliary storage | Ownership and bounds |
| --- | --- | --- |
| Borrowed constructor; capability, length and position accessors; `Seek`; `Flush`; disposal guard | O(1) time and state | Positions remain in `[0,N]`; checked seek arithmetic and validation precede mutation. The stored memory may retain a larger containing allocation. |
| Borrowed array/span reads, `ReadByte`, both `ReadAsync` overloads | O(k+1) time, O(1) local space | Copy directly to the caller's destination; only the successful read advances position. The array async wrapper may allocate a small task, not a payload buffer. |
| Borrowed `SetLength` and array `Write` | O(1) rejection | These authored entry points cannot change source bytes or extent. |
| Borrowed `Dispose` | O(1) | Closes the cursor and drops its memory reference; does not dispose the caller's owner or siblings. |
| Retained constructor, position accessors and `Seek` | O(1) time and state | Nonexpandable, read-only, nonexposable array slice; offsets and seek results are slice-relative, including exact EOF. |
| Retained `Dispose` | O(1) local work plus release callback/lock contention | Closes the base cursor before atomically claiming its one release callback. The actual `RetainedReadOnlySource.ReleaseRead` decrements one admission; its memory-backed branch has no file I/O. |

Both cursors require serialized operations on each individual cursor. Independent
cursors have independent positions. Borrowed memory and any memory manager must
remain alive and unchanged during reads. A retained source rejects new admissions
when retired, while existing cursors remain usable until closed; the owner counts
only successfully constructed cursors and completes retirement after the last
release. Callers finish reads before disposal. Cancellation is checked before a
read's synchronous copy, not between copied bytes; cancellation after that check
need not interrupt it. Retained source admission cancellation is separate from
tokens supplied to later reads. Neither cursor performs decoding, caching or
external I/O during ordinary memory reads.

Inherited behavior is runtime-dependent. In [.NET 10 `MemoryStream`](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Private.CoreLib/src/System/IO/MemoryStream.cs),
the retained subclass's `Read(Span<byte>)` uses the
[`Stream` fallback](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Private.CoreLib/src/System/IO/Stream.cs),
renting a `q`-sized buffer and copying up to `k` bytes twice. Non-array-backed
`ReadAsync(Memory<byte>)` follows that path; array-backed async reads do not.
The fallback therefore uses O(q) temporary capacity, even if little data remains;
pool misses can require O(q) allocation work. Inherited `CopyTo`/`CopyToAsync`
use a pooled copy buffer plus destination costs. `MemoryStream` retains its array
reference after disposal; a cast followed by `ToArray()` also allocates/copies
O(N), even after closure. Thus release of the admission is not release of every
managed reference or a promise that all inherited APIs allocate O(1).

Exact raw working-file SHA-256 values (a changed file invalidates its scope):

| File under `src/Slfx77.Multitool.Core/IO/` | SHA-256 |
| --- | --- |
| `BorrowedMemoryReadStream.cs` | `ba09d91606aa81fc77da9a5e8be8c6fd9960cdc482b1269355e8475e57e74641` |
| `RetainedMemoryRangeStream.cs` | `109893875508c433d7d71ecfdc3b61f03b518be291962a328ba30e323249e338` |
