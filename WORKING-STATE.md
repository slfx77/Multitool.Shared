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

## Current increment: bounded carving and merged TSV export

AWE `bea228f` deliberately adopts Shared `bdb9cd8`. CLI carving now opens one
container handle, uses the bounded mixed-asset scanner, and routes each recovered
range through registered `archive.export-recovered`. Raw WAVE/shape outputs use
Shared staged stream copying. Recovered canvases decode their exact source range
and use the shared PNG exporter. The source handle and owner cursor remain valid
until the operation drains. The CLI keeps its options, names, filtering, counters
and output layout; access-denied item outputs are now reported as failures while
later outputs continue. Earlier successes remain intact.

Merged TSV now streams one parsed table at a time from one source enumeration
through Shared generated-stream publication. Its header, fields, relative names,
current-culture indices, tab replacement, LF rows and strict UTF-8/no-BOM encoding
remain compatible. Legacy `TsvRows` uses the same serializer. There is no merged
StringBuilder or retained collection of parsed tables. Individual script input
files and their parsed tables still materialize; this does not complete every
reader's buffering work. TSV destination/write failures can arise during the
source pass; completed independent text/JSON outputs remain, and any earlier TSV
file survives cancellation or failure.

Shared PNG publication now delegates to `StagedStreamExport.WriteGeneratedAsync`
instead of maintaining another temporary-file/flush/replacement/cleanup sequence.
PNG encoding and borrowed pixel ownership remain unchanged. ImageSharp's retained
compressed IDAT buffer is still documented; this is not a constant-memory encoder.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `bea228f`, `migration/foundation-integration-v1`; Shared pin `bdb9cd8` | `CarveCommand`, `ScriptCommand`, `AweOperations`, `CarvedAssetExportOperation/Request`, `ScriptTableExport` and focused tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `bdb9cd8`, `work/video-batch-v1` | `PngExporter` and publication tests |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. BMT and other consumer
pins remain untouched. No new backup generation, clone, worktree or payload copy.

Next related implementation: the AWE image catalog and OMT texture-source cache.
`CanvasCatalog.Scan` still loads whole OMT files for header facts, and
`TextureSourceCache` retains a container's bytes. Reuse the bounded OMT/canvas
readers while preserving preview/job ownership and source replacement. All
remaining M1–M6/TB1–TB6 work remains active.

## Verification

Shared `bdb9cd8`: portable Release build and all seven PNG exporter checks pass.
The build reports 95 existing warnings and none in changed files. Tests include
actual encoding failure/cancellation after staging begins, earlier-destination
preservation, temporary cleanup and borrowed pixel ownership
(`SharedPngPublication*`).

AWE implementation `4c2da83`: all 93 affected checks pass, with the existing
external Jimmy Neutron corpus explicitly enabled; no exclusions or skips.
Checks cover CLI options/results, exact raw and PNG output, partial output failure,
source-handle/cursor ownership, single-pass TSV formatting and failure preservation,
and the 4 MiB carving allocation bound. Final `bea228f` changes only iterator
comment placement and asynchronous test setup. Its seven affected tests pass
again; final portable Release build passes with the prior 26 warnings and none
in changed files. Final Windows GUI Release build also passes with the prior
13 warnings and none in changed files. Both implementation checkouts are clean.
Iterator documentation is retained in containing-method XML remarks with local
comments because the C# compiler rejects XML documentation on local functions.

Receipts are `AweCarveTsv*` and `SharedPngPublication*` under main's ignored
`TestOutput/archive-waveform-20260914/`. No new desktop interaction, Linux/macOS
or release acceptance is claimed.

## Retained previous increments

AWE `3e4d13f` / Shared `3a69e17` moved explicit Audio recovery to bounded reads,
extracted the shared borrowed binary reader and adapted OMT/WAVE/canvas/shape
parsers. Mixed-asset boundaries, duplicate/silence flags and source leases remain.
Shared passed 24 focused checks; AWE passed 124 with the corpus enabled, then 36
after analyzer cleanup. Portable/GUI builds passed with prior 26/13 warnings
(`BoundedRecoveryCore*`, `AweBoundedRecovery*`).

AWE `544479b` / Shared `d6d9a22` moved script/table text, JSON and captured TSV
exports to shared generated-stream publication. Table JSON streams per row; GAM
JSON retains one temporary entity tree; GUI and CLI retain output compatibility.
Shared passed 53 tests with one privilege skip; AWE passed 84 with seven explicit
corpus exclusions. Both Release builds passed (`GeneratedExportCore*`,
`AweStagedScript*`). Merged TSV still retains its preassembled string.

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
