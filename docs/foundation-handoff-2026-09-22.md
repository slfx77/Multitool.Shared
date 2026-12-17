# Shared Multitool Foundation handoff — September 22, 2026

## Purpose and overall status

Continue the existing **Shared Multitool Foundation — Consolidated Completion
Plan**. This is a status handoff, not a replacement plan. All six completion
milestones, original requirement identifiers, TB1–TB6 and unfinished acceptance
work remain in scope. No whole application migration or final release is complete.

Substantial Shared implementation and AWE integration are committed. Scenes,
Scripts and Gen4 browsing are integrated; Gen4's bounded preparation and export
ownership have passing focused tests and a consumer GUI build. Shared's gallery
check repair and decoded-playback end-of-stream fix pass native fixtures and are
pinned by AWE. Retained file/memory inputs and Scenes export ownership are now
committed, adopted and checked. Mixed morph-target completion is also committed
and adopted at Shared `1d68be3` / AWE `a6c8611`, with affected tests and the
exact-pin GUI build passing.

Latest AWE `137d7d0` pins Shared `4062988`: shared packed-pixel decoding replaces
Granny's local loops, and DDS file previews stream rows without buffering padding
or suffixes. The 47 Shared tests, 88 AWE regressions, final 23 DDS checks, two
private-corpus checks and Windows Release GUI build pass. Source is clean; all
jobs are terminal. The earlier admission timeout remains historical evidence.
[WORKING-STATE.md](../WORKING-STATE.md) separates exact results from open GUI and
release gates, and identifies the next native dialogue preview extraction.

**Earlier continuation — September 23:** AWE `39325db` adopts Shared `932eccd` and removes its local S3TC pixel
decoder. Shared owns bounded BC1/BC2/BC3 decoding; AWE retains Granny mapping,
mip admission and model construction. The 34 Shared and 21 unchanged AWE tests,
two private-corpus checks and exact-pin Release GUI build pass. Scoped owned-code
0BSD provenance is recorded; imported Bink/Oodle code is excluded. Current GUI
interaction and broader fidelity remain open. See
[WORKING-STATE.md](../WORKING-STATE.md) for exact files and receipts.

Earlier AWE `b561e26` streamed ordinary image reads and DDS metadata; its
58 affected tests passed. The current GUI build includes that change.

**Earlier continuation — September 23:** AWE `3767f8a` / unchanged Shared `908add8`
extracts Archive preview preparation into a portable operation and replaces its
whole-file WAVE metadata fallback with the existing stream parser. All 19 affected
operation/metadata tests pass. Exact build results, ownership boundaries and open
interaction checks are in [WORKING-STATE.md](../WORKING-STATE.md).

**Earlier continuation — September 23:** AWE `0797f8c` / unchanged Shared `908add8`
adds shared Scenes/Gen4 category filters and retained localization for scene
layer/accessibility text and scene/script export completion. Its 18 focused
browser/presentation checks and final Release GUI build pass. Source and test
boundaries, current files, the unavailable desktop-helper check and the next
Archive WAVE buffering change are in [WORKING-STATE.md](../WORKING-STATE.md).

**Earlier native adapter continuation:** AWE `1af9f75` / unchanged Shared `908add8`
includes `19d9cbf`'s explicit ModelDocument scene selection and copied capture
replay. It retains one normalized document and the original scene indices;
automatic capture/export union behavior is unchanged. All 42 affected checks
and the Release GUI build pass at `19d9cbf`; the final test-only warning fix
passes its portable build. Current game readers emit one scene, so this does
not establish additional game-format parity. Exact files, source boundaries and
remaining interaction work are in [WORKING-STATE.md](../WORKING-STATE.md).

**Earlier imported-scene increment:** Shared `908add8` adds a native scene selector
in the existing command row, explicit scene identity and retained adapter
admission. AWE `6c2bcbe108e9a7b3dbdcebe8bac74e2dd5c8de4b` pins that exact commit
and uses it for imported GLB previews. Scene choices preserve the document,
validate selected roots/materials, reframe, preserve capture indices, report
unsupported scenes and cancel stale work. Legacy ModelDocument multi-scene and
union-capture rules are unchanged. `SceneSelectionGalleryBuild01` and all seven
`SceneSelectionNative01` assertions pass, including normal closure and zero
remaining graphics leases. AWE's portable build and 36 affected admission/capture
tests pass at `02eaa1e`; follow-up `6c2bcbe` only groups method overloads to resolve
S4136. `SceneSelectionAweGui01` passed with that new warning; final
`SceneSelectionAweGui02` passes with 18 existing warnings and no new scene warnings. Actual AWE selector interaction,
rendered/game-scene parity and native adoption-failure injection remain open.
Shared production is now `2e0896f`, whose only follow-up change reuses the probe's
coverage-label array to fix CA1861; application code is identical to `908add8`.
`SceneSelectionGalleryBuild02` passes with 39 existing warnings and no new scene
warnings. The seven native results belong to `908add8`; the probe-label-only
follow-up does not repeat those successful native checks.

The preceding viewport/image repair is Shared `ef4f8d6`, included in AWE's pin:
ancestor collapse suspends native presentation once, expansion redraws without
restarting animation, and image previews expose their outer automation identity.
`ViewportVisibilityGalleryBuild01` and all ten `ViewportVisibilityNative01`
assertions pass with normal closure and zero graphics leases.

**Earlier checked AWE filter increment:** AWE `8a560a4` adopts Shared `9d32ace` and
replaces Levels and Scripts category checkboxes with the shared filter control
and selection state. Counts, domain labels, source-change decisions and explicit
reference reveal are retained. Its portable build and 33 affected catalog/search/
export checks pass. Follow-up `ab536c6` resolves one S3267 projection warning;
the final exact-pin Release GUI build passes with 18 existing warnings and none
added in the migrated files. Actual AWE workflow interaction remains open.

**Earlier Archive filter increment:** Shared `7668c82` / AWE `05c40fc` adds a
shared native asset-type checkbox filter and Archive adoption. The Core build and
41 focused filter tests pass at `9808a21`. At the final pin, the native probe passes
11/11 checks, AWE passes 19/19 affected cabinet/filter/export tests, and its Release
GUI build passes. Actual AWE workflow interaction remains open. The earlier native
build admission timeout remains historical evidence; later checks passed under
the default 4 GiB gate. Current files and next checks are in
[WORKING-STATE.md](../WORKING-STATE.md).

**Last startup/normal-close checkpoint:** Shared's browser Actions flyout and thumbnail-cache
control are committed at `a143c44` and adopted by AWE `ce12973` in Textures, Models
and Archive. Both checkouts are clean. All 12 final native assertions, the exact-pin
Release GUI build and a real application startup/normal-close check pass. Full
three-pane interaction and broader TB3 acceptance remain open.

**Next:** continue AWE's remaining browser/domain/native fidelity and actual
workflow interaction, including game-codec and noninteger-DPI checks. Reuse the existing shared CollapsiblePanel
for left and right panels rather than implementing another panel controller.

A separate, owner-authorized Bethesda session has committed FLC/CEL Assets Stage B
and native integer video scaling. Its Shared scaling commit `6f35ffc` has been
integrated at merge `8be814f`, including ownership and departure-lifecycle repairs.
Core and WinUI builds and 58 affected tests pass. Follow-up `9d32ace` corrects
documentation and probe-serialization warnings; its gallery/WinUI build and all
eight native scaling/lifecycle checks now pass with exit 0, one decoder and no
calls after disposal. AWE adopts this pin above; BMT's pin is unchanged by that
adoption. The earlier memory-admission timeout remains historical evidence.
Noninteger-DPI pixels, game-codec parity and native detachment failure injection
remain open. BMT `42f16c59` commits the help-glyph sizing edit and gallery
caption metadata; its HEAD was read without changing that checkout. Neversoft and
Oregon Trail retain their earlier pinned checkpoints.

**Snapshot:** September 23, 2026, refreshed after the 12:28 a.m. scene/grid
consumer checks in America/Chicago. Later commits and canonical coordination updates supersede
this snapshot. Original handoff preparation was at 9:47 p.m.; subsequent cache
integration and watcher recovery are included here.

This document reconciles tracked records, current Git state and existing receipts.
The documentation refresh itself starts no builds or GUI tours; the resumed
implementation's scoped results are recorded below. Results belong to
their cited source checkpoints. **Implemented**, **integrated in an application**,
and **accepted for release** are separate states.

## Original documents and authoritative plan records

The owner identifies these two documents as the original inputs. Their exact
supplied paths are currently absent; matching documents were found at the current
locations below. Both current files were read for this handoff. They remain
external reference inputs and have not been copied into Shared.

| Input | Owner-supplied path | Current location and contents |
| --- | --- | --- |
| Original two-part brainstorming notes | `C:\dev\Multitool\Feedback\BMT-NMT-AMT\_Notes.txt` | [Feedback/BMT-NMT-AMT_Notes.txt](C:/dev/Multitool/Feedback/BMT-NMT-AMT_Notes.txt): Explore/recovery organization, common interfaces and exporters, actor inventory/statistics, shared GUI, settings/localization, CLI parity, quality/licensing and dialogue |
| Thumbnail addition | `C:\dev\MultitoolFeedback\npc\_thumbs.txt` | [Feedback/npc_thumbs.txt](C:/dev/Multitool/Feedback/npc_thumbs.txt): List/Thumbnail modes and search, cached idle actor portraits, label fallbacks, audio/video duration captions and full metadata tooltips |

Current input SHA-256 values, for identification rather than proof of a rename:

- `BMT-NMT-AMT_Notes.txt`: `6110e038f8675f6beaf7e0f0d62828b08a8d8070fe58ae9b8546261939112b72`.
- `npc_thumbs.txt`: `34e4ebf9170b25d46aced2b7217829f1ae973cabf2e052c989d52c699f049b42`.

The accepted plan refines the notes where later decisions differ. Preserve Git
history and required provenance; do not rewrite history to remove attribution.
Skyrim DialogueViews files are optional Creation Kit diagrams, not assumed
prototype backups. The thumbnail note was added to the existing program.

| Record | Use |
| --- | --- |
| [Completion program](completion-program-2026-09-12.md) | Six completion milestones and accepted continuation |
| [Serial application migration](serial-application-migration.md) | Consolidated execution model, native composition and adapter boundaries |
| [Original requirement ledger](program.md) and [brainstorming traceability](brainstorming-coverage.md) | Preserve `M0.1`–`M6.7` and `R1`–`R3` identities and their original meanings; these IDs are not the numbering of the six completion milestones |
| [Application workflows](application-migration-workflows.md) | Per-application/component implementation and acceptance history |
| [Shared component ledger](shared-foundation.md) | Actual common implementations versus preserved application code |
| [Workflow/ownership design](architecture/shared-workflow-design.md) | Completed static architecture review and route maps for all four applications |
| [Thumbnail/waveform scope](browser-thumbnail-waveform-scope.md) | TB1–TB6 requirements and defaults; its older checkpoint prose is historical |
| [Working state](../WORKING-STATE.md) | Foundation source checkpoints, changed types and exact validation receipt names |
| [Canonical coordination file](../INTER-SESSION.md) | Latest cross-session ownership, BMT changes and requested Shared follow-ups |

Some records retain superseded next-step prose. For example, the lower “Next work”
section of WORKING-STATE still names Audio recovery and merged TSV buffering;
later retained increments in that same file already implement those changes.
Its current-work section and this handoff identify the latest integrated work
and remaining implementation/acceptance work. Older TB tables saying waveforms lack
persistence or portraits have no implementation are also superseded by the later
increments below. Do not
restart completed work from a historical paragraph or total.

## Repositories, pins and work in progress

**Shared is Git-tracked.** Main holds the maintained program/handoff records, but
does not contain all current implementation-branch source. Open the implementation
checkout when changing Shared production code. Current local pins are not a claim
that those commits have been pushed or are publicly retrievable.

| Purpose | Checkout | HEAD and Shared pin at this handoff | Working state |
| --- | --- | --- | --- |
| Shared records and coordination | `C:/dev/Multitool/Multitool.Shared` | `main`, `4ee6d48` before this record refresh; original handoff checkpoint `d029a0e` | Preserve peer changes in INTER-SESSION.md and docs/bethesda-session-handoff.md, and the pre-existing deletion of `src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt`. |
| Shared production implementation | `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `work/video-batch-v1`, `406298831264ad84170a395a2384229f4475cf88` | Clean. Packed-pixel build and 47 focused checks pass. Earlier native and S3TC evidence retains its own source boundaries. |
| AWE active integration | `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `migration/foundation-integration-v1`, `137d7d05042d560d6ffdf5b76c0c302cf387acfd`; Shared `406298831264ad84170a395a2384229f4475cf88` | Clean, including submodule. Packed-pixel/DDS checks and the final Windows Release GUI build pass. Last actual startup/normal-close remains `ce12973` / `a143c44`; current interaction is open. |
| Neversoft retained integration | `C:/dev/Multitool-validation/20260913-poster-options/NeversoftMultitool` | `migration/video-batch-v1`, `c19f092306ba0df29f63f4cca182c3a81a8863ab`; Shared `b089516208ea8e40c8d383f2c6929d5e592ecac0` | Application and submodule clean. Waits for its serial migration pass. |
| Bethesda independent session | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` | Peer reports `a3b004ca`, Shared `ef4f8d6` in canonical INTER-SESSION.md | Peer reports a passing gated App build and starts the M2.1 normalized NIF/SpeedTree production switch. Its handoff owns detailed acceptance. Local only; BMT owns its files and pin. |
| Oregon Trail retained integration | `C:/dev/Multitool-validation/20260912-build-v1/OTWINRe` | Detached `27b1e64e69b42b0e8fc9dbab63b0420cbe0d365c`; Shared `2d498be3aac356795a983f34088bfddfd93686f8` | Application and submodule clean. Folder name is OTWINRe; application remains OregonTrailViewer. |
| CorpusTool retained build-support checkpoint | `C:/dev/Multitool-validation/20260912-build-v1/CorpusTool` | Detached `00cf58c6d3a44a53c7ec7fdbfb8e117fec7d069d`; Shared `2d498be3aac356795a983f34088bfddfd93686f8` | Application and submodule clean. A source checkpoint, not fresh acceptance. |
| CorpusTool original tree | `C:/dev/Multitool/CorpusTool` | `1f85d834e2c4da006cc04b2c5317d8c6fa826475` | Modified source/configuration/docs/build wrapper; preserve existing work. Its HEAD alone does not capture those changes. |

The primary NMT and OTV directories under `C:/dev/Multitool` also retain substantial
original changes and older commits. They are not the current integration checkouts
listed above. Do not reset, clean or move their staged work to make the table match.

Read BMT's [current application handoff](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/session-handoff-20260922.md)
before continuing that application. Its older "in progress" and pin paragraphs are
historical; the current source table and newer Stage B record take precedence.
Preserve the canonical coordination ownership.

The filter and scaling builds, tests and native probes below have terminal results.
The Levels/Scripts adoption and follow-up projection cleanup are committed and
the exact-pin GUI build passes. The
notification watcher is a separate helper; do not infer its or
BMT's process state from old PIDs.

**Coordination recovery:** Bethesda restored the temporarily missing shared and
foundation sections; its update records an accidental section-only publication.
Main `f86dee1` now rejects such partial drafts. The watcher was running but could
not find codex on its old PATH. A graceful restart from the current IDE environment
retained registrations and restored foundation delivery. The initial interpretation
of Bethesda's failed Codex lookup was incorrect: Bethesda uses Claude Code, and
the registered UUID is its author identity. The subsequent mixed-tool correction
sets that existing role to `external` delivery without replacing its identity or
acknowledging pending updates. A graceful watcher restart and status confirm the
mode; 27 focused tests pass. Relay status does not verify the independent Claude
watcher's delivery or consumption. Preserve both roles and pending messages.

### Latest foundation files and remaining acceptance

The packed-pixel/DDS change now passes focused tests, private-corpus checks and
the final consumer GUI build. WORKING-STATE.md holds exact files/receipts and the
next native dialogue preview extraction. The following S3TC results retain their
previous checkpoint boundaries.

Current decoder files are Shared `Media/Images/S3tcDecoder.cs`, `S3tcFormat.cs`,
`S3tcDecoderTests.cs`, image notices and the owned-source licensing ledger; AWE's
`Core/Formats/Granny/Gr2TextureDecoder.cs` delegates the pixel loops. Exact source,
34/21/2 test results and `S3tcAweGui01` are in WORKING-STATE.md. The table below
retains earlier component boundaries.

Paths in this table are relative to the named implementation checkout.

| Work | Files | Implementation and next acceptance |
| --- | --- | --- |
| AWE Levels/Scripts shared filters and scaling adoption, committed and checked | `LevelsTab.xaml` / `.xaml.cs`, `ScriptsTab.xaml` / `.xaml.cs`, `ScriptsTab.Audio.cs`, `LevelBrowserCatalog.cs`, `ScriptBrowserCatalog.cs` and their catalog tests | `8a560a4` adopts Shared `9d32ace`; portable build and 33 affected checks pass. `ab536c6` fixes one projection warning; final GUI build passes with 18 existing warnings. Shared owns native kind checkboxes, counts and selection; adapters retain domain categories, reference reveal and source policy. Actual consumer interaction remains open. |
| Shared/AWE asset-type filtering, committed and checked | Shared `Core/Browsing/BrowserTypeFilterOption.cs`, `BrowserTypeFilterSelection.cs`, `WinUI/Browsing/BrowserTypeFilterControl.cs`, resources, Core tests and ControlGallery probe; AWE `ArchiveTab.cs`, `ArchiveGalleryItem.cs`, `CabinetAssetTypeHints.cs` and its cabinet test | Shared `7668c82`, AWE `05c40fc`. Existing Filters dropdown, per-kind counts and shared localized checkboxes; no new export/preview owner. Core build and 41 affected checks pass at `9808a21`; final native checks pass 11/11, AWE affected tests pass 19/19, and its Release GUI build passes. Actual consumer workflow interaction remains open. |
| Shared browser/cache controls, committed | `src/Slfx77.Multitool.WinUI/Browsing/ThumbnailCacheControl.cs`, `BrowserFilterToolbar.xaml`, `BrowserFilterToolbar.xaml.cs`, `NOTICE.md`; `src/Slfx77.Multitool.Core/Resources/en-US.json`; `tools/Slfx77.Multitool.ControlGallery/ThumbnailCacheProbeWindow.cs` and `App.xaml.cs` | Final checkpoint `a143c44`. Optional native ellipsis Actions flyout, shared clear scheduling/status/localization, borrowed cache ownership and async retirement. No storage access on initialization. All 12 native checks pass; broader consumer acceptance remains. |
| AWE Textures adoption, committed at `ce12973` | `src/AweMultitool/App/Tabs/TexturesTab.xaml` and `TexturesTab.xaml.cs` | Replaces the local clear button/handler with `ThumbnailCacheControl` in toolbar Actions; preserves preview/checks, reports failures through the workflow and drains retirement. |
| AWE Models adoption, committed at `ce12973` | `src/AweMultitool/App/Tabs/ModelsTab.xaml` and `ModelsTab.xaml.cs` | Adds the same shared action; cache initialization tolerates either workflow/cache setup order and window disposal drains the control. |
| AWE Archive/resources adoption, committed at `ce12973` | `src/AweMultitool/App/Tabs/ArchiveTab.cs`; `src/AweMultitool/Resources/en-US.json` | Adds the shared action, retains caller ownership, drains it on disposal, and removes four application-local captions now supplied by Shared. |

Filter receipts in `TestOutput/archive-waveform-20260914/` are
`TypeFilterGalleryBuild02`, `TypeFilterNative01`, `TypeFilterAweTestsBuild01`,
`TypeFilterAweTests01` and `TypeFilterAweGui01`. Native checks cover checkbox
notifications, refreshed counts, retained focus/localization and retired rows.
AWE checks cover kind classification, browsing and original export behavior.
`TypeFilterGalleryBuild01` retains the earlier admission timeout.

Later receipts in the same directory are `TypeFilterDomainAweTestsBuild01` and
`TypeFilterDomainAweTests01` at `8a560a4` (33/33), and `TypeFilterDomainAweGui01`
at `ab536c6`. `DecodedPresentationGalleryBuild02` and
`DecodedPresentationNative02` validate Shared `9d32ace`; all eight native checks
pass, covering decoder retention, observer isolation, pane departure/reentry and
ordered retirement. The earlier scaling admission timeout remains recorded in
`DecodedPresentationNative01`; these later results supersede its pending state.

The former temporary pin mismatch is resolved at `ce12973`. The actual consumer
build and startup pass. Exercise the real three-pane actions with source/selection
and localization retained before calling their full interaction acceptance complete.

### Cache-control validation and retained failures

Existing receipts are under main's ignored `TestOutput/archive-waveform-20260914/`:

- `ThumbnailActionsCoreBuild01` and `CoreTests01` at `909477a` pass; 39 affected
  cache/cancellation/localization cases, no skips. Later edits affect WinUI/fixture
  files, not the tested Core implementation.
- `ThumbnailActionsGalleryBuild01` failed because the new fixture supplied a Grid
  to a lifetime helper requiring a Control. `7dd9b54` supplies a ContentControl;
  `GalleryBuild02` passes. One new CA1068 warning was fixed at `9600c68`.
- `ThumbnailActionsNative01` at `7dd9b54` passed ten checks for real cached artwork,
  localization, repeated clear requests, retained browser state, flyout deactivation
  and borrowed ownership. It failed `reentrant-disposal-shares-one-task` and exited
  1; the final cancellation/drain check was not reached. This remains an unresolved
  historical failure; it was not a successful native run.
- `9600c68` remounts the control before checking its disposal callback and adds
  diagnostics. `ThumbnailActionsGalleryBuild03` passes with 39 scoped warnings and
  no errors; it finished at 02:42:27 UTC September 23 (9:42 p.m. local September 22).
  Native02 then observed two callbacks sharing the correct retirement task. The
  fixture was corrected to check every callback's returned task. Native03/04 exposed
  popup transition assumptions; it now awaits Opened, Closed, loading and layout.
- Final `ThumbnailActionsNative05` at `a143c44` passes all 12 checks, including
  cancellation/drain and retained browser state. `GalleryBuild06` passes with 39
  reported warnings. No production-control changes followed `9600c68`.
- `ThumbnailActionsAweGui01` at `ce12973` / `a143c44` passes with 44 reported
  existing/imported/feed warnings and no errors. `AweStartup01` observes the real,
  responsive application window and normal close, exit 0, no forced termination.
  This is scoped startup evidence; broader workflow and platform gates remain.

### Latest integrated work and evidence

Receipts below are under `TestOutput/archive-waveform-20260914/` in Shared main.
They are existing results, not new verification for this handoff.

| Increment | Source and evidence | Remaining acceptance |
| --- | --- | --- |
| Mixed morph-target domains | Shared `1d68be33cf626d21236e6654be07927339baeb15`; AWE `a6c861165499a15491051b8dba1343504e2bee96` pins it. `SceneMorphDomains` supplies cancellable zero deltas for missing trailing target ordinals while retaining geometry, authored attributes and metadata. AWE preserves explicit times/original target counts and uses native admission profile v11. `MixedMorphCoreTests01` passes 39 cases; final `MixedMorphAweTests02` passes 87, including poses, independent placements/coincident vertices, three GLB routes and material bindings. Final portable and `MixedMorphAweGui01` builds pass. Initial three new test failures assumed an importer material count; final tests check each primitive's material binding. | Removes one explicit fallback; it does not change shaders or lighting. Rendered consumer/corpus parity and remaining specialized writer policies stay open. No repeat of the completed extraction is needed. |
| Retained input ownership and Scenes exports | Shared `868cadb` / fixture repair `f4fc384`; AWE `419ff55` pins the final source. `RetainedReadOnlySource` owns an open file or borrows memory and supplies independently retained bounded cursors. AWE Audio and OMT textures delegate to it; Scenes exports transfer snapshot ownership through the existing job. `RetainedSourceCoreTests02` passes 14 new cases on Windows; `CoreLinux01` passes the same 14 under Ubuntu/.NET 10.0.12 using the Windows-built portable assembly. Another 35 existing range/job cases passed on unchanged production source. `RetainedSourceAweTests01` passes 78 ordinary cases and `Corpus01` passes six explicit Jimmy Neutron canvas cases. Portable and exact-pin GUI builds pass with 53/19 scoped warnings, none in changed files. | Picker/source-replacement interaction and broader consumer/platform gates. The source retains opened inputs; it does not freeze unopened files or external in-place edits. Bounded cursors do not imply bounded decoded output size. |
| Gen4 browser, bounded parser and CLI/export compatibility | AWE `d810684`, fixture cleanup `aea0861`, source ownership `80be0b4`; final consumer `155d596` / Shared `341057c`. `Gen4BrowserAweTests01` passes 64 cases, including the available Nighty Nightmare corpus; `Tests02` passes 34 final affected fixture/CLI cases. Final `Gui02` passes with 46 scoped existing/imported/feed warnings and none in changed Gen4 files. | Actual filter/selection/localization/collapse interaction and broader acceptance. Parsed models remain content-sized; a lease does not freeze unopened loose-file bytes. |
| Shared gallery check feedback | `661ae1f`, `c007e3d`, `53851fd`, fixture cleanup `341057c`. All three templates use display-only state plus explicit activation. `GalleryCheckNative03` and final `Native04` each pass 21 checks covering List/Thumbnail, mixed groups, stale containers, preview retention and rejection/disposal. AWE pins the repair. | Full affected consumer interaction; BMT retains its own guard and older pin. Initial `Native01/02` failures remain historical evidence, not current failures. |
| Native decoded end-of-stream | BMT `71e738cf` merged with history at Shared `de85b18`; final `341057c`. `DecodedEndMergeCoreTests01` passes 19 gate/job cases; `Native01` passes eleven assertions for pause, seek, replay, end, replacement and retirement. Both tracks hold end until the native clock reaches the three-second tail; each decoder disposes once with no later calls. | Rendered pixels, measured A/V precision, additional game codecs and broader failure/platform coverage. The later scaling build and native fixture pass at the checkpoint above; remaining fidelity gaps stay open. |

The new probe ownership warning was fixed at `341057c`; its final gallery build
has 39 scoped warnings. AWE's initial Gen4 build failed on the SDK's implicit linker
lock; `5e8daf5` updates only its two ILLink 10.0.11 entries to 10.0.12, and subsequent
locked builds pass. Keep failures and later fixes attached to their exact source.
The first new retained-input replacement fixture failed with `File.Move` over an
open Windows file; `f4fc384` uses the existing exporter's `File.Replace` path and
the repaired fixture passes. This history is retained in `RetainedSourceCoreTests01`.
Fresh foundation desktop-tool initialization reports a missing native pipe, so
these native fixtures do not establish manual consumer GUI acceptance.

## Status across the six completion milestones

| Milestone | Completed implementation or recorded integration | Still in progress or outstanding |
| --- | --- | --- |
| **1. Preserve and reconcile** | Original source/index preservation, OTV metadata recovery, complete application checkpoints, exact pins and source-bound receipts established. All-application static route/ownership review completed. | Keep later application source and tested payloads aligned; maintain current progress and requirement coverage. Historical checkpoints and Claude's completed session phases do not mean the overall milestones passed. |
| **2. Builds, shell and layouts** | Submodule/project-reference architecture; shared dependency configuration corrections and build coordinator; native shell, source toolbar, live localization, settings, workflow context/registration/status and collapsible layouts. All four GUIs have recorded Release startup/Settings/normal-close evidence. AWE has later scoped native routing/layout checks. BMT's route B caption overlay is committed and user-accepted. | Finish consumer-specific shell/localization/layout adoption and current recursive locked restore/build/publish/platform matrix. Resolve actionable diagnostics beyond documented imported exceptions. BMT help-glyph sizing and future shared disposition remain. |
| **3. Browsing, media and operations** | Shared filters, tables/gallery, recursive checks, source/cache/job ownership, native transport, waveforms, decoded-media bridge and common export/publication operations. Extensive AWE adoption including Gen4, retained Audio/texture inputs and Scenes export ownership; NMT Video/Audio increments and BMT/OTV source/selection/media slices exist. | Remaining browser/operation callers, whole-payload reads and multi-input ownership guarantees; artwork/posters where missing; actual game-codec bridge adoption. Finish Bethesda material/reader production integration, including missing Oblivion PSP geometry. |
| **4. Native scenes, maps, inspection and portraits** | Shared normalized scenes, pose/material/camera/inspection machinery, native drawing/admission, 2D map presentation, coordinated focus, capture and portraits have implemented and tested slices. AWE Models/Levels and selected native maps/captures have actual consumer evidence. | Complete all supported material/deformation/game-extension fidelity, map/world adapters, camera/collision behavior and other consumers. Broader actor portraits/equipment and corpus coverage remain. Remove legacy viewer/capture implementations only after their replacement passes parity. |
| **5. Domain presentation and features** | Shared structured details/map documents/labels; AWE native script/details/dialogue slices. BMT statistics/inventory/provenance/seeded preview, identity-based dialogue audio, LIP inspection and sidecar foundations have recorded application evidence. OTV portable resource/CLI/MIDI foundations exist. | Complete common domain controls and all applicable adapters; synchronized FO3/FNV actor/audio/facial/body playback; Skyrim FUZ/audio/lip/animation; full native DialogueViews presentation; remaining dialogue bindings and OTV integration. Recovery workflows remain independently owned. |
| **6. Quality and rollout** | Scoped fixes, tests, native captures, source/payload checks, graph/layering tooling, callable reviews and selected 0BSD dispositions recorded. Some measured bottlenecks and build/storage problems repaired. | Full current callable coverage, graphs, layering/type/XML-doc/English cleanup, analyzer and duplicate remediation, broader benchmarks and ownership/distribution audit. Final Windows publishes, Linux source builds/published CLI checks and applicable macOS acceptance remain. Public publication is separate. |

## Completed increments worth preserving

The following are completed slices, not declarations that their entire component
or application is finished. Detailed original evidence and failures stay in the
linked ledgers; test totals are not additive coverage metrics.

| Area | Delivered work and evidence | Remaining boundary |
| --- | --- | --- |
| Shared shell and lifecycle | Native AWE-style cards, rounded controls, splitters, compact source controls, settings/localization, retained workflow factories, injected context, status authority and exact-snapshot loading; scoped Shared/AWE interaction checks | Remaining consumer composition, full string extraction, accessibility/DPI and lifecycle matrix |
| AWE browser adoption | Textures/Archive/Audio shared controls; independent Audio export checks; Models cached hierarchy filtering; Levels category/search; Scenes, Gen4 and both Scripts lists use shared filtering without losing logical preview focus | Latest Scenes/Scripts/Levels/Gen4 filter interaction and remaining list/detail composition |
| Recent source processing | Bounded OMT image metadata/ranges and held handles; shared generated-stream publication; bounded Audio recovery, canvas PNG, CLI carve and merged TSV exports; Scripts uses a 4096-byte encoded-line buffer and same-pass original-byte hashing | Parsed models and decoded pixels still allocate their outputs. Multi-input jobs do not yet guarantee frozen ownership of every unopened input; remaining materialization must be handled explicitly. |
| Native playback | `MediaPlayerElement`/stock transport, controls below video, timestamps, scrubbing feedback, no casting, rounded presentation; pane departure stops/resets playback, language-only changes retain it | Consumer-specific replacement, codecs, track/platform requirements and full interaction coverage |
| Custom decoded media | Shared `fd4fc9a`: owning tracks/samples, serialized bounded decoding, coordinated seek generations and one `MediaStreamSource` bridge. BMT FLC Stage A exposed premature end-of-stream; its `71e738cf` repair is now merged into foundation and pinned by AWE, with focused native evidence described above. BMT Stage B/scaling is separately committed at `0ea55151` / `6f35ffc`; foundation scaling integration now passes at `9d32ace`, adopted by AWE above. | Remaining game-codec, pixel/A-V timing and broader failure/platform checks. Earlier bridge tests did not cover the discovered final-frame loss. |
| Scene conversion and export | Shared scene/GLB paths preserve hierarchy, skins, morphs, matrix animation, transforms and metadata. AWE adopted successive Granny bind/root-placement, scene union, effects, recovery and attribute-policy paths with compatibility tests | Remaining specialized writer policies, malformed/unsupported data, higher-degree Granny 1 scale/shear interpolation, proprietary textures/compressed blocks and full legacy writer retirement |
| Native rendering and inspection | AWE native model/level pilot, exact occurrence picking, retained camera/selection, animation and later effect/material paths. Shared emission, derivative normal maps and standalone billboard/flipbook framing have native GPU/capture evidence | Existing fidelity declines stay explicit; these slices do not establish complete Bethesda rendering parity or all native consumer paths |
| Native maps/details/capture | AWE uses shared `MapPreviewControl` in Scenes/Gen4 and optional OMT/GAM Levels maps; shared structured details adopted in several panes. Shared `827bd1f` / AWE `45fde23` adds viewport readback, PNG, portable view-state replay and `capture --view-state`, including exact retained-frame reproduction | Broader world/cell/layer semantics, all coordinates/units/navigation combinations, full domain adapters and consumer/platform coverage |
| Idle portraits | Shared `c333181` / AWE `c361318`: verified Jimmy/Cindy idle poses, native face/head-and-shoulders crop and cached pixels; both fixtures pass recorded interaction and image review | Other actors, equipment/seed appearance identity, fallback/head-anchor/sprite coverage and BMT portraits |
| BMT existing domain/recovery | Records, Dialogue, Actors, Reports, saves, load-order/source behavior and cross-record navigation preserved. Statistics/inventory, seeded preview and audio matching have earlier Windows/Linux evidence. DDX selection and independent repack/DMP/carve flows remain | Broader recovery corpus, actor playback and source-specific renderer/reader adoption; retain donor order and provenance |
| OTV portable processing | Managed PE/resource and language identity, portable CLI and explicit SF2/DLS MIDI foundations; earlier Windows/Linux and explicit-DLS published checks | Current pinned full migration/publish matrix and remaining shared GUI/processing adoption |

The preserved AWE `d91d829` checkpoint has six Scenes and 30 affected Scripts cases
passing, no skips, and locked portable/Windows GUI builds with 24/13 existing
warnings. These are scoped invocation counts, not whole-repository warning totals.
Actual interaction for those newest filters remains open. Receipts are
`ScenesBrowserAwe*` and `ScriptsBrowserAwe*` under main's ignored
`TestOutput/archive-waveform-20260914/`.

All-four startup evidence is retained in [September 14 GUI startup](gui-startup-20260914.md).
It applies to the listed older commits and loads no game source. Later BMT
publishes and AWE workflows have separate evidence; no single result proves all
four current applications are fully migrated or release-ready.

## Thumbnail and waveform additions: TB1–TB6

| ID | Current state | Next coverage |
| --- | --- | --- |
| **TB1** List/Thumbnail/search/tooltips | Shared controls and several AWE, NMT Video and BMT Assets adoptions exist; recent list-only routes reuse search without an inapplicable mode selector | Finish applicable browsers, separate scroll positions, full accessible metadata, hidden checked selection, keyboard/localization and current interaction. BMT's latest request is a reusable asset-type checkbox filter in the Shared toolbar; this reinforces existing category-filter scope and is not yet integrated there. |
| **TB2** Content tiles | Image/model thumbnails, grouped audio music-note/duration fallback, NMT VID1/STR and FFmpeg poster paths implemented in scoped adapters | Missing artwork and consumer producers; archive/companion identity and poster/playback fidelity |
| **TB3** Persistent cache | Shared bounded storage; 512 MiB/application thumbnail budget, source/companion/occurrence/recipe identity, cancellation and pressure/statistics APIs. BMT DDS/DDX caching adopted. Shared clear control adopted in AWE Textures/Models/Archive at `ce12973` / `a143c44`; 12 native checks and consumer build/startup pass. | Full three-pane interaction, remaining consumer restart/eviction/corruption/invalidation and platform gates. Preserve earlier failure records. |
| **TB4** Cached idle portraits | Native Jimmy/Cindy portrait slice accepted as above | Complete resolved equipment/seed/head-anchor/fallback and 2D/other-application coverage |
| **TB5** Waveforms | Bounded progressive per-channel envelopes and native-clock seeks; earlier Archive/Scripts native checks. Shared `c691930` / AWE `9526033` adds persistent Audio/Archive/dialogue envelopes, with 154 Shared cases (four privilege skips), 75 AWE cases and builds passing | Latest persistence native interaction, long/unknown-duration stress, physical gestures, other consumers and MIDI sound-bank identity |
| **TB6** Acceptance | Many component and consumer receipts exist | All applicable additions still require their current-source consumer, CLI and platform gates |

Preserve accepted defaults: thumbnail disk budget **512 MiB per application**;
waveform envelopes have a **separate 64 MiB/4,096-entry default**. Preview focus
is independent of checked export selection. Video posters use 10% of known
duration capped at one second, otherwise the first decodable frame; no tile
autoplay. Portraits use idle, orthographic isometric head-and-shoulders framing and
the inspector's resolved appearance. Label order is display name, editor ID,
native/FormID, dump offset, localized unnamed label. Persist browser mode, but
keep panel widths/collapse state session-only. OTV Categories still changes export
checks; search/visibility filters must remain separate.

## Bethesda's current work and Shared follow-ups

The latest canonical update and BMT handoff are September 22 late evening. BMT committed
the gallery-check crash repair at `a373d931`. Equal-value guards in
`AssetGalleryItem.IsChecked` and `AssetGalleryProjection.TrySetChecked` prevent
two-way binding feedback from reentering Shared's selection mutation. The shared
guard remains intact. Nineteen focused plus two accessibility cases pass on
Windows/WSL; publish, payload/notice/help audits and three fixed-build automation
replays are recorded. WSL ran Windows-built portable assemblies; this is distinct
from a fresh Linux source build or publish.

**Shared gallery repair integrated:** foundation implemented display-only
`CheckBoxState` plus Click at all three current sites (thumbnail, list and group),
as recorded above. Final native fixtures pass 21/21 and AWE pins the repair.
Broader consumer interaction remains open. Keep BMT's local guards as a backstop;
its pin has not been moved to this repair.

The Help/Minimize hover issue was user-confirmed fixed with a native drag strip.
The user then selected a different cosmetic solution, **route B**, which overlays
the help glyph in the native caption region and routes input through
`InputNonClientPointerSource`. Attempt seven later crashed while restoring a
window: a negative caption inset reached `GridLength`. Attempt eight guards
unusable metrics and queued refreshes, was committed at `8e324dc5`, and was
accepted by the owner. The requested help-glyph increase from 10 to 14 is now committed
at BMT `42f16c59`; the BMT session owns its visual acceptance. This handoff does
not establish new GUI acceptance for that edit. The BMT handoff records caption tradeoffs and payload hashes.

Useful findings for future Shared title-bar work: `GetRegionRects` can project an
empty kind as null; `EnteringMoveSize` fires on caption presses, not just actual
drags; BMT marshals callbacks through `DispatcherQueue`; caption insets may be
negative during restore. These are findings to
carry forward, not an already-migrated Shared title-bar implementation.

BMT has now integrated its reviewed analyzer/window-retirement work (`a89a568d`),
PSP bounds (`1a0135f1`) and FLC native consumer Stage A (`67736939`), followed by
probe hardening and records. Its Phase F receipt records 427+2 then 474+2 cases on
Windows/WSL and audited publishes; these are historical invocation totals, not
fresh results from this handoff. Four test-file analyzer warnings remain owed;
the BMT handoff records its separate owner-authorized build/analyzer policy.

**Foundation integration completed:** BMT's Shared branch
`bethesda/decoded-eos-presentation-v1` contains commit
`71e738cf4aed6eb543f2e421897ddeddbf9c1589`, based on `20e4e2c`, now included in BMT's
newer scaling pin.
It holds decoded end-of-stream until the native presentation clock reaches the
last sample's end. The FLC probe had measured loss of the last four to six frames
and early loops; the corrected BMT probe passes 13/13. Foundation merged this
commit with history at `de85b18`; its later gate/job and native checks pass as
recorded above. This documentation refresh does not move BMT's branch or pin.

**Committed in BMT and now integrated in foundation:** integer/pixel-art native
video scaling, a Filtering toggle, resize re-presentation and FLC/CEL Assets Stage B.
Shared `6f35ffcbe2d475db946e86f79ae0f87650058a5d` sits after `71e738cf` on
`bethesda/decoded-eos-presentation-v1` in BMT's submodule. BMT adopts it at
`0ea55151`; its Stage B handoff commit was `c4a274f`, before current `42f16c59`.
Neither was pushed. Foundation integration and AWE adoption are recorded above.

Changed Shared families include `NearestNeighborUpscaler`, `VideoPresentationFit`,
`VideoPresentationPlanner`, `DecodedMediaStreamSource`, `NativeMediaSession`,
`NativeMediaPreview`, `NativeVideoLayout`, `NativeDecodedSeekCoordinator`,
`PreparedMediaInput`, `NativeDecodedPresentation`, playback resources/notices and
tests. BMT's application, profiler, route/tests and companion lock changes formerly
listed as unfinished are now committed. Its submodule is clean.

The BMT [Phase F record](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/validation/phase-f-candidates-20260922.md)
reports 37 passing helper cases, 85/85 focused portable cases, a whole-stack Windows
compile and the extended FLC probe passing 18/18 at `p5`. The probe records Filtering
changes, resize re-presentation with paused position retained, six player replacements
and no second source read on resize. `gui6` records three Arena movies through the
native host, with Filtering on/off and captures. These are peer-session results
read for this handoff; foundation has not rerun them. The review build has not been
published, and complete DPI/pixel-alignment acceptance remains open.

Open scaling follow-ups: frame allocation grows with the square of the scale;
consider pooling through the sample Processed lifetime. Fixed-row hosts, broader
analyzer coverage and 100/125/150% pixel alignment need completion. Shared's
`PlayerReplaced` observer isolation and pane-departure race now pass the native
fixture at `9d32ace`; detachment failure injection remains open. Remaining
classic-video codecs and legacy NIF production dispatch also remain. Preserve
BMT's branch/pin and coordinate further shared edits.

BMT also restated the shared asset-type filter requirement (video, sprite, texture,
model, audio). The common type model/control now passes native checks and is
adopted in AWE Archive, Levels and Scripts. BMT adoption remains work. Do not replace the
existing checkbox/filter behavior with buttons or treat name search as type filtering.

The latest owner feedback recorded by BMT limits focus-stealing UI Automation:
prefer the existing headless/native probe; when a GUI launch is unavoidable, announce
one scoped launch. Avoid repeating broad GUI tours for this handoff or small edits.

Check current Git status before resuming; the independent session may advance its
source after this snapshot. Its caption and gallery changes remain BMT-owned.

The `Eee`/`Ee` compatibility mapping is resolved; synchronized actor playback is
still unfinished. Preserve corpus boundaries: NIF 119/120 compared; SpeedTree ten
carried with eight missing textures and the historical 0/10 result unchanged;
Shadowkey 193 carried, 33 animation declines and eleven empty slots. These figures
must not be relabeled complete game fidelity.

## Additions and support work taken on along the way

These categories distinguish accepted plan refinements from work that arose while
implementing or operating the program. They do not silently add product scope.

| Work | Relation to the plan | Status / follow-up |
| --- | --- | --- |
| TB1–TB6, native UI instead of common WebView, stock native media, custom decoded sessions, collapsible panels and serial application passes | Later owner-requested additions/refinements, now explicitly included in the consolidated plan | Preserve them; do not treat them as a new program or remove them during handoff |
| Parallel BMT handoff and inter-session notification system | September 20 operational addition to the serial plan | Self-delivery repair `c0089ec`; complete-document publication guard `f86dee1` passed 20 focused tests. Peer restored the truncated document. Restart repaired the old PATH and foundation delivery. The subsequent mixed-tool correction preserves Bethesda's Claude author UUID with external delivery; 27 focused tests pass and the restarted relay reports the correct mode. Independent Claude consumption is not verified here. [Instructions](inter-session-coordination.md) |
| Excessive backup/cache storage response | Support task prompted by the owner's disk-space report, not a product feature | Routine full generations suspended; recorded duplicate cleanup completed. Historical receipts report about 3.445 GiB logical backup duplicates and 39.121 GiB allocated Linux package duplicates removed; this is not a claim that the reported 400 GB was fully recovered. [Retention and evidence](storage-retention.md) |
| Build-speed, SDK and lock failures; memory-pressure crash | Operational investigations and regression repairs; maintained coordination itself is planned | SDK 10.0.400 disappeared during BMT work; 10.0.401 required ILLink.Tasks 10.0.12 in BMT and later AWE locks. NMT/OTV retain their existing checkpoints. A BMT build admitted at 1.64 GB free crashed the machine; current foundation and BMT work uses the default 4 GiB gate, one node and one build at a time. See BMT's handoff for its separate compiler/analyzer exception. Do not refresh every lock speculatively. |
| BMT's twelve GUI corrections, caption hover/geometry, gallery-check crash and BSA regressions | User feedback and defects discovered during migration; not separate original deliverables | Earlier corrections and route B accepted; help-glyph size 14 and gallery captions are committed at `42f16c59`, with wider BMT interaction acceptance separate. Common gallery repair passes native fixtures and is pinned by AWE; BMT adoption and broader interaction remain. |
| Decoded final-frame loss and pixel-art video scaling | Final-frame loss is a defect found during planned custom-codec integration; the specific scaling/Filtering workflow is a later BMT owner request | End-of-stream fix and scaling are integrated in foundation with native checks and adopted by AWE. BMT FLC/CEL Assets Stage B retains its peer helper/portable/native/GUI evidence. Remaining performance, codec, failure-injection, publish and DPI acceptance stay open. |
| Reusable asset-type filter and thumbnail-cache action | Refinements of existing TB1/TB3/category-filter requirements, not new product scope | Shared type-filter control/state is checked and adopted in AWE Archive, Levels and Scripts; BMT adoption remains open. Cache action is committed and adopted in AWE; native checks and consumer build/startup pass, full interaction remains. |
| Native rendering/capture/lifecycle and catalog-race repairs | Necessary implementation defects uncovered by planned fidelity and ownership checks | Many scoped fixes landed: resize/capture retirement, normal/effect framing, catalog stale-result protection, waveform/sample retirement and export compatibility. Preserve regression checks and remaining limitations; no broad engine-fidelity pass implied. |
| Retail repacker missing update.esp / false-success repair; NMT worldzone compatibility | Specific defects found during planned recovery/CLI work | Recorded repairs preserve original regression expectations; broader repacker corpus and final consumer gates remain. [Repacker](repacker-baseline.md), [completion record](completion-program-2026-09-12.md) |
| Desktop tooling connection and build evidence helper repairs | Session/environment support, not application functionality | BMT records later automation replay; earlier foundation GUI limitations remain attached to their receipts. Discover currently available tools instead of assuming an old connection failure or claiming unperformed visual checks. |
| Owner-code license cleanup | Original requirement reiterated by the owner, not new scope | Scoped owned PixelBuffers, native images/thumbnails, portable inspection, gallery and AWE styles changed to 0BSD with provenance retained. Full application/source/distribution audit remains unfinished; imported obligations remain. [Ownership record](owned-source-licensing.md) |
| Optional package readiness after AWE | Later retained delivery task in the serial migration record; direct submodule/project-reference builds remain the required mechanism | Prepare Core/Media symbols, Source Link, dependency identity and notices; later validate WinUI/Direct3D12 XAML and shader assets. This does not require switching consumers to NuGet or authorize public publication. |
| Future consumers, including CorpusTool/DocumentMultitool reuse | Reusable components may be contributed or consumed where useful | No broader CorpusTool/DocumentMultitool migration, OTV game reconstruction or PS3 repacking is added to this program |

## Resume sequence and boundaries

1. Read canonical INTER-SESSION.md, this handoff and the top of WORKING-STATE.
   Inspect Git status in the intended checkout; preserve staging, dirty source,
   private fixtures and other-session ownership. Do not create another routine
   clone, worktree, full backup or payload copy. The mailbox structure is repaired;
   preserve Bethesda's Claude author identity and its external delivery mode.
2. Continue from clean AWE `137d7d0` / Shared `4062988`. The packed-pixel/DDS
   implementation passes focused tests, the private texture corpus and the GUI
   build; the earlier admission timeout is resolved without a memory override.
   Next, extract AWE Scripts' native dialogue heading/status/path/player composition
   into Shared, retaining its resolver, verified preparation and source ownership.
   Structured record/text presentation already uses Shared; do not repeat it.
3. Continue AWE's remaining operation/input ownership, browser/domain composition,
   renderer/export fidelity and interaction gates using its workflow checklist.
   Do not redo the completed architecture survey, Gen4 integration, gallery fixture,
   EOS merge, retained-input/Scenes ownership, mixed morph completion or already-streamed
   Audio/TSV, Archive preparation, streamed image or S3TC extraction work. BMT has
   independently adopted the scaling/filter changes; keep future pin adoption explicit.
4. Validate meaningful increments with affected tests and relevant consumer builds
   and interaction. Keep exact source/pin/payload and known failures explicit.
   Avoid rerunning unrelated successful probes or producing a new audit package
   for every small edit. Missing fixtures/platforms remain named gaps.
5. Advance the main consumer migration to NMT, then applicable BMT/OTV work after
   AWE's integration gates pass, coordinating the separate BMT session. Release
   readiness remains a separate gate for every application.

Keep Core portable and reuse existing contracts rather than parallel frameworks.
Retain .NET 10, Shared WinUI's 19041 target/minimum and AWE's higher target;
exact submodule references and committed locks remain the migration mechanism.
AWT provides visual design; BMT provides the rendering/inspection reference.
Keep theme/language global and workflow options local. No placeholder capabilities
for unsupported OTV destinations. Preserve CLI names/options/defaults/exit codes,
JSON and output paths, recovery inputs/donors and source provenance.

Use the maintained build coordinator: abandoned-owner recovery, checkout exclusion,
two available slots and default 4 GiB admission. Earlier `-MinFreeGB 0` receipts
are historical, not a recommendation to repeat the override after the machine
crash. BMT now runs one build at a time and has a separately documented owner
exception for compiler-server use and deferred analyzers; do not silently apply
that exception to other repositories or erase the owed analyzer gate. Use Shared's
maintained filtered `tools/validation/bmt-test.ps1` route (from BMT,
`shared/Multitool.Shared/tools/validation/bmt-test.ps1`), not an unfiltered BMT suite.
Keep process handles through terminal results; timeout is not completion.

Do not access `tcrf.net` or any subdomain through any tool or delegated agent.
Existing local copies and owner-provided text may be used without contacting it.

Publish meaningful coordination changes through the maintained helper; do not
write automatic acknowledgments back into the mailbox. Keep ordinary Git
checkpoints. Public pushes, hosting changes, package publication and releases
remain separate owner-authorized operations.
