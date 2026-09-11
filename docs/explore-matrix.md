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

## What M1.1 still needs

The matrix above is the *declared* surface. What is not yet established is the **crossing**:
which source kinds have actually been exercised against which destinations, per application.
That is the remaining M1.1 work, and it needs the applications driven rather than read —
the same UI Automation plus `SendInput` approach that now drives the shared gallery gates
applies, since each application exposes automation identifiers on its Explore controls.

Two facts to carry into that work:

- BMT's 2D and 3D map panes must stay mounted through source replacement; the program calls
  that out specifically, and BMT is the only application with both.
- AWT's crossing must be measured through its six sub-destinations rather than the three
  shell views, because that is where its content actually lives.
