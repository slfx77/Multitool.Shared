# Current implementation work

Updated September 13, 2026. This is the short entry point for finding active work.
The full accepted program remains in [the completion plan](docs/completion-program-2026-09-12.md).

Routine full backup generations are suspended following the owner's disk-space
report. The prepared v21 backup and corrected-source build requests have not run.
See [storage retention](docs/storage-retention.md) for the current constraints.
Shared `main` also reuses one Linux NuGet cache for source-only validation runs;
historical package checks retain their existing isolation. Existing data has not
been deleted. The active media candidate below has not yet adopted this tooling change.

## Where the code is

`C:\dev\Multitool\Multitool.Shared` is a Git repository. Core, Media, WinUI and
DevTools are projects in that repository, not separate repositories. Its root
checkout is on `main`. The newest implementation is currently on local candidate
branches, so browsing `main` alone does not show all current application changes.
The `.worktrees` directories are Git-linked checkouts of the same repository.
Their commits are real Git commits; they are not untracked copies.

| Active checkout | Branch | Current work |
| --- | --- | --- |
| `C:\dev\Multitool\Multitool.Shared\.worktrees\media-process-v1` | `work/video-batch-v1` | Shared sequential jobs; committed at `e283a950bf815dab3d2ba297095da350cb2e01f1` |
| `C:\dev\Multitool-validation\20260913-poster-options\NeversoftMultitool` | `migration/video-batch-v1` | GUI/CLI adoption, cancellation and shutdown; committed at `fa0c3c729532aeedaeedb4c5b911d1764d63be85` |
| `C:\dev\Multitool\Multitool.Shared` | `main` | Program records and the scoped owned-image 0BSD changes |

The Neversoft candidate uses its actual `shared/Multitool.Shared` Git submodule,
now checked out at `e283a950bf815dab3d2ba297095da350cb2e01f1`. Application originals
and their staged changes remain preserved. AWT, Bethesda, OTV and CorpusTool are
not being edited in this increment. No pushes or releases are included.

## Files being changed in this increment

Paths below are relative to the corresponding **active checkout**, not `main`.

- Shared: `src/Slfx77.Multitool.Core/Operations/SequentialOperation.cs`,
  `SequentialOperationRequest.cs`, `SequentialOperationItemResult.cs`.
- Shared tests: `tests/Slfx77.Multitool.Core.Tests/SequentialOperationTests.cs`
  and `SequentialTestOperation.cs`.
- Neversoft: four `VideoConversion*.cs` files under
  `src/NeversoftMultitool/Core/Formats/Video/`.
- Neversoft GUI: `VideoConverterTab.xaml.cs`,
  `VideoConverterTabConversionController.cs`, `VideoConverterTabOperations.cs`
  under `src/NeversoftMultitool/App/Tabs/`.
- Neversoft CLI: `src/NeversoftMultitool/CLI/SfdCommand.cs`.
- Neversoft tests: `VideoConversionOperationTests.cs` and its two
  `VideoConversionTest*.cs` helpers under
  `tests/NeversoftMultitool.Tests/Core/Formats/Video/`.
- Both repositories: matching `docs/complexity/` reviews. Neversoft's concise
  adoption record is `docs/shared-video-batch-candidate.md`.

The scoped licensing updates are also visible directly on Shared `main` in
`src/Slfx77.Multitool.Media/Images/NOTICE.md`,
`src/Slfx77.Multitool.WinUI/Images/NOTICE.md` and
`docs/owned-source-licensing.md`. The copied application MIT licenses have been
removed from those two directories. Reviewed owned image-buffer and image-control
adaptations use 0BSD; method bodies and source-history references are preserved.
Other source scopes and third-party dependencies retain their current terms
pending their individual reviews.

## What is verified

The portable Neversoft application and test project compiled at `bd7d7c0e` with
Shared `99a2568`: zero errors and 772 warnings. Fourteen findings in the new
adapter/test files have since been corrected, with source-hashed reviews
refreshed. The current corrected source requires its own build result. The
portable target does not compile the GUI.

Ten new Shared cases and six Neversoft cases are committed. Earlier focused
test requests timed out before the coordinator's 4 GiB free-memory admission
threshold, so no tests ran. Existing CLI regression tests remain unchanged.
Runtime and native GUI acceptance remain open.

Separate bounded external FFmpeg commands produced posters for existing SFD,
Bink and PSMF game files. That verifies codec execution and output dimensions;
it does not establish visual fidelity or managed/GUI integration. Receipts are
under `TestOutput/ffmpeg-game-poster-v1` in the root Shared checkout. Generated
receipts from earlier checkpoints have verified external backups. This increment's
new receipts remain local while the storage audit is active; `TestOutput` is not source.

This increment advances milestone 3. It does not complete the overall migration.
Native viewer fidelity/adoption, maps and inspection, actor portraits, dialogue,
remaining consumer controls, quality coverage and platform publish checks remain
open in the existing plan. Candidate commits stay separate from release readiness.
