# Animated material factors and texture transforms in GLB

The shared model writer emits required `KHR_animation_pointer` channels for base
color/alpha, emission color and strength, specular color, and texture offset,
scale and rotation. Independent components retain their curves and composed
clip/controller clocks; unanimated components retain their rest values. Explicit
index maps preserve clip/material/source-layer identities through compaction and
metadata-only clips. Equal texture bindings do not merge different source roles.

`SceneTextureLayerProjection` owns the common replacement/modulation equation
recognition used by static material summaries, GLB property conversion and native
material admission. Animated source factors retain admitted layer tints and
replacement constants, including derivative scaling. The static writer's raster,
lighting and image preparation decisions remain authoritative; an animation does
not silently remove those decisions. The native adapter retains its narrower
unit-modulation guards.

UV channels address the exact BaseColor, Normal, Occlusion, MetallicRoughness,
Specular, Glow or SpecularColor occurrence. Coordinate sets, overrides, samplers,
images and unanimated transform components survive. Pointwise normal green-flip
preparation retains its UV domain. Independently animated normal/specular domains
that were combined into one image are refused.

The current subset explicitly refuses ambient pointers, unlit
lighting animation, undeclared Lambert specular response, consumed clamps or
unrecognized source programs, blend-prepared pixel dependencies, duplicate role
occurrences, and coupled HDR emission normalization. Missing targets, range and
precision failures refuse complete publication. Squad writer work, Blender
parity and reader/visual fidelity remain outstanding. Admitted Euler conversion is
now recorded in [Euler export](scene-euler-export.md). The native renderer has
separate admission in [native-animated-properties.md](native-animated-properties.md).

Static source-declared Phong and Blinn-Phong materials with specular strength above
one can use an approximate GLB conversion: unit specular strength and the original
strength multiplied into the projected specular RGB. The independent scalar mask
still samples its declared channel. Original source declarations remain unchanged.
The [Khronos specular extension](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_materials_specular)
allows HDR color factors, but clamps their F0 contribution and uses a different
grazing-angle response. This conversion is reported as Degraded because no
numerical BRDF error bound is established; it does not
establish equivalent highlights or game rendering. Nonfinite/overflowing results,
unsupported layer equations, authored PBR values outside the scalar domain, and
coupled animated specular-color factors remain refused. Existing unit-range
strengths keep their previous representation. Independent mask UV animation
retains its existing binding and channel-conversion checks.

Node visibility (cut-1b writer gaps, unbuilt) is lowered by `ModelGltfVisibilityChannels`: each animated node
carries a `KHR_node_visibility` extension object at its rest value (visible, the schema default, so SharpGLTF writes
the object without the field) and one `KHR_animation_pointer` channel on
`/nodes/{i}/extensions/KHR_node_visibility/visible`, written with SharpGLTF's own `Animation.CreateVisibilityChannel`:
a STEP sampler whose output accessor is SCALAR UNSIGNED_BYTE holding 0 and 1. The node index is the source node index,
because lowering only appends coordinate and helper nodes. The repository holds no copy of either specification; the
[KHR_animation_pointer README](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_animation_pointer)
states that a `bool` target's output accessor component type MUST be unsigned byte (0 false, any other value true)
and that `bool` samplers MUST use STEP; the
[KHR_node_visibility README](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_node_visibility)
defines `visible` as a boolean defaulting to true that hides the node and its whole subtree, and does not make the
extension required. The writer lists it in `extensionsUsed` only: its rest value equals the glTF default, so a viewer
without it still draws the rest pose and only loses the animated hiding. KHR_animation_pointer itself stays required,
as for every property channel. Each track gets an `animation.node-visibility-pointer` row and an
`animation.node-visibility-viewer-support` row stating that a viewer without the extension shows the node always
visible. The design's wrapper-node fallback (step scale 0/1 so such viewers also hide the node) is not implemented.

Constant, STEP, LINEAR, CUBICSPLINE, normalized Hermite, named TBC and numeric
B-spline curves use existing conversion and clock calculations.
`ModelGltfNumericPacking` supplies component packing to morphs and properties:
union knots, endpoint holds and one-sided derivatives. Varying STEP and continuous
components on one target refuse because one sampler cannot preserve both policies.

Curve conversion, clocks and affine projection share a 0.0000005 absolute component
allowance; packing reserves another 0.0000005. Affine projection carries amplified
prior error and Float32 derivative/value storage into the output certificate.
Continuous polynomial certificates cover complete spans. Preparation and clock
expansion are capped at 65,536 keys per curve and retain the shared 128 MiB numeric
accounting and aggregate key cap. Base RGBA and emission RGB must remain in [0, 1];
specular RGB and emission strength may be HDR but nonnegative. UVs may be signed.
All outputs must remain finite Float32. Inconclusive control hulls refuse rather
than clamp values or accept a finite time-sampling grid.

Source targets, original layer ordinals, curve state/interpolation, spline
information, controller clocks, static fallbacks and source policies retain the
existing bounded metadata carrier. Unsupported mixed clips refuse as a whole.

The maintained SharpGLTF `animation-pointer.2` patch retains default-valued backing
objects for emissive strength, specular and texture transforms without changing
ordinary static serialization. The writer explicitly requires pointer and affected
material extensions. Numeric widths one through four never acquire quaternion
normalization. Spec-defined final fields may be omitted when their enclosing object
exists, per the [Khronos pointer specification](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_animation_pointer).

Current runtime **bc54406**, verified checkpoint **cb02e3b**:

- `ExtendedPropertiesBuild02`: Release Media passes, 102 warnings, zero errors.
- `ExtendedPropertiesTests02`: **618 Models/SharpGLTF cases pass**, zero failures/skips.
- `ExtendedPropertiesCoreBuild01` / `ExtendedPropertiesCoreTests01`: Release passes
  (22 warnings); **21 material summary/projection cases pass**.
- `ExtendedPropertiesNativeBuild01` / `ExtendedPropertiesNativeTests01`: Release
  passes (two cached vulnerability-data warnings); **92 native material cases pass**.

Build01's new nullable warning and Tests01's three fixture expectation failures
were corrected before these final checks. The old blanket source-material refusal
was replaced by positive projection and specific unsupported-program coverage.
These checks use existing restore assets and the default 4 GiB coordinator; warning
totals describe incremental scopes, not comparative warning inventories. No GUI
interaction, GPU capture, clean publication or platform-release claim follows.

AWE adoption **f8a3f03**, main **195c011**, pins **cb02e3b**:

- `ExtendedPropertiesAweBuild01`: portable Release passes, 47 warnings, zero errors.
- `ExtendedPropertiesAweTests01`: **1,567 selected cases pass**, zero failures;
  132 explicit corpus cases excluded.
- `ExtendedPropertiesAweGui01`: Windows GUI Release passes, zero warnings/errors.
- Portable SharpGLTF patch manifest matches the pinned source; its SHA256 is
  `68d999a0148facc0e623a92fc0058c56f3779714c4469c94f830eed35f3f9ddf`.

All run receipts remain under `TestOutput/archive-waveform-20260914`; all handles
are terminal. This adopts the shared processing in the actual main consumer; it
does not imply every reader emits every property track. Other consumers are unchanged.

## Previous ordinary color/alpha checkpoint

Shared checkpoint `ba8c92f` records the checks for runtime `e30f175`:

- `MaterialPointersBuild03`: passed, 102 warnings and 0 errors.
- `MaterialPointersTests02`: all `Models.*` and `SharpGltf*` tests passed;
  572 passed, 0 failed and 0 skipped.

AWE adoption `2e691c9`, main `0eb71c4`, pins Shared `ba8c92f`:

- `MaterialPointersAweBuild01`: portable Release passes, 47 warnings, zero errors.
- `MaterialPointersAweTests01`: 1,567 pass, zero failures; 132 explicit corpus cases excluded.
- `MaterialPointersAweGui01`: Windows GUI Release passes, zero warnings/errors.

All receipts are under `TestOutput/archive-waveform-20260914`. Existing restore
assets, isolated compilation and the default 4 GiB gate were used. No changed-file
warning remains; warning totals reflect incremental rebuild scope. Build01's test
API errors and Tests01's three assertion failures remain historical receipts; the
final checks above include their corrections. Vendor source/patch manifests verify,
and the AWE portable output contains the matching manifest and distributed notices.
No GUI launch/input or GPU capture occurred. These checks do not establish clean
restore/publish, Blender parity, platform releases or actual game fidelity.
