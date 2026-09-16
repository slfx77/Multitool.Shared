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

## Latest completed increment: authored texture mip levels

Shared `2cdca43` and AWE `096bf54` are committed. The final AWE Windows
payload uses those exact commits; portable checks use `cb8875d` before the
Windows-only capture cancellation followup. Shared now retains immutable
encoded authored lower levels, checks dimensions and bounded payloads, and
uploads the exact pixels to the existing native renderer. Color/data roles share
one authored texture allocation with separate sRGB/UNORM views. Partial chains
remain partial; source levels are never replaced with generated averages.

AWE's Granny Raw/S3TC reader retains every first-image mip. The existing base PNG
extraction stays unchanged. Only textures with authored lower levels acquire
explicit mip filtering; existing atlas defaults remain. Active preview and CLI
cancellation reach embedded decoding, and the model-thumbnail recipe invalidates
older cached appearances.

The existing GLB exporter embeds an RGBA8 DDS alternative with a PNG fallback;
the shared importer restores its authored levels. This retains decoded pixels,
not original compressed blocks. Canonical two-dimensional RGBA8 is supported;
other DDS encodings, cubes/arrays, alternate alpha interpretation and unsupported
precision fail explicitly. DDS-aware consumers are required to use authored lower
levels; ordinary PNG fallback consumers retain the top image.

| Checkout | Current source | Files in this increment |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `2cdca43`, `work/video-batch-v1` | Core `SceneImage`/mip contracts; Media DDS codec and GLB import/export; native texture admission/upload; focused tests and Gallery probe |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `096bf54`, `migration/foundation-integration-v1`; Shared pin `2cdca43` | Granny reader/loader/export cancellation, `ModelTexture`, `ModelNeutralSceneAdapter`, `ModelPreviewBuilder`, thumbnail recipe and focused tests |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Main does not yet contain all implementation-branch source. Use the checkouts
above for current application and shared implementation. Core, Media, WinUI and
DevTools are projects in the Git-tracked Shared repository.

## Current verification

- Shared locked Release builds pass. Focused checks: Core 32, Media 46, native
  admission 34; no failures. Existing warning counts are 41, 69 and zero.
- AWE `AuthoredMipAweBuild02` passes at `cb8875d` with 26 existing warnings and
  zero errors. `AuthoredMipAweTests02` passes 25 checks; three existing explicit
  private-corpus loader tests were not requested. No new diagnostic remains.
- The initial AWE build/test at `6b878b1` passed. Its seven new diagnostics were
  corrected by forwarding one remaining CLI token and replacing unsupported XML
  comments on local test functions with documented private fixture methods.
- `AuthoredMipGalleryBuild01` passes with five existing warnings and zero errors.
  `AuthoredMipPixels01` passes seven analytic GPU captures on RTX 4080: authored
  intermediate/tail colors, data interpretation, shared color/data storage,
  level-zero sampling, and odd/thin dimensions. Readback fences complete, the
  process exits normally and graphics leases reach zero.
- Final `AuthoredMipGuiBuild02` passes at `096bf54` with 13 existing warnings
  and zero errors. The previous build exposed capture cancellation forwarding,
  which this checkpoint corrects. `AuthoredMipModelsGui01` passes on the exact
  final payload: the screenshot visibly shows the purple authored terminal mip,
  selection/request/camera survive Settings, the source remains unchanged and
  normal exit leaves zero graphics leases and no owner cleanup failures. The
  screenshot was inspected; no helper correction or product change was needed.

Existing ignored receipts are under
`TestOutput/archive-waveform-20260914/AuthoredMip*` in the main Shared checkout.
The generated DDS-backed GLB is 2,592 bytes. Evidence is synthetic reflected
Granny data plus exact GPU pixel expectations; a private Granny fixture with
verified multiple mip levels has not yet been established.

## Next work and operating constraints

Continue AWE's remaining native texture/game rendering adapters and
executable-operation adoption. Original
compressed DDS/block retention, proprietary Granny textures, remaining domain
workflows, broader corpus fidelity and release gates remain open. Advance to the
next application only after AWE's applicable integration gates pass.

Use focused checks at meaningful component boundaries. Do not replay accepted
unrelated probes. Current inherited acceptance and outstanding details remain in
the workflow/component ledgers; the longer earlier working-state narrative is
preserved in Git at `3a2bf6d:WORKING-STATE.md`.

Use ordinary Git checkpoints. Routine full backups, new clones/worktrees and
payload copies remain suspended. Keep private corpora external. Main's preexisting
`src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` deletion remains untouched.
Builds use the maintained coordinator; its default 4 GiB admission remains.
The existing owner-authorized verification override is separate. No public pushes,
hosting changes, packages or releases are part of this increment.
