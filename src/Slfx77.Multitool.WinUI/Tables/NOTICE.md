# NMT table extraction provenance

`FileTableBehavior.cs`, `TableState.cs` and `HeaderRegistration.cs` are adapted
from NeversoftMultitool's
`src/NeversoftMultitool/App/Helpers/FileTableBehavior.cs` at complete-source
checkpoint `b342410992723f10ca98211ba2d4188ae729adfb`.
The committed donor blob has SHA-256
`c0d6b14802cb89088800f8febbe5e7956da2d7eda234c7f41f3a0b4a372fc0f1`.
The preserved Windows working bytes have SHA-256
`1869f5b1df321bdb2dbabf9765f53732eb61f4709043f86d43a494da484447c7`.

These owned adaptations use the repository root [0BSD license](../../../LICENSE)
under the application owner's authorization and the bounded
[ownership review](../../../docs/owned-source-licensing.md#completed-scope-remaining-shared-application-adaptations).
The former copied NMT license remains in Git history; its committed payload
SHA-256 is `96067f3106811df912258e3d3aac33526e55c3c9d3e27ab4c6fc55dd5a8328bd`.
This extraction includes no Blender binary or imported implementation. Genuine
dependency licenses remain separate. WinUI distributes this provenance and the
linked root license text through its notice configuration.

The portable sorting projection and comparer are maintained in Core.Presentation
under its corresponding scoped notice. Game rows, format readers, conversion
controllers and application catalogs remain application-owned adapters.

## Item table

`ItemTable.xaml`, `ItemTable.xaml.cs`, `ItemTableBinding.cs` and their collaborators
are the one Shared table control, built on the Core table model
(`Slfx77.Multitool.Core/Tables`). Three collaborators take their behaviour from
`TableState.cs` above, at Shared checkpoint `1c3f98e6` (blob
`e107cdd0665e0b07eeaaa024986f55b9d8646528`, SHA-256
`53aefe742aa28a782150d6bbcd91a14ccfa016f3168b0cc2d5fcdd90160eef31`), and so share
its NMT provenance: `ItemTableColumns.cs` (resize handles and fit to contents,
lines 361-491; minimum widths, 911-927), `ItemTableRowLayout.cs` (row widths and
gallery table geometry, 680-738 and 836-901) and `ItemTableCopy.cs` (cell and
column Copy, 1245-1300, 1409-1545 and 1649-1656). `TableState.cs` stays until its
last host moves.

The table's look and header behaviour are lifted from BethesdaMultitool's Assets
Details list, which the owner chose as every table's starting look. Donor checkpoint:
`fd1a6cee3213f75242f799cfe5937968e637fd2f`. The donors originated with `slfx77`, and
BethesdaMultitool is itself 0BSD. These SHA-256 values describe immutable Git blobs
at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Styles/TabStyles.xaml` | `ColumnHeaderGridStyle`, `SortableColumnHeaderButtonStyle` and the sort glyph's size (lines 30-62), in `ItemTable.xaml` | `0f679ac2caac36fc18a49868243dc074ebef578ef7bd44583ca60f9a3c7e0064` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.xaml` | the Details header's margin, sort buttons and plain captions, and the row's padding, height, cell margins, colours, right-aligned numbers, 32-DIP check box and 20-DIP picture over a 14-DIP placeholder glyph (lines 229-376 and 492-497), in `ItemTable.xaml`, `ItemTableHeader.cs` and `ItemTableIconCell.cs`; the sort menu button (lines 209-216), in `../Browsing/BrowserFilterToolbar.xaml` | `1df06438f66bf36ac27e98cf87a124bc3f3f48664f4ae6f14817094403f7dc91` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetGalleryTable.cs` | the chevron glyphs and `UpdateIndicators` (the glyph on the sorted column only, each button stating its sort), `ShowColumns` (an equal column set changes nothing; widths dragged by the user kept by column across column sets, the star Name column taking its share again), `RestoreSortAsync` (the kept sort read off the UI thread, a sort chosen while it is read winning), and `PopulateSortMenu` with `SetSort` (the sort menu filled as it opens, its choice kept and reported like a header activation), in `ItemTableHeader.cs`, `ItemTableBinding.cs`, `ItemTableColumnSet.cs`, `ItemTableColumns.cs`, `ItemTableSortMenu.cs` and `ItemTableViewState.cs` | `e9230e2aaa53f5a5c46541c5ca72490f0dec8d6cbd954e19810481d4c0d41f00` |

The extraction builds header and rows from one column list instead of authored
buttons and row cells tagged by column, replaces BMT's sort record with the Core
`TableSort`, and takes captions and accessibility texts from the window's catalog.
It keeps the column widths and hidden columns the user chose beside the sort, where
BMT keeps only the sort.

`ItemTableSettings.cs` writes the kept views by the rules of BethesdaMultitool's
preference writer. Donor checkpoint: `286eeb7120d4bd072bd0dfbf49b0b755fccee9e3`. The
donor originated with `slfx77`, and BethesdaMultitool is itself 0BSD. This SHA-256
value describes the immutable Git blob at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/Concurrency/LatestValueWriter.cs` | `Queue`, `SetStored` and `WriteAfterAsync`: writes run one after another in the order they were queued, a value equal to the last one queued (or to the stored one) is not written again, and a failed write is reported and lets the same value be written again | `95ae447ccadea60fbd586290453a5a87d152b7e213a75d1d71fcdd439dc0ccc8` |

The adaptation keeps one last-queued value per setting instead of one writer per
preference, and holds back a column width until its drag has settled, as the Shared
`AssetPaneLayoutStore` holds back pane widths.

The status colours in `ItemTable.xaml` are BethesdaMultitool's status colours, and the
pager in `ItemTable.xaml` and `ItemTablePaging.cs` is NeversoftMultitool's Hash Reviewer
pager. Donor checkpoints: `6184ef4f55c4ef8a902d0a5c4f1113642e4f7eb5` (BMT) and
`be3c0c8f7addceccae7df4c9fa6999721c9baa91` (NMT). The donors originated with `slfx77`,
every commit to them is by `slfx77`, and BethesdaMultitool is itself 0BSD. These
SHA-256 values describe immutable Git blobs at those checkpoints:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Tabs/Models/BsaFileEntry.cs` | the status brushes (lines 25-29): dodger blue while working, green when done | `7e02ff76314bed871fee95e4fbaa9e3fd783794b9955822899d43d92e1b91289` |
| `src/BethesdaMultitool/App/Tabs/Models/DdxFileEntry.cs` | the status brushes (lines 24-29): orange when cancelled, red on failure | `dae8a9cff6a79ff18df2d02810f4b356d0e30a6075ffd92f409627f554dea679` |
| `src/NeversoftMultitool/App/Tabs/HashReviewerTab.xaml` | the pager row (lines 149-169): Previous, the page number centred in the secondary colour, Next, 8 DIPs under the list | `912b2ece9d88d4f793b1bbd012b57fdb08db03cb9cee60392b0e1450c53a6817` |

The adaptation maps the colours to the Core status severities (a status without a
severity keeps the cell's colour) and names the page size in the button captions from
the table's options, where NMT's catalog spells "10".

The other item table files are authored Shared code under the repository's 0BSD terms.
The tree and section cells take their look from Shared's own rows
(`Browsing/BrowserRowView.xaml`, the gallery's group header in
`Browsing/ThumbnailGallery.xaml`), and the row menu is composed as the gallery composes
its item menu (`Browsing/ThumbnailGalleryInteraction.cs`).
