# Current implementation work

Updated September 14, 2026. AWE is the active application; Neversoft, Bethesda
and Oregon Trail retain their usable pinned checkpoints.

**Current slice: AWE Audio export migration is implemented and has passed its combined build/test check.**
The GUI now uses Shared's owned export job and progress presenter. GUI and CLI
use one raw-WAVE operation.
This includes awaiting file-reader retirement at shutdown and clearing stale export
status when Audio actually reloads its catalog. Existing naming, validation,
source-change and CLI behavior remain compatibility requirements.

## Active files and checkouts

| Location | Committed base | Active files |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `c4f1378`, branch `work/video-batch-v1` | `WinUI/Operations/ExportJobPresenter.cs`: presentation invalidation for catalog resets |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `7a620f1` plus the local-comment follow-up, branch `migration/foundation-integration-v1`, Shared pin `c4f1378` | `App/Tabs/AudioTab.Export.cs`, `AudioTab.xaml.cs`, `Core/Operations/AudioExport*`, `CLI/AudioCommand.cs`, `Core/Formats/Omt/OmtAssetWriter.cs`, focused audio export tests |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and application workflow/acceptance documentation |

These are tracked repositories and existing Git-linked implementation checkouts.
Shared Core, Media, WinUI and DevTools are projects within `Multitool.Shared`.
The main checkout does not yet contain every implementation-branch change.
No routine backup generations, new clones, worktrees or payload copies are planned.

## Last completed integration check

[Shared export jobs and AWE Textures](docs/owned-export-jobs-20260914.md):

- Shared `b5e4135`: 692 portable tests passed; six explicit platform skips.
- AWE `9b0e3fe`: 643 portable tests passed; 191 explicit corpus skips.
- AWE `e3a6049` / Shared `b5e4135`: Windows build passed with 18 existing warnings.
  This follow-up fixes a Windows-only presenter warning; portable evidence retains
  its original source identity.
- The matching application passed selected, shown, filtered-all and malformed
  texture export checks. Three outputs passed independent complete RGBA comparison;
  four screenshots were reviewed. The app closed normally and restored preferences.
- Native cancellation/replacement timing, broader corpus/platform acceptance and
  the verbose malformed-image diagnostic/footer remain open. This is a component
  checkpoint, not completed AWE migration or release readiness.

Earlier accepted work retains its own source and evidence:
[OMT thumbnail cancellation](docs/awt-omt-cache-cancellation-20260914.md),
[Archive export](docs/awt-archive-batch-20260914.md),
[Scripts filtering](docs/awt-scripts-filter-20260914.md), and
[workflow status ownership](docs/workflow-status-ownership-20260914.md).
Historical progress text remains in Git history; existing receipts are preserved.

## Execution cadence

Implement complete workflow slices, then run focused regression tests and one
consumer build/interaction check at the integration boundary. Do not repeat full
builds, source/PDB inventories, native probes or long evidence reports for each
small edit. Broader analysis, cross-platform checks and detailed callable reviews
remain application/release gates, with pending work recorded honestly.

Audio's combined portable build and suite pass at `7a620f1` / `c4f1378`:
649 passed, 191 explicit corpus skips, including all six new export cases. The
Windows GUI build also passed (22 warnings, including two new local XML comments
emitted twice). C# rejects XML documentation on local functions; those two comments
were converted to ordinary comments afterward, without behavior changes. This
comment-only follow-up does not trigger another full build/test cycle. Detailed
native export/reset and active-shutdown interaction remain pending; no new native harness or source/PDB inventory was
created for this slice. The source-hashed callable review backlog includes the
new Audio changes and remains an application gate.

Next coding batch: migrate the remaining Grids and Scenes export callers, preserve
their selected-preview/options behavior, and retire the obsolete local export helper
after all callers have moved. Broader native acceptance follows that integration.

The [completion plan](docs/completion-program-2026-09-12.md),
[component map](docs/architecture/shared-workflow-design.md),
[application workflows](docs/application-migration-workflows.md), and
[requirements ledger](docs/shared-foundation.md) retain all six milestones,
original requirements, TB1Ã¢â‚¬â€œTB6 and unfinished acceptance work. The architecture
survey is complete within its recorded static scope. Application order remains
AWE, Neversoft, Bethesda, then Oregon Trail. Public pushes and releases remain
separate operations.
