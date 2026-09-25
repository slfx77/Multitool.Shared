# Source-built validator candidate

Upstream: [SharpGLTF v1.0.6](https://github.com/vpenades/SharpGLTF/tree/5153478a209ca2e276d8092f7166ff9d7ae4974f),
MIT, commit `5153478a209ca2e276d8092f7166ff9d7ae4974f`.
The imported closure is 118 Core files, two linked shared C# files, and five
original license/build/signing metadata files. `UPSTREAM.json` retains their
original hashes. Only the two files below differ; the exact patch is
`patches/0001-validate-all-skin-sets.patch`.

## Correction

`Schema2/gltf.Accessors.cs` enumerates the entire contiguous, paired
`JOINTS_n`/`WEIGHTS_n` domain, validates every joint range and weight format/count,
and submits all nonzero-backed weight sets to the sum checker. Missing partners,
numbering gaps, mixed weight encodings, and an all-zero domain fail validation.
Accessors without a buffer view contribute zero; no source buffer is changed.

`Memory/MemoryAccessor.Validation.cs` adds an internal collection overload that
concatenates one vertex's raw components from all sets and invokes the unchanged
raw sum predicate. The existing public two-accessor method remains present for
binary compatibility. Normalized unsigned bytes must sum to 255; unsigned shorts
must sum to 65,535. Floating-point values retain the upstream finite/range checks
and `2e-7 * positiveWeightCount` tolerance. Integer accumulators use `long` so a
large declared set count cannot wrap a rejected sum back to its expected value.
The helper allocates one checked-size row and one iterator per supplied set,
reuses them across vertices, and disposes every acquired iterator on failure.

The patch does not prune, normalize, reorder, or resample source data. It leaves
strict validation enabled and changes no animation, matrix, scene, rendering,
or serialization code. `TryFix` sanitization and other upstream capabilities and
limitations remain outside this correction.

## Build and compatibility boundary

`SharpGLTF.Core.csproj` compiles the original checked-in C# sources and generated
schema classes for `net10.0`, plus `Shared/Guard.cs` and `Shared/_Extensions.cs`.
That target needs only the framework and no runtime packages. The wrapper does
not execute the upstream multi-target project or inherit Shared's license,
authorship, nullable defaults, version, or application build configuration.
Explicit compile exclusions prevent design-time `obj`/`bin` files beside the
original project from entering this assembly. Other upstream target frameworks
are retained as source metadata but have not been built by this candidate.

In this isolated checkout, Media references the source project directly. Its
existing test consumer still references the official `SharpGLTF.Toolkit` 1.0.6
package, whose public `SharpGLTF.Runtime` 1.0.6 dependency resolves Core to that
same project. NuGet's restored assets and lock files identify Core as `Project`,
not a simultaneous package dependency. A compatibility test calls Toolkit's
`SceneBuilder.ToGltf2`, checks the returned schema type's actual assembly,
requires a single loaded Core assembly, and verifies the assembly token plus
explicit patch versions. Existing Media tests exercise the unchanged exporter.

This delivery is source-project use only. Media's `GenerateNuspec` boundary
rejects packaging while it references the patched Core project. It must not
publish an artifact that advertises patched behavior but resolves the public,
unpatched `SharpGLTF.Core` 1.0.6 package. A future packaging design must supply and
validate the patched dependency intentionally before removing this guard.

`SharpGltfValidationPatchTests` checks strict round trips for four, eight, ten,
and twelve influences; exact normalized integer sums and one-unit errors;
negative, nonfinite, excessive and incorrect extra-set weights; out-of-range
extra joints; formats, counts, missing partners and numbering gaps; source-byte
immutability; and the official Toolkit compatibility boundary. This is a
dependency candidate, not application adoption or renderer fidelity acceptance.
The separate scene-fidelity fixture suite and Khronos gate must be rerun against
the integrated source candidate before that exporter increment can be accepted.

## Maintained update procedure

### Known cubic sampling limitation

The pinned `Animations/CurveSamplers.Cubic.cs` runtime sampler passes derivative
tangents directly to the Hermite polynomial without multiplying by the adjacent
key interval. This disagrees with [glTF cubic interpolation](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#interpolation-cubic)
for non-unit intervals. The serializer retains the supplied derivative tuples;
the defect is in runtime evaluation, not their storage. Shared and AWE production
code do not call that sampler. `ModelGlbSourceCurveTests` evaluates reloaded output
tuples using the specified interval factors and independently asserts derivative
values, rather than relying on this helper as a fidelity oracle. This limitation
is unpatched; importing an upstream runtime sampler into playback requires a
separate correction and compatibility check. The skin-validation patch is unchanged.

Verify `UPSTREAM.json` and the patch before changing the upstream baseline.
Review the patch against the exact new upstream code, preserve the original
license, and advance the explicit patch identity. Rerun strict positive and
malformed-input cases, direct and transitive dependency-resolution checks, and
the downstream scene fidelity/conformance gates. Do not replace this source
with a same-version local package or silently override an installed NuGet DLL.
