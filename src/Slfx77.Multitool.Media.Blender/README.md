# Blender model writer

`ModelBlendWriter` implements Core's `IModelWriter` directly over `ModelDocument`.
Register it in `ModelWriterRegistry` beside the independent GLB writer. It references
Core and Media.Processing only; it does not convert through GLB or load SharpGLTF.

Preflight parses writer options and locates an external Blender installation without
launching it. The minimum version is 5.0, checked again by the importer at runtime.
`ModelWriterEnvironment.RequiresExecutable` lets conversion report a missing tool
before full reads while information commands can still produce metadata-only plans.
Shared `ModelOutputPlanner` owns destination collisions and existing-output skips.
The writer also rechecks direct requests and publication-time collisions.

For package inspection, call `ModelBlendWriter.PreflightPackage(options)`, then
`writer.Plan(...)` and `ModelBlendWriter.WritePackageAsync(...)`. This public path
validates the same option syntax without reading external-tool settings, searching
PATH, checking executable files or probing versions. It works even when the saved
Blender selection is stale or unavailable. The returned environment has no resolved
executable and still declares the `.blend` writer's executable requirement; it cannot
be used to bypass ordinary conversion preflight or launch Blender. Package generation
retains its existing document validation, fidelity and output behavior.

`Operations.ModelPackageOperation` composes that path with registered model readers
and the existing model memory gate. Supply a `ModelPackageRequest` containing the
exact retained input occurrence, ZIP destination, fresh cache factory, memory
estimate and reader options. The operation owns source recognition, the full read,
input/cache retirement and staged publication; it never acquires or releases the
caller's source or companion lease. Existing files are skipped unless the captured
conversion options request overwrite. Retain those leases until execution and any
returned failed-cleanup handles have retired.

The result distinguishes ZIP publication from planned Blender fidelity. A package
does not prove Blender import, rendered materials or animation parity. Publication
survives a late cancellation or cleanup failure in the result accounting; a failed
cleanup remains an error even when the ZIP was committed. Package generation uses
the same serializer as ordinary `.blend` conversion and never launches Blender.

Planning classifies the static scene, materials and source metadata without decoding
images. Writing produces a deterministic package, runs the copied
`blender/import_model.py` through `MediaProcessRunner`, validates a staged blend file,
and publishes beside the requested destination. Native process ownership, timeouts,
memory limits and cancellation belong to Processing. External process/job memory is
returned separately from host observations through `ModelWriteResult.WriterMemory`.

The ordinary Blender worker reads all UV sets and optional XYZW tangents directly
from the serialized `ModelDocument`. It uses the source vertex order, maps UVs to
mesh corners, and preserves the tangent's W handedness in `mt_source_tangent`.
Historical and inspection packages can provide these values as explicit streams.

The importer keeps a canonical `CHANNEL_PACKED` datablock for each source image.
It creates a separate, cached `PREMUL` datablock only when the stored payload declares
premultiplied alpha and a color sample feeds its own alpha into the portable Blend or
Additive base-color path. Active alpha tests, affine render-state equations, opaque
materials, data inputs and non-base color inputs retain `CHANNEL_PACKED`. Explicit
source layers also retain stored channels: their swizzles and combination equations
can reroute or discard alpha independently of their declared roles. A disabled
render-state blend also suppresses the portable blend. Missing and legacy images
never imply a premultiplication declaration. The stored payload descriptor takes
precedence over the source descriptor; image bytes remain unchanged.

One image can serve both interpretations without one material changing another's
sampling. Payload extraction is shared, while datablocks and source metadata remain
separate by document image identity and alpha interpretation. Direct texture nodes
and mixed-wrap sampler groups use the same selected interpretation. Native metadata
is attached to both datablocks. No package schema change is required.

Fidelity rows report the interpretation used by each texture slot or layer. PREMUL
base samples are Degraded with reason `texture-premultiplied-portable`, a normalized
color budget of `1/255` and unknown observed error. This is an allowance, not a measured
bound or a claim of visual parity. The rendered PREMUL texel/filtering result in
Cycles and EEVEE remains unverified. Existing shader blend equations are unchanged;
route and datablock-ownership regressions live in `BlendAdmissionPremultipliedTexelTests`
and `Python/test_image_alpha_mode.py`.

An enabled affine render-state blend is the source framebuffer's equation on display-encoded
values (reverse-engineered for the Fallout: New Vegas PC runtime on 2026-09-27: no sRGB write or
read, an 8-bit target clamping each blend with HDR off, an FP16 target clamped once for display with
HDR on, which shows a single layer identically; not established for Xbox 360 or PS3 framebuffers),
while Blender composites a Transparent BSDF plus an Emission as `E + T * Cd` in scene-linear light
and cannot read the destination (measured on the 2026-09-25 hop F render).
`BlendDisplayApproximation` classifies the compiled RGB terms and chooses a display-space fit of E
and T per channel; the package carries it as `renderState.blend.display` and `import_model.py`
draws it exactly, refusing a package that lacks it. Pairs whose display result is affine in the
linear destination (ONE/ZERO, SRC_COLOR/ZERO, ZERO/ZERO) are Exact. Every other pair is Degraded
with a display error bound (over 14.1854/255, additive 13.1153, multiplicative 4.1849,
SRC_COLOR/SRC_COLOR 15.9039, SRC_ALPHA/SRC_COLOR 16.1405), each the seeded supremum plus a 0.05/255
margin from set B of BMT's `display_blend_constants.json`, held in `BlendDisplayConstants`. Set B
lets a Transparent BSDF color exceed one, which the display-blend probe measured unclamped in both
Cycles and EEVEE when it arrives through Value nodes; the importer never writes such a color as a
socket default. A lit surface draws a lit curve (the lit closure times m(As), up to 2, plus
tau(As)) with its own Degraded lighting row: a tabulated curve (over 36.4189/255, SRC_ALPHA/ONE
45.5909, ONE/ONE 43.637; replace is exact), or, for every other lit-scaled equation, the generic
linear curve: the equation's own source scale and source-alpha transmission raised to an exponent p
(design 3.5, m = s(As)^p, tau = t(As)^p) chosen by the smallest lit bound the grid routine measures at plan
time, over a coarse search of 0.5 to 3 in steps of 0.25 and a local refinement to hundredths (not every
hundredth is measured; an exponent that lifts m above 2 is skipped), p 1 winning ties (SRC_ALPHA/ZERO takes p 2.07 at 6.9032/255
where p 1 measures 73.2697; premultiplied over keeps p 1 at 80.1618/255, since at As 0 it is ONE/ONE
and the route keeps tau within [0, 1], which its lighting row states). Only a lit
blend whose terms do not factor that way (the source term is not the lit color times one factor of
the source alpha, or the transmission reads the source color) draws the unlit color and reports
the lost lighting. An affine equation outside every family and tabulated pair (none in the FNV
slice-10 census, but premultiplied over is common elsewhere) draws the candidate fit with the
smallest grid-measured bound: the set-B fits, then set A's two-node fit (premultiplied over takes
the SRC_ALPHA/SRC_COLOR fit at 16.1935/255). A row for an unclamped target (`Clamp` false) scopes
its bound to one displayed layer instead of asserting the UNORM model. The additive constants are
owner decision D1, set B, confirmed by the owner on 2026-09-27; the alternative set K (exact over black,
80.1618/255 at mid gray) is a data edit in `BlendDisplayConstants` followed by the re-pins its
remarks list (tests, this paragraph, BMT's harness setting and documents). Portable Blend and
Additive alpha modes keep glTF's own linear graph.
`tests/Slfx77.Multitool.Media.Blender.Tests/Python/test_display_blend.py` evaluates the importer's
graph on a mock node tree against the reference math.

Near-rigid inverse binds can use an explicit static approximation. Admission retains
the original matrices and measures projected rest positions in output meters across
all affected instances, including parent transforms and stored influence weights.
Eligible projections use package v3 so older importers cannot silently ignore them;
other inputs retain package v2 and their existing bind handling. The importer compares
actual Blender dependency-graph positions with the original source deformation before
saving. An invalid, missing or over-budget measurement prevents publication, and a
successful writer result reports the evaluated error. The limit is 0.5 mm times the
output scale. This establishes no posed-animation or normal-direction bound. Morphs,
point-domain geometry and presentation transforms remain outside this projection path.
Real Blender and corpus checks for the projection are still pending.

Ordinary transmission maps its factor times the texture's linear red channel to
Principled Transmission Weight. The package retains independent sampling identity.
This path currently requires a lit, source-free metallic-roughness material with
Opaque/Mask alpha and no enabled source blend. Unsupported combinations are reported
and rejected before staging/import; the existing source blend graph stays separate.
Package inspection alone remains available. Python graph tests use a fake graph,
not an actual Blender render.

Static packages retain versions 2 and 3. Version 4 adds native editable actions for
complete unclocked rigid numeric clips: translation, scale, independent XYZ Euler
axes, complete morph weights and independently timed morph targets. STEP, LINEAR,
CUBICSPLINE, Hermite and component TBC curves use native F-curves. Hermite/TBC
conversion is shared with the GLB writer through Core; this writer still has no
Media/SharpGLTF dependency or GLB intermediate.

Original source seconds map to frames at 32 FPS (an exact power-of-two scale),
with free cubic Bezier handles subject to Blender's Float32 storage. Clip identity,
source timing, events, fallbacks and priority/accumulation declarations remain
metadata; event commands and engine arbitration are not executed. Payload limits
are 1,048,576 total source keys, 128 MiB of reserved numeric/native curve storage, 4 MiB of metadata and
32,767 seconds per clip. Shape-key values and active cubic controls must fit the
native [-10, 10] hard domain. Invalid Unicode metadata and unrepresentable native
handles refuse before package creation.

Quaternion, B-spline, controller-clock, matrix/post-transform, material-property
and posed-skin animation conversion remain outstanding. Unsupported legacy clips
retain whole-clip Dropped rows; typed unsupported collections refuse atomically.
A clip is never partially animated while its other channels disappear. Static
material and bind limitations above remain unchanged. Package and synthetic
readback tests do not establish private-corpus, rendered or consumer parity.

Tests live in `tests/Slfx77.Multitool.Media.Blender.Tests`. `tools/blender/readback.py`
supports owner-run Blender output inspection. The implementation's source provenance
and authorized owned-code 0BSD terms are recorded in [NOTICE.md](NOTICE.md).
Blender itself is external and is not distributed by this project.
