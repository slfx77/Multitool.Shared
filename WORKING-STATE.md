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

## Current increment: native rest-matrix files and implicit export scenes

AWE `fac321b`, retaining Shared `21a4de7`, exports prepared models' exact raw
rest matrices through Shared's existing native metadata. This includes shear,
singular scale, complete skin bindings and matrix animation. Such files require
a reader of the native matrix protocol. Their successful-result cache is separate
from browser bytes; browser failures and cancellation do not replace it.

For sources without explicit scenes, rigid export again starts from source node
order and uses the first depth-first visit. Skinned export retains topological
roots. Original node indices, local transforms and metadata remain available;
native source adaptation retains its original hierarchy. Ordinary interchange
and retained-browser rest-matrix compatibility remain separate unfinished work.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `fac321b`, `migration/foundation-integration-v1`; Shared pin `21a4de7` | `GltfModelExporter`, `ModelPreviewPreparation`, `ModelNeutralSceneAdapter`, `AweExportSceneUnion`, new rest/implicit-scene export tests and updated scene-union cancellation call |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `21a4de7`, `work/video-batch-v1` | Shared source unchanged; its existing native matrix writer/importer are adopted |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

AWE portable Release and all 168 affected tests pass at `fac321b` / `21a4de7`,
with 26 existing warnings and zero errors or skips. Twelve new cases exercise
actual prepared/document output, independent rigid and ten-influence world points,
rest and matrix playback, source retention, cache isolation, cancellation and
implicit roots. Legacy failure and canceling-shear success are both covered.
Windows GUI Release passes at the same source/pin with 13 existing warnings and
zero errors. Both source checkouts are clean. Receipts are `AweRestScene*`
under main's ignored `TestOutput/archive-waveform-20260914/`.
No new desktop or retained-browser rendering parity claim is made.
No private corpus, application payload, backup generation or worktree was copied.

## Retained previous increments

AWE `ab823a2` / Shared `21a4de7` completed standard export key normalization,
including repeated components and unequal channel lengths. Its 144 consumer and
53 Shared tests passed, with both AWE Release builds; receipts are
`AweTransformExport*` and `SharedKeyOrder*`.

AWE `75d9e97` / Shared `3820322` completed ordered export scene unions while
retaining authored native scenes and source hierarchy metadata. Its 133 focused
checks and both Release builds passed, including complete cross-scene skins and
matrix playback. Receipts are `AweSceneUnion*`.

AWE `17fe1d1` / Shared `3820322` adopted complete generated GUI-export bindings
while preserving material intent and exact original GLBs. Its 113 focused checks
and both Release builds passed; receipts are `AwePreparedExport*`.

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

Continue removing the application writer by normalizing its rest-matrix,
duplicate-clip-name and recovery behavior for Shared. This must preserve
complete influences when those cases occur together. Preserve successful outputs,
source identities and CLI behavior, recording deliberate fidelity repairs.
Continue remaining AWE rendering/domain workflows and executable operations;
its migration is unfinished.

Next, preserve original Granny bind shear before native preparation. Current
`GrnModelBuilder.ReadBones` and `Gr2ModelBuilder.ReadTransform` call
`TrsRepresentable`, dropping nondecomposable shear before the new export boundary.
Move this approximation out of native source interpretation while keeping legacy
output compatibility explicit; verify inverse binds and animated deformation.
The existing corpus shear-export test documents that approximation and does not
prove exact source fidelity. This increment verifies prepared documents, not that
unfinished reader integration. Shared validation remains strict.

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
