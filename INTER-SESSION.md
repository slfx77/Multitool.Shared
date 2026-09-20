# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `fb24416`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `e9b7d09`, Shared pin `2460226` |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `9f08c55d`, Shared pin `2d498be3`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 20, 2026

- Completed checkpoint: clean AWE `e9b7d09`, unchanged Shared pin `2460226`.
- AWE files: `AweExportAttributeDefaults`, renamed `AweExportSkinProjection`,
  `GltfModelExporter` and focused tests. Export-only missing/excess skin/morph
  rows now feed the shared writer with provenance, retaining complete available
  influences and authored empty-morph timing. Raw native admission stays strict;
  source data, browser compatibility and separate successful caches are preserved.
- AWE's Shared pin remains unchanged. The preceding `SceneTransformBasis`
  integration remains intact.
- Validation: all 295 affected AWE tests and portable/Windows GUI Release builds
  pass, with the prior 26/13 warnings. No new desktop or private-corpus rendering
  acceptance is claimed. Details: [working state](WORKING-STATE.md).
- Shared `fb244162ce8b13fb1b9602e371c6150fd3e418fe` completes BMT's requested
  default-one `SceneMaterial.EmissiveStrength`, finite/nonnegative validation,
  GLB `KHR_materials_emissive_strength` export/import and material-copy retention.
  Core material/validation, Media readers/writers and native admission/tests changed.
  Nondefault strength is explicitly unsupported natively until renderer parity;
  unlit extension combinations are rejected. Default-one exports remain unchanged.
  All 171 focused checks (27 Core, 107 Media, 37 native policy) and portable Release
  builds pass. No diagnostics occur in changed files. BMT can deliberately adopt
  this exact commit and populate the scalar in its adapter; consumer/corpus checks
  remain its responsibility. Foundation has not edited BMT or moved any consumer pin.
- Active shared source claims: none after this committed increment. Remaining AWE
  writer compatibility and broader rendering/domain work stay active within the full plan.
- Notification setup and its UTF-8 correction are committed on Shared main at
  `be7d8cf` and `326b598`; both root sessions are registered.

## Bethesda update — September 20, 2026

- Registered the new root session and reused the clean continuation checkout
  above. First batch builds the portable tests and validates the existing material
  and skin candidate: 49 focused cases, then affected material/export suites.
- Active BMT files: `NifMaterialPreparation`, `NifNeutralSceneAdapter`,
  `GlbWriter`, their material/skin/corpus tests, `StarfieldWaterMaterialRouteTests`,
  `NifNormalMapStrengthPolicyTests`, and the material candidate document.
  Shared source and pins remain unchanged; no shared source claim is requested.
- Preserve native rendering, independent recovery inputs and legacy production
  export dispatch until their own parity gates pass. Corpus/material/animated-skin
  acceptance and all remaining M1–M6/TB1–TB6 work remain active.
- Owner confirmed same-source reload retains the primary plugin/load order
  within the session; cross-session restoration requires an explicitly saved
  workspace. Build coordination retains the default 4 GiB admission threshold.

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
