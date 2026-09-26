# SharpGLTF Core with maintained Multitool patches

This directory contains source from SharpGLTF Core 1.0.6, upstream commit
`5153478a209ca2e276d8092f7166ff9d7ae4974f`, by Vicente Penades. The original
[MIT license](upstream/LICENSE) applies to the imported source. It is not
relicensed under the parent repository's 0BSD license. `UPSTREAM.json` records
the exact upstream Git blob identity and SHA-256 of every imported file.

Multitool contributors modified four source files listed in `PATCH.json`:
`Schema2/gltf.Accessors.cs` and `Memory/MemoryAccessor.Validation.cs` validate all
numbered skin attribute sets; `Schema2/gltf.Animations.cs` adds numeric cubic
animation-pointer channels; and `Schema2/gltf.ExtensionsFactory.cs` adds an
explicit caller policy for requiring the pointer extension. These modifications are provided
under the same MIT terms. Build integration and test files identify their separate
Multitool authorship. The complete original source and the explicit patch remain
reviewable; no modification is represented as an official upstream release.

The source-built assembly keeps the upstream `SharpGLTF.Core` name, assembly
version `1.0.0.0`, and public-key token `6f8b67557d279fe6` solely for compatibility
with existing public Toolkit/Runtime 1.0.6 assemblies. Upstream includes its signing
key in the pinned source. This candidate is distinguished by file version
`1.0.0.1` and informational version
`1.0.6+multitool.validation.1.animation-pointer.1.upstream.5153478a209ca2e276d8092f7166ff9d7ae4974f`.
The wrapper is not packable and introduces no private NuGet feed or publication.

The project copies this notice, original license, provenance manifest, patch
description, and maintained patch artifacts to build and publish outputs under
`notices/SharpGLTF.Core/`. Application adoption and final bundle verification are
separate acceptance steps. `PATCH.json` identifies the current combined artifact,
`patches/0002-validate-skin-sets-and-numeric-animation-pointer.patch`; the original
skin-only artifact remains available for review.
