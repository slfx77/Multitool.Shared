# Command-line concepts · 12 December 2026

[Try the private concept board](https://multitool-screen-review.shadyrice1024.chatgpt.site/cli-concepts.html) or [open the standalone review](public/cli-concepts.html). The review covers all 17 groups marked **CLI only** in the four-application interface audit. The 128 examples include alternate modes and proposed review steps. They represent 17 design groups, separate from the [55 existing views](VIEW-MATRIX.md).

**Status** — Edge in Windows Sandbox opened all 128 examples across the 17 groups, switched between preview and issue states, and tested a one-file rename confirmation and local feedback after reload. The [offline screen review](../../TestOutput/design-review-20261212/index.html) includes one example per group and a link to each interactive concept. Feedback on the local board stays in the browser and can be exported. The private Site is published. Owner review and a signed-in feedback round trip remain open. These concepts add no commands to the applications or the Gallery.

| # | Application | Audit group | Proposed entry | Examples |
| ---: | --- | --- | --- | ---: |
| 1 | Bethesda | [Compare files and builds](public/cli-concepts.html#compare) | Data / Records / Compare | 7 |
| 2 | Bethesda | [Audit generated data](public/cli-concepts.html#audits) | Data / Reports / Audit | 6 |
| 3 | Bethesda | [Investigate dump internals](public/cli-concepts.html#dumps) | File Carver / Reports | 26 |
| 4 | Bethesda | [Run and compare runtime sessions](public/cli-concepts.html#runtime) | Application tools / Runtime sessions | 15 |
| 5 | Bethesda | [Validate and compare archives](public/cli-concepts.html#archives) | Archive extractor / Inspect | 4 |
| 6 | Bethesda | [Inspect raw media and face data](public/cli-concepts.html#media) | Assets / Preview / Inspect | 4 |
| 7 | Bethesda | [Check model quality and survey resources](public/cli-concepts.html#models) | Model Tools / Inspect · Maps / Terrain | 9 |
| 8 | Bethesda | [Produce repeatable capture sets](public/cli-concepts.html#captures) | Application tools / Captures | 11 |
| 9 | Neversoft | [Audit scripts, hashes and renames](public/cli-concepts.html#scripts) | Data / Script Decompiler · Hash Reviewer | 6 |
| 10 | Neversoft | [Investigate PlayStation geometry and animation](public/cli-concepts.html#playstation) | Assets / Meshes · Maps / Levels | 7 |
| 11 | Neversoft | [Examine Game Boy data and execution state](public/cli-concepts.html#handheld) | Levels / Data · Assets / Audio / Inspect | 9 |
| 12 | Neversoft | [Inspect Nintendo 64 audio internals](public/cli-concepts.html#n64) | Assets / Audio / Inspect | 4 |
| 13 | Neversoft | [Build font atlases and inspect mobile resources](public/cli-concepts.html#mobile) | Assets / Files / Export | 3 |
| 14 | Neversoft | [Measure the viewer and export thumbnail sets](public/cli-concepts.html#viewer) | Assets / Meshes · Maps / Levels | 4 |
| 15 | AWE | [Produce reproducible captures and portrait sets](public/cli-concepts.html#replay) | Assets / Models · Data / Actors | 6 |
| 16 | AWE | [Inventory capabilities and batch conversions](public/cli-concepts.html#conversion) | Assets / Models · Archive / Convert checked | 3 |
| 17 | Oregon Trail | [Automate discovery and exact selections](public/cli-concepts.html#catalog) | Data / Catalog · Assets / Resource converter | 4 |

## How to review

- Select an action to see proposed inputs, a sample graphic, a results table and the intended output. Change settings and choose **Preview**, or choose **Show issue** to see an error and recovery suggestion. Example values, diagrams and counts illustrate layout. Most parameters only change the proposed settings. **Export example JSON** saves a design example.
- Try [archive validation](public/cli-concepts.html#archives/validate) with a BA2 filename, the [frame interval](public/cli-concepts.html#media/frame-selection), and the [THAW language filter](public/cli-concepts.html#mobile/resource-graph) with resolution disabled.
- In [Rename CHKs](public/cli-concepts.html#scripts/rename-chks), review existing and proposed names. Exclude an eligible row, then open the confirmation dialog. Conflict and unknown rows stay excluded. Mappings come from Neversoft's Project 8 table. The conflict and file state are illustrative. The selected subset would need support from the application before adoption.
- In [Oregon's listing](public/cli-concepts.html#catalog/catalog-listing), check several rows and switch between extraction and conversion. Pasted IDs are case-sensitive, deduplicated and reused for that source during this session. Unsupported items suggest extracting the originals. The two listing commands share one screen.
- AWE keeps [saved native state](public/cli-concepts.html#replay/replay-view) separate from manual overrides and portrait framing. [Structured results](public/cli-concepts.html#conversion/archive-report) extend the checked archive job. Retain its text report and retry path alongside model source checks.
- Shared can own the pane borders, action list, settings, horizontally scrollable table, per-item status display and confirmation pattern. Each application owns its adapters and availability rules. Keep the game-specific workflows out of the other applications.

## Action index and source references

Each link opens a concept state. The command labels identify related source registrations. The application paths below resolve in the local sibling repositories used by the audit.

### 1. Compare builds

[Record changes](public/cli-concepts.html#compare/record-changes) `diff` · [Field comparison](public/cli-concepts.html#compare/field-comparison) `esm semdiff` · [Two files](public/cli-concepts.html#compare/two-files) `esm diff` · [Three files](public/cli-concepts.html#compare/three-files) `esm diff` · [Inventory](public/cli-concepts.html#compare/inventory) `version-track inventory` · [Extract version](public/cli-concepts.html#compare/extract-version) `version-track extract` · [Version history](public/cli-concepts.html#compare/version-history) `version-track report`

[DiffCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Analysis/DiffCommand.cs) · [EsmCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Esm/EsmCommand.cs) · [VersionTrackCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Version/VersionTrackCommand.cs) · [EsmSemdiffCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Esm/EsmSemdiffCommand.cs) · [SingleFileTab.xaml](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/SingleFile/SingleFileTab.xaml)

### 2. Data audits

[Validate tables](public/cli-concepts.html#audits/validate-tables) `report validate` · [Consistency](public/cli-concepts.html#audits/consistency) `report consistency` · [Plugin vs dump](public/cli-concepts.html#audits/plugin-vs-dump) `report parity` · [Gameplay audit](public/cli-concepts.html#audits/gameplay-audit) `esm audit-gameplay` · [Script diagnostics](public/cli-concepts.html#audits/script-diagnostics) `esm diagnose-scripts` · [Coverage](public/cli-concepts.html#audits/coverage) `esm coverage compare`

[ReportCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Report/ReportCommand.cs) · [EsmCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Esm/EsmCommand.cs) · [SingleFileTab.FileOperations.cs](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/SingleFile/SingleFileTab.FileOperations.cs) · [ReportParityCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Report/ReportParityCommand.cs)

### 3. Dump reports

[Modules](public/cli-concepts.html#dumps/modules) `dmp modules` · [Regions](public/cli-concepts.html#dumps/regions) `dmp regions` · [Address lookup](public/cli-concepts.html#dumps/address-lookup) `dmp va2offset` · [Byte range](public/cli-concepts.html#dumps/byte-range) `dmp hexdump` · [Dump overview](public/cli-concepts.html#dumps/dump-overview) `dmp analyze` · [Type census](public/cli-concepts.html#dumps/type-census) `dmp rtti` · [Structure layout](public/cli-concepts.html#dumps/structure-layout) `dmp struct-layout` · [Game sound links](public/cli-concepts.html#dumps/game-sound-links) `dmp weapon-sound-layout` · [Compare dumps](public/cli-concepts.html#dumps/compare-dumps) `dmp compare` · [Layout shifts](public/cli-concepts.html#dumps/layout-shifts) `dmp probe-shifts` · [Cell reports](public/cli-concepts.html#dumps/cell-reports) `dmp cell-reports` · [Cell inventory](public/cli-concepts.html#dumps/cell-inventory) `dmp cell-inventory` · [Cell authority](public/cli-concepts.html#dumps/cell-authority) `dmp build-cell-authority` · [Coordinates](public/cli-concepts.html#dumps/coordinates) `dmp xclc-audit` · [Form types](public/cli-concepts.html#dumps/form-types) `dmp formtype-census` · [Game time](public/cli-concepts.html#dumps/game-time) `dmp game-time` · [Spawn lists](public/cli-concepts.html#dumps/spawn-lists) `dmp leveled-spawn-census` · [Actor ledger](public/cli-concepts.html#dumps/actor-ledger) `dmp actor-ledger` · [NPC inventory](public/cli-concepts.html#dumps/npc-inventory) `dmp npcs` · [Missing ranges](public/cli-concepts.html#dumps/missing-ranges) `dmp gap-inventory` · [Recovery probe](public/cli-concepts.html#dumps/recovery-probe) `dmp recovery-probe` · [Dialogue recovery](public/cli-concepts.html#dumps/dialogue-recovery) `dmp dialogue-recovery` · [Candidate overlay](public/cli-concepts.html#dumps/candidate-overlay) `dmp candidate-overlay` · [Buffer inventory](public/cli-concepts.html#dumps/buffer-inventory) `dmp buffers` · [Coverage detail](public/cli-concepts.html#dumps/coverage-detail) `dmp coverage` · [Animation inventory](public/cli-concepts.html#dumps/animation-inventory) `dmp animations`

[RttiCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Dmp/RttiCommand.cs) · [DmpCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Dmp/DmpCommand.cs) · [SingleFileTab.xaml](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/SingleFile/SingleFileTab.xaml)

### 4. Runtime sessions

[Prepare](public/cli-concepts.html#runtime/prepare) `runtime prepare` · [Isolated copy](public/cli-concepts.html#runtime/isolated-copy) `runtime prepare-isolated` · [Check isolation](public/cli-concepts.html#runtime/check-isolation) `runtime verify-isolation` · [Launch profile](public/cli-concepts.html#runtime/launch-profile) `runtime launch` · [Release copy](public/cli-concepts.html#runtime/release-copy) `runtime release-installation` · [Guest setup](public/cli-concepts.html#runtime/guest-setup) `runtime guest-prepare` · [Isolated guest](public/cli-concepts.html#runtime/isolated-guest) `runtime guest-prepare-isolated` · [Guest launch](public/cli-concepts.html#runtime/guest-launch) `runtime guest-launch` · [Import trace](public/cli-concepts.html#runtime/import-trace) `runtime import` · [Capture](public/cli-concepts.html#runtime/capture) `runtime capture` · [Run scenario](public/cli-concepts.html#runtime/run-scenario) `runtime run` · [Launch live](public/cli-concepts.html#runtime/launch-live) `runtime live-launch` · [Live session](public/cli-concepts.html#runtime/live-session) `runtime live` · [Review request](public/cli-concepts.html#runtime/review-request) `runtime send` · [Compare sessions](public/cli-concepts.html#runtime/compare-sessions) `Review step`

[RuntimeCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Runtime/RuntimeCommand.cs) · [MainWindow.xaml](../../../BethesdaMultitool/src/BethesdaMultitool/App/MainWindow.xaml) · [DiagnosticsTab.xaml.cs](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/DiagnosticsTab.xaml.cs)

### 5. Archive checks

[Validate](public/cli-concepts.html#archives/validate) `archive validate` · [Compare archives](public/cli-concepts.html#archives/compare-archives) `archive compare` · [Raw bytes](public/cli-concepts.html#archives/raw-bytes) `archive rawdump` · [Compare member](public/cli-concepts.html#archives/compare-member) `archive file-compare`

[ArchiveCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Bsa/ArchiveCommand.cs) · [BsaExtractorTab.xaml](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/BsaExtractorTab.xaml)

### 6. Media & faces

[Lip samples](public/cli-concepts.html#media/lip-samples) `lip inspect` · [Face morphs](public/cli-concepts.html#media/face-morphs) `tri inspect` · [Face geometry](public/cli-concepts.html#media/face-geometry) `egm inspect` · [Frame selection](public/cli-concepts.html#media/frame-selection) `video export`

[LipCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Audio/LipCommand.cs) · [TriCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/FaceGen/TriCommand.cs) · [EgmCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/FaceGen/EgmCommand.cs) · [VideoCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Video/VideoCommand.cs) · [AssetBrowserTab.xaml](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.xaml)

### 7. Model & terrain audit

[Validate model](public/cli-concepts.html#models/validate-model) `mesh validate` · [Fidelity](public/cli-concepts.html#models/fidelity) `mesh fidelity` · [Mesh data](public/cli-concepts.html#models/mesh-data) `mesh dump` · [Format list](public/cli-concepts.html#models/format-list) `mesh formats` · [Package model](public/cli-concepts.html#models/package-model) `mesh package` · [Archive census](public/cli-concepts.html#models/archive-census) `mesh census` · [Object LOD](public/cli-concepts.html#models/object-lod) `world lod` · [Terrain info](public/cli-concepts.html#models/terrain-info) `btd info` · [Heightmap](public/cli-concepts.html#models/heightmap) `btd heightmap`

[MeshCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Mesh/MeshCommand.cs) · [WorldCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Analysis/WorldCommand.cs) · [BtdCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Esm/BtdCommand.cs) · [AssetModelDetailsPanel.cs](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetModelDetailsPanel.cs) · [WorldLodCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Analysis/WorldLodCommand.cs)

### 8. Capture sets

[NIF sprites](public/cli-concepts.html#captures/nif-sprites) `render` · [NPC heads](public/cli-concepts.html#captures/npc-heads) `render npc` · [Actor thumbnails](public/cli-concepts.html#captures/actor-thumbnails) `generate-actor-thumbnails` · [Native model](public/cli-concepts.html#captures/native-model) `render model` · [Terrain](public/cli-concepts.html#captures/terrain) `render world-terrain` · [World objects](public/cli-concepts.html#captures/world-objects) `render world` · [Classic model](public/cli-concepts.html#captures/classic-model) `render classic-model` · [Classic world](public/cli-concepts.html#captures/classic-world) `render classic-world` · [Shadowkey](public/cli-concepts.html#captures/shadowkey) `capture-shadowkey-native` · [Compare scenes](public/cli-concepts.html#captures/compare-scenes) `render classic-world-compare` · [Shader pack](public/cli-concepts.html#captures/shader-pack) `build-shader-bytecode-pack`

[RenderCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Render/RenderCommand.cs) · [ShadowkeyNativeCaptureCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Render/ShadowkeyNativeCaptureCommand.cs) · [GenerateActorThumbnailsCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/GenerateActorThumbnailsCommand.cs) · [BuildShaderBytecodePackCommand.cs](../../../BethesdaMultitool/src/BethesdaMultitool/CLI/Commands/Diagnostics/BuildShaderBytecodePackCommand.cs) · [SingleFileTab.xaml](../../../BethesdaMultitool/src/BethesdaMultitool/App/Tabs/SingleFile/SingleFileTab.xaml)

### 9. Scripts & hashes

[Node prefixes](public/cli-concepts.html#scripts/node-prefixes) `qb prefixes` · [Rail nodes](public/cli-concepts.html#scripts/rail-nodes) `qb rails` · [Wii replay](public/cli-concepts.html#scripts/wii-replay) `qb ghost` · [Cross-reference](public/cli-concepts.html#scripts/cross-reference) `qbkey cross-ref` · [Import names](public/cli-concepts.html#scripts/import-names) `qbkey import` · [Rename CHKs](public/cli-concepts.html#scripts/rename-chks) `chk-rename`

[QbCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/QbCommand.cs) · [QbKeyCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/QbKeyCommand.cs) · [ChkRenameCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/ChkRenameCommand.cs) · [QbGhostCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/QbGhostCommand.cs) · [QbKeyCrossRefCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/QbKeyCrossRefCommand.cs) · [NavigationMeshRows.cs](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/NavigationMeshRows.cs) · [HashReviewerTab.xaml.cs](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/HashReviewerTab.xaml.cs)

### 10. PlayStation diagnostics

[Geometry](public/cli-concepts.html#playstation/geometry) `psx-mesh-dump` · [Bone ranking](public/cli-concepts.html#playstation/bone-ranking) `psxanim` · [Frame trace](public/cli-concepts.html#playstation/frame-trace) `psx-anim-trace` · [Clip survey](public/cli-concepts.html#playstation/clip-survey) `psx-anim-survey` · [Pixel probe](public/cli-concepts.html#playstation/pixel-probe) `gsdump` · [Render targets](public/cli-concepts.html#playstation/render-targets) `gsdump` · [Shadow packets](public/cli-concepts.html#playstation/shadow-packets) `mesh shadow-packet`

[PsxMeshDumpCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/PsxMeshDumpCommand.cs) · [PsxAnimDumpCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/PsxAnimDumpCommand.cs) · [PsxAnimTraceCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/PsxAnimTraceCommand.cs) · [PsxAnimSurveyCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/PsxAnimSurveyCommand.cs) · [MeshCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/MeshCommand.cs) · [GsDumpCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GsDumpCommand.cs) · [Ps2ShadowPacketCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/Ps2ShadowPacketCommand.cs) · [MeshConverterTab.xaml](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/MeshConverterTab.xaml)

### 11. Game Boy data

[Sprite hardware](public/cli-concepts.html#handheld/sprite-hardware) `gbc-sprite-oam` · [Map copies](public/cli-concepts.html#handheld/map-copies) `gbc-map-copies` · [Audio program](public/cli-concepts.html#handheld/audio-program) `gbc-audio-program` · [Audio streams](public/cli-concepts.html#handheld/audio-streams) `gbc-audio-streams` · [Event counts](public/cli-concepts.html#handheld/event-counts) `gbc-audio-events` · [Collision query](public/cli-concepts.html#handheld/collision-query) `gbc-collision` · [Vertical search](public/cli-concepts.html#handheld/vertical-search) `gbc-collision` · [Terrain](public/cli-concepts.html#handheld/terrain) `gbc-terrain` · [GBA entities](public/cli-concepts.html#handheld/gba-entities) `gba-level-entities`

[GbcSpriteOamCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbcSpriteOamCommand.cs) · [GbcMapCopiesCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbcMapCopiesCommand.cs) · [GbcAudioEventsCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbcAudioEventsCommand.cs) · [GbcAudioProgramCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbcAudioProgramCommand.cs) · [GbcAudioStreamsCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbcAudioStreamsCommand.cs) · [GbcCollisionCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbcCollisionCommand.cs) · [GbcTerrainCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbcTerrainCommand.cs) · [GbaLevelEntitiesCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/GbaLevelEntitiesCommand.cs) · [GbcLevelTabOperations.cs](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/GbcLevelTabOperations.cs) · [LevelsTab.xaml](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/LevelsTab.xaml)

### 12. Nintendo 64 audio

[Banks](public/cli-concepts.html#n64/banks) `n64-audio-inspect` · [Effects](public/cli-concepts.html#n64/effects) `n64-audio-fx-inspect` · [Runtime data](public/cli-concepts.html#n64/runtime-data) `n64-audio-runtime-inspect` · [Sound cues](public/cli-concepts.html#n64/sound-cues) `n64-sfx-inspect`

[N64AudioInspectCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/N64AudioInspectCommand.cs) · [N64AudioFxInspectCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/N64AudioFxInspectCommand.cs) · [N64AudioRuntimeInspectCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/N64AudioRuntimeInspectCommand.cs) · [N64SfxInspectCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/N64SfxInspectCommand.cs) · [AudioConverterTabN64Operations.cs](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/AudioConverterTabN64Operations.cs)

### 13. Fonts & resources

[Font atlas](public/cli-concepts.html#mobile/font-atlas) `fnt` · [Zodiac fonts](public/cli-concepts.html#mobile/zodiac-fonts) `zodiac-fonts` · [Resource graph](public/cli-concepts.html#mobile/resource-graph) `thaw-graph`

[FntCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/FntCommand.cs) · [ZodiacFontsCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/ZodiacFontsCommand.cs) · [ThawGraphCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/ThawGraphCommand.cs) · [FilesTab.xaml](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/Files/FilesTab.xaml)

### 14. Viewer reports

[Viewer timing](public/cli-concepts.html#viewer/viewer-timing) `viewer-timing` · [Preview census](public/cli-concepts.html#viewer/preview-census) `preview-census` · [Skater portraits](public/cli-concepts.html#viewer/skater-portraits) `generate-actor-thumbnails` · [Operations](public/cli-concepts.html#viewer/operations) `capabilities`

[ViewerTimingCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/ViewerTimingCommand.cs) · [PreviewCensusCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/PreviewCensusCommand.cs) · [ActorThumbnailsCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/ActorThumbnailsCommand.cs) · [CapabilitiesCommand.cs](../../../NeversoftMultitool/src/NeversoftMultitool/CLI/CapabilitiesCommand.cs) · [MeshConverterTab.xaml](../../../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/MeshConverterTab.xaml)

### 15. Replay & portraits

[Replay view](public/cli-concepts.html#replay/replay-view) `capture --view-state` · [Manual camera](public/cli-concepts.html#replay/manual-camera) `capture` · [Animation time](public/cli-concepts.html#replay/animation-time) `capture --animation-time` · [Bind pose](public/cli-concepts.html#replay/bind-pose) `capture --bind-pose` · [Portrait crop](public/cli-concepts.html#replay/portrait-crop) `capture --portrait` · [Portrait set](public/cli-concepts.html#replay/portrait-set) `generate-actor-thumbnails`

[CaptureCommand.cs](../../../AweMultitool/src/AweMultitool/CLI/CaptureCommand.cs) · [GenerateActorThumbnailsCommand.cs](../../../AweMultitool/src/AweMultitool/CLI/GenerateActorThumbnailsCommand.cs) · [AweWorldScenePresenter.cs](../../../AweMultitool/src/AweMultitool/App/Helpers/AweWorldScenePresenter.cs) · [ActorsTabAdapter.cs](../../../AweMultitool/src/AweMultitool/App/Data/ActorsTabAdapter.cs)

### 16. Conversion reports

[Operations](public/cli-concepts.html#conversion/operations) `capabilities` · [Model formats](public/cli-concepts.html#conversion/model-formats) `mesh formats` · [Archive report](public/cli-concepts.html#conversion/archive-report) `mesh convert --archive`

[CapabilitiesCommand.cs](../../../AweMultitool/src/AweMultitool/CLI/CapabilitiesCommand.cs) · [MeshCommand.cs](../../../AweMultitool/src/AweMultitool/CLI/MeshCommand.cs) · [ModelConvertCommand.cs](../../../AweMultitool/src/AweMultitool/CLI/ModelConvertCommand.cs) · [ModelFormatsCommand.cs](../../../AweMultitool/src/AweMultitool/CLI/ModelFormatsCommand.cs) · [ArchiveTab.ModelExport.cs](../../../AweMultitool/src/AweMultitool/App/Tabs/ArchiveTab.ModelExport.cs) · [ModelsTab.SourceChecks.cs](../../../AweMultitool/src/AweMultitool/App/Tabs/ModelsTab.SourceChecks.cs)

### 17. Catalog & selections

[Operations](public/cli-concepts.html#catalog/operations) `capabilities` · [Catalog listing](public/cli-concepts.html#catalog/catalog-listing) `scan / inspect` · [Extract originals](public/cli-concepts.html#catalog/extract-originals) `extract --id` · [Convert selection](public/cli-concepts.html#catalog/convert-selection) `convert --id`

[ViewerCli.cs](../../../OTWINRe/src/OregonTrailViewer/CLI/ViewerCli.cs) · [CatalogExtractionPanel.cs](../../../OTWINRe/src/OregonTrailViewer/App/Data/CatalogExtractionPanel.cs) · [BatchConverterPage.xaml](../../../OTWINRe/src/OregonTrailViewer/App/Pages/BatchConverterPage.xaml)

## Feedback and publication

**Feedback** records the application, group and action with each note. The standalone file uses browser storage. When storage is blocked it retains notes in memory and offers JSON export. No notes are sent from a local file or preview server.

The current account’s [private review](https://multitool-screen-review.shadyrice1024.chatgpt.site/) is `appgprj_6b1ee8069ee88191addafe29988b26fa`. The local Site checkout lives in `C:\dev\Multitool\sites\multitool-screen-review-live`. Keep the previous account’s Site, notes and pinned media checkout intact. The new project has its own D1 feedback table.

The hosted board submits to its own `/api/feedback` endpoint with update key `20261212-cli-concepts`. The review index uses a separate key for each of its 72 screens and proposals. When updating the board, preserve the hosted navigation and same-origin feedback integration. The local version in Shared continues to work offline.

Sandbox Edge tested notes against the deployed code and a temporary SQLite database using the same schema. The Sites connector confirmed the hosted table. A signed-in note has yet to be verified on the new Site.

Run `node check-cli-concepts.cjs` in Windows Sandbox next to the public directory. It checks group counts, unique routes, sample tables, interaction states, local feedback and simulated API responses with a DOM stub. It does not render a browser or test the live API.
