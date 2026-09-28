# Retained ASE texture inputs

Shared `1fac23d` provides `Core/IO/SeekableInputSnapshot`; AWE `f46be31`
adopts that exact submodule commit. AWE `24efa31` only clarifies test disposal.
This completes the retained-source ASE input-buffering increment of Milestone 3,
not the wider application or streaming program.

## Implementation and ownership

The shared helper copies the remaining bytes of a borrowed stream through a
pooled 64 KiB buffer into a private delete-on-close file. It exposes a read-only,
seekable cursor, actual byte count and lowercase SHA-256. It never trusts the
input's advertised length and reads at most the byte cap plus one overflow probe.
Cancellation and failure close the temporary file; the caller still owns the
input. The caller must finish all snapshot reads before disposing its owner.

AWE's `AseModelSourceTextures` snapshots each loose companion, including seekable
ones, so normalization and whole-original-byte provenance refer to the same
bytes. Existing aggregate 128 MiB input and 512 MiB decoded-pixel admission remain.
`LooseImageFile.EncodeStream` delegates ordinary normalization to Shared, preserves
PNG/APNG bytes and uses the existing DDS decoder. Prepared PNGs and decoded frames
still occupy memory. Source identity, donor order and ambiguity handling remain.

`AseSourceTextureInput` retains direct metadata/canvas views for seekable OMTs.
Forward-only OMTs use the shared snapshot instead of a complete encoded array;
the source cursor closes after copying and the snapshot closes after reading.
Each snapshot is temporary, not a persistent cache or backup. Forward-only OMT
discovery and selected-canvas decoding can still copy the container separately.
The separate `AseModelReadCache` conversion contract still retains encoded arrays.

## Focused evidence

- Shared locked Release at `1fac23d`: 46 existing warnings, zero errors and no
  changed-file diagnostics. All 28 snapshot/range cases pass, including 12 new
  snapshot cases. The initial missing test import was repaired; its failed receipt
  remains available.
- AWE locked portable Release at `f46be31`: 41 warnings, zero errors. All 89
  selected ASE/level/source/encoding cases pass, including 11 new streaming cases.
  One new test-formatting warning is corrected in `24efa31`; its final locked
  build has 14 existing warnings, zero errors and no changed-file diagnostics.
  All 11 affected cases pass again after that correction.
- Real normalized pixels, exact PNG bytes and whole-input SHA-256 pass for virtual
  sources, including renamed BMPs with ignored trailers and forward-only OMTs.
  Unknown/false sizes cannot bypass individual or aggregate limits. Cancellation
  retires acquired cursors without disposing the borrowed source.
- Warmed synchronous preparation of 16 and 32 MiB virtual BMP companions allocates
  less than 8 MiB on the current thread, including the prepared PNG; source read
  requests stay at or below 64 KiB. This is a bounded allocation check, not a
  timing benchmark. Seekable padded OMT reads remain below 64 KiB in the fixture.
- Locked Windows Release at `24efa31` has zero warnings/errors. The actual rebuilt
  application opens the nine-record archive and renders the green companion-textured
  `ase/bennywalk.ASE` through the native viewport, paused at zero in its one-second
  clip with zero export checks. One existing prepared-appearance warning remains
  explicit. Seven actual payload hashes and capture recovery are recorded; PID31420
  stays open for review.

Receipts: `TestOutput/archive-waveform-20260914/SeekableSnapshot*`.
The earlier scene-grid process is no longer running and its destination selection
was not completed, so that GUI publication check remains open. Private-corpus rendered parity,
other consumers, current callable reviews and platform/release gates remain open.
