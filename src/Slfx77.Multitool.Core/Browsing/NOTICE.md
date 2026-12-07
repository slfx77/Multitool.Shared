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
