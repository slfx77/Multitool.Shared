# Current implementation work

Updated September 20, 2026. The completion goal is active. All six milestones,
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

## Current increment: complete skin bindings in generated GUI exports

AWE `17fe1d1`, retaining Shared `3820322`, separates browser compatibility from
presentation-material intent. Selected and deferred GUI export operations now
request complete generated skin bindings through the existing shared writer.
Additive artwork, material factors and matrix metadata remain intact. Original
GLBs retain their exact bytes; ordinary generated models reuse the existing cache.

Prepared models with extended bindings cache at most one additional successful
file representation. Browser and file encoding use the same exclusion gate but
retain separate bytes and counts. Cancellation reaches shared file encoding;
failure or cancellation permits retry and preserves existing files and previews.
Native admission still uses the prepared document without encoding a GLB.

Deliberate fidelity repair: if another compatibility gate prevents complete skin
export, GUI and document/CLI export now report an unsupported result instead of
silently falling back to four weights. Browser fallback is unchanged. Multiple
scenes, nonportable rest transforms, repeated TRS keys and recovery geometry
still need normalization before the application writer can be removed.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `17fe1d1`, `migration/foundation-integration-v1`; Shared pin `3820322` | `GltfModelExporter`, `ModelPreviewPreparation`, `ModelExportOperation`, `ModelExportRequest`, new `SharedGltfPreparedExportTests` and reused complete-skin fixture |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `3820322`, `work/video-batch-v1` | Shared source unchanged in this adoption increment |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

AWE Release and 113 focused checks pass at `17fe1d1` / `3820322`, with no skips,
26 existing warnings and zero errors. Seven new cases execute the registered GUI
operation and check five-/ten-influence skinning, exact additive art and factors,
matrix metadata and independently calculated native deformation. They exercise
prewarmed browser caches, separate file retries, canceled cached reads, unchanged
preview counts, original-file bytes and unsupported-export destination preservation.
Existing disk, viewer, effect, preparation and export-job checks also pass.

Windows GUI Release passes at the same source/pin, with 13 existing warnings and
zero errors. No new desktop or retained-browser rendering parity claim is made. Receipts are
`AwePreparedExport*` under main's ignored `TestOutput/archive-waveform-20260914/`.
Shared source is unchanged; its previous focused checks were not repeated.
No private corpus, application payload, backup generation or worktree was copied.

## Retained previous increments

AWE `6f8835e` / Shared `3820322` adopted matrix-sidecar interchange and complete
document disk-export bindings: 98 Shared and 130 AWE checks and both Release
builds passed. Matrix keys, ordinary bind geometry, additive pixels and full skin
poses remain covered; source-bound receipts are `SharedMatrixDisk*` / `AweMatrixDisk*`.

AWE `ce232bb` / Shared `0958895` completed supported matrix preview adoption and
dual-protocol validation: 123 affected tests and both Release builds passed.
Canonical source order and legacy-only import coverage remain in the focused suite.

AWE `8de7319` / Shared `0958895` completed shared sky/billboard/flipbook/additive
export: 130 application and 23 shared checks and Windows Release passed. Actual
`AweEffectExportModelsGui03` showed red/green/red, identical repeated viewport
pixels, exact occurrence picks 3/4/3 and stopped/reset playback on pane departure,
with retained model/camera, unchanged source and normal exit/restoration.

Shared `0891fcf` / AWE `3ad5f84` extracted normal smoothing and ordinary
ASE/OMT/Granny export. Shared `8babd80` / AWE `c3a8aa5` completed canonical native
GLB import. Earlier archive streaming, authored mip, geometry and GUI evidence
remains tied to its source in the workflow ledger and Git history.

## Next work and operating constraints

Continue removing the application writer by normalizing its scene-union,
rest-matrix, repeated-key and recovery behavior for Shared. This must preserve
complete influences when those cases occur together. Preserve successful outputs,
source identities and CLI behavior, recording deliberate fidelity repairs.
Continue remaining AWE rendering/domain workflows and executable operations;
its migration is unfinished.

The next scene-union adapter must preserve ordered first visits by node identity:
parent-first roots inherit transforms; child-first roots become independent.
Retain source indices for skins and animation while recording accepted parent
edges in one export scene. Do not change native source scenes or the separate
no-scene fallback policy. Cover repeated roots, shared meshes, competing parents,
unreachable geometry and complete skin/matrix animation together.

Proprietary Granny textures, original compressed blocks, broader corpus fidelity
and release gates remain open. Advance to the next application only after AWE's
applicable integration gates pass. Portable tests currently run on Windows;
Linux/macOS acceptance remains separate.

Use focused checks at meaningful component boundaries; do not replay unrelated
accepted probes. Use ordinary Git checkpoints. Routine full backups, new
clones/worktrees and payload copies remain suspended. Keep private corpora external.
Main's preexisting `src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` deletion
remains untouched. Builds use the maintained coordinator; its default 4 GiB
admission remains, with the owner-authorized verification override separate.
No public pushes, hosting changes, packages or releases are part of this increment.
