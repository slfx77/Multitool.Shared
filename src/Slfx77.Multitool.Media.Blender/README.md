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

The importer loads every image with Blender's `CHANNEL_PACKED` alpha mode unless the
image's descriptor (its payload descriptor when present) declares premultiplied alpha,
which loads as `PREMUL`.
Sources sample the stored texel as is, and only declared blends, alpha tests and layer
programs consume alpha. For an image not declared premultiplied, the stored texel is
straight color. Blender's default `STRAIGHT` mode premultiplies a texture's Color output
whenever the graph leaves its Alpha output unlinked. Under that default, every opaque
surface whose texture carries alpha below 255 rendered darker than its source.
`tests/Slfx77.Multitool.Media.Blender.Tests/Python/test_image_alpha_mode.py` pins the
rule. The rendered texel in Cycles and EEVEE is an owner-run render measurement that has
not been made yet. For an image declared premultiplied, `PREMUL` is right on the portable
Blend route (straight color times alpha) but not on a render-state equation, whose source
reads the stored bytes; no fidelity row reports that case yet.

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
