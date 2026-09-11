# Explore browsing matrix

M1.1 requires one Explore source feeding Data, Maps and Assets, with each application
exposing only the destinations it actually implements. This records the current state of
both axes — source kinds and destinations — measured from source rather than assumed.

## Destinations

| Application | Data | Maps | Assets | Workspace | Availability calls |
| --- | :--: | :--: | :--: | :--: | --- |
| BMT `Xbox360MemoryCarver` | ● | ● | ● | ● | none |
| NMT `NeversoftMultitool` | ● | ● | ● | — | none |
| AWT `JimmyPCTool` | — | — | — | ● | `SetViewAvailable("maps", Workspace.Archive is null)` |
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

## What M1.1 still needs

OTV is measured. The startup-source question is now answered for all four, which was the
first blocker:

| Application | Startup source | Measurable without a picker |
| --- | --- | :--: |
| OTV | `--gui <path>` | yes, measured |
| AWT | any existing path among the args (`GuiEntryPoint`) | yes |
| BMT | positional file plus `--view`, `--asset-source`, `--worldspace`, `--actor`, `--layer` | yes |
| NMT | any existing path among the args (`GuiEntryPoint`) | yes, measured |

NMT's startup source was added for this measurement; it previously discarded its arguments
entirely. BMT's flag set is the richest of the four and was clearly built for this kind of
automation.

BMT was launched against retail `FalloutNV.esm` with each of `--view data|maps|assets`. All
three exit 0 and expose `Explore.data`, `Explore.maps` and `Explore.assets` together, so the
destination axis is confirmed live rather than only from source. Its **catalog contents are
not** measurable this way: generic `ListItem` enumeration returns BMT's navigation menu
(Archive Browser, File Carver, Batch Dump Analysis…) rather than browsed records, and the
count does not change after a 90-second settle. BMT's browsers are virtualized, so counting
entries needs a probe against its own controls — `DataBrowserTab`, `NpcBrowserTab` and the
asset tree — rather than the generic sweep that works for OTV. BMT also exposes
`Explore.SourceLabel` and `Explore.SourceCommands` but no `Explore.SourcePath`, so the
opened-source assertion must differ for it too.

AWT remains unmeasured; it needs a Jimmy Neutron source and must be read through its six
sub-destinations. BMT's catalog contents remain unmeasured for the virtualization reason above;
the NMT probe is the shape that measurement needs.

Two facts to carry into that work:

- BMT's 2D and 3D map panes must stay mounted through source replacement; the program calls
  that out specifically, and BMT is the only application with both.
- AWT's crossing must be measured through its six sub-destinations rather than the three
  shell views, because that is where its content actually lives.
