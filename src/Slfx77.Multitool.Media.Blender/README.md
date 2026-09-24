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

Planning classifies the static scene, materials and source metadata without decoding
images. Writing produces the deterministic v2 package, runs the copied
`blender/import_model.py` through `MediaProcessRunner`, validates a staged blend file,
and publishes beside the requested destination. Native process ownership, timeouts,
memory limits and cancellation belong to Processing. External process/job memory is
returned separately from host observations through `ModelWriteResult.WriterMemory`.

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
