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
