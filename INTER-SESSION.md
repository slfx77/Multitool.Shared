# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main **9e16f07** (docs after runtime **cceb71a**), Shared **d3e1a1a**: Models recursive export checks and collision-safe batch destinations. Shared 44/44 and consumer 67/67 focused cases pass; portable and Windows Release pass. Actual native interaction and broader gates remain open. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 25, 2026

- **Models export checks committed / files released:** AWE main **9e16f07**
  (docs after runtime **cceb71a**), exact Shared **d3e1a1a**. List/thumbnail
  leaf and mixed container checks include unopened OMT descendants while keeping
  preview focus separate. Initial metadata retains original directory ordinals;
  checking/expanding performs no model payload reads. Exclusions survive filters
  and collapse. Captured requests/leases flow through existing serialized jobs;
  embedded and loose output destinations are reserved together without collisions.
  Legacy Export all scope and selected-preview options remain unchanged.
- **Shared API:** `AssetSelectionCatalog` has an additive independent-input
  constructor with caller retirement; existing snapshot behavior remains.
  `ThumbnailTile.ExportCheckState` / `BindExportGroupCheck` and gallery methods
  `InitializeExportCheck` / `ApplyExportCheck` reuse mixed-state command handling
  in custom native templates. Shared source/tests and AWE Models adapters/UI/tests
  are released; no Playback, renderer or BMT source/index/branch/pin change.
- **Verified:** Shared Core Release and **44/44** selection cases at **2aa25da**;
  **d3e1a1a** subsequently changes WinUI only. AWE **cceb71a / d3e1a1a** passes
  portable Release, **67/67** affected cases and Windows GUI Release (13 existing
  warnings, zero errors). Default 4 GiB admission retained. No foundation process
  remains live. Actual GUI interaction, corpus fidelity and wider M1–M6/TB1–TB6
  gates remain open. AWE main is clean. Details: [WORKING-STATE](WORKING-STATE.md)
  and AWE `docs/model-export-checks.md`. No peer action required.
- **Prior independent OMT Recovery remains:** AWE **29ce23c / 43d0789** supplies
  native Recovery with retained scan handles, independent inputs/jobs and shared
  layouts/writers. Portable/Windows builds and 50 tests passed; actual interaction
  and one explicit corpus case remain open. AWE `docs/omt-recovery-workflow.md`.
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
