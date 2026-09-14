# Current implementation work

Updated September 14, 2026. AWE is the active application; Neversoft, Bethesda
and Oregon Trail retain their pinned checkpoints.

**Current batch: AWE Grids, Scenes and Canvas exports.** Implementation is
committed; all 668 portable tests and the Windows GUI build passed.
Grids and Scenes now use Shared's owned jobs and progress controls. GUI and CLI
use the same game-specific composition and export operations. The obsolete local
export runner has been removed, and window shutdown awaits admitted exports.

## Active checkouts

| Location | Current checkpoint | Work |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `37487e2`, branch `work/video-batch-v1` | Shared export failure reporting; capped status footer with full tooltip |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `2234aee`, branch `migration/foundation-integration-v1`, Shared pin `37487e2` | Grids/Scenes presenters and shutdown; Core export/composition operations; Canvas/Entity/Scene CLI adapters; regression tests |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application workflow documentation |

These are tracked repositories and existing Git-linked implementation checkouts.
Core, Media, WinUI and DevTools are projects within `Multitool.Shared`. The main
checkout does not yet contain every implementation-branch change. Routine full
backups, new clones, worktrees and payload copies remain suspended.

## Current integration results

- AWE `56e6a4e` / Shared `37487e2`: portable build passed with 23 existing warnings;
  668 tests passed, 191 explicit corpus skips. Nineteen new cases check actual PNG
  pixels, paths, scene layers, preview reuse, CLI defaults, partial failures and
  cancellation. The first run exposed a grid fixture rejected by the existing
  CLI detector; the fixture was corrected without changing production detection.
- AWE `5ad263a` / Shared `37487e2`: Windows GUI build passed, 19 warnings and
  zero errors. This includes removal of the now-unused local export runner.
  At `2234aee`, the unused synchronous Grids disposal wrapper was removed to fix
  its new CA2012 warning; the window already awaits `DisposeAsync`. This small
  follow-up is committed but has not triggered another full GUI build. The next
  normal application build will verify it; the previous 18 GUI warnings remain.
- Logs remain in `TestOutput/archive-waveform-20260914/ImageWorkflowBatch*`.
  No new source/PDB inventories, detailed review JSON or native harness was added.
- Native export/reset, replacement and active-shutdown interaction for this batch
  remain application-gate work. A build does not establish those behaviors.

Audio's preceding integration at `7a620f1` / Shared `c4f1378` passed 649 portable
tests and its Windows build. Two unsupported local XML comments were corrected
at `72fc18a`. Audio still buffers complete export payloads; streaming is unfinished.

Earlier accepted component checks retain their original source and evidence:
[Textures exports](docs/owned-export-jobs-20260914.md),
[OMT cancellation](docs/awt-omt-cache-cancellation-20260914.md),
[Archive export](docs/awt-archive-batch-20260914.md),
[Scripts filtering](docs/awt-scripts-filter-20260914.md), and
[workflow status ownership](docs/workflow-status-ownership-20260914.md).
These are scoped component results, not completed AWE migration or release readiness.

## Coding cadence and remaining work

Implement complete workflow batches, then run focused regressions and a combined
consumer build. Repeat checks when a failure or behavior change justifies it.
Defer exhaustive analysis, source/PDB inventories, callable reviews and broader
platform/native acceptance to application gates. Preserve existing evidence;
do not create another long report for each small edit.

Next: continue AWE's remaining shared operations and native scene/map adoption.
Richer materials, animation, picking, capture, structured presentation, bounded
media processing and the application acceptance gates remain unfinished.

The [completion plan](docs/completion-program-2026-09-12.md),
[component map](docs/architecture/shared-workflow-design.md),
[application workflows](docs/application-migration-workflows.md), and
[requirements ledger](docs/shared-foundation.md) retain all six milestones,
original requirements, TB1-TB6 and unfinished acceptance work. Application order
remains AWE, Neversoft, Bethesda, then Oregon Trail. Public pushes and releases
remain separate operations.
