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
