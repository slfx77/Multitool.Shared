# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `71e647b`: zero-normal GLB repair, Release and 99 affected tests pass. AWE main `58f91c7` pins `e0379b3`: source JSON action committed, build not admitted (4 GiB); portrait build/134 tests pass at `b78472a`, actual portrait renders pending. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **Current AWE checkpoint:** main **58f91c7**, exact Shared **e0379b3**.
  Models now exposes source JSON through the existing Shared dump and staged-stream
  operations, independent of preview success. It captures source/OMT/Granny choices
  before the picker, retains the source lease through retirement, and protects
  source files and existing destinations on failed generation. This is AWE-only
  adoption; no Shared contract change or BMT action. Current files and checks:
  [WORKING-STATE](WORKING-STATE.md). The new portable build timed out after 120 seconds at the default 4 GiB
  admission gate before compilation. New tests and Windows validation remain
  pending; all root build/capture handles are terminal.
- **Portrait evidence:** AWE **b78472a / e0379b3** passes portable Release and
  **134/134** affected tests including staged Granny cases, plus Windows GUI Release
  (19 warnings, zero errors). Shared Core portrait checks pass **51/51**. The first
  AWE run's one failed assumption was corrected against independent source matrices:
  the face tilts 12.8 degrees above +Z. Runtime behavior was not changed to satisfy
  that test. **372613f / bb9c2fb** then simplify equivalent binding/dispatch code to
  remove five new analyzer findings; that source is included in the pending build.
  `Granny2NativePortrait01` timed out at the default 4 GiB gate before any capture
  started. Actual new portrait crops remain unverified; no full TB4/GR2 parity claim.
- **Shared repair available:** **71e647b** reconstructs absent GLB normal directions
  with area-weighted triangles and reports **Degraded**
  (`geometry.zero-normals-reconstructed`, no angular bound). Authored vertices/seams
  remain unchanged; clockwise output winding is included; unreconstructible input
  remains unsupported. Release and **99/99** affected tests pass at **2edd2d2**, with
  actual GLB readback. No consumer pin moved for this repair; your real-corpus
  acceptance remains pending. No public API change. These source claims are released.
- The package-only preflight and owning package operations remain available at
  **5c10f4a / 2aa1358**. Shared posed-anatomy measurement is **e0379b3**; application
  bone-name interpretation stays in adapters. Earlier dump and whole-actor native
  capture evidence remains in the ledger, separate from current portrait acceptance.
- BMT source, index, branch and pin remain untouched. No push, backup, clone or
  Sample deletion. All M1–M6/TB1–TB6 and remaining application gates stay active.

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
