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

## Current increment: ordered scene unions through shared export

AWE `75d9e97`, retaining Shared `3820322`, normalizes its legacy ordered scene
union before shared export. Original node indices, transforms, skin palettes,
animation targets and presentation flags remain intact. Duplicate roots and edges
use the first depth-first visit; child-first roots retain independent transforms.
Unused islands remain outside the exported scene, and cannot reparent its roots.

The output scene records original scene labels/root lists and changed child lists
in `aweSceneUnion` metadata. Native source adaptation retains separate authored
scenes. Shared export now handles a skeleton and mesh in separate source scenes,
including complete ten-influence bindings and matrix playback. Missing required
joints remain explicit failures; no reduced skin fallback is introduced.

The final portable build and all 133 affected checks pass without new analyzer
warnings. Windows GUI Release also passes. No remaining rest-matrix,
repeated-key or recovery compatibility gate is marked complete by this change.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `75d9e97`, `migration/foundation-integration-v1`; Shared pin `3820322` | New `AweExportSceneUnion`, `ModelNeutralSceneAdapter`, `GltfModelExporter`, new scene-union tests and updated existing export expectations |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `3820322`, `work/video-batch-v1` | Shared source unchanged in this adoption increment |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

AWE Release and 133 focused checks pass at `75d9e97` / `3820322`, with no skips,
26 existing warnings and zero errors. The first source checkpoint also passed;
final changes remove new analyzer warnings without removing assertions.
Fourteen new cases cover root/child order, inherited sky, competing parents,
duplicate references, distinct placements sharing meshes, unreachable geometry,
source metadata, native source scenes, complete cross-scene skins, empty output,
cancellation and omitted-joint refusal. Existing prepared/document exports,
native adapters, materials, animation and job regressions remain in the suite.

Windows GUI Release passes at the final source/pin with 13 existing warnings and
zero errors. No new
desktop or retained-browser rendering parity claim is made. Receipts are
`AweSceneUnion*` under main's ignored `TestOutput/archive-waveform-20260914/`.
Shared source is unchanged; its previous focused checks were not repeated.
No private corpus, application payload, backup generation or worktree was copied.

## Retained previous increments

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
repeated-key and recovery behavior for Shared. This must preserve
complete influences when those cases occur together. Preserve successful outputs,
source identities and CLI behavior, recording deliberate fidelity repairs.
Continue remaining AWE rendering/domain workflows and executable operations;
its migration is unfinished.

The separate no-scene fallback policy remains outstanding: legacy rigid export
starts from node index order, while skinned export derives topological roots.
Native source adaptation must remain distinct from these export policies.

Next, normalize exported standard TRS keys using AWE's established ascending order
and exact-time last-value policy. Shared validation should remain strict; direct
native adaptation and full-matrix key semantics remain separate. Account for
repeated node/component tracks and legacy unequal channel lengths explicitly.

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
