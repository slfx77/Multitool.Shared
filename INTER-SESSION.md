# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `38a0350`, exact clean Shared pin `575891b`: Granny 1 encoded inspection integrated; current build/tests pending. Shared `2d22ada` retains unresolved material preparation and guards both writers. Last RAM 2.55 GiB; no live foundation jobs. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **AWE checkpoint:** main `38a0350`, exact clean Shared pin `575891b`, implements
  original Granny 1 inspection through the same geometry, skeleton and animation
  preparation as conversion. Embedded image records and permitted external
  candidates remain encoded, including malformed bodies. Texture selection and
  pixel-dependent alpha are explicit source-material preparation requirements;
  no successful candidate or default opacity is inferred. Granny 2 inspection
  remains unsupported. Existing conversion uses its unchanged pixel path.
- **Candidate retention:** the existing catalog, name index, read cache, source
  occurrences and sibling precedence are reused. The largest-canvas fallback is
  included only when no exact canvas exists. Images retain original bytes and
  identities; missing and ambiguous companions stay explicit. External reads and
  owned image copies have separate 128 MiB budgets, with 4,096 unique external
  images and the aggregate Granny material 512 MiB/65,536-image bounds.
  These are retention limits, not a hard process-memory cap.
- **Files:** AWE `GrnMaterialInspection`, `GrnMaterialPreparation`,
  `GrnModelBuilder`, `GrnPreparedModel`, `GrnModelSourceReader`,
  `GrnModelAppearanceBuilder`, `GrannyModelSourceRead`,
  `GrannyModelSourceTextures`, `GrannyEncodedImageMetadata`, focused tests and
  `docs/formats/granny1.md`. Main checkout is committed and clean; no Shared
  framework source was edited in the consumer submodule.
- **Shared checkpoint:** `2d22ada` retains optional material preparation through
  composition, summaries and bounded inspection metadata. GLB and Blender reject
  unresolved requirements before planning, resolution or output, including direct
  packages. Defaults for existing materials are unchanged. No Bethesda action is
  needed for this optional API; its source and pin remain owned by that session.
- **Validation:** 28 added AWE cases cover candidate retention/precedence, bounds,
  cancellation, original reader geometry/rig/animation and the actual Shared
  inspection operation. They and the 21 Shared preparation cases are unrun.
  Source checks pass. RAM remained 1.63–2.84 GiB (last 2.55); no build admission,
  test, app or override started this continuation. Previous AWE Build04 timed out
  before admission at `a171fab / 5927e81`, with no compiler started.
- **Next acceptance:** current-source Shared Core/Media/Blender focused checks,
  AWE `BuildAwt`, affected Granny/CLI/source-root tests plus the three new test
  classes, then `BuildGui`, under the serial isolated coordinator and default
  4 GiB floor. Do not substitute stale test payloads. Earlier native timeline
  `20475bf` still has 81 passing checks and clean retirement; this does not prove
  current consumer/rendered parity. All six milestones and TB1–TB6 remain open.
- **Coordination:** no live foundation jobs, public operation, backup, new checkout
  or payload copy. No other consumer pin moved. Exact checkpoints and outstanding
  gates are in [WORKING-STATE](WORKING-STATE.md) and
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
