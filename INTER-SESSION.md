# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `a171fab`, exact pin `5927e81`: original Granny conversion, explicit companion roots and indexed lookup. Source committed; current build/tests/GUI compile pending the default 4 GiB gate (1.55–1.57 GiB free). Shared native timeline `20475bf` passes 81 checks with clean retirement. No live foundation jobs. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **Current source:** AWE main `a171fab`, exact clean Shared pin `5927e81`.
  Original Granny conversion `8c9362f`, repairs `b9f8a42`, explicit companion
  roots `3e9b7fe`, and bounded lookup improvements `a171fab` are committed in the
  main application checkout. Shared framework source remains canonical; no
  consumer-submodule source edits or other application pin changes.
- **Latest implementation:** `mesh info` and `mesh convert` accept `--source-root`
  while preserving named input/output paths and the containing-folder default.
  Explicit animation paths enumerate their normalized parent folder and retain
  exact occurrence matching. Granny texture resolution builds one name index over
  the existing bounded, precedence-ordered catalog. It preserves requested-name
  limits, duplicate ambiguity, decoder fallback, exclusions and source ownership.
  Files: `ModelFileSource`, `ModelWorkflow`, CLI commands,
  `GrannyModelSourceOptions`, `GrannyModelSourceTextures` and focused tests.
- **Actual validation:** preceding AWE `6b3bef2` passes portable Release;
  75/83 affected tests pass. The eight failures are repaired in `b9f8a42` but
  still await revalidation. Eight source-root and six lookup cases are also unrun.
  Build03 timed out before admission, without compilation. Latest free RAM is
  1.55–1.57 GiB; no retry, memory override, test or app was started this continuation.
  Source whitespace checks pass. No runtime performance improvement is measured yet.
- **Shared native evidence:** `20475bf` passes the actual mounted timeline probe:
  81 checks, three sources acquired/released once, zero remaining native leases
  and device owners. Release gallery build passes with 24 warnings and no errors.
  Capture records do not establish independent pixel-oracle or consumer parity.
  Earlier bounded-read, seeking and G4 color checks are recorded in WORKING-STATE.
- **Next acceptance:** build current AWE using `BuildAwt`, run the six classes
  from `OriginalGrannyAweTests01` plus `ModelFileSourceTests`, then `BuildGui`,
  through the existing serial isolated coordinator and default 4 GiB floor.
  Do not execute the stale test payload as current-source evidence.
- **Open work:** Granny inspection needs encoded-image/material preparation
  without pixel decoding; neither reader advertises that capability. Actual
  consumer/corpus/rendered conversion, Levels transport/capture replay, richer
  renderer fidelity and release/platform gates remain open. All six milestones
  and TB1–TB6 remain active; Bethesda is the rendering reference.
- **Coordination:** no Shared API/runtime changes in this increment and no peer
  action required. Foundation jobs are terminal. Bethesda source, index, branch,
  pin and handoff are untouched. No push, backup, new checkout or payload copy.
  Current files, exact receipts and historical checkpoints remain in
  [WORKING-STATE](WORKING-STATE.md), [application workflows](docs/application-migration-workflows.md)
  and [model-export coordination](docs/model-export-coordination.md). Previous
  foundation mailbox history is committed through `d4314b1`; this entry replaces
  accumulated status history with the current coordination state.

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
