# NMT table and comparer extraction provenance

The following seven owned adaptations use the repository's [0BSD license](../../../LICENSE)
under the owner's accepted relicensing authorization. Their source provenance
remains the NeversoftMultitool complete-source checkpoint
`b342410992723f10ca98211ba2d4188ae729adfb`:

- `SortedTableView.cs`, `SortGroup.cs`, `KeyedSortGroup.cs`,
  `DisplayValueComparer.cs` and `TablePropertyValue.cs` come from
  `src/NeversoftMultitool/App/Helpers/FileTableBehavior.cs`. Its committed blob
  SHA-256 is `c0d6b14802cb89088800f8febbe5e7956da2d7eda234c7f41f3a0b4a372fc0f1`.
- `NaturalStringComparer.cs` comes from
  `src/NeversoftMultitool/Core/NaturalStringComparer.cs`, Git blob
  `db245b1ce5ef5a99ae76f5ee244f586329596059`.
- `IGroupedListEntry.cs` preserves the grouping contract from
  `src/NeversoftMultitool/App/Tabs/Models/IListEntry.cs`, Git blob
  `d3677d92e29d6ab1e4759a4896876df239cd1c2f`.

The review compared these implementations with all 16 source-history snapshots
across the three donor paths. The table behavior originated in
`8dcfedf494018c2787935c89318a1205b388d694`, the natural comparer in
`b33bdcc83b70e8987e267c621254249e6b38db71`, and the grouping marker in
`2a25d8689bebcc8cf26b34f33d697285f6205e33`, each authored by `slfx77`.
No separately imported implementation or attribution was identified in this
scope. The comparer uses managed character/span comparisons; its constructor
and method bodies match the recorded donor after newline normalization.
Framework API calls do not incorporate framework implementation source here.

The original donor `LICENSE.md` had SHA-256
`96067f3106811df912258e3d3aac33526e55c3c9d3e27ab4c6fc55dd5a8328bd`.
That identity remains historical provenance; its copied MIT license file has
been removed from this owned scope. Core continues to distribute this notice.
The donor's Blender distribution paragraph does not identify any Blender source
in these adaptations. See the [ownership ledger](../../../docs/owned-source-licensing.md).

This notice applies to the listed extractions, not every existing presentation
contract in this directory. New synthetic tests describe behavior without
copying a third-party test suite. Source review remains distinct from compiled
or native validation. The separately maintained [WinUI table scope](../../Slfx77.Multitool.WinUI/Tables/NOTICE.md)
retains its existing terms pending its own review. Imported dependencies and
application-wide distribution obligations are outside this relicense.
