# Shell provenance

`ApplicationShell.xaml` and its code-behind consolidate the AWT window layout with the existing Multitool navigation and operation status presentation. `WindowChrome.cs` consolidates the native backdrop, drag region and caption-theme behavior from BethesdaMultitool and NeversoftMultitool. These adaptations retain the donor MIT terms; the repository root 0BSD license does not replace them.

The adjacent `LICENSE.AWT.txt`, `LICENSE.BMT.txt` and `LICENSE.NMT.md` preserve those notices. Include them when distributing this shared implementation. No game data, platform library or renderer is included by this extraction.

Preserved input snapshots are identified by the localization extraction receipt. The window code-behind hashes before shell extraction are:

| Donor | Source | SHA-256 |
| --- | --- | --- |
| AWT | `src/AweMultitool/App/MainWindow.xaml.cs` | `181f428178c32ce9478af85770d254457734e1001eaf4e641094d826be50bdef` |
| NMT | `src/NeversoftMultitool/App/MainWindow.xaml.cs` | `d9b1be93201ce601f12ec83b03077c3005374d015c9af51ef5bf0d06ac4e3e39` |
| Bethesda | `src/BethesdaMultitool/App/MainWindow.xaml.cs` | `42c73bc727cda443a7a70469c869d470d9c4618c121d12ed0bd197bef4d889e9` |

These hashes identify preserved working source, including accepted local changes, rather than claiming a match to an upstream commit.
