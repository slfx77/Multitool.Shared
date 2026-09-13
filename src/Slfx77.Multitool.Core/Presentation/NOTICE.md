# NMT table and comparer extraction provenance

The following files retain NeversoftMultitool's MIT terms from complete-source
checkpoint `b342410992723f10ca98211ba2d4188ae729adfb`:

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

Adjacent `LICENSE.NMT.md` is the exact committed donor `LICENSE.md`, with
SHA-256 `96067f3106811df912258e3d3aac33526e55c3c9d3e27ab4c6fc55dd5a8328bd`.
The repository root 0BSD license does not replace those terms. Core explicitly
copies this notice and license into build, package and publish outputs. The
retained donor Blender notice does not mean this extraction includes Blender.

This notice applies to the listed extractions, not every existing presentation
contract in this directory. New synthetic tests describe behavior without
copying a third-party test suite. Source review remains distinct from compiled
or native validation.
