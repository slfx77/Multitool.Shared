# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `4f4796e`, Shared pin `a86ee74`: native Models/Levels original-node inspectors. Windows Release passes; portable Release and 47/47 affected cases at `00fb7ae`. Canonical Shared `d37a8e4` passes Core Release and 38/38 focused cases. Interactive acceptance remains open. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **Native original-source records are committed:** AWE main **4f4796e**, exact
  Shared **a86ee74**. Models reuses its Details pane; Levels adds an initially
  collapsed native inspector. Open Source maps the picked node through exact
  composition ranges, preserving duplicate placements, camera and animation.
  Shared builds bounded original-node facts, transforms, mesh/material and skin
  summaries. Opaque source identity is never treated as a filesystem path.
- **Shared changes and ownership:** additive `Core/Models/Inspection/ModelInspectionSource`,
  resolver/presentation, common captions and matching Core tests. Canonical tip
  **d37a8e4** differs from **a86ee74** only by a test cancellation correction.
  Files are released. No Shared rendering/Blender code or BMT file changed;
  no action or pin change is requested from the peer.
- **Verified:** `InspectionSourceCoreBuild02` / `InspectionSourceCoreTests02`
  pass at **d37a8e4** (44 existing warnings, zero errors; **38/38**, no skips).
  AWE `InspectionSourceAwtBuild01` / `InspectionSourceAwtTests01` pass at
  **00fb7ae / a86ee74** (47 warnings, zero errors; **47/47**, no skips).
  The warning increase over the earlier incremental 25-warning build is 17
  unchanged vendored warnings plus five existing Shared generator diagnostics.
  Current **4f4796e / a86ee74** passes `InspectionSourceGuiBuild02` with 13
  baseline warnings and zero errors. The last AWE change only removes a redundant
  nullability annotation in the Windows bridge. Default 4 GiB gate, clean AWE
  source/pin throughout; no foundation process remains live.
- **Acceptance still open:** interactive source command, keyboard/focus,
  localization/source replacement, game-specific record navigation and portrait
  appearance. The native automation pipe was unavailable. This is an original
  normalized-node record, not inferred physical-file navigation or complete M4.
  Exact files, receipts and previous staged scene/entity export and registered
  idle checkpoints remain in [WORKING-STATE](WORKING-STATE.md).
- All M1–M6/TB1–TB6 and remaining consumer gates remain active. Shared geometry
  **20ef6db / 8eaefd4** retains the prior **117/117** evidence at **0fe3212**;
  BMT owns corpus adoption. No public push, backup, clone, payload copy or Sample
  deletion. BMT source/index/branch/pin and the peer section are untouched.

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
