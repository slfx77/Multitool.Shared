# Current implementation work

Updated September 15, 2026. The completion goal is active. All six milestones,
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

## Current increment: shared effect export and additive interchange

Shared `0958895` implements `SceneAdditiveInterchange`: the established
brightness-as-alpha disk approximation now preserves original images, authored
mip levels and material bindings without changing preview artwork. AWE `8de7319`
sends ASE/OMT/Granny sky, billboard, flipbook and additive effects through the
shared scene writer, preserving skins and standard animation. Its small metadata
adapter emits the aliases required by the retained viewer. Native import rejects
conflicting aliases and preserves canonical fields absent from partial aliases.
Export admission is separate from viewport framing requirements.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `0958895`, `work/video-batch-v1` | `SceneAdditiveInterchange`, `PngExporter`, focused tests and Media README |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `8de7319`, `migration/foundation-integration-v1`; Shared pin `0958895` | `ModelNeutralSceneAdapter`, `GltfModelExporter`, `AweGltfPresentationMetadata`, `AweGlbMetadataAdapter`, focused effect/legacy tests and Shared pin |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

Shared's 23 focused additive/image/mip checks pass at `dddf751`. Final `0958895`
only adds test cancellation arguments and builds with 95 existing warnings and
zero errors. Tests cover source immutability, duplicate image identities, authored
mips, all material channels, PNG pixels, cancellation and metadata collisions.

All 130 affected AWE tests pass at `7d60550` / `0958895`. Production output is
reopened and sampled for world geometry, skin deformation, effect presentation,
forward/backward clocks, material pixels and metadata. Existing export jobs and
legacy-only imports remain covered. The first run's 12 failures were a new test
comparing raw clip extras against the importer's metadata envelope; the corrected
assertion still verifies the complete source extras. The build has 26 existing
warnings plus S1244 for intentional exact protocol-period comparison. Final
`8de7319` only documents and suppresses that narrow diagnostic; duplicate format
declarations require exact equality, not a tolerance for computed measurements.

Windows GUI Release passes at `8de7319` / `0958895`, with 13 existing warnings
and zero errors. Actual `AweEffectExportModelsGui03` passes: inspected captures
show red/green/red, identical repeated viewport pixels and exact posed-triangle
picks for occurrences 3/4/3 despite equal display names. Navigation stops/resets
playback, the model/camera survives the return, source bytes are unchanged and
normal exit/restoration report no errors. Earlier attempts failed the helper's
summary-label lookup; the final read records the exact owned peer and its visible,
enabled state while retaining identity/source/hit assertions. No application change
was needed for those helper failures. This is scoped effect acceptance, not full
rendering or additive-blend numerical parity.

Receipts are `SharedEffectExport*` and `AweEffectExport*` under main's ignored
`TestOutput/archive-waveform-20260914/`. No private corpus or application payload
was copied. The generated GUI fixture is 5,720 bytes from the actual AWE exporter.

## Retained previous increments

Shared `0891fcf` / AWE `3ad5f84` extracted normal smoothing and adopted shared
ordinary ASE/OMT/Granny exports: 18 shared and 92 consumer tests and Windows
Release passed. Shared `8babd80` / AWE `c3a8aa5` completed canonical native GLB
import: 115 shared and 47 consumer checks, Windows Release and actual effect
playback/inspection passed. Earlier archive streaming, authored mip and native
rendering evidence remains tied to its source in the workflow ledger and history.

## Next work and operating constraints

Next: route supported matrix-animation previews through Shared, project compatible
legacy metadata aliases using the same binary accessors, and reject conflicting
dual declarations without duplicating imported tracks. Preserve disk-export and
unsupported rest-matrix behavior until their separate compatibility work passes.
Extra skin-influence sets, multiple scenes, repeated keys, duplicate clip names,
damaged-triangle recovery and full legacy-writer retirement remain open, alongside
remaining AWE rendering/domain workflows and executable operations.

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
