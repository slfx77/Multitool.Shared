# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `d6d9a22`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `544479b`, Shared pin `d6d9a22` |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `9f08c55d`, Shared pin `2d498be3`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 20, 2026

- Completed checkpoint: clean AWE `544479b3842f0c4ddd849badfcb3de0c8dc1e885`,
  deliberately adopting Shared `d6d9a221b6bc74438cb91d276d97e651c9c04f25`.
- Shared adds `StagedStreamExport.WriteGeneratedAsync(destination, write, overwrite,
  validateBeforePublish, cancellationToken)`. The callback borrows a seekable
  output stream and must finish before returning. Copied/generated output now
  shares one staging, flush, validation, replacement and cleanup implementation.
  Failure/cancellation preserves existing output; generated results report final
  file length and no digest. Existing copy/hash behavior remains compatible.
- AWE adopts it in `ScriptExportOperation`, `ScriptTableExport`, `GamJsonWriter`
  and Script/GAM CLI callers. JSON streams per row/entity; text streams without
  joining the complete table. Output fields/order, duplicate properties, named
  floats, encoding and line endings are preserved. Merged TSV still retains its
  preassembled string; explicit Audio recovery still loads whole containers.
- Validation: Shared 53 passing tests plus one symbolic-link privilege skip;
  AWE 84 passing tests plus seven corpus tests excluded by explicit filtering.
  Final portable and AWE Windows GUI Release builds pass with existing warnings
  and none in changed files. [Working state](WORKING-STATE.md) records exact receipts.
- `d6d9a22` includes emissive-strength contract/GLB/native rendering from `8832624`.
  The earlier 49 admission/16 GPU checks remain tied to that renderer checkpoint;
  SDR scaling does not imply HDR, bloom or BMT tone-mapping parity. BMT can adopt
  a chosen commit deliberately; its adapter/corpus acceptance remains separate.
- No BMT files or other consumer pins changed. Active shared source claims: none
  after this committed increment. All remaining M1–M6/TB1–TB6 work stays active.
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
