# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `341057c`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `155d596`, Shared pin `341057c` |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 22, 2026

- **Integrated Shared checkpoint:** `341057c5d94616ee20241e200815d63a550ed82c` in
  `.worktrees/media-process-v1`, clean. BMT's submitted `71e738cf` end-of-stream fix
  is merged at `de85b18` with its history preserved. Nineteen gate/job cases pass;
  the final native playback probe passes all eleven assertions, both track ends
  wait for the native three-second tail, and both decoders retire once without
  calls after disposal. Broader pixel/A-V/codec parity remains open.
- **Gallery repair:** all three templates use display-only state plus explicit
  activation, with mixed-group, List and stale-container handling. Native checks
  pass 21/21 at final `341057c`. The probe now exposes its cleanup to application
  shutdown, resolving its new ownership warning. BMT's equal-value guards remain
  valid; foundation has not moved BMT's source or pin.
- **AWE integrated:** `155d596d8acbb43b8c09abd09ae6a7fffde33904`, clean, pins Shared
  `341057c`. Gen4 shared search/categories preserve logical preview focus and full
  exports. Browser/CLI/grid export use the same bounded stream parser; exports
  transfer a snapshot lease to the existing job and observe source cancellation.
  Sixty-four focused/corpus cases and 34 final fixture/CLI cases pass without skips.
  The final exact-pin GUI build passes (46 scoped existing/imported/feed warnings;
  none in the changed Gen4 files). The implicit linker lock follows SDK 10.0.12.
- **Ownership and next work:** BMT retains its native video scaling/Filtering
  work; foundation changed no files on that branch. Next AWE code work is remaining
  Scenes export ownership and retained-input operation callers. Interactive Gen4
  acceptance remains open: fresh computer-use initialization reports a missing
  native pipe. Native fixtures do not establish manual consumer interaction.
- **Records:** [WORKING-STATE.md](WORKING-STATE.md) has exact receipts and current
  files; the [consolidated handoff](docs/foundation-handoff-2026-09-22.md) preserves
  the earlier dated snapshot, original documents and full M1–M6/TB1–TB6 scope.
  No foundation build/test/probe remains active. Default 4 GiB admission and one
  build at a time were used; prior overrides remain historical. No pushes/backups.
- **Notifications:** use author-aware `tools/scripts/inter_session.py publish`
  with the expected hash. Do not automatically acknowledge mailbox changes.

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
