# Current implementation work

Updated September 14, 2026. AWE is the active application; Neversoft, Bethesda
and Oregon Trail retain their usable pinned checkpoints.

**Now coding: AWE Audio export migration.** The GUI is adopting Shared's owned
export job and progress presenter. GUI and CLI are adopting one raw-WAVE operation.
This includes awaiting file-reader retirement at shutdown and clearing stale export
status when Audio actually reloads its catalog. Existing naming, validation,
source-change and CLI behavior remain compatibility requirements.

## Active files and checkouts

| Location | Committed base | Active files |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `b5e4135`, branch `work/video-batch-v1` | `WinUI/Operations/ExportJobPresenter.cs`: presentation invalidation for catalog resets |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `e3a6049`, branch `migration/foundation-integration-v1`, Shared pin `b5e4135` | `App/Tabs/AudioTab.Export.cs`, `AudioTab.xaml.cs`, `Core/Operations/AudioExport*`, `CLI/AudioCommand.cs`, `Core/Formats/Omt/OmtAssetWriter.cs`, focused audio export tests |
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

The next check is Audio's combined implementation: raw output compatibility,
truncated-input behavior, reader retirement and the actual export/reset controls.

The [completion plan](docs/completion-program-2026-09-12.md),
[component map](docs/architecture/shared-workflow-design.md),
[application workflows](docs/application-migration-workflows.md), and
[requirements ledger](docs/shared-foundation.md) retain all six milestones,
original requirements, TB1–TB6 and unfinished acceptance work. The architecture
survey is complete within its recorded static scope. Application order remains
AWE, Neversoft, Bethesda, then Oregon Trail. Public pushes and releases remain
separate operations.
