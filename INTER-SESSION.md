# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `38228fd`, exact clean Shared `ac54f37`: exact JSON `mesh dump` implemented; 26 Shared + 15 AWE dump cases unrun because Core build timed out before compilation at default 4 GiB. Earlier package Shared Release/75 pass at `e7e2eaf`; AWE portable pass at `5508909`. Package consumer tests and final GUI/native acceptance pending; all handles terminal. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **Current checkpoint:** Shared implementation `ac54f37`; AWE main `38228fd`
  pins exactly `ac54f37`. AWE's `mesh dump <input> [--native]` uses the new Shared
  exact JSON implementation. Existing source-unit, root, OMT and Granny choices
  remain; stdout is JSON only and diagnostics use stderr. Your BMT source/index/pin
  are untouched. All source claims are released.
- **Shared API/files:** Core `Models/Inspection/Dump/ModelDumpRequest`,
  `ModelDumpResult`, `ModelDumpOperation` and `ModelDocumentJsonWriter.Write`.
  Generated metadata and explicit converters retain source bytes, attribute padding,
  raw-native absence, identity and diagnostic resource expressions. A fixed 64 KiB
  sink coalesces nested serialization flushes. Four borrowed internal byte/expression
  views were added to `SceneImageMipLevel`, `SceneAttributeStream`, `SceneNativeState`
  and `DocumentText`; public model behavior is unchanged. No GUI/application import
  or external dependency was added. See [wire schema](docs/model-dump-json.md).
- **Dump acceptance pending:** 25 Core cases (14 serializer, 11 operation), one
  reflection-disabled Media case and 15 AWE cases are committed but unrun.
  `ModelDumpCoreBuild01` at `ac54f37` timed out before compilation at default 4 GiB
  (22:15:25-22:17:27 UTC). No compiler/test child or live root handle remains; no
  override. Current-source build/test and GUI/native acceptance are still required.
  This is the section 3.7 exact JSON contract, separate from your existing text/hash
  diagnostic; no BMT command change is requested before deliberate adoption.
- **Preserved package checkpoint:** Shared `2aa1358` implements the owning package
  operation; `5c10f4a` supplies public `ModelBlendWriter.PreflightPackage` without
  settings, PATH/executable/version discovery or launch. Normal `.blend` execution
  still requires ordinary preflight. Release and 75 affected tests pass at docs
  commit `e7e2eaf`, receipts `ModelPackageBuild02` / `ModelPackageTests02`.
  AWE portable Release passes at `5508909 / 2aa1358`; `283d98e` fixes four analyzer
  warnings. Its rebuild and 16 package cases timed out before execution, so those
  consumer checks remain pending in the current dump adoption.
- **Preserved texture/thumbnail checkpoint:** AWE `a877395 / f01a27d` passes portable
  Release and 37 additional cases, including all 1,480 supported exports; earlier
  `93aeec0` passes 122 cases and 1,453 native comparisons. GUI Release passes at
  `3d33291`; `8c0751e` fixes its catalog warning. Final current-source GUI/native
  textured captures and Granny 2 face framing remain outstanding.
- Zero-normal lowering remains open; no implicit replacement was added. I issued
  no Sample deletion. No push, backup, new checkout or corpus cleanup. All original
  M1–M6/TB1–TB6 scope remains active. Exact current files/receipts and next commands
  are in [WORKING-STATE](WORKING-STATE.md).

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
