# Scoped source provenance

The owned `AwtTheme.xaml` adaptation uses the repository root
[0BSD license](../../../LICENSE), as authorized by the application owner.
The [ownership record](../../../docs/owned-source-licensing.md) and
[scoped source review](../../../docs/ownership/winui-gallery-styles-v1.json)
identify the inspected snapshot and donor history. Its recorded hash preserves
development provenance; it does not impose an additional attribution or license
requirement on this file.

AWT means AweMultitool (repository directory `AweMultitool`, named `JimmyPCTool` when these snapshots were taken); NMT means NeversoftMultitool. Source hashes identify the preserved working snapshots used for extraction, including local changes; they are not claims that the source matched an upstream commit.

| Shared file | Donor | Donor path | Source SHA-256 |
| --- | --- | --- | --- |
| `AwtTheme.xaml` | AWT | `src/AweMultitool/App.xaml` | `ce14e7685980e6bf4b9b18d6455b8228eea11c88f80bc124cfe854b5defb55f0` |

The adaptation contains AWT's card colors, border and corner settings, with
Shared resource names and high-contrast colors. `PlatformStyles.xaml` is authored
Shared code that references native WinUI and Community Toolkit resources; this
review does not change those dependencies' licenses or copy their control
implementations. No third-party decoder or control-template implementation is
included in this scope.
