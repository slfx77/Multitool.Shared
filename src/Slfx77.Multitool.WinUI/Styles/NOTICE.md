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
| `AwtTheme.xaml` workflow layout values | BethesdaMultitool at `c1dcd3f71` | `src/BethesdaMultitool/App/Styles/TabStyles.xaml` | `0649c271425744111a8cae03e7580d98217a914ce0dad54c675cb0fadcbbbc18` |
| `AwtTheme.xaml` workflow layout values | NMT at `1219e747` | `src/NeversoftMultitool/App/Styles/TabStyles.xaml` | `ed9aa07b0644e1bd031f0e6f7e98c95e7b4f21e301b0d1572840b4ddad8f9030` |
| `AwtTheme.xaml` `MultitoolCollapsedPanelStripStyle` | BethesdaMultitool at `7cd34b2d9` | `src/BethesdaMultitool/App/Styles/TabStyles.xaml` | `22e977d49fd9d7fd411cb515edffa6929ba92809c26d4a8ac8947064ab0e3190` |

The adaptation contains AWT's card colors, border and corner settings, with
Shared resource names and high-contrast colors. `PlatformStyles.xaml` is authored
Shared code that references native WinUI and Community Toolkit resources; this
review does not change those dependencies' licenses or copy their control
implementations. No third-party decoder or control-template implementation is
included in this scope.

The seven workflow styles use the layout and theme properties common to both
consumer dictionaries. Their history includes Bethesda's tab styles in
`2e41c8f24` and Neversoft's WinUI port in `1266e22e`.

`MultitoolCollapsedPanelStripStyle` is BethesdaMultitool's `CollapsedPanelStripStyle`
(`TabStyles.xaml`, the strip behind its Assets and Maps rails) under a Shared name.
Its base there is BMT's `CardBorderStyle`, the Shared card with padding 8, which
the strip style replaces with 2; it is based on `MultitoolCardBorderStyle` here,
so the result is the same card, padding 2, stretched to its row.
