# Shell provenance

`ApplicationShell.xaml` and its code-behind consolidate the AWT window layout with the existing Multitool navigation and operation status presentation. `WindowChrome.cs` consolidates the native backdrop, drag region and caption-theme behavior from BethesdaMultitool and NeversoftMultitool. These owned adaptations use the repository root [0BSD license](../../../LICENSE) under the application owner's authorization.

The [scoped ownership review](../../../docs/owned-source-licensing.md#completed-scope-remaining-shared-application-adaptations) covers these files and `WindowLifetime.cs`. The copied first-party MIT texts remain in Git history. No game data, platform implementation or renderer is included; genuine dependency obligations remain separate.

Preserved input snapshots are identified by the localization extraction receipt. The window code-behind hashes before shell extraction are:

| Donor | Source | SHA-256 |
| --- | --- | --- |
| AWT | `src/AweMultitool/App/MainWindow.xaml.cs` | `181f428178c32ce9478af85770d254457734e1001eaf4e641094d826be50bdef` |
| NMT | `src/NeversoftMultitool/App/MainWindow.xaml.cs` | `d9b1be93201ce601f12ec83b03077c3005374d015c9af51ef5bf0d06ac4e3e39` |
| Bethesda | `src/BethesdaMultitool/App/MainWindow.xaml.cs` | `42c73bc727cda443a7a70469c869d470d9c4618c121d12ed0bd197bef4d889e9` |

These hashes identify preserved working source, including accepted local changes, rather than claiming a match to an upstream commit.

`WindowLifetime.cs` generalizes Bethesda's accepted cancelable pre-close coordination
under the same authorized 0BSD disposition. Its source is
`src/BethesdaMultitool/App/MainWindow.xaml.cs` at the local accepted consumer
checkpoint `766b6c33791e4b14cc88a399aa703cbbe5aecd73`, SHA-256
`9b59d9cd5662a8b8dfdee6c5626f974aac97445f3db36f4322529328a60ad3cf`.
The shared owner coordinates native closure; each application retains its own
ordered resource cleanup and diagnostic sink.

## Record history buttons and tool sections

`RecordHistoryButtons.cs`, `ApplicationShell.AttachRecordHistory` and `ApplicationShell.AddToolSection` (in
`ApplicationShell.xaml.cs`) lift BethesdaMultitool's title-bar Back and Forward buttons and its named navigation
sections into Shared. Donor checkpoint: `a7d681a84a9aa2b29f342e483829e0409b8b92fc`. The donors originated with
`slfx77`, and BethesdaMultitool is itself 0BSD. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/MainWindow.xaml` | the Back and Forward buttons (size, transparent look, glyphs, names, tooltips and help texts; lines 97-106) and the separator, header and flat items of the Assets and Recovery sections (lines 26-86) | `a08396f2896404c260cdff3ebe62b7b62d13cc55fd78ac01614d5d62b13cd1eb` |
| `src/BethesdaMultitool/App/MainWindow.xaml.cs` | the buttons shown only for the presented record pane, disabled until its history reports, and clicks routed only to it (`NavBack_Click`, `NavForward_Click`, `SetNavButtonStates`, `UpdatePresentedPane`; lines 996-1029, 1170-1186) | `1b02e3db5e81179a77c5a56956c746728926ccccbd28b9c0c64e2f4d79e3487f` |
| `src/BethesdaMultitool/App/Tabs/SingleFile/SingleFileTab.xaml.cs` | Alt+Left and Alt+Right for Back and Forward (`SingleFileTab_KeyDown`, lines 908-927) | `311d3ec13082678d7e85d59d529e98cafd914d17f3ed8e0e9fa3582a1ecfcab3` |

The extraction replaces the window's direct calls into its record tab with the Core `IRecordHistoryOwner` contract,
turns the record tab's Alt key handler into keyboard accelerators on the two buttons (scoped to the element the
application passes, such as its record document, so focus must be inside it as in BMT), moves the button texts to the
`Shell.*` keys, gives the buttons `Application.*` automation identities, and places the buttons before the
application's own title actions. Section headers are captioned from the application's catalog.
