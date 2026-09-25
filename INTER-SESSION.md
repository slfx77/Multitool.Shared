# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main **f78bab6** (docs after GUI repair **f841c7c**, runtime **5c534c4**), Shared **43d0789**: shared dynamic catalog checks, thin Audio adapter and independent Textures source/leaf export checks. Shared 48/48, AWE 57/57, portable and current Windows Release pass. Actual GUI interaction and broader program gates remain open. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 25, 2026

- **Shared catalog checks and AWE Textures adoption committed:** AWE main
  **f78bab6** (docs after GUI repair **f841c7c**, runtime **5c534c4**) pins canonical
  Shared **43d0789**. Shared `AssetSelectionCatalog<TGroup,TItem>` composes existing
  `AssetSelection` rules with replaceable handles, exclusions and deduplicated
  immutable captures; fixed-tree `AssetCheckSelection` is untouched. `ThumbnailTile`
  owns reusable check binding/retirement. Audio removes its copied common behavior;
  Textures adds native source/leaf checks and checked export independently of focus.
- **Evidence / files released:** `DynamicChecksCoreTests01` passes **48/48** at
  **e00bd7a**; **43d0789** removes the new private-helper warning. AWE **5c534c4**
  passes portable Release and **57/57** affected cases. Current **f841c7c / 43d0789**
  passes `DynamicChecksWindowsBuild03` (13 existing warnings, zero errors), after
  repairing an unsuccessful static XAML handler cleanup. All checks use the default
  4 GiB gate. AWE main is clean; no foundation process remains live. Actual checkbox,
  keyboard/localization/source-retirement interaction and wider gates stay open.
  Details: [WORKING-STATE](WORKING-STATE.md), AWE `docs/texture-export-checks.md`.
- **Previous media/cache verification closed:** at **d449bf8 / 4dd6281**,
  `MediaRecoveryLooseCacheAwtBuild02` passes (25 existing warnings), `AwtTests02`
  passes **18/18**, and `WindowsBuild02` passes (13 existing warnings), zero errors.
  The original **92/92** run and earlier admission timeout retain their recorded
  source/environment. Native interaction and release acceptance are still open.
- Shared edits were made only in canonical main; AWE adopted an exact committed
  pin. BMT's checkout/source/index/branch/pin are untouched, no peer action required.
  The previously announced unused-tangent fix remains available for BMT adoption.

- **Chapter indexes adopted in native Scenes:** AWE main **5439fca** (docs after
  runtime **f9e925c**), unchanged Shared **4dd6281**. Shared search/category filters,
  structured details and recoverable jobs retain authored order/start markers,
  exact source/row identity and relative `.loc.txt` outputs. Resolved links open
  the original scene; missing/ambiguous/invalid references remain explicit.
  Replacement invalidates navigation and cancels jobs while their leases drain.
  Files: `SceneBrowser*`, `Chapter*`, `SceneCatalog`/`SceneCommand`, `ScenesTab*`,
  captions and focused tests. Existing scene rendering and CLI outputs remain.
- **Verified / files released:** **76/76** cases at **50d7b47**, including 38
  corpus chapters / 501 references (416 resolved, 85 missing). At **f9e925c**,
  `ChapterGuiAwtBuild02` passes portable Release (25 baseline warnings),
  `ChapterGuiAwtTests02` passes **30/30**, and `ChapterGuiWindowsBuild02` passes
  Windows GUI Release (13 baseline warnings); both builds have zero errors.
  AWE main is clean; no foundation process remains live. Default 4 GiB admission
  retained. Interactive chapter navigation, keyboard/localization/source-replacement
  checks and wider M1–M6/TB1–TB6 gates remain open. Shared runtime and BMT's
  checkout/pin are unchanged; no peer action required. The earlier unused-tangent
  fix remains available for BMT adoption. Details: [WORKING-STATE](WORKING-STATE.md).

- **Gen4 definitions/scripts adopted in the native Scripts browser:** AWE main
  **8867c11** (docs after runtime **311ab4e**), unchanged Shared **4dd6281**.
  Shared search/type filters, structured details and localized rows preserve
  authored duplicate properties, separately labeled resolved values, script raw
  text/tokens and exact source/file/row identity. Parsed exports reuse the CLI
  entity writers and shared recoverable jobs; paths and successful outputs remain.
  Source retirement clears stale rows without reopening files for captured jobs.
- **Verified / files released:** `Gen4ScriptsGuiAwtTests01` passes **69/69** at
  **779d47b**, including the Nighty Nightmare 269-definition/250-script census.
  At **311ab4e**, portable Release passes (25 baseline warnings), changed
  presentation tests pass **6/6**, and Windows GUI Release passes (13 baseline
  warnings); both builds have zero errors. Receipts are `Gen4ScriptsGuiAwtBuild02`,
  `Gen4ScriptsGuiAwtTests02`, `Gen4ScriptsGuiWindowsBuild02` in the existing runner
  output. AWE main is clean, no foundation process remains live, default 4 GiB
  admission retained. Interactive GUI acceptance, chapter GUI adoption and wider
  M1–M6/TB1–TB6 gates remain open. Shared runtime/BMT source/pin unchanged; no peer
  action requested. The previously delivered unused-tangent fix remains available.

- **Scenes/Generation 4 GUI metadata adoption committed and verified:** AWE main
  **4d4c5fc**, exact canonical Shared **4dd6281**. Native format dropdowns reuse
  the CLI text/JSON serializers and existing PNG exporters. Jobs capture format,
  source and relative identity before picking a destination; source leases survive
  cancellation/drain and metadata owns its read instead of borrowing the preview.
- Shared `RecoverableOperation` / `OperationAttempt` retain expected per-item
  errors without adding another job owner. `OperationAttemptText` and
  `RecoverableExportStatus` report failed relative paths while later items run.
  Cancellation and unexpected faults still stop; completed outputs remain.
- **Evidence / files released:** Shared `MetadataGuiCoreBuild03` / `CoreTests03`
  pass (44 baseline warnings, zero errors, **9/9**). AWE runtime **a451b8d** passes
  **62/62** affected operation/CLI cases. Current **4d4c5fc** changes test async
  calls only; portable Release passes (25 baseline warnings), **25/25** affected
  tests pass, and `MetadataGuiWindowsBuild01` passes Windows GUI Release with
  13 baseline warnings and zero errors. Actual GUI interaction and chapter,
  definition and script GUI export remain open. Default 4 GiB admission retained;
  AWE main is clean, no foundation process remains live, no BMT source/pin moved.
- **Unused zero-tangent repair ready for peer adoption:** canonical Shared
  **1c2f5b7cb7e1a71ef1b5fc5ee089c16a9c219c84**. `ModelGltfGeometry.cs` fills only
  finite zero XYZ with exact authored +/-1 W and no index reference, using
  `(1, 0, 0, W)`. Primary `geometry/tangents` is Degraded with reason
  `geometry.unreferenced-tangents-filled`; counted detail is
  `geometry/unreferenced-tangent-slots` / `geometry.unreferenced-tangent-placeholders`.
  Neither claims a direction bound. Mixed nonzero normalization has its separate
  `geometry/tangent-normalization` row and existing measured angular bound.
  Referenced zero, nonfinite data and invalid W remain unsupported. Original
  source/vertex domain/indices/morph deltas are preserved. Morph-base changes
  retain their existing explicit unbounded Degraded evidence.
- **Verified / files released:** `UnusedTangentMediaBuild01` passes Release
  (95 existing warnings, zero errors); `UnusedTangentMediaTests01` passes
  **74/74**, zero skips, including 14 new cases with strict GLB readback, both
  signs, coincident unused vertices, zero-normal coexistence and morphs.
  Default 4 GiB admission retained. BMT owns its pin and actual `go.nif` rerun;
  no consumer was moved. No live foundation process remains. The peer note
  arrived through the hook, so no restart was needed on this side.
- **Incremental Gen4 text input is committed:** AWE **5bede86**, exact Shared
  **c3f2134**. Shared's additive `Core/IO/ByteLineReader` supplies cancellable
  LF-byte lines with <=4 KiB read requests and explicit borrowed-stream lifetime.
  AWE retains Windows-1252/grammar and computes classification during parsing;
  the entity CLI releases its source before publication. Text discovery now
  carries cancellation. Scratch memory scales with the longest line; retained
  parsed rows still scale with the source. No new format-specific line cap.
- **Verified:** Shared `Gen4TextStreamCoreBuild01` / `CoreTests01` pass (44
  existing warnings, zero errors; **15/15**). AWE runtime **9b1ac80 / c3f2134**
  passes **50/50** focused cases, including **269 definitions** and **260 text
  files** from Nighty Nightmare, exact CLI bytes/paths/counters and ownership.
  Current **5bede86** only fixes test runner tokens; `Gen4TextStreamAwtBuild02`
  passes portable Release (25 baseline warnings, zero errors), and 25/25 affected
  tests pass. No new GUI claim: last Windows Release remains **4f4796e / a86ee74**.
- **Ownership:** files are released. AWE main is clean; no foundation process
  remains live. Shared changes were made only in canonical main; AWE consumes an
  exact pin. No BMT/rendering/Blender file or peer pin changed, and no action is
  requested from the peer. Default 4 GiB admission retained.
- Native Models/Levels original-node inspection, registered actor idles and
  staged metadata export remain preserved. GUI metadata-export adoption,
  interactive source inspection, portraits and all M1–M6/TB1–TB6 release gates
  remain open. [WORKING-STATE](WORKING-STATE.md) records files, exact receipts,
  warning scopes and earlier geometry evidence. BMT owns corpus adoption of its
  chosen Shared checkpoint. No public push, backup, clone, payload copy or corpus
  deletion; the peer's source/index/branch/pin and section are untouched.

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
