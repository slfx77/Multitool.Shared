# Palette light programs

Classic software renderers lit an 8-bit texel by choosing a row of a light table from distance, lights and view depth,
then hazed or fogged the result in the table's own codes, and decoded it last. A palette light program declares that
pipeline on a material, so Shared's native scene draws it at display resolution through one application draw route,
`ScenePaletteLightRoute`, on the existing route contract ([native-scene-draw-routes.md](native-scene-draw-routes.md)).
Nothing else changes: `SceneRenderer`, `Scene.hlsl`, the stock pipelines and admission are untouched, and a consumer that
registers no route draws as before. A document without programs gets an empty route: its primitives draw on the stock
path, but a routed input is admitted through `SceneSampleEvaluator.CreateRetainingSourceGeometry` (source geometry and
materials retained), so it is not admitted as an input without a route would be; that memory cost is unmeasured.

These are per-point light rows: a row per pixel, vertex, face or instance. Screen-space rules (sampling every eight
pixels, per-pixel-pair fog, span rules) are not drawn; each needs its own emulated rule first.

## The pieces

| Part | Type | Where |
|---|---|---|
| Program (per material) | `ScenePaletteLightProgram` on `SceneMaterialSource.PaletteLight` | Core, kept by `WithLayers`, `MapBindings` and composition, dumped when present |
| Environment (per presentation) | `ScenePaletteLightEnvironment`: tables, palettes, light sets, scalars, up to eight states, an optional eye selector, placement records, decoded index images | Core, built off-thread by the consumer and handed to the route factory |
| Index texels | the material's base texture, an 8-bit palettized PNG decoded by `ScenePaletteIndexImage` (never through RGBA) | the PNG's palette is the default state, so the stock path and every writer draw a sensible unlit fallback |
| Reference arithmetic | `ScenePaletteLightEvaluator` | Core |
| Lowering | `ScenePaletteLightBake` | Core: unlit variant materials over derived PNGs |
| World streams | `WorldScenePaletteLightStreams.Restore` and `WorldScenePlacementName` | Core.Worlds; the world composer calls both |
| Route | `ScenePaletteLightRouteFactory`, `ScenePaletteLightRoute` | WinUI.Direct3D12, with the portable plan, arena, constants, input layouts and pipelines |

`ScenePaletteLightMaterials.Create` builds the material: unlit, base color one, one BaseColor layer equal to the base
binding, exact alpha (blending and the alpha test disabled for Opaque; the alpha test GreaterEqual 0.5 for a keyed index,
Mask), Back or None culling. It passes `NativeSceneMaterialAdmission` unchanged; the program adds no summary issue.

## The pipeline per pixel

```
t    = the base texture's index at the pixel: level 0, point, the material sampler's wrap
       (t == TransparentIndex discards, in color and inspection)
s    = the frame's state: the selector at the uncorrected eye, else the first state
B    = min(sum of (base value << shift), BaseMaximum)
L    = B, then each term in order
L    = clamp(L, Minimum, Maximum)        once, after every term, for each declared bound
row  = (L >> Shift) + Offset             arithmetic shift of the floored value
c    = row >= RawFrom or no row table ? t : RowTable[row][t >> ColumnShift]
c    = Post(c, view depth)               optional, in the table's own code domain
rgb  = Output(c)                         palette entries with state s's overrides, or a fixed decode
```

Evaluation: `Constant` (once per triangle from literals, scalars and Face inputs), `Instance` (once per drawn instance
on the CPU at the node's uncorrected origin plus a local offset, literals and scalars only), `Vertex` (at each vertex,
the clamped value interpolated with centroid sampling, `ScreenLinear` noperspective or `Perspective`, floored per
pixel) and `Pixel` (at the interpolated, perspective-correct engine position). Under Vertex evaluation every input read
before the clamp is a Vertex input, because a vertex shared by two triangles has one value; Face and PlacementFace
inputs are admitted in the offset and in posts.

Values are literals, environment scalars (resolved in the frame's state) or one input component. Inputs are raw
streams: Vertex (Int32 1 to 4 components, bound; or one Float32 x3 mesh-frame position), Face (one tuple per triangle of a
face list that is exactly the triangle list; read on the CPU, never bound, indexed by `SV_PrimitiveID`) and
PlacementFace (one tuple per triangle from the drawn instance's placement record).

## Term kinds

Shared names the arithmetic, never a game; the consumer maps each engine rule onto these and records the mapping as a
`SceneMaterialRule`.

1. `OctagonalStepRow`: per light, d = max(|dx|, |dz|) + floor(min(|dx|, |dz|) / 4) on two engine axes, h = floor(r / 2);
   skip when d > r; v = d < h ? 0 : 1 + floor((d - h) / max(1, floor(h / 13))); skip when v >= T; a light on the face's
   inner side (side 0: L.second >= m, 1: L.first < m, 2: L.second < m, 3: L.first >= m) adds B and becomes U when that
   reaches T; the result is the minimum, or U when nothing contributed.
2. `OctagonalRampRow`: m = I0; per light, d < h sets m = 0 and stops; d < r takes min(m, floor(S (d - h) / h)); the
   result is min(m, T). Lights of radius below 2 are refused.
3. `QuadraticFalloff`: per light in float32, d2 = (dx dx + dy dy) + dz dz; inside the range test (Less or LessEqual)
   against r^2, `SumThenTruncate` sums (I' - slope d2) + s and adds trunc(s), `TruncateEach` adds trunc(I' - slope d2)
   and saturates at Maximum. The registration is all the set's lights or up to five per-triangle ordinals, each
   indexing the set's (or placement's) stored list, after which the eye range applies to the light it names; an optional
   permutation reorders the distances when exactly that many lights register; an optional skip leaves L unchanged when
   B reaches a value. In the `Placement` frame the placement record's mesh-frame lights meet a mesh-frame position input.
4. `ViewDepthLinear`: L -= floor(floor(z) N / D).
5. `ChebyshevGridBonus`: camera cell floor(E / c) on two axes; the Chebyshev distance d to the input cell selects
   Bonuses[d] when d is below the table's length.

Lights are visited in the set's list order. An eye-attached light sits at the uncorrected eye plus its offset; a set's
eye range skips every light whose octagonal distance from the eye is not strictly below it; a state can disable a set.

## Posts and outputs

| Post | Codes | Level |
|---|---|---|
| `IndexRemapByPointer` | index to index | address = BaseOffset - BytesPerUnit (floor(z) - Start) for z beyond Start, clamped to the table; RowAligned reads [address >> 8][c], Unaligned the byte at address + c |
| `ChannelTables` | x555 to x555 | none at z <= Start or when Start is -1 or not below Far; 0 at z >= Far; else ((trunc(k (Start - z)) + Bias) & Mask) >> LevelShift, k = 3840 / (Far - Start) in float32; c' = T_R[f][c >> 10 & 31] OR T_G[f][c >> 5 & 31] OR T_B[f][c & 31] |
| `PackedCodes` | RGB444 to RGB444 | min(LevelMaximum, (floor(z) S) >> LevelShift), never below 0; c' = Table[level][c & 0xFFF] |

Posts evaluate per Pixel at the view depth, or once per Instance. Outputs: `PaletteEntries` (display RGBA8, the state's
overrides first, after the row table and post, as global hardware entries were), `X555Replicated` ((v << 3) | (v >> 2))
and `Rgb444Times17` (v x 17). Validation chains the domains: IndexRemap (or no table) to IndexRemapByPointer to
PaletteEntries; ColorCodes x555 to ChannelTables to X555Replicated; ColorCodes RGB444 to PackedCodes to Rgb444Times17.

## Numbers

The engine frame is `EngineFromWorld`, a similarity (an orthogonal matrix times one positive scale plus a
translation), so view depth maps by its scale; view depth is the distance along the uncorrected camera's forward axis.
Integer kinds floor positions, the eye, radii and depths to integers bounded by 2^24 - 1 and use floor division.
Integer arithmetic is the shader's 32-bit two's complement, which the evaluator reproduces: the base sum and each shifted
base value, the value after every term, the step row's inner penalty, the ramp row's S (d - h), the view-depth product
floor(z) N, the pointer and packed products, the fog level and the row all wrap to 32 bits, and a float32 contribution
converts to a 32-bit integer saturating. Validation bounds the values (V6), not these sums and products, so an
overflowing program draws what both compute. `QuadraticFalloff` runs in float32, round to nearest per operation
in the stated order with no fused multiply-add (`precise` in the shader), and truncates toward zero. That is not a
24-bit round-toward-zero x87; a consumer measures the two against each other before calling a float-derived row exact.

## Validation

`ScenePaletteLightValidation.CheckDocument` (off-thread, reads streams) and `CheckBindings` (per-primitive facts, what
the factory runs): V2 the material, V3 the base PNG (palettized, non-interlaced, SHA-256 equal to `BaseImageDigest`, tRNS
keying exactly the transparent index), V4 the inputs and their evaluation domains, V5 the table chains and every state's
reachable rows (interval arithmetic over literals, scalars and the actual stream values; an unbounded row needs a clamp),
V6 the 32-bit and 2^24 bounds, V9 the environment id. V2 also requires the factory's binding: texture coordinate set 0,
no texture transform, and a source of exactly the factory's one identity BaseColor layer (the route samples UV0
untransformed, so any other binding would draw other texels than the fallback). The route's plan adds V7 (no program on a sky node; Constant or
Instance rows and Instance posts only on billboards) and the per-placement half of V4. Every refusal names the material.

## The route

`ScenePaletteLightRouteFactory.Create(resolve)` returns the `Func<ModelDocument, INativeSceneDrawRoute>` a world
presenter takes; `ForDocument` the one a `NativeSceneInput` takes. A presenter that serves several sources keeps one
factory, so a consumer whose presenter can show a programmed document registers it for every source; every routed
document, programs or not, then takes the routed admission (above), whose memory a consumer measures on its largest
documents before relying on it. A document draws one environment. The factory plans (CPU, no native work) and
builds the arena; `Initialize` uploads it once into a committed UPLOAD-heap buffer (64 MiB limit, preflighted and
refused above), compiles the program once per input layout signature (strict policy, macros `PL_INT0`, `PL_INT1`,
`PL_POSITION`) and creates the pipelines for D32 and D24S8 depth at the scene's sample count. Recording selects the
state at the uncorrected eye, evaluates any Instance row and post on the CPU, packs 53 root constants, binds the arena as
a root SRV (t0) and a capture UAV (u0, 57 of 64 root DWORDs) and draws the original indices. Inspection writes
uint4(instance + 1, primitive + 1, depth, depth) with the same coverage and the compensated face filter. The split
OpaqueOnly and SoftOnly passes and the display-space color domain are refused by name.

### Per-scene lens control

`ScenePaletteLightRouteFactory.CreateForScenes(resolve)` supplies a presenter's
`SceneDrawRouteFactory`. The factory reads `WorldSceneDocument.PaletteLightLens` separately for each scene.
For an offscreen capture, pass the same control to `ForDocument(document, resolve, lens)`. The existing
`Create(resolve)` and `ForDocument(document, resolve)` overloads retain the default lens state.

An environment with a depth scale can borrow an `IScenePaletteLightLensControl`. Its `Evaluate` method receives
the environment ID, uncorrected world eye, normalized forward direction and projection kind. It may be called
concurrently by a live view and a capture and must be pure, thread-safe and allocation-free. An exception
fails that draw. A route reuses its last result for the same camera within its environment.

At fade 0 the stored lens strength applies. At fade 1 geometry and lighting depth use the ordinary camera.
Intermediate values blend both the horizontal and vertical scales and the lighting depth. `Ahead` can fix
the level lens axis while the camera turns. A zero direction uses the camera's forward. A direction with
any non-finite component also selects that default. Both fades are clamped to [0, 1], with NaN selecting 1.
For CPU comparisons, `Project(x, y, d, viewDepth, fade)` accepts the actual camera depth separately
from the level-axis depth. The original three-argument method retains the fade-0 projection.

An art map carries the original image window width and height in pixels. Art applies only inside the
half-open window at the full-strength screen coordinate. `ArtFade` fades the art into ordinary texture
coordinates using a 4 × 4 ordered pattern. A material with `LensDoor` uses that pattern to reveal its
surface as the lens fades out. Whole-frame inspection and click picking use the color pass's coverage,
including the viewport shift in a click pick. The program's canonical digest gains a section only when
`LensDoor` is set. Art-window dimensions contribute to the digest of an environment that carries the art map.

The route needs the uncorrected frame camera (`NativeSceneDrawContext.UncorrectedEye`, `UncorrectedForward`,
`IsPerspective`): a sky or billboard node's `ViewDirection` is rotated into its
pre-correction frame, and the octagonal metric is not rotation invariant.

Per-placement inputs: composition shares a model's meshes and streams among its placements, so values that differ per
placement live in `ScenePaletteLightPlacement` records keyed by the full occurrence identity, the world instance id AND
the placement ordinal; the world composer names each placement root `WorldScenePlacementName.Format(id, ordinal)`, and
the route maps a drawn node to its nearest ancestor so named. The instance id alone is not unique.

Capture identity: receipts and thumbnail recipes record `ScenePaletteLightRoute.ProgramRevision` and the environment's
`Digest`. Programmed materials always fetch indices exactly; display filtering settings do not apply to them.

## The bake

`ScenePaletteLightBake.Bake(document, resolve, state, moment)` lowers programs to unlit variant materials over derived
PNGs (every index kept, the palette replaced per (row, level)). Exact by proof: Constant and Instance rows, Vertex
triangles whose vertex rows agree, and Perspective Vertex rows split along their iso-lines within a budget. A proved
bound: other Vertex rows (the interpolated value lies between the clamped vertex values and every floor is monotone)
and posts over the reachable levels at a stated eye (view depth is affine over a triangle). No proved bound: Pixel rows
(their figures are observed errors at the vertices and 16 interior samples, never a bound), meshes drawn by several
nodes (kept as their fallback) and triangles whose post level range spans more than 65,536 steps (their own row, no
figure); the result is then not qualified. Every row counts source triangles: a split triangle counts once, by its
least exact piece. Static drops every camera-dependent stage and says which.

## Not in Stage A

Writer fidelity rows and the summary classification (Stage B), validation inside `SceneValidation`, a frame clock,
destination-reading blends, the Blender node graph (Stage C), screen-space rules, a per-cell light grid (every light of a
set is visited), lazily created pipelines.
