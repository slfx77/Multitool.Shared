# Animated material factors in GLB

The shared model writer lowers ordinary material base-color and alpha tracks into
one RGBA `KHR_animation_pointer` channel per exact material and clip. Color and
alpha retain their independent curves and composed clip/controller clocks. Other
components retain the original material's rest factors. Material and clip names
are labels; resource compaction and metadata-only clips use explicit index maps.

This typed property writer slice covers ordinary material base color and alpha.
Source-backed material programs, explicit raster declarations, folded/baked
factors, emission, specular,
ambient, texture-layer properties and visibility remain unsupported here. The
native renderer has separate, broader admission in
[native-animated-properties.md](native-animated-properties.md). Euler and Squad
writer work, Blender parity and reader/visual fidelity remain outstanding.

Constant, STEP, LINEAR, CUBICSPLINE, normalized Hermite, named TBC and numeric
B-spline curves use the existing shared conversion and clock calculations.
`ModelGltfNumericPacking` now supplies the same component packing to morphs and
properties. It combines union knots, endpoint holds and one-sided derivatives.
Varying STEP and continuous components on one target are refused; one sampler
cannot preserve both interpolation policies.

Source conversion and clocks share a 0.0000005 absolute component allowance;
packing has an independent 0.0000005 allowance. Continuous interval certificates
cover polynomial segments and Float32 storage. Property preparation and clock
expansion are capped at 65,536 keys per curve; document numeric expansion shares
the existing 128 MiB accounting and aggregate key cap. The complete emitted
factor range is conservatively certified within [0, 1]. No HDR or negative factor
is clamped; an inconclusive control hull is an explicit refusal.

Source targets, curve state/interpolation, spline descriptors, controller clocks,
static fallback values and source policies use the existing bounded animation
metadata carrier. Unsupported mixed clips refuse publication as a whole.

The maintained SharpGLTF patch adds numeric cubic pointer channels and an
explicit required-extension policy. Width four remains ordinary numeric RGBA,
with no quaternion normalization. The writer requires pointer support; consumers
that lack it cannot claim the exported material animation is supported.
Spec-defined default fields may be omitted when their enclosing object is
present, as described by the
[Khronos extension specification](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_animation_pointer).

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
