# Bethesda session handoff

**September 22 continuation:** use the newer
[BMT goal and UI handoff](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/session-handoff-20260922.md)
and canonical mailbox for current state. BMT is at `e38d0e30`, Shared `20e4e2c`,
with preserved uncommitted caption/asset-crash repairs. Their validation timed out
before compilation. The older checkout table and active-work descriptions below
are historical; preservation, ownership and the full program scope remain active.

Originally recorded September 20, 2026 from read-only checkout inspection; continuation status updated after the first implementation batch. Resume BMT in a separate session while the existing session continues Shared/AWE. **The user explicitly authorized this parallel BMT work as an exception to the serial application sequence.** It changes ownership and scheduling, not scope: retain M1–M6, original requirement IDs, TB1–TB6, unfinished workflows and independent release acceptance.

The new **root session's first actions** are to read the canonical `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`, then register itself and start notifications:

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py register --role bethesda
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py start
```

Registration uses the new root session's `CODEX_THREAD_ID`; subagents must not register in its place. See [notification lifecycle](inter-session-coordination.md). This uses the local helper, without changing runtime/global configuration. Use the canonical [INTER-SESSION.md](../INTER-SESSION.md), not an older consumer-pinned copy, and record the checkout and active files there before editing.

The Shared/AWE session owns the Shared implementation branch and AWE migration. Read the canonical [INTER-SESSION.md](../INTER-SESSION.md) for current commits and active file ownership; these advance independently of this handoff. Shared main contains coordination records. Do not edit its implementation tree or move another consumer pin.

## Resume checkout and preserved work

| Location | Observed state | Use |
| --- | --- | --- |
| `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` | Committed `work/bmt-material-preparation-20260912` at `f6290ffe`, with deliberately adopted Shared gitlink `88326240d9603a2092886934eed6d63275fdbcf7`; application-owned Shadowkey pack/native preview integration is in progress; DDXConv `805ef26b605be360ff0ca25aa9a54435be51bcfe` | **Current committed BMT implementation and resume location.** Reuse this existing worktree. |
| `C:/dev/Multitool/BethesdaMultitool` | `main`, `c94ac2f1c18922919a231f689238bb768e427191`; 255 status entries, including 107 untracked entries | Preserve the primary working tree and index. Its nested Shared checkout is clean at `2d498be3`, but the current index does **not** contain a Shared gitlink. Modified `.gitmodules` is not a committed pin. |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/Xbox360MemoryCarver` | Older detached `c94ac2f1`; 213 status entries, including 79 untracked entries | Historical dirty implementation snapshot. Its nested Shared `.git` points through an obsolete `Xbox360MemoryCarver` path and Git cannot open it. Do not use it for current builds or silently repair/reset it. |

The primary and historical trees contain substantial shell/Explore, actors/equipment, dialogue/LIP/sidecars, native viewport/GPU, media, CHD/disc, export/adapters, localization, test and dependency-lock work. Their deleted files are also intentional working state, not cleanup candidates. Do not reset, clean, mass-copy, overwrite or transfer whole trees. Recheck status before any bounded integration. Other existing BMT worktrees include `bmt-coverage-20260912` and `TestOutput/pending-m2-1/bmt-presnapshot-20260912`; they are not the resume target.

The implementation descends from full-source checkpoint `fb75e345` (`refs/validation/foundation-20260912-build-v2`), followed by `59c63252` (material preparation), `69863e2c` (independent neutral skin placements), and `9f08c55d` (Windows dependency locks). The primary checkout's old HEAD alone does not contain this implementation. Preserve existing recovery snapshots; create no routine clone, worktree, backup generation or payload copy for this handoff.

## September 20 continuation checkpoint

BMT `cb1432e7` records the first batch: portable locks, material/skin fixes and
textured corpus acceptance, bounded PSP CLUMP graph decoding, asset input
protection, bare Windows `pex` repair and Model Tools layout. See the authoritative
[BMT receipt](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/validation/material-resume-20260920.md).
Portable and Windows GUI/publish builds pass; 99 focused cases and 109 PSP/leaf
cases pass on Windows and Ubuntu; the final Windows retail/alpha batch passes 60.
Actual GUI workflow acceptance remains unavailable through the native control pipe.
The original inspection findings below are historical where this receipt supersedes them.

The next checkpoint is `3abd7ae5`: reviewed Shared adoption/focus `8a611c5d`,
prepared emission `a61fb269`, portable corpus locators `48da2936` and classic-media
requirements. Shared is pinned to exact `88326240`. The
[emission receipt](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/validation/emission-adoption-20260920.md)
records portable builds, Windows 111/184/11 and Ubuntu 208 zero-skip checks,
ten error-free Khronos GLBs and four pixel-identical neon Blender views. Current-pin
Windows profiler/GUI/publish and native capture remain pending. Linux evidence
executes Windows-built portable binaries in WSL over NTFS; no Linux source build
or publish is claimed. The old PSP fixture lookup failure is resolved.

The following checkpoint is `f6290ffe`: PSP authored mips and Shadowkey neutral
fidelity. Its [receipt](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/validation/travels-fidelity-20260920.md)
records 54/54 zero-skip cases on Windows and Ubuntu WSL, a locked portable build
with zero application warnings and 71 inherited test warnings, exact original
Shadowkey counts (193 carried / 33 declined / 11 empty) and eight independently
verified authored PSP mip levels. Both earlier Shadowkey baseline runs also passed.

Active application files now include ShadowkeyPackPreviewSource, AssetBrowserTab
pack-slot/native UI and lifecycle, ShadowkeyNativePresentation, Explore/MainWindow
graphics ownership, Windows reference/locks and focused tests/docs. Reviewed source
changes are applied; their compilation, tests and actual native/GUI acceptance
remain pending. Source replacement is serialized and native disposal failure keeps
its window prerequisites retained; the pinned presenter cannot retry disposal.
Recheck status and the canonical mailbox before builds. Legacy NIF production
export dispatch and the full M1–M6/TB1–TB6 program remain active.

## First work and current boundaries

Application source paths below are relative to `src/BethesdaMultitool/` in the resume worktree unless a repository-level path is given.

Start with the existing material/skin candidate, rather than restarting the architecture survey. Read BMT's `docs/material-preparation-candidate.md`, then `Core/Formats/Nif/Rendering/Export/NifMaterialPreparation.cs`, `NifNeutralSceneAdapter.cs`, `GlbWriter.cs`, and their focused tests. The candidate document's original “not compiled” statement is superseded only by the later `9f08c55d` Windows GUI build/startup result: its scene/material tests, corpus correspondence and rendering parity still need their own execution. Startup does not authorize retiring legacy dispatch.

| Existing implementation / accepted boundary | Remaining BMT work |
| --- | --- |
| Shared shell/settings/localization; one Explore source across Data/Maps/Assets; retained record, save and reference views | Adopt current workflow context/status ownership and common browser/table/gallery/filter compositions while preserving actual source and navigation owners. |
| Shared asset check selection, bounded thumbnail workers, asset/dialogue native media transport and source retirement | Complete List/Thumbnail/cache/poster/waveform adoption and custom classic-video transport. Frame-timer video is still application-owned. |
| Shared `NativeViewport` surface/lifetime hosting; substantial Bethesda rendering, camera, animation, picking and capture | Material/skin candidate acceptance and broader normalized-scene/rendering adoption; common camera/inspection/map presentation without fidelity loss. |
| Actor statistics, seeded generated inventory/equipment and corresponding preview/export; TRI/EGM readers; FO3/FNV voice lookup, LIP inspection and native DialogueViews diagrams | Character documents/portraits, EGM render/CLI adoption, synchronized actor facial/body/audio playback, Skyrim FUZ/audio/LIP, and full game/platform coverage. Audio transport or LIP inspection alone is not immersive playback. |
| Independent recovery/conversion tools and CLI routes | Shared executable operations and presentation, preserving donor ordering, partial success, output identity and provenance; quality, analyzer, performance and release work remain open. |

Use [the BMT route inventory](architecture/routes-bmt.md) and its JSON for concrete destinations and adapters; it is bound to `9f08c55d` / `2d498be3`. Existing implementation is not completion of every route. The historical bare-Windows `pex` routing gap is resolved by the continuation; Model Tools layout is implemented with GUI acceptance pending. Retain the bounded voice-extraction requirement and incomplete full quality gate. Maintain affected ledger entries instead of replaying old broad verification.

## Build, focused tests and startup

Run in PowerShell 7 from the implementation worktree. Its installed wrapper uses the recorded Shared coordinator: two machine slots, checkout exclusion, default 4 GiB free-memory admission, and BMT isolated compilation. Do not independently build that submodule while its consuming application is building. Do not inherit an earlier AWE memory-threshold exception or bypass coordination with direct SDK builds.

```powershell
Set-Location C:/dev/Multitool-worktrees/bmt-material-preparation-20260912
git status --short
git submodule status

# Portable focused test build; Bethesda's default profile supplies BuildTestsOnly=true.
pwsh -NoProfile -File tools/scripts/build.ps1 -Project tests/BethesdaMultitool.Tests/BethesdaMultitool.Tests.csproj -Framework net10.0 -Property RestoreLockedMode=true

# Run only the relevant already-built tests, with bounded concurrency.
& ./shared/Multitool.Shared/tools/validation/bmt-test.ps1 -Repo (Get-Location).Path -FilterClass '*NifMaterialPreparationTests','*NifNeutralSkinPlacementTests','*NifNeutralSceneAdapterTests' -Label bmt-material-resume -MinimumExpectedTests 69 -MaxThreads 4 -FailSkips

# GUI build keeps ordinary analyzers and shader generation enabled.
& ./tools/scripts/build.ps1 -Full -Project src/BethesdaMultitool/BethesdaMultitool.csproj -Property RestoreLockedMode=true -BuildArgs @('--framework','net10.0-windows10.0.19041.0')

# Launch the built GUI for interactive review; optional --file/--view choose a fixture.
& ./src/BethesdaMultitool/bin/Release/net10.0-windows10.0.19041.0/win-x64/BethesdaMultitool.exe
```

Capture build output to a file when gathering evidence. Check copy-lock warnings and actual assembly/PDB correspondence before trusting old `bin` contents. Never run BMT tests unfiltered: use the wrapper with a meaningful matching minimum. Retail, GPU and shader tests remain explicit opt-ins; private corpora stay external. Old package-feed commands in `docs/shared-explore-adoption.md` describe historical acceptance, not current source-project consumption. No build or launch was performed for the original read-only handoff; subsequent execution is recorded in BMT's material candidate document and the canonical mailbox.

The September 20 continuation adds `packages.net10.0.lock.json` for the portable
profile, retaining exactly the original portable dependency entries.
`packages.lock.json` remains the full graph lock. Both portable and full
locked restores passed. The adopted Shared wrapper's `-Framework` now selects only `TargetFramework`;
restore rejects `-Framework` because restore requires the declared graph. Use the
full profile for Windows and preserve `RestoreLockedMode=true`. The 69-case minimum
covers current material preparation (30), skin placement (17) and adapter (22)
cases; corpus/helper/CLI suites run separately. Use serial compiler analysis and
an isolated 12 GiB compiler heap for this checkout's ordinary analyzer build when
following the recorded retry; machine admission remains 4 GiB and two slots.
Current-pin Windows GUI/publish and actual GUI workflow acceptance remain separate.

## Fidelity and shared extension boundaries

Bethesda remains the rendering/camera/animation/inspection reference; AWE remains the native WinUI visual/layout reference. Inspect `App/Controls/BethesdaSceneViewer/`, `Core/Formats/Nif/Rendering/D3D12/Viewer/`, `App/Controls/WorldView3D/`, `WorldMap/`, and the `BethesdaRendererProfiler` / `BethesdaMap2DProfiler` entry points before extraction. Shared host adoption does not replace the Bethesda renderer. Keep direct normalized data and stable occurrence identities; do not require a GLB round-trip for native viewing.

The material candidate reuses one preparation policy for legacy and neutral output, with independent pixel/factor tests. Its pinned Shared contract still cannot represent every emissive/HDR, water/glass or Bethesda shader state; vegetation wind/billboard/LOD and other explicit declines remain. Skin placements retain original node prefixes, independent palettes/binds, complete influences and original mesh-part ordinals. Preserve those contracts and source immutability when extending Shared. The adopted `88326240` includes prepared emission transport and later native work, but adoption is not complete BMT rendering parity. Consult the canonical mailbox for newer owner commits; their availability does not change BMT’s pin. Propose reusable contract changes through [INTER-SESSION.md](../INTER-SESSION.md), agree ownership, then adopt an exact reviewed commit with focused consumer evidence.

Keep record/load-order resolution, NIF/game materials, actor generation/seed/equipment, INFO/voice identity and codec revisions in BMT adapters. Shared may own reusable scene, map, character, inspection, decoded-media and executable-operation contracts. Map focus/picks must retain source generation, world/cell, coordinates/units and placement identity; pose evaluation alone does not implement lighting/material/normal parity.

Explore replacement must never mutate recovery inputs or running jobs. File Carver's separate SingleFile instance, Game Repacker, DDX converter, DMP-to-ESM ordered donors and batch recovery keep independent source/options/cancellation/output ownership. Preserve original-byte export, donor precedence, successful outputs on partial failure and provenance. See [repacker baseline](repacker-baseline.md) and BMT's `docs/repack-baseline-2026-09-12.json` when changing those paths.

Further references: [workflow ownership design](architecture/shared-workflow-design.md), [application workflow ledger](application-migration-workflows.md), [build coordination](build-coordination.md), [completion scope](completion-program-2026-09-12.md), and [current Shared/AWE state](../WORKING-STATE.md). The parallel-session authorization above supersedes their older serial-only scheduling wording; every unfinished feature and acceptance obligation remains.
