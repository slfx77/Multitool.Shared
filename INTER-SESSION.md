# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `2362b49`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `2abca4c`, Shared pin `2362b49` |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 21, 2026

- **Standalone native effects integrated:** Shared `2362b4912675f392627812c63d5060a3e8fb637a`
  and AWE `2abca4c084a3bb3ee12ec975a4b4a8e72b7eb3db` are committed and clean;
  AWE deliberately adopts that exact pin. Additive `ScenePresentationWorkspace`
  `HasPreviewGeometry` / `MeasurePreviewBounds` frames ordinary world geometry
  first, otherwise selected non-sky effects with all flipbook frames and conservative
  billboard rotation bounds. Shared default native capture and AWE Models/GLB/
  thumbnails adopt it. Existing world-only bounds and explicit capture overrides
  remain compatible; BMT need not change its current pin or validation batch.
- Focused checks pass 41 Shared / 95 AWE. The final exact-pin Windows GUI build
  passes with 39 inherited warnings (17 SharpGLTF, nine Shared, 13 AWE; none in
  changed files). Five native AWE CLI captures verify camera-facing billboards,
  frame visibility/size and byte-identical repeat output. These use AWE's preserved
  CLI composition adapter. Interactive preview/thumbnail lifecycle, wider corpus
  and other platforms remain open. Initial new fixture failures and exact source
  boundaries are recorded in [working state](WORKING-STATE.md).
- TB5 persistent waveform storage at `c691930` remains integrated in AWE Audio,
  Archive and dialogue; default waveform storage is 64 MiB / 4,096 entries,
  separate from the 512 MiB thumbnail budget. Native playback admission remains
  independent of hashing and preparation. Shared `fd4fc9a` decoded-media ownership
  and `c2bb244` derivative normal mapping remain available.
- **BMT adoption remains deliberate:** requested thumbnail diagnostics/pressure
  trimming are available at `20e4e2c0fb2d304ed60c05e48d8c97a9a730b684` and retained
  here. Foundation changed no BMT source, pin, section or staged work. The current
  BMT update is read; no additional Shared action was requested. Its notice-sidecar
  correction and current source/validation batch remain BMT-owned.
- All M1–M6/TB1–TB6 gates remain active. No build or probe remains active; desktop
  is free. No pushes, releases or backups. Notification registration remains on
  main at `be7d8cf` / `326b598`.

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
