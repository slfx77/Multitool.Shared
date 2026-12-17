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
  of +Y-north worlds, label threshold, optional cell bounds of a finite world);
  `MapGridCell` names a cell.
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
  and terrain keys to `ModelDocument` and sprite keys to `DecodedImage`); a `Collision`
  that is also an `ICameraWalkerCollisionProvider` receives each walker's own state,
  facing and step time (`camera-navigation.md`).
- `MotionOptions` (`CameraMotionOptions` in the document's own units) and `WalkBody`
  (`SceneWalkBody`, October 10, 2026): a game's own eye height, speeds and gravity, and
  the body a view's geometry collision walks with when the document supplies no
  `Collision`. The two must stand the eye at the same height; `ResolveWalkBody` returns the
  document's body, else the one derived from the motion options (the eye height, a step of
  35% of it, a 24-unit radius and a 0.05-unit contact retreat scaled by the options' unit
  scale, the ceiling headroom above the eye).
- `GroundCollision` (`WorldSceneGroundCollision`, October 10, 2026): a ground-only source,
  such as a terrain the game walks as a floor and never as a wall, with the identity of the
  source layer set that names the nodes it covers (BMT's classic readers put their terrain in
  `scene.terrain`). A document declares it or `Collision`, not both (either initializer order
  is refused), and `CanWalk` admits it. A view composes it with collision over the rest of
  its shown geometry instead of taking it alone (see the default presenter below). Coverage
  is by layer-set membership, not by instance, because a classic world places its whole map
  as one model whose terrain shares the instance with the meshes on it;
  `FindCoveredNodes` maps the set's members (and every node under them) onto a composition's
  nodes.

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
per world. Walk uses `Collision` through the existing `CameraMotion`, which threads a
walker provider's per-walker state, or a document's `GroundCollision` composed with the
renderer's own geometry collision through `CompositeCameraCollisionProvider`.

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
Consolas 10 above the grid's label scale; which lines and labels are drawn is
`MapGridDrawPlan`'s (see "Cell grid draw plan and cell bounds"). Text layouts, grid
geometry and shape path geometry are cached with the renderer, which retires with the
document, device or canvas.

Shapes draw in document order through `MapShapeGeometryCache` (internal).
`MapShapeBatchPlan` (internal, plain values) splits each layer's shape list once into
contiguous runs in paint order: consecutive stroke-only polylines and polygons of one
opaque stroke color and one width (compared as the drawn bytes) merge, up to 16,384
segments a run; consecutive translucent stroke-only ones keep one draw each; filled
shapes, rectangles, ellipses and any shape over 16,384 segments keep the per-frame path,
one path built per shape and frame as before; a shape that paints nothing never splits a
run. Shapes of one style with another style between them never merge, so the paint order
is unchanged. Each merged run, and each translucent shape, is built once as one Direct2D
path geometry in DIPs around the center of its points and drawn every frame by the
per-frame path's own stroke call under a translation there: a frame builds no path (the
per-frame path's cost was building one per shape, about 5,600 native calls a frame on the
worst Arena level), stroke widths stay screen-fixed because every scale and DPI gets its
own geometry, and Direct2D antialiases the stroke exactly as before. A realized stroke
(`CanvasCachedGeometry`) is not used: it antialiases differently, and the probe measured
15.6 to 22.9% of the thin-wall pixels more than 16 of 255 away from the per-shape drawing.
The geometry waits until a layer is drawn twice in a row at one scale, DPI and device (a
wheel zoom keeps the per-frame path until it stops), the old key's geometry is released
when a new key settles, and a batch keeps the per-frame path when its outline would reach
more than 32,768 device pixels from its origin (single precision keeps 1/512 of a pixel
there; zoomed in that far, culling leaves few shapes), beyond 131,072 segments or 8,192
geometries per renderer, or under a session transform. Culling is per batch by its
points' extent, padded as a single shape's is. A merged run strokes its shapes as one
geometry, so an edge pixel where two of its shapes overlap takes the union of their
coverage instead of compounding it; translucent strokes keep separate draws, so their
overlaps blend twice exactly as before. The world viewer probe times the drawing through
the renderer itself and compares its pixels at 96 and 144 DPI with the earlier per-shape
drawing: the renderer's first frame at a scale (per-frame path) must equal it exactly, and
the cached frame must stay within 72 of 255 on every channel with at most 5% of drawn
pixels more than 16 off, a rule that rejects the same drawing moved one device pixel.
Measured on an NVIDIA GeForce RTX 4080 at 1920 x 1080 fit on October 15, 2026, the two
Arena thin-wall lists (40852494.MIF, 1,479 shapes of 5,619 segments; the wilderness window
1:23 29,35, 1,684 shapes of 6,538 segments) add 1.82 ms and 2.97 ms a frame through the
cache, against 15.52 ms and 21.83 ms for the per-shape drawing in the same runs and a
budget of 8 ms; the cached frame matched the per-shape drawing exactly at 96 DPI on both
lists and at 144 DPI on the wilderness list (40852494.MIF at 144 DPI: at most 13 of 255,
no pixel more than 16 off), and a live pan at fit ran at 119.5 fps on both.

Placed rasters follow one sampling rule, `MapRasterSampling.Choose` (Core, pure). The
shrink factor is the raster's denser axis in pixels per map unit over the device's pixels
per map unit (the view scale times the drawing session's DPI over 96). Enlarged or 1:1 (a
factor of at most 1 + 1e-9, because the 100% button's scale can land one step below 1), a
raster keeps hard-edged texels (NearestNeighbor), or takes Linear with Filtering on; the
checkbox governs enlargement only (its tooltip, `Map.FilteringHelp`, says so). Shrunk by
more than that and at most 2.2 (`FarShrinkThreshold`, the World tab's threshold), every
raster takes `NearShrink` whatever the checkbox. Beyond that a placed raster or a
single-tile level takes `FarShrink`, the World tab's rule for its one zoomed-out raster,
and a tile of a level of several tiles, shrunk that far only as a transient stand-in after
a zoom-out, HighQualityCubic, the World tab's per-cell rule. The two shrink modes are
measured on Direct2D by the world viewer probe: a one-texel 0/255 checkerboard drawn
shrunk 1.4x, 1.9x, 3x and 6x at 16 sub-pixel offsets with Linear, MultiSampleLinear,
Anisotropic and HighQualityCubic, every output pixel compared with the box average of its
own footprint. `NearShrink` is the first mode, cheapest first, within 24 of 255 at 1.4x and
1.9x, or the nearest when none is; `FarShrink` is the first of Anisotropic and
HighQualityCubic within 24 at 3x and 6x. Each mode's added median frame time on an 8,192 x
8,192 raster panned at 1080p must stay within 8 ms. Measured on an NVIDIA GeForce RTX 4080
on October 15, 2026 (worst pixel off, of 255):

| Mode | 1.4x | 1.9x | 3x | 6x |
|---|---|---|---|---|
| Linear | 104.08 | 127.15 | 113.33 | 127.50 |
| MultiSampleLinear | 28.92 | 29.85 | 37.67 | 31.50 |
| Anisotropic | 44.08 | 0.85 | 14.67 | 0.50 |
| HighQualityCubic | 28.92 | 0.85 | 14.67 | 0.50 |

No mode is within 24 at 1.4x, so `NearShrink` is the nearest, HighQualityCubic, 4.92 over
the bound there and well within it at 1.9x; `FarShrink` is Anisotropic. Models of the
filters had predicted MultiSampleLinear for the near range (at most 12 off at 1.4x);
Direct2D's is not that filter. One bilinear tap, the Linear the checkbox alone used to
apply, is 104 to 127 off at every factor. Anisotropic adds 0.86 ms at 3x and 2.25 ms at
6x. Each raster's whole screen rectangle is
snapped to whole device pixels edge by edge, half up (`MapRasterPlacement`, internal),
then clipped to the viewport, and the source rectangle follows the snapped rectangle's own
mapping: an edge moves by at most half a device pixel, rasters that share a map edge share
a device edge, and a pan moves the picture by whole device pixels, so no resampling
pattern crawls. `MapRaster.Alpha` declares what the bytes mean, overriding
`DecodedImage`'s straight-alpha statement: `Straight`, the default, is premultiplied and
swizzled to B8G8R8A8 on upload as before, while `Premultiplied` and `Opaque` upload as
premultiplied R8G8B8A8 straight from the producer's array (one copy when the pixel memory
is not a whole array), with no conversion on the UI thread (`MapRasterUploadPlan`,
internal).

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
- Grid labels are drawn for every visible cell inside the grid's bounds (the World tab
  labels only existing cells), only on cells at least 24 DIPs wide, at most 1,024 per
  frame by a power-of-two stride, inset by 50/4,096 of the cell. Lines are drawn all or
  nothing: none below 4 DIPs a cell or when an axis could need over 401 lines, where the
  World tab clamps cells to -200..200. Both decisions follow the zoom, never the pan.
- Until S3.8, every materialized marker uses the map-marker dot look; the World tab's
  object dots (opaque, no outline), small-footprint and missing-footprint circles, and
  actor dots arrive with marker sources. S1's mapping table lists "Diameter 4" for
  placed objects and "Diameter 5" for actors; those are the World tab's radii, so S3.8
  should use `Diameter` 8 and 10 (hit radii are unaffected).
- Glyph and icon art (S3.9), right and middle click inspection with `PanButtons.Any`,
  unnormalized diagonal keyboard panning and the R-key text-entry guard (S3.6), the rest of
  tile streaming (S3.7b: directional preload, zoom settle, cache shrink hold, layer opacity,
  tile outsets and pooled tile buffers; S3.7a is below) and view rasters (S3.11) are later
  slices.

## S3.7a tile streaming core

October 15, 2026, under Bethesda's claim S0b (the world-viewer plan's S3.7a, cut down as the
textured 2D maps design proposes), on canonical `3b77b9f8` with S0a and S0c merged, revised
after review on October 16. `MapLayer.TileSource` was a contract nothing drew;
`MapPreviewControl` now streams it. A layer without a tile source draws exactly as before.

Measured: <to fill: build, tests, probe>

### Planning (`Core/Maps/MapTileStreamPlanner`, `MapTileCachePolicy`)

Each frame, for each visible tiled layer that no visible layer supersedes, the level is the
source's own `SelectLevel` at the device density, the view scale times the drawing session's
DPI over 96. The visible tiles are those whose interior overlaps the viewport's (a tile that
only touches an edge is not visible), plus a one-tile margin ring, both clamped to the level's
range. The pinned tile is requested first, then the visible tiles, then the ring, each nearest
the view center first, ties by row and then column. The pinned level is the finest level of
one tile whose tile holds at most 1 MiB; it is loaded first and never evicted, the stand-in of
last resort (the 4 pixels a voxel level of a 128 x 128 Arena level).

Each visible tiled layer caches GPU bitmaps of one source generation, least recently used
first out, under a byte cap of its own: a byte cap per visible tiled layer, not one cap for
the map. No designed consumer draws two tiled layers at once (alternative backgrounds form an
exclusive group, and a layer that is not drawn keeps only its pin), and one cap shared by two
4K layers would let each evict the tiles the other needs every frame; two tiled layers drawn
at once can therefore hold up to twice 256 MiB. The cap is one and a half times what the
viewport could need at 2x shrink (visible tiles plus the margin at the worst alignment), at
least 32 MiB and at most 256 MiB. It depends on the viewport's device pixels and the source's
tile sizes, never on the zoom: 132 MiB at 1920 x 1080 (54 visible tiles of 512 pixels, 88
with the margin), 256 MiB at 3840 x 2160 (324 clamped). A zoom-out therefore keeps the
previous level's on-screen tiles as stand-ins (54 + 20 = 74 MiB at 1080p), which a cap sized
for the new level alone (63 MiB) would evict; the plan's earlier max(256 tiles, 3 x visible)
clamped to 384 MiB would have allowed 264 MiB at 1080p. A generation change discards every
tile of the old one, the pin included.

When the visible tiles and the margin exceed the budget (the cap less the pinned bytes) the
margin is dropped; when the visible tiles alone do, the next coarser level is drawn
(`MapTileCachePolicy.ChooseLevel`). Both decisions count the tiles an area of the viewport's
size overlaps at the worst alignment (`MapTileCachePolicy.GetMaximumTileCount`: per axis
ceil(extent in tiles) + 1, plus two for the margin's ring, at most the level's tiles on that
axis), never the viewport's own range, which gains or loses a row or a column as the view
pans across tile edges. At 5120 x 2880 and 1.99x shrink that range holds 240, 252, 260 or 273
tiles of 1 MiB around a 255 MiB budget, so deciding from it would switch levels back and
forth while panning; counted at the worst alignment it is 273 wherever the view lies, and
the next coarser level is drawn throughout. The tiles requested remain the viewport's own.

### Drawing

A layer's tiles are drawn before its placed rasters, at each tile's own bounds from its level
(the raster's bounds are not consulted), snapped to whole device pixels by the rule placed
rasters follow and sampled by `MapRasterSampling.Choose` with the kind `Tile`, or
`SingleTile` for a level of one tile. A visible tile that is not cached draws its stand-in:
the nearest level by density rank whose cached tiles cover the tile's visible part, searched
in the direction of the last level change first (finer after a zoom-out, coarser after a
zoom-in and before any change), clipped to the missing tile's snapped rectangle so it never
paints over a neighbor. A tile the source returned as null is cached as empty and draws
nothing. Seams: destinations are snapped, so neighbors meet; a tile drawn with a smoothing
mode does not blend across its edge, so a pattern continuing across a tile edge can show a
seam about one device pixel wide until S3.7b's tile outset.

### Loading and uploads (`WinUI/Maps/MapTileStreamer`, internal)

At most max(1, processors - 2) loads run at once on thread-pool workers, counted across the
whole streamer: a canceled load (a hidden layer's, or one a reset retired) holds its worker
until it ends, so a reset never starts a full set of new loads beside the canceled ones.
Requests are deduplicated, and a load whose tile leaves the planned set is canceled. A worker
premultiplies a `Straight` tile itself (`PixelBuffers.PremultiplyRgba` into a new array,
uploaded as B8G8R8A8); `Premultiplied` and `Opaque` tiles keep S0a's direct upload. The UI
thread never converts a tile. A load that throws, other than through its own cancellation,
leaves its tile empty or on its stand-in, is counted, and is not retried until the source's
generation changes; an `ObjectDisposedException`, or a cancellation the request did not ask
for, is a failure. A failure never reaches the control's error state. Loaded tiles queue on
the UI thread, where a 33 ms `DispatcherQueue` timer uploads at most 48 tiles or 24 MiB a tick
(at least one tile, so a larger tile uploads alone) and asks for one redraw; the timer starts
with the first queued tile and stops whenever the queue empties. The CPU tile is released
after its upload. An upload that fails because the device was lost is not a failure: it calls
`CanvasDevice.RaiseDeviceLost`, Win2D's pattern for resources created outside the control's
events, so the control replaces its device and the streamer is reset.

A layer not drawn in a frame, hidden or superseded, cancels its loads, drops its queued tiles
and keeps only its pin. `SetPresentationActive(false)`, which the world viewer host calls for
its 3D view and when its pane is hidden, does the same for every layer and stops the timer:
about 1 MiB a tiled layer stays on the GPU and nothing arrives afterwards. Reactivation
streams again from the next frame. `SetDocument`, `Clear`, an unmount, a new device and a
draw error reset the streamer, pins included, as they reset the renderer. A DPI change
replaces the renderer but keeps the streamer: the device is the same, so its cached tiles
stay valid and its failed tiles are not retried.

### Build status (`Core/Maps/IMapTileSourceStatus`, `MapTileSourceState`)

A tile source may also implement `IMapTileSourceStatus`: `State` (`Ready`, `Building`,
`Failed`), `Message` and `StatusChanged`, raised on any thread with the source itself as the
sender (the `EventHandler` convention: the control finds the source by the sender and ignores
an event from any other sender) and marshaled by the control, which then redraws. While a
visible tiled layer is not ready, the status line starts with "label: building" or "label:
failed: reason" (keys `Map.TileLayerBuilding` and `Map.TileLayerFailed`, composed by
`MapTileStatusText`), one part per layer in document order, so an empty layer always says why.

### Internal surface and tests

`MapTileStreamingOptions` (workers, margin, upload budget, cache bounds) and
`MapTileStreamDiagnostics` (loads, loads in flight across the streamer, which a reset does
not zero, cancels, failures, ticks and the largest tick, conversions on workers and on the UI
thread, cached, pinned and cap bytes, stand-in draws by level distance, the timer, generation
2 collections since the reset) are internal; the control exposes them as `TileStreaming` and
`TileDiagnostics`, and the ControlGallery reads them through one `InternalsVisibleTo` item,
the grant the Direct3D12 project already gives it.
`MapTileCache`, `MapTileRequestTable`, `MapTileUploadBudget` and `MapTileStatusText` take plain
values or are generic over their key and handle, so WinUI.Tests links them with
`Core/Maps/MapTileKey.cs`.

The world viewer probe's "Tile Streaming" entry streams a synthetic source (six levels over
8,192 units, a deterministic pattern per tile, 5 ms per tile, every 5th tile `Straight`, every
17th tile faulting except on the finest level, a build status starting at `Building`) and
checks the building and failed status text, the pin, a scripted zoom-out whose stand-ins come
from the finer level and not the pin, faulted tiles counted without an error, generation 2
collections during a 10 s pan (pooled tile buffers move up from S3.7b above one a second),
ticks within 48 tiles or 24 MiB, the cache within its cap, conversions on workers only and the
timer running only while tiles are queued (over the whole entry: the probe restarts the
streamer before its zoom-out step and combines the counters read just before the restart with
the final ones: the larger of each peak and the sum of each count), and that a deactivated map keeps only its pins and streams again when
reactivated.

Deferred to S3.7b: directional preload, zoom settle, cache shrink hold, layer `Opacity` and
`TileOutset`, and a pooled tile-buffer contract (each tile is a fresh large-object array).

## S3 host and S4.1 presenter (slices S3.4, S4.1 and S3.5)

October 8, 2026, under Bethesda's claim B on canonical `401535d8` (S1 and claim A
integrated). Built and tested that day: Full-analyzer builds of Core.Tests, WinUI.Tests and the
ControlGallery with zero errors (ten introduced warnings fixed; the theme URI and the probe
route keep the warnings their existing siblings carry); Core 5,709 passed, 2 skipped and the
base's 14 Granny and scene-certificate failures, the 40 new Worlds tests included; WinUI.Tests
199 of 199. Not yet run: the `--world-viewer-probe` desktop probe, so every statement about
on-screen behavior below is the designed behavior until it runs. The slices add the
host that shows a world catalog with its 2D map and 3D scene, the shared default 3D
presenter, the Core logic both rely on, and a ControlGallery probe.

### Host (`WinUI/Worlds/WorldViewerHost`)

- Three columns: the catalog (300 DIPs, at least 200, hidden by `ShowCatalogPane`), the
  viewer (at least 400) and the side panel (520, at least 380), with the shared column
  splitters and `PanelWidthClamp` between them. The side panel is a `SelectorBar` with
  Settings, Inspection and Export; each tab keeps its content instances, so switching the
  view swaps content without rebuilding it.
- `SetSourceAsync` loads the catalog of an `IWorldDocumentSource` and opens its first entry
  that offers a view. `SelectEntryAsync` cancels the previous entry's loads, loads the map
  first and the scene only when the 3D view is first shown, and keeps both while the entry
  stays open. Adapters are called on the thread pool. Every result is checked against the
  request and the source's current generation (`Core/Worlds/WorldViewerSession`); when the
  source's generation changes under an open entry, the catalog reloads once.
- The catalog pane (`WorldCatalogPane`) is a lazily populated `TreeView` of groups, entries
  and child entries in catalog order, labeled "Label (Detail), N", with entries that offer
  no view marked "no map linked" and refused when activated. Search is debounced by 200 ms
  and runs through `Core/Worlds/WorldCatalogFilter`: every term must occur, ignoring case
  (ordinal, invariant), in the label or the detail; matches keep their group path and parent
  entries; up to 500 matches are expanded. A search lists the rows whose own name matches
  first, then those that match only through their detail (`Core/Worlds/WorldCatalogSearchOrder`):
  exact name, name prefix, every term in the name, detail; at every level of the tree a group
  or parent entry takes the best rank below it, the thumbnail list (`GetAllVisibleEntries`)
  follows the same order, and catalog order stands within each rank (November 24: Arena's
  "Random dungeon 1 of 14, 2 levels" was listed below the cities whose wilderness dungeons
  matched it through their detail, "... of grid chunk ... RANDOM1.MIF chunks"). Activation
  (click or Enter) opens an entry; arrow keys only move the focus. Every status sentence
  that names an entry, and the thumbnail title, uses its row's name
  (`WorldCatalogFilter.GetEntryName`: label, else identity; never its source detail or count),
  as in "Loading Daggerfall City". A refused entry's sentence adds the reason when the entry
  states one (`WorldCatalogFilter.GetNoViewsMessage`: `World.NoViewsReason` with a reason,
  `World.NoViews` without).
- The 2D/3D choice (`World.ViewMode`) appears only for entries offering both views.
  `TrySetMode` captures the place from the view still on screen (`WorldFocusTransfer`): from
  the map, the view center clamped into the entry's `DefaultFrame` (else the map bounds)
  moves the 3D eye there, keeping height, view direction and lens; from the scene, the eye's
  map position (unclamped) centers the map at its current zoom. A focus for a 3D view that
  is still preparing waits until the presenter reports ready, as `NativeSceneMapCoordinator`
  defers its focus. A map the user has not moved carries nothing into 3D. Its home center is
  the entry's authored `DefaultFrame`, otherwise the map bounds (corrected November 17,
  2026). It is independent of the intermediate whole-document fit that can precede entry
  framing during layout. With no selection and a center less than half a DIP from home on
  each axis at the current scale, the switch passes no focus and keeps the scene's start pose.
  Centered zoom and resize preserve home; deliberate pan, off-center zoom and selection
  still carry a focus. This avoids opening inside a wall when an entry frames one dungeon
  inside a larger map document. `FromMapView` uses constant time and auxiliary space, no
  I/O or event-history state, and allocates a transfer only when a place is carried. Missing
  ground does not reject a deliberate transfer: collision providers may report unknown or
  absent ground, including valid free-camera positions.
- Selection is by element identity in both views. A 2D selection maps through the map
  presentation's `IWorldElementTargets`; a 3D pick reports the element of the picked
  placement. `SelectElement` and `NavigateToElement` act on the view shown (the map frames
  a materialized marker the way the World tab frames a reference: four radii of half a cell,
  or the larger of three footprint extents and a quarter cell); the selection travels with a
  switch. `SelectionChanged` carries the element, the view's own `InspectionTarget`, the
  consumer's `MapInspectionDetails` and the origin; a click brings the Inspection tab
  forward.
- Panels: Settings shows `MapLayerSettingsPanel` in 2D or the presenter's camera settings in
  3D, then the consumer's content from `IWorldViewerPanelProvider`; Inspection shows the
  consumer's content for the selection, else the map's inspection card (2D) or a shared card
  fed by `WorldScenePresentation.DescribeElement` (3D); Export shows consumer content, else a
  placeholder.
- `SetSceneCover(FrameworkElement? cover)` borrows an application element over the current
  entry's scene, without changing its presenter, camera, binding or rendering activity.
  Call it on the owning UI thread with an unparented element; the same attached instance
  is a no-op, and null detaches it. Parented elements, the host and its ancestors are
  rejected before replacing the old cover. The wrapper measures as the scene alone and
  clips the cover to that rectangle, so even oversized content cannot enlarge the native
  viewport or overlap the toolbar and inspector. The application retains its element's
  alignment, visibility, hit testing and resource ownership. Installing the element leaves keyboard focus in place.
  A visual-only cover can opt out of hit testing. Without a registered cover mode the cover
  is visible while this host is active and the scene is shown. It
  stays attached across same-entry 2D/3D and inspector/settings changes, and is detached
  when the entry/source retires. Install the next entry's cover from `EntryChanged`.
  Disposal detaches it synchronously before asynchronous retirement, including a failed
  retirement that must be retried. Native rendering and programmatic camera updates
  continue underneath; native captures and exports contain the underlying scene, not
  the XAML cover. Applications need not inspect or modify the presenter's private root.
- To offer the cover as a selectable view, register a `WorldSceneCoverMode` with
  `SetSceneCoverMode`. The selector reads the application's localized caption when refreshed. An
  offered entry gains `World.ViewMode.Cover` and, when split is offered and supported, `World.ViewMode.SplitCover`
  (“2D + {caption}”). Other entries keep the ordinary choices. The optional `canChoose` veto runs only
  when committing a cover choice, including a programmatic `TrySetSceneCover(split)`. A refusal
  restores the selected item and preserves the view, focus and events.
- With a mode registered, the cover shows when `IsSceneCoverShown` is set and the scene is visible.
  A cover choice sets the flag before `ModeChanged`. Selecting ordinary 2D, 3D or 2D + 3D clears it.
  The public `TrySetMode` clears it and `TrySetSplitView` preserves it. Opening an offered entry in
  3D retains a cover choice. Opening it in 2D or opening an entry without the offer clears the choice.
  An `EntryChanged` handler sees the new entry, its opening mode and the resulting cover flag.
- `CoverModeChanged` reports the settled change once, after focus is applied or abandoned. With no
  pending transfer the event can run during the request. A failed load, presenter fault or refused camera
  also settles the choice. Changes superseded during a pending transfer coalesce. A committed cover choice
  moves keyboard focus into the cover. Leaving it returns focus to the scene viewport when it is shown.
  The underlying scene continues rendering and can receive the transferred camera.
- The host is `IAsyncDisposable`: it owns the presenters its factory returns and awaits
  their native retirement.
- Scene warnings (October 19, 2026, an owner request: "way too much verbose information at the
  top of the renderer"): the 3D view's status line (`World.Status`) shows the presenter's first
  `WorldSceneNoteKind.Warning` note (`IWorldScenePresenter.Notes`, a default member that is empty
  for a presenter that publishes none), such as "1 of 10 placed models could not be loaded.",
  while no other 3D status owns the line: a load failure or a panel's error keeps the line, and
  the warning returns once the line is free. Information notes are never shown. The line is the
  existing one-row trimmed status with the full text as its tooltip, so nothing covers the scene.

### Default 3D presenter (`WinUI.Direct3D12/Worlds/NativeWorldScenePresenter`)

- `Core/Worlds/WorldSceneCompositionPlan` keeps the placed instances that are not disabled,
  helpers or level-of-detail stand-ins (each optional), in document order, and lists each
  model key once. Scenes over 4,096 placements, scenes that only stream cells and scenes
  with nothing to show are refused with a visible message; billboards, lights, water and
  streamed cells beside placed instances are noted, not drawn.
- Notes (October 19, 2026, the same request): the presenter no longer draws its notes over the
  3D view (the `WorldScene.Note` text is gone). It publishes them as `Notes`, a new
  `Core/Worlds/WorldSceneNote` list whenever they change and empty after a clear, each with its
  resource key, arguments and kind (`WorldSceneNote.KindOf`): Warning for models that could not
  be loaded, shared identities and a failed click (`WorldScene.MissingModels`,
  `WorldScene.Duplicates`, `WorldScene.Failed`), Information for lowered layer sets and source
  forms and the kinds the default view skips (`WorldScene.LayersLowered`,
  `WorldScene.SourcesLowered`, `WorldScene.Skipped`); any other key is a Warning, so a note added
  later stays visible until it is classified. A failed click now raises `StateChanged`.
  `WorldViewerHost` shows the first warning in its status line; a consumer that places the
  presenter's view itself (NMT's level preview) shows no note unless it reads `Notes`.
- Each key loads once through the scene's `IWorldSceneContentProvider`; `ModelSceneComposer`
  composes the placements into one `ModelDocument` sharing every model's geometry (D2). The
  composed scene opens in `NativeSceneView` through its public members, with
  `NativeSceneCameraInput` and `NativeSceneCameraControls` (no Scenes file is changed).
- Source layer sets (`SceneLayerSet`) are lowered before composition, once per distinct model,
  with an explicit world policy (`Core/Worlds/WorldSceneLayerLowering`, October 9, 2026): a
  world view draws every member of every set, default-on and default-off alike (a classic
  reader's default-off `scene.terrain` set holds the ground), and resolves an exclusive group to
  its default-on alternative; a group with several default-on alternatives draws them all and a
  group with none draws none, both recorded. A hidden alternative and every node under it keep
  their node indices, names, transform forms and children, are made invisible
  (`SceneNode.Visible`) and lose their geometry (mesh, skin, morph weights, rigid binding), so
  every placement's node range is unchanged and the picker's domain is exactly what is drawn; a
  drawn member keeps its source node. The geometry is removed rather than left to rest
  visibility so the picker's domain is exactly what is drawn; until canonical `2a90497a` the
  native renderer also drew a statically hidden node of a document without a view-dependent
  effect (`SceneRenderer`; the world-viewer probe's `hidden-alternative-is-not-drawn` pixel check
  caught it), and it honors authored rest visibility since then. The lowered document declares no set, which is what
  the native scene stack admits (it draws no layer set and refuses a document that declares one
  with "Source layer sets require explicit model-writer lowering before legacy scene
  interpretation"). The presenter records the lowering per model in `LayerLowerings` (set ids,
  labels, member counts, default states, exclusive groups and each decision) and notes "N source
  layer sets were lowered" in `Notes`. This is interim: the GLB writers keep their own
  `ModelLayerSelection` policy (the defaults, or one scene per alternative, which no world view
  wants), and the world policy goes with this presenter when the consumer's renderer replaces it
  (S4.3). No Scenes file or validation changed. A viewer may also turn sets off by identity
  (follow-up, October 9, 2026, the overload taking hidden set ids): such a set is hidden like a
  non-default alternative, whatever the policy would decide, recorded as `IsViewerHidden` and
  counted in `ViewerHiddenSetCount`; turning off a group's default-on alternative leaves that
  group with nothing drawn. The presenter's settings panel lists one switch per set without
  alternatives under Layers (a classic dungeon's ceilings, for example), labeled as declared,
  unless the shown scene's models declare no member for it (October 10, 2026: BMT's Battlespire
  level and Daggerfall block readers keep their ceilings in the meshes and declare an empty
  `scene.ceilings`, whose switch would change nothing; the world viewer probe's layered model
  carries such a set and requires it unlisted),
  and `HiddenLayerSets` holds the sets turned off; `NativeWorldScenePresenterOptions.HiddenLayerSets`
  sets the initial choice. The layer note counts the sets turned off separately.
- Faithful texture filtering (follow-up, October 9, 2026, an owner request): the classic
  software renderers drew textures unfiltered, so the settings panel offers a switch that
  presents texture magnification point sampled (`Core/Worlds/WorldSceneTextureFiltering`:
  every sampler's minification and magnification become Nearest, which the native renderer maps
  to point sampling at mip level 0 with the Declared preparation policy; the separate distant
  filtering policy can filter minification while keeping point magnification. Wraps, sampler order
  and bindings are kept). It runs per model
  after the layer lowering and before the source lowering, so samplers that become equal merge.
  Draw distance and lighting are not touched. `PointSampledTextures` reports it and
  `NativeWorldScenePresenterOptions.PointSampledTextures` sets the initial choice.
- Distant texture filtering (D1 candidate, October 16, 2026) is a separate, default-on switch
  (`WorldScene.DistantFiltering`, `FilterDistantTextures`, `SetFilterDistantTexturesAsync`). It
  explicitly selects the native trilinear display policy while the generic preparation default
  remains Declared. It does not modify the composed document's samplers or exports. Once the current
  scene has presented, a completed report with budget, precision or sampler fallback adds the concise
  `WorldScene.DistantFilteringStatus` Warning to `Notes`; it is never drawn over the scene. Changes
  to this note raise `StateChanged`, so the host refreshes its warning status. Detailed counts stay
  in `NativeSceneViewSnapshot.DisplayFiltering`; preparation alone does not claim a shown result.
  Disabling the switch restores
  declared preparation and a null snapshot report. Point magnification remains independently
  controlled. The common texture component has portable and windowless native qualification;
  presenter/host interaction and consumer acceptance remain open. Anisotropy is deferred.
- A display change (a layer switch, either filtering switch, or `SetLayerSetVisibleAsync`,
  `SetPointSampledTexturesAsync` and `SetFilterDistantTexturesAsync`) recomposes the shown scene from the models already loaded for
  it (nothing is loaded again), presents it, and then restores the camera, its mode and the
  selection. The display settings are disabled while a scene is preparing and stay with the
  presenter for later scenes.
- Presentation lifetime (D1 successor): the presenter uses one retained latest-operation owner
  for the complete presentation and clear, including source reads, layout and native adoption.
  A replacement cancels prior work and waits for its drain before another composer starts. A source
  provider that ignores cancellation is awaited, never abandoned. Requested scene identity stays
  separate from the previously shown scene so reentrant display settings cannot restore the wrong
  source. Clear and Dispose wait for owned work before returning retirement success; shutdown
  callback failures remain reported on retry. The public API is serialized even while its ordinary
  UI toggles are disabled during preparation.
- Source geometry forms and extras are lowered next, once per distinct model and after its layer
  sets (`Core/Worlds/WorldSceneSourceLowering`, October 9, 2026), because the native scene stack's
  pose admission refuses them ("Source geometry requires explicit lowering before legacy scene
  validation or pose evaluation", then "Vertex normals must be unit length within 0.0001
  squared-length tolerance"). Measured through BMT's headless capture of this composition, every
  classic world failed there once its layer sets were lowered: Arena and Shadowkey for Flat
  normal provenance alone, the XnGine readers (Daggerfall, Battlespire, Redguard) also for face
  lists, point indices, the `xngine.uv16` face-corner and `xngine.plane` face streams and
  quantized authored normals (squared length 0.988 to 1.0064, none zero). Per primitive the
  lowering drops normal provenance (it restates `NormalMode`, which stays), the face list and the
  point indices (the reader's triangulation, which stays, is what is drawn) and every attribute
  stream when none is the primary color, and rescales each vertex normal outside the admission's
  tolerance to unit length on a `NormalMode.Vertex` primitive (shading uses the direction, which
  the rescale keeps; a retained Granny 2 four-weight skin keeps its normals, as the admission
  does). Per document it drops the source's extras, which a world view never reads and which, for
  a model that is itself a composition, carry that composition's metadata into the world's: the
  Daggerfall city exterior (45 blocks, 2,012,512 characters) and Redguard ISLAND (1,486,934)
  exceeded `ModelCompositionMetadata`'s one Mi source-character budget. It refuses, naming the
  model, mesh and primitive, what it cannot lower exactly: a primary color stream, a non-render
  purpose, a zero vertex normal, and a rescale with morph targets or tangents. The presenter
  records each lowered model in `SourceLowerings` and notes "Source forms were lowered to what is
  drawn" in `Notes`. Nothing drawn changes, and no Scenes file or validation changed; like the
  layer policy, it goes with this presenter when the consumer's renderer replaces it.
- Source images are lowered in the same pass (follow-up, October 9, 2026), because the native
  texture preparation copies only legacy PNG content (`SceneTexturePixels` -> `SceneImage.CopyContent`:
  "Source images require explicit lowering before copying legacy PNG content"), the next refusal
  every classic world met once its geometry was lowered. Every classic image is a native original
  (IMG, SET, TEXTURE.nnn, BSI, Shadowkey skin and ZTX textures) with a standard PNG payload or a
  `bmt.xngine.frame0` derivation carrying a PNG, no display transforms, alpha Opaque, Straight or
  Coverage. Each becomes a legacy PNG image of exactly the bytes the GLB writer copies for it,
  selected in the writer's order (`ModelGltfImages`: a derived image's payload; else the original,
  replaced by a PNG or DDS standard payload when the original is not PNG, then by a derivation's
  payload when the choice is still no PNG, DDS or TGA container). A selected DDS or TGA payload
  (which the writer converts), display transforms and premultiplied or auxiliary alpha are refused
  by name. The image's name and extras are kept; its palette reference is not carried.
- Equal-valued samplers are merged in the same pass (follow-up, October 9, 2026), because the
  native texture owner keeps equal-valued samplers distinct by index (pinned by the pipeline
  probe) and charges each distinct eleven-role sampler layout its own descriptor table, past
  `SceneTextureResources`' 2,048-descriptor cap: "The scene exceeds the shader-visible texture
  or sampler descriptor cap." A classic scene reader composes its sub-models, so each keeps its
  own copy of one sampler value; measured over BMT's composed worlds, every sampler in every
  world has the same value, and the charge (referenced indices + 1 + 11 per distinct layout) was
  2,136 for Daggerfall's Privateer's Hold (177 samplers), 3,864 for Battlespire L1 (321), 5,760
  for Redguard ISLAND (479) and 11,508 for the Daggerfall city (958 over 45 models). Per model,
  each sampler merges into the first of its value and every material and source-layer binding is
  remapped (`MergedSamplerCount`); a `SceneSampler` is only its wrap and filter values, so what
  is drawn is unchanged, and distinct values stay in their first order. Afterwards every one of
  those worlds charges 24 sampler descriptors, the city about 550 (one sampler per model). The
  renderer's exact-identity rule is unchanged: it holds for the lowered document.
- Source node roles are lowered in the same pass (follow-up, October 14, 2026), because the pose
  admission refuses any role other than Transform ("Node N requires explicit source-role or
  billboard lowering before legacy interpretation") even when the node's layer set is hidden.
  Found by BMT's evidence run: every Brotherhood of Steel level failed in the world view, PS2 and
  Xbox alike, because its scene reader keeps the level's placements as `Marker` nodes for the GLB
  and Blender writers. Each such node is restated as Transform by the GLB writer's draw rule: a
  `Joint` keeps its own mesh; a helper, marker, collision or no-draw node loses its own mesh with
  its skin, morph weights and rigid binding, and keeps its transform form, visibility, children,
  presentation and billboard (`LoweredRoleNodeCount`). An undefined role is left for the
  admission to name. The world view draws what a GLB export draws: the writer draws none of those
  meshes either.
- The last refusal after these lowerings was the geometry budget (measured October 9, 2026):
  the Daggerfall city and Redguard ISLAND exceeded `SceneGeometryBuffers`' allocation budget
  ("The complete scene buffer graph exceeds its native allocation budget"), because every pose
  instance owned two committed upload buffers and every distinct primitive an index buffer,
  each rounded to the adapter's 64 KiB placement granularity: the city's 6,251 instances were
  charged 993 MiB for 64 MiB of bytes, ISLAND's 6,138 were charged 958 MiB for 175, against the
  presenter's 256 MiB. The renderer now packs those ranges into 64 MiB upload pages
  (`SceneUploadPacking`, merged October 10, 2026; see `native-scene-buffers.md`), which
  charges a scene about its bytes, and the world lowering still merges no placements. Measured
  October 10, 2026 against canonical main `a30a851f`: both worlds render, the city (64 RMB block
  placements of 45 distinct blocks) and ISLAND each captured completed at 1920x1080 under the
  same 256 MiB geometry budget by BMT's headless `render classic-world`, which composes and
  frames a world exactly as this presenter does.
- `Core/Worlds/WorldSceneCameraPlan`: units with provenance scale the World tab's camera
  constants to their physical size (exactly the Bethesda values for Bethesda units, a 1.6 m
  eye for meters); unknown units scale with the scene. The start camera is the document's
  `StartPose` (kept 0.005 rad off the poles), else a view of the whole scene from 35 degrees
  above its south side. The lens is 60 degrees with a near plane of 16 scaled units. The
  scene opens in Fly; walking uses the document's `Collision`, else the shown geometry with
  the body `WorldSceneDocument.ResolveWalkBody` returns (the document's `WalkBody`, else the
  derived one), which the presenter reports as `WalkBody`; the world viewer probe's keep
  supplies a body and no collision and requires the presenter to walk with it, and its
  town, which supplies collision, requires no geometry body. The ground query's 60 degree
  slope limit is not part of the body.
- Ground collision composition (October 10, 2026, plan slice B13): when the document
  declares a `GroundCollision` and no `Collision`, the presenter leaves the nodes it covers
  out of the geometry collision (`NativeSceneView.CreateGeometryCollisionProvider` with a node
  policy over the presented scene's node indices) and walks the
  `CompositeCameraCollisionProvider` of the two. The floor is the higher support of the two
  within the body's step window: the ground source counts at any height (a floor without an
  upper bound, which lifts a walker that fell below it, as Redguard's RG.EXE lifts Cyrus onto
  its terrain); the geometry counts at most the step above the feet, where its own floor probe
  starts, so its recovery ray's hit overhead (a bridge the walker passes under) is set aside
  while the ground source has ground; where the ground source has none, the geometry's answer
  is unchanged. Walls and ceilings are the geometry's alone, walked with the body, so a steep
  terrain never stops the walker while a mesh standing on it does. The presenter reports the
  composition as `WalkCollision` and the covered node count as `GroundCoveredNodeCount`; a
  document whose models declare no member of the set leaves every node to the geometry. The
  two existing modes are unchanged: no collision walks the shown geometry with the same call
  as before, and a document's `Collision` replaces geometry collision entirely. The world
  viewer probe presents the keep again with a ground source 24 units below its terrain slab
  and requires the slab out of the geometry (no geometry floor over it, the source's floor
  instead, where the keep's own geometry walk stands on the slab), the layered model's body
  cube to stay walkable (its top, within the step, wins over the source), and the cube
  standing on the slab to stop a walk.
- Selection uses the presenter's own element domain (one occurrence per selectable placement,
  `MaterializedMarkerTargets.FromElements`, full 64-bit identities, scoped to the scene
  document, the entry's source generation and the composed document). A pick maps the picked
  node to its placement (`Core/Worlds/WorldSceneCompositionMap`); a selection by identity is
  also shown as the native outline once the native picker's domain exists and matches the
  map's numbering of its occurrences.

### Probe

`--world-viewer-probe <receipt.jsonl> [--run-and-close]` in the ControlGallery drives the host
and the default presenter on a synthetic source through automation peers and public members
only, and records each check as one JSON line; see the ControlGallery README.

### Differences from the World tab

- The catalog is a searchable tree pane instead of the toolbar combo and overlay browsers;
  the toolbar layout with per-group browsers is S3.12.
- The default presenter is the shared scene renderer, not the World tab's 3D renderer: no
  sky, terrain, water, lights, cell streaming, HUD, projections or draw distance. The World
  tab's renderer plugs in later as a consumer presenter (S4.3).
- The 3D view also offers Orbit (an allowed extra) and uses the shared camera input's mouse
  mapping until S4.2; the World tab's absolute look rate, right-click Back and key commands
  are not reproduced yet.
- 3D focus capture uses the eye (the World tab's rule); the 2D center is clamped to the
  entry's `DefaultFrame` before it moves the eye, as the World tab clamps to the occupied
  cells.

### Remaining gaps

- Navigation history (S3.6), the toolbar catalog layout and child-entry browser (S3.12), 2D
  export (S3.13) and 3D export (S4.7).
- 3D: chunk streaming, billboards, lights and water in the default renderer (S4.6); the
  generic consumer viewport, HUD and settings (S4.3); projection presets (S4.4); picking
  orchestration with cycling and history (S4.5). A selection by identity shows the native
  outline only after the native picker has prepared its domain, which today happens on the
  first pick; the presenter keeps the selection either way.
- `NavigateToElement` in 2D frames materialized markers only; markers known only to an
  `IMapMarkerSource` are selected but not framed until marker sources gain a lookup.
- Repeated-click cycling and the pick-to-Inspection switch are not exercised by the probe
  (they need pointer input or the marker automation peers of S3.14).

## Contract additions for classic adapters (claim D)

October 8, 2026, under Bethesda's claim D, from the first consumer adapter (BMT's Arena world source). All three are
additive and optional; an existing caller sees no change.

- `MapGrid` takes an optional `invertColumns` (last constructor parameter) and exposes `InvertColumns`: column `c`
  spans `[Origin.X - (c + 1) * CellWidth, Origin.X - c * CellWidth]`, the column counterpart of `InvertRows`, so a source
  whose columns run toward map -X keeps its own column numbers. Arena's MIF columns run east to west (read from the
  executable), and its north-up, east-right map lays its grid with the origin on the east edge and `invertColumns`.
  `MapGridRenderer` labels such a grid with the source's numbers; cursor readouts and inspection already go through
  `TryGetCell`.
- `WorldEntry.UnavailableReason` (init-only, validated like `Detail`) says why an entry opens nothing, and
  `WorldCatalogFilter.FormatEntryLabel` shows it ("Label: reason", key `World.Catalog.EntryUnavailableReason`) in
  place of "no map linked" for an entry whose capabilities are none.
- `WorldSceneDocument.MotionOptions` (init-only) carries `CameraMotionOptions` in the document's own units, which
  `WorldSceneCameraPlan.CreateMotionOptions` returns as given instead of the defaults it derives from the units; they
  must use the document's world up. Arena sets a 60-unit eye height, read from the executable, where the derived
  default (the World tab's 112 Bethesda units scaled by meters) would stand the eye above Arena's 100-unit walls.


### S0b owned tile-buffer candidate (2026-10-16, runtime gate pending)

The preserved first native attempt failed the unchanged Gen2 pan gate: 23 collections in ten seconds, 2.30/second against <=1/second. A privately staged successor adds optional `IMapRasterTileLeaseSource` / `MapRasterTileLease` ownership while retaining existing borrowed source semantics. Source and conversion arrays share a per-streamer exact-size pool, approved to retain at most 48 MiB and 64 arrays while idle. This does not cap active memory, all streamers, process heap or GPU bytes; A3's <=128 MiB cumulative retained-growth gate remains independent.

Both source and scratch rent capabilities capture the request epoch at dispatch. Reset/disable retires capabilities, drops idle arrays and rejects old returns from retention without invalidating live producers. A separate actual-worker count W and dispatch-reservation count R preserve `0 <= W <= R <= WorkerCount` under an unchanged limit. R covers completed-but-undelivered arrivals and remains held until both ownership handoff/drop and worker final cleanup finish. UI callbacks retain identity rather than pixel owners. Table drops, cancellation, dispatch failure, uploads and retirement explicitly transfer or release owned pixels; persistent release-failure counters prevent empty queues from falsely proving settlement.

Pool allocation/reuse/traffic/release-failure counters are lifetime totals. Conversion counts retain their since-Reset meaning, with old-epoch increments excluded; retention-only deactivate/activate does not zero them. `InFlight` means R and `ActualWorkers` means W. Borrowed and external-owned logical traffic are reported separately from actual pool capacities; external allocation capacity is unknown. The upload adapter avoids the older non-whole-memory `ToArray` route, uses one exact pooled copy or conversion when required, and holds ownership until synchronous native upload completion. The destination-span conversion clears transparent dirty bytes and checks cancellation.

The same source delay, per-load pixel painting, faults, alpha declarations and ten-second native pan remain. Additional controls exercise actual-helper completion backlog, worker/CTS races, retired epochs, custom memory and release failures, then native borrowed/owned pixel parity, post-upload poison reuse and reentrant Reset/Retain/Deactivate cleanup. Native check additions do not replace any prior gate. Implementation staging, static review, compilation, CPU tests, native lifetime correctness and measured Gen2 performance are separate milestones; no native pass is asserted by this documentation. Existing A3 producers remain borrowed until their separately reviewed successor and lifecycle/memory qualification.

## Palette light streams and placement names

`WorldSceneModelComposer` restores, after the source lowering, exactly the attribute streams a material's palette light
program selects (`WorldScenePaletteLightStreams.Restore`), and names every placement root through
`WorldScenePlacementName.Format(instanceId, ordinal)`: "{InstanceId:X16}#{Ordinal}", the full occurrence identity a
palette light route maps to its placement record (one instance id can be placed more than once). A composed document
carrying restored streams needs a draw route factory. A presenter can use
`NativeWorldScenePresenterOptions.SceneDrawRouteFactory` to select a route with the current
`WorldSceneDocument` as well as the composed model. Configure one route factory per presenter.
The palette-light implementation reads the borrowed `WorldSceneDocument.PaletteLightLens` when
creating each scene's route. Offscreen captures can supply that same control explicitly.
See [palette-light-tables.md](palette-light-tables.md).

## Cell grid draw plan and cell bounds

December 1, 2026, from BMT's Daggerfall world maps: at fit the retail-sized map drew a pale 536-DIP square (the 401-line
cap kept 200 cells each side of the view center, at 1.341 DIPs a cell, so every device pixel of that block took one
line's alpha), and the 28 x 25 world of the 1996 demos drew lines and labels over its empty margins, its labels stopping
partway down where the 1,024-visit budget ran out. Both rules now live in Core, tested without a device, and the WinUI
renderer and BMT's PNG export draw only what Core decides.

- `MapGridDrawPlan.Build(grid, view, labels)` returns a `MapGridLayout` (the line range, a `MapGridLineState`, the label
  stride and the label size that fits a cell's inset) and appends `MapGridLabel`s (cell and inset top-left anchor in
  viewport DIPs) in row order.
- Lines are all or nothing. The range is the visible area plus one cell each side, clipped to the grid's bounds. None is
  drawn below `MinimumLineSpacing` (4 DIPs a cell: a one-DIP antialiased line lights up to two device pixels, so four is
  the first spacing whose unlit gap is as wide as the line) or when an axis could need more than `MaximumLinesPerAxis`
  (401) at this zoom; otherwise every unit line is drawn. The center clamp is gone: a partial grid is never drawn. On a
  view whose longer side exceeds 1,588 DIPs the cap, not the spacing, sets where lines appear: at cells of at least that
  side / 397 DIPs.
- Neither all-or-nothing decision depends on the pan (December 2, Foundation, after an independent review of the
  hand-over): where a view's edges fall inside a cell moves its padded range by one line and its visible cells by one,
  so a count of the current range switched the whole grid, or three quarters of the labels, on and off as the view
  panned by a fraction of a cell. Each axis decides with the largest count any pan gives at this zoom: a view spanning
  `s` cells (its size in DIPs over the zoom and the cell size) could need `ceil(s) + 4` lines and show `ceil(s) + 1`
  cells, or the bounds' own line and cell counts when those are smaller. The two edges are rounded separately, so where
  `s` lies a rounding step short of a whole number a frame can show one cell more; that frame's own count then decides,
  and neither limit is ever exceeded. A bounded grid therefore has one cap at one zoom: seen near its edge, it draws no
  line where its middle would need more than 401.
- Labels keep their gates (strictly above `LabelMinimumScale`, cells at least 24 DIPs, measured text inside the inset),
  but the candidates are the cells that intersect the viewport and lie inside the bounds. When the view could show more
  than `MaximumLabels` (1,024) of them at this zoom, the plan keeps the cells whose displayed column and row are
  multiples of a power of two (floor modulo): the smallest whose bound keeps every pan at this zoom within the budget,
  a bounded axis counting no more aligned numbers than its bounds hold. Labels spread over the whole view, panning
  changes the stride only in a frame whose edges round one cell wider, and zooming in only adds labels.
- `MapGrid` takes an optional `cellBounds` (last constructor parameter), a `MapGridCellRange` in the grid's own
  numbers, the numbers `TryGetCell` returns and views label, whatever the inversion; `CellBounds` and `Contains` expose
  it. `TryGetCell` and `GetCellBounds` ignore it, so chunk layouts and cell inspection are unchanged. A grid without
  bounds is unbounded, as before. The map preview's hover readout names a cell only when the grid contains it.
- BMT's Daggerfall world map bounds its map-pixel grid to the world's W x H pixels (retail and the 1995 demos
  1,000 x 500, the 1996 demos 28 x 25), so the PAK overlays' stored column at x = -1 gets no line, label or readout.
