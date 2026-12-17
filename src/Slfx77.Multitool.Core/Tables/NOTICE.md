# Table sort provenance

`TableSort.cs`, `TableRowOrder.cs` and `TableValueOrder.cs` lift the owned
BethesdaMultitool asset-gallery sort rules into Shared, generic over the application's
row type. Donor checkpoint: `7cd34b2d9436e53f4ec18feed6e1e7554971850e`; the donor blob is
`139b03e9c5750cd7958b2673c050cb0f93e77e09`. It originated with `slfx77` in
`35432a445652058badd77ff5d0172fefefd83b24`, every later commit to it is by `slfx77`,
and BethesdaMultitool is itself 0BSD. This SHA-256 value describes the immutable Git blob:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/AssetBrowse/AssetGallerySort.cs` | `Toggle` (to `TableSort.Toggle`), `EffectiveFor` (to `TableRowOrder.EffectiveSort`), `Order` and the comparison rules `Natural`, `UnknownLast`, `Directed` and `CompareKnown` (to `TableValueOrder`) | `24042563258a7597f9df410042134e4656abbdb8d9b25cd6f9e5d862974debf0` |

The extraction replaces `AssetGalleryColumn` and `AssetGalleryRowValues` with column
identities and each column's value delegate. Preserved: an unknown value sorts after
every known value in both directions, the direction applies only to known values, ties
fall to a tie-break column ascending and then to the source order, names and other text
compare naturally ignoring case, values are read once per row per pass, a header
activation reverses the sorted column or starts another one ascending, and the sort in
effect is none while its column is not shown, with the choice kept for a later column
set. Changes for every host: a value is unknown when the column returns null, a NaN
number, or blank text in a number, size, duration or date column, where BMT decides per
column (an adapter keeps BMT's empty-text rule for Type and Source by returning null);
known values other than text in a text column compare through the existing Shared
`DisplayValueComparer`, with numbers compared as numbers across numeric types and, in a
number column, when shown as text; the tie-break column is named by the table's options
where BMT always uses the name; and an optional sibling group from the application, such
as OTV's branches before leaves, is compared before everything else and never reversed.
BMT's per-column comparisons that read several values (the type caption then the
extension, pixel area then width then height) stay with the adapter, which returns one
comparable value. Sort persistence (`Parse`, `ToSetting`) is lifted into
`Settings/TableViewSettings.cs`; see the notice in that folder.

`TableSortMenu.cs` lifts the sort menu of BMT's Assets gallery, which lets Thumbnail mode
sort without a header. Donor checkpoint: `fd1a6cee3213f75242f799cfe5937968e637fd2f`. The
donor originated with `slfx77`, and BethesdaMultitool is itself 0BSD. This SHA-256 value
describes the immutable Git blob at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetGalleryTable.cs` | `PopulateSortMenu` and `SetSort`: one entry per shown column with the sorted one checked, a separator, then Ascending and Descending with the direction in effect checked and both disabled while nothing is sorted; a column keeps the current direction, a direction keeps the sorted column, and an unchanged choice changes nothing (to `TableSortMenu.Choices` and `TableSortMenu.Choose`) | `e9230e2aaa53f5a5c46541c5ca72490f0dec8d6cbd954e19810481d4c0d41f00` |

The extraction offers only the shown columns that can sort, since a table here may have
check, icon or unsortable columns, and returns menu entries with catalog keys for the
WinUI table to draw.

`TablePage.cs` and `TablePageView.cs` take their paging rules from NMT's Hash Reviewer
candidate list. Donor checkpoint: `be3c0c8f7addceccae7df4c9fa6999721c9baa91`. The donor
originated with `slfx77`, and every commit to it is by `slfx77`. This SHA-256 value
describes the immutable Git blob at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/NeversoftMultitool/App/Tabs/HashReviewerTab.xaml.cs` | `UpdateCandidatesPage`, `PrevPage_Click`, `NextPage_Click` and the page resets in `CandidateSearchChanged` and `NavigateToCurrentHash`: a page's rows are the filtered rows from page times size; Previous while past the first page, Next while the page's first row plus the size is less than the rows; the page count rounds up; a new search or new rows start at the first page | `752fafb5d4c0caa944eb2beb1bfb80a0db7e393f0204c5cb3cc5f15624215487` |

The extraction pages the table's projection instead of a filtered list copy, and shows the
last page when a change other than a search, such as a type filter, leaves the current page
past the rows; NMT has no such change.

`TableProjection.cs` and the other files in this folder are newly authored over existing
Shared contracts (`AssetCheckSelection`, `BrowserFilterController`,
`BrowserTypeFilterSelection`, `DisplayValueComparer`, `NaturalStringComparer`), taking
over the role of `Presentation/SortedTableView.cs` for tables and following the table
behaviour in use in BMT, AWE, NMT and OTV. They copy no application code and use the
repository's 0BSD terms.
