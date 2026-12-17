# Bethesda Multitool route and adapter inventory

Source `9f08c55d2631803a5e39f691e0ad71dc93c250cc` with Shared `2d498be3aac356795a983f34088bfddfd93686f8`; application checkout was `clean`. This is the architecture gate inventory, not a new migration or runtime acceptance pass. The full static manifest, inherited mappings and raw source hashes are in [routes-bmt.json](routes-bmt.json).

September 20 continuation delta: BMT `d5cde669` resolves `G-PEX`. Thirteen parser/host-selection cases pass, and the published Windows executable runs bare `pex inspect --help` through the CLI with exit code 0. The historical inventory below and its source hashes remain unchanged. Model Tools responsive layout is implemented and builds, but actual resize/splitter/localization acceptance remains pending because the native computer-use pipe is unavailable. See [the BMT continuation receipt](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/validation/material-resume-20260920.md).

December 2 delta: BMT `3ac385535` replaces the three map selector sites (`WorldPanelSettingsItem`, `WorldPanelInspectionItem`, `WorldPanelExportItem` in `SingleFileTab.xaml`) with an icon rail (`App/Tabs/SingleFile/WorldPanelRail.xaml#SettingsToggle`, `#InspectionToggle`, `#ExportToggle`), and the Export section with a list of export types that slide in (`WorldExportNavigator.xaml#MapImagePngButton`, `#RenderPngButton`, `#CellTerrainGlbButton`, each panel with `#LivePreviewCheckBox`). The GLB type writes through `CellTerrainGlbExport`, which `world cell --export-glb` also uses. The inventory below, its counts and hashes describe `9f08c55d2` and are regenerated at S2.

The existing [program](../program.md), [thumbnail additions](../browser-thumbnail-waveform-scope.md) and [serial application migration](../serial-application-migration.md) remain in force. Every route inherits the common compatibility, localization, quality and platform requirements in the JSON; the table adds domain requirements.

## Coverage

174 registered CLI nodes including the root, 148 action-bearing nodes, 32 top-level commands and 7 additional alias spellings. All 153 source Subcommands.Add sites resolve to 173 expanded edges; the archive subtree is instantiated three times. 151 command factories were inspected, 146 reached. No registered route is unresolved.

31 explicit GUI selector sites plus 22 composed workflows map to 53 GUI route records; 197 Click/Invoked binding sites are separately indexed. Two auxiliary native executables retain their option and scenario inventories. The JSON hashes 277 source files. Generated records and dynamic context-menu items inherit their generating binding; this is not a census of runtime data.

## Shared boundaries

| Family | Current shared implementation | Application ownership and target | Added requirement IDs |
|---|---|---|---|
| shell | ApplicationShell; WindowChrome; ExploreShell; SourceToolbar; shared settings/localization | Shell/contextual panels/localization; Window retains views; Explore owns BrowserSession/source gate; recovery owns independent inputs. Remove singleton dependencies during extraction. | M1.1, M1.2, M1.4, M4.1, M4.2 |
| assets | BrowserSession/BrowserLease; NativeMediaSession; PresentationActivity | Browser/tree/table/gallery and asset jobs; VFS source owns native session; previews/exports lease snapshots; latest-only callbacks reject stale results; checks and focus stay independent. | M1.1, M1.3, M1.4, M2.2, M2.5, M3.5, TB1, TB2, TB3, TB5, TB6 |
| records |  | Record/property/tree/hex/reference presentation; Analysis session owns records/indexes/history and drained tasks; load-order inputs and typed record/offset navigation stay adapter-owned. | M1.1, M1.4, M3.5, M4.2 |
| saves |  | Save adapter plus record/property/report presentation; Save container and decoded state belong to analysis/command. SaveFile exposes Summary/Records/World/Reports, not actor/dialogue panes. | M1.1, M3.5, M2.6 |
| maps |  | Map/layer/focus documents; native 2D/3D inspection; BMT owns WorldViewData/placements/terrain/GPU; retained 2D/3D surfaces transfer focus. Classic raster layers are a separate source adapter. | M1.1, M1.4, M2.1, M3.5, M6.3 |
| models | NativeViewport graphics/surface leases | SceneDocument; native viewport/camera/animation; exporters; Shared owns surface/lease; BMT owns renderer/session/camera/animation/capture. Model tool has independent folder/archive/texture inputs. NifNeutralSceneAdapter is a limited application-owned adapter into shared scene/export contracts. | M2.1, M2.4, M3.5, TB4, TB6 |
| actors | NativeViewport through application-owned BethesdaSceneViewerControl | Character/appearance documents; panels and cached portraits; BMT resolves face/equipment/level/seed; captured inspection and rendered equipment update together. Classic actor list/stats remain separate. | M4.3, M5.1, M2.1, TB1, TB2, TB3, TB4, TB6 |
| dialogue | NativeMediaPreview; NativeMediaSession; BrowserLease | Dialogue documents and synchronized playback; BMT resolves original plugin/INFO/response/voice/provenance and retains/drains source work; shared audio transport does not integrate actor/lip/body playback. | M4.4, M4.5, M5.1, M5.2, M1.4, TB5 |
| sidecars |  | Native diagram/layout presentation; Folder/ZIP XML ownership separate from records; source reset invalidates loads. | M5.3, M4.2 |
| audio | NativeMediaSession; NativeMediaPreview | IAudioSource; streaming media; native transport/waveform; Snapshot/prepared input outlives playback; codecs/companions remain BMT adapters. Waveform needs independent matching decoder. | M2.2, M3.5, TB2, TB3, TB5, TB6 |
| video |  | Timestamped media sources; custom codecs; native media bridge; Whole compressed payload; FLC/VID materialize frames, Bink/Smacker/MVE replay. GUI timer/bitmap owns frame-only playback. | M2.2, M3.5, TB1, TB2, TB3, TB6 |
| scripts |  | Script/text/hex/diagnostic presentation; BMT keeps PEX/embedded grammar, decompilation and references; invocation owns input/output. | M3.5, M4.2, M2.3 |
| archives |  | Asset sources; browse/table/jobs; archive helpers; Independent archive input/checks/extract job; BSA/BA2 reader semantics remain adapter-owned. | M1.2, M1.3, M2.6, M3.5, TB1, TB2, TB3, TB6 |
| textures |  | Image viewer; conversion jobs; Standalone converter owns input/output/options; checked Explore conversion leases browser source. | M2.2, M2.5, M2.6, M3.5, TB1, TB2, TB3 |
| repack |  | Independent contextual recovery jobs; Repacker owns source/destination/categories/archives/PC donor/cancellation independently of Explore. | M1.2, M2.6, M3.5 |
| dmp-recovery |  | Donor/options/events/result jobs; Job captures ordered secondary folders, PC data, DMP, dialogue CSVs, packing choices, output and bounded event channel. | M1.2, M2.6, M3.5 |
| carving |  | Hex/table/batch analysis and extraction; Recovery SingleFile/Batch own inputs/type filters/settings/tasks; Explore replacement must not mutate jobs. | M1.2, M2.6, M3.5 |
| reports |  | Searchable report/diagnostic documents; Captured analysis/command inputs and output paths own reports; historical reports are not current acceptance. | M0.3, M3.5, M6.1, M6.2, M6.6 |
| diagnostics |  | DevTools/diagnostics/native resource inspection; Queries/build hooks own their inputs/output/platform prerequisites; resource UI borrows process registry. | M0.3, M3.5, M6.1, M6.2, M6.3, M6.6 |

Each family in the JSON includes representative adapters, implementation/adoption/acceptance states, concrete gaps and acceptance criteria. A shared host or contract does not complete extraction of its retained local controller.

## GUI routes

| Registration or composed workflow | Family | Availability |
|---|---|---|
| `App/MainWindow.xaml#BsaExtractor` | archives | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/MainWindow.xaml#NifConverter` | models | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/MainWindow.xaml#RecoveryFile` | carving | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/MainWindow.xaml#Repacker` | repack | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/MainWindow.xaml#DdxConverter` | textures | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/MainWindow.xaml#DmpToEsmConverter` | dmp-recovery | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/MainWindow.xaml#BatchMode` | carving | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/MainWindow.xaml#Diagnostics` | diagnostics | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/AssetBrowser/AssetBrowserTab.xaml#BrowserDataPane` | assets | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/AssetBrowser/AssetBrowserTab.xaml#BrowserMapPane` | maps | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/AssetBrowser/AssetBrowserTab.xaml#BrowserAssetsPane` | assets | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/NifConverterTab.xaml#NifBatchConvertTab` | models | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/NifConverterTab.xaml#NifViewerTab` | models | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/NifConverterTab.xaml#Info` | models | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/NifConverterTab.xaml#Animation` | models | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#RawViewTab` | carving | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#DataBrowserTab` | records | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#DialogueViewerTab` | dialogue | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#WorldMapTab` | maps | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#WorldPanelSettingsItem` | maps | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#WorldPanelInspectionItem` | maps | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#WorldPanelExportItem` | maps | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#NpcBrowserTab` | actors | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#NpcNpcListTab` | actors | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#NpcCreatureListTab` | actors | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#ActorDetails_Display` | actors | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#ActorDetails_Statistics` | actors | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#ActorDetails_Inventory` | actors | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#ReportsTab` | reports | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#SummaryTab` | records | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `App/Tabs/SingleFile/SingleFileTab.xaml#CoverageTab` | carving | Explicit selector site; input policy and host may hide retained compatibility panes. |
| `Explore/Data` | records | Shared sidebar; rich data subpanes follow input policy. |
| `Explore/Maps` | maps | Plugin/save world uses SingleFile; classic/no-record Maps uses AssetsBrowser.ShowWorkspaceMaps. |
| `Explore/Assets` | assets | Retained host opens without records. |
| `Settings/theme-language` | shell | Implicit shared-shell Settings destination. |
| `Help/keyboard-shortcuts` | shell | F1 and trailing help button. |
| `Explore/navigation-history` | records | Rich record/world/dialogue back/forward state. |
| `Explore/source-picker-reload-cancel` | shell | File/folder/record candidate choices; source generation/leases. |
| `Explore/load-order` | records | Native ordered source/options dialog; same-source reload can retain order. |
| `Explore/save-inspection` | saves | Summary/Records/World/Reports; not Actors/Dialogue. |
| `Explore/classic-actors` | actors | Classic list/stat adapters. |
| `Explore/dialogue-audio` | dialogue | Expandable original identity/match/native playback. |
| `Explore/dialogue-lip` | dialogue | LIP inspection; immersive playback incomplete. |
| `Explore/dialogue-sidecars` | sidecars | Folder/ZIP XML native diagram and stale links. |
| `Explore/world-2d-3d` | maps | 2D Map / 3D View focus continuity. |
| `Explore/classic-map-layers` | maps | ILevel2DSource raster/layer presentation. |
| `Explore/assets-images-models-audio-video` | assets | Native audio and legacy timer/frame video have different boundaries. |
| `Explore/assets-extract-DDX` | assets | Checked original/DDX export retains source and relative paths. |
| `Models/native-capture-software-sprites` | models | Native viewport capture and software front/isometric/side/trimetric views are distinct. |
| `Models/external-KF-animation` | models | Native load/clip/play/seek. |
| `Actors/level-seed-equipment` | actors | Authored/generated inventory and rendered equipment update together. |
| `World/contextual-options-inspection-export` | maps | Contextual pane collapse/splitters; renderer-specific settings. |
| `Dependencies/availability-dialog` | diagnostics | Workflow dependency reporting, not global settings. |

Records, Dialogue, Actors, Reports, raw/recovery summaries, save-specific policy, load-order controls and both world renderers retain separate mappings. RecoveryFile is a separate SingleFile instance; archive extraction, repacking, DDX conversion, ordered-donor DMP reconstruction and batch carving retain their own sources and jobs.

## CLI registration tree

The JSON preserves each route, registered option and argument token group, factory chain and registration location. Source hashes bind defaults and handler bodies, which this inventory does not duplicate. Action-bearing parents are marked in JSON; group headings below do not imply an action.

- `<root>`: positional/default analysis workflow.
- `search`: `search`, `search text`, `search hex`.
- `stats`: `stats`.
- `list`: `list`.
- `show`: `show`.
- `diff`: `diff`.
- `convert-nif`: `convert-nif`.
- `convert-ddx`: `convert-ddx`.
- `esm`: `esm`, `esm packages`, `esm npcs`, `esm actor-details`, `esm reports`, `esm stats`, `esm coverage`, `esm coverage compare`, `esm diagnose-scripts`, `esm audit-gameplay`, `esm dump`, `esm trace`, `esm convert`, `esm semdiff`, `esm diff`, `esm cell`, `esm cell objects`, `esm cell npc-trace`.
- `archive`: `archive`, `archive list`, `archive extract`, `archive convert`, `archive info`, `archive validate`, `archive compare`, `archive find`, `archive inspect`, `archive rawdump`, `archive file-compare`.
- `bsa`: `bsa`, `bsa list`, `bsa extract`, `bsa convert`, `bsa info`, `bsa validate`, `bsa compare`, `bsa find`, `bsa inspect`, `bsa rawdump`, `bsa file-compare`.
- `ba2`: `ba2`, `ba2 list`, `ba2 extract`, `ba2 convert`, `ba2 info`, `ba2 validate`, `ba2 compare`, `ba2 find`, `ba2 inspect`, `ba2 rawdump`, `ba2 file-compare`.
- `btd`: `btd`, `btd info`, `btd heightmap`.
- `dialogue`: `dialogue`, `dialogue stats`, `dialogue tree`, `dialogue topic`, `dialogue npc`, `dialogue player-lines`, `dialogue provenance`, `dialogue views`, `dialogue audio`.
- `assets`: `assets`, `assets list`, `assets export`.
- `papyrus`: `papyrus`, `papyrus list`, `papyrus inspect`, `papyrus decompile`, `papyrus disassemble`, `papyrus extract`, `papyrus validate`.
- `world`: `world`, `world markers`, `world cell`, `world persistent`, `world heightmap`.
- `repack`: `repack`.
- `rtti`: `rtti`.
- `save`: `save`, `save info`, `save changes`, `save player`, `save batch`, `save hexdump`, `save stats`, `save decode`, `save stfs-info`, `save reports`.
- `dmp`: `dmp`, `dmp modules`, `dmp npcs`, `dmp regions`, `dmp va2offset`, `dmp hexdump`, `dmp analyze`, `dmp cell-reports`, `dmp cell-inventory`, `dmp build-cell-authority`, `dmp formtype-census`, `dmp game-time`, `dmp leveled-spawn-census`, `dmp actor-ledger`, `dmp gap-inventory`, `dmp recovery-probe`, `dmp xclc-audit`, `dmp buffers`, `dmp coverage`, `dmp probe-shifts`, `dmp compare`, `dmp rtti`, `dmp animations`, `dmp weapon-sound-layout`, `dmp struct-layout`, `dmp to-esm`, `dmp candidate-overlay`.
- `render`: `render`, `render npc`.
- `sprite`: `sprite`, `sprite render`, `sprite info`.
- `classic`: `classic`, `classic text`, `classic map`, `classic map info`, `classic map export`, `classic mesh`, `classic mesh info`, `classic mesh export`, `classic block`, `classic block info`, `classic block export`, `classic dungeon`, `classic dungeon info`, `classic dungeon export`, `classic level`, `classic level info`, `classic level export`, `classic exe`.
- `audio`: `audio`, `audio decode`, `audio info`.
- `lip`: `lip`, `lip inspect`.
- `tri`: `tri`, `tri inspect`.
- `video`: `video`, `video info`, `video export`.
- `export`: `export`, `export nif`, `export npc`, `export creature`.
- `analyze`: `analyze`.
- `report`: `report`, `report validate`, `report consistency`, `report parity`.
- `version-track`: `version-track`, `version-track inventory`, `version-track extract`, `version-track report`.
- `build-shader-bytecode-pack`: `build-shader-bytecode-pack`.

The archive, bsa and ba2 subtrees share the same factory implementation. Papyrus adds `pex` and its six descendant spellings. The papyrus factory registers pex, including its six leaves, but Program.CliRootCommandNames omits pex. On Windows bare pex therefore does not select the CLI host; --no-gui pex explicitly selects it. This describes the inventory source; it is repaired in the continuation delta above.

Unregistered command constructor sites are retained separately, not advertised as CLI support: `DialogueDebugCommand.CreateDebugCommand` (`src/BethesdaMultitool/CLI/Commands/Dialogue/DialogueDebugCommand.cs:18`), `DialogueUnattributedCommand.CreateUnattributedCommand` (`src/BethesdaMultitool/CLI/Commands/Dialogue/DialogueUnattributedCommand.cs:14`), `DialogueVerifyCommand.CreateVerifyCommand` (`src/BethesdaMultitool/CLI/Commands/Dialogue/DialogueVerifyCommand.cs:15`), `EsmDiffCommand.CreateDiff3CommandCore` (`src/BethesdaMultitool/CLI/Commands/Esm/EsmDiffCommand.cs:148`). The unused diff3 wrapper is included in the inspected factory count.

Host modifiers and GUI command-line automation are explicit JSON entries, including forced CLI, plain/resource output, view/actor/asset/world/layer and renderer reproduction flags.

## Native diagnostics and capture

- `BethesdaRendererProfiler`: `interactive renderer profiling`, `--profile-end-capture`, `--render-nif`, `--capture-frame`, `--capture-topdown`, `--capture-topdown-batch`, `--scenario`. 101 option switch groups; 10 named scenario spellings: `fnv-water-night-matrix`, `fnv-water001-synthetic`, `fnv-cloud-motion`, `fnv-celestial`, `fnv-prospector-neon-bloom`, `fnv-sunlight-dimmer`, `fnv-adaptation-history`, `fnv-weather-imagespace-bands`, `fnv-active-adt-base`, `fnv-sls1009-sls1013`.
- `BethesdaMap2DProfiler`: `interactive map profiling`, `--scenario`. 17 option switch groups; 11 named scenario spellings: `zoom-pan-zigzag`, `terrain-aggregate`, `zoom-into-cells`, `zoom-into-cells-heightmap`, `zoom-in-out`, `pan-stress`, `topdown-still`, `topdown-worldmap`, `topdown-interior`, `topdown-lighting`, `topdown-speedtree`.

These Windows native tools keep their capture assets, source ownership and specialized renderer responsibilities. The manifest does not infer Linux capture support or render parity from registration.

## Evidence and remaining boundaries

The existing BMT-2 record matches this application commit and Shared pin: Release GUI build passed with 26 warnings and zero errors; initial shell/settings rendered, responded and closed normally with exit 0. Its executable hash is `8e6d834bc7c1e4106a6dd1e3c53c7d7fc6a8b7b1e446fd0add882b0b26a5cebc`. Build/startup/payload receipt paths and hashes are preserved in the JSON evidence record. No game source was opened for this startup check, so it does not validate the workflows above.

- `G-PEX`: The papyrus factory registers pex, including its six leaves, but Program.CliRootCommandNames omits pex. On Windows bare pex therefore does not select the CLI host; --no-gui pex explicitly selects it. This describes the inventory source; it is repaired in the continuation delta above.
- `G-CLASSIC-MAPS`: Current ExploreTab.UpdateView routes classic/no-record Maps to AssetsBrowser.ShowWorkspaceMaps. Historical M1.1 wording that all classic inputs have no Maps is not authoritative for this source. Per-game availability and rendering remain unverified.
- `G-WORKSPACE-RESTORE`: Policy reconciled by the owner on September 20: same-source reload retains the primary record source and load order within the current session. Restoration across sessions requires an explicitly saved workspace. Preserve this distinction during shared workflow adoption; this policy decision does not establish new runtime acceptance.
- `G-CUSTOM-VIDEO`: Retained video readers and constant-rate synchronous frame interface do not prove native synchronized playback. Daggerfall per-frame timing and Interplay display ticks must survive adaptation; Bink audio decoding is absent. Existing GUI timer/frame video does not attach decoded sound. Shared admission must explicitly distinguish supported, absent and unsupported tracks; use one native player clock and bounded decoder workers.
- `G-NATIVE-FIDELITY`: Shared native host adoption is partial. BMT renderer sessions, camera, skeletal/morph/material behavior, picking, map coordinates and capture still have application implementations. Do not route richer scenes through a simplifying interchange conversion or count host adoption as full viewer migration.
- `G-THUMBNAILS`: Shared list/thumbnail/search, recursive checks, metadata tooltips, persistent 512 MiB invalidation-aware cache, posters, waveforms and native cached portraits require separate actual consumer evidence. Existing local thumbnails do not complete TB1-TB6.
- `G-DIALOGUE`: Eee/Ee compatibility mapping remains resolved. Synchronized actor/audio/facial/body playback, Skyrim adapters and complete native DialogueViews interactions still require integration and fixtures.
- `G-COVERAGE`: This source inventory and the exact GUI startup receipt establish registration and basic startup/settings only. They do not establish per-route correctness, game/format support, media fidelity, recovery parity, publish or portable platform acceptance.

Registration additions, changed factories or input policy invalidate the affected rows and hashes. Current route implementation, consumer adoption and release acceptance remain separate states.
