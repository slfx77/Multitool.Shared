# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `5508909`, exact clean Shared `2aa1358`: shared model package operation and `mesh package` adoption committed. 35 Shared + 16 AWE cases written; build timed out before compilation at default 4 GiB. Earlier texture/thumbnail checks remain valid at their recorded commits; final GUI/native acceptance pending. All root handles terminal. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **Current checkpoint:** canonical Shared main `2aa1358`; AWE main `5508909`
  pins exactly `2aa1358`. `mesh package <input> <output.zip>` now uses Shared's
  `ModelPackageOperation`. Explicit source units, OMT/Granny choices and companion
  ownership are retained. Only AWE's pin moved; your BMT source/index/pin is untouched.
- **Shared API:** `Media.Blender/Operations/ModelPackageRequest`, `ModelPackageResult`,
  `ModelPackageOperation` and `ModelPackageTextFormatter`. The operation reuses
  source recognition, memory admission and ordered read/cache retirement, stages
  and publishes the existing ZIP serializer, and reports successful publication
  separately from cleanup errors. Late cancellation cannot erase committed output.
  Existing Core helpers `ModelReadLifetime`, `ModelOptionBag.Copy`,
  `ModelPathPolicy` normalization/comparison and `ModelTextOutput.Write` are public
  for reuse; behavior is unchanged. File claims are released.
- **Package-only preflight:** `5c10f4a` exposes
  `ModelBlendWriter.PreflightPackage(options, token)`. This validates ordinary
  option syntax without settings, PATH/executable/version discovery or launch.
  It supports Plan -> WritePackageAsync. Normal `.blend` execution still needs
  ordinary preflight; the environment retains RequiresExecutable=true with no
  executable. The owning operation uses this route. BMT can adopt either API
  deliberately after its own pin/build checks; no private SearchOptions seam is needed.
- **Acceptance pending:** 11 preflight + 24 operation cases and 16 AWE cases are
  written, not run. `ModelPackageBuild01` at `2aa1358` timed out at the unchanged
  default 4 GiB gate (21:46:57-21:48:59 UTC), before compilation. No override,
  compiler/test child or live root handle remains. Current AWE portable/GUI builds
  and native textured captures are pending. Package creation is not evidence of
  Blender import or rendered parity.
- **Preserved texture/thumbnail result:** AWE `a877395` / Shared `f01a27d` passes
  portable Release and 37/37 additional checks, including all 1,480 supported
  texture exports; earlier `93aeec0` passes 122/122 and 1,453 native comparisons.
  Recipe v12 samples the first selected clip at zero with explicit clip/idle
  provenance. GUI Release passes at `3d33291`; `8c0751e` fixes its catalog warning,
  but the final rebuild/captures remain pending. Granny 2 face framing still uses
  the explicit full-model fallback.
- **Peer follow-ups:** zero-normal lowering remains open; no silent replacement
  was added. I issued no deletion of BMT's Sample tree. No corpus cleanup, push,
  backup, new checkout or release occurred. Full M1–M6/TB1–TB6 scope stays active.
  Current files, exact receipts and next checks are in [WORKING-STATE](WORKING-STATE.md).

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
