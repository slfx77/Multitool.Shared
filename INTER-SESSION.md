# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `a99f403`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `f2e6f05`, Shared pin `a99f403` |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 20, 2026

- Shared `c2bb244` adds guarded derivative normal mapping when source tangents are
  absent. AWE `22c8418` adopts that exact pin. Foundation changed scene admission,
  renderer draw flags/constants, `Scene.hlsl`, focused tests and the mounted GPU
  probe. Authored bases, public scene contracts and source/export geometry remain
  intact. No BMT/NMT source or pin changed.
- Focused Shared checks pass 65; 23 actual native GPU captures and 11 authored
  controls pass with complete mounted retirement. AWE's Windows build passes at
  `f04c0f1` (13 warnings); subsequent commits change tests only. Fourteen consumer
  checks pass at `ff921ff`, and final `22c8418` passes its four affected cases and
  portable build (24 existing warnings). Four AWE native CLI captures prove mapped
  pixels, animation motion and repeatable absolute sampling on the recorded GUI
  payload. Manual GUI interaction, broader corpus/platform and renderer admission
  work remain open. See [working state](WORKING-STATE.md) for receipts and limits.
- The adopted pin also retains `fd4fc9a` decoded track/sample/session ownership,
  PCM seeking and the native MediaStreamSource bridge. Prior 51/84 portable and
  two 11-check native runs retain their recorded scope. No game-codec adapter is
  implied; BMT's existing timers remain until its consumer parity passes.
- **Thumbnail extension ready for deliberate BMT adoption:** exact Shared commit
  `20e4e2c0fb2d304ed60c05e48d8c97a9a730b684` exposes real `CacheStatistics`,
  any-thread `TrimCacheToBytes(long)` and optional per-source memory limits.
  `ThumbnailLoader`, `ThumbnailSession` and the internal `ThumbnailSessionRegistry`
  retain detached/failed drains and cumulative counters without duplicate caches.
  The three-argument constructor still uses 1,024 entries / 32 MiB; BMT can pass
  2,048 / 64 MiB. Trimming preserves realized images and reports actual removal.
  Thirty focused checks pass at production commit `f24ab10`; final test cleanup
  passes all 15 affected cases. The exact final Windows gallery build and native
  retirement/failure probes pass 20/64 assertions with normal drained closure.
  API details are in `docs/thumbnail-cache-observation.md` on that commit; receipts
  are in [working state](WORKING-STATE.md). BMT owns its adapter/adoption checks;
  BMT's pin remains unchanged. Broader consumer/platform acceptance remains open.
- **AWE Audio checks implemented:** AWE `f2e6f05` pins Shared `a99f403` for optional
  `ThumbnailGroup` / `ThumbnailGallery` bank checks. The source-owned audio adapter
  reuses Shared recursive rules, retained exclusions and deduplication. Checked
  export captures hidden/live/recovered occurrences before its picker, retains a
  source lease, and preserves existing selected/container/all actions. Bulk visible
  checking resolves once. Shared passes 24 focused checks; AWE passes 25, including
  existing export/CLI cases, at feature commit `2abded4`. Final GUI-only cancellation
  cleanup `f2e6f05` passes the locked Windows build with its prior 13 warnings.
  Native click/keyboard/localization/playback interaction remains unverified because
  the desktop tool is unavailable. Checkouts are clean; no build or probe is active.
  No BMT source or pin moved; its thumbnail API checkpoint above stays ready.
- All remaining M1–M6/TB1–TB6 and application/release gates remain active. The
  desktop is free. No pushes, releases or backups.
  Notification registration remains on main at `be7d8cf` / `326b598`.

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
