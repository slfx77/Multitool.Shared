# Streamed texture normalization

Implemented September 28, 2026 in canonical Shared `1f4a2bb` / `069452b`;
adopted by AWE `69c114a` with exact submodule pin `069452b`.

`PngExporter.EnsurePng(Stream, CancellationToken)` borrows a readable, seekable
input from its current position. It leaves the stream open, preserves complete
PNG input byte-for-byte, and otherwise decodes all frames directly without
ImageSharp's asynchronous whole-input staging. The existing array API shares
that normalization policy. Output pixels, frames and the complete PNG still
consume memory; this is removal of an encoded-input copy, not constant-memory
image decoding. The caller must serialize access and retain stable source bytes.

`SourceFileRead.ReadRemainingBytes` shares the existing bounded-copy implementation
and legacy full-byte fingerprint schema. It checks both the operation token and
the fingerprint owner's cancellation between reads and leaves the borrowed
stream open. Cancellation, truncation and length changes cannot publish a result.

AWE's loose model-texture adapter opens each source once. PNG keeps its original
byte transcript, metadata and passthrough behavior. DDS uses its existing reader
and selected top mip directly; other formats use Shared normalization. Non-PNG
fingerprints now describe actual decoder reads in Shared's separate observation
domain. Thumbnail preparation recomputes and includes this digest before cache
lookup, so old non-PNG entries cannot masquerade as the new identities. PNG keys
remain compatible. No CLI or export naming policy changes.

## Focused evidence

- `StreamTextureSharedBuild02` locked Release succeeds: 105 warnings, zero errors,
  no diagnostics in changed files. `StreamTextureSharedTests02`: 60 passed, no skips.
- `StreamTextureAweBuild01` locked portable Release succeeds: 37 warnings, zero
  errors, no diagnostics in changed files. `StreamTextureAweTests01`: 81 passed,
  no skips, including the unchanged cancellation/PNG fingerprint regressions.
- `StreamTextureAweGui01` locked Windows Release succeeds with zero warnings or
  errors. The actual rebuilt AWE opens the five-record archive and renders
  `models/own.grn` in the native viewport, retaining zero export checks and two
  explicit existing preview warnings. Seven payload hashes and the interaction
  are recorded. Old PID55280 closed normally; PID18560 remains open.
- The synthetic two-frame GIF with an 8 MiB unused tail makes the previous async
  decode read at least 8 MiB. Direct normalization reads at most 128 KiB and
  preserves both frames. This is a bounded source-read comparison, not a timing
  benchmark or evidence about every image format.
- BMP/DDS inputs extended to 32 MiB produce the same PNG with less than 8 MiB
  current-thread allocation, both with and without fingerprint observation.
  Tests also cover alpha, nonzero stream origins, malformed later frames,
  borrowed ownership and exclusive reopening after completion.

Receipts are under `TestOutput/archive-waveform-20260914/StreamTexture*`.
Windows startup evidence is recorded separately with the actual consumer payload.

## Remaining scope

Retained-source ASE companion preparation is now migrated separately through
[bounded temporary snapshots](retained-ase-texture-streaming.md), preserving its
aggregate budget and complete-input provenance. The separate conversion read
cache still retains encoded arrays. Broader formats, private-corpus
rendered fidelity, in-flight GUI replacement, callable reviews and platform/
release gates remain open. BMT source/pin and other consumers are unchanged.
