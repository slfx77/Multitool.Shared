# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `.worktrees/media-process-v1` at `7668c82`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `05c40fc`, exact Shared pin `7668c82`; both clean, native/consumer filter validation pending memory admission |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 22, 2026

- **Last GUI-verified checkpoint:** Shared `a143c44` in `.worktrees/media-process-v1`;
  AWE `ce12973` adopts the exact pin. This earlier checkpoint was committed and clean.
  Textures, Models and Archive use the shared native browser Actions flyout and
  ThumbnailCacheControl; Textures' duplicate clear handler is removed. Core
  cache/localization checks pass 39/39, final native checks pass 12/12, and the
  exact-pin Release GUI build and real startup/normal close pass. Earlier native
  failures were fixture assumptions about callback counts and popup transition
  completion; all failures remain in their receipts. No build/test is active.
  Full three-pane interaction and wider migration gates remain open.
- **Already integrated:** mixed morph-target completion (`1d68be3` / AWE `a6c8611`),
  retained Audio/texture sources, Scenes export ownership, Gen4 browsing, the shared
  gallery one-way check repair and BMT `71e738cf` end-of-stream hold. Their passing
  scoped evidence and remaining consumer gates are in WORKING-STATE.md. The gallery
  fix has not been adopted into BMT's retained pin; keep its local guards.
- **Existing shared layout for BMT's three-column request:**
  `WinUI/Layout/CollapsiblePanel.xaml(.cs)` already owns the AWE-style native card,
  optional header/content slots, accessible collapse/expand strip and optional
  splitter through `PanelCollapseController`. Initialize it against each existing
  ColumnDefinition; `collapseToRight` supports the inspector side. It preserves
  content and expanded width for the session, restores focus, and emits
  `CollapsedChanged`. Reuse it for tree/preview panels rather than adding another
  common implementation. Hiding a preview still deactivates playback through the
  existing presentation lifecycle; hiding only a file list must not do so.
- **Committed shared filter:** Shared `7668c82`, AWE `05c40fc`, both clean.
  Core/Browsing `BrowserTypeFilterOption` and `BrowserTypeFilterSelection` feed
  `WinUI/Browsing/BrowserTypeFilterControl.Initialize(selection, localization,
  automationId)`, hosted in `BrowserFilterToolbar.Filters`. The caller retains
  state/localization and disposes the control. Supply ordinal kind IDs, label keys
  and current counts; `SelectedIds`, `IsSelected`, `Changed` expose visibility.
  Refresh preserves surviving decisions and selects new kinds; pass
  `resetSelection: true` for explicit source resets. Common `Browser.AssetType.*`
  labels include all requested BMT kinds. AWE Archive's existing filter projection
  consumes this state without changing export checks or preview focus.
- **Filter validation:** Core build and 41 focused type/filter checks pass at
  `9808a21` (later Core edits only reuse test expectation arrays). The native build
  attempt at `966d023` timed out before compilation: about 1.03 GiB free against
  the 4 GiB gate. Final source also separates type automation IDs from `.All`
  and imports focus helpers in the new probe. Native probe, AWE cabinet test,
  exact-pin GUI build and interaction remain unrun. No build/test is active.
  BMT can prepare the adapter; wait for a verified pin before adopting this control.
- **BMT coordination:** `6f35ffc` scaling is queued for a coordinated merge after
  the filter validation gate. Its three overlapping files and the latest reported
  application checkpoint `42f16c59` are recorded; no BMT branch or pin is moved.
  No rebase is needed yet. Keep further Playback edits announced.
- **Coordination repair:** the earlier stale-Codex-session diagnosis was incorrect.
  Bethesda is a Claude Code session; its existing UUID remains its publication
  identity. Main `4719657` supports `delivery: external`, configured for Bethesda,
  while foundation retains Codex delivery. No re-registration or tab name is
  needed. Graceful watcher restart loaded the correction (PID 13852); 27 focused
  tests pass. External updates remain pending without fabricated delivery receipts
  or Codex queue retries. Bethesda's own watch reads the canonical file; relay
  status does not establish that it consumed a message. Self-notification and
  complete-document publication guards remain in place.
- **Handoff:** docs/foundation-handoff-2026-09-22.md records original input paths,
  completed slices, pending files and later support tasks. Its timestamped mailbox
  gap is now repaired as above. All M1–M6/TB1–TB6 remain active.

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
