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

## Bethesda camera movement adaptation

`CameraMotion.cs`, its options, input, mode, state/result and collision contracts adapt
the movement behavior in BethesdaMultitool's `FlythroughCameraController.cs`,
`WalkVoidRecovery.cs` and `WalkVerticalMath.cs` under
`src/BethesdaMultitool/Core/Formats/Nif/Rendering` at checkpoint
`9f08c55d2631803a5e39f691e0ad71dc93c250cc`. The extraction replaces GUI key and camera
ownership with portable immutable inputs/results, explicit axes and cancellable
collision queries. Its synthetic tests do not copy the donor test suite.

The owner has authorized 0BSD for eligible owned code. The inspected donor files
contain the application's own movement/recovery implementations, without imported
code or third-party attribution; their path history names the owner, slfx77. This
scoped adaptation therefore uses the root 0BSD license, consistently with Core.
This review does not change unrelated imported dependencies or application terms.

## Camera-dependent scene presentation

`Models/SceneNodePresentation.cs`, `SceneBillboardFacing.cs` and
`ScenePresentationWorkspace.cs` retain AWE's normalized +Y-up, +Z-front behavior from
`src/AweMultitool/Assets/mesh-viewer.html` (`collectBillboards`, `updateBillboards`,
`collectSky`, `updateSky`), inspected at application checkpoint
`6c06d164571630efa31a418bd02de292509cb229`. Axial yaw and full camera-plane orientation
remain distinct. Sky retains authored offsets and follows the camera once per
subtree. The extraction uses the existing portable pose without a browser engine.

The comparison with BethesdaMultitool's `NifBillboardFacing.cs`, reference draw
matrices and native sky shaders preserves an explicit boundary: NIF winding-based
front detection, +Z-up erection, bounds-center pivots, minimum-arc modes and radial
sky normalization are not substituted for AWE's different authored convention.
This addition records implementation provenance; it does not change imported
dependency licenses or expand the preceding scoped ownership decisions.

## On-picture scene commands

`SceneOverlayCornerLayout.cs` places a scene preview's on-picture commands as
BethesdaMultitool places its viewer's wireframe toggle: over the viewport's top
right corner with an 8 DIP margin. The donor is the `WireframeToggle` element
(`Margin="8" HorizontalAlignment="Right" VerticalAlignment="Top"`) of
`src/BethesdaMultitool/App/Controls/BethesdaSceneViewer/BethesdaSceneViewerControl.xaml`
at BethesdaMultitool commit `0c4be2d72d50a0c49d68a56a9bee7ffd36dc234a`. The
offset below the Statistics strip and the limit above the controls help strip
are Shared's own, because BethesdaMultitool's viewer has no such strips.

BethesdaMultitool is Zero-Clause BSD and the donor file's path history names the
owner, slfx77, so this adaptation carries the repository's 0BSD identifier. Only
the placement rule is taken; no markup or code is copied, and the tests work
their values from the rule.

## Data tab policy, fills and Overview layout

`DataTabs/DataTabKeys.cs`, `DataTabs/DataTabPolicy.cs`, `DataTabs/DataTabFills.cs` and
`DataTabs/OverviewLayout.cs` adapt the Explore > Data sub-tab rules of BethesdaMultitool at checkpoint
`fb213964d70fd470d652ed618a6e5fb7890455dd`. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Adapted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/Ui/AnalysisSubTabPolicy.cs` | the display order (`AllTabs`, lines 58-70), the file-type filter, the fallback to the first tab and the conditional Layouts tab (`VisibleFor`, `Fallback` and `WithLayouts`, 137-172) | `cd9e4e7a8c1f6874c1a9bba15b994e97866bafffc778b2c455bd6db905c7c992` |
| `src/BethesdaMultitool/Core/Ui/ExplorePanePolicy.cs` | the host filters of Explore Data and the Recovery document (lines 1-22) | `9cd993a634e1b03a19f0e2ef1b9948c0b857213fafda11c43603d16b4bd77133` |
| `src/BethesdaMultitool/App/Tabs/SingleFile/SingleFileTab.xaml.cs` | the first-selection fill and its per-tab populated checks (`HandleSubTabSelectionAsync`, 182-277) | `311d3ec13082678d7e85d59d529e98cafd914d17f3ed8e0e9fa3582a1ecfcab3` |
| `src/BethesdaMultitool/App/Helpers/PropertyPanel/PropertyPanelBuilder.cs` | the round-robin card deal with zero rows and empty cards left out (`BuildCategoryCard`, `BuildThreeColumnCardLayout`, 1244-1343) | `3212e58c61eed14c3adf3e92f68a796d6708f08b8e663759e0318d1875701bd2` |
| `src/BethesdaMultitool/App/Tabs/SingleFile/SingleFileTab.xaml` | the file card's three columns filled top to bottom (1620-1690) | `26e3f78f711fe7f8156888aaffb637bcaa5e256465785341cd7fb2b4c7f6b6ed` |

Only the rules move: BethesdaMultitool's `AnalysisSubTab` and file type values stay in that application, which maps
them onto the string keys here. Shared's standard order is Overview, Records, Dialogue, Actors, Layouts, Reports;
BethesdaMultitool's World, Dialogue Views, Raw and Coverage tabs are its own keys. `DataTabFills` replaces the
donor's populated flags and pipeline check with one ledger for every tab, which also cancels fills when the source is
reset and can wait until they have ended, leaves a failed or cancelled tab fillable, lets a request for a filling tab
join its fill, and runs a tab's new fill only after its cancelled one has ended. Only a cancellation the ledger asked
for counts as cancelled; any other `OperationCanceledException` of a fill is its failure.
`DataTabFillState.cs`, `DataTabFillOutcome.cs`, `DataTabFillResult.cs`, `OverviewFact.cs`, `OverviewCount.cs` and
`OverviewGroup.cs` are newly authored Shared contracts.

The tests `DataTabPolicyTests.cs`, `DataTabFillsTests.cs` and `OverviewLayoutTests.cs` are newly authored. Their
conditional tab cases follow the cases of BethesdaMultitool's `tests/BethesdaMultitool.Tests/Core/Ui/AnalysisSubTabPolicyTests.cs`
(`WithLayouts`, SHA-256 `7f11e533ff85d7d6218e0067bc12f26e572391a0727f35d2696613a3dd6c4c46`) and their host cases the
filters pinned by `ExplorePanePolicyTests.cs` (SHA-256
`50216ca98f507d65a8ac0873a694d061082ee0d02f4046f6ebaf56acf7242f9f`); no test code is copied.

The donor files originated with the owner, slfx77, and later commits to them are the owner's, some made through the
owner's Codex sessions. BethesdaMultitool is Zero-Clause BSD, so these owned adaptations carry the repository's 0BSD
identifier. They contain no imported or third-party implementation.

# BMT contrast math

`ArgbColor.cs` and `WcagContrast.cs` adapt BethesdaMultitool's WCAG 2 contrast math at checkpoint
`fd1a6cee3213f75242f799cfe5937968e637fd2f`. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Adapted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/Ui/WcagContrast.cs` | the color record (`ArgbColor`, lines 6-19) and the relative luminance, contrast ratio and blend rules (21-101) | `9b3e18c371ea13fffc890d1629062bd3404ba9263a00f362e72849e0e318d1ea` |
| `tests/BethesdaMultitool.Tests/Core/Ui/WcagContrastTests.cs` | the cases of `Core.Tests/Presentation/WcagContrastTests.cs` (lines 1-122) | `63ef059e8a022636aea602f5bcfe56654b3cbfb0ca13b53cf4911d40129ccdfa` |

The types are public in Shared and keep every formula and threshold. BethesdaMultitool keeps its own copy until its
hex viewer moves onto Shared (HEX-3), which removes it in the same commit.

The donor files originated with the owner, slfx77, and later commits to them are the owner's, some made through the
owner's Codex sessions. BethesdaMultitool is Zero-Clause BSD, so these owned adaptations carry the repository's 0BSD
identifier. They contain no imported or third-party implementation.
