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

## Current increment: staged script and table export

AWE `544479b` adopts Shared `d6d9a22`. Script/table text, JSON and captured TSV
exports now use Shared's generated-stream publication instead of writing directly
to the destination. Cancellation, serialization errors and publication failures
leave earlier output intact. GUI and CLI share the same implementation; the CLI
now forwards its cancellation token through serialization and publication.

Shared's new `StagedStreamExport.WriteGeneratedAsync` reuses the existing copy
writer's staging, flush, validation, replacement and cleanup implementation. It
allows seekable encoders to finalize headers and reports final file length.
Table JSON streams per row; GAM JSON retains only one temporary entity tree.
Their encoded buffering flushes at 64 KiB plus the largest row/entity. Plain table
text streams without building its joined string. Parsed source models and the
CLI's preassembled merged TSV remain retained; this does not complete all buffering
work. Names, JSON fields/order, duplicate-property behavior, named floats, UTF-8
encoding and line endings are unchanged.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `544479b`, `migration/foundation-integration-v1`; Shared pin `d6d9a22` | `ScriptExportOperation`, `ScriptTableExport`, `GamJsonWriter`, Script/GAM CLI callers and publication tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `d6d9a22`, `work/video-batch-v1` | `StagedStreamExport` and generated-export tests |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. BMT and other consumer
pins remain untouched. No new backup generation, clone, worktree or payload copy.

## Verification

Shared `d6d9a22`: portable Release build passes with 41 existing warnings and no
changed-file diagnostics. Export tests pass 53/54; the remaining symbolic-link
case skips because this Windows process lacks the privilege. Ten new cases cover
generation, exact bytes/length, backpatching, cancellation, failure preservation,
replacement permission, stream disposal and staging cleanup. Ordinary copied and
hash-verified export regressions also pass (`GeneratedExportCore*`).

AWE `544479b` / `d6d9a22`: final portable Release build passes with the prior 26
warnings. All 84 runnable operation/presentation checks pass; seven corpus checks
were excluded by explicit-test filtering, not reported missing or passed.
Six new cases verify real publication failures/cancellation and established
JSON/text bytes. Final Windows GUI Release build passes with the prior 13 warnings and no changed-file
diagnostics. Both implementation checkouts are clean. Receipts are
`AweStagedScript*` under main's ignored `TestOutput/archive-waveform-20260914/`.
No new desktop, corpus or platform-release acceptance is claimed.

## Retained previous increments

Shared `8832624` adds native emissive-strength rendering after the contract/GLB
work in `fb24416`. Its 49 admission tests, 16 actual GPU pixel cases, portable and
native gallery builds pass (`NativeEmissive*`); six payload assemblies match source,
all fences retire and the owned window/process exits normally. Lambert/PBR scaled
emission is supported in SDR; HDR output, bloom and BMT tone mapping remain separate.
The earlier contract/GLB checkpoint passes 171 focused checks (`SharedEmissive*`).

AWE `0f91361` / Shared `2460226` routes compatible rigid worlds and verified Granny
bind projections through the shared writer. Original native matrices/limitations,
full file influences, morphs, scene order and provenance remain intact. All 314
affected tests and both Release builds pass (`AweRestProjection*`, 26/13 warnings).

AWE `e9b7d09` / Shared `2460226` moved missing/excess skin and morph export rows to
the shared writer, retaining complete available influences, original-row provenance
and authored empty-morph timing. Its 295 affected tests and both Release builds
passed with the prior 26/13 warnings (`AweAttributeDefaults*`).

AWE `177cf7b` / Shared `2460226` moved eligible extended-skin browser previews to
the shared writer after palette-specific four-slot projection. Rigid/skinned
morph behavior, clip ordering and matrix-name errors remained compatible. All 286
affected tests and both Release builds passed (`AweBrowserSkin*`).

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

Continue AWE's remaining concrete buffering and operation adoption, beginning
with `AudioTab.RecoverReferences`: explicit audio recovery still reads the entire
container before `OmtCarver.Carve`. Preserve mixed-asset carving, skip boundaries,
duplicate/silence classification, cancellation and the retained source lease.
The CLI's merged TSV assembly also still retains the complete output string.

Remaining writer gates include malformed/unsupported data and retained test
oracles; current readers do not produce unskinned skeletal clips. Do not remove
these gates by weakening fidelity checks. Higher-degree Granny 1 scale/shear still
needs verified interpolation evidence. Broader rendering/domain workflows,
consumer integration and release acceptance remain unfinished.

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
