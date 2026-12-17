# Hex view provenance

The Raw View rules in this folder adapt BethesdaMultitool's hex viewer at checkpoint
`fd1a6cee3213f75242f799cfe5937968e637fd2f`. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Adapted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/HexViewer/HexRowRenderer.cs` | row layout, run planning and the ASCII rule (`HexRowLayout`, `HexRun`, `HexRunPlanner`: lines 20, 62-207) | `b3a2777f86a9e00dbcf2141ac39d9d835da3d07e42930b887f7e75242651627b` |
| `src/BethesdaMultitool/App/Models/FileRegion.cs` | the region record and its gap flag (`HexRegion`, `HexRegionKind`: lines 8-25) | `d7955605264ed8fac93937867c450e2c7d7498378d0312b53304d14ca92021b0` |
| `src/BethesdaMultitool/App/HexViewer/HexDataManager.cs` | the region lookup and range coverage (`HexRegionSet`: lines 260-284, 430-449) | `6684919de9932abe8bef38cda435b36f81ecc94851f5045a698bd1bcf6ccc3df` |
| `src/BethesdaMultitool/App/HexViewer/HexMinimapRenderer.cs` | the minimap bands, viewport frame and pointer math (`HexMinimapSampler`, `HexMinimapBand`, `HexMinimapViewport`: lines 59-260) | `e3bff607edd2272ca057837f469020bb16e40d1a558a19520266303b76d7abd7` |
| `src/BethesdaMultitool/App/HexViewer/HexViewerControl.xaml.cs` | scrolling, keys and the search result moves (`HexNavigator`: lines 158-183, 206-231, 397-479; `ByteSearchResults`: 575-698; `HexViewShortcuts`: 425-479) | `55e6eaf30dd6490e3c98733a95490d09ecdb6857740e91c038c5f78b3c32ae0f` |
| `src/BethesdaMultitool/App/HexViewer/HexSearcher.cs` | hex pattern parsing and the chunked search (`BytePattern`: lines 92-111; `ByteSearch`: 29-202; `ByteSearchResults`: 67-90) | `74feb8f743994057a8e02fc4353b35356aebccf669257692fdcb7e898e7f0385` |
| `src/BethesdaMultitool/App/HexViewer/SearchResult.cs` | the search result record (`ByteSearchResults`: lines 1-16) | `fa60a98e4091f88c1fcc6fcce38db821c09942dae4d495e396e0f24b37afc245` |
| `src/BethesdaMultitool/Core/Ui/HexViewPalette.cs` | the colors, contrast pairs and palette (`HexViewColors`: lines 12-64; `HexViewPair`: 67-88; `HexViewPalette`: 90-415 without the region bases at 102-114 and 249-256, which stay in BethesdaMultitool) | `e99a117824709fdf515a30051ae2772c1067a7e01106a3a8b89241444f8ea0a0` |
| `src/BethesdaMultitool/Core/Ui/KeyboardShortcutRegistry.cs` | the hex view's shortcut rows (`HexViewShortcuts`: lines 61-66) | `dc34373e9bbf816c0f83f8ea74abcd24fd2f891d124b366aa523310cf25e8572` |
| `tests/BethesdaMultitool.Tests/Core/Ui/HexViewPaletteTests.cs` | the generic cases of `Core.Tests/Documents/Hex/HexViewPaletteTests.cs` (lines 1-297) | `10cd57849a2051835b46bedca0a494b62002d2e7867143455393c3872c2976c5` |

The rules move without their WinUI drawing: rows, runs, regions, minimap, navigation, search and palette are plain
Core types that a host draws. Parts also follow Shared's own `Documents/AssetContentFormatting.cs`,
`Documents/AssetContentReader.cs` and WinUI `Documents/AssetContentView.cs` (the Contents view AWE hosts), which are
already Shared code. `AssetContentByteSource.cs`, `ByteWindowCache.cs`, `HexLegendEntry.cs`, `HexOffsetInput.cs`,
`HexViewMode.cs`, `HexViewSetup.cs` and `HexViewShortcut.cs` are newly authored Shared code; the shortcut texts are
string keys (`HexView.Shortcut.*` in `Resources/en-US.json`).

The donor files originated with the owner, slfx77, and later commits to them are the owner's, some made through the
owner's Codex sessions. BethesdaMultitool is Zero-Clause BSD, so these owned adaptations carry the repository's 0BSD
identifier. They contain no imported or third-party implementation.
