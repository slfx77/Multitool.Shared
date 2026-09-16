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

## Current increment: shared native GLB metadata import

Shared `8babd80` implements the version-one metadata written by its own exporter:
node presentation, additive materials, full rest matrices, matrix animations and
presentation clocks. Import restores exact source clip ordering independently of
duplicate names and standard animation indices. It retains shear, singular
scale, repeated matrix keys, all four matrix interpolation policies, source
metadata and complete material channels. Known metadata obeys the existing
allocation/collection limits and cancellation. Malformed associations and
unsupported policies/revisions fail explicitly.

AWE `c3a8aa5` adopts the exact shared pin through its existing native preparation
path; original GLB bytes remain unchanged for export. The thumbnail recipe
advances to v9. Other applications retain their previous pins.

| Checkout | Current source | Active files |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `8babd80`, `work/video-batch-v1` | `GlbNativeMetadata`, `GlbNativeNodeReader`, `GlbNativeAnimationReader`, `GlbNativePresentationReader`, existing import integration and focused tests |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `c3a8aa5`, `migration/foundation-integration-v1`; Shared pin `8babd80` | Shared pin, `ModelThumbnailSource`, `NativeSharedGlbPresentationTests` |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Verification

`SharedNativeGlbTests01` passes all 115 affected shared import/export checks at
`36362ca`. Final Shared `8babd80` differs only by hoisting test protocol names;
`SharedNativeGlbBuild02` passes with 95 existing diagnostics and zero errors.
No new diagnostics remain in the changed shared files.

AWE `SharedNativeGlbAweBuild02` passes at `c3a8aa5` with 26 existing warnings
and zero errors. `SharedNativeGlbAweTests02` passes all 47 focused consumer and
existing GLB/flipbook cases. The initial fixture's unsupported empty clip was
replaced by a valid standard transform clip; duplicate names, source ordering
and full matrix/skin assertions remain intact. `SharedNativeGlbGuiBuild01` passes
at the same source and pin with 13 existing warnings and zero errors.

Actual `SharedNativeGlbModelsGui02` and visual inspection pass. The shared-exported
fixture changes red → green → red at 0.25/0.75/0.25 seconds; repeated viewport
pixels are identical. Exact posed-triangle picks return node/occurrence 3 → 4 → 3
despite equal names, with the correct source. Navigation deactivates playback and
retains the model/camera on return. Source bytes are unchanged, normal exit is
zero, settings restoration reports no errors, and no AWE process remains.
Gui01 records a capture-helper foreground failure, not a product failure. Gui02
uses exact-owned read-only WGC capture without requiring foreground focus;
mouse actions retain their ownership/focus checks. The fixture is 5,540 bytes.

Ignored receipts are under `TestOutput/archive-waveform-20260914/SharedNativeGlb*`
in the main Shared checkout. No private corpus or application payload was copied.

## Retained previous increments

- AWE `d1c5a61` / Shared `2cdca43`: AWE's historical GLB metadata adapter preserves
  legacy effects and matrix animation. All 69 focused cases and Windows build pass.
  Actual red/green/red captures have identical repeated viewport pixels; exact
  picks distinguish same-name occurrences 3 and 4. The complete helper remains
  failed after foreground changed before its final repeated pick. Those narrower
  observations remain valid; receipts are `LegacyGlb*`.
- AWE `ee340bd` / Shared `2cdca43`: owned bounded cabinet streams and registered
  `archive.extract` use shared ordering, staged publication and OMT file ranges.
  Focused portable and compressed archive GUI checks passed (`CabinetStreaming*`).
- Shared `2cdca43` / AWE `096bf54`: authored Granny Raw/S3TC mips survive scene
  normalization, exact native upload and DDS-backed GLB with PNG fallback.
  Focused portable, seven GPU cases and Models interaction passed (`AuthoredMip*`).

## Next work and operating constraints

Continue AWE's remaining rendering adapters, domain workflows and executable
operations. Legacy writer retirement, proprietary Granny textures, original
compressed block retention, broader corpus fidelity and release gates remain
open. This increment does not establish full private-corpus or cross-platform
release acceptance. Advance to the next application only after AWE's applicable
integration gates pass.

Use focused checks at meaningful component boundaries; do not replay unrelated
accepted probes. Earlier detailed working-state narratives remain in Git.
Use ordinary Git checkpoints. Routine full backups, new clones/worktrees and
payload copies remain suspended. Keep private corpora external. Main's preexisting
`src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` deletion remains untouched.
Builds use the maintained coordinator; its default 4 GiB admission remains.
The owner-authorized verification override is separate. No public pushes, hosting
changes, packages or releases are part of this increment.
