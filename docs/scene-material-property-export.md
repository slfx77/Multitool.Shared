# Animated material factors in GLB

The shared model writer lowers ordinary material base-color and alpha tracks into
one RGBA `KHR_animation_pointer` channel per exact material and clip. Color and
alpha retain their independent curves and composed clip/controller clocks. Other
components retain the original material's rest factors. Material and clip names
are labels; resource compaction and metadata-only clips use explicit index maps.

This is a bounded part of SA7/property writer integration. Source-backed material
programs, explicit raster declarations, folded/baked factors, emission, specular,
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

Implementation and regression sources are checkpointed before execution. Current
receipts will be recorded here after the affected tests and consumer checks run;
this document alone does not establish release or rendered-output acceptance.
