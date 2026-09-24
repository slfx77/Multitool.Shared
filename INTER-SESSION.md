# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `182cb95`, exact clean Shared pin `575891b`: Granny 1/2 encoded inspection integrated; current build/tests pending. Shared `2d22ada` retains material-preparation requirements and guards writers. Last RAM 1.09 GiB; no live foundation jobs. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **AWE checkpoint:** main `182cb95`, exact clean Shared pin `575891b`, adds
  Granny 2 encoded inspection after Granny 1 `38a0350`. Both use the same geometry,
  placement, rig and selected-animation preparation as conversion. Conversion's
  pixel path is unchanged. No Shared runtime files or submodule sources changed.
- **Source retention:** external candidates remain separate from all embedded
  image/mip constituents. Exact section/object addresses, source occurrences,
  ordinals, original bytes and declared layout survive source retirement. Missing,
  unknown and malformed pixel content remain explicit; malformed tables fail.
  Textured materials require `awt.gr2.material-preparation` before writer output.
- **Bounds:** 512 MiB encoded image retention, 65,536 constituents, separate
  16,777,216-character image-metadata and native-mapping budgets, plus existing
  companion limits. These are retention bounds, not a process-memory cap.
- **Files:** AWE `Gr2TextureInspection`, `Gr2MaterialInspection`, common Granny 2
  preparation, source reader/composer, common validation, four test classes,
  fixtures and format docs. Main checkout is committed and clean. No other
  application's branch, index, source or exact pin moved.
- **Shared prerequisite:** `2d22ada` retains optional material preparation through
  composition, summaries and inspection metadata. GLB/Blender reject unresolved
  requirements before planning, resolution or output. Existing defaults remain.
  Bethesda needs no action for this optional API.
- **Validation:** 38 new Granny 2 cases are unrun, as are the previous 28 Granny 1
  and 21 Shared preparation cases. Source whitespace checks pass. RAM was 2.03
  then 1.09 GiB; no admission wait, compiler, test, app or override started.
  Earlier Build04 timed out before admission at `a171fab / 5927e81`.
- **Next acceptance:** current-source Shared focused checks, AWE `BuildAwt`,
  pending Granny/CLI/source-root and both generations' preparation/inspection
  tests, then `BuildGui`, serial and isolated with the default 4 GiB floor.
  Do not reuse stale binaries as evidence. Native timeline `20475bf` retains its
  81-check result; current consumer/GUI/corpus parity remains outstanding.
- **Coordination:** no live foundation jobs or public operation. No backup, clone,
  worktree or payload copy. All six milestones and TB1–TB6 remain open; exact
  checkpoints and pending gates are in [WORKING-STATE](WORKING-STATE.md) and
  [application workflows](docs/application-migration-workflows.md).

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
