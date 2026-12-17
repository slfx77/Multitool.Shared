# Exact model document JSON

`ModelDocumentJsonWriter.Write` writes UTF-8 to a borrowed stream. The version-one
envelope is `{"schemaVersion":1,"document":{...}}`. It preserves the model's source
domain; it does not perform renderer admission, apply units, lower geometry or
invoke an interchange writer.

Document properties use camel case. Lists preserve original order and identity,
including duplicate names. Null, empty and absent native payloads remain distinct.
Vectors and quaternions use `[x,y,z,w]` component order with the applicable length;
matrices use sixteen row-major numbers. Finite numbers round-trip, including signed
zero. Source attributes retain their declared component types, domains, strides
and complete base64 `data`, including padding and opaque floating-point bit patterns.

Images retain their original, standard and derived payloads, legacy PNG data and
authored mips. Native rows retain metadata and optional raw bytes. `hasRawContent`
distinguishes no retained block (`rawContent:null`) from an explicitly empty block
(`rawContent:""`). A dump never substitutes a hash for payload bytes. Source IDs,
occurrence IDs and paths are not replaced with aliases.

Billboards retain optional `lockedAxisFrame`, local `reflection`,
`planeFallbackCosine`, `unfacedDistanceSquared`, reader-supplied `planeFallbackEdge`,
and separate facing/schedule provenance and evidence. `NodeUp` and `CameraSwung`
are explicit roll declarations; raw numeric modes still infer no behavior. Document
`reflectedFaces` retains the source rule (`AuthoredFront` or `DrawnWinding`) and its
provenance/evidence. These are source declarations, not renderer acceptance. The
shared ideal-geometry evaluator consumes typed facing state; source arithmetic,
backend constraints, reflected culling and consumer integration require separate
validation. Unknown policy remains null, never a fabricated renderer default.

Metadata fields such as `extrasJson` and `payloadJson` remain exact strings, so
member order, duplicate members and original numeric spelling are retained.
Valid UTF-16 strings become normal JSON strings. A string containing an isolated
surrogate uses `{"encoding":"utf16le","codeUnits":"..."}` with exact little-endian
code units in base64 instead of silently replacing them during UTF-8 encoding.

Animation clips retain optional `clock`, `timing` and ordered `events`; transform,
morph and matrix tracks retain their optional controller `clock`. Missing clocks
and rate evidence remain null. Signed source times, zero-length intervals, duplicate
events and exact text survive without retiming, sorting or executing event commands.
The same exact-string encoding above applies to event text and timing evidence.

Transform tracks also retain `state` (`NotDriven`, `Constant` or `Keyed`), nullable
`staticValue` and nullable `spline`. NotDriven and Constant have empty ordinary
key arrays. A keyed static fallback remains separate from the original keys or
source curve; dumping never substitutes it for either payload.

A node built from linear-slot components (`SceneNode.LocalLinearTrs`) writes
`localLinearTrs` directly after `localTrs`, which is `null` for that node, and
before `restPoseProvenance`. Its members, in order, are `translation` `[x,y,z]`,
`rotationSlot` (the stored slot as sixteen row-major numbers, exactly as
authored) and `scale` `[x,y,z]`; `localTransform` holds their exact composite.
Every other node omits the member, so a document without linear-slot nodes
dumps exactly as before and `schemaVersion` stays 1. The numbers use the same
shortest round-trip Float32 spelling as every other value: an exponent uses an
uppercase `E` (`-1.5E-06`) and a negative zero is written `-0`.

An open-uniform clamped B-spline stores `degree` (zero through three),
`componentCount`, `controlPointCount`, signed `startSeconds`/`stopSeconds`,
`isQuantized`, `controlPoints`, `quantizedControlPoints`, `bias` and `multiplier`.
Float32 controls retain their exact finite scalar values. Quantized controls are
signed Int16 JSON numbers, including -32768; they are not replaced by dequantized
floats. The inactive control list is empty, and bias/multiplier are null for the
Float32 form. Both control lists use the existing bounded list serialization.
The source-state and exact-dump cases pass within the initial **171** successful
Core cases retained at Shared **3e74cb8** (implementation **5ea3657**). That run
also exposed two old billboard/basis expectations; their corrected
**16/16** rerun is recorded in [model export coordination](model-export-coordination.md).
These scoped checks do not claim application reader coverage or GLB B-spline
conversion.

Shared **328608f** retains Hermite/TBC source payloads. Transform and morph
tracks retain `interpolation` as `Hermite` or `Tbc` and preserve their ordinary
source `times` and `values`/`weights`. Hermite uses incoming/value/outgoing triples
with normalized-segment tangents; `CubicSpline` retains its separate per-second
tangent convention. A complete single Hermite key is a hold.

For TBC, nullable `tbcParameters` stores ordered rows with named `tension`,
`continuity` and `bias`. Nullable `tbcEndpoints` stores `startOutgoing` and
`endIncoming` vectors in normalized-segment units. Multi-key tracks require these
explicit endpoint vectors; a single-key hold may omit them. No engine boundary
rule is inferred. Parameters, tangents and key values preserve their exact finite
Float32 values, including signed zero, through the bounded converters.
Composition shares the immutable source payloads while rebasing target identities.
The dump does not lower curves into GLB or approximate unsupported quaternion TBC
as component interpolation. Separate GLB lowering converts supported source tangents
to per-second derivatives without rewriting the dump. Exact-dump, composition and
validation checks pass within the **108/108** scoped Core cases; writer and consumer
evidence remain separate in [WORKING-STATE](../WORKING-STATE.md).

Materials retain `renderState.blend` exactly as the reader declared it: the color and alpha
equations (each factor's constant, scale and input, the operation and the clamp flag) and
whether blending is enabled. The dump does not say in which color space the equation runs;
that is the source's semantics. For the Gamebryo PC source (BMT's NIF reader, the only current
producer of render-state blends; AWE uses `SceneBlendEquation` for texture layers only and NMT
declares none) the equation is the framebuffer blend on display-encoded values: the renderer
never enables sRGB write or sRGB texture reads and samples texture color raw; with HDR off it
blends into an 8-bit A8R8G8B8 target that clamps each blend to [0, 1], and with HDR on into an
FP16 target with no clamp between layers and one clamp for display. That model is
reverse-engineered for the Fallout: New Vegas PC runtime (2026-09-27; Fallout 3 PC and the GECK
cross-checked); it is not established for the Xbox 360 or PS3 framebuffers, which may blend in a
gamma or floating-point format. A consumer that
composites in scene-linear light converts instead of evaluating the equation on linear values;
the Blender writer's display-space fit and its reported bounds are described in the
Media.Blender README.

A material source with a layer stack writes `layerStack` as the last member of `source`, after
`clearcoatNormalScale`; a source without one omits the member. A texture layer writes
`coordinateGenerator` and `vertexFactor` after `clampResult` only when they are present, and then
`clampSample` only when it is true, both in `source.layers` and in the material's own `layers`
list, which repeats it. A document without stacks, generators, vertex factors or sample clamps
therefore dumps byte for byte as before and `schemaVersion` stays 1. Inside these members every
value is written, nulls included:
`layerStack` holds `layers` (each with `inputs`, `tint`, `normalScale` and `label`), `blends`
(`layerIndex`, `mask`, `channels`, `rule`, `sourceParameters`), `evaluation`, `opacity`
(`sourceLayer`, `vertex`, `remap`, `vertexShift`, `rule`, `sourceParameters`) and
`untypedFeatures` (`feature`, `description`). An input writes `role`, `sample` (`binding`,
`swizzle`, `value`, `valueSpace`), `normalEncoding`, `sourceSlot` and `mask`; a tint writes
`color`, `operation` and `vertexColor`; a mask writes `texture`, `vertex`, `detail`, `intensity`,
`remap`, `vertexShift`, `saturate`, `rule` and `sourceParameters`, each window as `low` and
`width`; a channel blend writes `channel`, `operation`, `scale` and `clampResult`; a
vertex selection writes `attributeName`, `firstComponent`, `componentCount`, `scale` and
`decodeSrgb`; a rule writes `id`, `provenance` and `evidence`; a source parameter writes `name`,
`value` (a round-trip JSON number) and `provenance`. A generator writes `kind`,
`vectorAttribute`, `vectorSpace` (`NodeLocalNormal`), `origin`, `vectorScale`, `screenScale`,
`projectionScale`, `texelSize`, `interpolation`, `staticAverageSample`, `staticAverageRule` and
`rule`. Enumerations are member names. [Layered materials](layered-materials.md) states the
semantics.

A material writes `blendAlphaCutoff` after `alphaCutoff` only when a Blend or Additive material
declares one, and then `maskEdge` only when it is `Exact`; its `renderState` writes
`backFaceLighting` after `viewDepthOffset` only when the rule is declared. A document that declares
none of them dumps byte for byte as before and `schemaVersion` stays 1.

Diagnostic messages preserve their raw/resource kind, original text or resource
key, and tagged immutable arguments. Numeric diagnostic arguments retain type and
value; floating-point arguments also retain IEEE bits, including NaN payloads.
Decimal arguments retain their four stored words. Temporal values retain ticks
and applicable kind/offset information. Enum arguments include their qualified
type, underlying scalar type and numeric value. No language catalog is consulted.

`ModelDumpOperation` composes source recognition, the existing memory gate and
`ModelReadLifetime` around reading and serialization. The original `ModelDumpRequest`
constructor retains its exact signature and requests pixel-free Inspection, with
metadata native retention by default or full retention on request. The overload
with a required `ModelReadPurpose` after the memory estimator accepts Inspection or
Conversion. Preview and undefined values fail at request construction, before
source opening, cache allocation, estimation or output work. Inspection requires
the reader's pixel-free capability; Conversion uses the ordinary recognized
conversion read and may decode or prepare image resources. Its caller-supplied
memory estimate must include those resources and companions under the same gate.
Purpose and native detail are independent; Conversion defaults to Metadata too.
All state returned by the reader is serialized for either purpose. The result carries
source coverage, completion, memory and cleanup accounting separately; it does
not retain the decoded graph. Source and companion owners remain with the caller
through execution and any failed-retirement recovery.

Existing calls and already compiled references retain the original constructor.
The bool/enum overloads can make an untyped positional `default` after the memory
estimator ambiguous; name `includeNative`, use a typed bool, or explicitly name the
purpose. This is not a claim of universal source compatibility for arbitrary callers.

A Conversion/Metadata dump can independently capture the source state supplied to
a package operation. Obtain it from a fresh reader invocation using the same exact
source occurrence, companions and reader options, then bind those inputs, the
executable/dependencies and dump bytes to the package verification receipt. Do not
extract this expected source dump from the package being checked. Retain the
separate Inspection/Full dump for the original inspection oracle. The read purpose
does not change the JSON schema, authorize export omissions or qualify saved-file
fidelity; independent resource and mutation checks remain required.

Serialization uses generated metadata with explicit converters, bounded string
and base64 segments, and a 64 KiB output buffer. The borrowed destination remains
open. Success flushes the complete envelope once. Failure or cancellation may
leave partial output; callers needing atomic files must stage their destination.
Cancellation arriving during retirement does not erase completed output, while
cleanup failures still produce a failure exit code.

Each write copies the generated context's default options to retain the declared
camel-case policy and complete converter registration, while keeping session state
private. Constructing a parameterless context does not apply those defaults.

The generator reports five `SYSLIB1225` warnings for unused reflection-style
metadata: the span-taking constructors of `SceneImagePayload`, `SceneAttributeStream`
and `SceneImageMipLevel`, plus `SceneImagePayload.Content` and
`SceneImage.LegacyContent`. Their explicit dump converters write the complete byte
payloads instead; deserialization is unsupported. This narrow generator limitation
does not justify changing public model constructors or omitting bytes. The focused
payload tests and reflection-disabled host test exercise the actual converters.
These five diagnostics remain visible rather than globally suppressed.

This is a write-only diagnostic schema. Serialization proves that the retained
document was emitted; reader completeness, rendered fidelity and export parity
require their separate acceptance checks.
