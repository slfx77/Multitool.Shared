# Blender importer package contract

The export design uses `ModelDocument` as its sole intermediate model. Blender
and GLB are independent final outputs. The current Blender writer still uses a
ZIP for the document and for Blender construction data such as material bindings,
deformation weights and animation curves.

For new exports, the Blender worker reads the model name, source format, source
identity and ordered scene definitions from the serialized `ModelDocument`.
The job manifest signals this with `readDocumentSceneHeader`. Scene extras keep
their original JSON text. Historical and explicit inspection packages carry
these fields in the manifest.

With `readDocumentGeometry`, the worker reads each primitive's positions,
normals, vertex colors, all UV sets, authored tangents, triangles, polygon corners and point
indices from the same document. It decodes each primitive once. Repeated mesh
instances reuse those buffers during construction. An explicit primary color
attribute can override vertex colors, so the writer sends its projected colors.
UV sets keep their original order and each tangent keeps its XYZ direction and W handedness.
Earlier worker packages can supply additional UV sets and tangents as explicit streams.

The C# records in `Slfx77.Multitool.Media.Blender/Package` are the
authority; the names below are their camelCase JSON names, nulls omitted.

The experimental direct bone-action format uses semantic `packageVersion` 20,
`packageType` `multitool.blender-direct-rig/1` and `evaluationVersion` 4.
Version 19 wraps the semantic manifest for paged transport. Each entry in
`directRigs` carries one skin's measured edit-bone rest matrices and its actions
in original clip order. The importer writes editable pose-bone F-curves at the
source knots. The normal Granny 2 skin writer attempts this representation first
and can fall back to matrix controllers.

Top level: `packageVersion` (2 static; 3 bind projection; 4 native numeric animation;
5 retained extended facing; 6 native typed facing; 7 reflected faces; 8 palette native targets;
9 hidden node rest; 10 cameras; 11 source transmission; 12 all-original-animation metadata;
13 explicit per-node direct matrix hierarchy layout with complete indexed bounds;
14 mandatory complete actual stored rest/helper bounds for every skin;
15 original normal-influence corner transport through saved native skin graphs;
16 exact measured evaluated output root shared by every guarded skin;
17 measured true-rest channels; 18 independent clearcoat with constructionVersion naming its unchanged 2-17 protocol;
versions 5 through 16 require `evaluationVersion` 2, 3 or 4, with 13 through 16 requiring 4), `name`, `sourceFormat`,
`sourceIdentity`, `units{metersPerUnit, provenance, evidence,
declared}`, `basis{up, forward, right, handedness, normalizedByReader,
provenance, evidence, declared}`, `root{matrix[16], scale,
metersPerUnit, optionScale, rotation}`, `layerSelection{mode, ids}`,
`defaultScene`, `scenes[]{name, rootNodes, extras}`, `nodes[]`,
`meshes[]`, `materials[]`, `images[]`, `samplers[]`, `skins[]`,
`layerSets[]`, `nativeStates[]`, `animationCount`, `fidelity[]`,
`extras`. Versions 2 and 3 count animations but carry none. Version 4
requires `animations[]{sourceIndex,name,durationSeconds,channels,extras,metadata}`.
Version 12 carries every original clip in `animationSources[]{sourceIndex,name,
outputAnimationIndex,metadata,extras}`, ordered by source index, including clips without numeric
playback. A nonnull output index addresses the executable `animations` array exactly. These
records persist once on the scene as `mt_animation_sources`; absent numeric clips create no action.
Each channel retains `sourceDomain,sourceTrack,node,property,componentOffset,
width,interpolation,times,values` and optional `segmentInterpolations`
(one STEP/LINEAR/CUBICSPLINE policy per key interval). Times and values are
scalar f32 streams; cubic values are key-major incoming/value/outgoing triples.
Rotation channels may declare `rotationCurve: ComponentPolynomial` to retain
raw spline amplitudes and signs; the native control curve must remain safely
nonzero before Blender normalizes it. Ordinary quaternion channels retain
their separately certified component-LINEAR/STEP policy. The writer keeps key
signs continuous across adjacent-Float32 LINEAR bridges (each Loop wrap from -q
back to q reverses the sign of the later key and every key after it, so
successive wraps alternate), so neither check exempts a bridge; the writer's
BlendAnimationQuaternionDomain repeats both checks on the same keys before it
publishes a package, and a C# test binds its proof budget, depth limit and
refusal messages to the constants and PackageError literals in this file.

Every buffer is a stream manifest `{path, componentType, components,
count, byteStride, byteLength}` naming a little-endian zip entry
`streams/mesh_MMMM_prim_PPPP.<name>.bin`; the names are `position`
f32x3, `normal` f32x3, `color` f32x4, `uv{k}` f32x2, `tangent`
f32x4, `indices` i32, `faces.sizes` and `faces.corners` i32,
`points` i32, `skin.joints` i32xN and `skin.weights` f32xN,
`morph_TTTT.positions|deltas|normals|tangents` f32x3 and `attr_AAAA`
(the attribute's own component type and stride). Images are entries
`images/<sha256>.<ext>` named by `images[].path`.

Every enabled affine render-state blend carries
`materials[].renderState.blend.display{family, fit{kind, x1, x2, xa, tmax,
frac, guard}, bound, lit{form, p, s, mmax, tmax, q, r, m, tau, mAlpha,
tauAlpha, bound}}`
(members a form does not use are omitted; `bound` is the display error
bound per channel in [0, 1] units, the planned row's observed error).

The members `payload`, `extras` and `details` hold verbatim JSON; the
manifest parser keeps their exact text (member order, escaping and number
spelling) and the custom properties store that text unchanged.

Enum values are the shared contract's member names and are matched
case-insensitively. Matrices are 16 numbers in System.Numerics row-major
(row-vector) order and are transposed into mathutils' column-vector
convention.

Blender representation
----------------------
* One empty `mt_root` carries the units/basis root matrix; every scene
  object descends from it. The scene stays metric at unit scale 1.0.
* Every node is an object with real parenting under `mt_root`. A node
  whose mesh has exactly one primitive, no skin and no shear becomes that
  primitive's mesh object; any other node is an empty with one child object
  per primitive. Static v2/v3 shear uses the children's
  `matrix_parent_inverse` residual. V4 plain matrix-only nodes instead
  retain their complete local matrix on their own `matrix_parent_inverse`
  with identity TRS, including when the node owns a single mesh primitive.
  Skinned primitive objects are parented to the
  root with an identity transform, because the skin ignores the node's own
  transform.
* Meshes: one datablock per document primitive, shared by every node that
  instances the mesh. Blender vertices are the used source points when the
  primitive declares point indices (n-gons welded), else the primitive
  vertices. UV maps `uv{k}`, the `Color` attribute (BYTE_COLOR for
  eight-bit sources, FLOAT_COLOR otherwise), custom normals plus the exact
  `mt_source_normal` corner attribute, `mt_source_tangent` and every
  attribute stream as `mt_attr_<name>` are written with `foreach_set`.
* Skins: one armature per skin under the root; each bone's rest is the
  rigid part of the bind pose, and each pose bone copies its joint node
  object's world transform (or that of a helper empty carrying the
  non-rigid remainder) through a world-space COPY_TRANSFORMS constraint, so
  the deformation is joint_world x inverse_bind as the source defines it.
  Influences become vertex groups with N weights per vertex. Version 3
  bindProjection records supply Float32 bone rests and double source joint
  worlds; they omit the bind remainder deliberately. Every affected static
  instance must pass a measured output-space dependency-graph check before
  save. This does not establish posed fidelity or saved-file readback.
  V4 full affine helpers use `H = inverse_bind x R` from the actual stored
  bone rest `R`; COPY_TRANSFORMS retains shear, and singular binds use a
  finite identity display rest. Native Float32 storage still rounds these
  matrices. Identical shared group palettes are reused; different palettes
  receive isolated mesh data before their original weights are written.
  V4 source-point welding requires exact agreement in base positions,
  stored POSITION morphs and original ordered joint/weight lanes, including
  zero-weight lanes; coincident positions with different point IDs stay distinct.
* V4 numeric actions use 32 frames per source second, independent scalar
  channels and free cubic handles only on cubic intervals. Matrix channels
  address `matrix_parent_inverse`; each clip has actions for every globally
  animated object and shape-key owner, with explicit rest keys for absent
  channels. The first clip is active; all clips persist as fake-user actions
  on muted NLA tracks.
* Materials are node graphs compiled from the exact render state and the
  ordered texture layers. Blender composites a blended surface as
  `E + T * Cd` (an emission or scaled lit term plus a Transparent BSDF) in
  scene-linear light and cannot read the destination (measured on the
  2026-09-25 hop F render), while a render-state blend is the source
  framebuffer's equation on display-encoded values (reverse-engineered for the
  Fallout: New Vegas PC runtime: no sRGB write or read; an 8-bit target
  clamping each blend with HDR off, an FP16 target clamped once for display
  with HDR on; not established for Xbox 360 or PS3 framebuffers). So an enabled
  affine render-state blend draws the display-space fit its
  `renderState.blend.display` record declares: per channel, E and T are
  display-space fits of the source's result, computed from the same compiled
  terms evaluated on the display-encoded source (exact where that result is
  affine in the linear destination, otherwise a one-node, two-node or
  saturation-anchored two-node interpolation, the transmission up to the
  record's tmax), and a lit surface whose record carries a lit curve draws
  `m(As)` times the lit closure (two Mix Shader factors, so m reaches 2)
  plus a Transparent BSDF of `tau(As)`, blind to the lit color: a tabulated
  curve, or the generic `linear` one (`(m + mAlpha As)^p`, `(tau +
  tauAlpha As)^p`: the equation's own source scale and transmission raised
  to the exponent the writer chose by its grid-measured lit bound). A color
  component above 1 always arrives through Value nodes, never as a socket
  default. The writer chooses the fit and reports its display error bound in
  the fidelity rows; a package whose enabled affine render-state blend lacks
  the record is refused. Portable Blend and Additive alpha modes (no render
  state) keep glTF's own linear `E + T * Cd`. Alpha tests mix toward a
  transparent branch, and culling follows cull mode, front face and stencil
  draw mode (culling Blender's front faces reverses the primitive's
  winding). A material gets one datablock per vertex-color variant its
  primitives need (BYTE_COLOR versus FLOAT_COLOR storage, gamma versus
  linear multiplication); `mt_vertex_color_variant` names it.
* Images retain a canonical `CHANNEL_PACKED` datablock. A separate cached
  `PREMUL` interpretation is used only for declared premultiplied color
  samples whose own alpha feeds a portable Blend/Additive base-color path,
  without an active alpha test or affine render-state blend. Disabled
  render-state blends, explicit source layers, opaque materials, data and
  non-base color samples
  retain stored channels. The payload descriptor takes precedence over
  the source descriptor. Each document image can serve both interpretations
  without mutating other materials; payload extraction is shared, source
  identity and metadata are retained on both datablocks, and bytes and
  shader blend equations remain unchanged. PREMUL fidelity rows remain
  Degraded with a 1/255 color allowance and unknown observed error until
  rendered texel and filtering measurements establish a bound.
* Billboards are constraints toward the `mt_billboard_target` empty. A camera-facing node (a typed
  billboard, or a legacy presentation billboard) is a controller object that keeps the node identity
  (`mt_node_index`), its exact source transform (decomposed for a node without authored TRS, in every
  package version) and every action, and never a constraint or geometry; its presentation child
  `<name>.mt_facing` (`mt_facing_node_index`) holds the facing constraint, preceded by a
  `COPY_LOCATION` offset constraint in `mt_root`'s custom space toward the empty `<name>.mt_anchor`
  (`mt_anchor_node_index`, under `mt_root` at the document-space anchor) when the billboard declares
  a nonzero anchor, and a constant pivot empty `<name>.mt_pivot` (`mt_pivot_node_index`) under that
  child carries a nonidentity pivot or shear residual in its never-animated `matrix_parent_inverse`.
  The node's children and primitives hang below. Blender evaluates the animated basis, then the
  constraints, and descendants read the constrained world, so native actions compose with camera-facing
  presentation without replacing either.
* Layer sets are collections `mt_layer:<id>` nested by node ancestry;
  visibility follows the manifest's layer selection.
* Every datablock carries `mt_name`; native state is `mt_native`
  (verbatim rows) on the element it describes.

Requires Blender 5.0 or newer (checked before any bpy data call).
