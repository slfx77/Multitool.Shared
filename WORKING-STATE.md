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

## Current increment: AWE shared GLB export adoption

Shared `0891fcf` owns the extracted position-grouped GLB normal smoother. AWE
`3ad5f84` removes its copy, pins Shared, and routes ordinary single-scene OMT and
Granny models through the existing shared scene writer, alongside ASE. Hierarchy,
mesh instances, skins and standard animation retain their indexed identities.
Viewer and disk-export entry points retain their names and output conventions.
Cancellation now reaches shared adaptation, triangle counting, graph construction
and smoothing.

The compatibility writer remains for effects/additive-image policy, full native
matrices, extra skin-influence sets, multiple source scenes, repeated animation
keys, duplicate clip names and damaged-triangle recovery. These are explicit
remaining migration work, not completed shared adoption. Native previews still
retain all skin influences. The owned smoother uses 0BSD with scoped provenance;
SharpGLTF's separate notices remain.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `0891fcf`, `work/video-batch-v1` | Shared `GltfNormalSmoother`, its tests, Models provenance/README and ownership ledger |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `3ad5f84`, `migration/foundation-integration-v1`; Shared pin `0891fcf` | `GltfModelExporter`, deleted local smoother, OMT XML reference, `SharedGltfExportTests` and Shared pin |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

Shared Release and all 18 focused smoothing/export tests pass at `0891fcf`.
The build has 95 existing warnings and zero errors. Tests check actual accessor
bytes, UV/index preservation, duplicate weighting, position quantization,
opposing normals, primitive isolation and pre-cancellation. Bounds maintenance
after in-flight cancellation is source-reviewed, not experimentally established.

AWE Release and all 92 affected tests pass at `3ad5f84` / `0891fcf`, with no skips.
The build has 26 existing warnings and zero errors; no new diagnostics remain in
the changed exporter or tests. Production GLBs are reopened and sampled to compare
world positions, hierarchy/instances, skin deformation and standard animation.
Coverage also retains ASE, OMT effects, legacy/shared GLB import, recovery behavior,
prepared models and executable export jobs. The first run's single new assertion
failure came from assuming fixed skin-slot order; the corrected test checks the
actual joint-to-weight association. Windows GUI Release also passes at the same
source and pin, with 13 existing warnings and zero errors.

Ignored receipts are `SharedExportSmoothing*` and `AweSharedExport*` under main's
`TestOutput/archive-waveform-20260914/`. No private corpus or application payload
was copied. This increment has no new desktop interaction claim.

## Retained previous increment

AWE `c3a8aa5` / Shared `8babd80` completed shared native GLB metadata import:
115 shared checks, 47 consumer checks and Windows Release passed. Actual
`SharedNativeGlbModelsGui02` showed red/green/red playback, identical repeated
viewport pixels, distinct exact picks for equal-name occurrences, retained
source/camera and playback deactivation on navigation. Those observations remain
tied to that source. Earlier archive streaming, authored mips and legacy GLB
adapter results remain in the application ledger and Git history.

## Next work and operating constraints

Continue AWE's remaining export compatibility adapters, rendering/domain workflows
and executable operations. Full legacy-writer retirement, proprietary Granny
textures, original compressed block retention, broader corpus fidelity and release
gates remain open. Advance to the next application only after AWE's applicable
integration gates pass. Current portable tests ran on Windows; Linux/macOS release
validation remains separate.

Use focused checks at meaningful component boundaries; do not replay unrelated
accepted probes. Use ordinary Git checkpoints. Routine full backups, new
clones/worktrees and payload copies remain suspended. Keep private corpora external.
Main's preexisting `src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` deletion
remains untouched. Builds use the maintained coordinator; its default 4 GiB
admission remains, with the owner-authorized verification override separate.
No public pushes, hosting changes, packages or releases are part of this increment.
