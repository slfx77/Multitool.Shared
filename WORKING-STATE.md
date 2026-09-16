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

## Current increment: native reimport of AWE GLB effects

AWE `d1c5a61` retains Shared pin `2cdca43`. Its older GLB exports now restore
sky, billboard, flipbook, additive-blending and full-matrix animation semantics
after Shared's standard import. The application adapter supplies typed shared
contracts; pose evaluation, rendering and playback continue using Shared.
Matrix keys preserve shear, scale, exact clip/node identities and their original
interpolation, with a 128 MiB additional decode budget. Original GLB bytes remain
unchanged for export. The model thumbnail recipe advances to v8 to invalidate
cached appearances produced before this correction.

| Checkout | Current source | Active files |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `d1c5a61`, `migration/foundation-integration-v1`; Shared pin `2cdca43` | `AweGlbMetadataAdapter`, `AweGlbMatrixAnimationReader`, `AweGlbMatrixAccessorReader`, `AweFlipbookPlayback`, preview/thumbnail integration and focused tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `2cdca43`, `work/video-batch-v1` | Existing shared import, scene and rendering implementations; no source changes in this increment |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

`LegacyGlbAweBuild03` passes at `d1c5a61` with 26 existing warnings and zero
errors. `LegacyGlbAweTests02` passes all 69 focused checks: actual application
export/import, complete matrix poses, effects at independent forward/backward
clock samples, duplicate placements, original-byte retention, malformed and
unsupported metadata, bounded allocation, cancellation and existing GLB/flipbook
regressions. Initial build/test failures remain in their receipts; the final
fixture fixes duplicate armature names rejected by the existing SharpGLTF writer,
without altering its animation curves or assertions.

`LegacyGlbGuiBuild01` passes at the same source and pin with 13 existing warnings
and zero errors. Actual `LegacyGlbModelsGui03` captures visibly show red → green →
red at 0.25/0.75/0.25 seconds. The repeated native viewport pixels are identical;
each colored frame has 17,861 matching pixels and no pixels of the opposite color.
Inspection returns exact posed-triangle hits for distinct node/occurrence 3 and 4,
both named `same`, with the correct GLB source. Camera/source remain retained,
the GLB hash is unchanged, and normal exit is zero with no remaining AWE process.
The overall GUI helper remains **failed**: foreground ownership changed after
the third exact-owned WGC capture, before the final repeat-inspection click.
That last click is unverified; the existing images were reviewed offline without
another desktop run. Gui01/02 retain earlier helper scope/automation-ID failures.
The genuine application-exporter fixture occupies 4,036 bytes; no private corpus
or application payload was copied. Ignored receipts are under
`TestOutput/archive-waveform-20260914/LegacyGlb*` in the main Shared checkout.

## Retained previous increments

- AWE `ee340bd` / Shared `2cdca43`: owned bounded cabinet streams and registered
  `archive.extract` use shared ordering, staged publication and OMT file ranges.
  Existing CLI naming, overwrite, failures and partial-success behavior remain.
  Focused portable and actual compressed archive thumbnail/audio/export/source
  replacement checks passed; receipts are `CabinetStreaming*`.
- Shared `2cdca43` / AWE `096bf54`: authored Granny Raw/S3TC mips survive scene
  normalization, exact native upload and DDS-backed GLB with PNG fallback.
  Focused portable, seven GPU cases and actual Models interaction passed.
  Receipts are `AuthoredMip*`; original compressed block retention and verified
  private multi-mip Granny fixtures remain open.

## Next work and operating constraints

Continue AWE's remaining rendering adapters, domain workflows and executable
operations. Shared's separate versioned `multitool*` GLB metadata import, legacy
writer retirement, proprietary Granny textures, broader corpus fidelity and
release gates remain open. This increment does not establish full private-corpus
or cross-platform release acceptance. Advance to the next application only after
AWE's applicable integration gates pass.

Use focused checks at meaningful component boundaries; do not replay unrelated
accepted probes. Earlier detailed working-state narratives remain in Git.
Use ordinary Git checkpoints. Routine full backups, new clones/worktrees and
payload copies remain suspended. Keep private corpora external. Main's preexisting
`src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` deletion remains untouched.
Builds use the maintained coordinator; its default 4 GiB admission remains.
The owner-authorized verification override is separate. No public pushes, hosting
changes, packages or releases are part of this increment.
