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

## Current increment: Granny model placement and root animation

AWE `7418641`, adopting Shared `2460226`, retains full GR2 model placement and
composes animated root transforms in their authored group space. Shared now
applies `SceneTransformBasis` after sampling local TRS, preserving quaternion
interpolation without baking rotation into interpolated matrix keys. Clips with
bases blend complete affine samples; existing clips retain their component blend
behavior. Native GLB files round-trip this through `multitoolTransformBases` v1.
Strict interchange rejects the extension unless its sidecar policy is selected.

AWE keeps historical browser/CLI root projections and failures separate from
native playback. Equal singular placements need no inverse; an unsolvable unequal
placement remains an explicit native limitation. Empty root records and absent
records remain distinct. Model placement now honors presence flags, matching the
animation group reader; multi-root skeletons omit an invalid single-root hint.
These are explicit source-fidelity repairs, not new game-format coverage.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `7418641`, `migration/foundation-integration-v1`; Shared pin `2460226` | `Gr2ModelBuilder`, `GrannyBindCompatibility`, skeletal animation/adaptation/export contracts and Granny placement fixtures/tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `2460226`, `work/video-batch-v1` | Core `SceneTransformBasis`, animation validation/evaluation/mixing and bounded workspace; Media native GLB protocol and focused tests |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

Shared Release builds and 105 Core / 141 Media focused tests pass at `2460226`.
AWE portable and Windows GUI Release builds and 255 affected tests pass at
`7418641` / `2460226`, with 26 and 13 existing warnings respectively, zero errors
and no skipped tests. Four new analyzer findings from `f884d2c` were corrected
before this final pass. Shared builds report 41 Core-test and 69 Media-test
warnings; no new warning names a transform-basis implementation or test.
Checks include independent between-key geometry, skinned/rigid attachments,
flags, empty/absent/split root records, singular placement, multi-root skeletons,
layer mixing, cancellation, bounded workspace, malformed metadata and exact files.
Receipts are `SharedTransformBasis*` and `AweRootPlacement*` under main's ignored
`TestOutput/archive-waveform-20260914/`. Both implementation checkouts are clean.
No new desktop, private-corpus or retained-browser rendered parity claim is made.
No private corpus, application payload, backup generation or worktree was copied.

## Retained previous increments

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

Continue removing the application writer by normalizing its rest-matrix,
duplicate-clip-name and recovery behavior for Shared. This must preserve
complete influences when those cases occur together. Preserve successful outputs,
source identities and CLI behavior, recording deliberate fidelity repairs.
Continue remaining AWE rendering/domain workflows and executable operations;
its migration is unfinished.

Original bone-bind preservation and GR2 affine root-placement integration are
implemented. Duplicate clip names, damaged-triangle recovery and broader
application writer retirement remain open. The existing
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
