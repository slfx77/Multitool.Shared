# Multitool view matrix

[Open the private design review](https://claude.ai/artifact/DbgKBcmAnR2AWgT9yeHtWD). Its index shows the same record with the owner's notes and accepted designs. Updated 19 Dec 2026. The layouts are in Shared; the applications adopt them page by page.

| Application | Pages | Web concepts | Shared samples | Samples with a picture | Pages with app pictures |
| --- | ---: | ---: | ---: | ---: | ---: |
| Bethesda Multitool | 29 | 29 | 29 | 29 | 7 |
| Neversoft Multitool | 14 | 14 | 14 | 14 | 5 |
| AWE Multitool | 17 | 17 | 17 | 17 | 5 |
| Oregon Trail Viewer | 10 | 10 | 10 | 10 | 4 |
| Document Multitool | 3 | 3 | 3 | 3 | 0 |
| **Total** | **73** | **73** | **73** | **73** | **21** |

## Native follow-up on 19 Dec

The 18 Dec pictures below predate the new folder rows, thumbnail sizing and filtered tabs. The AWE and Neversoft pictures show the root while their concepts show a subfolder. Only the Oregon comparison shows the same folder. The app and concept captures use different pane widths. Check them again at matching sizes before signing off.

| View | Observed in the app on 18 Dec | Still to check in a running app |
| --- | --- | --- |
| AWE Files | Model cards at the archive root, including placeholders. No preview selected. | Open a child folder, select a texture and return from the specialist tools. |
| Neversoft Files | The saved Details preference shows the file list. | Check thumbnail cards and Models scope inside an archive. Check skeleton and animation commands in Model converter. |
| Oregon Files | DLL and EXE cards, recorded audio waveforms, player and extraction button. | Check Textures and Audio alongside Files. Check embedded resources and selection across tabs. |
| Oregon Trail | Route and filtering at the start of the toolbar, zoom commands at the end. | Play and the route diagram remain proposals. |

For all four game browsers, verify the Folders switch without changing the tree or checked files. Open a folder from both layouts. Shrink thumbnails to Details, then restore them. Confirm search, preview and selection survive. Check that the bottom-left status gives way to more specific progress and that changing pages prevents late updates from taking over.

## Reviewing revisions

Open a page in the review, then choose **Feedback** to leave a note or **Accept this design**. An acceptance holds for that concept version only. A changed design asks again.

Every page has a native sample in the Control Gallery, drawn on the date given and compared with the concept at the same window size. The samples were driven by a script outside the desktop, not yet by hand. Their renderer commands, file pickers, exports and links to other pages do nothing. The owner reviews the pages in the applications once they use these layouts.

## What the columns mean

- **Concept** is the version shown in the review bar. Every concept passed its scripted workflow check and a layout measurement at widths of 400, 760, 1280 and 2560 pixels. These are browser results, not proof of the apps or the Gallery.
- **Shared sample** is the route to open: `Slfx77.Multitool.ControlGallery --workspace <concept folder> --route <route>`. The samples read their content from the private concept folder.
- **Sample picture** and **App pictures** give dates. The pictures stay outside Git.
- **App source** was compared at the commit under [Source references](#source-references). A dash means the app has no such page.

## Bethesda Multitool

Source paths start at `src/BethesdaMultitool/App/`.

| Area | Page | Concept | Shared sample | Sample picture | App pictures | App source | Differences and open questions |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Assets | Files | AB3 | `#assets/nv/files` | 2026-12-17 | 2026-12-11 | `Tabs/AssetBrowser/AssetBrowserTab.xaml`, `Tabs/AssetBrowser/AssetBrowserTab.Preview.cs`, `Tabs/AssetBrowser/AssetExtractionSettingsPane.cs` | Not in the mockup: Add-on archives show a file count only; pictures are held for seven texture folders and 3D for eight models.<br>Not in the mockup: Fallout, Daggerfall and Skyrim hold a few files each, opened with Open file or Open folder; Shadowkey's pack slots, Back to the quest (Daggerfall) and View Offset in File (memory dumps) are missing. |
| Assets | Models | AB3 | `#assets/nv/models` | 2026-12-17 | — | `Tabs/AssetBrowser/AssetBrowserTab.TypeFilter.cs`, `Tabs/AssetBrowser/AssetModelDetailsPanel.cs`, `Tabs/AssetBrowser/AssetBrowserTab.ModelAnimation.cs` | Proposed: Its own tab here; the app reaches it as a filter or pane of the Assets browser. |
| Assets | Textures | AB3 | `#assets/nv/textures` | 2026-12-17 | — | `Tabs/AssetBrowser/AssetBrowserTab.TypeFilter.cs`, `Tabs/AssetBrowser/AssetBrowserTab.Gallery.cs` | Proposed: Its own tab here; the app reaches it as a filter or pane of the Assets browser. |
| Assets | Audio | AB3 | `#assets/nv/audio` | 2026-12-17 | — | `Tabs/AssetBrowser/AssetBrowserTab.TypeFilter.cs` | Proposed: Its own tab here; the app reaches it as a filter or pane of the Assets browser.<br>Not in the mockup: Sound is held for one file. |
| Assets | Batch Export | AB3 | `#assets/nv/batch` | 2026-12-17 | — | `Tabs/AssetBrowser/AssetBrowserTab.Export.cs`, `Tabs/AssetBrowser/AssetExtractionRunView.cs` | Proposed: Its own tab here; the app reaches it as a filter or pane of the Assets browser. |
| Data | Overview | BO2 | `#overview/nv` | 2026-12-17 | 2026-12-11 | `Tabs/SingleFile/SingleFileTab.Analysis.cs`, `Tabs/SingleFile/SingleFileTab.LoadOrder.cs` | Proposed: Find in counts and Copy summary. |
| Data | Records | R1 | `#records/nv/0x00092BD2` | 2026-12-17 | 2026-12-11 | `Tabs/SingleFile/SingleFileTab.TreeBuilder.cs`, `Tabs/SingleFile/SingleFileTab.Display.cs`, `Helpers/PropertyPanel/PropertyPanelBuilder.cs` | Not in the mockup: Each record type holds its first 30 rows; search and sort cover those.<br>Proposed: Type families shared by every tool; the app has 12 categories of its own.<br>Proposed: Decompiled scripts declare their variables so they compile; the app's text does not yet.<br>Shared sample: Below about 1280 the hair color's hex value wraps to a second line. |
| Data | Dialogue | D1 | `#dialogue/nv/lines` | 2026-12-17 | 2026-12-11 | `Tabs/SingleFile/SingleFileTab.DialogueViewer.cs`, `Tabs/SingleFile/SingleFileTab.DialogueAudio.cs`, `Tabs/DialogueLinesView.cs`, `Tabs/DialogueChoicesView.cs` | Not in the mockup: The speaker is a drawn stand-in; the app moves the actor's own face from the lip-sync file.<br>Proposed: Play chooses a sample quest state to show blocked and available replies. |
| Data | Dialogue Views | DV1 | `#views/skyrim` | 2026-12-17 | — | `Tabs/SingleFile/SingleFileTab.DialogueViews.cs`, `Controls/DialogueViewsControl.Tables.cs` | Not in the mockup: Diagrams are prepared for Skyrim.esm; a folder or ZIP of your own is read in the browser only. |
| Data | Actors | A1 | `#actors/nv` | 2026-12-17 | 2026-12-11 | `Tabs/SingleFile/SingleFileTab.NpcBrowser.cs`, `Tabs/SingleFile/SingleFileTab.ActorDetails.cs`, `Controls/Actors/ActorListPanel.xaml`, `Controls/Actors/ActorPlaybackBar.xaml` | Not in the mockup: Sunny Smiles is the one actor drawn in 3D, with a cut of her clips; the others show their thumbnail and values. |
| Data | Layouts | BL2 | `#layouts/nv` | 2026-12-17 | — | `Tabs/SingleFile/FalloutTerminalLayoutsView.cs`, `Tabs/SingleFile/SingleFileTab.Navigation.cs` | Proposed: Notes, books, messages, load screens and menus; the app's Layouts tab draws Fallout terminals and Daggerfall books. |
| Data | Unused Content | U1 | `#unused/nv` | 2026-12-17 | — | — | Proposed: The whole tab. Lists are samples of one analysis run; the counts are complete.<br>Shared sample: Left out of mockup and sample: the comparison with Fallout 3, file sizes by verdict, the table of types by verdict, and the notes on tiers 3 and 4. |
| Data | Reports | BR2 | `#reports/nv` | 2026-12-17 | — | `Tabs/SingleFile/SingleFileTab.FileOperations.cs`, `Tabs/SingleFile/SingleFileTab.xaml` | Not in the mockup: Each report holds its first 200 lines. |
| Maps | Worldspaces | BMP1 | `#maps/nv` | 2026-12-17 | 2026-12-10 | `Controls/WorldMap/WorldMapControl.xaml`, `Controls/WorldView3D/WorldView3DControl.xaml`, `Tabs/SingleFile/WorldPanelRail.xaml`, `Controls/WorldMap/WorldMapExportPanel.xaml` | Not in the mockup: 3D draws terrain and points, no meshes.<br>Not in the mockup: The memory dump settings are listed and change nothing.<br>Proposed: Locations squares for Morrowind's named cells, shown on New Vegas.<br>Owner asked 2026-12-18: 2D lighting for rendered models in the view and the export (off, time of day, weather); Trim cells without landscape for the export bounds; the export keeps every control the app has (layer, scale, long edge, include, tiled, folder, file name, output size, preview). Open in the sample until it is updated; backend with bethesda-claude.<br>App bug 2026-12-18: rendered models flicker for a while when first turned on. |
| Maps | Locations (Stormhold and Dawnstar) | BML1 | `#maps/nv/travels/stormhold/1/art/settings` | 2026-12-17 | — | `Tabs/AssetBrowser/ClassicWorldMapPane.cs`, `Tabs/AssetBrowser/ClassicTravelsViewChoice.cs`, `Tabs/AssetBrowser/ClassicTravelsExportPanel.cs` | Not in the mockup: 3D and Original Art are recorded pictures for locations 1 and 2. |
| Maps | Zones (Shadowkey and Oblivion for PSP) | BMZ1 | `#maps/nv/zones/shadowkey/azra/split/filters` | 2026-12-17 | — | `Tabs/AssetBrowser/AssetBrowserTab.Shadowkey.cs`, `Tabs/AssetBrowser/ClassicWorldMapPane.cs` | Not in the mockup: The 3D view is a recorded picture for three zones. |
| Maps | Levels (Oblivion mobile builds) | BMO1 | `#maps/nv/mobile/en0714/l01_1/settings` | 2026-12-17 | — | `Tabs/AssetBrowser/ClassicWorldMapPane.cs`, `Tabs/AssetBrowser/AssetMapCommand.cs` | Not in the mockup: Performance times are the web page's, not the app's. |
| Tools | Archive Extractor | BA2 | `#tools/nv/archive` | 2026-12-17 | — | `Tabs/BsaExtractorTab.xaml` | Shared sample: The window for compiled Papyrus scripts is not built. |
| Tools | Model Tools | M1 | `#models/nv/viewer/hamradio` | 2026-12-17 | — | `Tabs/NifConverterTab.xaml`, `Controls/BethesdaSceneViewer/BethesdaSceneViewerControl.xaml` | Proposed: Choices for textures, lighting and background beside the preview; the app has one viewer background.<br>Shared sample: Compare with Xbox 360 shows the same picture on both sides; an application passes its own two models. |
| Tools | Game Repacker | GR2 | `#repack/nv` | 2026-12-17 | — | `Tabs/RepackerTab.xaml` | Not in the mockup: The export names its files and saves nothing. |
| Tools | DDX to DDS Converter | DD2 | `#ddx/nv` | 2026-12-17 | — | `Tabs/DdxConverterTab.xaml` | — |
| Memory Dumps | File Carver · Overview | FC2 | `#file/nv/dump/overview` | 2026-12-17 | — | `Tabs/RecoverySourceBar.xaml`, `Tabs/SingleFile/SingleFileTab.Analysis.cs` | — |
| Memory Dumps | File Carver · Raw View | FC2 | `#file/nv/dump/raw` | 2026-12-17 | — | `HexViewer/HexViewerControl.xaml` | Shared sample: The search panel inside the hex view was not compared with the mockup. |
| Memory Dumps | File Carver · Coverage | FC2 | `#file/nv/xex23/coverage` | 2026-12-17 | — | `Tabs/SingleFile/SingleFileTab.Analysis.cs`, `Tabs/SingleFile/SingleFileTab.Navigation.cs` | — |
| Memory Dumps | File Carver · Reports | FC2 | `#file/nv/xex23/reports` | 2026-12-17 | — | `Tabs/SingleFile/SingleFileTab.FileOperations.cs` | Not in the mockup: Report exports write nothing. |
| Memory Dumps | DMP to ESM Converter | DM2 | `#dmp/nv` | 2026-12-17 | — | `Tabs/DmpToEsmConverterTab.xaml` | Not in the mockup: Convert replays a sample of one recorded log. |
| Memory Dumps | Batch Dump Analysis | BT2 | `#batch/nv` | 2026-12-17 | 2026-12-11 | `Tabs/BatchModeTab.xaml` | — |
| Diagnostics | Resources and log | DG2 | `#diagnostics/nv` | 2026-12-17 | — | `Tabs/DiagnosticsTab.xaml` | Not in the mockup: Live figures are the web page's own; the registry example is one recorded snapshot. |
| Settings | Preferences | S2 | `#settings/nv` | 2026-12-17 | — | `Tabs/ApplicationSettingsTab.xaml`, `Tabs/ViewerBackdropSettingsCard.xaml`, `Tabs/PerformanceSettingsCard.xaml` | Not in the mockup: Changes last until the page reloads; cache sizes are sample figures.<br>Shared sample: The time fields are Windows' own control and look different from the mockup.<br>Proposed: External tools (FFmpeg, Blender) as a settings group; the app has no such setting today. |

## Neversoft Multitool

Source paths start at `src/NeversoftMultitool/App/`.

| Area | Page | Concept | Shared sample | Sample picture | App pictures | App source | Differences and open questions |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Assets | Files | NA3 | `#assets/t2/files` | 2026-12-17 | 2026-12-18 | `Tabs/Files/FilesTab.xaml`, `Tabs/Files/FilesExtractionPane.xaml`, `Tabs/Files/FilesAudioSurface.xaml` | Not in the mockup: One full build (THPS2 for PlayStation), with models drawn for a sample of its files; two phone games hold their sprite sequences and a posed rider for three of 69 clips.<br>Proposed: Original hardware: the checks Warped textures and Reduced colors, both off. NMT's renderer has the two switches since 3447c12a, but no control for them. |
| Assets | Models | NA3 | `#assets/t2/models` | 2026-12-17 | 2026-12-11 | `Tabs/Files/FilesTab.xaml.cs`, `Tabs/MeshConverterTab.xaml` | Models filters Files. Model converter retains specialist commands.<br>Not in the mockup: Visibility groups are a made-up example and the conversion details hold no report; skeletons and animation banks from other files cannot be chosen. |
| Assets | Batch Export | NA3 | `#assets/t2/batch` | 2026-12-17 | — | `Tabs/Files/FilesExtractionPane.xaml`, `Tabs/Files/FilesExtractionRun.cs` | Proposed: Its own tab here; the app reaches it as a filter or pane of the Assets browser. |
| Data | Overview | NO2 | `#overview/t2` | 2026-12-17 | — | `Tabs/GameDataTab.cs` | — |
| Data | Records | NR1 | `#records/t2` | 2026-12-17 | 2026-12-11 | `Tabs/GameDataTab.cs` | Not in the mockup: The app draws only the rows in view and caps a group at 1,000; the parts table here draws all 1,113.<br>Proposed: Pictures the app names without a link are linked and shown. |
| Data | Actors | N1 | `#actors/t2/s0` | 2026-12-17 | — | — | Proposed: The whole tab; the app has no Actors page.<br>Proposed: Original hardware: the checks Warped textures and Reduced colors, both off. NMT's renderer has the two switches since 3447c12a, but no control for them.<br>Open: the owner's note in the review |
| Data | Layouts | NML1 | `#layouts/t2` | 2026-12-17 | 2026-12-11 | `Tabs/Thug2LayoutsPane.cs` | Proposed: The drawn menu preview and the reasons an item shows; the app lists the items. |
| Data | Script Decompiler | SD2 | `#scripts/t2/thps2-psx` | 2026-12-17 | — | `Tabs/ScriptDecompilerTab.xaml` | Not in the mockup: 35 sample files from six sources; the app opens any source. |
| Data | Saved games (memory cards and save folders) | SG7 | `#saves/0/2` | 2026-12-17 | — | — | Proposed: The whole view. Every card and save is invented.<br>Not in the mockup: Opening the saved skater in Actors and the park in Maps; skaters and parks of American Wasteland; the saved Fallout character as a model.<br>Shared sample: The PlayStation reader was tested on made-up cards only. |
| Maps | Levels | NL3 | `#maps/t2` | 2026-12-17 | 2026-12-11 | `Tabs/LevelsTab.xaml`, `Tabs/NativeLevelPreview.cs` | Not in the mockup: Ten THPS2 parks, three Game Boy Color games, one Game Boy Advance game and Santa Monica, which shows two saved pictures in place of 3D.<br>Not in the mockup: Fly, Walk and Orthographic change the hint only.<br>Proposed: Original hardware: the checks Warped textures and Reduced colors, both off. NMT's renderer has the two switches since 3447c12a, but no control for them. |
| Tools | Archive Extractor | AE2 | `#tools/t2/archive` | 2026-12-17 | — | `Tabs/ArchiveExtractorTab.xaml` | — |
| Tools | Game Unpacker | GU2 | `#tools/t2/unpack` | 2026-12-17 | — | `Tabs/UnpackTab.xaml` | — |
| Tools | Hash Reviewer | HR1 | `#hash/t2` | 2026-12-17 | — | `Tabs/HashReviewerTab.xaml` | Proposed: Pending and Reviewed lists, Save session and Load session.<br>Not in the mockup: Decisions last until the page reloads.<br>Shared sample: The address for the texture list opens the first list; choose Textures on the page. |
| Settings | Preferences | S2 | `#settings/t2` | 2026-12-17 | — | `MainWindow.xaml.cs` | Not in the mockup: Changes last until the page reloads; cache sizes are sample figures.<br>Proposed: External tools (Blender, SoundFont, FluidSynth) as a settings group; the apps keep them in export panes. |

## AWE Multitool

Source paths start at `src/AweMultitool/App/`.

| Area | Page | Concept | Shared sample | Sample picture | App pictures | App source | Differences and open questions |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Assets | Files | AA2 | `#assets/jimmy/files` | 2026-12-17 | 2026-12-18 | `Tabs/ArchiveTab.cs`, `Tabs/ArchiveGalleryItem.cs` | Not in the mockup: A few small models are drawn in 3D; sounds are near the original, not equal. |
| Assets | Models | AA3 | `#assets/jimmy/models` | 2026-12-17 | 2026-12-11 | `Tabs/ArchiveTab.cs`, `Tabs/ModelsTab.xaml`, `Controls/ModelViewerControl.xaml` | Filtered Files view. The dedicated tools remain available. Not in the mockup: Source checks, source JSON, the Blender package and texture export are simulated. The outfit choice of Battle for Bikini Bottom is missing: no such game is held. |
| Assets | Textures | AA2 | `#assets/jimmy/textures` | 2026-12-17 | 2026-12-11 | `Tabs/ArchiveTab.cs`, `Tabs/TexturesTab.xaml` | Filtered Files view. The dedicated tools remain available. |
| Assets | Audio | AA2 | `#assets/jimmy/audio` | 2026-12-17 | — | `Tabs/ArchiveTab.cs`, `Tabs/AudioTab.xaml` | Filtered Files view. The dedicated tools remain available. |
| Assets | Batch Export | AA2 | `#assets/jimmy/batch` | 2026-12-17 | — | `Tabs/ArchiveTab.ModelExport.cs`, `Tabs/ArchiveTab.ImageExport.cs` | Proposed: Its own tab here; the app reaches it as a filter or pane of the Assets browser. |
| Folder Data | Overview | AO1 | `#overview/jimmy` | 2026-12-17 | — | `Data/OverviewTabAdapter.cs`, `Data/DataWorkspace.cs` | Proposed: Find in counts and Copy summary. |
| Folder Data | Records | ARE1 | `#records/jimmy/lights` | 2026-12-17 | — | `Tabs/ScriptsTab.xaml`, `Tabs/ScriptsTab.Contents.cs` | Not in the mockup: Items are held for 5 of 138 files; the rest are listed. |
| Folder Data | Dialogue | ADI1 | `#dialogue/jimmy/lights` | 2026-12-17 | — | `Data/DialogueTabAdapter.cs`, `Tabs/ScriptsTab.Audio.cs` | Not in the mockup: Lines are held for a few small tables; voices play as a silent timeline. |
| Folder Data | Actors | AAC1 | `#actors/jimmy` | 2026-12-17 | 2026-12-11 | `Data/ActorsTabAdapter.cs` | Not in the mockup: A few small models are drawn; every row and thumbnail is listed. An animation from another file is simulated. |
| Folder Data | Unused Content | AC3 | `#unused/jimmy` | 2026-12-17 | — | `Tabs/RecoveryTab.xaml`, `Tabs/RecoveryTab.Preview.cs` | Proposed: Its place: in the app it is the tool OMT carving.<br>Not in the mockup: Jimmy Negatron's recovery has no sample. |
| Folder Data | Reports | AR1 | `#reports/jimmy` | 2026-12-17 | — | `Data/ReportsTabAdapter.cs` | Not in the mockup: The three SpongeBob folders hold a sample of their reports. |
| Archive Data | Overview | AVO1 | `#awe-archive/jimmy/water/overview` | 2026-12-17 | — | `Data/ArchiveDataWorkspace.cs` | Proposed: Records by type, Find in counts and Copy summary.<br>Not in the mockup: data1.cab's Overview. |
| Archive Data | Records | AVR1 | `#awe-archive/jimmy/water/records` | 2026-12-17 | — | `Data/ArchiveDataWorkspace.cs`, `Tabs/ArchiveTab.cs` | Not in the mockup: The record preview, and Expand OMT files for a cabinet.<br>Not in the mockup: data1.cab's records. |
| Archive Data | Dialogue | AVD1 | `#awe-archive/jimmy/employee/dialogue` | 2026-12-17 | — | `Data/ArchiveDataWorkspace.cs`, `Data/DialogueTabAdapter.cs` | Not in the mockup: Lines are held for 5 of 50 tables. |
| Maps | Levels, scenes and walk grids | AMP1 | `#maps/jimmy` | 2026-12-17 | 2026-12-11 | `Helpers/AweWorldCatalogPane.cs`, `Helpers/AweWorldMapExportPanel.cs`, `Tabs/LevelsTab.xaml`, `Tabs/ScenesTab.xaml`, `Tabs/Gen4Tab.xaml` | Not in the mockup: The app's level list also holds props and skies, each with its own GLB export.<br>Proposed: Scenario entities list, the entities-in-story count and Reset scenario; the app has scenario layers and story progress only. |
| Tools | Game setup | AG2 | `#tools/jimmy/setup` | 2026-12-17 | — | `Tabs/GameSetupTab.xaml` | — |
| Settings | Preferences | S2 | `#settings/jimmy` | 2026-12-17 | — | `MainWindow.xaml.cs` | Not in the mockup: Changes last until the page reloads; cache sizes are sample figures.<br>Proposed: External tools (FFmpeg, Blender) as a settings group; the app has no such setting today. |

## Oregon Trail Viewer

Source paths start at `src/OregonTrailViewer/App/`.

| Area | Page | Concept | Shared sample | Sample picture | App pictures | App source | Differences and open questions |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Assets | Files | OA2 | `#assets/ot/files` | 2026-12-17 | 2026-12-18 | `Pages/BatchConverterPage.xaml`, `Pages/BatchConverterPage.Conversion.cs` | Not in the mockup: The three songs and most recordings play as a silent clock. |
| Assets | Textures | OA2 | `#assets/ot/textures` | 2026-12-17 | — | `Pages/BatchConverterPage.Thumbnails.cs` | Filtered Files view. Reuses the open catalog and its extraction checks. |
| Assets | Audio | OA2 | `#assets/ot/audio` | 2026-12-17 | — | `Pages/BatchConverterPage.Midi.cs` | Filtered Files view. Reuses the open catalog and its extraction checks. |
| Assets | Batch Export | OA2 | `#assets/ot/batch` | 2026-12-17 | — | `Controls/ConversionResultsView.xaml` | Proposed: Its own tab here; the app reaches it as a filter or pane of the Assets browser.<br>Proposed: The type filter with Select all in place of the app's twelve category switches. |
| Data | Overview | OO1 | `#overview/ot` | 2026-12-17 | — | `Data/CatalogDataView.cs`, `Data/CatalogExtractionPanel.cs`, `Controls/CatalogTableView.xaml` | Not in the mockup: The byte view holds the first 256 bytes of a resource. |
| Data | Records | OD1 | `#records/ot` | 2026-12-17 | 2026-12-11 | `Data/DialogRecordsPage.cs` | Not in the mockup: A module opened alone, and the Windows 3.1 text records, are on the v17 site. |
| Data | Layouts | OL1 | `#layouts/ot` | 2026-12-17 | 2026-12-11 | `Data/CatalogDataView.cs` | Proposed: The page list with search, the page text, details and button pictures; the app turns pages. |
| Data | Reports | OR1 | `#reports/ot` | 2026-12-17 | — | `Data/OregonReportsPage.cs` | — |
| Maps | Trail | OM1 | `#maps/ot` | 2026-12-17 | 2026-12-18 | `Data/TrailMapsPane.cs`, `Data/TrailMapPreview.cs` | Proposed: Play, the strip of stops, the other routes as dashed lines, playback speed, and the Landmarks layer with Landmark names, Color scheme and Image brightness. |
| Settings | Preferences | S2 | `#settings/ot` | 2026-12-17 | — | `MainWindow.xaml.cs` | Not in the mockup: Changes last until the page reloads; cache sizes are sample figures. |

## Document Multitool

Source paths start at `src/Slfx77.Documents.WinUI/`.

| Area | Page | Concept | Shared sample | Sample picture | App pictures | App source | Differences and open questions |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Files | File browser | DF1 | `#files/document` | 2026-12-17 | — | `Views/DocumentsPane.xaml`, `Views/DatabaseView.xaml`, `FixedPagePane.cs`, `MediaPane.cs` | Not in the mockup: Presentations, subfolders, and loading and cancel states. Word, mail, Flash and spreadsheet files are made-up samples.<br>Proposed: Output review, Save page as PNG, Extract contents and an archive's structure. |
| Wiki | Wiki | DW1 | `#wiki/document` | 2026-12-17 | — | `WikiPane.cs` | Not in the mockup: Three sample pages stand in for the folder's generated site.<br>Shared sample: The heading stands about 10 pixels higher than in the mockup. |
| Settings | Preferences | S2 | `#settings/document` | 2026-12-17 | — | `Views/DocumentSettingsPanel.xaml` | Not in the mockup: Changes last until the page reloads; cache sizes are sample figures. |

## Build once in Shared

Standard controls are 32 pixels high with 14 on 20 text, the Source path and its buttons 28, the tabs 40, and the rail 216 wide. The review keeps these on every page at widths from 1280. Extend the control that exists before adding one.

| Block | Pages | Shared controls today | What the concept settles |
| --- | --- | --- | --- |
| Page frame | Every Explore page and File Carver | `ApplicationShell`, `SourceBar`, `DataTabHost`, `WorkspaceColumns`, `WorkspacePane`, `PanelTabs`, `PanelSection`, `PanelRow` | Rail grouped by purpose; Source and Detected labels in one column; tabs in one order, leaving out what a game lacks; panes that fold to 38 pixels |
| Asset browser | Assets in Bethesda, Neversoft, AWE and Oregon Trail; Document Files | `AssetBrowserLayout`, `AssetTreePane`, `AssetResultsView`, `ThumbnailGallery`, `AssetInspectorView`, `ExtractionPanel`, `FileWorkspace` | The five tabs are one browser with a type filter; tiles scale small pictures by whole numbers; the preview is centered |
| Record browser | Records in every tool | `RecordWorkspace`, `RecordTable`, `RecordToolbar`, `RecordHead`, `RecordView` | Types, table, inspector; Simple list; expandable headers, banded rows, rows that open for textures, lists and scripts; code blocks with linked IDs |
| Dialogue | Dialogue in Bethesda and AWE | `DialogueWorkspace`, `DocumentWorkspace`, `LineQuote`, `ReplyList`, `SlotList`, `NativeMediaPreview` | Topics, lines, Play and the speaker preview on one page |
| Diagrams | Dialogue Views in Bethesda | `DiagramView`, `ZoomBar` | Branches drawn like the Creation Kit's, with a record panel |
| Actors | Actors in Bethesda, Neversoft and AWE | `ActorWorkspace`, `ModelStage`, `ThumbnailGallery` | List beside a live preview; each game has its own detail tabs, then Render and Model; tiles face the viewer with a slight turn to the right |
| Layouts | Layouts in Bethesda, Neversoft and Oregon Trail | `DocumentWorkspace`, `GameTextScreen`, `GameMessageBox`, `GameBookPage`, `OutlineList`, `CodeView` | Kinds with counts, a page list with search, the drawn page, details with links to records |
| Maps | Maps in all four games' tools | `MapWorkspace`, `MapStage`, `MarkerInspection`, `FilterButton`, `RouteStrip`, `TravelBar`, `ListFlyout` | One right panel with tabs; long filter buttons, neutral when off and tinted when on |
| Saved games | Saved games in every tool that has them | `SaveWorkspace`, `SaveIconView`, `PageTable` | Saves, then the chosen save's pages; PlayStation 2 icons turn and play |
| Reports and overview | Overview and Reports in every tool, File Carver | `OverviewView`, `ReportsView`, `AnalysisWorkspace`, `CoverageWorkspace` | Count cards that leave out zero; a report list beside its text |
| Hex | File Carver Raw View, Oregon Trail Overview | `HexView`, `RawWorkspace`, `ReaderPane` | Hex and text side by side, one gap category |
| Scripts | Script Decompiler in Neversoft, scripts in records | `ScriptWorkspace`, `CodeView` | Files, nodes and text; highlighted, with linked names |
| Tools | The extractors, converters and the Hash Reviewer | `ToolWorkspace`, `ToolBar`, `ScanWorkspace`, `ModelWorkspace`, `OrderedList`, `OutputBar` | Paths, a command bar, one table, options beside it; progress with Cancel, then the result |
| Settings | Settings in all five applications | `SettingsView`, `SettingsGroup`, `SettingsRow`, `BackgroundPicker` | One page of groups; each application leaves out the groups it does not use |

## Adopting a page

1. Move the application's pin to a Shared commit from `6aad7d1e` on.
2. Move the page onto the Shared layout its sample uses; leave out the modules the game has no data for.
3. Every entry under Differences needs an answer: built, dropped by the owner, or still open.
4. Compare the running application with the sample at the same window size, and keep the old page until the owner has tested the new one.

## Source references

| Project | Commit | Where pages are registered |
| --- | --- | --- |
| Bethesda | `2a0cad55c` | `MainWindow.xaml`, `Tabs/Explore/ExploreTab.xaml.cs`, `Tabs/SingleFile/SingleFileTab.xaml.cs`, `Core/Ui/ExplorePanePolicy.cs`, `Core/Ui/AnalysisSubTabPolicy.cs` |
| Neversoft | `3447c12a` | `MainWindow.xaml`, `ExploreWorkspace.cs`, `Tabs/GameDataTab.cs` |
| AWE | `bd12c53d` | `MainWindow.xaml.cs`, `Data/DataWorkspace.cs`, `Data/ArchiveDataWorkspace.cs`, `Core/Presentation/Data/AweDataTabPolicy.cs` |
| Document | `cc4fbe6` | `MainWindow.xaml.cs`, `Views/DocumentsPane.xaml`, `Views/DatabaseView.xaml`, `WikiPane.cs`, `Views/DocumentSettingsPanel.xaml` |
| Oregon Trail | `ea2ac0b` | `MainWindow.xaml.cs`, `Data/CatalogDataView.cs` |

The tables come from `TestOutput/design-review-claude/build_record.py`. Codex's matrix of 58 views, with its links into the v17 review, is this file at `5bda7737`. The [17 proposed groups for CLI-only capabilities](CLI-CONCEPTS.md) are counted separately.
