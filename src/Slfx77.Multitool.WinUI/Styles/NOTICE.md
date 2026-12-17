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
| `DataStyles.xaml` | BethesdaMultitool at `fb213964d` | `src/BethesdaMultitool/App/Styles/TabStyles.xaml` | `0f679ac2caac36fc18a49868243dc074ebef578ef7bd44583ca60f9a3c7e0064` |
| `DataStyles.xaml` `MultitoolSecondaryBodyTextStyle` | BethesdaMultitool at `fb213964d` | `src/BethesdaMultitool/App.xaml` | `0ba8beb8ea88507c1e162430451e4a64a9918bfc204252ed2b61552f0f8d1915` |
| `HexViewStyles.xaml` brushes | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App.xaml` | `0ba8beb8ea88507c1e162430451e4a64a9918bfc204252ed2b61552f0f8d1915` |
| `HexViewStyles.xaml` styles | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App/HexViewer/HexViewerControl.xaml` | `158b8116778690eb2920c563ad4d677e3ebf3a31df0eabbbf616ffe57cf117ef` |
| `HexViewStyles.xaml` column styles' `HighContrastAdjustment` | BethesdaMultitool at `905ea8818` | `src/BethesdaMultitool/App/HexViewer/HexViewerControl.xaml` | `f4de1c05953bf4e8a360b071cdba8da73fbadeed138196c68b1edb8f7de57f58` |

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

`DataStyles.xaml` lifts BethesdaMultitool's Data tab styles at checkpoint
`fb213964d70fd470d652ed618a6e5fb7890455dd` under Shared names: `EmptyTabPlaceholderStyle`
(`TabStyles.xaml` line 229) as `MultitoolEmptyTabPlaceholderStyle`, `TabProgressBarStyle` (67) as
`MultitoolTabProgressBarStyle`, and `App.xaml`'s `AppSecondaryBodyTextStyle` (296) as
`MultitoolSecondaryBodyTextStyle`. Their values are unchanged, except that the placeholder text now wraps rather
than clipping a long line. `MultitoolOverviewGroupCardStyle` holds the padding, corner radius and card brush that
BethesdaMultitool's `PropertyPanelBuilder.BuildCategoryCard` sets in code (SHA-256
`3212e58c61eed14c3adf3e92f68a796d6708f08b8e663759e0318d1875701bd2`), as a theme resource so the card follows a theme
change. The dictionary defines no WinUI key; the Data views read its styles from the application's resources. The
side panel collapse and expand buttons are drawn by `Layout/CollapsiblePanel.xaml` and are not part of this
dictionary. The donors originated with `slfx77`, and BethesdaMultitool is itself 0BSD, so this owned adaptation
uses the repository root 0BSD license.

`HexViewStyles.xaml` lifts BethesdaMultitool's Raw View theme under Shared names: `App.xaml`'s
`CardBackgroundSolidBrush`, `CardBackgroundAltBrush`, `CardBackgroundAlt2Brush` and `CardBackgroundAlt3Brush`
(Dark, Light and High Contrast) as `MultitoolHexSurfaceBrush`, `MultitoolHexBarBrush`, `MultitoolHexWellBrush` and
`MultitoolHexDividerBrush`, and its seven `Hex*ForegroundBrush` keys as `MultitoolHex*ForegroundBrush`
(`HexButtonIconForegroundBrush` as `MultitoolHexIconForegroundBrush`), with their values unchanged. The column,
caption, search field and toggle settings that `HexViewerControl.xaml` set on each element become named styles the
code-built hex view reads from the application's resources; the Text-mode page style carries AWE's
`AssetContentView` text box settings, which were already Shared code. The offset, hex and ASCII column styles set
`HighContrastAdjustment` to `None`, as `HexViewerControl.xaml` does since BethesdaMultitool `905ea8818`: the code
colors those columns run by run, under a Windows contrast theme with the system's colors, and WinUI's own adjustment
would draw every run in the window text color, so a search match would look like every other byte. The query box style
leaves its width, BMT's 220 px, to the hex view's search row, which narrows the box in a narrow pane so Search and the
match count stay in view. The Dark and Light colors equal Core's `HexViewColors`, which the WinUI tests check. The
donors originated with `slfx77`, and BethesdaMultitool is itself 0BSD, so this owned adaptation uses the repository root
0BSD license.
