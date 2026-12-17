# NMT architecture route inventory

Source: `c19f092306ba0df29f63f4cca182c3a81a8863ab`; Shared gitlink `b089516208ea8e40c8d383f2c6929d5e592ecac0`. The consumer stayed clean. This source-only survey ran no build, test, CLI or GUI and changed no application files. It completes NMT's registration census, not the all-four contract/layout or runtime acceptance gate.

The [machine-readable catalog](routes-nmt.json) contains every registered command, argument, option spelling/default, native-type navigation reference, GUI action/control binding, ownership mapping and 177 original-byte source hashes. Consumer source paths are relative to NMT; evidence paths explicitly refer to Shared.

## Reconciled coverage

| Surface | Count | Registration basis |
|---|---:|---|
| Root CLI commands | 97 | `Program.CliCommandFactories` |
| Registered child commands | 2 | `qbkey cross-ref`, `qbkey import` |
| Named command / action nodes | 99 / 98 | `qbkey` is a handler-less group |
| Existing unregistered factories | 3 | `ps2geom`, `ps2scene`, `xbxscene` |
| Option / argument occurrences | 443 / 103 | Actual Add/foreach/helper registrations; root options separate |
| Option token occurrences / explicit command aliases | 593 / 0 | Constructor spellings, not deduplicated tokens |
| Functional GUI surfaces | 12 | Seven Explore leaves, three tools, Settings, dependency drawer |
| Sidebar nodes including containers | 13 | Explore/Data/Maps/Assets, five asset kinds, three tools, Settings |
| Declarative surfaces / event bindings / controls | 12 / 140 / 241 | All non-style app XAML, including model viewer child |
| Source toolbar commands | 4 | Folder, archive, refresh, dependency tools |
| Native archive families | 19 | Factory branches; not a runtime pass count |

Every discovered `Command` factory has a registered or dormant disposition. Every registered option is preserved, including diagnostic probes, GS dumps, PSX traces/surveys, VID frame output and native clip/state/time choices. Ten case-sensitive restored GBC audio-program JSON operations are listed separately from CLI subcommands. Inline dialogs, archive-rig pickers, scan summaries and dropdown controls remain subordinate actions rather than invented navigation destinations.

## GUI workflows and shared boundaries

| Destination | Current layout and workflow | Shared family / app boundary |
|---|---|---|
| Explore/Data | File and native node tables with text/detail output; single-script handler and QB/TRG exports. | Shared: ExploreShell Data destination; FileTableBehavior forwarding facade. QB/TRG grammars, native node/record identity, structured schemas and decompile/raw metadata remain native. |
| Explore/Maps | File list, image/3D preview, view/layer/panel selection, objects/collision, time of day, GLB/Blend and camera PNG output; Go to Models. | Shared: ExploreShell Maps destination; ImagePreviewControl for image-based levels; FileTableBehavior facade. Native placement, draw order, coordinate domains, tile/sprite banks, collision, terrain/rails and ROM ownership remain in adapters; preserve 2D versus 3D capabilities. |
| Explore/Assets/Textures | Expandable texture container/child table, source/mip options, image preview and selected extraction. | Shared: ImagePreviewControl; FileTableBehavior forwarding facade; NaturalStringComparer forwarding facade. Native texture/bitmap readers own palettes, source mips, raw dimensions, container/child identities and companions; adapters supply original pixels and metadata. |
| Explore/Assets/Bitmaps | Bitmap list, image preview, manual/automatic width and PNG conversion. | Shared: ImagePreviewControl; FileTableBehavior forwarding facade; NaturalStringComparer forwarding facade. Native texture/bitmap readers own palettes, source mips, raw dimensions, container/child identities and companions; adapters supply original pixels and metadata. |
| Explore/Assets/Models | File/animation/metadata panels, model viewer, explicit rig/skeleton file/archive companions, animation folders/archives, surface animation, clip/one-shot selection, wireframe, GLB/Blend/PNG/GIF output. | Shared: Core.Models + SceneGltfBuilder through supported DdmNeutralSceneAdapter; Media.Models.GltfExporter final serialization for legacy normalized exports; FileTableBehavior facade. MeshModelParser/ModelDocument/ModelExportService and game adapters retain hierarchy, exact meshes, skins, bind poses, materials, collision, extensions and texture/rig companions. Unsupported neutral capabilities keep the native path. |
| Explore/Assets/Audio | Expandable bank/member list, native playback transport and selected conversion. | Shared: NativeMediaPreview stock native transport in AudioConverterTab; MediaProcessRunner through AudioProcessRunner; FileTableBehavior facade. AudioFileConverter and native bank readers own exact members, rate/channels/loops/events and paired ROM assets. MIDI retains explicit instrument bank/backend; diagnostic driver events are not decoded audio. |
| Explore/Assets/Video | Shared filter/gallery/list, original row template, realized posters/cache, zoom, native preview and checked source-identity conversion. | Shared: BrowserFilterToolbar; ThumbnailGallery with app row/header templates; BrowserFilterController. VideoConverterTabPreviewController/VideoConversionOperation and VID1/STR adapters retain codecs, clocks/seeks, occurrences, source lifetime, poster option snapshots and native naming. FFmpeg remains an explicit external capability. |
| Tools/Archives | Independent archive picker/file list/output picker and extract/cancel job. | Shared: ExploreArchiveSource implements IAssetSource; BrowserSession leases; shared IO in FileArchiveFileSystem. ArchiveFileSystem/native readers own detection, occurrences, decompression, nesting and companions. ExploreArchiveEntryIndex bridges exact legacy entry objects. The standalone Archives tool keeps its own input. |
| Tools/Unpack | Independent game-folder picker, in-place recursive unpack options/progress/cancel. | Shared: ApplicationShell tool destination; native unpack operation remains app-owned. RecursiveUnpacker owns recursive detection, archive/DDX conversion, in-place output and companion handling. |
| Tools/HashReviewer | Build/candidate roots, image candidates, filter/paging, previous/next/skip, manual/candidate accept and mapping export. | Shared: ImagePreviewControl from HashReviewerTab code; FileTableBehavior facade where enabled. QBKey algorithms, candidate evidence, manual accept/skip, paging, builds/candidate roots and imported names remain app-owned. |
| Settings | Shared theme/language controls and hint to dependency tools. | Shared: ApplicationShell; ExploreShell; SourceToolbar. ExploreWorkspace registers retained native controls, native archive recognition and scans; dependency paths and game settings stay with NMT. Source replacement belongs to the workspace, not each shared visual control. |
| Explore/DependencyTools | Contextual MainWindow drawer: Blender choose/auto-detect; SoundFont choose/clear; FluidSynth choose/clear. | Shared: ApplicationShell; ExploreShell; SourceToolbar. ExploreWorkspace registers retained native controls, native archive recognition and scans; dependency paths and game settings stay with NMT. Source replacement belongs to the workspace, not each shared visual control. |

`App/MainWindow.xaml` and `App/ExploreWorkspace.cs` instantiate shared shell/source/preferences controls and reparent seven retained `ExploreView` contents. Video receives a full `BrowserSnapshot`; six other loaders retain legacy path signatures with a lease during scan. Models and Levels share `MeshTabScanSession` and `App/Controls/ModelViewerControl.xaml`, an app-owned WebView2/three.js viewer. Neither mounts Shared `NativeSceneView`.

`App/Helpers/FileTableBehavior.cs` forwards existing XAML declarations to Shared table behavior. `IListEntry` extends the shared grouped-row contract and `NaturalStringComparer` delegates comparison. These are thin compatibility adapters, not three duplicated implementations. App-authored columns, rows, native grouping, selection/export loops and preview controllers remain distinct migration work.

Video already mounts `BrowserFilterToolbar`, `ThumbnailGallery`, filter/settings/thumbnail services and the window-owned `ApplicationThumbnailCache`. `VideoConverterTabConversionController` and the `sfd` CLI execute the same `video.convert.batch` registry/`SequentialOperation`, with NMT `VideoConversionOperation` retaining native routing. Audio mounts shared native transport but still owns `MediaPlayer`, temporary WAV preparation and lifetime; no shared audio waveform or session adoption is asserted.

Native VID1/STR codec sources must continue feeding stock `MediaPlayerElement`/transport through media-source adapters. Shared lifecycle work must retain native clock/seek semantics. Optional panel collapse is **current-session-only**, retained across navigation and reset on restart; it is separate from persisted List/Thumbnail mode and native container expansion.

## Complete CLI family mapping

Exact option spellings, descriptions, aliases, authored defaults and source locations are in JSON. Families are proposed ownership groupings, not command renames or merged native schemas. Their shared-control lists describe corresponding GUI/native paths, not direct CLI instantiation. Unique native type-name references are navigation aids; ambiguous names are explicitly unresolved.

| Desired family | Registered commands | Original requirements | TB IDs for corresponding browser/preview |
|---|---|---|---|
| image | `psx`, `rle`, `pvr`, `image`, `j2me-images`, `zodiac-fonts`, `gbc-bitmaps`, `gbc-sprites`, `gbc-generic-sprites`, `gbc-text`, `p8-sprites`, `ngctex`, `n64tex`, `ps2tex`, `xbxtex`, `fnt`, `gba-image`, `nds-texture` | M1.3, M1.4, M2.2, M2.3, M3.2, M3.5 | TB1, TB2, TB3, TB6 |
| models | `zodiac-model`, `mascot-model`, `ddm`, `mesh`, `psx-mesh`, `rwdff`, `rwbsp`, `col`, `gba-dhj-model`, `nds-mesh` | M2.1, M2.3, M3.2, M3.5 | TB1, TB2, TB3, TB4, TB6 |
| animation | `zodiac-animation`, `zodiac-pedestrians`, `gbc-sprite-animation`, `thug-sprites`, `thps4-j2me-sprites`, `thug-gamemidlet`, `pg-body`, `pg-pose-render`, `pg-animation`, `p8-poses`, `p8-pose-render`, `p8-animation`, `thaw-animation`, `dhj-animation`, `psx-anim-export`, `ska`, `thps2x-anim` | M2.1, M2.2, M2.3, M3.5 | TB2, TB4, TB6 |
| maps | `zodiac-scene`, `zodiac-actor-scene`, `gbc-levels`, `gbc-map-copies`, `thug-scene`, `thps4-j2me-scene`, `thug-gamemidlet-scene`, `p8-scene`, `pg-scene`, `thaw-scene`, `dhj-scene`, `ngage-scene`, `gba-level`, `gba-dhj-level` | M1.1, M1.3, M2.1, M2.2, M2.3, M3.5 | TB1, TB2, TB3, TB6 |
| audio | `n64-audio-decode`, `audio`, `midi-render`, `smaf-render`, `gba-audio`, `gba-music` | M1.3, M1.4, M2.2, M2.3, M3.2, M3.5 | TB1, TB2, TB3, TB5, TB6 |
| video | `sfd`, `vid`, `str` | M1.3, M1.4, M2.2, M2.3, M3.2, M3.5, M4.1 | TB1, TB2, TB3, TB6 |
| archives | `archive`, `zodiac-lvc` | M1.1, M1.2, M1.3, M1.4, M2.3, M3.5 | TB1, TB2, TB3, TB6 |
| unpack | `unpack` | M1.2, M2.3, M3.5 | TB6 |
| data | `cas`, `wgt`, `trg`, `qb` | M1.1, M1.3, M2.3, M3.5 | TB1, TB6 |
| hash | `qbkey`, `qbkey cross-ref`, `qbkey import` | M1.2, M2.3, M3.5, M4.1 | TB6 |
| diagnostic | `zodiac-native`, `gbc-sprite-oam`, `gbc-audio-events`, `gbc-audio-program`, `gbc-audio-streams`, `gbc-collision`, `gbc-terrain`, `thaw-graph`, `n64-audio-inspect`, `n64-audio-fx-inspect`, `n64-audio-runtime-inspect`, `n64-sfx-inspect`, `psx-mesh-dump`, `psxanim`, `psx-anim-trace`, `psx-anim-survey`, `ngccol`, `gba-level-entities` | M2.3, M3.5, M6.7 | TB6 |
| raster | `glb-render`, `glb-gif`, `gsdump` | M2.1, M2.2, M3.5 | TB2, TB3, TB4, TB6 |

Windows no-argument startup remains GUI. `Program.IsCliMode` checks all arguments for a canonical root command or `--no-gui` / `-n`; portable builds always run CLI. Thus `--no-gui --help` is the explicit Windows CLI-help route: standalone `--help` is not itself a routing token. Library-provided help/version/error behavior is distinct from authored commands and was not executed for this survey.

`ps2geom`, `ps2scene` and `xbxscene` have factories but no public registration. They retain explicit records for a future compatibility decision. N64 cue/rate inspection, restored GBC OAM/audio state and PSX animation traces preserve bounded native inputs and report schemas; untimed events must not become invented playback. The complete family profiles in JSON distinguish actual shared behavior from proposed shared families and specify native adapter ownership.

## Acceptance and remaining gate work

| Evidence | Source scope | Established behavior | Limit |
|---|---|---|---|
| [Current startup receipt](../validation/gui-startup-20260914.json) | NMT `c19f0923`, Shared `b0895162` | Locked Release GUI build; native startup, visible Settings theme/language controls and normal exit | No source loaded; no per-route media/export acceptance |
| [Portable poster receipt](../validation/archive-posters-portable-20260914.json) | Earlier NMT `f4e4b830` / Shared `d507` | Recorded 616 pass / 57 skip / 0 fail suite and scoped poster/process parity | Historical source, not all CLI commands or current binaries |
| [Published acceptance](../windows-publish-nmt-bmt.md) | Earlier pinned-package snapshot | Bounded source/navigation/settings and selected CLI/GLB parity | Historical payload/fixtures |
| [Archive breadth](../explore-breadth.md) | Historical source/fixtures | Family census and actual catalog observations | Reader registration is not current fixture or GUI coverage |

Unexecuted current routes are **unknown**, not passed. Declared platform capability does not establish native renderer, FFmpeg, Blender or FluidSynth behavior on every host. Receipt/source hashes identify the evidence without copying payloads.

The four-app gate must approve source/occurrence/selection/job lifetime; browser/detail/map/scene/media layouts; native-codec sources; declarative adapter options; and route-specific acceptance fixtures. Further migration must preserve specialized diagnostics, original output identities, companions, animations and unsupported reports. Matching source hashes bind this review: registration/adapter/shared-pin changes require updating the affected records and later acceptance evidence.

The five reader tiers remain contract → media category → format → game-specific adapter → cross-game dispatch (M2.3); this survey does not claim layering acceptance.

The complete six-milestone program and original IDs in [program.md](../program.md) remain intact, including TB1–TB6, platform/publication gates and quality/provenance work. NMT scope does not replace Bethesda actor/inventory/dialogue/TRI/EGM/repacker requirements or AWT/OTV obligations. The order remains **all four architecture reviews and common contract/layout decisions → AWT → NMT → BMT → OTV**, with one active consumer at a time.
