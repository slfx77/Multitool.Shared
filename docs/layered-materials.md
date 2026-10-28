# Layered materials and generated texture layers

Shared Core declares two material extensions: a layer stack, a material made of complete
surfaces mixed by masked blends (`SceneMaterialSource.LayerStack`, slice L1), and texture
layers whose coordinates are generated per view or whose sample has a per-vertex factor or a
clamp (`SceneTextureLayer.CoordinateGenerator`, `VertexFactor` and `ClampSample`, slice T1).
Their first producers are BethesdaMultitool's Starfield CE2 reader and its Brotherhood of Steel
world reflection pass. Both extensions are additive: no constructor, enum member or existing
meaning changes, and a document without them validates, summarizes and dumps exactly as
before.

Shared executes only the operators defined below. An engine's own operation travels beside
them as a `SceneMaterialRule` (an identifier, a `SceneValueProvenance` and evidence) and its
exact values as `SceneMaterialSourceParameter` rows, so writers can report an assumed
shading model and a per-game evaluator can reproduce the engine's arithmetic. A rule moves
from `Assumed` to `ReverseEngineered` when its arithmetic is read from the engine; the types
do not change.

## Layer stack

`SceneMaterialLayerStack` holds up to 16 `SceneMaterialLayer` surfaces (layer 0 is the base),
up to 16 `SceneMaterialLayerBlend` rows in evaluation order, an evaluation rule (the engine's
shading model), an optional `SceneMaterialLayerOpacity` coverage declaration and up to 256
untyped features (`SceneMaterialSummaryIssue` rows for source features the reader did not
type). The limits are storage limits only: how many layers an engine draws is its reader's
rule. A layer holds up to 32 `SceneMaterialLayerInput` rows, at most one per role except
`Other`, an optional `SceneMaterialLayerTint`, a normal scale and a label. An input pairs a
role with a `SceneMaterialLayerSample` (a texture binding with an explicit swizzle, or a
constant in a declared color space), a `SceneNormalEncoding` for normal inputs, the reader's
source slot and an optional input mask.

### Layer surfaces

- An absent role takes the portable default: base color (1, 1, 1, 1), flat normal, opacity 1,
  roughness 1, metalness 0, occlusion 1, emissive 0, transmission 0 and height 0. A reader
  whose engine supplies another value, such as a shader that reads an absent texture as zero,
  declares it as a constant input.
- A texture input is the texel the image yields (decoded to linear where the image declares
  sRGB) through the input's swizzle; scalar roles read X. A constant is converted from its
  declared space to linear (sRGB converts red, green and blue with the IEC 61966-2-1 transfer
  function and leaves alpha). An `Unknown` space has no defined value: the summary reports it
  and the evaluator refuses it.
- The tint applies to the base color input only, with t the vertex selection's value when
  present and the constant color otherwise: Multiply gives rgb = s.rgb t.rgb, Lerp gives
  rgb = s.rgb + (t.rgb - s.rgb) t.a. Alpha never changes.
- An input mask's weight multiplies the input's value after the tint: red, green and blue of a
  base color, every component of an emissive color, X of a scalar. Normal inputs cannot be
  masked.
- Normal decoding: `UnsignedXyz` gives n = 2s - 1 with X and Y scaled by the layer's normal
  scale and Z kept (the glTF convention); `UnsignedXyReconstructZ` gives xy = 2s.xy - 1 and
  `SignedXyReconstructZ` gives xy = s.xy, each scaled, then z = sqrt(1 - clamp(x^2 + y^2, 0, 1))
  from the scaled X and Y.

### Mask weight

Let T, V and D be the texture term's X, the vertex term's lane 0 and the detail term's X, each
one when absent. The product form gives m = T V D intensity. With a vertex shift window S the
vertex term shifts the mask instead: t = V D, a = clamp((t - S.Low) / S.Width, 0, 1) and
m = clamp(T intensity + 2 a - 1, 0, 1). The weight is w = (m - Remap.Low) / Remap.Width,
clamped to [0, 1] only when the mask declares `Saturate`; otherwise it is raw and may leave
[0, 1] (an intensity above one, a window narrower than the mask's range). Every window needs a
finite low bound and a finite positive width.

Windows are stored as a low bound and a width rather than as two bounds so that a reader passes
an engine's width exactly: Starfield computes its PositionContrast widths in float32 with a
floor of 0.001f, and a width recomputed from the rounded bounds (1.0f - 0.999f) moves the weight
by up to 0.026.

### Blends

A blend mixes `Layers[LayerIndex]` (L) onto the accumulation (a) with its mask's weight (w),
for each listed channel; unlisted channels stay unchanged. Base color blends act on red, green
and blue (the accumulated alpha remains layer 0's), emissive on its three components, other
channels on one scalar.

| Operator | Result |
| --- | --- |
| `Lerp` | a + (L - a) w, with the weight as the mask gives it |
| `LerpSaturated` | a + (L - a) clamp(w, 0, 1) |
| `Add` | a + L w |
| `Subtract` | a - L w |
| `Multiply` | a + (s a L - a) w = a (1 + w (s L - 1)), with s the channel blend's scale |
| `SplitBurnDodge` | a + (c - a) w, c = clamp(L < 0.5 ? a + L - 1 : a + L, 0, 1) |
| `NormalReoriented` | reoriented normal mapping, Normal channel only (below) |

An operator saturates its weight only where its row says so. A channel blend may clamp its
result to [0, 1]; with s = 2 and that clamp, `Multiply` is the overlay
clamp(2 a (0.5 + w (L - 0.5)), 0, 1). Scale is defined only for `Multiply`, and
`NormalReoriented` has no result clamp; both are rejected rather than ignored.

On the Normal channel the scalar operators act on the tangent X and Y and then re-derive
z = sqrt(1 - clamp(x^2 + y^2, 0, 1)), with no renormalization; a result clamp clamps X and Y.
`NormalReoriented` re-derives each operand's Z from its X and Y the same way, forms
t = (b.x, b.y, b.z + 1) and u = (-l.x, -l.y, l.z), takes r = normalize(t (t . u) / t.z - u)
and n = normalize(b + (r - b) w) with the raw weight, keeps n.x and n.y and re-derives Z.

### Coverage

Without a coverage declaration the surface's coverage is the accumulated Opacity channel. A
`SceneMaterialLayerOpacity` replaces it with the weight of a mask whose texture term is its
source layer's opacity value, with intensity one, no detail term, its optional vertex term and
vertex shift, and its window, always clamped to [0, 1]. Its shifted form without a vertex term
reads t = 1. The portable alpha mode and cutoff still come from the material's render state.

### Source factors beside a stack

The stack replaces the texture program: scene validation rejects a source declaring both.
The source's `BaseColor` multiplies the stack's base color as an ordinary factor (its alpha
stays the portable coverage factor). Its other channel factors (metallic, roughness, normal
scale, occlusion strength, emission color and multiplier, transmission) have no defined
combination with the stack: the summary reports each declared one and the ordinary field takes
the stack's value. Orthogonal declarations (lighting model, unlit, specular, clearcoat, index
of refraction, normal green, required preparation) apply as for any source.

### Reference evaluation

`SceneMaterialLayerStackEvaluator.Evaluate` evaluates these semantics in double precision and
rounds every output component once. Its sample delegate returns a texture sample's linear texel
before swizzle and is never called for a constant; its vertex delegate returns a selection's
interpolated components in lanes zero onward after the stream's integer normalization, and the
evaluator applies the selection's sRGB decoding and scale and reads unselected lanes as one.
Only layers that layer 0, a blend or coverage reference are evaluated. An engine evaluated in
single precision (Starfield's shader is) agrees within its own rounding where it computes the
same functions, except at `SplitBurnDodge`'s switch at L = 0.5. When L is computed (a tinted
base color, a scaled normal, a masked input), a rounding difference can put the engine's L on
the other side of 0.5 and move the result by up to |w|. In Starfield, mode 8's color and normal
reach this; mode 4's metalness compares the raw texel and always agrees. A per-game evaluator
reproduces the engine bit for bit when that matters.

## Vertex attribute selections

`SceneVertexAttributeSelection` reads one to four consecutive components of a named
Vertex-domain stream, or of `SceneVertex.Color` when the name is null. Lane i is component
FirstComponent + i after the stream's normalization, decoded from sRGB when `DecodeSrgb` is set
and the component is one of the stream's first three, times `Scale`. A mask or coverage vertex
term selects exactly one component. The same stream may be read raw by one use and decoded by
another, as Starfield reads its vertex color raw as a blend mask and linearized as a tint.

## Validation

Constructors reject empty or oversized lists, null entries, nonfinite numbers, a blend layer
index below 1, a window whose width is not positive, duplicate roles (except `Other`), a tint
without a base color input, a channel listed twice in one blend, `NormalReoriented` on another
channel or with a result clamp, a scale other than one outside `Multiply`, a normal encoding
on another role, a mask on a normal input, a vertex mask term reading more than one component,
selection component ranges outside their stream (sixteen components, four for the vertex
color), and blank or oversized rule ids, evidence, parameter names and untyped features. The
two sample factories are the only way to build a sample, so a sample never holds both or
neither form.

`SceneValidation` adds:

- "Material {i} declares both a texture program and a layer stack."
- "Material {i} layer stack blend {k} names layer {n} outside its {count} layers."
- "Material {i} layer stack opacity names layer {n} outside its {count} layers."
- every stack binding's image and sampler (role "material layer stack") and, on each primitive
  using the material, its coordinate set;
- "Primitive '{name}' lacks attribute '{attribute}' (components {f}..{l}) required by material
  {i}." and "Primitive '{name}' has more than one vertex attribute '{attribute}' required by
  material {i}." for every named selection, a generator's vector attribute (three components)
  and a texture layer's vertex factor;
- "Material {i} layer {j} must declare its static average sample and its rule together.";
- "Animation '{clip}' drives the texture transform of material {i} layer {j}, whose
  coordinates are generated per view."

A texture layer's sample clamp reads no stream and has no invalid value, so it adds no check.

## Summary

`SceneMaterialSummary.Derive` projects layer 0 only where an ordinary field reproduces it
exactly: an unmasked base color texture read through red, green and blue with a constant
Multiply tint or an identity Lerp (alpha zero), or a constant; a normal texture in
`UnsignedXyz` or a flat constant; roughness and metalness as constants or as one image read
through green and blue (a roughness map alone projects when metalness is zero); occlusion
through red; and, when the alpha mode uses coverage, coverage equal to the base color's alpha.
Everything else is an issue whose key starts with `layer-stack/`: `texture-program`,
`source-factors/{factor}`, `layers/0/tint`, `layers/0/base-color`, `layers/0/normal`,
`layers/0/normal-encoding`, `layers/0/orm`, `layers/0/occlusion`, `layers/0/{role}/mask`,
`layers/0/height`, `layers/0/emissive`, `layers/0/transmission`, `layers/0/other/{j}`,
`opacity`, `blends/{k}` (naming the blend's rule and provenance), `layers/{n}/unused` and
`untyped/{feature}`.

A texture layer with a coordinate generator, a vertex factor or a sample clamp never projects
into an ordinary binding: it yields a `layers/{i}` issue for each, in addition to any role
issue. The clamp is refused like the other two, even where a normalized sample times the
layer's constant could not leave [0, 1].

## Starfield CE2 mapping

RE-SF1 (2026-10-13, BethesdaMultitool `TestOutput/starfield-re-sf1-20261013/REPORT.txt`) read
the layered pixel shaders from the retail package and emulated their disassembly. An independent
verification (`TestOutput/starfield-re-sf1-verify-20261013/REPORT.md`, whose implementation
brief is binding) confirmed it with one implementation correction: PositionContrast uses the
shader's float32 constants. How CE2 data reaches the shader (mode integers, parameter keys,
slot packing, defaults) stays `Assumed` until RE-SF2 and travels as rules with provenance.

| Verified operator | Shared declaration |
| --- | --- |
| LerpSat, lerp(b, l, sat(w)) | `LerpSaturated` |
| LerpRaw(W) | `Lerp`, W from the saturating PositionContrast mask |
| AddUnclamped, b + l w | `Add` without a result clamp |
| MultiplyTowardOne, b (1 + w (l - 1)) | `Multiply`, scale 1 |
| OverlaySat, sat(2 b (0.5 + w (l - 0.5))) | `Multiply`, scale 2, result clamp |
| SplitBurnDodge (op8) | `SplitBurnDodge` |
| RNM(b, l, w), renormalized after the lerp | `NormalReoriented` |
| XYLerp, no renormalization | `Lerp` or `LerpSaturated` on the Normal channel |
| per-component variants on signed XY | the same scalar operator on the Normal channel |
| PositionContrast with the vertex shift | a mask with `VertexShift`, `Remap` and `Saturate` |
| mask composition | `SceneMaterialLayerMask` terms |
| Multiply and LerpByAlpha tints | tint operations `Multiply` and `Lerp` |
| deferred alpha rule | `SceneMaterialLayerOpacity` and the render state's alpha test |
| LayeredEffect opacity ops | Opacity-channel `Lerp`, clamped `Add`, `Multiply` scale 1, clamped `Subtract` |
| ColorEmissive factor | input masks on the base color and emissive inputs |

- Pairing: blender slot i - 1 mixes layer slot i, in slot order; CommonMaterialEntry draws
  n = min(count, 5) layers and the EyeMouth entry six. A reader states the pairing in
  `LayerIndex` and applies the cap; a blend whose channel enables are all clear has no row.
- Modes (channel enables become the listed channels): 1 = `LerpSaturated`, normals
  `NormalReoriented` with enable bit 2, else `LerpSaturated`; 2 = `Add`, normals
  `NormalReoriented`; 3 = `Lerp` through the PositionContrast mask, normals `NormalReoriented`
  with bit 2, else `Lerp`; 4 = color and roughness overlay, normals `NormalReoriented`,
  metalness `SplitBurnDodge`, occlusion `Multiply`; 5 = normals `NormalReoriented`, occlusion
  `Multiply`; 6, 7 and 8 = `Multiply`, overlay and `SplitBurnDodge` on every enabled channel,
  normals per component. `NormalReoriented` takes the raw weight in every mode.
- Masks: T = the blender mask's red (an absent mask texture reads zero, declared as a constant
  term), intensity = the blender intensity, V = the raw vertex channel (no `DecodeSrgb`), D = the
  detail mask's red, or with the vertex term its channel matching the vertex channel. Every
  operator but PositionContrast weighs by the unsaturated product.
- PositionContrast with position p and contrast c, in float32: hi = min(2p, 1),
  lo = min(max(2p - 1, 0), 0.999f), r = max(hi - lo, 0.001f), ctr = lo + r / 2,
  half = c r / 2, hi2 = min(max(ctr + half, 0.001f), 1), lo2 = min(max(ctr - half, 0), 0.999f),
  r2 = max(hi2 - lo2, 0.001f). With the vertex term: `VertexShift` = (lo, r), `Remap` =
  (lo2, r2), `Saturate`. Without it the shader reads t = 0.5: with s = 2 a(0.5) - 1 the product
  mask with `Remap` = (lo2 - s, r2) and `Saturate` gives the same weight, except at the 0.001f
  floor with lo2 = 0.999f, where they differ by at most 1.3e-5.
- ColorEmissive: blender slot 0 scales layer 0's albedo and emissive by f = 1 + (T - 1) I, and
  by one without a mask texture; it reads only the mask and the intensity. Declare an input
  mask with intensity I and `Remap` = (I - 1, 1), unsaturated, on both inputs.
- Coverage: the deferred shader reads one opacity texture through one alpha blender,
  a = sat(o t) or a = PositionContrast(o, t), and discards a below the threshold (a equal to it
  is kept, so the render state's test is GreaterEqual). LayeredMaterial reads t = 1 without a
  vertex term, which the shifted form reproduces; MeshInstancePatch reads t = 0.5 for
  PositionContrast without one, which a reader folds into `Remap` as above. The optional dither
  is not typed.
- LayeredEffect opacity blenders: m = the mask, times the intensity and the vertex channel only
  when the vertex bit is set (a reader declares intensity one otherwise); entry bit 18 forces
  the vertex channel to one (no vertex term).
- Normals: `SignedXyReconstructZ` with the texture set's normal intensity as the layer's normal
  scale; Z is rebuilt from X and Y everywhere. The 0.502 normal replacement constant needs its
  own encoding (RE-SF2 decides which).
- Tint: Multiply ignores T.a and Lerp uses it; Material Color is RGBA8 / 255 unconverted, a
  linear constant; a vertex tint is a four-component selection with `DecodeSrgb`. The shader's
  polynomial differs from the exact transfer function Shared applies by at most 0.00087 on
  [0, 1] (0.00070 over the 8-bit codes).
- UV: scale, then offset; one of two UV sets per slot; no flip or rotation.
- Not typed, so a reader lists each as an untyped feature and writers refuse or report it: the
  EyeMouth entry's UV offset for upper layers' normal and occlusion fetches, read from a
  texture that layer 0 names; the per-node albedo multiplier; the epilogue's wetness,
  porosity and albedo-scale terms; dither.

Still assumed for Starfield (RE-SF2): the CE2-to-slot packing and enum mappings (mode
integers; ParamBool and MaterialParamFloat keys, including whether contrast is stored as c or
1 - c), the defaults for absent textures and maskless blenders, the TextureReplacement and
Material Color conversions, the sampler table and SRV formats, which materials route to the
six-layer, EyeMouth and Hair entries, and database precedence.

## Generated texture layers

`SceneTextureCoordinateGenerator` (kind `ViewSphereScreen`) computes, per vertex, with the
rendering camera's unit right r, unit down u and unit forward d, its eye E, the vertex's world
position P and N the vector attribute, stored node-local and carried into the world as a normal
(vector space `NodeLocalNormal`) and rescaled to its stored length: N = |n| normalize(L^-T n),
with n the stored vector and L the node's world linear part (`TransportVector`, which gives
zero for a zero vector or a singular L). N equals L n for every orthogonal L, rotations and
reflections alike, and no uniform scale changes it.
Then x = (P - E) . r, y = (P - E) . u, z = (P - E) . d,
U = (Origin.X + VectorScale (N . r) + ScreenScale.X ProjectionScale.X x / z) / TexelSize.X, and
V likewise with u and the Y members. The screen term is a ratio, so a similarity of the whole
frame (a rotation, reflection, uniform scale or translation of geometry and camera together,
such as a writer's unit conversion) leaves (U, V) unchanged. The binding's sampler supplies
wrapping; a generated layer binds coordinate set 0 without a transform. `Interpolation` states
whether the rasterizer interpolates the coordinates linearly in screen space (HLSL
noperspective) or with perspective correction. `StaticAverageSample` and `StaticAverageRule`,
declared together, carry a view average for static writers. `Evaluate` is the
double-precision reference for one vertex and one camera.

`SceneTextureLayer.VertexFactor` multiplies the swizzled sample after `Constant`, lane by
lane. `Evaluate(sample, accumulated, vertexFactor)` takes the selection's interpolated
components; the two-argument overload refuses a layer that declares a factor, and the
three-argument overload refuses one that does not.

`SceneTextureLayer.ClampSample` clamps each component of the sample, after `Constant` and the
vertex factor, to [0, 1] before either equation reads it: the saturation of a modulated texture
term (`ClampResult` clamps the layer's result instead). Only the eleven-argument constructor
sets it, so every other layer keeps its unclamped sample, and it needs no factor: a factor
folded into `Constant` saturates the same way.

Brotherhood of Steel's world reflection (V-ENV, verified 2026-10-13) on the PS2: Origin
(192, 192), VectorScale 0.375, ScreenScale (0.07, 0.07), ProjectionScale (1024, 477.8667),
TexelSize (128, 128), `ScreenLinear`, a Repeat sampler, the vertex factor Cf scaled by 1/128
(or `Constant` = Cf / 128 where Cf is uniform on the element), `ClampSample` and an attribute
holding, node-local, the vector whose transport is the game's folded normal: the raw normal on
an axis-code element; on a cos/sin element, whose normal the game leaves unrotated (its
quirk), |N_raw| normalize(R_e^T N_raw) for the element's own linear part R_e, which is
R_theta^-1 N_raw when the stored cosine and sine are a unit vector (BAR element 22 stores
length 1.08). The view-space screen term matched 2,881 of 2,881 emulated slots where a 16:9
NDC substitute matched 14. The Xbox form is Origin (0.5, 0.5), ScreenScale (0.001, 0.001),
ProjectionScale (496, 496), TexelSize (1, 1), a unit-normal attribute and a clamp sampler.

The layer's color equation adds the source times the destination alpha (the base texel's
alpha times the level alpha) to the destination and clamps, and its alpha equation keeps the
destination. With the sample clamp this is the brief's arithmetic in real numbers:
Ce = min(255, floor(Te Cf / 128)) and C = min(255, Cb + floor(Ce As / 128)) become
ce = min(1, te cf) and c = min(1, cb + ce as), with te = Te / 255, cf = Cf / 128,
as = As / 128 and cb = Cb / 255. The layer does not reproduce the integer floors, nor the
dithered 5:5:5 intermediate that V-ENV assumes the PS2 stores the env pass in. The floors are
known engine behavior, so leaving them out is deferred work, not a standing approximation: a
per-game evaluator reproduces them (BethesdaMultitool's layered material design, section 3.3,
plans a Brotherhood of Steel evaluator with the PS2 integer floors). The dithered intermediate
stays a stated assumption until it is read.

## Copies and composition

`SceneMaterialSource.WithLayers`, `SceneMaterialSource.MapBindings`,
`SceneMaterialLayerStack.MapBindings` and `SceneTextureLayer.WithBinding` keep every member,
init-only ones included. Composition copies sources through `MapBindings`, so every stack
binding is rebased and generators, vertex factors and sample clamps survive; its row budget
counts each stack's layers, blends and inputs. A reflection test lists every public property of
the copied types and fails when a new one is added without updating the copies.

## Model dump

See [model dump JSON](model-dump-json.md): `layerStack`, `coordinateGenerator` and
`vertexFactor` are omitted when null and `clampSample` when false, so the dump of a document
without them is unchanged and `schemaVersion` stays 1.

## Consumers

- GLB (`ModelGltfMaterials`) blocks on any summary issue it does not classify, so a stack
  material is refused (`material.source-lowering-unavailable`) until the L2 tiers land. An
  Environment layer with a generator, a vertex factor or a sample clamp has one more
  `layers/{i}` issue for each beside its role issue and is also refused, where an ordinary
  environment layer is omitted with a Degraded row.
- The native renderer refuses any source material whose summary has an issue.
- The Blender package writer does not consult the summary: it maps texture layers by role and
  builds a source material's surface from its texture program only, and its layer rows carry
  no generator, factor or sample clamp. A stack material or a generated, factored or clamped
  texture layer must be refused there (L3) before a producer emits one.
- `SceneTextureLayerProjection.TryCreate` (Core) does not consult `CoordinateGenerator`,
  `VertexFactor` or `ClampSample` yet: it proves such a layer to be its sample times a
  constant. Blender's clearcoat and transmission admission relies on that proof alone, so a
  generated, factored or clamped Clearcoat, ClearcoatRoughness, ClearcoatNormal or
  Transmission layer would be admitted as exact. Until the proof refuses all three members, as
  the summary does, no producer may emit them on those roles.
- `ModelGltfNormalCompanion` (Media) rebuilds the Specular layer it packs into the normal
  map's alpha through the eight-argument constructor, which drops all three members. Until L2
  rebuilds it with the eleven-argument constructor (or refuses such a layer), a Specular layer
  whose swizzle reads its alpha from red, green or blue and that declares a generator, a vertex
  factor or a sample clamp, beside a projectable normal map, is admitted as Converted
  (`material.scalar-channel-routed`) with the member lost, so no producer may emit any of the
  three on a Specular layer before then. A layer stack never reaches this path: validation
  refuses a texture program beside a stack, and a stack source has no texture layers.
- `WorldSceneSourceLowering` drops every attribute stream that is not the primary color, which
  would remove the streams a stack or a generated layer reads (L4, B4).

## Palette light programs

`SceneMaterialSource.PaletteLight` is a third optional source declaration beside the texture program and the layer
stack: the light-table, haze and decode stages of a classic software renderer over the base texture's palette indices.
It is copied by `WithLayers` and `MapBindings` like `LayerStack`, adds no summary issue, and is drawn only by the
palette light route; everywhere else the portable fallback (the palettized base PNG at its default palette) is drawn.
See [palette-light-tables.md](palette-light-tables.md).
