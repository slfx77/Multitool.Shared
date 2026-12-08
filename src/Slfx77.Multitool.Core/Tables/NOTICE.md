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

`TableProjection.cs` and the other files in this folder are newly authored over existing
Shared contracts (`AssetCheckSelection`, `BrowserFilterController`,
`BrowserTypeFilterSelection`, `DisplayValueComparer`, `NaturalStringComparer`), taking
over the role of `Presentation/SortedTableView.cs` for tables and following the table
behaviour in use in BMT, AWE, NMT and OTV. They copy no application code and use the
repository's 0BSD terms.
