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

## What M1.1 still needs

OTV is measured. BMT, NMT and AWT are not. Each needs the same treatment, and each is harder
than OTV for a specific reason: BMT and NMT have three populated destinations plus BMT's two
map panes that must survive source replacement, and AWT's crossing must be read through its
six sub-destinations rather than the three shell views. None of them was checked for a
startup-source argument, which is the first thing to establish for each.

Two facts to carry into that work:

- BMT's 2D and 3D map panes must stay mounted through source replacement; the program calls
  that out specifically, and BMT is the only application with both.
- AWT's crossing must be measured through its six sub-destinations rather than the three
  shell views, because that is where its content actually lives.
