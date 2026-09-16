# Current implementation work

Updated September 15, 2026. The completion goal is active. All six milestones,
original requirement identifiers and TB1–TB6 remain in scope. AWE is the active
application; Neversoft, Bethesda and Oregon Trail retain their pinned checkpoints.

## Tracked plan

- [Completion program](docs/completion-program-2026-09-12.md)
- [Serial application migration and accepted revisions](docs/serial-application-migration.md)
- [Application workflow checklists](docs/application-migration-workflows.md)
- [Shared component ledger](docs/shared-foundation.md)
- [Thumbnail and waveform additions](docs/browser-thumbnail-waveform-scope.md)

Migrate AWE → Neversoft → Bethesda → Oregon Trail. Shared implementation,
consumer integration and release acceptance remain separate states. Bethesda is
the rendering reference; AWE is the visual reference for native WinUI controls.

## Current increment: bounded archive extraction

AWE `ee340bd` retains Shared pin `2cdca43`. Cabinet entries now expose independent,
caller-owned sequential streams. A compressed read retains one block of at most
65,535 bytes and delivers at most 64 KiB per read. Cancellation, partial disposal,
interleaved entries, exact decoded lengths and malformed tails are handled without
whole stored/expanded payload arrays. Existing explicit `ReadEntry` callers use
the same decoder. The browser retains its 256 MiB entry policy and checks source
stamps before successful completion; returned streams own their handles through
source retirement.

Legacy `archive` now invokes the registered `archive.extract` adapter. Shared's
existing `SequentialOperation`, `StagedStreamExport` and `ReadOnlyFileRangeStream`
provide scheduling, bounded publication and OMT ranges. The CLI no longer reads a
whole OMT container. Original names, duplicate suffixes, Wave extensions, output
roots, ordering, counts, failure codes and last-name-wins overwrite are retained.
Browser export keeps its existing no-overwrite/collision-renaming policy. Disc
extraction retains its existing incremental reader. A failed or canceled payload
does not publish partial replacement or remove earlier successful files.

| Checkout | Current source | Active files |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `ee340bd`, `migration/foundation-integration-v1`; Shared pin `2cdca43` | `InstallShieldCabinet`, `InstallShieldEntryStream`, `InstallShieldAssetSource`, `ArchiveExtraction*`, `AweOperations`, `ArchiveCommand` and focused tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `2cdca43`, `work/video-batch-v1` | Existing shared operations and retained authored-mip implementation; no source changes in this increment |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

- `CabinetStreamingAweTests02` at `c23e36e` passes 84 checks covering streaming,
  legacy CLI outputs, browser export, source ownership, thumbnails and OMT metadata.
  One existing explicit full-corpus sweep was not requested.
- `CabinetStreamingAweBuild03` at `ee340bd` passes with 26 existing warnings and
  zero errors. `CabinetStreamingAweTests03` passes all 24 affected decoder/CLI
  checks. The final source makes the asynchronous decoder state explicit, removing
  the increment's new analyzer diagnostics.
- `CabinetStreamingGuiBuild02` passes at the same source and pin with 13 existing
  warnings and zero errors. Actual `CabinetStreamingGui02` passes: fresh compressed
  red/green/blue thumbnails and green image preview were visibly inspected;
  compressed audio prepares with exact bytes, waveform and advancing native clock.
  Three checked image/audio/text exports match independent fixture hashes. Source
  replacement clears selection/playback, deletes prepared inputs and releases the
  cabinet handle. Normal exit is zero with no cleanup failures and unchanged payload.
  `Gui01` is retained as an automation activation failure before workflow checks;
  the scoped helper's owned-window restore corrected it without a product change.

Existing ignored receipts are under
`TestOutput/archive-waveform-20260914/CabinetStreaming*` in the main Shared checkout.
The fresh synthetic GUI fixture occupies 1,186 bytes for its cabinet/header pair;
private corpora were not copied. No new full backup or payload copy was created.

## Retained previous increment

Shared `2cdca43` / AWE `096bf54` preserve authored Granny Raw/S3TC texture mips
through immutable scene images, exact native upload and DDS-backed GLB export/import
with PNG fallback. Core 32, Media 46, native admission 34 and AWE 25 checks passed;
three explicit loader-corpus tests were not requested. Seven analytic GPU captures
and the actual AWE Models GUI passed, with inspected screenshots and normal cleanup.
Original compressed block retention and verified private multi-mip Granny fixtures
remain open. Those receipts remain under `AuthoredMip*` in the same output directory.

## Next work and operating constraints

Continue AWE's remaining native texture/game rendering adapters and executable
operations. Proprietary Granny textures, remaining domain workflows, broader
corpus fidelity and release gates remain open. Advance to the next application
only after AWE's applicable integration gates pass. Full cabinet-corpus extraction
and final cross-platform release validation have not been established by this slice.

Use focused checks at meaningful component boundaries; do not replay unrelated
accepted probes. Requirements and outstanding acceptance remain in the linked
workflow/component ledgers. Earlier detailed working-state narratives remain in Git.

Use ordinary Git checkpoints. Routine full backups, new clones/worktrees and
payload copies remain suspended. Keep private corpora external. Main's preexisting
`src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` deletion remains untouched.
Builds use the maintained coordinator; its default 4 GiB admission remains.
The owner-authorized verification override is separate. No public pushes, hosting
changes, packages or releases are part of this increment.
