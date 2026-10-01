# Mapping the implemented foundation to the other applications

September 30, 2026. This is an implementation/adoption map within the existing
six milestones and TB1–TB6, not a replacement plan. The order remains AWE,
Neversoft, Bethesda, Oregon Trail, with the already-authorized parallel Bethesda
work. CorpusTool remains a source of fixture and disc-reading support.

The main result: common presentation and lifetime code now exists to reuse.
Neversoft and Oregon Trail should primarily adapt their sources and workflows to
it. Bethesda both contributes reusable rendering infrastructure and consumes the
common controls; its specialized renderer remains an important backend.
Game decoding, interpretation and fidelity still require application work.

This review reads current source and Git metadata. It runs no builds, tests,
applications, corpus scans or pin updates. **Implemented in Shared**, **wired into
a consumer**, and **verified in that consumer** remain separate states.
The [snapshot](cross-application-adoption-map-20260930.json) records exact commits,
pins, dirty-tree counts and representative working-file hashes. Earlier route
inventories remain historical evidence for their own checkpoints.

## Current source refresh and practical reuse order

**October 1 source refresh:** canonical Shared is `f8f1009e`; clean AWE remains at
`12d58cc` (runtime `9f12960`, exact Shared pin `8ecc8b7c`). All 24 representative
source paths in the original snapshot were checked again: 21 retain their hashes
or absence; three BMT main paths changed. NMT, both BMT checkout heads, OTV and
their working Shared pins remain as recorded below. All nine sampled NMT/OTV
paths still match. The original JSON remains historical; its appended refresh
records the current identities without replacing the original measurements.

BMT main now contains `AssetFlicPreview` and `BethesdaModelWorkflow`. Its FLC
preview, Explore view, scene-viewer control and frame recorder match the peer
copies in this bounded comparison. MainWindow and the model workflow still
differ. This is partial reconciliation, not a complete or tested application
checkpoint; main's missing recorded gitlink also remains unresolved.

The recent hierarchy-conversion work changes common writer internals, not the
component boundaries below. Complete Reporter clip export/readback remains an
open AWE gate. Its detailed numerical history belongs in
[WORKING-STATE](../../WORKING-STATE.md) and [numeric evidence](../granny-numeric-curves.md).
That gate does not prevent independent browser/media adoption in the later
application passes, and this mapping does not advance any consumer pin.

AWE's previously pending instance-count tests and Windows/GUI checks now pass.
Its latest increment also adopts bounded fingerprinted text reading: 132 affected
ASE cases pass, Windows Release reports zero warnings/errors, and native ASE
capture matches the retained baseline pixel for pixel. These are AWE component
results, not validation of the other consumers. Exact receipts and limitations
are in [WORKING-STATE](../../WORKING-STATE.md) and
[bounded input](../shared-bounded-input.md).

| Consumer | Reuse first | Main application work that remains |
| --- | --- | --- |
| Neversoft | Shared workspace, filters/list/gallery, image control, native media ownership, waveform/poster/cache and job presentation | Archive/companion context; VID1/STR decoder adapters; rigs, surface animation and game materials; native model/level parity |
| Bethesda | Existing shared browser/media controls, shader/frame/resource infrastructure, camera/inspection/map presentation and portrait capture | Preserve its advanced native backend; finish common controller extraction, game shader/world adapters and synchronized actor/dialogue behavior |
| Oregon Trail | Shared workspace, recursive checks, images, native audio/waveforms, resource details and executable jobs | Preserve resource-language identity and category export selection; expose sound-bank inputs; retire local playback only after parity |

The first implementation step for each remains reconciliation of its existing
source and pinned dependency, followed by workflow/source ownership and then the
controls. Reuse actual Shared implementations through application adapters;
copying AWE pages or replacing format-specific behavior with a generic view would
not complete migration. Rendering continues to draw reusable infrastructure from
Bethesda while AWE remains the active consumer. No consumer pin moved, application
was launched, or new build was run for this refresh.

## Reuse decisions for the next application passes

The main savings are in presentation and ownership: one maintained browser,
native media player, cache, source lifetime and job implementation. Those can be
adopted by workflow while each application's codecs, scene construction and
domain interpretation remain in its adapters.

| Work category | Reuse decision | Completion boundary |
| --- | --- | --- |
| Existing common implementation | Compose Shared shell/layout, browser modes/search/checks, image controls, native media transport, waveform/poster/cache, and job presentation. Use AWE's composition as a working example. | Each consumer must retain its source identity, selection, cancellation and workflow behavior. AWE's result does not verify another application's integration. |
| Application adapters | NMT supplies archive companions, VID1/STR samples, rigs and materials. BMT supplies records, actors, game codecs, shaders and world interpretation. OTV supplies managed resources, languages, image variants and MIDI banks. | Register implemented capabilities and exercise their actual fixtures; do not imply that a shared control supplies a missing decoder or engine rule. |
| Remaining common work | Continue BMT-derived programmable rendering extraction, richer renderer admission and shared domain/character/dialogue presentation. Finish numerical writer performance and fidelity gates. | A stock scene preview or audio/caption controller does not establish advanced world rendering or synchronized actor playback. These remain implementation work, not merely pin updates. |

The first reviewable increment for **NMT** is source/workflow ownership plus
browser composition, after reconciling its existing staging and historical video
gallery/poster implementation. Follow with its custom media adapters, then native
models and levels. Existing independent browser/media work need not depend on the
unfinished Granny writer proof.

For **BMT**, preserve the current native backend and finish sharing its browser,
media, camera, inspection and map presentation. Extract reusable GPU mechanisms
from the robust renderer while keeping engine shaders, world streaming and game
rules application-owned. Main/peer reconciliation comes before any adoption
claim; their files and pins are not interchangeable.

For **OTV**, the first UI increment is the Shared workspace with search and
List/Thumbnail modes around its existing recursive-check adapter. Preserve
Categories as an export-selection action. Then consolidate native audio and
waveforms and expose sound-bank inputs beside conversion. Only applicable
resource, image, audio, text and processing components are needed.

These are ordered slices of the existing six milestones. They do not start a
second migration program or change the active AWE-first execution order.

## Concrete first increments and dependencies

| Application | First reviewable implementation | What it reuses | What does not come for free |
| --- | --- | --- | --- |
| NMT | Reconcile the existing Video gallery candidate, then wire its source context and shared browser composition. | AWE's use of the actual workspace, list/gallery/filter controls, selection/cache and preview lifetime. | Archive occurrences and companion lookup must survive loading; VID1/STR, rigs and game materials remain adapters. |
| BMT | Reconcile main with the owned peer changes, then finish browser/media and camera/inspection presentation around its existing backends. | Already adopted Shared media, frame recording, shader compilation and resource ownership; common maps and portrait capture are further integration points. | Engine shaders, world streaming, actor resolution and synchronized face/body playback. A stock scene renderer cannot replace these by a pin bump. |
| OTV | Capture its existing portable/resource work, then compose workspace/search/List-Thumbnail modes around `ScanCheckSelection`. | Existing Shared recursive checks, image control, browser/cache and structured details; follow with native audio and waveform ownership. | Language-scoped resources, grouped outputs and explicit SF2/DLS inputs. Categories must retain its export-selection meaning. |

Browser, image and media migration can be validated separately from advanced
scene export. Scene migration depends on each adapter preserving the renderer's
required materials and deformation. Character/dialogue migration still needs
common implementation as well as adapters. This avoids treating all three as
equivalent amounts of remaining work.

For BYOC, the shared route is **Windows admission → FFmpeg → registered
application decoder**, falling through only for supported failure categories.
The same native session/transport owns playback whichever decoder supplies the
samples. For BYOS, applications supply shader sources and backend-specific
passes to reusable compilation, frame and resource ownership. BMT's existing
advanced renderer remains the donor/reference; AWE's visual shell remains the
presentation reference. Neither extension means duplicating the common player
or GPU lifetime machinery in each application.

## Checkpoint reconciliation comes first — milestone 1

| Checkout | HEAD | Recorded / staged / working Shared pin | What must be preserved or reconciled |
| --- | --- | --- | --- |
| Shared canonical | `27cd6a24` | Not applicable | Seven pre-existing changed paths, including peer records, locks and a license-file deletion; outside this mapping change. |
| AWE main application | `6ada679` | All `527ee4ad` | Clean application checkpoint. Runtime `9e3bfc2a` builds portably; its pending tests/Windows refresh remain in WORKING-STATE. |
| Neversoft | `83b7ec3` | HEAD has no gitlink; index `cd274212`; directory `2d498be3` | 425 changed tracked entries, 241 untracked files, six staged entries. Preserve unfinished application work and staging; a pin-only commit would omit the implementation. |
| Bethesda main | `c94ac2f1` | No HEAD/index gitlink; directory `9e8aff2c` | 596 changed tracked entries, 647 untracked files, 17 staged entries. Its Shared directory also has three modified tests. Main is only partly synchronized with the peer checkout. |
| Bethesda peer | `3ea47b11` | All `9e8aff2c` | Clean `work/bmt-material-preparation-20260912` checkout; mailbox `abc0c6ac` is an ancestor. Use the peer's actual source for the BMT mapping below. |
| Oregon Trail (`OTWINRe`) | `c0a10ee` | HEAD/index `276b1643`; directory `2d498be3` | 46 changed tracked entries, 36 untracked files, no staged entries. Portable CLI/resource/MIDI implementation is partly outside HEAD. |

Counts use `git status --porcelain=v1 -uall`, including submodule entries, at the
snapshot time. They are not counts of authored methods or migration progress.
Do not reset, clean, blanket-stage, or overwrite these trees to align the pins.

Two concrete reconciliation findings affect the next steps:

- **Neversoft has reusable earlier work outside its current HEAD.** Local commit
  `282f430a2576d7bafeefb1bdce5122469caae3d6` contains shared video filter/gallery
  adoption and bounded STR poster/cache integration. Its Video XAML instantiates
  `BrowserFilterToolbar` and `ThumbnailGallery`; the inspected working tree does
  not. Reconcile that candidate before implementing equivalent behavior again.
  Its presence is not a passing acceptance result or permission to overwrite the
  current tree.
- **Bethesda's main checkout is not a complete copy of the peer implementation.**
  The original snapshot recorded differing views and two absent adapters. The
  October 1 refresh above supersedes that absence claim: both adapters now exist,
  and several views match. MainWindow and the model workflow still differ; the
  adopted `GpuCommandRecorder12.cs` still matches exactly. Preserve main's
  independent changes before producing the reviewable application checkpoint.

Each consumer adoption must record a complete application commit and exact Shared
gitlink, including dependencies, locks and notices. Use a compatible accepted
component set; do not assume a jump to canonical HEAD is safe. In particular,
the pending Granny numerical writer changes are outside AWE's usable scoped pin.
Independent browser/media adoption need not wait for those writer proofs.

## What can actually be reused

Paths below are relative to Shared `src/`. AWE is an integration example, not a
page template to copy into each application. Native content slots and application
data templates retain variable columns, properties and workflow options.

| Family and requirements | Existing implementation | Consumer boundary / remaining limitation |
| --- | --- | --- |
| Shell, contextual layouts, localization — M2 | WinUI `Shell/ApplicationShell`, `Controls/ExploreShell`, `Browsing/SourceToolbar`, `Layout/BrowserWorkspace`, `CollapsiblePanel`, `ResponsiveCommandPanel`, settings/localization and `Workflows/WindowWorkflowServices` | App registers persistent destinations and supplies branding/source policy. `BrowserWorkspace` owns layout, not sources/jobs. Width/collapse state is session-only; view-mode preference is separate. Inject services instead of copying AWE's application context or using singletons. |
| Source and preview lifetime — M2–3 | Core `Browsing/BrowserSession`, snapshots/leases; `IAssetSource`/`AssetReference`; preview/catalog scheduling and operation ownership | Adapt actual archives/resources/companions to the existing window session. Passing a path while dropping the snapshot is incomplete adoption. Keep source generations and archive/resource occurrences intact. |
| Browser, checks, thumbnails — M3, TB1–3 | WinUI `BrowserFilterToolbar`, `BrowserRowView`, `ThumbnailGallery`, table behavior; Core `BrowserFilterController`, `AssetCheckSelection`, `AssetSelection`, `ApplicationThumbnailCache`/`ThumbnailDiskCache` | Shared supplies real controls and controllers, not a universal resource/record tree. Preserve independent focus/check state, exclusions and mode-specific scrolling. Fixed-catalog checks do not establish late-discovered archive semantics. Default disk budget is 512 MiB per application. |
| Images — M3 | WinUI `Images/ImagePreviewControl`, shared image/thumbnail processing | App decodes pixels and declares available channels, mips, frames and palettes. Preserve container identity, cursor masks, swizzles, filter behavior and raw export semantics. |
| Audio/video/BYOC — M3, TB2/5 | WinUI `NativeMediaSession`, `NativeMediaPreview`, `WindowsFirstMediaInput`, `DecodedMediaStreamSource`; Media `DecodedMediaProviderChain`, `DecodedMediaSession`, FFmpeg provider | Windows first; on a structured unsupported-codec result, try registered FFmpeg then app codecs. Errors/cancellation are not universal fallthrough. App implements `IMediaDecoderProvider`/`IDecodedMediaDecoder`, supplies timestamped frames/PCM, track support and coordinated seeks. Shared owns native transport and clock. Decoder queues are bounded; native retained buffers and decoder scratch are separate memory costs. |
| Waveforms/posters — M3, TB2/3/5 | Shared waveform generator/cache, `NativeAudioWaveform`, native/decoded poster paths | Supply an independent bounded PCM cursor and exact content/companion/decoder recipe identity. Preparation must not delay playback. Unknown duration stays unknown; poster policy remains 10% capped at one second, otherwise first decodable frame. |
| Bounded encoded input and fingerprints — M3 | Media `IO/SourceFileRead`, `SourceReadFingerprint` and internal streamed text hashing | Reuse for readers that require complete encoded bytes or decoded text with exact fingerprints. Apps retain size limits and parser rules. Binary reads still return a full bounded byte array; text reads retain the decoded string but avoid a second full raw array. These helpers do not replace streaming media cursors. AWE ASE/Granny adoption is component evidence, not proof that every other format can use the same limits. |
| Native scenes/cameras/inspection/capture — M4, TB4 | Core `ModelDocument`, camera/inspection contracts; Direct3D12 `NativeScenePresenter`, `NativeScenePreview`, camera/animation/inspection controls, capture and thumbnail producers | Feed normalized scenes directly. Preserve all influences, hierarchy, animation, materials and metadata; admit actual renderer capabilities. AWE's success does not prove NMT/BMT material or deformation parity. Keep legacy capture/viewer paths until their replacements pass. |
| Programmable rendering — M4 | `WinUI.Direct3D12.Shaders`: `IShaderSourceProvider`, `ShaderCompiler`, pass/binding plans, pipeline ownership, descriptors, buffer blocks and `NativeFrameRecorder`; Core resource-residency/retirement primitives | BMT already donates and consumes parts of this infrastructure. Game shaders, world streaming and backend-specific passes remain adapters. The stock Shared scene renderer is not a substitute for every BMT engine path. |
| 2D maps and coordinated focus — M4 | Core `Maps/MapDocument`, `MapCoordinateSpace`, `MapFocus`; WinUI `MapPreviewControl`; Direct3D12 `NativeScenePresenter` with admitted scene `MapCoordinates` | App supplies layers, bounds, world/cell identity and units. The presenter owns the internal `NativeSceneMapCoordinator`; consumers do not instantiate it. Connect 2D/3D focus only with an explicit correspondence; preserve exact picking versus bounds fallback and stale-result rejection. |
| Properties/scripts/dialogue/characters — M5 | Core `StructuredDocument` and stable navigation/inspection identities; WinUI `StructuredDetailsView`, tables and `NativeDialoguePreview`; portrait framing/capture/cache | Schemas, decompilers, actor resolution and voice matching stay in apps. Shared dialogue preview currently owns audio/captions, not completed actor/facial/body synchronization. No complete shared actor/statistics/inventory pane is established by these building blocks. Eye landmarks alone do not establish poseable eyes. |
| Jobs/conversion/recovery — M3/5 | Core `IExecutableOperation`, registry, original/staged export, sequential/accounting/owned jobs; WinUI export/destination presentation; Shared model/image/media writers | GUI and CLI call the same handlers, while app adapters retain format options, grouped outputs, donor order and recovery algorithms. Preserve partial successes and per-item failures. Core stays free of application/UI/GPU types. |

Concrete AWE composition examples are `App/Tabs/AudioTab.xaml`, `ArchiveTab.cs`,
`App/Helpers/NativeModelPresenter.cs` and `WindowWorkflowContext.cs`. The first
two use Shared workspace/media ownership; `NativeModelPresenter` delegates to
Shared rather than owning a second renderer. The context is an app composition
example, not another shared session/router that consumers should duplicate.

## Neversoft: reuse presentation and ownership, adapt codecs and scenes

Source pointers below are under `NeversoftMultitool/src/NeversoftMultitool/`.
The live `2d498be3` pin has older media/image/shell components, but lacks current
`BrowserWorkspace`, the BYOC bridge, waveform, map and workflow-service additions.

| Existing application entry point | Transfer from Shared/AWE | Preserve / prove before removing local code |
| --- | --- | --- |
| `App/ExploreWorkspace.cs:352` acquires a lease, then calls path-based loaders; `App/Localization/LiveText.cs` still consults `MainWindow.Instance` | Persistent pane registration, injected services and retained source context | Shared Models/Levels discovery, archive/animation companions, late result rejection, live language and navigation retention. |
| Texture, Bitmap, Audio, Video, Mesh and Script tabs | Browser workspace, filters/list/gallery/checks, cache/metadata and existing shared image control | Per-format columns, hierarchical container members, PS2/PSP/GBA/GBC image rules and raw exports. Recover the historical Video gallery/poster candidate first. |
| `AudioConverterTab.xaml.cs:1295`, `VideoConverterTabPreviewController.cs`, `Core/Formats/Vid1/Vid1MediaSource.cs` | Complete `NativeMediaSession` ownership plus Windows-first/BYOC bridge, waveform/poster producers | VID1 first-frame readiness; STR A/V alignment; variable frame timing/palettes; audio banks/loops/cues; seek/replay/cancellation and disposal. Stock transport is already used, but local player/source orchestration remains. |
| `App/Controls/ModelViewerControl.xaml.cs`, `Assets/mesh-viewer.html`, `DdmNeutralSceneAdapter` | Direct normalized scenes → native presenter/camera/inspection/capture | Full rig companions/influences, surface animation, PSP GE materials/mips, skies, collision and existing GLB/Blender/PNG/GIF behavior. NMT does not yet reference the native Direct3D12 project. |
| `LevelsTab`, `ILevel2DSource`, GBC/GBA level sources | Shared map document/layers/inspection and qualified 2D↔3D focus | Art/collision layers, coordinates, rails/world metadata and image export. A raster-only map does not require a 3D destination. |
| Script tables, `OperationCoordinator`, converters and CLI | Structured documents and executable jobs/exporters | QB/TRG grammar/hash resolution, original commands/JSON/exit codes, including worldzone empty-directory/failure regression behavior. Existing thin shared table/export facades remain valid reuse. |

Ordered slices:

1. Reconcile source/staging/pin and recover useful existing candidates; establish
   the exact recursive build and CLI baseline.
2. Migrate source/workflow context, then browser/layout/image composition.
3. Migrate media ownership and VID1/STR codec adapters, then waveforms/posters.
4. Admit one real scene family natively, expanding through rigs/materials/levels;
   connect map focus, inspection and capture with rendered comparisons.
5. Finish domain/job convergence, remove superseded common implementations after
   parity, and complete the unchanged quality/platform/release gates.

## Bethesda: retain the robust backend while sharing its surrounding behavior

Source pointers below refer to the clean peer's `src/BethesdaMultitool/`, not an
assumption that main contains the same files.

| Existing application entry point | Actual reuse and next step | Preserve / prove |
| --- | --- | --- |
| `MainWindow.xaml`, `MainWindow.xaml.cs:105`, `ExploreTab.xaml.cs:192` | Shared shell/window services and one BrowserSession already exist. Extend injection to remaining singleton/picker callers. | Records, Dialogue, Actors, Reports, saves, load-order/source selection and explicit recovery navigation. |
| `AssetBrowserTab.xaml:213–320`, `AssetTreeSelection`, `AssetThumbnailLoader` | Shared collapse/filter/gallery/image/cache are already used. Finish workspace/tree/list/preview composition instead of porting those controls again. | Recursive checks/exclusions, duplicate archive names, resolution precedence, companions, preview independence and source retirement. |
| `AssetFlicPreview`, `FlicPreviewPreparation`, `AssetVideoPreview`, `DialogueAudioControl` | Audio/dialogue use Shared sessions; Arena/unclassified FLC/CEL has a BYOC path. Port remaining timer-driven movies onto the same decoder/session bridge and bounded preparation. | Actual codec/revision coverage for the planned classic games; absent versus unsupported audio; Windows codec fallback; palettes, A/V seek, source replacement and waveform lifetime. Existing whole-payload FLC/audio paths remain work. |
| Native scene/world controls; `GpuShaderCompiler12`, `GpuCommandRecorder12`, `GpuTerrainCellCache12` | Shared viewport, shader compiler, frame recorder and resource cache are real adoption. Add shared camera/inspection/map presentation around BMT backends. | Engine shaders/HDR, terrain/water, streaming, collision, animation, hidden/occluded hits, cycling/history, drag suppression, highlights and source navigation. Generic scene admission must not silently simplify them. |
| `BethesdaModelWorkflow`, `BethesdaModelRegistration` | Shared info/dump/package/convert operations already handle registered NIF, Starfield mesh, XnGine3D, Redguard3DC and Shadowkey adapters. | Complete missing SpeedTree/PSP and other declared paths with actual geometry/material fixtures; preserve Granny. Remaining specialized/legacy writers require parity before removal. |
| `WorldMapControl`, `WorldView3DControl`, `Level2dMap` | Adapt layers, coordinate domains and inspection targets into shared map/focus presentation. | Both map renderers' actual behavior, world/cell units, exact-versus-bounds hits and stale-source rejection. |
| Record panels, actor browser, `DialogueAudioControl`, `DialogueViewsControl` | Use structured documents, character labels, native portrait capture/cache and shared dialogue transport; extract remaining common domain presentation. | BMT resolves authored/inherited/leveled/runtime/preview equipment and repeatable seeds. Finish the single-clock face/body integration, FUZ/lip adapters and source-aware sidecars; audio playback alone does not close M5. |
| `AssetExportService`, Repacker/DDX/DMP/carving panes | Reuse job/output/progress/result implementation; keep independent operation inputs and handlers. | Ordered donors, reconstruction settings, relative paths, provenance, partial successes and explicit opening of recovery results. |

Ordered slices: (1) reconcile the main review surface with peer ownership;
(2) finish common browser/media composition; (3) continue native donor/backend
integration with shared camera/inspection/maps; (4) actors, portraits and
synchronized dialogue; (5) remaining operations, duplicate removal and rollout.
The existing actor resolver should supply portrait appearance, equipment and seed.
Characters face right with supported eyes toward the viewer; props use the
lower-left isometric front. An unverified eye rig retains authored gaze.

## Oregon Trail: use the applicable subset

Repository directory is `OTWINRe`; solution is `OregonTrailViewer.slnx`. Source
pointers are under `src/OregonTrailViewer/`.

| Existing application entry point | Transfer from Shared/AWE | Preserve / prove |
| --- | --- | --- |
| `MainWindow.xaml`, `Core/Browsing/ExploreWorkspace`, `OregonAssetSource` | Shell/theme/localization and BrowserSession already exist. Adopt injected workflow services and workspace slots around that owner. | Data/Assets only; text branding; source/check retention, native resize/focus and shutdown. |
| `BatchConverterPage.xaml`, `ScanCheckSelection` | Keep the Shared recursive-check adapter; add shared visibility filters/search, list/gallery modes, thumbnails/cache and row presentation. | **Categories changes export checks.** Preserve it as a selection action, distinct from visibility filtering. Keep resource language and named/numeric identities, exclusions and stale-node rejection. |
| `ImagePreviewDecoder`, existing `ImagePreviewControl`, strings/text/JSON details | Retain decoder adapters; use structured/table/text presentation for resource metadata. | Palettes, cursor masks/hotspots, strips/groups, original text/IDs and applicable frame behavior. No invented script grammar. |
| Local WAVE `MediaPlayer` ownership and `MidiPlaybackSession` | Shared native media owner, prepared inputs, independent waveform cursor and native clock. Keep the explicit MCI adapter until an equivalent banked PCM path passes. | Embedded-resource disposal, bounded reads, pause/seek/navigation stop/reset, language retention and truthful unsupported-volume capabilities. |
| `PeResources`, `AssetCatalog`, `LanguageResourceContainer`, `ViewerCli`, `BatchConverter` | Preserve managed resource/CLI work; move common conversion/output orchestration into Shared executable jobs. Use bounded source preparation where applicable. | Managed PE/NE parsing, language-scoped companions, grouped resource output, relative paths, command/JSON compatibility and exit codes 0/1/2/130. |
| `MidiToWavConverter` and conversion options | Reuse existing bounded 4096-frame SF2/DLS conversion; expose the bank choice beside the GUI workflow. | CLI already supports explicit banks; the GUI currently constructs options without a bank selector. Preserve Windows default-bank behavior, portable explicit-bank requirements, cancellation and output limits. |

Ordered slices: (1) checkpoint portable/source work and the actual pin;
(2) context/layout plus browser modes/search without changing Categories;
(3) native media ownership/waveforms and contextual bank input;
(4) resource/text presentation and shared jobs; (5) consumer/platform/quality gates.
OTV needs no Maps, 3D, actor, video or script-semantic pane for unsupported content.
Its current project declares Windows/Linux runtime identifiers; check prior
applicable macOS support before making a platform completion claim.

## Acceptance attached to every adoption slice — milestone 6 / TB6

- **Source/package:** complete application commit, exact gitlink, corresponding
  dependencies/locks/notices; recursive restore/build/publish from that checkpoint.
  Preserve .NET 10, Shared's 19041 Windows target/minimum and AWE's higher target.
- **Behavior:** actual consumer controls and handlers, stable automation IDs,
  localization/keyboard/resizing, retained selections and session-only panels.
  Mode preference remains persistent. Leaving media stops/reset playback;
  language changes retain it; hiding only the browser/inspector does not stop the
  central preview.
- **Ownership:** source replacement, archive/resource occurrences, companions,
  cancellation, shutdown, bounded cache/buffers and partial export failure.
- **Fidelity:** affected real fixtures and rendered comparisons; correct geometry,
  material/animation, inspection, portrait and dialogue behavior. Keep unsupported
  capabilities explicit and old assets until replacement parity passes.
- **Compatibility/quality:** existing CLI commands/options/defaults/JSON/exit codes,
  source-hashed reviews and graphs, required analyzers, measured bottlenecks and
  ownership/license obligations. Apply 0BSD only where ownership permits it.
  Windows GUI publishes, Linux published CLI checks and applicable macOS checks
  remain separate from this source map. Public publication is a separate action.

The complete route lists remain in [NMT](routes-nmt.md), [BMT](routes-bmt.md) and
[OTV](routes-otv.md); their September 14 checkpoint claims are historical.
Maintain requirement states in [program.md](../program.md), consumer increments in
[application workflows](../application-migration-workflows.md), and immediate
active work in [WORKING-STATE](../../WORKING-STATE.md). This map supplies current
reuse decisions and adoption order without closing any missing acceptance gate.
