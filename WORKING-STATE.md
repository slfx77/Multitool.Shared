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

## Current increment: AWE shared matrix-animation disk export

Shared `3820322` adds explicit `InterchangeWithMatrixSidecar` intent, retaining
strict ordinary interchange and rejecting nonportable bind transforms. Matrix
metadata and exact binary keys reside in the same GLB; ordinary consumers retain
standard bind geometry and supported channels. Full matrix playback requires the
documented protocol. No approximate TRS animation replaces the authored matrices.

AWE `6f8835e` pins that commit and adopts the policy for supported Granny document
disk exports. Its existing metadata adapter retains the older viewer's aliases
over the same binary accessors. Disk additive-artwork preparation and cancellation
remain in the shared path. Document exports also retain all skin influences;
the four-slot compatibility gate applies only to Viewer intent.

Prepared GUI exports still publish cached viewer bytes or exact original GLBs.
Generated GUI exports therefore need separate complete-influence adoption without
changing their material intent or original-file preservation. Multiple scenes,
unsupported rest matrices, repeated TRS keys and damaged geometry still use
compatibility paths. Full application-writer retirement remains outstanding.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `6f8835e`, `migration/foundation-integration-v1`; Shared pin `3820322` | `GltfModelExporter`, `ModelExportRequest`, `SharedGltfMatrixExportTests`, `SharedGltfExportTests` and the pin |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `3820322`, `work/video-batch-v1` | `GltfExportIntent`, `SceneGltfBuilder`, matrix-writer documentation, matrix binary/native animation tests and Models README |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

Shared Release and 98 focused tests pass at `3820322`, with 95 existing warnings
and zero errors. AWE Release and all 130 affected tests pass at `6f8835e` /
`3820322`, with 26 existing warnings and zero errors in the final portable build.
No tests are skipped. The initial consumer run passed 129/130; the new additive
test incorrectly read an absent fallback image. Its correction reads and checks
the actual primary PNG, retaining every expected pixel and source-immutability
assertion. The first build emitted 52 warnings while rebuilding shared dependencies.

Tests compare full matrix keys, clip order, nonidentity standard bind geometry,
additive pixels, exact skin palettes and every influence set. Six Granny 1/2 cases
cover five and ten influences, including matrix animation; independent expected
positions require motion from the final influence, beyond two sets in the ten-slot cases.
Existing browser projection, malformed-input and export-job checks still pass.

Windows GUI Release passes at the same source/pin, with 13 existing warnings and
zero errors. No new desktop or retained-browser rendering parity claim is made.
Receipts are `SharedMatrixDisk*` and `AweMatrixDisk*` under main's ignored
`TestOutput/archive-waveform-20260914/`.
No private corpus, application payload, backup generation or worktree was copied.

## Retained previous increments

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

Continue removing the application writer: separate generated GUI export from
the retained browser's reduced skin representation while preserving GUI material
intent and exact original-GLB export. Then close remaining rest-matrix, scene-union,
repeated-key and recovery compatibility work. Preserve successful outputs, source
identities and CLI behavior. Continue remaining AWE rendering/domain workflows
and executable operations; its migration is unfinished.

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
