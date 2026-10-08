# World viewer contracts (slice S1)

October 7, 2026. Slice S1 of the "one world viewer for every game" program adds the
portable Core contracts that the shared world viewer host (S3), the generic 3D input
(S4) and every application adapter build on. It adds no WinUI code, no renderer and
no adapter. Verified on 2026-10-07 at base `2a1b5ff1`: Full-analyzer builds of
Core.Tests, Media.Tests, WinUI.Tests and the ControlGallery with 0 errors and no new
analyzer warnings on S1 lines; 74 Maps and Worlds tests pass; WinUI.Tests 199/199; the
remaining Core and Media failures are the base's own Granny and scene-certificate cases.

Owner rulings this slice follows:

- D1 (2026-10-07): evolve Shared's `MapPreviewControl` and `NativeViewport` /
  `NativeSceneView` up to parity with Bethesda Multitool's World tab, which is the
  acceptance checklist; do not lift the World tab controls wholesale.
- D2 (2026-10-07): classic 3D goes through `ModelDocument` scene readers and the shared
  default renderer with shader and material override hooks.
- Transition guideline (2026-10-07): the shared viewer is a generic, customizable clone
  of BMT's World tab (`WorldMapControl` 2D, `WorldView3DControl` 3D). BMT moves onto it
  with no loss of fidelity or performance. The contracts must carry everything the
  World tab reads today, must not force copies or eager materialization BMT avoids, and
  must keep the existing `Core/Maps` API compatible for AWE.

## Contracts

### C1. World catalog (`Core/Worlds`)

`IWorldCatalogSource` loads a `WorldCatalog` asynchronously and cancellably. Both are
stamped with a source generation; a catalog, entry, document or chunk is stale once its
generation differs from `CurrentGeneration`.

`WorldCatalog` holds flat, ordered lists of `WorldCatalogGroup` and `WorldEntry` linked
by identity. A group names its parent group; an entry names its group and optionally a
parent entry in the same group (dungeon levels, or exterior cells under their
worldspace). Construction rejects repeated identities, unresolved parents and groups,
parent entries in another group, cycles, nesting deeper than 32, and entries of another
generation. Navigation (`RootGroups`, `GetSubgroups`, `GetEntries`, `GetChildren`,
`GetGroupPath`) is precomputed in O(groups + entries) and keeps catalog order.

`WorldEntry` carries a stable string `Id`, `Label`, `Kind` (Exterior, Interior, Level,
Wilderness, Mission, Zone, Other), `GroupId`, `Capabilities` (Map2D, Scene3D, or None for
a listing such as an unlinked location) and `SourceGeneration`. Optional init-only
details: `ParentId`, `Detail` (secondary searchable text such as an editor ID or file
name), `GridCell`, `ContentCount` (cells of a worldspace, objects of a cell), the
expected `Coordinates`, and `DefaultFrame`, the map rectangle to frame on open; its
center is the default focus. A `MapFocus` cannot live in a catalog entry because it is
bound to a document's inspection domain, which does not exist until the document loads.

### C2. Map markers, legend and streamed map content (`Core/Maps`)

All additions are new types or init-only members; see "Compatibility" below.

- `MapMarker` is a validated value type: numeric `Id`, `Position`, `Label`,
  `CategoryIndex` (legend ordinal, or -1), optional `Heading` (radians from map +X toward
  map +Y), optional `Footprint`, optional `IconKey`, and `Flags` (Disabled,
  ApproximateFootprint). The numeric `Id` is also the inspection key: a 2D marker and a
  3D scene element with the same identity are the same source object, which is how a
  view keeps one selection across both presentations. It replaces a separate string
  inspection key, which would cost one formatted string per placed reference.
- `MapMarkerFootprint` is an extent relative to the marker position, rotated by the
  heading. One extent may be zero.
- `MapLegend` is an ordered list of `MapCategory` (identity, label, straight-alpha
  swatch color, default visibility, icon key, optional resource key). Markers refer to
  categories by ordinal, so a per-frame visibility check is an array index.
- `MapMarkerStyle` is per-layer data: diameter, icon scale, zoom-aware sizing, hit
  radius and floor, scale gates for the layer, footprints and labels, footprint padding,
  the small-footprint area, label count, disabled opacity, hit priority and whether the
  layer is selectable at all. Its `ResolveHitRadius` is BMT's `MapMarkerMetrics` rule.
- `MapMarkerHitTest.Query` returns at most 64 ranked `MapMarkerHit`s for a
  `MapInspectionContext`, over materialized markers and marker sources. Ranking: hit
  priority, then small before large footprints, then distance, then drawing order (later
  layer, then later marker). This reproduces BMT's click order (dangling, then map
  marker, then placed object; small boxes before large ones; nearest center) and adds a
  deterministic list for the existing selection cycling.
- `IMapMarkerSource` keeps large marker sets (every placed reference of a worldspace)
  in the adapter's spatial index; views query the visible area, hit tests a small area.
- `IMapShapeSource` keeps large vector sets (navigation meshes) in the adapter and
  returns stable `MapShape` instances so views cache native geometry by reference. The
  query takes the scale so the adapter can return per-cell summaries when zoomed out.
- `IMapRasterTileSource` streams a raster as tiles at several `MapTileLevel`s keyed by
  `MapTileKey`. Levels may share a tile size and differ in pixels (BMT's per-cell texture
  tiers), grow the tile (coarse overview tiles) or cover the world with one tile (the
  aggregate overview). The adapter owns `SelectLevel`; `MapTileLevel.SelectCoveringLevel`
  is the default rule.
- `IMapViewRasterSource` renders exactly what a view shows (BMT's top-down render
  provider): a `MapViewRasterRequest` (area, pixel size, visible layers and categories,
  disabled filter) yields a `MapViewRaster` with an `IsComplete` flag for re-requests.
- `MapGrid` describes the cell grid (origin, cell size, inverted rows for north-up maps
  of +Y-north worlds, label threshold); `MapGridCell` names a cell.
- `MapLayer` gains `Markers`, `MarkerStyle`, `MarkerSource`, `ShapeSource`,
  `TileSource`, `ViewRasterSource`, `ExclusiveGroupId` (radio-style background choice)
  and `SupersedesLayerIds` (a rendered layer replacing object dots and flat water).
  Draw order within a layer: tiles, placed rasters, view raster, shapes, source shapes,
  markers, source markers.
- `MapDocument` gains an overload taking a `MapLegend` and an optional `MapGrid`; it
  checks marker identities across layers, legend ordinals, the aggregate marker budget
  and superseded layer references.
- `MapInspectionContext` gains `VisibleCategories`, `Scale` and `IncludeDisabled`.

### C3. World scene document (`Core/Worlds`)

`WorldSceneDocument` is renderer-agnostic. Its constructor fixes the frame: the same
`MapCoordinateSpace` as the world's map (the link for 2D/3D focus), `WorldUp`, `Units`
(`SceneUnits`, with `UnitsPerMeter`), `Bounds` and an optional `MapLegend`. When the
coordinates carry a world mapping, `MapPlaneNormal` is `cross(VerticalAxis,
HorizontalAxis)`, the axis water heights are measured along, and world up may not lie
in the map plane.

Content is placed in the document, streamed by cell, or both:

- `Instances`: `WorldSceneInstance` value types (numeric `Id`, opaque `ModelKey`, exact
  row-vector affine `Transform`, optional model-space `LocalBounds`, `CategoryIndex`,
  `Flags`: Disabled, Helper, LodStandIn, Unselectable). Static geometry is an instance
  with the identity transform. Model keys may name variants (`path#variant`).
- `Billboards`: `WorldSceneBillboard` (sprite key, anchor position, size in document
  units, image-fraction anchor defaulting to bottom center, `WorldBillboardFacing`
  Axial or CameraPlane relative to `WorldUp`).
- `Lights`: `WorldSceneLight` (Ambient, Directional, Point, Spot; linear color, a separate
  intensity, range, cone angle, flags).
- `WaterPlanes`: `WorldSceneWaterPlane` (map-rectangle footprint, signed height along the
  plane normal, opaque material key).
- `ChunkSource`: `IWorldSceneChunkSource` lays chunks on a `MapGrid` (normally the map's
  cell grid), reports cells with content by area, and loads a `WorldSceneChunk` (terrain
  key, instances, billboards, lights, water, optional bounds) per cell.
  `ValidateChunk` checks a loaded chunk against the document's legend and frame.
- `StartPose` (`CameraPose`), `Collision` (`ICameraCollisionProvider`, which admits walk
  mode through `CanWalk`), and `Content` (`IWorldSceneContentProvider`, resolving model
  and terrain keys to `ModelDocument` and sprite keys to `DecodedImage`).

`ModelDocument` remains the geometry carrier (D2): a scene references each model once
by key however many times it is placed, and never copies geometry.

### Focus between 2D and 3D

`WorldFocus.TryCapture` and `WorldFocus.TryApply` convert between a `MapFocus` and a
`CameraNavigationState` when the map and the scene share a frame
(`MapCoordinateSpace.HasSameFrame`). `MapFocus` alone transfers only within one
inspection domain, and a world's map and scene are normally different domains. The
`WorldFocusAnchor` chooses the camera point: `Eye` (where a flying or walking camera
stands; BMT's behavior in both directions) or `Pivot` (an orbiting camera; identical to
`MapFocus.TryApplyToCamera`). Applying keeps the height along the plane normal, the
orientation, lens and limits. After a move in walk mode the host creates fresh
`CameraMotionState` and advances it by zero time to seat the eye on the ground.

## How renderers consume a scene

A consumer renderer (an `INativeViewportRenderer`, such as BMT's Bethesda renderer
plug-in) reads the frame, `WorldUp`, `Units`, `Bounds` and `StartPose` to set up its
camera, and resolves `ModelKey`, `TerrainKey`, sprite and water material keys against
its own caches. It may ignore `ChunkSource` and stream from its own per-cell caches,
since chunk cells are the same grid cells it already uses; the contract never forces a
second materialization. Source-specific inputs that no generic renderer understands
(weather, climate, image space, sky, day/night schedules, material swaps, SpeedTree
dimming) stay with the consumer renderer, which finds them through the entry identity,
the element `Id` and the key. Picking returns element `Id`s through the consumer's
`IInspectionProvider`.

The shared default renderer (`NativeScenePreview` today, evolved in S4) resolves keys
through `Content`. Placed instances map one to one onto `ModelScenePlacement`
(identity, model, transform) for `ModelSceneComposer`; billboards become camera-facing
quads; water planes become flat quads at `MapPlaneNormal * Height`. Chunks within the
load radius are composed and released as the camera moves. `ModelSceneComposer` caps a
composition at 4,096 placements, so the default renderer composes per chunk rather than
per world. Walk uses `Collision` through the existing `CameraMotion`.

## Performance notes

- Markers, instances and billboards are value types; a chunk or a query result is one
  array, and text fields borrow the adapter's existing strings.
- Large point and vector sets stay in the adapter (`IMapMarkerSource`, `IMapShapeSource`)
  and are queried synchronously by area, as BMT's spatial index is today. Shape sources
  return stable instances so native geometry caches by reference.
- Terrain and water rasters stream by tile with the view owning priority, concurrency,
  memory caps and eviction, as BMT's terrain streaming does; nothing builds an eager
  whole-world raster unless the adapter offers one as a level.
- Document admission is O(layers + materialized markers). Streamed content is checked
  when used: marker source results during hit tests, chunks through `ValidateChunk`.
- Hit tests are linear over materialized markers (BMT scans its map markers linearly)
  and use the source's spatial query otherwise.
- Content keys are strings, as BMT's mesh cache keys (`ModelPath#VariantKey`) already are.

## Mapping from BMT's World tab

`WD` is `Core/WorldData/WorldViewData`. "Consumer" means the BMT adapter or renderer
plug-in keeps the data and reaches it through the listed identity; nothing is dropped.
Gaps are listed with the slice that closes them.

### Catalog and navigation

| BMT input | Contract | Notes |
|---|---|---|
| `WD.Worldspaces` (combo and searchable list) | `WorldEntry` (Exterior): `Id` from FormID, `Label` FullName, `Detail` EditorID, `ContentCount` cell count, Map2D and Scene3D | The combo label `FullName (EditorId), N cells` is formatted by the host from these fields. The cross-view identity becomes the entry `Id` instead of the combo index. |
| `WorldspaceRecord.ParentWorldspaceFormId` | `WorldEntry.ParentId` | Child worldspaces nest under their parent in the same group. |
| `WD.UnlinkedExteriorCells` (pseudo-entry) | `WorldEntry` (Exterior) with its own `Id` and `ContentCount` | |
| `WD.InteriorCells`, Interiors browser grouped by first letter | `WorldEntry` (Interior) in adapter groups; `Detail` EditorID, `Label` FullName, `ContentCount` objects | |
| `WD.AllCells`, `CellByFormId`, All Cells browser, `CellSortMode` | Exterior cells as child entries with `GridCell` and `ContentCount`; sorting by either is host work | |
| Worldspace framing from occupied cells | `MapDocument.Bounds` or `WorldEntry.DefaultFrame` | |
| Cell detail framing (cell rectangle plus 200 units; interior object extent plus 200) | `WorldEntry.DefaultFrame` | |
| Save-only loads (no worldspaces) | An entry whose map holds only the save layers | |
| `WorldNavState` back and forward | Gap, S3 host: history keyed by entry `Id` and frame | |

### 2D map

| BMT input | Contract | Notes |
|---|---|---|
| Canvas = (X, -Y), north up | `MapCoordinateSpace(world, null, units, 0, +X, -Y)`; `MapGrid(origin 0, cell, cell, invertRows: true)` | `MapGrid` reproduces `gx = floor(X / S)`, `gy = floor(Y / S)` and the canvas cell rectangles exactly (pinned by `MapGridTests`). |
| `WD.CellWorldSize` (4096, 8192, Starfield 100) | `MapGrid` cell size; scene `ChunkSource.Grid` | |
| Cell grid lines, `x,y` labels above zoom 0.05 | `MapGrid.LabelMinimumScale = 0.05` | Black cell fill without a background is host behavior (S3). |
| Background layer choice (`WorldMapLayer`: Heightmap, VertexColors, TerrainRegions, TerrainTextures, Slope) | One layer each, `ExclusiveGroupId = "background"`, each with a `TileSource` | |
| `HeightmapColorScheme`, Slope lighting hour | Adapter settings; changing one bumps the tile source `Generation` | |
| Aggregate 33 px/cell bitmap; `WD.Heightmap*` precomputed for `Worldspaces[0]` | A whole-world `MapTileLevel` (one tile); the adapter may return its precomputed buffer | |
| Coarse 512 px tiles for oversized worlds | A `MapTileLevel` with multi-cell tiles | |
| TerrainTextures tiers {33, 66, 132, 264, 528, 1056} px/cell and the aggregate LOD below 24 px/cell | `MapTileLevel` per tier plus the aggregate level; the adapter's `SelectLevel` keeps the 24 px/cell switch | |
| Water tiles in lockstep with terrain, or the world water bitmap; `WD.WatersByFormId` palette | A water layer with its own `TileSource` on the same levels | Building both in one worker stays an adapter optimization. |
| Placed objects via the spatial index (`PlacedRefIndex`, `WorldSpatialIndex`) | Layer with `MarkerSource`; `MapMarker` `Id` FormID, `Heading` = `MapCanvasYawRadians(RotZ)`, `Footprint` from clamped OBND (`ApproximateFootprint` when clamped), `CategoryIndex` from `PlacedObjectCategory`, `Disabled` from `IsInitiallyDisabled` | Style: `MinimumScale 0.05`, `FootprintMinimumScale 0.07`, `Diameter 4`, `HitRadius 30`, `MinimumHitRadius 12`, `FootprintPadding 5`, `SmallFootprintArea 1,000,000` (BMT's half-extent product 500 squared, times four), `HitPriority 1`. |
| Actor dots (ACHR, ACRE), dimmed when disabled | Layer with `MarkerSource`, `MinimumScale 0.02`, `Diameter 5`, `HitPriority 1`, `DisabledOpacity` | Equal priority with objects keeps BMT's joint nearest-center ranking. |
| Map markers (`WD.MarkersByWorldspace`, folded child copies keeping the FormID) | Materialized `Markers`; `Id` packs the FormID with the fold index; `Label` `MarkerName`; `IconKey` from the TNAM type | Style: `Diameter 16`, `IconScale`, `FullSizeScale` and `MinimumSizeFactor` from the game profile, `HitRadius 20`, `MinimumHitRadius 12`, `LabelMinimumScale 0.05`, `MaximumLabels 250`, `HitPriority 2`. |
| `MapMarkerCatalog` (name, icon, glyph and color fallback per type) | `IconKey` | Gap, S3: the icon provider contract that resolves keys to art and glyph fallbacks. |
| `PlacedObjectCategory` (22) and OKLCH colors; legend toggles; Map markers checkbox | `MapLegend` with `Color`; category visibility through `MapInspectionContext.VisibleCategories` | |
| "Initially disabled" toggle | `MapMarkerStates.Disabled`, `MapInspectionContext.IncludeDisabled` | |
| `WD.SaveOverlayMarkers` (not hit-testable), `WD.PlayerPosition` | Marker layers with `MarkerStyle.Selectable = false` | |
| `WD.NavMeshesByCell` with zoomed-out summary rectangles | Layer with `ShapeSource` (scale-aware) | BMT's summary uses a fixed 4096 instead of the cell size; an adapter should use the cell size. |
| `WD.DanglingRefs` overlay (tints, dots, badges) | Tints through `ShapeSource`, dots as markers with `HitPriority 3` | Gap, S3: tier outlines and "+N" or EditorID badges need a consumer layer renderer (`IMapLayerRenderer`). |
| Spawn overlay for a selected actor (`WD.SpawnIndex`) | None | Gap, S3: selection-dependent overlays through a consumer layer renderer. |
| Rendered models (`ITopDownSceneRenderer`), replacing dots and flat water | Layer with `ViewRasterSource` and `SupersedesLayerIds = [objects, water]` | Lighting hour, interior ceiling clip and terrain color are source settings. The re-request policy (pan of 128 px, zoom bucket, 300 ms, single flight) is host work (S3). |
| Hover and selection pane (`BuildObjectProperties`) | Consumer `describe` by `Id`, returning `MapInspectionDetails` | |
| Cursor readout X, Y | Host, through `MapCoordinateSpace.TryToWorld` | |
| Click priority dangling, marker, object, cell | `HitPriority` 3, 2, 1, then `MapGrid.TryGetCell` | |
| Zoom 0.001 to 50, default 0.05, wheel factor 1.15 | Host settings (S3); `MapViewportState` admits the range | |
| Map export (`MapExportRequest`, `WorldMapExportPlan`, manifest) | Tile sources serve any level | Gap, S3 or S7: the export pipeline itself. |
| UIA peers for markers | Gap, S3 host | |

### 3D scene

| BMT input | Contract | Notes |
|---|---|---|
| Cell set and the render-distance square (`QueryCellsInRadius`, default 16 cells) | `IWorldSceneChunkSource` (`Grid`, `DefaultLoadRadius 16`, `QueryChunks`, `LoadChunkAsync`) | The square selection and nearest-first order are host work (S4). |
| `PlacedReference` position, rotation, scale | `WorldSceneInstance.Transform` = `PlacedReferenceTransform.ComposeWorldMatrix` | Exact; the Euler negation stays in the adapter. |
| `ModelPath`, `MODS`/`MSWP`/`MODC` variant | `ModelKey` = `path#variant`, matching `ReferenceMeshCache12` keys | |
| `Bounds` (OBND) | `LocalBounds` | |
| `IsInitiallyDisabled`, `WD.XespDisabledRefs` | `WorldElementStates.Disabled` (own flag or XESP) | |
| Marker meshes, imposters and LOD duplicates | `Helper`, `LodStandIn` | |
| Grass scatter, BNDS splines (not pickable) | Instances with `Unselectable`, or kept inside the consumer renderer | |
| `BaseFormId`, `EmittanceFormId`, SpeedTree leaf textures and dimming, actor catalog | Consumer, by `Id` and key | |
| `PlacedLight` | `WorldSceneLight.Point` or `Spot` (`Id`, color, intensity, range, cone angle, `Disabled`) | Falloff exponent and LIGH flags are consumer data by `Id`. |
| Terrain (LAND heights, VCLR, normals, ATXT/VTXT layers) | `WorldSceneChunk.TerrainKey` | BMT has no terrain LOD; the default renderer gets a `ModelDocument` through `Content`. |
| Water (XCLW, WRLD default, WATR per camera cell, interior footprint) | `WorldSceneWaterPlane` per chunk (exteriors) or in the document (interiors), `MaterialKey` WATR | NIF-embedded water stays inside the consumer renderer. |
| Climate, weather, regions, image space, IMAD, GMST moons, day/night schedule, wind, shadows, Starfield routes | Consumer renderer, by entry `Id` and camera cell | Gap, by design: no generic environment contract in S1. |
| Interior lighting (XCLL, LGTM) | `WorldSceneLight.Ambient` and `Directional` | Fog is consumer data (gap, as above). |
| Z up, about 70 units per meter, eye height 112 | `WorldUp`; `SceneUnits` (69.99125 or 69.9904 units per meter, reverse engineered); `CameraMotionOptions` unit scale | |
| Fly and walk (`FlythroughCameraController`) | `CameraMotion` Fly and Walk | |
| Orthographic, isometric and trimetric projections | Gap, S4: `CameraLens` is orthographic-capable, the azimuth presets are host work | |
| Start poses (exterior overview, interior centroid, door warp) | `WorldSceneDocument.StartPose` | Door warps as an action are a gap for S4. |
| Walk collision (ground ring sampling, ceiling ray, capsule sweep) | `ICameraCollisionProvider`, implemented by the adapter over BMT's raycasts | |
| 3D picking with cycling and history | Consumer `IInspectionProvider`; identities are element `Id`s | |
| Asset roots, dump renames, model path index | Consumer content provider and renderer | |

### 2D and 3D focus

| BMT behavior | Contract |
|---|---|
| 3D to 2D: the camera eye XY; 2D keeps its zoom | `WorldFocus.TryCapture(..., WorldFocusAnchor.Eye, ...)` |
| 2D to 3D: eye XY moves to the view center, Z, yaw and pitch kept | `WorldFocus.TryApply(..., WorldFocusAnchor.Eye, ...)` (pinned by `WorldFocusTests`) |
| Clamp to occupied-cell bounds before transfer | Host (S3) |
| Interiors transfer the cell | Entry `Id` |
| Selection travels with the focus | Shared element `Id` |

## Deliberate differences from BMT

- Scale thresholds are exclusive for drawing and for hits. At exactly zoom 0.05 (BMT's
  default) BMT hit-tests placed objects it does not draw; the contract does neither.
- Radius tests include their edge; BMT excludes it for marker and object radii and
  includes it for footprints. The two differ only at exact equality.
- The 2D hit test returns up to 64 ranked hits, so the shared selection can cycle; BMT's
  2D map returns one. The first hit is BMT's choice.

## Compatibility

Existing `Core/Maps` members keep their signatures, behavior and exceptions. The
original `MapDocument` constructor delegates to the new overload with
`MapLegend.Empty`. `MapLayer` and `MapInspectionContext` keep their single constructors;
their additions are init-only properties whose defaults (no markers, the default style,
no sources, no filters, unknown scale) leave existing callers unchanged. Map documents
have no serialized form. `MapDocumentCompatibilityTests` pins the defaults, the
exception types and parameter names of legacy failures, the constructor signatures and
the existing limit values. `MapLimits` gains `MaximumCategories`, `MaximumMarkers` and
`MaximumTextLength`; existing limits are unchanged. The
WinUI `MapPreviewControl` ignores the new members until S3 draws them.

## Deferred

- S3: the `WorldViewerHost`, the per-entry map and scene loading contract with its
  inspection binding, the marker icon provider, consumer layer renderers, navigation
  history, export, UIA peers.
- S4: generic 3D input on `CameraMotion`, projection presets, door-warp actions, the
  default renderer's chunk streaming.
- S7: the ESM adapter over `WorldViewData` and the Bethesda renderer plug-in.

## S3 map (slices S3.1 to S3.3)

October 7, 2026, under Bethesda's claim A; built and tested October 8 from canonical
`a314d799`: Full-analyzer builds of Core.Tests, WinUI.Tests and the ControlGallery with
zero errors and no warning on a changed line; Core suite 5,669 passed, 2 skipped and
the 14 pre-existing Granny and scene-certificate failures of the base; WinUI.Tests 199
of 199. No desktop probe of the map has run yet (S3.5). These slices
make `MapPreviewControl` draw and select what the S1 contracts carry, and add the
per-entry loading contracts the S3.4 host builds on. Every public change to existing
types is additive; `MapViewOptions.Default` keeps the control exactly as AWE and
`NativeScenePreview` use it today.

### Loading and identity (`Core/Worlds`)

- `IWorldDocumentSource` extends `IWorldCatalogSource` with `LoadMapAsync` and
  `LoadSceneAsync` per `WorldEntry`; null means the entry has no such view.
- `WorldMapPresentation` pairs an entry (which must offer Map2D) with its
  `MapDocument`, plus optional `Inspection`, `Describe`, `DescribeHover` (the World
  tab's status-line text), `Elements` and `ViewOptions`. Providers and bridges must use
  the document's exact domain. `ResolveElements()` and `ResolveInspection()` supply the
  defaults once: a `MaterializedMarkerTargets` when the domain was sized for it, then a
  `MapMarkerInspectionProvider` over it.
- `WorldScenePresentation` pairs an entry (which must offer Scene3D) with its
  `WorldSceneDocument`, an optional `Elements` bridge of the 3D picker's domain and
  `DescribeElement` by element identity.
- `IWorldElementTargets` bridges 64-bit element identities (`MapMarker.Id`,
  `WorldSceneInstance.Id`) and dense `InspectionTarget` occurrences in both directions,
  with three members only; `InspectionTarget` is unchanged (foundation ruling, October 7,
  2026). The full `ulong` is kept both ways and an occurrence is never derived by
  narrowing or hashing it, so identities above `int.MaxValue` or sharing their low 32
  bits (one record placed twice, fold index packed above it) stay distinct. The mapping
  is scoped to its domain, which carries the source generation and document identity,
  and never reassigns an occurrence that selection history may retain; foreign or stale
  domains and unknown elements are rejected. Streaming adapters answer each lookup from
  their own index (an element's position in an existing reference array), so a click or
  a selection never materializes a world. `MaterializedMarkerTargets` numbers the
  materialized markers of every layer in drawing order (or, through `FromElements`, any
  element list such as a scene's instances), then an optional list of selectable cells
  (the cells that exist in the source, as the World tab inspects only those); size the
  domain with `MaterializedMarkerTargets.Count` before building the document. Map and
  scene presentations require their domain's source generation to equal the entry's.

### View options (`Core/Maps/MapViewOptions`)

| Member | `Default` (today's control) | `WorldMap` (World tab) |
|---|---|---|
| `MinimumScale`, `MaximumScale` | 1e-6, 1e6 | 0.001, 50 |
| `FitMargin` | 0.9 | 0.9 |
| `WheelMode`, `WheelFactor` | `PerDetent`, 1.2 | `PerEvent`, 1.15 |
| `ButtonZoomFactor` | 1.2 | 1.2 |
| `PanButtons` | Left, Middle | Any |
| `DragThreshold` | 3 DIPs | 3 DIPs |
| `KeyboardPanSpeed`, `KeyboardPanInterval` | 360 DIP/s, 16 ms | 22 / 0.033 DIP/s, 33 ms |
| `Background`, `BackgroundColor` | `Checkerboard` | `Solid`, (20, 20, 25) |
| `SelectionColor`, `SelectionStroke` | (255, 203, 77), 2 | (0, 200, 255), 4 |
| `SelectionUnderlayColor`, `SelectionUnderlayStroke` | black, 4 | black, 0 |
| `SelectionFallbackRadius`, `HoverFallbackRadius` | 14, 12 | 14, 12 |
| `HoverColor`, `HoverStroke` | yellow, 3 | yellow, 3 |
| `MarkerLabelColor` | white | white (the World tab tints it to its height-map scheme) |
| `QueryOnHover`, `ShowLegendOverlay` | false, false | true, true |
| `HitTolerance` | 6 DIPs | 6 DIPs |

`ResolveWheelFactor` and `ClampScale` are the shared conversions. The World tab's
canvas clear color is (20, 20, 25); its (8, 8, 10) is a fill of existing cells when no
background layer is drawn, which an adapter supplies as a shape or raster layer.

### Inspection

`MapMarkerInspectionProvider` returns `MapMarkerHitTest`'s ranked hits mapped through the
element bridge (one result per occurrence, at most 64), then, only when no marker
result remains, the grid cell under the point as an `InspectionHitKind.MapCell` result
(appended; existing values are unchanged). The control's click and hover contexts carry
`Scale`, `VisibleCategories` and `IncludeDisabled`, so legend toggles and the disabled
filter apply to hits exactly as to drawing; AWE providers ignore them.

### Drawing

`MapMarkerDrawPlan.Build` applies the hit test's own rules: layer visible, not
superseded, scale strictly above `MinimumScale`; category visible; disabled only when
shown. Footprints replace dots strictly above `FootprintMinimumScale`, exactly when the
hit test switches to footprints. Markers are culled outside the viewport widened by
`max(hitRadius, iconHeight * 2) / scale` (and the footprint radius when drawn), edges
included; labels need a non-empty label, a scale strictly above `LabelMinimumScale` and
at most `MaximumLabels` per layer and frame. `MapMarkerDrawItem` carries the resolved
metrics, so drawing and hit testing never diverge.

`NativeMapRenderer` draws, per layer, placed rasters, shapes, then markers with their
labels; superseded layers are skipped for all content. The cell grid follows the last
layer of an exclusive group (the background), or the leading layers without markers;
selection then hover outlines come last. Markers without art are dots of the category
color at alpha 200 with a white outline; drawn footprints are one-DIP rotated outlines
(reddish when `ApproximateFootprint`) with a six-DIP center dot; labels are Segoe UI 10
in dark pills. Outlines follow the footprint, else a circle on footprint layers, else the
hit square. The grid is one cached path, white at alpha 40, labels "column,row" in
Consolas 10 above the grid's label scale. Text layouts and grid geometry are cached
with the renderer, which retires with the document, device or canvas.

### Control members (all additive)

`ViewOptions`, `Document`, `DocumentChanged`, `VisibleLayers`, `SetLayerVisibility`
(an exclusive group behaves as a radio group), `VisibleCategories`,
`SetCategoryVisibility`, `IncludeDisabled`, `ShowGrid`, `VisibilityChanged`,
`SelectedTarget`, `SelectionChanged` (target, click evidence, `MapSelectionOrigin`),
`Select` (rejected from inside a `SelectionChanged` handler), `HoverChanged`,
`SetHoverDescriber`, `FrameArea`, `TrySetView`, `ViewChanged` and `ResetView`. With
`QueryOnHover`, pointer movement runs the click query without changing the selection,
redraws only when the hovered occurrence changes, shows the hand cursor over anything a
click would select, and prefixes the status line with the hover text. The Layers flyout
offers exclusive layers as radio buttons above the existing checklist.

`MapLegendPanel` (bottom-left overlay when `ShowLegendOverlay`, or hosted anywhere) and
`MapLayerSettingsPanel` (layers, background group, cell grid, optional category
checkboxes such as "Map markers", "Initially disabled") bind to one map and follow its
`VisibilityChanged`, so legend, settings and canvas stay in sync.

### Differences and remaining gaps

- Kept from S1: exclusive thresholds, inclusive radii, up to 64 ranked hits.
- Grid labels are drawn for every visible cell (the World tab labels only existing
  cells), only on cells at least 24 DIPs wide, at most 1,024 per frame, inset by
  50/4,096 of the cell. Lines are capped at 401 per axis around the view center where
  the World tab clamps cells to -200..200.
- Until S3.8, every materialized marker uses the map-marker dot look; the World tab's
  object dots (opaque, no outline), small-footprint and missing-footprint circles, and
  actor dots arrive with marker sources. S1's mapping table lists "Diameter 4" for
  placed objects and "Diameter 5" for actors; those are the World tab's radii, so S3.8
  should use `Diameter` 8 and 10 (hit radii are unaffected).
- Glyph and icon art (S3.9), right and middle click inspection with `PanButtons.Any`,
  unnormalized diagonal keyboard panning and the R-key text-entry guard (S3.6), tile
  streaming (S3.7) and view rasters (S3.11) are later slices.
