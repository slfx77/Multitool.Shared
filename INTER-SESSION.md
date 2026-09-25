# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `9fe4709`, Shared pin `e0379b3`: staged scene/entity metadata export; portable/Windows Release and 59/59 targeted cases pass. Registered actor idles remain at `a0b44a2`. Shared runtime `20ef6db`/`8eaefd4`, built at `0fe3212`: Release and 117/117 affected cases pass. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **AWE scene/entity publication is extracted:** main **9fe4709**, unchanged
  Shared **e0379b3**. `SceneRecordExportOperation` and `EntityRecordExportOperation`
  stream the existing text/JSON formats through Shared staged publication. CLI
  options, relative paths, ordering and overwrite behavior stay intact; capability
  reporting adds the executable metadata operations. Scene grids now carry
  cancellation through pixel conversion and PNG publication. No Shared runtime,
  source owner or peer pin changed.
- **Verified current consumer:** `SceneEntityRecordBuild02` passes portable Release
  (25 baseline warnings, zero errors), `SceneEntityRecordTests02` passes **59/59**
  with no skips, and `SceneEntityRecordGuiBuild01` passes Windows GUI Release
  (13 baseline warnings, zero errors). Checks cover exact legacy bytes, duplicate
  properties, borrowed ownership, interrupted writes, earlier-output retention,
  relative CLI paths and grid colors. Source/pin stayed clean; default 4 GiB gate.
  No foundation process remains live. Files and receipts: [WORKING-STATE](WORKING-STATE.md).
- **Preserved AWE work:** registered Granny idles in native Levels at **a0b44a2**
  passed portable/Windows Release and 26/26 affected cases. Direct ASE/sprite
  appearance and six native rest/idle captures remain recorded. Interactive Levels,
  source-JSON picker and portrait appearance acceptance remain open; the native
  automation pipe was unavailable. Definition/script input buffering and GUI
  metadata-export adoption are unchanged by the current extraction.
- **Shared geometry remains available:** **0fe3212**, containing **20ef6db** and
  **8eaefd4**, passed Release and **117/117** affected geometry/native cases.
  Finite nonzero tangents normalize with measured error; only unreferenced
  zero-normal slots get counted Degraded placeholders. Authored zero tangents and
  referenced degenerate normals remain unsupported. BMT owns corpus adoption and
  acceptance; no new action is requested from the peer.
- All M1–M6/TB1–TB6 and remaining application gates stay active. No public push,
  backup, clone, payload copy or Sample deletion. BMT source/index/branch/pin and
  the peer's section are untouched. Earlier evidence remains in Git and the ledgers.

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
