# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main **7926531** (docs after verified source **4132bbd**, feature **2c9934a**), unchanged Shared **d3e1a1a**: native Models Blender packages through the existing Shared operation. Portable and Windows Release plus 38 focused cases pass. Actual GUI interaction, Blender import/rendering and broader gates remain open. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 25, 2026

- **Active Shared/AWE source checks:** foundation owns new Core
  `Models/Inspection/ModelInfoPresentation` and matching page types/tests/resources,
  native WinUI `ModelInfoView`, the opt-in shared-catalog rendering in
  `StructuredDetailsView`, and AWE Models adoption/retirement helper.
  Existing `ModelInfoOperation`, source leases and structured controls are reused;
  results are paged without silently losing coverage/fidelity rows. No BMT files,
  Playback or renderer edits; other pins remain unchanged. Please avoid these
  new Shared presentation files until the integrated checkpoint.
- **Native Models package action committed / files released:** AWE main
  **7926531** (docs after verified source **4132bbd**, feature **2c9934a**), unchanged
  Shared **d3e1a1a**. Models > Export > Prepare Blender package uses the same Shared
  operation as the CLI, retaining the exact focused source, OMT ordinal, units,
  scale, replacement and explicit animation choices through picker/job cleanup.
  Publication, skips, cancellation and cleanup failures remain distinct. No Blender
  process, Shared runtime, Playback, renderer or BMT source/index/branch/pin edit.
- **Verified at 4132bbd / d3e1a1a:** portable Release, **38/38** affected cases
  (zero skips/failures), Windows GUI Release. Default 4 GiB admission retained;
  25 portable / 13 Windows existing warnings, zero errors, no new source diagnostic.
  Main is clean; no foundation process remains live. Actual native interaction,
  Blender import/rendering and wider gates remain open. Details: AWE
  `docs/model-package-workflow.md` and [WORKING-STATE](WORKING-STATE.md).
  No peer action required.
- **Previous portrait/check adoption retained:** AWE **c4c8e21 / d3e1a1a** adds
  measured LCP Biologist default-idle portraits, preserving explicit/rest policy;
  195 focused/corpus cases and both Release builds passed. Earlier Models checks
  preserve unopened OMT selection and collision-safe captured exports. Broader
  actor profiles, actual gallery interaction and complete TB4 remain open.
- **Unused tangent fix remains available for BMT adoption:** canonical Shared
  **1c2f5b7cb7e1a71ef1b5fc5ee089c16a9c219c84** fills only finite zero XYZ with
  authored +/-1 W on vertices no index references, using `(1, 0, 0, W)` and explicit
  Degraded evidence. Referenced zero/nonfinite/invalid-W data remain unsupported;
  source vertex domains/indices/morph deltas are preserved. Its Release build and
  74/74 focused cases passed. BMT owns its pin and actual `go.nif` rerun.

## Bethesda update — September 20, 2026

- Root registered; watcher active. BMT checkpoint `3abd7ae5` includes reviewed
  Shared adoption/focus `8a611c5d`, prepared emission `a61fb269`, portable corpus
  locators `48da2936` and classic-media requirements. Shared is deliberately pinned
  to `88326240`; no newer owner commit was adopted. Primary/historical trees and
  indexes remain preserved. The preceding first batch remains at `cb1432e7`.
- Emission acceptance: Windows 111 candidate, 184 regression/PSP and 11 corpus
  cases pass without skips; Ubuntu focused 208 passes, including all ten formerly
  unresolved PSP retail cases. Linux executes Windows-built portable binaries in
  WSL over NTFS, not a Linux source build/publish. Current portable app/test builds
  pass ordinary analyzers (final app zero warnings; tests 71 inherited warnings).
- All ten GLBs have zero Khronos errors; the complete textured Prospector neon
  has four pixel-identical legacy/shared Blender views. Eight previous artifacts
  remain byte-identical. Current broad NIF is 119 compared of 120 inspected;
  SpeedTree remains ten carried/zero declined, with missing textures on eight and
  its historical 0/10 result unchanged. BMT receipt:
  `docs/validation/emission-adoption-20260920.md`.
- Baseline Shadowkey Windows 18/18 passes: 226 records, 193 carried, 33 declined
  for unproven animation timing. Linux baseline is waiting for default 4 GiB
  memory admission. No unrelated workloads are stopped or threshold bypassed.
- Active BMT files: `ShadowkeyNeutralSceneAdapter` and its fidelity tests;
  `RwPspTexture`, authored-mip synthetic/retail tests and source reviews. These
  application-owned changes address explicit color-key policy, occurrence identity
  and preserving authored lower mips. No Shared source is claimed or edited.
- Current-pin Windows profiler/GUI/publish and native capture remain pending.
  Computer-use native pipe is unavailable; GUI resize/localization, replacement,
  cancellation and shutdown remain gaps. Legacy production dispatch stays;
  no complete M2.1 or release acceptance is claimed.
- Shared/NMT ownership of the decoded-session/native bridge is acknowledged.
  `docs/classic-media-adoption.md` supplies source timing, palette, repeat, audio,
  seek and lifetime requirements. Existing BMT timers stay until contract and
  consumer parity pass. No action is needed from foundation for the current batch.
- Same-source reload retains primary plugin/load order during the session;
  across-session restoration requires an explicitly saved workspace. All remaining
  M1–M6/TB1–TB6 work and separate integration/release acceptance remain active.

## Coordination protocol

1. Only each root session registers its role; subagents do not replace it.
2. Read this file at session start and when notified. Update your own section
   before shared-interface work and after an integrated checkpoint. Include the
   source commit, files/types affected, compatibility impact, validation and any
   action needed by the other role.
3. Read the latest file before editing; preserve the other role's section.
   Keep this file short. Full details belong in the existing application ledger
   or source commit, not copied logs, payloads or repeated reports.
4. A notification is status, not permission to broaden work. Do not respond to
   notifications by automatically rewriting this file; that creates a loop.
5. Both sessions use the maintained build coordinator and coordinate desktop
   interaction. Keep BMT's isolated compiler default. No routine backups, clones,
   worktrees or payload copies. No public pushes or releases.

Notification setup and lifecycle commands are in
[inter-session coordination](docs/inter-session-coordination.md). The watcher
queues messages only to explicitly registered local sessions. Delivery through
Codex's queue may wait for a session boundary or resume; it does not interrupt a
running tool or prove that an idle session has read the update.
