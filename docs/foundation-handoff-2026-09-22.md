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
pinned by AWE. A further Scenes export-ownership change is uncommitted and unbuilt.
A separate, owner-authorized Bethesda session has landed further application and
decoded-playback fixes and is preparing native video scaling. Neversoft and Oregon
Trail retain their earlier pinned checkpoints.

**Snapshot:** September 22, 2026, approximately 8:45 p.m. America/Chicago. Later
commits and canonical coordination updates supersede this snapshot. This refresh
changes documentation only and preserves the unfinished implementation files.

This document reconciles tracked records and reads current Git state. It does not
claim a new build, test run, corpus audit or GUI review. Results below belong to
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
and unfinished Scenes ownership change. Older TB tables saying waveforms lack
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
| Shared records and coordination | `C:/dev/Multitool/Multitool.Shared` | `main`, `6c9e818772cb952cb162b8e473f9b532e446c98f` before this documentation refresh | Pre-existing changes in INTER-SESSION.md and docs/bethesda-session-handoff.md; pre-existing deletion of `src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt`. Preserve them. |
| Shared production implementation | `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `work/video-batch-v1`, `341057c5d94616ee20241e200815d63a550ed82c` | Clean. Gallery repair and BMT end-of-stream fix integrated and checked. This remains the current Shared implementation checkout. |
| AWE active integration | `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `migration/foundation-integration-v1`, `155d596d8acbb43b8c09abd09ae6a7fffde33904`; Shared `341057c5d94616ee20241e200815d63a550ed82c` | One modified file, `src/AweMultitool/App/Tabs/ScenesTab.Export.cs`, described below. Gen4 is committed and checked; the new Scenes change is uncommitted and unbuilt. Submodule clean. |
| Neversoft retained integration | `C:/dev/Multitool-validation/20260913-poster-options/NeversoftMultitool` | `migration/video-batch-v1`, `c19f092306ba0df29f63f4cca182c3a81a8863ab`; Shared `b089516208ea8e40c8d383f2c6929d5e592ecac0` | Application and submodule clean. Waits for its serial migration pass. |
| Bethesda independent session | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` | `75d7ee8f5b8eed7da5725e539db097d3f79c3258` (handoff after implementation `29d4c2a8`); Shared `71e738cf4aed6eb543f2e421897ddeddbf9c1589` | Modified `docs/validation/phase-f-candidates-20260922.md` and dirty Shared submodule containing active scaling/playback work. Local commits, not pushed. BMT owns these files; do not reset or advance its pin. |
| Oregon Trail retained integration | `C:/dev/Multitool-validation/20260912-build-v1/OTWINRe` | Detached `27b1e64e69b42b0e8fc9dbab63b0420cbe0d365c`; Shared `2d498be3aac356795a983f34088bfddfd93686f8` | Application and submodule clean. Folder name is OTWINRe; application remains OregonTrailViewer. |
| CorpusTool retained build-support checkpoint | `C:/dev/Multitool-validation/20260912-build-v1/CorpusTool` | Detached `00cf58c6d3a44a53c7ec7fdbfb8e117fec7d069d`; Shared `2d498be3aac356795a983f34088bfddfd93686f8` | Application and submodule clean. A source checkpoint, not fresh acceptance. |
| CorpusTool original tree | `C:/dev/Multitool/CorpusTool` | `1f85d834e2c4da006cc04b2c5317d8c6fa826475` | Modified source/configuration/docs/build wrapper; preserve existing work. Its HEAD alone does not capture those changes. |

The primary NMT and OTV directories under `C:/dev/Multitool` also retain substantial
original changes and older commits. They are not the current integration checkouts
listed above. Do not reset, clean or move their staged work to make the table match.

Read BMT's [current application handoff](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/session-handoff-20260922.md)
before continuing that application. Its clean-tree descriptions now predate the
active scaling edits. The current Git state and Phase F record cited below take
precedence for those edits; preserve the canonical coordination ownership.

The latest foundation builds, tests and probes have terminal results. No new
build, test or probe was launched for this documentation refresh. The only pending
foundation source edit is the Scenes change below. The notification watcher is a
separate helper; do not infer its or BMT's process state from old PIDs.

### Exact unfinished foundation files

Paths in this table are relative to the named implementation checkout.

| Work | Files | Implementation and next acceptance |
| --- | --- | --- |
| AWE Scenes export ownership | `src/AweMultitool/App/Tabs/ScenesTab.Export.cs` | Selected/all commands capture the source snapshot before the output picker, reject stale admission, and transfer a lease and source cancellation to the existing shared export job. Existing batch skip rules, layers, prepared renders and relative paths are preserved. Patch written; whitespace check passes; review, commit and relevant consumer validation remain. The last passing AWE GUI build predates this edit. |
| Remaining AWE input ownership | Investigated `App/Tabs/{AudioTab.Export.cs,TexturesTab.Export.cs}` and `Core/{Operations/AudioExportReadSession.cs,Formats/Canvas/TextureSourceCache.cs,Formats/Canvas/OmtTextureSource.cs}` | Read-only investigation; no edits in these files. Existing readers retain the currently opened input, and texture caching deliberately avoids keeping thousands of files open. Unopened batch inputs are not frozen snapshots. Do not replace this with unbounded preopening/copying or silently change existing export-cancellation behavior. Scripts exports already capture parsed content. |

### Latest integrated work and evidence

Receipts below are under `TestOutput/archive-waveform-20260914/` in Shared main.
They are existing results, not new verification for this handoff.

| Increment | Source and evidence | Remaining acceptance |
| --- | --- | --- |
| Gen4 browser, bounded parser and CLI/export compatibility | AWE `d810684`, fixture cleanup `aea0861`, source ownership `80be0b4`; final consumer `155d596` / Shared `341057c`. `Gen4BrowserAweTests01` passes 64 cases, including the available Nighty Nightmare corpus; `Tests02` passes 34 final affected fixture/CLI cases. Final `Gui02` passes with 46 scoped existing/imported/feed warnings and none in changed Gen4 files. | Actual filter/selection/localization/collapse interaction and broader acceptance. Parsed models remain content-sized; a lease does not freeze unopened loose-file bytes. |
| Shared gallery check feedback | `661ae1f`, `c007e3d`, `53851fd`, fixture cleanup `341057c`. All three templates use display-only state plus explicit activation. `GalleryCheckNative03` and final `Native04` each pass 21 checks covering List/Thumbnail, mixed groups, stale containers, preview retention and rejection/disposal. AWE pins the repair. | Full affected consumer interaction; BMT retains its own guard and older pin. Initial `Native01/02` failures remain historical evidence, not current failures. |
| Native decoded end-of-stream | BMT `71e738cf` merged with history at Shared `de85b18`; final `341057c`. `DecodedEndMergeCoreTests01` passes 19 gate/job cases; `Native01` passes eleven assertions for pause, seek, replay, end, replacement and retirement. Both tracks hold end until the native clock reaches the three-second tail; each decoder disposes once with no later calls. | Rendered pixels, measured A/V precision, additional game codecs and broader failure/platform coverage. BMT's scaling work remains separate. |

The new probe ownership warning was fixed at `341057c`; its final gallery build
has 39 scoped warnings. AWE's initial Gen4 build failed on the SDK's implicit linker
lock; `5e8daf5` updates only its two ILLink 10.0.11 entries to 10.0.12, and subsequent
locked builds pass. Keep failures and later fixes attached to their exact source.
Fresh foundation desktop-tool initialization reports a missing native pipe, so
these native fixtures do not establish manual consumer GUI acceptance.

## Status across the six completion milestones

| Milestone | Completed implementation or recorded integration | Still in progress or outstanding |
| --- | --- | --- |
| **1. Preserve and reconcile** | Original source/index preservation, OTV metadata recovery, complete application checkpoints, exact pins and source-bound receipts established. All-application static route/ownership review completed. | Keep later application source and tested payloads aligned; maintain current progress and requirement coverage. Historical checkpoints and Claude's completed session phases do not mean the overall milestones passed. |
| **2. Builds, shell and layouts** | Submodule/project-reference architecture; shared dependency configuration corrections and build coordinator; native shell, source toolbar, live localization, settings, workflow context/registration/status and collapsible layouts. All four GUIs have recorded Release startup/Settings/normal-close evidence. AWE has later scoped native routing/layout checks. BMT's route B caption overlay is committed and user-accepted. | Finish consumer-specific shell/localization/layout adoption and current recursive locked restore/build/publish/platform matrix. Resolve actionable diagnostics beyond documented imported exceptions. BMT help-glyph sizing and future shared disposition remain. |
| **3. Browsing, media and operations** | Shared filters, tables/gallery, recursive checks, source/cache/job ownership, native transport, waveforms, decoded-media bridge and common export/publication operations. Extensive AWE adoption including Gen4, NMT Video/Audio increments and BMT/OTV source/selection/media slices exist. | Scenes export ownership and remaining browser/operation callers; remaining whole-payload reads and retained-input job semantics; artwork/posters where missing; actual game-codec bridge adoption. Finish Bethesda material/reader production integration, including missing Oblivion PSP geometry. |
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
| Custom decoded media | Shared `fd4fc9a`: owning tracks/samples, serialized bounded decoding, coordinated seek generations and one `MediaStreamSource` bridge. BMT FLC Stage A exposed premature end-of-stream; its `71e738cf` repair is now merged into foundation and pinned by AWE, with focused native evidence described above | Complete FLC Stage B/scaling, remaining NMT/BMT codecs, pixel/A-V timing and broader failure/platform checks. Earlier bridge tests did not cover the discovered final-frame loss. |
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
| **TB1** List/Thumbnail/search/tooltips | Shared controls and several AWE, NMT Video and BMT Assets adoptions exist; recent list-only routes reuse search without an inapplicable mode selector | Finish applicable browsers, separate scroll positions, full accessible metadata, hidden checked selection, keyboard/localization and current interaction |
| **TB2** Content tiles | Image/model thumbnails, grouped audio music-note/duration fallback, NMT VID1/STR and FFmpeg poster paths implemented in scoped adapters | Missing artwork and consumer producers; archive/companion identity and poster/playback fidelity |
| **TB3** Persistent cache | Shared bounded storage; 512 MiB/application thumbnail budget, source/companion/occurrence/recipe identity, cancellation and pressure/statistics APIs. BMT DDS/DDX caching adopted. | Remaining consumer restart/eviction/corruption/invalidation and platform gates; preserve earlier failure records |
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

The latest canonical update and BMT handoff are September 22 evening. BMT committed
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
accepted by the owner. The help glyph is still smaller than desired; that cosmetic
follow-up remains open. The BMT handoff records caption tradeoffs and payload hashes.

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
`71e738cf4aed6eb543f2e421897ddeddbf9c1589`, based on `20e4e2c`, and is pinned by BMT.
It holds decoded end-of-stream until the native presentation clock reaches the
last sample's end. The FLC probe had measured loss of the last four to six frames
and early loops; the corrected BMT probe passes 13/13. Foundation merged this
commit with history at `de85b18`; its later gate/job and native checks pass as
recorded above. BMT's branch and pin remain unchanged.

**BMT-owned work in progress:** integer/pixel-art native video scaling, a Filtering
toggle, resize re-presentation and FLC/CEL Assets Stage B. Announced Shared files
include `NearestNeighborUpscaler`, `VideoPresentationFit`,
`VideoPresentationPlanner`, `DecodedMediaStreamSource`, `NativeMediaSession`,
`NativeMediaPreview`, `NativeVideoLayout` and playback resources/tests. Additional
active files are `NativeDecodedSeekCoordinator`, `PreparedMediaInput`,
`NativeDecodedPresentation` and Playback's notice. The uncommitted
[Phase F record](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/validation/phase-f-candidates-20260922.md)
reports a gated Core build and 37 passing cases: 24 new scaling cases, nine
end-of-stream gate and four buffer-budget regressions. Playback integration,
BMT adoption and review remain pending; the helper result does not validate the
later uncommitted playback edits. Coordinate before editing these areas. FLC
Stage A does not complete every classic-video path; legacy NIF production dispatch
also remains.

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
| Parallel BMT handoff and inter-session notification system | September 20 operational addition to the serial plan | Implemented. Shared main `c0089ec` repairs self-delivery; 18 focused tests pass. Own-section edits notify the peer; author-aware `publish` handles shared-text edits and stale-draft rejection. [Instructions](inter-session-coordination.md) |
| Excessive backup/cache storage response | Support task prompted by the owner's disk-space report, not a product feature | Routine full generations suspended; recorded duplicate cleanup completed. Historical receipts report about 3.445 GiB logical backup duplicates and 39.121 GiB allocated Linux package duplicates removed; this is not a claim that the reported 400 GB was fully recovered. [Retention and evidence](storage-retention.md) |
| Build-speed, SDK and lock failures; memory-pressure crash | Operational investigations and regression repairs; maintained coordination itself is planned | SDK 10.0.400 disappeared during BMT work; 10.0.401 required ILLink.Tasks 10.0.12 in BMT and later AWE locks. NMT/OTV retain their existing checkpoints. A BMT build admitted at 1.64 GB free crashed the machine; current foundation and BMT work uses the default 4 GiB gate, one node and one build at a time. See BMT's handoff for its separate compiler/analyzer exception. Do not refresh every lock speculatively. |
| BMT's twelve GUI corrections, caption hover/geometry, gallery-check crash and BSA regressions | User feedback and defects discovered during migration; not separate original deliverables | Earlier corrections and route B accepted; help-glyph size remains open. Common gallery repair passes native fixtures and is pinned by AWE; BMT adoption and broader interaction remain. |
| Decoded final-frame loss and pixel-art video scaling | Final-frame loss is a defect found during planned custom-codec integration; the specific scaling/Filtering workflow is a later BMT owner request | End-of-stream fix integrated in BMT and foundation with native checks; AWE pins it. Scaling helpers have scoped passing tests, while playback and FLC/CEL Assets Stage B are uncommitted BMT-owned work in progress. |
| Native rendering/capture/lifecycle and catalog-race repairs | Necessary implementation defects uncovered by planned fidelity and ownership checks | Many scoped fixes landed: resize/capture retirement, normal/effect framing, catalog stale-result protection, waveform/sample retirement and export compatibility. Preserve regression checks and remaining limitations; no broad engine-fidelity pass implied. |
| Retail repacker missing update.esp / false-success repair; NMT worldzone compatibility | Specific defects found during planned recovery/CLI work | Recorded repairs preserve original regression expectations; broader repacker corpus and final consumer gates remain. [Repacker](repacker-baseline.md), [completion record](completion-program-2026-09-12.md) |
| Desktop tooling connection and build evidence helper repairs | Session/environment support, not application functionality | BMT records later automation replay; earlier foundation GUI limitations remain attached to their receipts. Discover currently available tools instead of assuming an old connection failure or claiming unperformed visual checks. |
| Owner-code license cleanup | Original requirement reiterated by the owner, not new scope | Scoped owned PixelBuffers, native images/thumbnails, portable inspection, gallery and AWE styles changed to 0BSD with provenance retained. Full application/source/distribution audit remains unfinished; imported obligations remain. [Ownership record](owned-source-licensing.md) |
| Future consumers, including CorpusTool/DocumentMultitool reuse | Reusable components may be contributed or consumed where useful | No broader CorpusTool/DocumentMultitool migration, OTV game reconstruction or PS3 repacking is added to this program |

## Resume sequence and boundaries

1. Read canonical INTER-SESSION.md, this handoff and the top of WORKING-STATE.
   Inspect Git status in the intended checkout; preserve staging, dirty source,
   private fixtures and other-session ownership. Do not create another routine
   clone, worktree, full backup or payload copy.
2. Review and checkpoint the existing AWE Scenes export-ownership patch, then run
   relevant validation. Its parent `155d596` has a passing GUI build; the patch
   itself has not been built. Preserve its source-replacement and admission rules.
3. Continue AWE's remaining operation/input ownership, browser/domain composition,
   renderer/export fidelity and interaction gates using its workflow checklist.
   Do not redo the completed architecture survey, Gen4 integration, gallery fixture,
   EOS merge or already-streamed Audio/TSV work. Coordinate with BMT before touching
   its active Shared scaling/playback files; keep all pin adoption explicit.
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
