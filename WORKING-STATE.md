# Current implementation work

Updated September 16, 2026. The completion goal is active. All six milestones,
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

## Current increment: AWE shared matrix-animation preview export

AWE `ce232bb` uses the existing Shared matrix writer for supported Granny previews.
`AweGltfMatrixMetadata` projects the retained viewer's metadata aliases over the
same binary accessors; no duplicate key encoder or animation buffers are added.
Native import verifies matching dual declarations and retains canonical source clip
order, including matrix-only clips before mixed standard/matrix clips. It rejects
conflicting durations, associations, targets, accessors, fields and interpolation.
Exact JSON duration comparison rejects values that would merely round to the same
float. Cancellation covers metadata scans and publication.

The existing disk path remains because Shared's strict interchange policy requires
an explicit matrix-extension fallback. Unsupported rest matrices, extra skin
influences, multiple scenes and other compatibility gates also remain. Blank clip
names, matrix targets with TRS state and implicit morph `idle` collisions preserve
existing rejection behavior. This is consumer adoption, not full writer retirement.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `ce232bb`, `migration/foundation-integration-v1`; Shared pin `0958895` | `GltfModelExporter`, `AweGltfMatrixMetadata`, `AweGlbMatrixAnimationReader`, `AweGlbMatrixAliasValidator`, new matrix export tests and preserved legacy-only fixture preparation |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `0958895`, `work/video-batch-v1` | No shared source changes needed for matrix preview adoption |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

AWE Release and all 123 affected tests pass at `ce232bb` / `0958895`, with no skips.
The build has 26 existing warnings and zero errors. The first run also passed;
final changes simplify two metadata scans to resolve new analyzer warnings.
The focused suite compares actual exported/reopened skin positions and joint
matrices at forward, backward and repeated times; checks equal, negative and
out-of-interval knots; validates original binary-accessor identity and clip order;
and preserves legacy disk output, malformed-input rejection and export jobs.
Legacy-only tests strip optional canonical metadata while keeping actual exported
binary accessors, so the old importer remains exercised separately.

The Windows GUI Release build passes at the same source/pin, with 13 existing
warnings and zero errors. No new desktop or retained-browser rendering parity
claim is made for this metadata-processing increment. Shared source
is unchanged and its earlier checks were not repeated. Receipts are
`AweMatrixExport*` under main's ignored `TestOutput/archive-waveform-20260914/`.
No private corpus, application payload, backup generation or worktree was copied.

## Retained previous increments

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

Continue removing the application writer: add an explicit shared interchange
intent for matrix sidecars while retaining strict ordinary interchange and valid
standard bind geometry. Reject unsupported rest matrices under that disk policy;
preserve AWE's disk additive-artwork preparation and actual skin poses. Then close the remaining rest-matrix,
scene-union, influence and recovery compatibility work. Preserve successful
outputs, source identities and current CLI behavior. Continue remaining AWE
rendering/domain workflows and executable operations; its migration is unfinished.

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
