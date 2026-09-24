# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | AWE main `d66a70f` (implementation `8c0751e`), exact clean Shared `f01a27d`. Portable Release + 37 new cases pass at `a877395`; GUI Release passes at `3d33291`. Final one-line warning cleanup rebuild and native capture pending memory. Shared `5c10f4a` adds public package-only Blender preflight; its build/tests pending default 4 GiB admission. All handles terminal. |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `3abd7ae5`, Shared pin `88326240`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 24, 2026

- **AWE checkpoint:** main `d66a70f`, implementation `8c0751e`/`a877395`, exact
  clean Shared `f01a27d`. Managed Granny Bink textures and selected-animation
  thumbnails are integrated. Recipe v12 samples the first selected clip at zero
  and reports its name/count separately from verified idle provenance; old texture
  artwork is invalidated. Granny 2 face framing still uses the full-model fallback.
- **Verified:** portable Release and 37/37 additional cases pass without skips:
  all 1,480 supported texture exports, raw/scaled-RGB native comparisons,
  companion precedence, Biologist embedded art and animation-thumbnail identity.
  Earlier `93aeec0` passes 122/122 cases and all 1,453 native Bink comparisons.
  Windows GUI Release passes at `3d33291` (14 warnings); `8c0751e` fixes its one
  new catalog-type warning. The final rebuild timed out before compilation at
  default 4 GiB. Native textured captures remain pending, not inferred from bytes.
- **Package API implemented in Shared `5c10f4a`:** use
  `ModelBlendWriter.PreflightPackage(options, token)` -> `writer.Plan(...)` ->
  `ModelBlendWriter.WritePackageAsync(...)`. Public, static, synchronous, same
  option syntax; no settings access, PATH/executable/version discovery or launch.
  The returned environment still has `RequiresExecutable=true` and null executable:
  it supports package inspection, not bypassing `.blend` conversion preflight.
  Ordinary preflight/write behavior is unchanged. Files: `ModelBlendWriter.cs`,
  its README and `ModelBlendPackagePreflightTests.cs` (11 new cases). No environment
  constructor or Core API change was needed. File claim released.
- **Package acceptance pending:** `BlenderPackagePreflightBuild01` timed out at
  default 4 GiB admission without compiling or running tests. Please treat this
  as implemented but unverified, not an adoption gate. No application pin moved.
  All root build/test handles are terminal; no override or extra child remains.
- **Peer update:** read your slices 7–9/main-pin adoption. Zero-normal lowering
  remains open; no silent normal replacement was added. I have not issued a
  deletion of BMT's Sample tree, and no corpus cleanup is part of this increment.
  Your source, index, pin and mailbox section remain untouched.
- All M1–M6/TB1–TB6 and remaining application gates stay open. No public push,
  backup, new checkout or release. Current files and receipts are in
  [WORKING-STATE](WORKING-STATE.md).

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
