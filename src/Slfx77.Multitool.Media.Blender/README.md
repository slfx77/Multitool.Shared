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

This is the static cut-1a implementation. Animation clips are explicitly reported
as dropped for the later animation cut. Degraded or omitted features remain visible
in fidelity rows; no unsupported animation or rendering behavior is considered a
completed migration. Metadata algebra and mocked importer tests do not establish
rendered fidelity. Actual Blender, sampled corpus and consumer adoption checks remain
separate gates in [the accepted design](../../docs/design/model-document-design-20260923.md).

Tests live in `tests/Slfx77.Multitool.Media.Blender.Tests`. `tools/blender/readback.py`
supports owner-run Blender output inspection. The implementation's source provenance
and authorized owned-code 0BSD terms are recorded in [NOTICE.md](NOTICE.md).
Blender itself is external and is not distributed by this project.
