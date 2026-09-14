# Current implementation work

Updated September 14, 2026. AWE is the active application; Neversoft, Bethesda
and Oregon Trail retain their pinned checkpoints.

**Completed coding batch: bounded audio processing and shared script exports.**
WAVE metadata and OMT directory readers now skip sample payloads. AWE catalog
scans and CLI extraction use those readers. Raw audio exports use Shared's staged
64 KiB copy, preserving existing output until publication succeeds. Scripts/GAM
GUI and CLI exports share operations and serialization; the GUI uses shared
progress, cancellation and awaited retirement.

**Next coding batch: native Models/Maps material support and AWE adoption.**
The native renderer currently admits base-color textures and Lambert/unlit
lighting. Normal, metallic/roughness, specular and occlusion maps remain unsupported.
Extend rendering before admitting affected models; preserve the existing fallback
until its replacement passes parity.

## Active checkouts

| Location | Current checkpoint | Current component files |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `e57047c`, branch `work/video-batch-v1` | `Core/Operations/StagedStreamExport*`, `OriginalAssetExportOperation.cs`; next: `WinUI.Direct3D12/Scenes` |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `49b9ae2`, branch `migration/foundation-integration-v1`, Shared pin `e57047c` | AudioCatalog, WaveFile, OmtFile, BorrowedBinaryReader, AudioExport operations/CLI, ScriptsTab and Script/GAM operations; next: Models adapters |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application workflow documentation |

These are tracked repositories and existing Git-linked implementation checkouts.
Core, Media, WinUI and DevTools are projects within `Multitool.Shared`. The main
checkout does not yet contain every implementation-branch change. Routine full
backups, new clones, worktrees and payload copies remain suspended.

## Current integration results

- Shared `e57047c`: Core build passed (37 existing warnings); 702 tests passed,
  six explicit platform skips. Original-asset exports retain their source identity,
  hash and no-overwrite policy while using the same bounded copy implementation.
- AWE `72bbf6a` / Shared `e57047c`: portable build passed (46 existing/re-emitted
  warnings); 691 tests passed, 191 explicit corpus skips. Windows GUI build passed
  with 20 warnings and zero errors. The three new GUI findings were corrected in
  `49b9ae2` using explicit existing cancellation defaults and the original concrete
  list parameter; that small follow-up awaits the next normal build. Seventeen
  previous GUI warnings remain.
- Real 8 MiB catalog/list/export tests stay below a 4 MiB managed allocation ceiling.
  A generated large WAVE rejects sample/unused-body reads. OMT v1/v2/v3 fixtures
  verify identities, metadata, cancellation and exact CLI output.
- Existing-file publication uses `File.Replace`: Windows `File.Move` failed while
  the retained source reader was open. The application regression now passes
  without releasing its source early. Script JSON preserves platform newlines;
  plain text/TSV output retains its previous byte conventions.
- Logs: `TestOutput/archive-waveform-20260914/BoundedAudioScripts*`. No new source/PDB
  inventory, detailed review JSON or native harness was added. Native workflow
  interaction and broader corpus/platform checks remain application-gate work.

The preceding image-export batch (`56e6a4e` / `5ad263a`) passed 668 tests and its
GUI build. It shared Grids/Scenes/Canvas processing and removed the local export
runner. Earlier component checks retain their own source and evidence:
[Textures exports](docs/owned-export-jobs-20260914.md),
[OMT cancellation](docs/awt-omt-cache-cancellation-20260914.md),
[Archive export](docs/awt-archive-batch-20260914.md), and
[Scripts filtering](docs/awt-scripts-filter-20260914.md).

## Remaining program and cadence

Implement complete coding batches, then run focused regressions and combined
consumer builds. Repeat checks for failures or material changes. Defer exhaustive
analysis, callable reviews and broader platform/native acceptance to application
gates; preserve historical evidence without another long report for each edit.

Richer native materials/animation, picking, capture, structured presentation,
remaining preview/recovery buffering and application acceptance remain unfinished.
The [completion plan](docs/completion-program-2026-09-12.md),
[component map](docs/architecture/shared-workflow-design.md),
[application workflows](docs/application-migration-workflows.md), and
[requirements ledger](docs/shared-foundation.md) retain all six milestones,
original requirements, TB1-TB6 and unfinished acceptance work. Application order
remains AWE, Neversoft, Bethesda, then Oregon Trail. Public pushes and releases
remain separate operations.
