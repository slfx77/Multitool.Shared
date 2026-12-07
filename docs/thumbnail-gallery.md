# Shared thumbnail gallery

`ThumbnailGallery` owns AWT's actual virtualized tile presentation and container
recycling. Its native `GridView` remains available through `ItemsView` for source
binding, preview selection, keyboard navigation and scrolling. A source adapter
connects `ThumbnailRequested` to the existing typed `ThumbnailLoader<TReference>`.

`ThumbnailItem<TReference>` retains the exact typed source identity. Its inherited
`ThumbnailTile` base owns the common visual properties consumed by the shared
XAML template. Repeated display names do not identify a source item. Each tile
belongs to one gallery, and the application retires its loader before disposing
the gallery.

Flat lazy sources can implement `IList` and `INotifyCollectionChanged` without
enumerating only a partial set of rows. Gallery activation, retained focus and
Remove/Replace reconciliation use `IList.IndexOf(tile)` and check the one returned
row by reference. Implement efficient `IndexOf` and return the already-created
tile at its index. A negative index means absent. If an equal-valued different
row is returned, Shared falls back to reference enumeration so a stale occurrence
cannot activate its replacement. Non-list sources retain reference enumeration;
grouped sources retain their existing membership tracking. Surviving duplicate
references are not retired by a single removal notification.

Set `ThumbnailGallery.MeasuresUnrealizedRows = false` before requesting a column
fit for a lazy source. The default is `true`, preserving complete source-column
measurement. `FileTableBehavior.MeasuresUnrealizedRows` is also available as an
attached property on an ordinary table host. Either opt-out limits fitting to the
header and currently realized cells; it does not inspect source Count, indices or
enumeration for sizing. Existing column synchronization, list-mode switching,
selection, export checks and scrolling remain unchanged. Sorting and filtering
still have their existing source-wide semantics; this option does not make them
lazy or change native GridView automation behavior.

For `K` removed rows, efficient exact-identity list lookup adds `K` IndexOf calls
and at most `K` matched index reads, plus the existing realized-container snapshot.
Membership checks add one lookup and at most one index read. Their cost depends
on the supplied list; no constant-time lookup is imposed by `IList`. Equal-value
collisions can require full reference scans. A non-list removal reconciliation
still traverses its source once. Disabled source sizing allocates no source-row
snapshot; enabled sizing retains its existing O(N) snapshot and text measurement.
The 17 portable `TableSourceItemsTests` pass against these production helpers
with a lazy list that rejects enumeration and Count reads; 15 existing identity,
grouping and selection cases also pass. AWE Full integration builds both targets,
and the two API null guards pass the follow-up Windows Full build with no new
changed-line diagnostics. Compiled-source checks match the deployed assemblies.
Native layout qualification remains separate from these behavioral checks.

The control retains AWT's 96-DIP artwork cells, 112-by-136 tile layout, phased
loading, metadata captions and provenance badges. Device-pixel thumbnail sizing
is preserved. Native recycling, source replacement and observable collection
reset/removal release realized bitmap references. Publication still passes the
shared loader's source-generation and realization checks.

Adapters read `ThumbnailScale` when creating artwork workers and handle
`ThumbnailScaleChanged` to replace artwork after a monitor-scale change. The
gallery observes its current `XamlRoot` while mounted, ignores unchanged or invalid
scales and remembers the last valid scale while unmounted. Reading the scale before
`Loaded` does not consume the change notification.

The adapter drains its previous worker before admitting a replacement at the
latest scale. It retains the source, rows, selection, checks, scroll position and
live preview. Decoders shared with the preview stay owned until source retirement;
replacement thumbnail workers borrow that owner. Source replacement and shutdown
invalidate and join pending refreshes before releasing the source. The gallery
does not own or restart application decoders.

Preview focus remains separate from export selection. This extraction does not
complete the shared browser, checkbox filters, recursive export selection or job
orchestration. Those components and application-specific source adapters remain
in their migration workflows. The existing thumbnail worker's cancellation and
bounded cache are reused; no new decoder or export implementation is introduced.

## DPI callable costs and lifetime

This source-derived M6.2 review covers only the callables added or changed by
`c1853e94f7637a4bdbab8ca55ae24976875e3550`. It is not a timing measurement or a
native DPI acceptance claim. Unchanged gallery traversal, focus, projection and
scroll behavior retain the existing [gallery cost review](complexity/checked-gallery-v1.json),
[projection review](complexity/gallery-projection-view-preservation-20261019.json)
and [scroll review](complexity/gallery-scroll-observation-20261019.json); the
table below describes the DPI additions and their called work, not new reviews of
every inherited method. Historical reviews retain their own source scope.

Here `T` is the retained thumbnail-row count, `V` the visible projection count,
`R <= V` its realized rows, `N` the catalog entry count, and `S` the scale-event
subscriber count. `Tcap` is the thumbnail dictionary's retained backing capacity.
`L` is catalog identity lookup work (including string hashing/comparison).
`H` denotes external native operations and synchronous observer/cancellation
callbacks; `D` denotes existing worker/cache drain and owner disposal. Neither
has a finite latency bound here. Bounds describe local managed work/storage and
add these costs explicitly; callback allocations and borrowed source graphs are
not included in local storage.

| Changed callable(s) | Work and additional managed storage | Lifetime / called work |
| --- | --- | --- |
| `ThumbnailScaleState.Read`, `Observe` | O(1) time and retained space; no per-call allocation. | Two scalar fields retain the latest valid scale and a pending notification. Reads do not consume that notification; invalid observations do not erase it. |
| `ThumbnailGallery.ThumbnailScale` | O(1) local work/space plus the native root/property read. | Does not traverse, reset or allocate tiles. |
| `ObserveThumbnailRoot`, `OnThumbnailRootChanged`, `DetachThumbnailRoot` | O(1) local work/space for unchanged or stale roots; changed notification adds O(S) delegate dispatch plus H. | At most one root subscription; replacement detaches the old root. Subscribers run synchronously and may begin their own refresh before returning. |
| Gallery `OnTilesLoaded`, `OnTilesUnloaded`, `Dispose` | DPI delta: O(1) subscription/state work, plus notification work on load. | Existing template search, group/realized-tile cleanup and focus/scroll costs remain as reviewed above. Unload keeps the last valid scale; disposal also releases the event subscribers. |
| World catalog `CancelThumbnails` | Added revision/catalog invalidation is O(1). Whole called path remains O(Tcap + V) plus H and initiation of D; O(1) local auxiliary space. | Clears the visible projection and resets retained rows, unlike a DPI-only refresh. Worker cancellation starts immediately; this method does not await retirement. |
| `RetireThumbnailsAsync` | Cancellation cost above, one pending-refresh join, then D for at most the current borrower and original provider owner; O(1) local task/reference state. | Drains the borrower first. Failed cleanup retains the unfinished owner for retry; observing a failed refresh does not erase a genuine subsequent disposal failure. |
| `SetThumbnailProvider` | New DPI bookkeeping/worker construction is O(1) local state; existing projection visits N entries, with filter/provider/string/collection work, and may retain O(T + V) rows/references. | Adopts one original provider-owning loader. Control creation/native layout and worker startup are called costs, not constant-time guarantees. |
| `BeginThumbnailSession` and its decode callback | O(1) captured closure/session state plus existing loader admission; per decode, O(L) identity validation plus provider rendering work/storage. | The worker synchronously waits for `RenderAsync`; it does not run rendering on the UI thread. Provider render/I/O/cleanup latency and memory remain external, including during cancellation. |
| `OnThumbnailScaleChanged` | O(1) admission/coalescing state; one completion task per admitted refresh, then the refresh cost below. | Same-scale events and events during an active refresh do not create another worker. The async call may execute synchronously until its first incomplete await; it is not a constant-time UI guarantee. |
| `RefreshThumbnailScaleAsync`, local `IsCurrent` | Per completed pass: D + O(T + V + R(V + L)) + H; O(T + V) snapshot references and O(1) control state, excluding loader/provider work. `IsCurrent` is O(1). | Snapshots all retained rows before Reset and all visible rows before requests. Each realized row calls `IsCurrentThumbnail`, whose `Contains` scan is O(V): worst-case requeue is quadratic, not O(V). Identity/revision checks bound reentrant publication, not callback cost. |
| `EnsureThumbnailControls`, `DisposeThumbnailControls` | DPI delta is one event attach/detach; other construction, gallery disposal, collection clearing and native work are unchanged. | The provider is retired through the asynchronous path before UI disposal. No new decoder ownership is transferred by the event registration. |

Refresh passes are serial: the old session drains before its successor is created.
The original cleared loader retains the provider while replacement loaders borrow
it. Multiple scale changes during that drain collapse to the latest observed
scale; a change during a later pass can require another pass. For `P` passes the
cost is the sum of the per-pass bounds, not a fixed one-pass guarantee, and
continuously changing scales or an unsettled provider can delay completion
indefinitely. One refresh task is retained, not a task per scale notification.
The world worker requests `clamp(ceil(96 * scale), 16, 512)` pixels and keeps its
existing 256-entry/16-MiB result-cache limits; those limits do not bound provider
resources, realized native bitmaps or queued publication buffers.

The following SHA-256 values identify exact committed Git-blob bytes (paths
relative to `src/Slfx77.Multitool.WinUI/`). Changes invalidate the affected rows.

| Source | SHA-256 |
| --- | --- |
| `Browsing/ThumbnailScaleState.cs` | `1e09b1ed00052668841ab64ed72a637b72581c64c2252b4bd689209c660d5bad` |
| `Browsing/ThumbnailGallery.Rasterization.cs` | `48ad51becc2a4078ed145c28c4f56f5d281a9429e38d18a4a20997381285dcf4` |
| `Browsing/ThumbnailGallery.xaml.cs` | `58fa9564c0099b42448e1226497beb10fe63e5792a5e5804d726c26fc364bec9` |
| `Worlds/WorldCatalogPane.Thumbnails.cs` | `bf92a2f9881826e3cad148e1dfb9310354a7423f6567279ccf3180315285f6e3` |

### AWE and NMT DPI adapters

This continuation covers the changed production callable groups in AWE
`79c935ae779a02dab308a6e212ff7c4a4dff183e` and NMT
`acc00d54b18044cd10ac0402483a94199cfcf2a9`, excluding their Shared pins. It reuses
the completed ownership review and unchanged gallery/decoder work; it does not
repeat correctness qualification or establish measured performance. At review,
all twelve working files matched these commits after CRLF/LF normalization;
the two AWE Recovery files also matched raw bytes.

The preceding definitions of T, V, R, H and D apply. Add C for producer creation,
decoding, cache I/O and pixel fitting; G is audio groups, A texture parents, I
serialized identity bytes, and K tracked tasks. Every row adds actual C, D and H
where called; none is hidden inside a constant-time claim. Dictionary operation
bounds are expected/amortized, with hash/equality work and collision degradation
additional. Storage below excludes existing worker queues/caches, source graphs
and provider/native allocations.

| Browser and changed callable group | Local traversal / auxiliary storage | Coalescing and ownership |
| --- | --- | --- |
| AWE Models: `ModelThumbnailScaleChanged`, `BeginModelThumbnails`, `StartModelThumbnailsAsync` | O(T) resets per admitted event; O(V) requests for the surviving start. No tile snapshot; O(K) pending start/report tasks. | Serial tickets reject stale starts, but repeated events during drainage still reset rows and create tracked tasks. This is not one-task coalescing. The old producer drains before a successful replacement acquires its source lease. |
| AWE Textures: `OnThumbnailScaleChanged`, `RefreshThumbnailScaleAsync`, `CreateBorrowedTextureThumbnails`, `ClearTextureThumbnailWorkerAsync` | O(T) per pass and O(T) snapshot references. Ordinary `OnThumbnailRequested` separately performs O(T) `_items.Contains`; the refresh directly requests rows and avoids that scan. | One active refresh, latest-scale recheck. Original loader/decoder stays owned through `MediaInputOwner`; replacement workers borrow leases and retire before that owner. |
| AWE Audio: `OnAudioThumbnailScaleChanged`, `RefreshAudioThumbnailScaleAsync`, `CreateAudioThumbnailLoader`, `RetireAudioThumbnailLoader` | O(G + T) flatten/reset/request traversal; O(T) snapshot. Existing `Track` scans O(K) tasks. | One active refresh; latest scale is sampled after drainage and checked again after publication. Loader retains the exact browser lease. |
| AWE Archive: `OnThumbnailScaleChanged`, `RefreshThumbnailScaleAsync`, `CreateThumbnailLoader` | O(T) traversal plus R dictionary lookups; O(T) snapshot. Existing `Track` scans O(K) tasks. | One active refresh with latest-scale recheck. Producer retires before its source lease; completed operational-error markers do not remove failed cleanup owners. |
| AWE Recovery: `OnRecoveryThumbnailScaleChanged`, `RefreshRecoveryThumbnailScaleAsync`, `CreateRecoveryThumbnailLoader`, `ScanAsync`/shutdown joins | O(T) reset/request traversal and O(T) snapshot. Constant-sized refresh marker; existing scan and failed-input storage remain separate. | One active refresh. Scan disposal joins artwork retirement and scale work; the existing failed-input/retry gate remains authoritative. |
| NMT Mesh and Audio: `OnThumbnailScaleChanged`, `RefreshThumbnailScaleAsync`, `CreateThumbnailOwnerAsync` | O(T + V) per pass and O(T + V) snapshots, plus retained-owner retry below. | One active refresh with a serial latest-scale loop. Ordered owner retains loader, producer and source lease; stale source/revision prevents replacement admission. |
| NMT Bitmap: `OnThumbnailScaleChanged`, `RefreshThumbnailScaleAsync`, `CreateThumbnailLoaderAsync` | O(T + V) per pass and O(T + V) snapshots, plus retained-owner retry. | Same serial loop; successful loader construction transfers producer/lease ownership, including subsequent session-admission failure cleanup. |
| NMT Texture: the same three callable names | O(A + I + T + V) per pass and storage: each worker rebuilds and captures `parents.ToDictionary(...CacheIdentity...)`. | Same serial loop; the identity map belongs to its worker. Source attachment's pre-existing grouping/filtering remains a separate called cost. |
| NMT Video: `OnThumbnailScaleChanged`, `RefreshThumbnailScaleAsync`, `CreateThumbnailOwner`, `IsThumbnailSourceCurrent` | O(T + V) per pass and snapshots. Currentness is O(1); the existing occurrence dictionary and immutable decoder options are reused, not rebuilt. | Same serial loop; failed constructor/session owners are retained before retry. Poster decoding and cache operations remain C. |

AWE Textures' `ShowSourceAsync`, `PrepareThumbnailsAsync`,
`StartTextureThumbnails`, `PresentSource`, `RetireSource` and disposal add
constant-sized scale/ownership bookkeeping to existing source preparation,
sorting/filtering, decoding and drainage. Event attachment/detachment in the
other constructors/disposal paths likewise adds no catalog traversal by itself.
All NMT `ClearCoreAsync`/disposal paths join pending refresh work before source
release; their existing tile/observer clearing costs remain.

Retained cleanup is not a fixed one-owner memory bound. Existing retry helpers
scan U retained handles and snapshot F failed handles: O(U) local work, O(F)
storage, then actual disposal D. NMT Video's existing pending list additionally
costs O(B²) in the worst case to remove a batch of B owners, with O(B) snapshot
storage. Reentrant arrivals and failures can retain more owners until an explicit
successful retry. Source-close joins preserve that ownership instead of treating
reported UI errors as successful resource retirement. Continuous scale changes
can cause arbitrarily many serial passes; summing their costs is required.

These are committed Git-blob SHA-256 identities. AWE paths are relative to
`src/AweMultitool/App/Tabs/`, NMT paths to `src/NeversoftMultitool/App/Tabs/`.
Any changed body invalidates its affected cost row; these hashes do not bind a
build or runtime result.

| Repository / file | SHA-256 |
| --- | --- |
| AWE `ArchiveTab.cs` | `430bf1098f8b8ab7f1da7db011bf73542f1ee8ee684817f0bce16b5f7084c7c5` |
| AWE `AudioTab.Thumbnails.cs` | `b3ef020dffee1e0e4880962420fd6d474528772de640094925febb71ae06f6a6` |
| AWE `AudioTab.xaml.cs` | `79af3fa333d108f01cd0e65807be513cf5962864d2f213482cfda83423e2b5ef` |
| AWE `ModelsTab.xaml.cs` | `cad317ad86982c9ec2d902e99bc67e83974ddb36bee84b8bc9fffaf4e4470590` |
| AWE `RecoveryTab.Thumbnails.cs` | `bbb35d35f95568294d325955ce427ed67176d855e688a3ac1d3ef4b968bdc099` |
| AWE `RecoveryTab.xaml.cs` | `f6e15598adfc410ad764bf206683bd09bfe73e172f13ff8792a047232bd302de` |
| AWE `TexturesTab.xaml.cs` | `532a34cbae4bbe8391df15836c1e251bb98b4c7c26bc0ace982a0143de9498a9` |
| NMT `AudioBrowserPresentation.cs` | `a679898cf746fa21fc5d93cd34aeaf194ed10d4a48c3589687dc420e9fe71898` |
| NMT `BitmapBrowserPresentation.cs` | `d3272ac10f0b97a1d99057cfb6d1e9d54259b620a339a552588734108f8b0752` |
| NMT `MeshBrowserPresentation.cs` | `f75553a053e8e5bac34b9ea2e48efce34cc90f4582e8db694f1054f284dbad3a` |
| NMT `TextureBrowserPresentation.cs` | `8e6b5c91357c919b61d2fd463817b44943a752363bd65c5edb48a564f1315bef` |
| NMT `VideoBrowserPresentation.cs` | `28325738897448acbaaa3a96f6dc17194323197c9e34699e48ae1661e0ad69c6` |

### OTV and BMT consumer scale costs (November 16)

OTV is reviewed at `2b1563b47b03a12090677b57fd0adab48fa75566`. BMT's completed
DPI change is committed at `7144e25010ce9f489047a0e7a377f6dba740ea6d` with
Shared `c1853e94`. Its Full portable/Windows/test builds, four source/PDB
checks and 72 focused cases pass after the grouped import/assertion correction;
no new changed-line diagnostics remain. Native DPI behavior is still unverified.
These are source-derived costs, not latency measurements. Use T for retained
tiles, V for visible tiles, A for branch actors, C for catalog entries, R for
retained cleanup owners, E for events, and p for the physical thumbnail edge.
Add actual source/decoder/native work, synchronous callbacks and retirement time.

| Changed callable group | Cost and lifetime |
| --- | --- |
| OTV `OnThumbnailScaleChanged` / `RebindThumbnailScaleAsync` | O(T) snapshot/reset per admitted event; O(E*T) across a burst. Retirement/resume is coalesced, resets are not. Each reset may synchronously cancel work and notify observers; selection identity is rechecked. |
| OTV `ResumeThumbnailsAfterRetirementAsync` / `CreateThumbnailLoader` | Drain/retry retained owners, then O(V) snapshot/requeue. The first request constructs the existing producer's entire C-entry identity index: expected O(C + identity hashing) time and O(C) references, without reading payloads at construction. Failed cleanup retains the exact lease. |
| BMT controller attach, scale admission, refresh, `TileFor` and presentation callbacks | O(1) admission; one controller refresh with latest-scale replacement. Each pass makes two T-element snapshots/traversals plus O(R) retirement traversal. Stable rows and expected O(1) tile lookup; new rows add metadata/string work. |
| BMT `ActorThumbnailLoader` construction/session/requests | O(1) immutable extent calculation, `clamp(ceil(96*scale),1,1024)`. Each accepted rebind creates a persistence instance whose first eligible tile may rehash all stated record files: O(total record bytes) I/O/time, pooled 1 MiB buffer and O(file count) identities. Composition and dependency verification remain input-dependent. |
| BMT `SingleFileTab.AssetActors` relay and `AssetActorSource.RequestThumbnailScale` / `UpdateTiles` | O(1) new bookkeeping plus subscribers. No actor/catalog copy or selected native-preview recreation. Existing constructor materialization remains separate. |
| BMT Assets actor route refresh/retirement | O(T) snapshot/membership work plus the borrowed loader's request dictionary for all A branch actors: expected O(T+A), O(A) retained request references. Revision checks prevent stale publication; failed workers and pending task markers remain owned. |
| BMT ordinary Assets scale refresh | One drain/validate/create operation per source, then O(T) snapshot/reset/requeue. Membership uses dictionaries; provider construction does not traverse the asset catalog. Decoder work starts on request. Later scale changes are reconsidered after completion. |
| BMT Explore attachment and source close/disposal | Reuses the preceding paths. Closing joins refresh/retirement without an extra catalog copy; cooperative drainage has no fixed wall-time bound, and failed retirement retains its prerequisites. |

OTV rounds `96*scale`; its existing producer refuses edges above 1024. A stored
thumbnail hit can still require source/palette preparation and hashing; a miss
adds decode/fit and O(p*p) output. Existing limits are 64 MiB encoded input,
8 MiB MIDI and 16M decoded pixels; synchronous preparation can allocate before
post-render checks. Shared queues at most 512 requests and, since December 7,
2026, caches every completed result per source, fitted artwork included, within
each loader's entry and byte limits; it is memory only. OTV uses 1024 entries/32 MiB;
BMT Assets 2048/64 MiB; actor loaders 512/32 MiB; the separate actor route also
caches rendered results at 512/32 MiB. Realized bitmap storage is separate,
O(realized tiles*p*p). These limits do not bound all provider/native allocations
or failed-owner retention, and continuous events can require unbounded passes.

OTV's reviewed `src/OregonTrailViewer/App/Pages/BatchConverterPage.Thumbnails.cs`
Git blob SHA-256 is
`eb0f33f470579ce40422e7bb8bce5dfe1295f950303a5fede5934c1f3ccacfa0`.
BMT identities below are raw working-file SHA-256, relative to
`src/BethesdaMultitool/`; they bind this source review only.

| BMT file | SHA-256 |
| --- | --- |
| `App/Tabs/SingleFile/ActorThumbnailGalleryController.cs` | `26e5ce0393d216a0ac3c5bb8d6638c792662cf0eef97ded368971608e276aa53` |
| `App/Tabs/SingleFile/ActorThumbnailLoader.cs` | `ac12c62129aec839a691a91f1c0080708cba91164607939ad476b805d9498d47` |
| `App/Tabs/SingleFile/ActorGalleryItem.cs` | `20ae0d1ddeae33631aeeeee8a4ca813b0e906e5bce90df104fecff01b8606b3f` |
| `App/Tabs/SingleFile/SingleFileTab.AssetActors.cs` | `a59473498e7b862d7883270d941695521d3b484ada579763d3cea99296179201` |
| `Core/AssetBrowse/AssetActorSource.cs` | `028c44bb9ecc17fc61f49e54b395a9f9d8484e231804470207b92adf3fbdbb62` |
| `App/Tabs/AssetBrowser/AssetBrowserTab.Gallery.cs` | `cc1e9f9a9631ecfb8f2d8529ca9610223ef332195531daf6a27e92654e5d6a71` |
| `App/Tabs/AssetBrowser/AssetBrowserTab.Explore.cs` | `5abd7d7403174462e5a838a661824f898e7380e9b3c9c6dfaf58bd26bc1321c3` |
| `App/Tabs/AssetBrowser/AssetBrowserTab.Actors.cs` | `8ed2e9ab4436b6014ec4a44ff33f876d1e0dbb5ff6a6845516e2e8e02ebbfdc1` |
| `App/Tabs/AssetBrowser/AssetBrowserTab.xaml.cs` | `1cb151a382435907b2e57bbc07614e1634a9bc5144c36cd88d212e69ec2ada1d` |

## Validation

Normal shared and development-gallery builds passed with zero warnings and zero
errors. Assembly/PDB checks verified compiled source. Six native checks exercised
512 generated items, duplicate display names, selection, end scrolling, collection
reset, source replacement and retained navigation. Initially 105 tiles were
realized with 98 bitmaps; after scrolling, 100 tiles held 94 bitmaps. Deliberately
malformed entries display the failed-image marker. Reset left zero current or
retired realized bitmaps. The process closed normally with exit code zero, and
exact-window Windows Graphics Capture images were inspected.

The combined shared revision `124f8f7` passed eight checks on its own normal
build, including exclusive Image zoom/Thumbnails/Media visibility and retained
selection when switching back. PDB checks record compiled source against that
revision, including explicit CRLF/LF equivalence for retained files.

AWT's Textures pane now instantiates this control and removes its local template
and container handler. Its clean recursive `awtg2` build and publish passed with
zero warnings/errors. Thirteen application checks cover actual alpha images,
checkbox filters, source refresh, repeated scrolling, preview/language retention,
malformed-image clearing and refusal to export stale pixels. Both application
processes closed normally. Independent source review and published MIT notice
checks passed; the two source files and exact shared pin are integrated into the
original AWT workspace with unrelated work preserved.

These checks do not establish private-corpus decoder parity, complete
export-selection semantics or acceptance of every supported DPI and input device.
Application memory samples are observations, not a proof of native memory bounds.

Local evidence is under ignored `TestOutput/pending-stock-controls/`:
`thumbnail-gallery-native-v1-1/receipt.json`,
`thumbnail-gallery-shared-pdb-v1.json`, `thumbnail-gallery-native-pdb-v1.json`,
`thumbnail-gallery-native-v1-build.log`, and `awt-gallery-donor.json`.
Combined and consumer evidence is recorded in
`thumbnail-gallery-component-acceptance.json`,
`awt-thumbnail-gallery-v2-acceptance.json`, and
`awt-thumbnail-gallery-v2-integration.json`.
The reviewed owned gallery adaptations in `Browsing/NOTICE.md` and the native
image and thumbnail-state adaptations in `Images/NOTICE.md` use the root
0BSD license, with donor hashes retained as development provenance; see the
[ownership record](owned-source-licensing.md). Earlier published MIT notice
checks above remain evidence for their identified historical payloads.
