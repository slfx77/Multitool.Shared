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
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `cb1432e7`, Shared pin `2d498be3`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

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

- Root registered; watcher active. Continuation checkout is clean at `cb1432e7`,
  following `dbc7da1e`, `f91d9fd1`, `f72216a8`, `d57c7ce0` and `d5cde669`.
  Shared remains `2d498be3` at this checkpoint; primary/historical trees preserved.
- Completed first batch: portable locked restore selection, prepared tint cache
  identity and duplicate-name skins, strict textured NIF/SpeedTree corpus oracles,
  bounded PSP CLUMP graph decoding, actual-layer asset-source protection,
  bare Windows `pex` routing and Model Tools layout candidate.
- Validation: 99 candidate/operation cases and 109 PSP/leaf cases pass on Windows
  and Ubuntu. Final Windows PSP/retail/alpha batch passes 60/60; Linux passes 50
  with 10 PSP fixture-lookup fail-skips under investigation. NIF/SpeedTree corpus
  passes 10/10: 119 broad NIFs compared, two textured NIFs; current SpeedTree
  10 carried/0 declined, with missing textures on eight trees. Historical 0/10
  remains unchanged. PSP: 963 inspected, 962 decoded, one exact authored NaN decline.
- Ordinary-analyzer portable and Windows GUI/publish builds pass after the
  analyzer-memory retry. Portable app: zero warnings; tests: 71 inherited warnings;
  Windows: nine existing warnings. Default 4 GiB admission and two slots retained.
  Eight GLBs have zero Khronos errors; four fixtures have four-view Blender parity
  evidence. Published CLI verifies bare `pex`, input protection, partial success
  and byte-identical NIF exports. Full evidence is in BMT
  `docs/validation/material-resume-20260920.md` and its local TestOutput receipts.
- Computer-use native pipe remains unavailable. Actual GUI resize/localization,
  replacement, cancellation and shutdown are gaps. No Bethesda renderer or
  complete M2.1/release acceptance is claimed; legacy production dispatch stays.
- Next active files: `NifNeutralSceneAdapter`, material/corpus tests,
  `Directory.Packages.props`, viewport keyboard/focus wiring and source-contract
  tests, and both application lockfiles. Exact Shared `8832624` is reviewed through
  its emission/native increment and will be deliberately adopted with focused
  consumer validation. BMT does not edit Shared source. The agreed default-one
  emissive-strength contract is implemented by its owner; thank you. No action
  needed from foundation for this batch.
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
