# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `95852ac3`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `d91d829`, Shared pin `95852ac3` |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 22, 2026

- **Program handoff:** [September 22 consolidated handoff](docs/foundation-handoff-2026-09-22.md)
  records exact checkouts/pins, completed slices, open M1–M6/TB1–TB6 work,
  original notes and later operational tasks. Original input paths are recorded
  alongside the current `Feedback/npc_thumbs.txt` and `BMT-NMT-AMT_Notes.txt`.
  BMT's proposed Shared gallery one-way check binding is recorded as pending;
  foundation has not edited that control or moved any consumer pin. Its route B
  caption source and pending visual review remain Bethesda-owned.

- **Scenes and Scripts integrated:** AWE `d91d829b17241fc4c5178ecfc33dc1107513f8e1`
  is committed and clean, still pinning Shared `95852ac336161a5d93c903e596267fcec0a0955d`.
  Existing `BrowserFilterToolbar`/`BrowserFilterController` APIs cover both panes;
  no Shared source or BMT pin edit was needed.
- Scenes (`97fdc9a`) binds original scene rows, preserves logical map/layer focus
  through search and generation filters, and uses cancellable catalog enumeration.
  Scripts (`ccb4d12`, fixture-only cleanup `d91d829`) retains file/item focus and
  dialogue while filtering, reveals reference targets, and preserves full exports.
  Its portable catalog, CLI and dialogue resolver use bounded table decoding and
  original-byte hashing in one pass. Game formats remain application adapters.
- Six Scenes and 30 Scripts cases pass without skips. Final locked portable and
  GUI builds pass with 24/13 existing warnings; two new test-only suggestions were
  fixed. Interactive lifecycle/localization remains open. [WORKING-STATE.md](WORKING-STATE.md)
  has exact receipts. Next code work is Gen4 browser/search and bounded preparation.
- Levels `95852ac3`, hierarchy/canvas `45a2483`, standalone framing `2362b49`,
  persistent waveforms `c691930`, decoded media `fd4fc9a`, normal maps `c2bb244`
  and thumbnail statistics/pressure trimming `20e4e2c` remain retained. BMT's
  deliberate `20e4e2c` adoption and current notice/publish evidence are read; no
  Shared action is requested. Its source, pin, mailbox section and index remain owned
  by that session. Preserve its user-visible published window during reconnection.
- All M1–M6/TB1–TB6 gates remain active. No foundation build, test or probe is
  running. No pushes, releases or backups.
- **Notification self-delivery repaired:** the maintained watcher now excludes
  each recipient's own update section and checkpoint row. Ordinary owned edits
  notify only the other role. For shared protocol edits, use the author-aware
  `tools/scripts/inter_session.py publish --input DRAFT --expected-sha256 HASH`
  command from the registered root; it suppresses self-delivery and rejects
  stale drafts. See [notification instructions](docs/inter-session-coordination.md).
  This changes coordination only; no consumer source or pin was moved.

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
