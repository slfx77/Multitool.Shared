# glTF intermediate boundary

`ModelGlbWriter` implements `IModelWriter` for registration in the existing
`ModelWriterRegistry`. Preflight accepts no writer-specific options and opens no
tools. Planning binds the original document, common options and environment;
writing skips existing destinations before pixel processing, prepares selected
content, then uses the existing `GltfExporter` for one atomic publication.
The implementation builds in Release and passes 433 affected Media checks
at `1154f77`, including actual GLB readback; consumer adoption and full
source-fidelity gates remain open. Exact source and receipts are in WORKING-STATE.

`ModelGltfAdmission` combines typed geometry/material limitations and metadata-only
image recipes. `ModelGltfLowering` resolves the exact planned feature keys,
retains original node identities for standard TRS/morph animation and skin
palettes, and emits only selected geometry and sampled output images/samplers.
Layer defaults, explicit selections and compatible per-layer scene alternatives
are supported; conflicting internal hierarchy variants remain unsupported.

The image workspace accounts for all retained input payloads, prepared PNG copies,
cached RGBA and active conversions under a default 512 MiB image budget. This is
separate from the operation's process-memory gate. Required DDS/TGA pixels are
shared with normal conversion and color measurements; PNG decoding stays lazy.
PNG channel rewriting supports up to eight bits per channel; sixteen-bit PNGs
remain byte-preserved but cannot yet supply rewritten normal maps. Stored-value
vertex/texture multiplication measurements do not establish complete lighting,
filtering or rasterized interpolation parity.

Bounded root carriers retain explicit `SceneSourceProvenance`, units, basis,
source/selected layers, render limitations and fidelity. Arbitrary source extras,
native payloads and opaque identities are excluded. Matrix/Granny animation,
nonportable rest transforms, source layer baking, several alpha rules and known
texture-transfer mismatches require further integration; the
writer rejects them before publication. Existing viewer/capture paths remain.

Ordinary `SceneMaterial.TransmissionFactor` and the independent linear-red
`TransmissionTexture` round-trip through `KHR_materials_transmission`, preserving
sampler, coordinate-set and transform identity. They require a lit material;
Core rejects incompatible unlit declarations rather than discarding the extension.

For admitted source RGB blends, `ModelGltfBlendPlan/Preparation` creates separate
materials when primitive colors differ. Separable unlit contributions use emission
plus background transmission with unit transmission, unit IOR, zero roughness and
zero specular. Derived squared-color, color-times-alpha and inverse-alpha PNGs share
the bounded image workspace. Lit or nonseparable vertex contributions use the
explicit degraded brightness-alpha fallback. Existing public additive preparation
keeps its behavior. Metadata-only planning leaves blend preparation pending.

The resulting blend rows remain Degraded until renderer parity is measured.
Stored-texel quantization is measured separately; it is not a bound on nonlinear
filtering, mip generation or final output. Source framebuffer alpha, output clamping,
sorting and repurposed color storage remain explicit limitations. The native renderer
does not yet support transmission and refuses it during capability admission.

The internal `ModelGltf*` components prepare the exact `ModelDocument` source
form for the model writer. They are separate from the legacy builder entry point:

- `ModelGltfCoordinates` plans output scale and coordinate parents while preserving
  original node indices and separate scene membership.
- `ModelGltfPrimitives` composes geometry and explicit primary-color preparation.
  `Plan` reads source values without allocating output geometry. `Apply` preserves
  vertex order, triangles, UV sets, tangents and every skin influence, measures
  normalization/morph error, and clears source-only declarations from the derived
  primitive. The source document remains unchanged.
- `ModelGltfWinding` coordinates clockwise-front declarations with writer output:
  it reverses triangle corner order per affected primitive while preserving
  authored normals, tangents, morphs and influences. Flat normals derive from the
  corrected faces. Coordinate-parent reflection stays separate. Isolated material
  lowering still refuses clockwise fronts; unsupported stencil orientations and
  front/all-face culling remain explicit limitations.
- `ScenePrimitive.PrimaryColorAttributeIndex` identifies an exact source stream;
  duplicate names and semantic labels do not choose it. sRGB RGB becomes linear
  FLOAT color, with alpha unchanged. Storage conversion and material-dependent
  shading fidelity have separate rows; the latter remains pending until measured.
- `ModelGltfImages` admits original PNG, supported DDS/TGA and explicit standard
  or produced payloads. PNG preservation keeps the encoded bytes. DDS/TGA pixel
  preparation is separate from encoding so material work can reuse decoded data.
  Unsupported layouts, precision or display rules do not produce placeholder
  images. Normal-Z reconstruction uses its typed source declaration and records
  measured quantization error. Produced payloads do not establish equivalence
  to the original, and omitted authored mips have no assumed regeneration bound.
- `ModelGltfNormalMaps` flips declared negative green and packs an explicitly
  selected scalar companion into alpha. Both images must have equal dimensions
  and the same sampler, effective UV set and transform. Inputs are data samples,
  with no color transfer. The caller must bind the result to both the normal and
  specular slots; channel packing alone does not implement that material wiring.

Preparation budgets include retained inputs and simultaneous output buffers;
the operation's memory gate still covers the surrounding process. Cancellation
returns no partial prepared result. The new writer composes these components;
richer material/animation fidelity and actual consumer integration remain outstanding. The
public `SceneGltfBuilder.Build` behavior remains unchanged. Current source and
verification are recorded in [WORKING-STATE.md](../../../WORKING-STATE.md).

`GltfDocument` retains an application-assembled SharpGLTF `ModelRoot`, source
labels, and the rendering intent already applied by its adapter. `GltfExporter`
owns final GLB encoding, stream ownership, cancellation checks and atomic file
commit. Source labels remain operation metadata; existing model extras and
extensions are serialized without replacement.

`GltfExportIntent.Interchange` remains strict: full matrix animation is rejected.
`InterchangeWithMatrixSidecar` explicitly retains a valid standard glTF bind pose
and all ordinary channels, with complete full-matrix channels in the same GLB's
version-1 `multitoolMatrixAnimations` extras and binary accessors. The sidecar
retains source clip/node indices, standard animation associations, original key
times, all sixteen matrix components, interpolation policies, duration and extras.
For `GRANNY2_QUADRATIC`, each track also retains its own `curveDuration`; this
terminal-knot interval is independent of clip playback duration. Other policies
retain their original metadata shape. It is embedded metadata, not a second file. Ordinary glTF consumers can display
the bind pose and play supported standard channels; full-matrix animation requires
the declared protocol. No TRS approximation or resampled replacement is generated.
Both interchange modes reject rest matrices that the standard glTF graph cannot
retain. Only `Viewer` may retain those rest matrices in `multitoolNodeMatrices`;
matrix-sidecar interchange never substitutes identity for a nonportable bind pose.
Existing Viewer/Interchange enum values remain 0/1; the new explicit mode is 2.

Applications can retain specialized graph adapters for source behavior outside
the normalized pipeline, including NMT's native pose, PS1 color and UV-animation
carriers, PS2 materials and cameras. AWE's supported ASE/OMT/Granny scenes use the
shared builder, with application metadata aliases for its retained viewer and
explicit compatibility paths for remaining source semantics. Consumer migration
and parity status are tracked separately in the application workflow ledger.
AWT's position-grouped normal smoothing now resides in `GltfNormalSmoother`;
applications choose when to invoke it. Their render backends remain local. This
is a glTF intermediate, not the eventual Core format-neutral mesh contract.
M2.1 and full exporter consolidation remain outstanding.

`SceneAdditiveInterchange.Prepare` is an explicit preparation step for normalized
`ModelDocument` interchange exports. It validates the source, changes additive
materials to BLEND, and bakes base-texture alpha as max(R,G,B), ignoring original
alpha as the existing AWE export approximation does. The source snapshot remains
unchanged for native preview. Original images keep their indices and bytes;
derived images are appended and shared only by equal original image indices,
independent of duplicate labels. Every authored lower mip is baked independently;
partial chains remain partial. Other surface channels, samplers, coordinate sets,
metadata, scene structure, skins, clips and diagnostics retain their source values.

Derived material/image extras append `multitoolAdditiveInterchange`, containing
recipe `additive-brightness-to-alpha-v1` and `sourceMaterialIndex` or
`sourceImageIndex`. An occupied reserved key is rejected rather than overwritten.
An already portable scene is returned unchanged after validation. Cancellation is
checked through source traversal, image decode/encode and pixel processing; no
partial snapshot is returned. The one-argument PNG baking method remains available
for existing callers and delegates, alongside its cancellation overload.

Preparation adds O(M + I) reference bookkeeping for M materials and I images,
plus copied root collection references, derived encoded bytes and provenance.
Each distinct referenced additive image and authored mip is processed once.
Pixel work is O(P) for P decoded pixels, in addition to ImageSharp decoding and
encoding costs; peak processing storage includes one decoded level and encoder
buffers. Original encoded images and immutable child scene contracts are shared.
These are source-reviewed complexity bounds, not allocation measurements.

The writer treats the graph as caller-owned. Do not mutate it concurrently with
encoding. Stream export can leave partial bytes after cancellation or failure;
`leaveOpen` controls stream ownership on either outcome. File export writes a
unique temporary file beside the target, flushes it, checks cancellation, then
renames it. Existing files are replaced only when `overwrite` is explicit.
Cancellation cannot interrupt SharpGLTF's synchronous CPU work between stream
operations, nor undo a completed atomic rename.

The writer implementation was authored for this shared boundary; no native
parser or renderer was copied. The owned AWT smoothing extraction and its 0BSD
disposition are recorded in [NOTICE.md](NOTICE.md). SharpGLTF retains its own MIT
terms; this project references the repository's maintained source-patched Core.

`GltfNormalSmoother` preserves the donor's per-primitive grouping, 1024-unit
position quantization, duplicate-vertex weighting, and 0.001 cancellation-length
threshold for opposing normals. It only mutates normal accessors. Each mesh,
primitive, group and vertex loop observes cancellation. Cancellation can leave
partial normal changes; a `finally` refreshes bounds after any writes so the
accessor remains consistent. That SharpGLTF bounds refresh is synchronous and
cannot be interrupted. Callers must retain exclusive graph access through the
complete operation. Smoothing takes O(V) expected time and O(V) temporary storage
for a primitive with V vertices; no smoothing groups cross primitive boundaries.

Complexity review: let `G` be the assembled graph and buffers, `B` the encoded
byte count, and `L` the output path length. Graph storage remains owned by the
caller. `GltfDocument` construction is O(source-label length) validation with
O(1) retained references. `Write` uses O(1) wrapper storage plus symbolic
`T_SharpGLTF(G)`/`S_SharpGLTF(G)` and destination I/O; it does not claim constant
total memory for the external encoder. `Encode` adds O(B) memory and copying.
`Save` adds O(L) bookkeeping plus external filesystem encoding/flush/rename
costs, and O(B) temporary disk storage. Filename validation is O(L) time/space.
Stream forwarding is O(1) local overhead per call plus destination costs.
These are source reviews, not empirical throughput or allocation measurements.

Focused tests round-trip an independently constructed GLB containing a node
hierarchy, skin, morph target, transform and morph animation, unlit extension,
and native root/material/animation extras. Other tests cover transferred and
retained stream ownership, cancellation during writes, existing-file protection
and invalid output names. Application corpus/GUI validation remains separate.
