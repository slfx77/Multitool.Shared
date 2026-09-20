# Current implementation work

Updated September 20, 2026. The completion goal is active. All six milestones,
original requirement identifiers and TB1–TB6 remain in scope. AWE is the active
application; Neversoft, Bethesda and Oregon Trail retain their pinned checkpoints.

The owner has authorized a separate Bethesda session alongside this foundation
session. Its scope and checkout are in [the BMT handoff](docs/bethesda-session-handoff.md).
Both sessions coordinate shared changes through the canonical
[INTER-SESSION.md](INTER-SESSION.md); neither silently advances the other's pin.

## Tracked plan

- [Completion program](docs/completion-program-2026-09-12.md)
- [Serial application migration and accepted revisions](docs/serial-application-migration.md)
- [Application workflow checklists](docs/application-migration-workflows.md)
- [Shared component ledger](docs/shared-foundation.md)
- [Thumbnail and waveform additions](docs/browser-thumbnail-waveform-scope.md)

Migrate AWE → Neversoft → Bethesda → Oregon Trail. Shared implementation,
consumer integration and release acceptance remain separate states. Bethesda is
the rendering reference; AWE is the visual reference for native WinUI controls.
The parallel Bethesda session is an explicit execution exception; all original
milestones and acceptance requirements remain active.

## Current increment: shared export for browser skin projection

AWE `177cf7b`, retaining Shared `2460226`, now uses the shared GLB writer for
eligible retained-browser previews with more than four skin influences. The
application adapter reproduces the existing toolkit projection per mesh and skin
palette, including joint clamping, duplicate merging, slot ordering and weights.
Rigid instances retain morphs; skinned browser instances retain their historical
morph omission. Clip ordering, key-derived standard durations and matrix-name
errors remain compatible. Projection provenance identifies the affected meshes.

Native preparation, generated native files and CLI exports retain complete
bindings and morphs. The projection borrows source data without mutating it;
browser and file caches stay separate. No Shared API or pin changed.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `177cf7b`, `migration/foundation-integration-v1`; Shared pin `2460226` | `AweBrowserSkinProjection`, animation/export adapters, `ModelVertexSkin` documentation and browser-skin/export tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `2460226`, `work/video-batch-v1` | No source changes in this increment |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

AWE portable and Windows GUI Release builds and all 286 affected tests pass at
`177cf7b` / `2460226`, with the prior 26/13 warnings, zero errors and no skipped
tests. Nine new cases compare actual legacy/shared GLBs,
palette-specific instances, mixed rigid/skinned morphs, source/cache retention,
complete five/ten-influence native/file output, matrix ambiguity and cancellation.
The initial `066fe38` pass also passed 286 tests; one new analyzer finding was
corrected before the final pass.
Receipts are `AweBrowserSkin*` under main's ignored
`TestOutput/archive-waveform-20260914/`. Shared source and its earlier checks are
unchanged; unrelated suites were not repeated. Both implementation checkouts are clean.
No new desktop, private-corpus or retained-browser rendered parity claim is made.
No private corpus, application payload, backup generation or worktree was copied.

## Retained previous increments

AWE `aeada2b` / Shared `2460226` moved supported damaged-triangle recovery and
duplicate animation names to Shared. It retained original geometry provenance,
complete attributes and independent native clips, with historical browser/CLI
policies. Its 277 affected tests and both Release builds passed (`AweRecoveryClip*`).

AWE `7418641` / Shared `2460226` integrated exact GR2 model/root placement through
post-TRS `SceneTransformBasis`, preserving between-key rotations and native GLB
round-trip. Browser/CLI projection and failure policies remain separate. Its 105
Core, 141 Media and 255 AWE tests and Release builds passed (`SharedTransformBasis*`,
`AweRootPlacement*`). Unequal unsolvable singular placement remains unsupported.

AWE `28ce578` / Shared `21a4de7` preserved original Granny 1/2 bone matrices,
inverse binds and rigid attachments with separate browser/CLI compatibility.
Its 240 tests and both Release builds passed (`AweGrannyBind*`). Placement/root
animation was still a gap at that checkpoint and is addressed above; singular
original bone binds still require explicit compatibility output.

AWE `fac321b` / Shared `21a4de7` adopted exact native rest-matrix files and
implicit export scene roots. Its 168 affected tests and both Release builds passed;
receipts remain `AweRestScene*`. That increment verified prepared documents; the
current reader changes preserve the original matrices before preparation.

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

Continue removing the application writer for remaining unadapted source semantics,
incomplete attribute defaulting and nonportable legacy rest transforms. The
eligible four-slot browser projection now feeds Shared. Preserve successful outputs, source identities
and CLI behavior, recording deliberate fidelity repairs.
Continue remaining AWE rendering/domain workflows and executable operations;
its migration is unfinished.

Original bone-bind preservation and GR2 affine root-placement integration are
implemented. Supported duplicate clip names and damaged-triangle recovery now use
Shared; broader application writer retirement remains open. The existing
private-corpus shear-export result remains historical compatibility evidence;
new synthetic source-record checks do not replace corpus/rendered acceptance.
Shared validation remains strict.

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
