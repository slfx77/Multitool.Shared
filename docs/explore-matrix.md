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

**AWT is the open question.** It sets only `WorkspaceContent`, so `ExploreShell.UpdateVisibility`
collapses the whole `_views` grid and shows the workspace instead; the Data and Assets
navigation items remain visible but select nothing distinguishable. It nevertheless gates
Maps on whether an archive is open, which implies the items are meant to mean something.
Either AWT should populate the three destinations or it should suppress the two it does not
use — this is an application-intent decision, not a defect to patch blind.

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
- AWT's destination question above should be settled first, because a crossing matrix for an
  application whose destinations select nothing would measure nothing.
