# Oregon Trail route and ownership inventory

Architecture census of clean OTV `27b1e64e` with Shared `2d498be3`, at `C:/dev/Multitool-validation/20260912-build-v1/OTWINRe`. This continues the complete [program](../program.md), [thumbnail/waveform scope](../browser-thumbnail-waveform-scope.md) and [serial application migration](../serial-application-migration.md). The [JSON inventory](routes-otv.json) contains every route, registration hashes, requirements, ownership and evidence boundaries. It does not declare OTV migrated.

The mounted GUI destinations are **Data, Assets and Settings**. One source toolbar opens a file or folder and refreshes the source. Maps is explicitly hidden. There are no actor, 3D, video, script-semantic, dialogue-playback or Recovery destinations. Standalone resource dump tools do not imply those capabilities.

## Shared implementation and remaining ownership

| Family | Actual shared implementation | Remaining adoption / application boundary |
| --- | --- | --- |
| Shell and settings | ApplicationShell, ExploreShell, SourceToolbar, ThemeLanguageSettings, LocalizationController, WindowChrome, WindowLifetime, AWT theme and sizing helpers | Keep persistent views and one source owner; replace MainWindow.Instance access with supplied workspace/status/picker services. Preserve live theme/language behavior. |
| Browser | BrowserSession/snapshots/leases, AssetCheckSelection, CheckBoxState, AWT cards/splitter, PresentationActivity | Tree/table/sort/category presentation is still local. Adopt shared search/List-Thumbnail/tooltips and selection/scroll presentation over exact OTV resource IDs. |
| Resources | IAssetSource/AssetReference and shared source lifetime | Managed PE/NE loaders, language-aware resources and game registries remain adapters. Resource reads still allocate complete payloads; extract bounded reusable read/preparation machinery without flattening identity. |
| Images | ImagePreviewControl with fit/100%, continuous zoom, filtering, pan and checkerboard | Local ImagePreviewDecoder and descriptor/raw/standard/cursor/icon converters supply pixels. Share preparation/thumbnails/export while preserving palette, strip, transparency and mask behavior. |
| Audio | NativeMediaPreview for WAVE; ExternalPlaybackTransport/IPlaybackSession for MIDI | Page-owned MediaPlayer and embedded-memory stream must adopt NativeMediaSession ownership. MCI remains a Windows adapter. Portable MIDI conversion already renders 4,096-frame blocks; GUI bank options and shared waveform adoption remain. |
| Data and text | Retained Explore shell/localization | Local catalog JSON, string-list and text widgets need shared native document presentation. Preserve resource language, legacy string layouts and invariant metadata. |
| Operations | Shared source leases/settings; GUI and CLI already call the same OTV-local BatchConverter | Move reusable jobs/output planning into shared executable operations. Keep format dispatch, language grouping, aggregation and serialization in adapters. Add applicable original extraction and explicit MIDI-bank GUI actions. |
| Development tools | Tracked wrapper delegates to pinned Multitool.Build.psm1 | Preserve separate resource/audit/probe tools and their contracts; reuse generic processing only after parity. Reconstruction scripts remain excluded. |

## Entry-point coverage

| Entry class | Count | Registration boundary |
| --- | ---: | --- |
| Windows GUI launch forms | 2 | Program.Main: no arguments; --gui [existing source] |
| Mounted GUI destinations | 3 | MainWindow.BuildShell/BuildSettingsPage |
| GUI workflows | 18 | Source commands, catalog selection, asset selection/filter/sort/preview/jobs, image/media controls, settings and splitter |
| Main CLI commands / subcommands | 7 / 0 | ViewerCli.Parse command guard; preferences uses option modes |
| Passive application diagnostic | 1 | UnhandledException debug logging; no user-facing diagnostic route |
| Standalone diagnostic operating modes | 21 | Seven managed/native helper executables |
| Development wrapper workflows | 4 | Build, Explore smoke, resource dump and roundtrip wrappers |
| Category choices / preview kinds | 11 / 11 | XAML Tags exactly match UpdatePreviewAsync cases |
| Page event bindings / unique handlers | 21 / 9 | All active XAML event registrations mapped |
| Hashed registration files / tracked application C# and XAML | 49 / 67 | Raw file hashes plus aggregate tracked-source manifest digest |
| Excluded reconstruction scripts | 72 | Every tracked otmatch/ghidra PS1, Python and Java file listed with a hash |

The 56 route records separate navigation, workflows, CLI and tooling; control variants are not counted as extra destinations. The source census covers all three managed Program.cs entry files, all five native main.cpp files and all five CMake executable targets. It does not count inherited native control buttons as independent application routes.

Main commands are `help`, `capabilities`, `scan`, `inspect`, `extract`, `convert` and `preferences`. Preserve the current option validation, JSON fields, machine casing, relative output paths and exit codes `0/1/2/130`. Preferences read/set are option modes, not new subcommands. There is no hidden application capture, viewer-parity or diagnostic switch.

Category and preview variants are `BitmapDescriptor`, `RawBitmap`, `StandardBitmap`, `Cursor`, `Icon`, `EmbeddedWav`, `StringTable`, `RcDataText`, `LooseBmp`, `LooseMid` and `LooseWav`. Folder, Container and Unsupported nodes retain their actual metadata/tree roles. Collapsed legacy title/source rows and the unbound old folder button are recorded as inactive; the shared toolbar is authoritative.

| Standalone tool | Operating modes | Boundary |
| --- | --- | --- |
| otassetaudit | audit | Managed PE/NE asset/section reports; repeated --binary and --output |
| otnedump | hunttarget | Managed NE numeric sprite CSV/BMP extraction through --category |
| otassetdump | hunt, location, event, trailui, shop, trailmap, travel, rafting, hunttargets, huntsounds, hunttable, strings | Windows resource/layout extraction; mode-specific parsers/options retained |
| otresdump | descriptor-range, dump-all-raw, emit-rc, emit-res | Windows descriptor/original-resource/RC/RES output and optional resource ordering |
| otdialogdump | dump-dialogs | Windows RT_DIALOG templates; executable and one or more resource IDs |
| otroutedump | dump-routes | Windows route-resource CSV output from one executable |
| otprobe | probe | Native file/directory kind inspection; recursive default with shallow/summary options |

`tools/scripts/build.ps1` delegates build/test/pack/publish/restore to the pinned coordinator. The existing Explore smoke script and resource dump/roundtrip wrappers are development workflows. They were not executed by this census. Native reconstruction under `src/otwin`, `tools/otmatch` and `tools/ghidra` remains outside this modernization program.

## Behavior that must survive adoption

- **Category checkboxes currently change export selection.** They do not hide rows. Initial enabled categories check convertible descendants, and Select all follows category intent. Preserve that command and its tested recursive/exclusion behavior. New shared visibility filters/search must not silently rewrite checked exports.
- Resource identity includes source generation/container path, numeric-versus-named type/name and resource language. Display-language changes never change those identities, CLI JSON or output directories. Preserve preferred-language palette/companion resolution and legacy NE/string-table layouts.
- Data and Assets share one scan. Preview focus remains independent of export checks. Conversion captures a stable deduplicated selection under a source lease, with an independent destination. Preserve source/language grouping, many-input-to-one-output CSV aggregation, collision handling, original extraction, partial failures and successful outputs.
- WAVE uses the shared native control while retaining local player lifetime and complete embedded-payload copies. Adopt shared NativeMediaSession, bounded source preparation and progressive waveforms using one clock. Navigation away stops playback; language-only changes retain the session.
- MIDI's shared transport wraps Windows MCI, with seek only after an opened timed sequence and no per-player volume. Portable conversion accepts explicit SF2/DLS; outside Windows a bank is required, while the Windows local gm.dls default remains. Add GUI bank options beside conversion controls. Bounded sample blocks do not establish bounded MIDI/bank parsing.
- TB1, TB2, TB3 and TB5 apply to list/thumbnail/search/tooltips, image/audio tiles, the **512 MiB per-application cache**, and supported audio waveforms. Include resource/companion and MIDI-bank identity in invalidation. TB2 video and TB4 actor portraits are inapplicable here; those requirements remain active for other applications.

## Acceptance and completion gates

The [current startup receipt](../validation/gui-startup-20260914.json) binds OTV `27b1e64e` / Shared `2d498be3` to a Release GUI build with **0 errors and 17 warnings**, rendered responsive startup, Settings opening, normal exit and DLL/PDB correspondence. It does not verify every workflow, final publish or current Linux/macOS binaries.

Historical recursive-selection acceptance belongs to `ee2f0a25` / Shared `31b6bf82`: **50 native checks and four exact exports**. Earlier portable and image results retain their original source qualifications. The JSON hashes the available receipts and identifies the ledger sections; it does not relabel those results as new current-source execution.

| Gate | Remaining evidence |
| --- | --- |
| shell | Revalidate current localization/pseudo/focus outline/unopened flyout/keyboard/resize with retained source/session. Replace singleton dependencies through explicit owners. |
| browser | Adopt shared tree/table/search/List-Thumbnail/tooltips and check/focus/per-mode scroll behavior. Add applicable image/audio tiles and512MiB per-app cache with full resource/companion identity. |
| categories | Preserve category-as-export-selection commands. New visibility filters/search must not silently rewrite checked intent; distinguish labels and acceptance. |
| source | Catalog leases do not establish immutable bytes under external same-path writes. Current in-flight preview/export source replacement and disposal need separate payload-bound checks. |
| resource-streaming | Resources and embedded WAVE still allocate complete byte arrays/streams. Add bounded exact-resource/prepared-source adapters with cancellation and language-aware ownership. |
| images | Share normalized thumbnail preparation/export while preserving palette/descriptor/strip/mask pixels. Existing shared image viewer does not complete browser migration. |
| audio | Adopt NativeMediaSession ownership and bounded preparation/waveforms on one clock; stop on pane departure and retain language-only sessions. Persistent envelope/physical scrub/stress gates remain. |
| midi | GUI lacks CLI SF2/DLS selectors; add contextual options. Preserve MCI platform/volume limits. Sample blocks are bounded but complete MIDI/SoundFont parsing remains separate memory work. |
| inspection | Replace local catalog JSON/string list/text widgets with shared native documents, preserving machine fields and string layouts; RCDATA text does not imply script semantics. |
| operations | Extract OTV-local shared GUI/CLI BatchConverter and page job machinery into executable shared operations; preserve aggregation/relative paths/language directories/overwrite/errors. Add applicable explicit original extraction GUI action. |
| diagnostics | No current tool-specific execution gate here. Verify help quirks before separate repairs: otassetaudit --help returns2; otnedump WantsHelp is not handled before empty-file validation; otdialogdump standalone --help fails argc guard. |
| release | Final recursive restores/builds/publishes, Linux/macOS applicable binary tests, licensing/notices, graphs, callable/analyzer/benchmark gates remain. Public publication is separate. |

This accounts for source registrations and exclusions. It is not an all-callable review, dependency graph, licensing conclusion or parity pass. M6, R1/R2 and TB6 acceptance remains required; public publication remains separate R3 work.

