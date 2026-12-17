# Catalog-load coordination provenance

`BrowserSourceLoad.cs` and its two `Core.Tests/BrowserSourceLoad*` fixtures move
owned AWE catalog-load coordination into Shared. Donor checkpoint:
`8e0aadc8d4690b6257564651eedeb07504abeeb1`. The three files originated with `slfx77`
in `8504da04378b6b35b05ec0b0cd29b9697caf2bd7` and their implementation was unchanged
at the donor checkpoint. These SHA-256 values describe immutable Git blobs:

| Donor path | SHA-256 |
| --- | --- |
| `src/AweMultitool/Core/Browsing/BrowserSourceLoad.cs` | `3ec762e905594720e452ddd53dce5b7861fe1a2c06e91a4575bef2aefca61a0d` |
| `tests/AweMultitool.Tests/Core/Browsing/BrowserSourceLoadTests.cs` | `e2d945fb5541ca982cc35f4172907122b2785d3e0313db54a382ff63f7beba09` |
| `tests/AweMultitool.Tests/Core/Browsing/BrowserSourceLoadTestSource.cs` | `0ad9cd35ee0c35cf48da04f85ef3bd4168a82a54feb8a0c33c43f85eabdcdc87` |

The reviewed source contains owned task coalescing, exact snapshot identity,
cancellation and asynchronous lease cleanup over existing Shared contracts, plus
deterministic fixtures. No reader, codec, renderer, game data or separately
attributed implementation is included. The donor's third-party notices identify
no imported scope in these files. The owner's accepted licensing instruction and
this scoped review apply the root 0BSD license; no copied application MIT license
is required. Dependency and other imported notices retain their own terms.

The extraction changes namespace, public accessibility and documentation. Callback
order, synchronization context, retry, failure aggregation and source ownership
are preserved. Consumer adoption is a separate pinned commit and acceptance step.

A subsequent shared guard rejects a canceled nonmatching snapshot before it can
replace the current pending attempt. Matching joiners still wait for their actual
load and source cleanup. One new regression and an added cleanup-join assertion
cover this hardening; it adds no imported source.

# Folder listing and level provenance

`BrowserFolderListing.cs` and `BrowserLevels.cs` lift owned BethesdaMultitool
asset-browser rules into Shared, generic over the application's own node type.
Donor checkpoint: `dc6b24118fc05b3f768d87e2b67883809d8a8b8c`; the three donor
blobs are identical at `85415798c5278ae2dd779280adba3cd381a6b29e`. They originated
with `slfx77`, and BethesdaMultitool is itself 0BSD. These SHA-256 values describe
immutable Git blobs:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/AssetBrowse/AssetGalleryProjection.cs` | `Listing` and `IsMember` (folder scope only) | `64456e6d2d914d03874b2e283d478666d4afc7ef3cdecd09d508780326b9807f` |
| `src/BethesdaMultitool/Core/AssetBrowse/AssetGalleryRecursion.cs` | `AppliesTo`, and `Parse` as `BrowserViewSettings.LoadIncludeSubfoldersAsync` | `4f97faa3b00888697ceddb2e3d2550a8696e0fc522ff091f476216bf421d5a82` |
| `src/BethesdaMultitool/Core/AssetBrowse/ExploreLevels.cs` | `Level` and the parent branch of `Offer` | `f86165b51d63945e487873cc8ebba5e3dd399fe42b0873b6610c674a2998271e` |

The extraction replaces `AssetNode`, its kind and its parent with delegates,
and adds a cancellation token to the listing. Listing order, the rule that only
folders are traversed, and the on-unless-"false" setting are preserved. Two
corrections apply to every host: with subfolders included, a file directly in a
level that is not itself a folder (an archive entered in place) is listed by
`IsListed`, as `Listing` lists it, where `IsMember` refused it; and `Offer` returns
nothing at the opened root even when the root has a parent.
BMT's actor scopes, export checks and `LeaveContainer` stay in BMT. The setting
key `Browser.<id>.Recursive` gives BMT's existing key for the id `Assets.Images`.

`BrowserLocation.cs`, `BrowserActivator.cs`, `BrowserActivation.cs`,
`BrowserActivationOutcome.cs`, `BrowserUpOffer.cs` and `PreviewSurfaceSwitch.cs`
are newly authored over existing Shared contracts (`LatestOnlyJob`), following
the behaviour of BMT's Up one level and double-click and of the hand-written
preview switches in BMT, AWE and OTV. They copy no application code and use the
repository's 0BSD terms.

# Lazy tile collection provenance

`LazyTileCollection.cs` lifts the owned BethesdaMultitool asset-gallery items
source into Shared, generic over the application's own node type. Donor
checkpoint: `6aef65c9450a343d1a00b0a0bd387ec45e047b52`; the donor file was last
changed in `59183bf79754c971d22d4936ab85eceb4648e18d`. It originated with
`slfx77`, and BethesdaMultitool is itself 0BSD. This SHA-256 value describes an
immutable Git blob:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/AssetBrowse/LazyTileCollection.cs` | the whole class | `8aa4a2af6d4f1072882b1d849782ca53c581089c227372fe1a47dbc7900e931c` |

The extraction replaces `AssetNode` with a second type parameter, makes the
class and its members public, and adds `NodeAt` and `RowOf`, which read the
published order without making a tile. Row lookups compare nodes by reference
with an explicit loop, where the donor's `Array.IndexOf` relied on `AssetNode`
not overriding equality. Publication, the lazy indexer, the complete
enumerator, the remembered rows, the creating-thread check and every refusal are
preserved. BMT's gallery request and order index (`AssetGalleryRequest.cs`,
`AssetGalleryOrderIndex.cs`) stay in BMT: each host orders its own nodes and
publishes the result.
`Core.Tests/LazyTileCollectionTests.cs` is newly authored for the generic form.

# Asset tree rule provenance

`BrowserTreeChecks.cs`, `BrowserTreeStatus.cs`, `BrowserTreeUp.cs` and
`BrowserTreeUpChoice.cs` lift the asset tree's check, status-line and Up one level
rules from BethesdaMultitool into Shared, generic over the application's own node
type. Donor checkpoint:
`a7d681a84a9aa2b29f342e483829e0409b8b92fc`. The donors originated with `slfx77`,
and BethesdaMultitool is itself 0BSD. These SHA-256 values describe immutable Git
blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.Selection.cs` | the click's admission (a current owner and node) and its single command | `4465a942a8c78e0571ca3778d81fd55d73181c4f2305e4eb9750d72a71cc95f2` |
| `src/BethesdaMultitool/Core/AssetBrowse/AssetTreeSelection.cs` | `SetChecked`: the native box's mixed step clears | `f0ac54c1ab97bc1d75a014aaa257b214a9082e02855894a033294670aa3650ba` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.TypeFilter.cs` | `UpdateTreeStatus`: shown of total while a filter hides files, else the count | `f03e7cb19883a614ca070aee011e21ddf58837ea4c11fd2d3bdfbfa34be031c9` |
| `src/BethesdaMultitool/Strings/en-US/Resources.resw` | `AssetTree_OneFileLine`, `AssetTree_FileCountLine`, `AssetTree_FilteredCountLine`, `AssetTree_NoSource.Text`, `Assets_Tree`, `Assets_OpenArchiveLabel` as the `Browser.Tree*` strings of `Resources/en-US.json` | `3790dc777b4844aeb498cf1cb91a8292c4319f562721fc0a5a17d294647627e2` |
| `src/BethesdaMultitool/Core/AssetBrowse/ExploreLevels.cs` | the `LeaveContainer` branch of `Offer` and its visibility rule (hidden with no tree and no way back), and `ExploreLevelOffer` as `BrowserTreeUpChoice` | `f86165b51d63945e487873cc8ebba5e3dd399fe42b0873b6610c674a2998271e` |
| `tests/BethesdaMultitool.Tests/Core/AssetBrowse/ExploreLevelsTests.cs` | `AtTheTop_NothingIsAbove`, `ContainerRoot_LeavesForTheHoldingFolder`, `InsideAContainer_StaysInsideItUntilItsRoot` and `NoTree_KeepsTheWayBackOnly` as `Core.Tests/BrowserTreeUpTests.cs` | `2457752a379340fd02b196d7816dcef68388a682ac79ddd00f0684d38115ea2f` |

The extraction replaces `AssetNode` and BMT's prepared selection with
`AssetCheckSelection<TNode>` and an explicit owner argument, and refuses a
retired opening or a foreign node by returning false where BMT's handler
returned early. Propagation stays the owner's. `IBrowserTreeSource.cs` is newly
authored over these rules and the existing `BrowserLevels`; it copies no
application code. `Core.Tests/BrowserTreeChecksTests.cs` and
`Core.Tests/BrowserTreeStatusTests.cs` are newly authored.

`BrowserTreeUp.Choose` takes the tree's part from the existing
`BrowserLevels.Offer` (null while no tree is shown) and the way back as the
holding folder's name in place of `ExploreArchiveTrail.Step`; `ExploreUpAction`
becomes `Enabled` with `LeavesContainer`. The trail, and how it names the holding
folder, stay in BMT. `LeaveContainer`, which the folder listing section above
leaves in BMT, is lifted here so that its facts keep a subject once BMT adopts the
shared pane. The four ported facts run over the shared sample tree
(`Core.Tests/BrowseTestNode.cs`) and keep their near misses.
