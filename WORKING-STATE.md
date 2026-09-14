# Current implementation work

Updated September 14, 2026 (UTC). This is the short entry point for finding active work.
The full accepted program remains in [the completion plan](docs/completion-program-2026-09-12.md).

**Current task: adopt the verified shared panels in AWE Gen4.**
The architecture route/component gate is complete at `7ff5a25`, with 612 source
hashes checked across all four consumers. AWE is the sole active consumer; NMT,
Bethesda and OTV retain their listed pins. All six milestones, original IDs,
TB1–TB6 and unfinished acceptance work remain active.

The preceding completed component is catalog-load extraction: Shared `281c7ab` and
AWE `ef8e979`. The actual shared loader replaces AWE's local copy across seven
folder panes. Core passes 647 cases with six skips; AWE passes 605 with 191 skips
(the eight original load cases moved to Shared). Portable/GUI builds pass and the
actual native Models source/pick/orbit/navigation/shutdown check passes. See
[the source-bound results](docs/shared-catalog-load-20260914.md).

The last checkpoint with completed visual checks is Shared
`448d82259b6570e501c8f890ccb73325b4c3ce64` and AWE
`14257e317e769aa0770b6520040b9e58b611bb93`. It changes Shared
`WinUI/Localization` and its native gallery probe, plus AWE `UiText`, Archive,
ModelViewerControl, AseNativeModelPresenter, TabChrome, MainWindow and pane
composition and Texture filter ownership. The borrowed context is now `WindowWorkflowContext`; remaining
`MainWindow.Instance` and `UiText.Language` references are removed. Both candidates
were clean at build time. The gallery passes ten native cases and 43 assertions;
the final AWE Windows build and actual seven-pane language/picker, Archive
selection/export, native waveform and native Models interaction checks pass.
The first GUI check found an empty accessible label on a Texture filter; explicit
ownership corrected it and the same assertions now pass. Portable tests pass
605 cases with 191 skips at `60b4737`; the subsequent delta is Windows-only.
See [the current evidence and limits](docs/awt-window-localization-20260914.md).

The Audio implementation is AWE `e70428ae1be623bf3b70f13998b452ad0549fdd2`
with Shared `c66326b54a0dbda81417d4245fa8f2f02a200c01`. Windows builds pass with
48 warnings (the unchanged multiset: 23 application, eight Shared-owned and the
17 documented upstream warnings); portable tests pass 605 cases with 191 explicit
corpus skips. Shared's native panel probe passes 11 cases and 62 assertions.
The final Audio interaction run (`AudioPanelsGui3`, AWE `76ea00b` / Shared
`c66326b`) verifies retained native controls, selection, search, expanded widths,
focus, playback through collapse, stopped/reset playback on navigation and
localized collapsed commands. Its five captures now show the actual rendered
cards, collapsed strips, waveform/player and localized controls. The follow-up
`AudioPanelsPhysical5` also passes real pointer resizing, six Space-key transitions
and fresh-window default widths/expanded state, with no preference restoration
between launches.
Earlier black-client captures are preserved. An unchanged gallery payload went
from black to fully rendered after guarded pointer input, following 55.5 minutes
of session inactivity. This establishes an idle/input correlation, not a proven
monitor or compositor cause. No graphics policy or application rendering change
was needed. Earlier helper failures remain recorded separately.

Granny 1 animation captions at AWE `a06dc5e` now pass in the final `76ea00b`
consumer: two retained choices update before reopening the menu, retaining the
selected animation and model row. The long-path toolbar is constrained and the
inspector remains in bounds. A bounded native raw-tree traversal recovers its
actual peers after the legacy WebView interrupts outer descendant enumeration;
this is a test retrieval correction, not an application accessibility repair.
Levels story options and Granny 2 runtime checks remain outstanding.

The final AWE `76ea00b` Release build passes with 23 application warnings and no
errors. Shared dependencies were reused, so the lower warning emission count is
not remediation. Six assembly/PDB pairs match source. See
[the completed scoped checks and limits](docs/awt-collapsible-panels-20260914.md).
Shared panel source is committed and clean. AWE `ca97ab9f6b6e0c5dc7f11ea6204da49f5ac04ab3` commits the next
`Gen4Tab.xaml` / `Gen4Tab.xaml.cs` adoption of the same native card/header/content
composition and owned controller/clamp lifetime. Its Release build passes with
the same 23 application warnings and no errors; all six assembly/PDB pairs match
source. Native fixture acceptance is next; the last completed boundary remains
`76ea00b`. Other panes, full workflow
registration and broader localization remain outstanding. No other consumer
migration is active.
The [implementation notes](docs/architecture/awt-workflow-context-next.md)
retain the earlier initialization and ownership design. The
[component map](docs/architecture/shared-workflow-design.md)
includes custom codecs and session-only panel state.

The owner requested real Windows GUI builds and startup checks on September 14
(UTC), explicitly waiving the memory admission threshold for this pass. All four
applications have now built in Release, rendered their application windows and
Settings panels, remained responsive, and closed with exit code 0.
See [the results and executable locations](docs/gui-startup-20260914.md).
The compact evidence is in `TestOutput/gui-startup-20260914`; no payload
copies or backup generations were made. The earlier portable results below
remain evidence for their original commits. AWT now also passes the committed
source-scan fix and native fixture checks at `a58997c`, using Shared `38179c8`: two
distinct picking targets, orbit without an extra pick, retained source/camera/UI
through Settings, balanced retirement, and 553 portable tests passed with 191 skips.
See [the AWT results](docs/awt-source-load-20260914.md). Its subsequent archive
browser checkpoint is `6e56786`, retaining Shared `38179c8`: the actual shared
gallery/filter toolbar and bounded cached cabinet image producer are adopted.
Windows and portable builds pass, and the ordinary suite passes 585 cases with
191 explicit skips and no failures. The actual desktop pass verifies thumbnails,
selection/filter retention, live labels, stopped playback after navigation,
exact and partial exports, source replacement and normal shutdown.
See [the archive verification](docs/awt-archive-browser-20260914.md).
The earlier waveform payload is `8e0aadc8` / Shared `6c05e3c`: Archive now uses the
shared streaming WAVE reader and native waveform. Windows/portable builds pass,
613 portable cases pass with 191 explicit skips, and actual waveform, clock,
source-replacement and pane-lifecycle checks pass. Shared's full Media suite
passes 421 cases with one platform skip at `b9d869a`, whose only change after the
application pin repairs the process test fixture.
See [the waveform results and limits](docs/archive-waveforms-20260914.md).

Routine full backup generations are suspended following the owner's disk-space
report. The prepared v21 backup has not run.
See [storage retention](docs/storage-retention.md) for the current constraints.
Shared `main` also reuses one Linux NuGet cache for source-only validation runs;
historical package checks retain their existing isolation. Verified duplicate backup mirrors and repeated evidence have been retired;
all standalone bundles and originals remain. Linux duplicate package-cache
cleanup also completed. See the retention record for exact amounts and the
remaining Windows virtual-disk compaction boundary. The active media candidate below has not yet adopted this tooling change.

## Where the code is

`C:\dev\Multitool\Multitool.Shared` is a Git repository. Core, Media, WinUI and
DevTools are projects in that repository, not separate repositories. Its root
checkout is on `main`. The newest implementation is currently on local candidate
branches, so browsing `main` alone does not show all current application changes.
The `.worktrees` directories are Git-linked checkouts of the same repository.
Their commits are real Git commits; they are not untracked copies.

| Active checkout | Branch | Current work |
| --- | --- | --- |
| `C:\dev\Multitool\Multitool.Shared\.worktrees\media-process-v1` | `work/video-batch-v1` | Native collapsible panels at `c66326b54a0dbda81417d4245fa8f2f02a200c01`; build and 62 native assertions pass. Earlier ownership/localization and Core/WAVE evidence retained. |
| `C:\dev\Multitool-validation\20260913-poster-options\NeversoftMultitool` | `migration/video-batch-v1` | Matching Shared fix adopted; GUI build and startup passed at `c19f092306ba0df29f63f4cca182c3a81a8863ab` |
| `C:\dev\Multitool-worktrees\bmt-material-preparation-20260912` | `work/bmt-material-preparation-20260912` | Windows GUI dependencies locked alongside existing CLI entries; GUI build and startup passed at `9f08c55d2631803a5e39f691e0ad71dc93c250cc` |
| `C:\dev\Multitool-validation\20260912-integration\AweMultitool` | `migration/foundation-integration-v1` | Gen4 panels committed at `ca97ab9` / Shared `c66326b`; Release build/source correspondence pass, native acceptance pending. Prior `76ea00b` passes Audio visual/UIA/physical/restart and Granny 1 captions; 605 portable cases pass at `e70428a`. Levels/Granny 2 checks remain open. |
| `C:\dev\Multitool-validation\20260912-build-v1\OTWINRe` | detached checkpoint | GUI build and startup passed at `27b1e64e69b42b0e8fc9dbab63b0420cbe0d365c` |
| `C:\dev\Multitool\Multitool.Shared` | `main` | Program records, exact-source GUI/portable acceptance and scoped owned gallery/card-style 0BSD changes |

The Neversoft candidate uses its actual `shared/Multitool.Shared` Git submodule,
now checked out at `b089516208ea8e40c8d383f2c6929d5e592ecac0`. Application originals
and their staged changes remain preserved. Bethesda work uses the existing
isolated material checkout above. AWT's existing integration checkout now uses its
Shared `c66326b` pin. AWE and the Shared implementation candidate have the active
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
