# Source-built validation and numeric animation-pointer patches

Upstream: [SharpGLTF v1.0.6](https://github.com/vpenades/SharpGLTF/tree/5153478a209ca2e276d8092f7166ff9d7ae4974f),
MIT, commit `5153478a209ca2e276d8092f7166ff9d7ae4974f`.
The imported closure is 118 Core files, two linked shared C# files, and five
original license/build/signing metadata files. `UPSTREAM.json` retains their
original hashes. The historical combined patch changes seven source files.
`PATCH.json` retains their original and patched hashes and the combined artifact
`patches/0004-preserve-camera-lens-validation.patch`.
The current bundle identity is
`multitool.validation.1.animation-pointer.2.camera.1.rest-matrix.1.animation-input.1`.
Its additional `0005` and `0006` patches apply to maintained extracted types,
with explicit maintained-source bases and separate hashes; see below.
The earlier `patches/0001-validate-all-skin-sets.patch` and
`patches/0002-validate-skin-sets-and-numeric-animation-pointer.patch` are retained
unchanged.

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

The skin correction does not prune, normalize, reorder, or resample source data.
It leaves strict validation enabled and changes no animation, matrix, scene,
rendering, or serialization code. `TryFix` sanitization and other upstream
capabilities and limitations remain outside that correction.

## Numeric animation pointers

`Schema2/gltf.Animations.cs` adds
`Animation.DangerousCreatePointerChannel<T>(string, IReadOnlyDictionary<float,
(T TangentIn, T Value, T TangentOut)>, bool verifyBackingFieldExists = true)`
for `float`, `Vector2`, `Vector3` and `Vector4`. It uses the existing numeric
`SetCubicKeys` implementations and writes `CUBICSPLINE`; `Vector4` receives no
quaternion normalization or hemisphere changes. The existing setters zero only
the unused first incoming and last outgoing derivative, without modifying the
caller dictionary. Existing STEP/LINEAR pointer and node-channel APIs are unchanged.

Backing-field verification runs before sampler, channel or accessor allocation
and retains the existing explicit opt-out. It recognizes schema defaults when
their enclosing object exists, even if serialization omits the final property.
Missing intermediate objects fail. This verification is not a property-mutability,
numeric-range or complete pointer-conformance check; callers must admit the
target and values. The inherited `/extras/` exception remains application specific.

`Schema2/gltf.ExtensionsFactory.cs` adds
`ModelRoot.UseAnimationPointer(bool required = true)`. Requiring
`KHR_animation_pointer` is explicit caller policy; the ratified extension allows
optional use. `false` declares optional use without removing an earlier requirement.
Creating an ordinary or cubic pointer channel alone does not change required
extension policy. The method does not create backing objects or validate targets.

The same file adds `ModelRoot.UseExtension(string extensionName, bool required = true)`
for exact names in `ExtensionsFactory.SupportedExtensions`. An unknown name fails
before either support list changes. This is explicit caller policy for an emitted
extension; it neither creates backing objects nor requires unrelated extensions.
Optional declarations never remove an earlier requirement. Serialization still
discovers actual extension use from the document's objects.

`Schema2/gltf.MaterialsFactory.cs` adds `Material.EnsureSpecularExtension()` and
`Material.EnsureEmissiveStrengthExtension()`. They reuse existing extension objects
or create objects with schema defaults, preserving the PBR object, factors,
channels and texture bindings. `Schema2/gltf.MaterialChannel.cs` adds
`MaterialChannel.EnsureTextureTransform()`, returning the existing transform or
an identity transform without replacing the texture binding, image, sampler,
texture coordinate or coordinate override. A missing texture binding fails
without allocation. Direct `TextureInfo` callers already have the public
`UseExtension<TextureTransform>()` API.

These ensures retain empty extension objects so default-valued fields remain
valid pointer targets. They do not change existing setters' default-removal
behavior; callers ensure backing objects after setting static factors and
transforms. No fake nondefault factor or serialized JSON rewrite is needed.

`SharpGltfAnimationPointerPatchTests` covers strict serialization and reload of
numeric cubic tuples, non-unit Vector4 values, explicit required/optional policy,
material and extension defaults, absent backing objects, malformed paths and the
explicit verification opt-out. The fixtures include base-color RGBA, emissive RGB,
emissive strength, specular RGB and texture-transform offset/scale/rotation paths.
Additional cases create default extension targets through the new APIs, round-trip
their required policies, preserve existing material and texture state, and reject
missing bindings or unknown policy names without mutation.
These tests inspect stored keys and channel JSON; they do not use the upstream
cubic runtime sampler as a fidelity oracle. Execution receipts belong to the
integrating change; adding tests does not establish consumer or GPU acceptance.

## Build and compatibility boundary

`SharpGLTF.Core.csproj` compiles the original checked-in C# sources and generated
schema classes for `net10.0`, plus `Shared/Guard.cs` and `Shared/_Extensions.cs`.
That target needs only the framework and no runtime packages. The wrapper does
not execute the upstream multi-target project or inherit Shared's license,
authorship, nullable defaults, version, or application build configuration.
Explicit compile exclusions prevent design-time `obj`/`bin` files beside the
original project from entering this assembly. Other upstream target frameworks
are retained as source metadata but have not been built by this candidate.
The wrapper retains assembly version `1.0.0.0` and file version `1.0.0.1` for the
existing compatibility boundary. Its informational version now includes
`multitool.validation.1.animation-pointer.2.camera.1.rest-matrix.1.animation-input.1`, identifying the maintained
bundle. The existing notice-copy rule includes every patch artifact, the current
manifest and this description in build/publish output.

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
separate correction and compatibility check. The skin-only patch artifact remains
unchanged; the current combined artifact also declares the numeric pointer,
backing-object and explicit extension-policy API deltas.

Verify `UPSTREAM.json` and the patch before changing the upstream baseline.
Review the patch against the exact new upstream code, preserve the original
license, and advance the explicit patch identity. Rerun strict positive and
malformed-input cases, direct and transitive dependency-resolution checks, and
the downstream scene fidelity/conformance gates. Do not replace this source
with a same-version local package or silently override an installed NuGet DLL.

## Camera source validation

`Schema2/gltf.Camera.cs` validates the serialized double fields directly instead
of narrowing them through the float projection-helper properties. This retains
close clipping planes, tiny positive values and all finite schema-valid lenses.
Orthographic magnitudes must be nonzero; their sign is not a required restriction.
Perspective absence of aspect and far plane remains distinct from supplied values.
Public float projection APIs are unchanged. Imported MIT ownership is unchanged.

The earlier combined `0003` patch remains intact. The `0004` patch includes it plus
this validation correction. Media camera tests cover strict serialization/import
without float loss and retain rejection of required-invalid source values.

References: [perspective schema](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.perspective.schema.json),
[orthographic schema](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.orthographic.schema.json).

## Unchanged matrix defaults during animation

`Schema2/NodeCurveSamplers.cs` returns `TargetNode.LocalTransform` directly when
the selected animation has no translation, rotation or scale sampler for that
node. Previously, `GetLocalTransform` always decomposed the node's stored matrix
and reconstructed TRS, even for unrelated, morph-only or property-only clips.
That could change unchanged local matrices and coordinate parents. Nodes with
any actual TRS sampler retain the existing component-sampling path.

Owner commit `afb7128b4ba858717f26236b25b2dc619f32acae` extracted this type from
upstream `Schema2/gltf.Node.cs`. Consequently,
`patches/0005-preserve-unchanged-animation-rest-matrix.patch` is an incremental
patch against that maintained extracted file, not an upstream-applicable combined
patch. `PATCH.json.additionalPatches` records its exact base commit, source origin,
base Git-blob SHA-256, patched-file SHA-256 and patch SHA-256. Earlier patch artifacts
and `UPSTREAM.json` remain historical provenance and are unchanged.

`ModelGltfHierarchyLocalsTests` exercises encoded/reloaded matrices through
`GetLocalTransform` and `GetWorldMatrix` in unrelated clips, verifies that actual
TRS channels still animate, and checks reflected/rounded coordinate parents.
The tests and local certificates do not establish geometry or complete consumer
publication acceptance; execution results belong to the integrating receipt.

## Opt-in animation input storage

`Schema2/ModelRoot.cs` adds `AnimationInputBufferFactory`, an optional
`Func<IReadOnlyList<float>, BufferView>` callback. Null preserves the existing
independent allocation path. `Schema2/AnimationSampler.cs` invokes an installed
factory before allocating an input accessor. It checks the returned view's model
ownership, exact checked `count * 4` byte length, zero stride and absent target.
An invalid result fails before accessor allocation; any objects allocated by the
callback itself remain the callback owner's responsibility.

The factory supplies complete, exact Float32 timestamp bytes. The sampler creates
a distinct `Animation.Input` accessor with the existing format and bounds update,
without copying over factory-provided storage. Accessor, sampler and channel
identity remain separate even when inputs share a view. Output allocation,
interpolation and cubic endpoint handling are unchanged. The hook itself neither
searches existing graph objects nor removes accessors, buffers or views.

This is an explicit graph-construction contract: the caller owns exact-byte
comparison, copied storage, cancellation during factory work and clearing the
callback after exclusive construction. Returned storage must remain immutable.
The hook does not retain input collections, introduce global cache state, or
serialize its callback. Synchronous upstream bounds calculation retains its
existing cancellation boundary. Callback failures propagate to the constructing
caller; this hook does not publish files or change writer cleanup.

`patches/0006-enable-animation-input-buffer-factory.patch` applies to the maintained
source at `e36007f669fd3b4bfd74da7c166aba4f4c0e9164`, after the owner extraction of
`AnimationSampler.cs` and `ModelRoot.cs`. `PATCH.json.additionalPatches` records
the base Git-blob hashes, patched-file hashes and patch hash. It is not represented
as directly applicable to the unsplit upstream sources. Previous artifacts and
`UPSTREAM.json` remain unchanged. Tests and execution receipts belong to the
integrating writer change; the hook alone establishes no size or fidelity result.
