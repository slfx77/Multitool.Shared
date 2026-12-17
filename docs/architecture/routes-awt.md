# AWE route and component map

Source `8e0aadc8d4690b6257564651eedeb07504abeeb1`; Shared `6c05e3c91051fc82b4c67eb9d0ee4ffc383be50a`.

The companion [machine-readable inventory](routes-awt.json) records product registrations, option spellings, source hashes and auxiliary tool files at the source above. This is a historical static baseline; native and CLI results retain their own commits. Later native viewer, domain and recovery adoption is recorded in the [current application workflow](../application-migration-workflows.md) and [working state](../../WORKING-STATE.md).

AWE `c697730` adds an independent **Recovery > OMT carving** destination, with scan-only input, kind/duplicate/silence options, findings/details and selected/all export. `59b51b4` clarifies cleanup contracts. It shares per-container scanning/filtering with `carve` and reuses Shared layouts, preparation, jobs and writers at unchanged pin `43d0789`. This additive route does not replace Explore or change CLI conventions; its current acceptance is recorded in the workflow above. The tables below remain tied to their original baseline, including their earlier native-viewer gaps.

AWE `e802a86` (native source `c19c72f`, implementation `fa58e03`) additionally
exposes independent **Game setup**, preserving the `fix` command's input/options
through registered `game.setup`. Both invoke the same application operation;
Shared owns native composition, jobs, localization and structured presentation.
Explore source replacement does not retarget setup. Current implementation and
acceptance are recorded in the workflow above; the baseline tables remain historical.

## Existing destinations

| Route | Composition and adapter boundary |
| --- | --- |
| `data.scripts` / `ScriptsTab` | file/node/detail; shared dialogue playback with source lease. Adapter: Script grammar, dialogue rows and voice binding. |
| `maps.levels` / `LevelsTab` | file/list/application WebView2 viewport; shared native Levels adoption remains pending. Adapter: OMT world/entity/layers and collision. |
| `maps.scenes` / `ScenesTab` | file/layer/detail/export panels; app-rendered raster in shared ImagePreviewControl. Adapter: Scene/chapter structure and depth. |
| `maps.grids` / `Gen4Tab` | file/detail/export panels; app-rendered grid raster in shared ImagePreviewControl. Adapter: Generation-4 levels, classes and grid cells. |
| `assets.models` / `ModelsTab` | file/model/inspector; native opaque-unlit ASE pilot. Adapter: ASE/Granny source normalization and animation. |
| `assets.textures` / `TexturesTab` | shared gallery/filter/image; remaining pane composition. Adapter: Texture variants, mip/frame/palette interpretation. |
| `assets.audio` / `AudioTab` | shared grouped gallery/native session/waveform. Adapter: Loose and OMT audio groups/loops. |
| `archive` / `ArchiveTab` | one retained pane serving Data catalog and Assets previews; Maps unavailable. Adapter: InstallShield occurrence identities, category and metadata. |
| Settings | Shared theme/language controls; application catalog and settings identity. |

Folder defaults are Scripts, Levels and Textures. Archive input reuses one retained Archive pane for Data/Assets and hides Maps and folder-specific children. There are three source commands. No video, standalone character or independent recovery GUI destination is registered; CLI-only workflows remain supported.

## CLI workflows

| Command | Game/application responsibility | Shared migration |
| --- | --- |
| `archive` | InstallShield/OMT/disc archive interpretation; extraction paths and collision policy | Streamed source extraction, progress and per-item outcomes |
| `archive-browse` | Exact InstallShield record identity and original export JSON | Already delegates original export to Shared; retain occurrence identity and partial failures |
| `carve` | OMT free-space scanning, carved kind, silence inclusion and deduplication | Independent input/output job; preserve list-only and recovery evidence |
| `omt` | OMT structural inspection and optional record listing | Shared property/text presentation; preserve CLI layout |
| `canvas` | Loose/OMT image decoding, generations and companions | Shared image conversion/export; preserve nullable loose mode and filename collisions |
| `audio` | WAVE/OMT sounds, loops and metadata | Bounded PCM sources, Shared transport and executable export; preserve list-only mode |
| `mesh` | OMT scene/prop composition, split/collision/entity/icon/scenario options | Shared normalized export with fidelity admission; preserve hierarchy/materials |
| `ase` | ASE parsing, companions, group and additive effect interpretation | Shared exporter/native host; native admission currently only opaque/unlit |
| `gam` | Entity placement and class filtering | Portable properties and unchanged JSON export |
| `script` | Script grammar and dialogue table interpretation | Shared tables/text; retain individual text, TSV and JSON workflows |
| `dialogue-audio` | Scene-relative row identities, missing/ambiguous voice binding | Existing verified resolver retained; native clock and shared dialogue presentation |
| `scene` | Scene/chapter structure, grid/depth ordering and render interpretation | Portable layers/properties plus shared native 2D presentation; preserve text/JSON/grid/render modes |
| `entity` | Generation-4 level, class descriptions, scripts and grid interpretation | Portable map/property documents; preserve text/JSON/grid outputs |
| `granny` | Granny 1/2, texture roots and explicit skeletal animation | Preserve full skin/animation fidelity before native replacement |
| `capture` | Source scene preparation, camera/layer/animation capture options | Preserve existing Windows browser capture until native offscreen parity; explicit platform requirements |
| `preferences` | Application settings location and legacy migration identity | Already Shared settings implementation; retain theme/language CLI values |
| `fix` | Game patch verification, CD/launcher changes, supplied wrappers/hooks and restore | Independent game-folder operation; preserve dry-run/force/backups and supplied third-party inputs |

All 17 factories are registered. There are no nested CLI registrations or dormant CLI factories in this source. `--viewer-parity` is a separate Windows diagnostic route. The bare-path GUI route and `-n`/`--no-gui` dispatch retain their existing behavior. `capture` retains its old browser backend until actual native capture parity passes. `fix` retains independent inputs and reversible patch/restore behavior.

## Contextual actions and retained viewer behavior

The seven folder panes also contain the actions below. They are not additional
left-navigation destinations. Their exact XAML bindings and conditional subpanes
are recorded in JSON; the seven collapsed legacy Browse buttons are distinguished
from conditionally available animation/export controls.

| Pane | Contextual subpanes and actions to preserve |
| --- | --- |
| Scripts | Details/Export; file/node selection, search, Back, properties/text and bound dialogue playback; selected/all level JSON or table-text export. No cancel button currently exists. |
| Levels | Level/story selection and sprites/icons/collision toggles; current application WebView2 viewer. No separate Details/Export selector or shared native inspector is mounted here. |
| Scenes | Details/Layers/Export; background, individual layers, show/hide all, missing-layer diagnostics, selected/all export and cancel. Shared image control displays an application-rendered raster. |
| Grids | Details/Export; file selection, object markers, selected/all export and cancel; shared image control displays the application-rendered grid. |
| Models | Explicit Open model, search/selection, Details/Export, collision, own/selected animation, Choose/Clear GR2 clip, export GLB/textures/all. Native ASE pilot and richer WebView fallback have separate admission/parity boundaries. |
| Textures | Source/recovered selection, shared search/List-Thumbnail, depth/size/transparency filters, cache clearing, Details/Export and selected/shown/all export plus cancel. The existing ExportContainerButton invokes ExportShown_Click. |
| Audio | Recovered content, grouped search/List-Thumbnail, sound selection, loop playback, Details/Export with loop/cue/credit metadata, selected/container/all export and cancel. Archive waveform acceptance does not complete AudioTab native acceptance. |
| Archive | Search/List-Thumbnail, readable/name-conflict filters, focus-independent checks, Select visible/Clear, original export/cancel and image/WAVE preview. Data/Assets reuse one retained pane. |

**Open model is a distinct input workflow.** Its existing handler cancels the
folder scan and replaces this pane's catalog with one ASE, GLB or Granny file;
it is not merely a source-toolbar alias. Preserve that behavior when injecting
workspace services.

The retained ModelViewerControl is an application WebView2 host. Its named
front/back/left/right/top/bottom views, orbit/fly/walk modes, wireframe and
animation controls remain supported until native replacement parity passes.
Only Models currently mounts the admitted NativeSceneView pilot. Shared image
presentation in Scenes/Grids does not establish a shared coordinate-aware map
implementation. TB4 is excluded from generic browser/image/audio routes;
accepted future actor portraits remain in the overall design.

## Ordered application work

1. Extract exact-snapshot load coalescing into existing Shared browsing services; inject window context and retire singleton/path-only common binding behavior. Preserve startup joining, retries and lease cleanup.
2. Finish common shell/layout, collapsible panels and live localization. Preserve the eight persistent panes, native pilot and current archive/audio/texture controls.
3. Complete browser composition, image fidelity, native playback/custom input bridge and executable jobs; retain current archive identity/export and waveform acceptance.
4. Admit richer Models, then Levels, Scenes and Grids into shared native scene/map presentation with geometry, materials, animation, picking, focus and lifecycle parity. Capture remains until replacement acceptance.
5. Share Scripts/dialogue/structured presentation and applicable portraits without inventing capabilities absent from this application.
6. Run command compatibility, consumer interaction, source disposal, locked builds/publishes and remaining quality/license gates before advancing to NMT.

Current evidence: [startup](../gui-startup-20260914.md), [native source-load pilot](../awt-source-load-20260914.md), [archive browsing](../awt-archive-browser-20260914.md), [archive waveform](../archive-waveforms-20260914.md). None establishes final migration or release readiness.
