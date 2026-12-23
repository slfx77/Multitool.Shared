# Asset view thumbnail API

**Design proposal for review · December 10, 2026.** A tile asks for artwork for one exact asset at one physical pixel size. The app identifies what the asset contains and supplies its game-specific reader or scene. Shared schedules the work, invokes the appropriate producer and delivers owned pixels or a typed fallback. Preview focus and export checkboxes keep their own state.

## What already exists

| Existing code | What the design keeps |
| --- | --- |
| Shared `ThumbnailGallery.ThumbnailRequested`, `ThumbnailLoader<TReference>.Request` and `ThumbnailSession<TReference>` | Realized-tile requests, visible-first ordering, bounded queues and memory, per-decode cancellation, source retirement and UI-thread publication. |
| Shared `AssetReference`, `DecodedImage`, `ThumbnailContent` and `ApplicationThumbnailCache` | Exact source occurrences, fitted RGBA pixels, optional media metadata and diagnostics, and application-owned persistent caching. |
| Shared `NativeSceneThumbnailProducer`, `NativeSceneThumbnailStyle`, media poster and waveform helpers | Reusable scene capture, standard framing, bounded media decoding and video-poster caching. |
| App producers | Neversoft already orders candidates for compound files and separates slow model work from picture work. Bethesda returns a fitted image, metadata and an optional approximation or decline reason. AWE resolves exact archive entries. Oregon Trail has a catalog-bound scan producer. |

The gap is at the call site. Each app currently wires an asset classification, source lifetime and producer result into the gallery. Shared's public loader accepts a synchronous content delegate, while the native scene producer already offers async capture. The proposed session gives consumers one request and one result shape while retaining those implementations.

## Calling from an asset view

The names below are proposed C# contracts. A session is opened for one source snapshot with that app's ordered providers. `TAsset` may be an existing app row handle or a Shared `AssetReference`. The source must resolve it to an exact occurrence, including any nested archive member, record or resource variant.

```csharp
public sealed record ThumbnailRequest<TAsset>(
    TAsset Asset, ThumbnailRole Role, int PixelEdge, long RenditionRevision = 0) where TAsset : notnull;

public enum ThumbnailRole { Auto, Image, Texture, VideoPoster, AudioArt,
    Waveform, Mesh, Level, Portrait }

public interface IAssetThumbnailSession<TAsset> : IAsyncDisposable where TAsset : notnull
{
    ValueTask<AssetThumbnailResult> RequestAsync(
        ThumbnailRequest<TAsset> request, CancellationToken cancellationToken);
}

// The gallery normally requests Auto. An Actors view can explicitly ask for a portrait.
var request = new ThumbnailRequest<AssetReference>(actorReference, ThumbnailRole.Portrait, 144);
var result = await session.RequestAsync(request, tileLifetime);
```

`PixelEdge` is the positive bounding edge in **device pixels**. A 96-DIP tile on a 150% display asks for 144 pixels. Producers preserve aspect ratio. The caller uses the resulting dimensions. The rendition revision changes when a recipe setting such as actor pose or appearance changes in the current snapshot. The request never takes a display label, export checkbox, window, file-system path as a substitute for identity, or a handle to the playing preview.

### Result and fallback

| Outcome | Delivered to the caller |
| --- | --- |
| Ready | Owned `DecodedImage` pixels with width, height and straight-alpha RGBA8, the actual role/recipe, and any known metadata. A labeled approximation carries its diagnostic alongside the image. |
| No artwork | A type glyph, optional metadata and a reason such as unsupported type, missing companion, absent artwork or unavailable renderer. A readable video can still display duration when no poster can be produced. |
| Failed | A type glyph and a bounded diagnostic identifying a corrupt input or failed producer. A transient failure can be retried. |
| Canceled | The task completes with cancellation. The adapter publishes nothing for that request. |

The proposed portable `AssetThumbnailResult` represents the first three outcomes. It carries **no WinUI bitmap or source stream**. The WinUI adapter maps it to the existing `ThumbnailContent` and tile glyph. Pixel storage must remain valid after the stream, archive lease or GPU readback buffer is released. Copy borrowed buffers before returning them.

### Plugging in a producer

```csharp
public interface IAssetThumbnailProvider<TAsset> where TAsset : notnull
{
    IPreparedThumbnail? TryPrepare(ThumbnailRequest<TAsset> request);
}

public interface IPreparedThumbnail : IAsyncDisposable
{
    ThumbnailAdmission Admission { get; }
    ValueTask<ThumbnailAttempt> ProduceAsync(CancellationToken cancellationToken);
}

public readonly record struct ThumbnailAdmission(
    long SnapshotGeneration, AssetReference Occurrence, ThumbnailRole RequestedRole,
    int PixelEdge, ThumbnailWorkClass WorkClass, string CandidateId, long RenditionRevision);

public enum ThumbnailWorkClass { Picture, Scene, Media }
public enum ThumbnailRetryPolicy { StableForRecipe, Retryable }
public enum ThumbnailDeclineReason { FacetAbsent, MissingCompanion, ProbeFailed }

public sealed record ThumbnailResolvedRecipe(
    ThumbnailRole ActualRole, string RenditionId, ThumbnailCacheKey? PersistentKey);

public abstract record ThumbnailAttempt
{
    public sealed record Completed(AssetThumbnailResult Result, ThumbnailResolvedRecipe? Recipe,
        ThumbnailRetryPolicy RetryPolicy) : ThumbnailAttempt;

    public sealed record Declined(ThumbnailDeclineReason Reason, DocumentText? Diagnostic,
        ThumbnailRetryPolicy RetryPolicy) : ThumbnailAttempt;
}
```

Register providers against the opened source. A provider returns null from `TryPrepare` when it has no matching facet. An accepted plan captures the exact typed handle, source snapshot and known recipe settings. It exposes the snapshot generation, occurrence, size, role, lane and candidate identity before any dependent reads. For example, a mesh provider captures a scene factory and later calls `NativeSceneThumbnailProducer.GetAsync`; a texture provider hands its existing capped decoder the occurrence and pixel edge. The session owns the prepared plan and disposes it even when work is dropped before execution. After admission, the worker can resolve actual content and companions, construct the final recipe key, and check the cache before acquiring the full scene. The completed result carries the chosen recipe and retry policy. Leave the persistent key empty when required identity inputs are unavailable. It can decline its facet after reading the source. The caller receives a terminal result when an eligible producer finishes or the ordered candidates run out.

## How each thumbnail is made

| Requested subject | Producer and delivered artwork |
| --- | --- |
| Image, bitmap or sprite | The app resolves bytes, frame and any external palette. The image decoder fits a representative frame. Keep the full sprite in frame and preserve transparency. |
| Texture | The texture reader selects a supported face, layer and mip appropriate to the requested size. Return fitted pixels. A substituted mip or approximate decode carries its label. Include those choices in the recipe identity. |
| Mesh | The app supplies geometry, materials, textures, source front and up. Use Shared's object thumbnail framing and native capture for a consistent isometric view. |
| Level | Build the renderable level or scene from its members. Frame the complete bounds isometrically from above. Compound formats can expose both a level thumbnail and browsable children. |
| Character model file | For an exact file occurrence such as `jimmybase.grn`, the provider can use a shallow three-quarter portrait for thumbnail artwork. Selecting the file opens its model in the regular Assets mesh viewer. |
| Actor assembled from records | The app resolves the actor record, appearance, equipment, pose and face region where available. An authored sprite portrait can supply the rendition with source attribution. Bethesda’s Actors tab requests portraits by actor record identity. Assembled actors have no standalone asset occurrence. |
| Audio | For the waveform shown on the Assets board, request bounded peak-envelope artwork. Consumers that use covers request embedded or game-provided audio art. The app declares its preferred order for Auto. Preserve duration and the audio glyph when neither is available. |
| Video | Select a representative frame through the admitted video-poster path. Return a still and any known duration, dimensions and track metadata. Thumbnail creation never starts playback. |
| Archive or other file-backed container | Keep the asset in the results and show its container glyph immediately. When it also represents a recognized level or model, the app can advertise that rendition independently of navigation into its members. Ordinary folders have their own **Folders** filter. |
| Unknown binary or unsupported file | Deliver the binary/type glyph immediately. Opening the file routes to the hex preview. The thumbnail request does no speculative bulk parse. |

## From request to screen

1. **Capture.** On the source owner's thread, capture the occurrence, immutable provider inputs and a short-lived source lease. Use the app's classification and explicit role to choose candidate producers. This step performs no file I/O. A path-only legacy reference is valid only where its source can resolve it unambiguously.
2. **Schedule.** Admit work through the existing bounded scheduler. Visible tiles take priority over nearby prefetch. Use the admission value within its owning snapshot to track a queued candidate. Coalesce only when the candidate and rendition revision prove equivalent work. Preserve separate admission for expensive GPU or video jobs so scrolling past a mesh cannot stall ordinary textures. The caller can release interest when a tile leaves the viewport.
3. **Resolve.** A provider prepares a cheap recipe and produces artwork on its assigned worker. For Auto, an unclaimed or declined candidate can fall through to the next authorized facet of the same occurrence. A texture-only PSX can decline in the scene lane and try the picture lane at the tile’s current priority. The source can authorize that same route after a compound model scan fails when picture data is advertised. Release the old lane before queuing the next one. A model-only failure or corrupt claimed picture completes with its diagnostic. Preserve the first meaningful diagnostic when no candidate succeeds. An explicit Portrait or Level request stays on its requested role and can return its own glyph.
4. **Cache.** In memory, scope results to the exact source snapshot, occurrence, resolved rendition and size. Keep the scheduling identity available for finding pending work. A disk key includes stable source and occurrence identity, actual primary and companion content, requested dimensions and every pixel-affecting recipe input. Examples include palette, pose, equipment, camera, renderer revision and poster position. A provider without a complete key still produces an uncached result. Persist successful verified artwork only. Disk failure leaves decoding available.
5. **Deliver.** The worker returns a result independently of the UI dispatcher. Capture a binding revision for each realized row. On the UI thread, verify that revision, the source snapshot, occurrence, requested role and size before assigning a bitmap, including on a warm hit. A recycled row or an earlier DPI request can finish late. Discard its result for that tile. Release request resources on success, failure and cancellation. Retiring a source cancels and drains its queued and active reads before disposing the provider and releasing the corresponding source and dependent owners.

If two tiles request the same recipe concurrently, they may share one production job. Each waiter has independent cancellation. Canceling one waiter must leave the other eligible for delivery. Checkbox changes, sorting and filtering never invalidate source content. Newly visible rows simply request what they need.

A cache hit must reproduce the same metadata and approximation label as a fresh render. Keep the facts with the cached rendition or reconstruct them from its recipe before publishing. A deterministic refusal can be remembered in the current session. Cancellation and temporary device or I/O failures do not become persistent misses.

## Integration and acceptance

Start with a Shared adapter for the current synchronous image path and the async scene path. Give the existing content-session binding an async route for producers that await native capture. Existing synchronous callbacks remain valid. Route a request through one scheduler only. The reusable producer contract must work with owned pixels on a headless host; a host lacking a GPU or codec can return the typed fallback.

First prove the boundary on a texture, a textured mesh and a compound PSX occurrence. Then adapt Bethesda's actor results, AWE's archive readers, Oregon Trail's scan/catalog entries and the audio/video providers at their actual Shared pins. Keep app-specific readers, appearance assembly, metadata, fallback order and cache provenance with their owners.

Acceptance examples include two same-named archive members yielding different artwork, a recycled tile during slow capture, a DPI or appearance change during a cache hit, two waiters with one cancellation, a missing companion, a warm-cache reread, a malformed movie with usable metadata, and three checked files surviving view changes while a fourth file is previewed. These are proposed acceptance cases. The hosted concept uses prepared sample media.

Source inspected for this proposal: Shared `5c12ed8a`, Bethesda `4749a555b`, Neversoft `d4b0d3ce`, AWE `63714ac8`, Oregon Trail `3e8dd40`. The design starts from the implementations named above and the existing Shared documents `thumbnail-gallery.md`, `thumbnail-cache-v1.md`, `asset-occurrence-identity-v1.md` and `browser-selection.md`.

## Foundation design review

The first implementation can extend the existing loader with an awaitable content callback. Keep the provider interfaces and portable result names internal until the texture, textured mesh and compound PSX paths prove the boundary. The current draft's provider and session examples are useful for describing that first slice.

### Worker, ownership and fallback

- Add `BeginContentSessionAsync` alongside the current `BeginContentSession`. The existing gallery loader still admits tile work, owns the cache budget and publishes realized tiles. `NewestFirstWorker<T>` currently takes a synchronous `Action`. Its async path must await each job through completion and retirement. Passing an async lambda to the existing action would let the worker declare a slot free and tear down a source while its job is still running. Keep Neversoft's separate picture, media and scene lanes and the current visible-first policy. [Loader and retirement](../src/Slfx77.Multitool.WinUI/Images/ThumbnailLoader.cs) · [Worker](../src/Slfx77.Multitool.Core/Browsing/NewestFirstWorker.cs)
- Capture only the exact occurrence and cheap classification on the UI thread. The source session pins its snapshot. The admitted job owns any additional preparation or input leases and releases them on every exit. Acquire the scene and its capture-specific lease through the existing producer factory after a disk miss. Source retirement stops admission, cancels and drains work, then disposes producers and releases the snapshot. If work is shared, cancel the job when its last waiter leaves or the source retires. A recycled tile cancels only its own interest. [Session](../src/Slfx77.Multitool.WinUI/Images/ThumbnailSession.cs) · [Scene producer](../src/Slfx77.Multitool.WinUI.Direct3D12/Scenes/NativeSceneThumbnailProducer.cs)
- Distinguish an unclaimed candidate before work, a facet declined after reading, and a terminal result. Each prepared candidate supplies its work class and the source adapter authorizes fallback for the same occurrence. A texture-only PSX may decline in the model lane after reading its header, then enter the picture lane at the tile’s current priority. A failed compound model scan can follow that route when the source advertises picture data. Model-only failure and a corrupt claimed picture retain a diagnostic. Keep the first meaningful diagnostic if the authorized candidates run out. An explicit role stays on that role. [Neversoft compound behavior and focused tests](../../NeversoftMultitool/TestOutput/neversoft-codex-20261210/assets-board/thumbnail-contract-review.md)
- Map terminal ready, no-artwork and failed outcomes to bounded `ThumbnailContent` at the UI boundary. Retain typed reasons and retryability. The current loader can cache a null failure until eviction or source refresh. A transient miss must remain retryable within the source session. [Content contract](../src/Slfx77.Multitool.WinUI/Images/ThumbnailContent.cs)

### Identity, pixels and cache behavior

- Bind the memory and in-flight key to the snapshot generation, exact occurrence, requested role, actual recipe inputs and physical size. Reuse `AssetReference.OccurrenceId` or resolve legacy references once to an unambiguous occurrence. The current loader's reference-only memory key is valid within its fixed-size session. Use the existing versioned `ThumbnailCacheKey` for disk entries. Include the actual produced dimensions and all content and pixel-affecting inputs. Native capture already checks both stored dimensions. Evaluate aspect fit and the size limit before admitting the request. [Occurrence identity](../src/Slfx77.Multitool.Core/Assets/AssetReference.cs) · [Cache key](../src/Slfx77.Multitool.Core/Caching/ThumbnailCacheKey.cs)
- The disk store currently persists `DecodedImage` pixels. For the first slice, reconstruct metadata and approximation information from the same verified recipe or skip disk persistence for that result. A later format can persist the extra facts with the image under one versioned identity. A `DecodedImage` holds a read-only view over the supplied buffer. The producer must transfer stable memory or copy pooled or borrowed pixels before it releases the lease. Recheck the live binding, role and size on the dispatcher before publishing. [Disk cache](../src/Slfx77.Multitool.Core/Caching/ThumbnailDiskCache.cs) · [Pixel buffer](../src/Slfx77.Multitool.Core/Media/DecodedImage.cs)

### Consumer occurrence and ownership

| Consumer | Identity and lifetime requirements |
| --- | --- |
| Bethesda | Identify the exact nested archive member. An actor recipe uses the winning record, load-order appearance dependencies and pose. Drain archive-backed and actor work before retiring their respective owners. |
| AWE | Keep the catalog and exact member identity. The recipe depends on the OMT directory fingerprint, companion inputs and portrait or render settings. Reuse the async producer currently called from the synchronous callback. |
| Oregon Trail | Keep the registered scan node tied to its scan generation and container. Include the numeric or named resource and language. Drain reads before releasing the registry and dependent palette data. |

### Window behavior

Reuse the Shared shell's 224-DIP labeled pane, 48-DIP compact rail and hamburger. The Assets workspace owns a separate file-tree toggle. Keep unchecked Gallery checkboxes hidden at rest and reveal them on pointer hover or keyboard focus. Checked Gallery tiles always show the check. Details retains its own checkbox column. Preview uses the focused occurrence, while export uses the checked occurrences even when rows move, filter out or switch views. Keep the apps’ existing check ownership and qualify independent tree controls in AWE and Oregon Trail.

### Navigation, selection and inspection

In all four apps, **Explore → Assets → Files** starts with **Folders** checked in the filter menu. Details and Thumbnails show immediate subfolders alongside files and assets. Double-click a folder to open it. The tree remains available without a separate row of folder shortcuts.

Clear **Folders** to hide folder rows in both views. Leave the tree, file-type selection, file-backed archives and **Include subfolders** unchanged. Recursion adds files from descendants. **Select folder and all contents** checks every descendant, including members of nested containers and descendants hidden by the current filter. Keep the existing choice of expanding a checked archive or exporting it whole.

For a native check, open a location with a subfolder and a nested archive. Verify both appear by default in Details and Thumbnails. Hide folders, switch views, change file types and toggle recursion. Verify that folder rows stay hidden, the tree still opens the subfolder, and the archive follows its own filter. Recheck **Folders** and open the subfolder from the results. Verify that both export modes still find the expected files.

The four applications use the Shared framework. The current shell path is Explore → Assets, Data, Maps. Data contains Records, Layouts, Dialogue and Actors tabs where supported. Separate destinations remain an open design option.

In Assets, selecting a file-backed character model such as `jimmybase.grn` opens the mesh viewer. Keep its diagonal portrait in the thumbnail. For supported clips, expose Play, scrub and a Loop checkbox beside the preview. Verify the transport using an original file-backed model while retaining export checks. Bethesda’s Fallout: New Vegas Craig Boone record (NPC_ `00092BD2`) opens the assembled actor in Data → Actors. The assembly has no standalone mesh, no checkable tile, no archive membership and no extraction entry in Assets. [Corrected Actors demo](https://multitool-concept-review.shadyrice1024.chatgpt.site/demo/index.html#actors/nv/00092BD2)

Arrange Hex paging, go-to-offset and byte search in two aligned columns. Keep the offset relative to the open file. Bethesda's source-offset jump remains a separate command for a memory-dump-backed asset with a known offset. Native verification should navigate to an offset, page around it and find a byte sequence in a real file at the agreed widths. [Published Assets board](https://multitool-concept-review.shadyrice1024.chatgpt.site/boards/assets/index.html) · [Connected review demo](https://multitool-concept-review.shadyrice1024.chatgpt.site/demo/index.html)

### Window sizes and first native checks

Use the prototype's 1440, 1000 and 761 DIP transitions as starting values for native measurement. Apply the shell transition to the window's effective client width. Decide whether the tree docks from the width left for Assets after the shell, its splitters and measured pane minima. At the 1280 × 1440 snap, the expected native layout is rail, tree, browser and Preview at 100% and an on-demand tree beside browser and Preview at 150%. At 2560 × 1440, the labeled rail and docked tree should fit at both scales. At the narrowest width, keep the title-area hamburger and use one workspace pane at a time. Repeat against the real WinUI client area on each side of the transitions before settling the numbers. [Shared shell](../src/Slfx77.Multitool.WinUI/Shell/ApplicationShell.xaml)

The first native gate uses three checked items and a fourth previewed item through Gallery, Details, the file-tree toggle, and the four width and scale combinations. Verify Gallery checkbox reveal with pointer and keyboard, and that checked tiles still show a check after focus leaves. Verify that Boone’s Records action opens Data → Actors, that his assembled appearance is absent from the Assets catalog and extraction plans, and that a file-backed character model still opens in the Assets mesh viewer. The first producer gate uses same-named occurrences and two languages of one resource, a recycled tile during capture, a DPI and recipe change during a warm hit, two cancelable waiters, a corrupt input with readable metadata, and an ordinary picture completing while a model is held. The Neversoft baseline passed all 64 focused browser cases. The current boards are design references.
