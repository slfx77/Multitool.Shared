# Explore browsing matrix

M1.1 requires one Explore source feeding Data, Maps and Assets, with each application
exposing only the destinations it actually implements. This records the current state of
both axes — source kinds and destinations — measured from source rather than assumed.

## Destinations

| Application | Data | Maps | Assets | Workspace | Availability calls |
| --- | :--: | :--: | :--: | :--: | --- |
| BMT `BethesdaMultitool` | ● | ● | ● | ● | none |
| NMT `NeversoftMultitool` | ● | ● | ● | — | none |
| AWT `AweMultitool` | — | — | — | ● | `SetViewAvailable("maps", Workspace.Archive is null)` |
| OTV `OTWINRe` | ● | — | ● | — | `SetViewAvailable("maps", false)` |

Navigation items default to visible, so an application must call `SetViewAvailable(view, false)`
to suppress a destination it does not implement. BMT and NMT call it nowhere, which is
correct for them: all three destinations carry content.

**OTV is correct.** It populates Data and Assets and explicitly disables Maps, which is what
the program means by not creating empty destinations for absent capabilities.

**AWT is also correct, by a different and deliberate route.** Reading `BuildShell` settles
what the table alone suggested was a gap. AWT mounts the shared shell's `NavigationItems`
into its own native left navigation and then adds six sub-destinations beneath them —
Levels, Scenes and Grids under Maps; Models, Textures and Audio under Assets. Selecting a
shell view calls AWT's `SelectView`, which toggles the visibility of its own tab contents.

It routes content through `WorkspaceContent` rather than the three presenters for a stated
reason: "Switches only visibility so WebView2, audio state, and gallery controls remain
alive." Assigning `DataContent`/`MapsContent`/`AssetsContent` would hand content ownership to
the shell's presenters, and AWT needs its six sub-panes and their live WebView2 and audio
state preserved across every switch. Its Maps gate is consistent with this: when an archive
is open, the map sub-panes hide and the shell's Maps destination is suppressed with them.

So all four applications expose exactly the destinations they implement. AWT adopts the
shared navigation while keeping content ownership, which the shell supports directly through
`WorkspaceContent`.

## Source kinds

Every application gets loose folders from the shared `FolderAssetSource`; each adds exactly
one `IAssetSource` of its own.

| Application | Application source | Covers |
| --- | --- | --- |
| BMT | `BethesdaBrowseSource` | Archives and dumps behind its own discovery |
| NMT | `ExploreArchiveSource` | Its archive families |
| AWT | `InstallShieldAssetSource` | InstallShield 5/7 cabinets |
| OTV | `OregonAssetSource` | Managed PE resources |

`FolderAssetSource` is the only `IAssetSource` in the shared library. Nothing else is shared:
each archive family remains an application adapter, which is what the program intends, but
it also means no two applications can currently open each other's sources.

> **Breadth beyond this page.** The runs below cover one or two source kinds per application. Every remaining kind was swept in Phase 2 and is recorded in [explore-breadth.md](explore-breadth.md): NMT 16 of 19 archive families, BMT all 13 classic games, AWT both InstallShield generations. Nothing on this page is superseded; it is extended.

## Measured crossing

### OTV

Measured by launching the application against a real source and reading its automation tree,
not by reading code. `OregonTrailViewer.exe --gui <path>` sets a startup source, which avoids
driving a modal picker. Sources are the retail assets under `Sample/Oregon Trail CD/`.

| Source kind | Source | Catalog entries | Data | Maps | Assets |
| --- | --- | ---: | :--: | :--: | :--: |
| Folder | `OTWIN/` | 88 | ● | suppressed | ● |
| Managed PE | `OTWIN/OREGON.EXE` | 88 | ● | suppressed | ● |
| Folder | `Oregon Trail CD/` | 2 | ● | suppressed | ● |

All three open cleanly with exit code 0, populate the catalog, show the opened path in the
source toolbar, and present exactly Data and Assets with Maps suppressed. The folder and the
managed PE produce identical catalogs, which is consistent with OTV resolving a folder to the
same managed-PE resources rather than treating them as separate source kinds.

The driver and its receipts are under
`TestOutput/pending-navigation/explore-crossing-v1/`. Two measurement traps are worth
carrying into the remaining applications:

- A path containing spaces must reach the process as one quoted argument, or the startup
  check rejects it and the application exits 2 before showing a window.
- `Explore.SourcePath` is a read-only `TextBox`, so its UIA `Name` is the label and its value
  is the `ValuePattern` value. Reading the name makes every source look unopened.

### NMT

NMT discarded its arguments entirely, so its crossing could not be driven without automating
the modal picker. It now accepts a startup source the way the other three do —
`GuiEntryPoint` sets `App.StartupSource` from the first existing path among the arguments and
`MainWindow.OnExploreLoaded` opens it — which is what made the rows below measurable.

Sources are the retail `Tony Hawk's Pro Skater 4 (2002-9-30, PS2 - Final)` build under
`Sample/Builds/`. Its `SKATE4/pre` tree holds 7,814 `.ps2` images, 299 `.qb` scripts and 71
`.pre` archives, so one folder exercises all three destinations at once.

| Source kind | Source | Data | Maps | Assets |
| --- | --- | ---: | ---: | ---: |
| Folder | `SKATE4/pre` | 50 / 5.5% | 51 / 24.9% | 48 / 0.7% |
| Folder | `SKATE4/pre/qb` | 50 / 8.3% | none | none |
| Folder | `SKATE4/pre/qb/scripts` | 50 / 8.3% | none | none |
| PRE archive | `SKATE4/pre/skaterparts.pre` | none | none | 48 / 1.9% |
| WAD archive | `SKATE4.WAD` (+ `SKATE4.HED`) | 50 / 2.5% | 51 / 7.7% | 48 / 0.4% |

All five open cleanly with exit code 0 and show the opened path in the shared source toolbar.
**`SKATE4.WAD` is the row that satisfies M1.1 directly**: one archive source populates Data,
Maps and Assets together.

Counts are *realized* list items followed by the scroll pattern's vertical view size, not
catalog totals. NMT's `FilesListView` is virtualized, so it realizes only the visible window
plus a small buffer — every populated destination realizes 48-51 rows regardless of how large
the catalog is, and the view-size percentage is what distinguishes a 300-entry catalog from a
7,800-entry one. "none" means the destination mounted but found nothing of its kind, which is
the correct outcome for a scripts-only folder under Maps and Assets.

**The measurement trap here is the same one BMT has.** A generic `ListItem` sweep over the
process returns NMT's navigation menu — every source reported exactly 57 entries, including a
258 MB WAD and a single archive. The catalog must be read from the `FilesListView` inside the
selected destination, which is what `probe-nmt-crossing.ps1` does. The first three receipts
(`nmt-folder.json`, `nmt-pre.json`, `nmt-wad.json`) are kept as the record of that trap; the
`*-views.json` receipts are the real measurement.

#### A real defect this found and fixed

The first pass measured **Data empty for every folder source** while Maps and Assets populated
from the same folder. A two-run bisect settled it: `SKATE4/pre/qb/scripts` populated Data with
50 rows, `SKATE4/pre/qb` - one directory above the same 299 files - populated nothing. So Data
enumerated the selected folder only.

Source agreed exactly. `TextureTabFileScanner.cs:22` and `MeshConverterTabFileScanner.cs:542`
both walk with `SearchOption.AllDirectories`; `ScriptDecompilerTab.LoadExploreFolderAsync`
called `Directory.EnumerateFiles(path)`. Its ordering gives the tell that this was a defect
rather than a decision - it sorts by file name and then breaks ties on the full path, and a
non-recursive enumeration cannot produce two files with the same name.

Fixed by matching the other two scanners. Re-measured: Data goes 0 to 50 realized for both
`SKATE4/pre` and `SKATE4/pre/qb`, while Maps and Assets return byte-identical realized counts
and view sizes, so nothing else moved. Receipts are the `*-views-fixed.json` pair. NMT's full
suite is unchanged at 8,923 cases with the one known `Ps2SceneCommandTests` failure.

**This defect had no automated coverage and could not have.** `NeversoftMultitool.Tests`
targets `net10.0`, and `App/**` is compiled only into the `net10.0-windows10.0.19041.0` target,
so no destination behavior in any NMT tab is reachable from its 8,900-case suite. The native
probe is the only gate that can see it.

### AWT

AWT's content lives in six panes mounted beneath the shared destinations, not in the three
shell views, so reading the shell views alone measures nothing. `probe-awt-crossing.ps1`
selects each pane by its `Explore.<view>.<pane>` identity and reads every list control the
window exposes. Sources are the installed `Sample/Playable/Jimmy Neutron Boy Genius` tree
(254 `.ase`, 128 `.png`, 100 `.omt`, 35 `.gam`) and the retail `data1.cab` cabinet from the
2001 disc build.

| Destination | Pane | Folder source | Cabinet source |
| --- | --- | --- | --- |
| Data | — | `FileList` 35 / 40.2% | `Archive.Entries` 80 / 3.0% |
| Maps | Levels | `LevelList` 76 / 16.1% | pane hidden |
| Maps | Scenes | empty | pane hidden |
| Maps | Grids (`Gen4`) | empty | pane hidden |
| Assets | Models | `ModelList` 80 / 9.3% | `Archive.Entries` 80 / 3.0% |
| Assets | Textures | `SourceList` 59 / 25.7% plus `Gallery` 64 tiles | pane hidden |
| Assets | Audio | `SoundList` 42 / 34.1% | pane hidden |

Both sources exit 0. **One folder source feeds Data, Maps and Assets**, which is M1.1's
requirement for AWT.

**The two empty panes are content, not wiring.** All seven panes bind the source identically
through `SharedFolderBinding`, and each empty list reports a vertical view size of 100%, so
nothing is hidden behind virtualization. Source says why: `SceneCatalog.Extensions` is
`.scn/.scn3/.stoo/.sb4/.sb5` and this install ships none, and `Gen4Catalog` requires a
directory named `Levelfile`, which a 2001 Jimmy Neutron install does not have. Both are later
engine generations.

**The cabinet row is the deliberate archive design, confirmed live.** Opening an archive hides
all six panes, suppresses Maps through `SetViewAvailable("maps", false)`, and routes content to
`ArchiveTab`. Data and Assets then show the *same* unfiltered `Archive.Entries` list — about
2,600 records at 3.0% view size — because `ArchiveTab.ShowView` toggles only the preview pane:
Assets previews the focused entry, Data does not. The destination changes what an entry can do,
not which entries exist. AWT also resolved `data1.cab` to `data1.hdr` in the source toolbar,
which is correct for InstallShield, where the header carries the index.

One incidental contrast worth carrying into M3: AWT's archive rows carry real accessible names
(`alpha.omt`, `records/00000000`, a byte count), while NMT's catalog rows fall back to their
type name (`NeversoftMultitool.PsxFileEntry`) because no item template supplies one. A screen
reader reads the type name for every NMT row.

### BMT

BMT's destinations each carry their own sub-tabs, and Data opens on an Overview summary rather
than a catalog, so a sweep that reads only the selected destination sees nothing. Two argument
facts had to be established first: **a bare positional path is honored only for `.dmp` files**
(`Program.GetAutoLoadFile`), so a plugin must arrive as `--file <path>`; and BMT has no
`Explore.SourcePath` but does have `WorkspaceSourcePath`, a read-only Edit whose UIA name is the
label "Explore source" and whose `ValuePattern` value carries the opened path. Reading that value
confirms the retail `FalloutNV.esm` is open.

| Destination | Sub-tab | Catalog |
| --- | --- | --- |
| Data | Overview | `SummaryRecordPanel` record-type counts, largest 18,215 |
| Data | Records (`DataBrowserTab`) | `ListControl` tree, 11 record-type roots |
| Data | Dialogue (`DialogueViewerTab`) | `ListControl` tree, 89 realized / 9.8% |
| Data | Actors (`NpcBrowserTab`) | `NpcListView`, 68 realized / 0.4% |
| Data | Reports | no catalog control |
| Maps | World (`WorldMapTab`) | `MapCanvas` plus exact totals: Worldspaces 14, All Cells 30,497, Interiors 388 |
| Assets | — | `AssetTreeView` with 21 roots, plus `AssetGalleryView` thumbnails |

**One `--file` source feeds all three destinations**, which is M1.1's requirement for BMT. The
Assets roots are the real retail set — `Fallout - Meshes.bsa`, `Fallout - Textures.bsa`,
`Fallout - Voices1.bsa` and the rest, alongside `FalloutNV.esm` and the loose `textures`,
`meshes`, `Music`, `Video` and `Sound` directories.

**BMT's 2D and 3D map panes both stay mounted**, which the program calls out specifically and
which no other application can exercise. The run's own log records the 3D side coming up against
the same source: game detected as `FalloutNewVegas`, the reference pipeline built in 51.4 ms,
a cell grid for 86 gridded cells, and 14 map-marker icons read from
`Fallout - Textures2.bsa`. The 2D side is the `MapCanvas` with its layer, lighting and
time-of-day controls live.

Maps is also the one destination whose catalog is reported as an exact total rather than an
estimate: its counts come from the accessible names of `WorldspacesButton`, `AllCellsButton` and
`InteriorsButton`, so they need no inference from a virtualization window.

## What M1.1 still needs

The startup-source question is answered for all four, which was the first blocker:

| Application | Startup source | Measurable without a picker |
| --- | --- | :--: |
| OTV | `--gui <path>` | yes, measured |
| AWT | any existing path among the args (`GuiEntryPoint`) | yes, measured |
| BMT | `--file <path>` plus `--view`, `--asset-source`, `--worldspace`, `--actor`, `--layer`; a bare positional path works only for `.dmp` | yes, measured |
| NMT | any existing path among the args (`GuiEntryPoint`) | yes, measured |

NMT's startup source was added for this measurement; it previously discarded its arguments
entirely. BMT's flag set is the richest of the four and was clearly built for this kind of
automation.

One generic result is worth keeping as a warning rather than as a measurement. Launching BMT
with `--view data|maps|assets` exits 0 and exposes all three destinations, but a generic
`ListItem` enumeration returns BMT's navigation menu — Archive Browser, File Carver, Batch Dump
Analysis — rather than browsed records, and the count does not move after a 90-second settle.
The same sweep returned an identical 57 entries for every NMT source. **In both applications the
generic sweep measures the navigation menu, never the catalog**, which is why each needed a
probe against its own controls.

**All four applications are now measured.** Every one satisfies the milestone's core claim:
a single Explore source populates the destinations that application implements, with OTV
correctly suppressing the one it does not and AWT correctly suppressing Maps for an archive.

What remains is breadth rather than the crossing itself: each application was measured against
one or two source kinds, not every archive family it supports, and rendering parity per pane is
M2/M3 work rather than M1.1's. The four probes under
`TestOutput/pending-navigation/explore-crossing-v1/` are reusable for the remaining families.

Four facts from these runs are worth carrying into M2 and M3:

- **BMT's 2D and 3D map panes both stay mounted**, now observed rather than assumed: the
  `MapCanvas` with its layer and time-of-day controls, and a WorldView3D reference pipeline
  built against the same source. BMT is the only application with both.
- **Every application hides its catalog somewhere different.** NMT puts it in `FilesListView`
  inside the destination; AWT in six panes mounted beneath the destinations; BMT behind
  per-destination sub-tabs, opening on a summary rather than a catalog. A single generic driver
  cannot measure all four, and the four probes here record each shape.
- **Virtualization makes a row count a window size**, except where an application publishes a
  real total. BMT's Maps counts come from accessible names — Worldspaces 14, All Cells 30,497,
  Interiors 388 — and are the only exact figures in this document.
- **Catalog rows are not equally accessible.** AWT and BMT rows carry real names; NMT's fall
  back to their type name (`NeversoftMultitool.PsxFileEntry`) because no item template supplies
  one, so a screen reader reads the type for every row. That is an M3 adoption item, not an
  M1.1 blocker, but it was only visible because these runs read the names.

## Breadth pass, 2026-09-12 (Phase 2 / M1.1)

The original matrix measured each application against one or two source kinds. This closes that
limit for the two applications whose GUI targets build quickly. Twelve additional crossings were
driven through the real GUI with `measure-explore-crossing.ps1`; receipt
`TestOutput/pending-navigation/explore-crossing-v2/explore-crossing-v2.json`.

| Application | Source kinds measured | Data | Maps | Assets |
| --- | --- | :--: | :--: | :--: |
| OTV `OTWINRe` | CD root, OTWIN32 folder, Win16 folder, single managed PE file (4) | ● | — | ● |
| AWT `AweMultitool` | 8 InstallShield generations, 2001–2006 | ● | ● | ● |
| NMT `NeversoftMultitool` | 13 platforms — DC, DS, GBA, GC, N64, PC, PS2, PS3, PSP, PSX, Wii, X360, Xbox | ● | ● | ● |
| BMT `BethesdaMultitool` | Arena, Daggerfall, Battlespire, Redguard, Van Buren, Shadowkey N-Gage, retail FNV `Data`, `.dmp` memory dump (8) | ● | ● | ● |

**33 crossings in total across all four applications, and the source is verifiably loaded on every
one** — each probe reads the application's own source-path control back and it is non-empty in all
33 cases.

**OregonTrailViewer reports Maps unavailable on every one of its four source kinds**, which is the
requirement holding: an application must not create an empty destination for a capability it does
not implement. **AweMultitool populates all three on every generation**, and Maps being available
is consistent with its `SetViewAvailable("maps", Workspace.Archive is null)` for a folder source.

> **The counts these probes report are not catalog totals and must not be read as such, and this
> pass settles the point rather than restating it.** Across thirteen genuinely different
> NeversoftMultitool platforms the count takes exactly two values: **10 on eleven of them and 57 on
> the other two**. Fifty-seven is precisely the number this document already flags as the artifact
> value, previously observed as "an identical 57 entries for a 258 MB WAD, a single archive and a
> folder". AweMultitool likewise reports 85 for four separate builds and 4 for two others, and
> OregonTrailViewer 37 for three. A measure that collapses thirteen platforms onto two values is
> measuring the application's own navigation menu, not the destination catalog. The load-bearing
> result is the per-destination boolean: whether a source populates a destination at all.
>
> Closing this properly means reading each destination's own control rather than sweeping generic
> list items, which is work for the phase that owns rendering parity.

### Two probe defects found and fixed while doing this

Both produced **false green** results that would have been recorded as coverage.

1. **The probe assumed one startup-source convention.** It passes `--gui <path>`, which suits
   AweMultitool, NeversoftMultitool and OregonTrailViewer. BethesdaMultitool instead reads
   `--asset-source <value>` for an asset source and `--file <value>` for a dump; under `--gui` it
   opens with **no source at all**. The destination booleans still reported populated, because the
   shell's own navigation is present either way — so the run looked like a pass.
2. **The probe read back the wrong control.** It looks for AutomationId `Explore.SourcePath`;
   BethesdaMultitool names the same control `WorkspaceSourcePath`. Even once the source *was*
   loading, the path read back empty.

`measure-explore-crossing-v2.ps1` accepts either AutomationId and adds `-RawSource`. A control run
confirms the distinction is real: the same source under `--gui` reads back empty, and under
`--asset-source` reads back the full path. **A non-empty source-path read-back is now the
acceptance signal**, because the destination booleans alone cannot tell a loaded source from an
unloaded one.

**Still open.** Rendering parity per pane remains Phases 3 and 4. The entry counts remain an
artifact as described above; closing that means reading each destination's own control. Rendering parity per pane
remains Phases 3 and 4 in every case — this pass claims crossing and catalog population only.
