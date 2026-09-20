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

## Current increment: native emissive strength

AWE `0f91361`, retaining Shared `2460226`, routes compatible rigid world placements
and explicitly repaired Granny binds through the shared writer. Rigid browser/CLI
projection preserves composed geometry, instances, morph timing, first-visit scene
order and inherited sky; original hierarchy remains in provenance and exact native
file output. Nonportable emitted world matrices retain their existing failures.

Granny export clears only the unresolved-bind limitation proven resolved by its
actual projected skeleton and inverse palette. Source limitations and unrelated
unsupported behavior remain intact. Complete file influences are preserved; the
retained browser still uses its explicit four-slot policy. Source data and separate
successful caches remain unchanged. The application writer is not fully retired.

Shared `8832624` now renders `SceneMaterial.EmissiveStrength` by scaling linear
emissive RGB before sRGB texture sampling. Lambert and metallic-roughness materials
support zero, fractional and above-one strength. The existing SDR target clamps
final radiance; HDR output, bloom and Bethesda tone mapping are separate work.
The underlying contract, GLB extension and validation from `fb24416` remain intact.
BMT source and pin remain owned by its separate session; no consumer pin moved.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `0f91361`, `migration/foundation-integration-v1`; Shared pin `2460226` | `AweRigidExportProjection`, `GrannyBindCompatibility`, `GltfModelExporter` and focused rest/bind tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `8832624`, `work/video-batch-v1` | `SceneRenderer`, native material admission/tests, emissive GPU probe and admission documentation |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

AWE's portable and Windows GUI Release builds and all 314 affected tests pass at
`0f91361` / `2460226`, with the prior 26/13 warnings, zero errors and no skipped
tests. Added cases verify composed world points, morph playback,
instance/scene ordering, presentation, combined attribute/geometry recovery,
actual reader bind projection, complete file weights, source/cache retention,
malformed projection evidence and cancellation.
Receipts are `AweRestProjection*` under main's ignored
`TestOutput/archive-waveform-20260914/`. Shared source and its earlier checks are
unchanged for the AWE checkpoint; unrelated suites were not repeated.

Shared `fb24416` passes 27 Core material, 107 Media import/export/additive and 37
native material-admission tests (171 total, no skips), with all three portable
Release builds passing. Builds report 41/69/0 warnings respectively, with none in
the changed files. Receipts are `SharedEmissive*` in the same ignored directory.
That earlier checkpoint did not claim native shader acceptance.

Shared `8832624` passes all 49 affected native material-admission tests, the portable
Release build (26 existing dependency warnings) and the native ControlGallery
Release build (five existing warnings). No warnings occur in changed files.
`NativeEmissivePixels01` passes 16 actual production-renderer captures on the RTX
4080, each checked at 16 pixels against independent sRGB expectations. Cases cover
both lighting models, zero/fractional/default/above-one strength, mapped/unmapped
emission and the maximum finite multiplier with SDR clamping. All native fences
completed; both mounted surfaces and all leases were released, and the owned
window/process exited normally. Six payload assemblies passed source/PDB checks.
Receipts are `NativeEmissive*` in the same ignored directory. This establishes
shared synthetic material rendering, not consumer or private-corpus parity.

Both implementation checkouts are clean. No private corpus, application payload,
backup generation or worktree was copied. AWE's varying higher-degree Granny 1
scale/shear remains unsupported: current fixtures do not establish its interpolation
semantics. The remaining writer, rendering and domain work stays in the full plan.

## Retained previous increments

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

Continue removing the application writer for remaining unsupported animation and
compatibility policies. Production readers all declare an explicit supported producer;
Generic currently provides a retained writer oracle in tests. Compatible rigid
world placements and verified projected GR2 binds now feed Shared, alongside
attribute defaults and four-slot browser projection. Preserve successful outputs, source identities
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
