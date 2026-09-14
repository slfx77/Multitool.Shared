# Current implementation work

Updated September 14, 2026 (UTC). This is the short entry point for active files and verification.
The full accepted program remains in [the completion plan](docs/completion-program-2026-09-12.md).

**Current task: extract shared serialized export ownership, starting with AWE Textures.**
The latest accepted checkpoint is AWE `646a1f2` / Shared `64862fdd`:
[OMT thumbnail cancellation](docs/awt-omt-cache-cancellation-20260914.md) now
cancels contended cache initialization without disabling later requests on the
same owner. The portable suite passes 637 cases with 191 explicit corpus skips;
the portable build has 23 existing warnings and the Windows build has 18.
Five portable and six Windows assembly/PDB pairs match source; the Windows
manifest accounts for 641 runtime files. No new native interaction is claimed
for this portable adapter repair.

The preceding AWE `622d35aa` / Shared `64862fdd` checkpoint retains its own evidence:
[Archive's GUI/CLI batch](docs/awt-archive-batch-20260914.md) now uses Shared's
ordered operation and one application item-failure adapter. The portable suite
passes 636 cases with 191 explicit corpus skips; the GUI build passes with 20
existing application warnings. Its matching payload passes 149 native observations,
three reviewed captures and five exact original outputs, then exits normally.
Duplicate identities, partial failure, retained focus/checks and completed-source
replacement pass. In-flight native source replacement and full footer layout
remain open; the two earlier failed helper attempts retain their own evidence.

At the preceding AWE `a94d1553` / Shared `64862fdd` checkpoint,
[Scripts filtering](docs/awt-scripts-filter-20260914.md) now uses the existing
Shared controller. The portable suite passes 628 cases with 191 explicit corpus
skips. The GUI build passes with 20 existing application warnings; its matching
payload passes 608 native observations and four separately reviewed captures,
then exits normally with code 0. Filtering retains selected details and playback,
exclusion stops and resets dialogue, and hidden same-file/cross-file links and
Back navigation pass. The source-review reconciliation of a queued text change
was not deliberately forced as a native interleaving.

The next implementation covers shared `Core/Operations` job ownership and AWE's
`App/Helpers/ExportRun.cs` / `App/Tabs/TexturesTab.Export.cs` adoption. The current
helper loses confirmed output counts when a later item cancels or fails, and
disposal cancels without draining writes. Extend the existing shared sequential
runner with serialized ownership and asynchronous retirement; retain per-format
processing and output policies. Other callers remain on their existing helper
until their own adoption passes. No clone, worktree, backup generation or payload
copy is part of this work.

AWE remains the only active consumer. Neversoft, Bethesda and Oregon Trail retain
their recorded pins. All six milestones, original IDs, TB1–TB6 and unfinished
acceptance remain in scope. The all-application architecture gate passed at
`7ff5a25`, with 612 source hashes checked against the
[component map](docs/architecture/shared-workflow-design.md).

| Active location | Files / committed state | Next check |
| --- | --- | --- |
| AWE integration checkout | `646a1f2` pins Shared `64862fdd`: Archive shared batch and OMT cancellation repair are committed | OMT portable 637/191 and source-bound Windows build pass; next adopt shared serialized ownership in Textures |
| Shared implementation checkout | `64862fdd`: `Core/Workflows/WorkflowStatus*`, `WinUI/Workflows/ScopedWindowWorkflowServices.cs`, `Controls/ExploreShell.cs`, portable tests and the native registration probe are committed | Shared Core passes 673/6 and native registration passes 15/107; application acceptance remains separate |
| Shared main | This record, [OMT cancellation evidence](docs/awt-omt-cache-cancellation-20260914.md), [Archive batch evidence](docs/awt-archive-batch-20260914.md) and earlier scoped results | Keep each result tied to its own committed source and payload; broader gaps remain separate |

[Workflow status ownership](docs/workflow-status-ownership-20260914.md) now has a
shared implementation and committed AWE adoption. Status carries its admitted
source/request authority through asynchronous completion; only the shell's settled
successful pane supplies the global footer. Inactive pane results are retained,
Settings hides them, and the existing source, preview, job and disposal owners
remain. Direct Models catalogs keep independent request authority; exports keep
their captured inputs and local progress/results.

Shared Core Build 2 passes with 37 existing warnings and no errors, followed by
673 passed tests and six explicit Windows symbolic-link privilege skips. The
31 omitted test cancellation tokens are repaired at `64862fdd`. Shared Gallery
Build 1 passes with six emitted Gallery warnings; unchanged dependencies were not
recompiled, so that log does not establish 24 additional warning repairs. The
exact payload passes **15 native cases / 107 assertions**, including failed and
reentrant effective-presentation notifications, and exits normally with code 0.
Six assembly/PDB pairs and 605 runtime files / 240,876,323 bytes correspond.

AWE `WorkflowStatusAwtGuiBuild2` passes at `3e54e624` / `64862fdd` with 20 emitted
application warnings and no errors in 55.09 SDK seconds / 58.057 seconds overall.
Six assembly/PDB pairs and 641 runtime files / 249,089,705 bytes match. The 16 new
application diagnostics and three existing cancellation-order diagnostics from
Build 1 are repaired; 25 dependency warnings were not re-emitted and are not
repairs. The earlier `d8219a0` / 64-warning Build 1 remains recorded separately.
The exact payload passes **786 observations, 43 exact footer readings and all
three native segments**. Eight captures were separately reviewed; PID 57040
closes normally with code 0, unchanged source/payload and restored preferences.
Pseudo-localized Audio inspector clipping and remaining domain/implementation
wording stay open. Broader request races and full migration remain separate.
Other authored findings remain actionable; only the exact documented 17 upstream
SharpGLTF warnings retain their exception.

The preceding [route adoption](docs/awt-explore-registration-20260914.md) remains
accepted at `2a6e81e` / `4a50477`: three native segments, 702 observations, eight
reviewed captures and normal exit. That run exposed the inactive-pane footer gap
which this increment addresses; it does not accept the new payload. The
[splitter lifecycle](docs/splitter-lifecycle-native-20260914.md) retains consecutive
15/164 passes at `4a50477`, while the earlier Models/shutdown and portable results
retain their own commits. No original requirement or TB completion state changes
with this focused component gate.

## Historical scoped checks

The scoped AWE build `ScenesSplitterGuiBuild1` passes with 48 warnings and no
errors in 83.05 SDK seconds. Six assembly/PDB pairs and 641 runtime files match
`4404803` / `bc7a71e`. Scenes run 8 exits normally with 636 observations, retained
source/payload/fixtures and restored preferences. All 11 captures were inspected:
the layer count and both action captions fit at 300 DIP in English and pseudo-
localization; the actual splitter names update without replacing their peers.
The older pseudo-localized Layers explanation still has a visible clipping gap.
The three latest failed helper attempts remain recorded; full locale, rendering
and migration acceptance is not inferred from this scoped pass.

AWE `ResponsiveInspectorGuiBuild1` passes with 48 warnings and no errors in
66.76 SDK seconds. Six assembly/PDB pairs match source; its runtime manifest has
641 files / 248,939,688 bytes. The Shared gallery build passes with 30 warnings
and no errors; its six assembly/PDB pairs and 605 runtime files also match source.
Owned warnings remain actionable. No new portable-suite result is claimed for this
Windows-only change. See [the shared native result](docs/responsive-selector-native-20260914.md)
for exact evidence and all four preserved earlier failed attempts.

Scenes at `8b8791a` / `18e7115` renders the 640×6720 companion-backed scene and
passes the revised native helper with normal exit 0, unchanged source/payload/fixtures,
and restored preferences. All 22 layer checkboxes expose their names/source summaries;
two `oil01` placements toggle independently. Eight panel transitions retain state,
and the English/pseudo-localized viewport retains its 286-pixel scroll offset.
All three inspector captions now remain complete at both 360 and 300 DIP. The
separate existing layer-count/action row is cramped at 300 DIP with translated
text; it is not accepted as a completed layout. [Scripts' corrected native check](docs/awt-scripts-panels-20260914.md)
passes eight Space-key transitions, effective and blocked physical splitter drags,
retained playback through panel changes, and stopped/reset playback on Settings.
Its earlier decorative-Border lookup failure remains recorded. Shared splitter
names now pass their native probe and the current Scenes consumer check. [Models' native check](docs/awt-models-panels-20260914.md)
passes retained ASE camera state and Granny catalog/animation-option presentation;
legacy toolbar clipping and English detail values remain open. Its earlier helper
failure on an unfinished JSONL record remains recorded. Textures now passes retained
image, search, thumbnail selection, settings and panel/language checks. Its three
earlier helper failures remain recorded. Levels passes retained Story 108, keyboard
panel transitions, language changes and normal close with no post-baseline reload;
its first helper incorrectly used a live-process waiter during post-exit log draining.
These earlier results remain tied to `8b8791a` / `18e7115`; the new Scenes row at
`37650cd` and Shared splitter correction are accepted only within the current
`4404803` / `bc7a71e` Scenes scope described above.

The earlier scoped Grids consumer acceptance is AWE
`ca97ab9f6b6e0c5dc7f11ea6204da49f5ac04ab3`, pinning Shared `c66326b`.
The Grids pane uses the shared browser and inspector panels. Its locked Release
build passes with 23 application warnings and no errors; all six assembly/PDB
pairs correspond to source. The actual `sbhappy` grid renders and passes eight
Space-key collapse/expand transitions, retained list/preview/zoom/filter/marker
and inspector state, localized commands and navigation retention. All six captures
show native content; normal exit is 0, source/payload unchanged, preferences restored.
This does not establish new splitter-drag, restart, export, parser or broader map
fidelity acceptance. See [the scoped Gen4 result](docs/awt-gen4-panels-20260914.md).

Earlier completed increments remain tied to their original source:

- [Shared panels and captions](docs/awt-collapsible-panels-20260914.md): Shared native
  probe passes 11 cases / 62 assertions. AWE `76ea00b` passes Audio visual and
  keyboard checks, physical resizing, playback through collapse, stopped/reset
  playback on navigation and fresh-window panel defaults. Granny 1 choices update
  while their menu stays closed. Portable tests pass 605 cases with 191 explicit
  corpus skips at `e70428a`; subsequent changes in this slice are Windows-only.
- [Window ownership/localization](docs/awt-window-localization-20260914.md): AWE
  `14257e3` / Shared `448d822` removes remaining window/language globals and passes
  seven-pane, Archive/export, waveform and native Models interaction checks.
- [Catalog loading](docs/shared-catalog-load-20260914.md): Shared `281c7ab`, AWE
  `ef8e979`, seven folder panes using one actual loader implementation.
- [All four GUI startups](docs/gui-startup-20260914.md): each recorded Release
  payload rendered its window and Settings, remained responsive and exited 0.
  These are historical startup checks, not full migration or release acceptance.

Remaining AWE work includes remaining side-panel acceptance and narrow-layout repairs, remaining workflow-context integration,
Levels/Granny 2 locale checks, common browser and operation adoption, native scene
fidelity and the rest of the applicable program. Owned warnings remain actionable;
the exact 17 documented upstream warnings are the only inherited exception.
Read [native GUI verification notes](docs/validation/native-gui-acceptance-notes-20260914.md)
before repeating desktop checks.

Routine full backups, new clones/worktrees and payload copies remain suspended.
Local Git checkpoints preserve source; no pushes or publication are part of this work.

## Where the code is

`C:\dev\Multitool\Multitool.Shared` is a Git repository. Core, Media, WinUI and
DevTools are projects in that repository, not separate repositories. Its root
checkout is on `main`. The newest implementation is currently on local candidate
branches, so browsing `main` alone does not show all current application changes.
The `.worktrees` directories are Git-linked checkouts of the same repository.
Their commits are real Git commits; they are not untracked copies.

| Active checkout | Branch | Current work |
| --- | --- | --- |
| `C:\dev\Multitool\Multitool.Shared\.worktrees\media-process-v1` | `work/video-batch-v1` | HEAD `64862fdd`; workflow status Core passes 673/6 and native registration passes 15/107. Earlier splitter lifecycle evidence remains `4a50477`; production helper remains `fe610d3`. |
| `C:\dev\Multitool-validation\20260913-poster-options\NeversoftMultitool` | `migration/video-batch-v1` | Matching Shared fix adopted; GUI build and startup passed at `c19f092306ba0df29f63f4cca182c3a81a8863ab` |
| `C:\dev\Multitool-worktrees\bmt-material-preparation-20260912` | `work/bmt-material-preparation-20260912` | Windows GUI dependencies locked alongside existing CLI entries; GUI build and startup passed at `9f08c55d2631803a5e39f691e0ad71dc93c250cc` |
| `C:\dev\Multitool-validation\20260912-integration\AweMultitool` | `migration/foundation-integration-v1` | `646a1f2` / Shared `64862fdd` commits the OMT cancellation repair. Portable 637/191 and source-bound Windows build pass. Shared export ownership is next. Archive native 149/three captures and earlier acceptance retain their original source. |
| `C:\dev\Multitool-validation\20260912-build-v1\OTWINRe` | detached checkpoint | GUI build and startup passed at `27b1e64e69b42b0e8fc9dbab63b0420cbe0d365c` |
| `C:\dev\Multitool\Multitool.Shared` | `main` | Program records, exact-source GUI/portable acceptance and scoped owned gallery/card-style 0BSD changes |

The Neversoft candidate uses its actual `shared/Multitool.Shared` Git submodule,
now checked out at `b089516208ea8e40c8d383f2c6929d5e592ecac0`. Application originals
and their staged changes remain preserved. Bethesda work uses the existing
isolated material checkout above. AWE's existing integration checkout currently uses its
Shared `64862fdd` pin. AWE and the Shared implementation candidate have the active
committed panel changes listed above; the other application candidates,
OTV and CorpusTool source are unchanged in this increment. No pushes or releases
are included.

## Implementation history and remaining acceptance

**Current audio checkpoint:** `ArchiveTab.cs` hides image controls except while
showing a current image and adopts the shared native waveform. Shared
`Media/Audio/PcmWaveReader.cs` and `PcmWaveInfo.cs` inspect seekable WAVE headers
without reading sample bodies, then open the existing bounded PCM decoder.
AWT's `WavePcmSourceAdapter.cs` retains the prepared file through the native
playback session. All 56 new Shared and 28 new application cases pass within the
full ordinary suites; the exact current AWT GUI payload passes silent/stereo
rendering, native-clock seeking, source replacement, retained export selection,
contextual image controls, stopped playback after navigation and normal close.
Source-hashed reviews cover the new/changed callables. The initial Shared run's
three fixture failures remain recorded alongside their correction and passing
rerun. The implementation checkouts are committed and clean; current records are
in [the waveform report](docs/archive-waveforms-20260914.md). Streaming original
cabinet materialization, long/in-flight stress, persistent envelopes and the other
consumer adapters remain open. No new checkout or backup was created.

**Current AWT browser checkpoint:** archive presentation and bounded image
thumbnails are committed in the existing AWT integration checkout. Its application
files are `App/Tabs/ArchiveTab.cs`,
`App/Tabs/ArchiveGalleryItem.cs`, its `App/MainWindow.xaml.cs` binding and
`Resources/en-US.json`. `Core/Browsing/CabinetImageThumbnailProducer.cs` and its
portable tests supply record-specific image decoding and cache identities; the
shared gallery, filter, checkbox and thumbnail-worker implementations are reused.
`Core/Diagnostics/ViewerParityTrace.cs` replaces the stale hard-coded dependency
label with loaded assembly metadata. `Core/Formats/Images/DdsFile.cs` corrects
wide-channel arithmetic, with cache recipe v2 and nine regression cases. Scoped
source reviews cover the changed callables; final builds and all 32 new portable
cases pass at `6e56786`. The preceding `a58997c` native acceptance remains tied to
that original source; the diagnostic metadata route is not runtime reverified.
The small native acceptance fixture and harness are under Shared
`TestOutput/archive-browser-acceptance-20260914`. Archive audio artwork/duration
probing, video posters and large-list/corpus checks remain outstanding.

The latest AWT increment also changes `ModelViewerPayloadNames.cs`,
`ModelViewerControl.xaml.cs`, `mesh-viewer.html`, `MainWindow.xaml.cs`,
`ModelsTab.xaml.cs` and `LevelsTab.xaml.cs`. Hidden viewers stop rendering and
animation, per-viewer payload names prevent cross-view collisions, and model
exports stay tracked through source leases and window shutdown. These changes
are compiled in the GUI checks. Fourteen naming cases, five page-function groups
and the preceding twelve preparation/lease cases have now passed; one additional
traced lease case passed too. Native synthetic pane retention passes. Source
replacement during preparation, richer scenes and export lifecycle stress remain
outstanding.

The GUI pass fixed `Tables/TableState.cs` in Shared, which previously resolved a
namespace instead of its localization class. AWT's `packages.lock.json` now
includes its native renderer, and the parity model row initializes its required
summary. Bethesda's lock now includes the GUI target without changing existing
CLI entries. Earlier source reviews remain tied to their recorded hashes.

**Newest committed component:** Shared's `Core/Assets/AssetReference.cs`,
`AssetReferenceComparer.cs`, `Core/Browsing/AssetSelection.cs` and
`AssetCheckSelection.cs` now preserve distinct archive occurrences without
changing their logical paths. `Media/Video/CachedVideoPoster.cs`,
`VideoPosterContentHash.cs` and `VideoPosterCacheIdentity.cs` add bounded protected
archive input and separately framed occurrence cache keys. Legacy loose-file
identity bytes remain unchanged.

The matching Neversoft files are `Core/Formats/ExploreArchiveSource.cs`,
`ExploreArchiveEntryIndex.cs`, `Video/VideoPosterReference.cs`, the VID1, STR and
FFmpeg poster adapters, `App/Tabs/VideoBrowserPresentation.cs` and the archive
loader in `VideoConverterTab.xaml.cs`. The browser retains original entry
references through sorting/filtering and drains workers before releasing leases.
Shared `d507274` and Neversoft `f4e4b830` passed focused portable verification:
all 43 new Shared cases and 21 new Neversoft cases passed. The subsequent analyzer
corrections in the current candidates require their own verification.
Native interaction and corpus acceptance remain pending.
See the [occurrence/poster checkpoint](docs/completion-program-2026-09-12.md#archive-occurrences-and-protected-video-posters).

**Latest correction:** `CachedVideoPoster.cs` now retains the original exception
and stack while finishing input cleanup outside `finally`; five new regression
cases cover primary, cleanup-only and late-cancellation failures. The occurrence
JSON test reuses its expected property-name array. NMT adds braces to seven
existing poster branches. Source hashes are reviewed and committed; the new
Shared test request timed out before SDK execution at 2.789 GiB free.

**AWT native candidate:** `ModelsTab.xaml.cs` and `ModelPreviewPreparation.cs`
defer GLB until browser fallback or export. `MainWindow.xaml.cs`,
`AseNativeModelPresenter.cs` and `ObservedNativeSourceLease.cs` configure the
capability-admitted native viewer during ordinary startup with optional tracing.
Late failures retain exact request/source ownership and tracked fallback work.
`ModelViewerControl.xaml.cs` invalidates pending loads before initialization and
clears its recovery bytes when explicitly cleared. The nine preparation and three
untraced lease cases now pass in the ordinary portable suite. AWT
`a58997c` joins same-snapshot scans before explicit model selection and adopts the
shared viewport automation peer. The exact built payload renders the synthetic
opaque/unlit fixture and passes picking, orbit, pane retention and normal disposal.
This establishes the narrow pilot; full renderer/corpus adoption remains open.

**Previous streaming checkpoint:** Shared Core `IO/ReadOnlyFileRangeStream.cs`
and its portable tests add borrowed-handle bounded reads. In the Neversoft
candidate, `Core/Formats/ArchiveFs/` gains the streaming entry API and one shared
main/companion range resolver. `AssetSource.cs`, `FileSystemAssetSource.cs`,
`ArchiveAssetSource.cs` and `ExploreArchiveSource.cs` forward those streams.
`ArchiveVideoTempFile.cs`, `VideoConversionOperation.cs` and
`VideoConverterTabPreviewController.cs` adopt cancellable 64 KiB staging for
existing path-based video routes. Six new archive/staging test files cover 22 cases.
The prior build evidence remains tied to its recorded source. Shared's focused tests passed
26/26 again after its test-only analyzer cleanup. Neversoft's portable build
passed at `5aa13424`; its three test-only diagnostic fixes are committed in
`9f4e40e1` and compiled in the later `f4e4b830` build. No original application checkout is being edited.

Bethesda's checkpoint changes `NifNeutralSceneAdapter.cs`, adds
`NifNeutralSkinPlacement.cs` and eleven synthetic cases, and strengthens the
existing corpus correspondence checks. The exact files and source-hashed review
are listed in its `docs/material-preparation-candidate.md`. Its checkout is clean;
compilation and test execution remain pending.

The preceding ownership checkpoint remains in branch history. Its paths below
are relative to the **Neversoft candidate checkout**, not Shared main.

- `src/NeversoftMultitool/Core/Formats/ExploreArchiveSource.cs` and
  `ArchiveAssetBackend.cs`: one archive filesystem owner and original occurrence checks.
- `src/NeversoftMultitool/App/ExploreWorkspace.cs`, `ExploreView.cs` and
  `MainWindow.xaml.cs`: snapshot forwarding and scan retirement during shutdown.
- `src/NeversoftMultitool/App/Tabs/VideoConverterTab.xaml.cs`,
  `VideoConverterTabConversionController.cs` and
  `VideoConverterTabPreviewController.cs`: retained jobs/preview tasks, source
  transitions and persistent archive cache identities.
- `tests/NeversoftMultitool.Tests/Core/ExploreArchiveOwnershipTests.cs` and
  `ExploreArchiveOwnershipFixture.cs`: five synthetic ownership cases, passed in the current focused run.
- `docs/complexity/video-archive-ownership-{core,gui}-v1.json`,
  `video-preview-ownership-v1.json` and `docs/shared-video-batch-candidate.md`:
  source reviews and the explicit integration/acceptance boundary.

Earlier shared sequential-operation and NMT video adapter/CLI work remains in
this branch's history. Other applications retain their own migration workflows.

The scoped licensing updates are also visible directly on Shared `main` in
`src/Slfx77.Multitool.Media/Images/NOTICE.md`,
`src/Slfx77.Multitool.WinUI/Images/NOTICE.md` and
`docs/owned-source-licensing.md`. The copied application MIT licenses have been
removed from those two directories. Reviewed owned image-buffer and image-control
adaptations use 0BSD; method bodies and source-history references are preserved.
Other source scopes and third-party dependencies retain their current terms
pending their individual reviews.

Shared main also applies 0BSD to the two reviewed owned inspection adaptations.
The media candidate adopts that change and separately reviews seven Core table/
sorting files and two original-export helpers. Its Core declaration is now 0BSD;
the three provenance notices remain. The only C# changes in this license increment
are two header lines in each export helper. Existing build outputs still describe
their older terms; a clean publish/package check remains pending. NMT's earlier `9ff91cd4`
commit adopted that exact Shared license checkpoint without changing application code.

## What is verified

| Check | Exact source and result |
| --- | --- |
| Shared portable tests | `a00bf9d4`: **26 passed**, zero failures/skips (16 range cases and ten sequential-operation cases). No diagnostics in the new range/sequential test files; 37 warning lines elsewhere remain quality work. |
| Neversoft portable build | `5aa13424` with Shared `a00bf9d4`: **zero errors, 746 warnings**, 4:02.37. Application and test projects compiled; the GUI is excluded from this target. Source identity and 44 top-level portable output hashes are recorded. |
| Latest Neversoft correction | `9f4e40e1` changes only the new archive tests and their review/documentation. Those corrections compiled and passed in the later `f4e4b830` run. |
| Latest licensing adoption | Shared `3d6d4ce6` and NMT `9ff91cd4`: source-body preservation, callable hashes, project XML and diff checks passed. This metadata/comment change does not replace the earlier exact-source build/test evidence or establish publish readiness. |
| Earlier Neversoft runner requests | `dotnet test` stopped at MTP's unsupported VSTest route. The subsequent direct-executable request timed out at memory admission with 2.627 GiB free. These historical requests ran no tests; the later V7 request succeeded. |
| Bethesda skin correction | `69863e2c` with Shared `2d498be3`: source parsing, independent code review, staged blob/hash correspondence and diff checks passed. Eleven new synthetic cases are authored but unrun. The earlier sixteen material cases also remain unrun. |
| Shared occurrence/poster tests | `d507274`: **102 Core passed, two skipped; 38 Media passed, one skipped**. All 43 new Shared cases passed. Existing skip conditions are recorded in the compact validation record below. |
| Neversoft occurrence/poster build and tests | `f4e4b830` with Shared `d507274`: **zero build errors, 749 warnings**, 4:04.81; **616 tests passed, zero failed, 57 skipped**, 33.821 seconds. All 21 new cases and the unchanged worldzone regression passed. GUI is excluded from this target. |
| Earlier admission request | `SharedTestsV6` timed out before SDK execution with 1.552 GiB free. Later V7 requests passed unchanged admission rules after the owner freed memory. |
| Follow-up correction request | Shared `8301d91` / NMT `5da97adf`: `SharedTestsV8` timed out before SDK execution after two minutes, with 2.789 GiB free at request; exact-source revalidation passed. Five new Shared cleanup cases and twelve AWT cases remain unrun. |
| Native GUI and releases | Neither these portable checks nor source review establishes GUI adoption, playback fidelity, private-corpus parity or platform publish readiness. |

The successful runs followed the owner freeing memory. Receipts in Shared main's
`TestOutput/archive-streaming-v1/SharedTestsV4`, `NmtBuildV4`, `NmtTestsV4` and
`NmtTestsV5` preserve each real coordinator exit, source check and output scope.
Earlier build/test results and admission timeouts remain in their original
receipt directories; they are historical evidence for their recorded commits.
No output payloads or backup generations were copied for this increment.
The current V7 results and exact receipt hashes are also Git-tracked in
[the compact validation record](docs/validation/archive-posters-portable-20260914.json).

The Neversoft source review covers seventeen files: 22 changed production
callables, 126 preserved declarations/callables and 58 new test/helper callables.
Its 22 streaming cases, six earlier operation cases and five ownership cases
passed in V7. Existing CLI regression tests, including the worldzone
empty-output-directory test, remain unchanged and passed in that selected run.
Source parsing and source-hashed complexity reviews are separate from those
runtime checks. Those portable runs used the 4 GiB admission rule. The subsequent
owner-requested GUI pass explicitly uses `MinFreeGB=0`, retaining checkout locks,
isolated compilation and one MSBuild node, with builds run sequentially.

Separate bounded external FFmpeg commands produced posters for existing SFD,
Bink and PSMF game files. That verifies codec execution and output dimensions;
it does not establish visual fidelity or managed/GUI integration. Receipts are
under `TestOutput/ffmpeg-game-poster-v1` in the root Shared checkout. Generated
receipts from earlier checkpoints have verified external backups. This increment's
new receipts remain local while the storage audit is active; `TestOutput` is not source.

Archive discovery, previews and conversions now retain the actual Explore owner.
Compressed/non-file archive fallbacks, SFD/Bink's byte-input conversion and
STR/VID decoding still materialize payloads; raw disk entries and existing
path-based staging now use bounded reads. Archive posters now use complete
occurrence references and protected captured input; actual consumer acceptance
remains pending. Nested child filesystems retain distinct ownership. Persistent converted-video keys exclude
transient session generations to avoid a new cache entry on each reopening.

This increment advances milestone 3. It does not complete the overall migration.
Native viewer fidelity/adoption, maps and inspection, actor portraits, dialogue,
remaining consumer controls, quality coverage and platform publish checks remain
open in the existing plan. Candidate commits stay separate from release readiness.

Bethesda's material extraction remains in its candidate history. The latest
checkpoint corrects the neutral adapter's rejection of anonymous skinned parts
and its merging of incompatible bindings. Each skin occurrence now has separate
placement identity, palette and inverse binds; original source nodes and buffers
remain intact. New tests include a noncommuting hierarchical transform and more
than four influences. Production still uses the legacy GLB builder until geometry
and material parity passes. Animated poses and private skinned-model acceptance
remain open; the existing corpus sample does not guarantee a skinned file.
No fixtures were copied.
