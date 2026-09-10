# Scene fidelity Media callable review

This review covers all 34 authored callables in the four `SceneGltf*` files
listed below, including unchanged bodies in those files. Exact inventory IDs
and declaration hashes are recorded in `reviews/scene-fidelity-media.json`
using the existing Core ledger schema. These are source-derived bounds, not
benchmark results or a renderer, conformance, or completed-export acceptance.

Inventory: `TestOutput/pending-scene-fidelity/reviews-v4/inventory.json`.
Inventory SHA256: `F153EBD71487A775DFD5A26DFCCFC1CCEDD02AE182675F270ADAFD12D7DB9BDA`.

| Source file | Callables | Raw file SHA256 |
| --- | ---: | --- |
| `src/Slfx77.Multitool.Media/Models/SceneGltfAnimationBuilder.cs` | 8 | `34A36251D1FEF4C71A76EBAC7E6726152796BC0EE6520D646F0906052F383982` |
| `src/Slfx77.Multitool.Media/Models/SceneGltfBuilder.cs` | 18 | `2993A33A708305C0C1C98B05CF7B9561D577A3E5D8B91E9801A5E6ED44DD682B` |
| `src/Slfx77.Multitool.Media/Models/SceneGltfMatrixAnimationBuilder.cs` | 4 | `6A4DE66747DF7730686FD30FCAEA0F36D8A407E86834C8856E770A5B73156C04` |
| `src/Slfx77.Multitool.Media/Models/SceneGltfSkinBuilder.cs` | 4 | `C0584456D41CDB91F75CFE8F265EC9D48A33426194BC6AE8B30151B0BA38FD0D` |

## Cost conventions

Successful completion, or the prefix executed before failure/cancellation, is
the unit of work. Fixed-size vectors, quaternions and 4x4 matrices have constant
component counts. Scene-owned arrays and their read-only wrappers have O(1)
Count/indexing. The `IReadOnlyList` interface alone does not establish that
property: generic helper bounds explicitly add caller access work R and peak
storage S_R. `Keys<T>` and `CubicKeys<T>` additionally charge every read callback
and the retained size of its result; a morph-weight vector is not constant-size.

`IntArray` charges caller enumeration, Current/MoveNext and disposal work
E_enum and peak S_enum separately from its own O(n) materialization. Custom
enumeration or indexed reads may block, allocate, throw or fail to terminate;
finite stable input and returning callbacks are necessary for a finite bound.
No helper calls an external decoder, renderer or GPU. The only stream created
here is a MemoryStream over owned hierarchy JSON bytes; the schema reader's
external-resource resolver rejects requests instead of reading a file.

Auxiliary space includes newly retained graph objects, binary buffers, copied
images and JSON output. Preexisting immutable input is excluded. Temporary
dictionaries, sorted key arrays and serialized copies are included even when
later discarded. Allocation, GC, JIT and exception-stack handling are separate
runtime effects; live-storage bounds do not predict GC's process working set.

SDK collection append costs are amortized. A single append can grow an existing
buffer, view, accessor, node, channel or other object registry. S_growth denotes
the additional reference-array storage allocated by those growth operations:
a conservative bound is linear in the affected registries' previous counts
plus new entries. It is explicit for helper calls receiving an existing model;
over the whole fresh Build, registry/output counts already bound this storage.

For X JSON characters and accepted depth d_json, the ordinary parser model is
O(X+1) time and O(X+d_json+1) storage. Serialization also visits names and
identity strings, even though most local assignments retain string references.
JsonObject operations are J_obj: for M existing properties and a key of length
L, expected amortized O(L+1), with O(M) lazy materialization/capacity growth and
a conservative O(M*(L+1)+1) collision/lookup bound. Parsing source extras does
not make later reserved-key insertion unconditionally constant-time.

Float-key dictionary costs are expected amortized for ordinary hash
distribution. K accepted unique times still permit a conservative O(K^2)
bucket-collision bound and O(K) dictionary storage. Generated attribute names
also pay string hashing and dictionary costs (A_attr). With s four-slot sets
their total character length is O(s*(1+log(s+1))); expected insertion work is
linear in those characters, while a conservative collision alternative is
O(s^2*(1+log(s+1))). Fixed primitive attributes and one-entry morph target
dictionaries have bounded key counts. No dictionary bound depends on display
names being unique.

## Whole-build composition

Let N be node count, E child edges, C scenes, R scene-root references, G meshes,
P primitives, V vertices, I indices, Dm morph delta vectors, and Z morph targets.
Let W count padded influence slots across stored primitive definitions, S skins
and J their total joint entries. Let L be image count, F material count and Y
encoded image bytes copied. Animation inputs have A clips, T tracks and Q
copied key/value components (including cubic derivative triples and matrix
components). H is hierarchy seed text size, including names, identities and
extras; X counts extras parsed by the other stages. Write F_scene for the sum
of those stored-entry/byte/character counts. These count definitions, not
rendered instances; shared meshes are encoded once.

`SceneGltfBuilder.Build` has the compositional time bound

```text
V_scene + P_seed + O(F_scene + 1)
  + R_buf + R_texture + R_channel + H_skin
  + sum_standard_tracks O(K_t log(K_t + 1))
  + J_obj + A_attr + I_image
```

V_scene is `SceneValidation.Validate`, including repeated scene membership
and its hash-collision alternatives documented in `docs/reviews-scene-core.md`.
It is executed on every Build, not a cached constant. Standard key-dictionary
collision alternatives add `sum_t O(K_t^2)` to the ordinary-distribution bound.
I_image names the pinned MemoryImage constructor/content verification work;
the explicit Y term is the full encoded-byte copy, not image decoding.

P_seed and S_seed are the upstream schema reader's parse, reference/content
validation and working-storage costs. The local hierarchy construction costs
O(N+E+C+R+S+J+H+1), but that does not establish a linear bound for the complete
reader. Mutable JSON DOM, serialized UTF-16 text, UTF-8 bytes and schema output
can coexist. Only the trusted incomplete node/skin seed selects reader
`ValidationMode.Skip`; the no-skin seed uses the default reader policy.

The output graph and buffers use O(F_scene+1) live storage, augmented by source
validation S_scene, schema parsing S_seed, JSON depth, key sorting/dictionaries
and per-skin ancestry temporaries. Summing these peaks is a conservative upper
bound, not a claim that all are simultaneously live. Complete GLB encoding,
final model validation, image buffer embedding and exporter I/O occur later in
`GltfExporter`, outside these 34 callables. Their costs must be added by callers
that export; this ledger does not declare the entire pipeline linear.

## Pinned SharpGLTF costs

The inspected baseline is SharpGLTF 1.0.6 official source commit
`5153478a209ca2e276d8092f7166ff9d7ae4974f`. The local source review used
`third_party/SharpGLTF/upstream/src/SharpGLTF.Core` in the isolated
`SharedGltfValidation` worktree. The two reviewed validation changes there do
not alter the registration, sorting, accessor setter or ancestry methods
costed below. Their eventual dependency integration and conformance gates are
separate evidence. A different dependency revision requires rechecking these
external costs even if the Media declaration hashes remain unchanged.

| Upstream operation | Cost charged to callers |
| --- | --- |
| `gltf.Buffer.cs`, `ModelRoot.UseBuffer(byte[])` | Scans all B existing buffers using byte-array reference identity. |
| `gltf.BufferView.cs`, `ModelRoot.UseBufferView` | Calls UseBuffer and scans U existing views by fixed-size view identity/geometry. |
| `gltf.Animations.cs`, `Animation._UseChannel` | Searches prior channels in that animation by exact node/path. |
| `gltf.AnimationSampler.cs`, `_Split` | Sorts keyframes with OrderBy/ToList, O(K log(K+1)) time and O(K) temporary storage, including already sorted input. |
| `gltf.Accessors.cs`, `SetVertexData`/`SetData`/`UpdateBounds` | FLOAT SCALAR/VEC2/VEC3 scan n elements; VEC4, MAT4 and integer encodings have no such bound scan in this pinned body. |
| `gltf.Textures.cs`, `UseTextureSampler`/`UseTexture` | Search registered sampler/texture collections; reuse does not make the searches constant-time. |
| `gltf.Skin.cs`, `BindJoints`/`_FindCommonAncestor` | Materialize joint nodes, repeat subtree tests and parent lookup, then copy inverse-bind bytes. |
| `gltf.Node.cs`, `_ContainsVisualNode`/`_FindVisualParentNode` | Recursive subtree visits and separate node/child-list searches; depth is a variable, not a fixed constant. |

R_buf = `sum_r(B_r+U_r+1)` over buffer/view registrations. For q distinct fresh
buffers/views from an empty model it can be Theta(q^2) aggregate, regardless
of the linear byte-writing loops. Scalar/matrix tracks, skin attributes and
morph targets each introduce registrations; a large set count therefore
affects both output size and registry work. `Attribute` uses VEC4 and does not
scan n weights in its accessor setter; the caller already wrote those bytes.
`TimeAccessor` does two scalar bound scans, one inside SetData and one explicit.

R_texture = `sum_f(samplers_f+textures_f+1)` over texture bindings. The general
registry bound can be quadratic in binding count; default sampler fast paths
and the finite sampler mode domain can reduce actual work. R_channel is the
sum of preceding-channel searches, bounded by `sum_clips O(T_c^2)` for unique
standard target/path channels. These are distinct from key sorting.

For skin s with J_s joints and maximum upward ancestor climb h_s, a conservative
ancestry bound is `O((h_s+1)*(J_s+1)*(N+E+1))`. The first candidate is examined
even when h_s is zero. At each candidate ancestor the SDK may test
every joint by recursive subtree traversal. Its VisualParent lookup separately
searches nodes/child lists. H_skin is the sum of this bound over skins. The
temporary materialized joint list is O(J_s). Recursion uses O(D_s), where D_s
is the maximum downward subtree-search depth (at most N); it can greatly exceed
the upward climb h_s when the first joint is an ancestor of deep descendants.
Inverse-bind buffer output is O(J_s). Core validation already establishes
valid domains and a forest, but BindJoints still executes these SDK searches.
Deep valid hierarchies can incur stack depth and repeated traversal costs.

## Retention, cancellation and review boundary

Each Build owns a fresh mutable ModelRoot. Source arrays are read and encoded
into new buffers; no welding, smoothing, influence pruning, key resampling or
cross-build memoization is introduced. Per-model registry reuse is an SDK
identity search, not a source cache. A source change requires a new build.
Earlier influence-set buffers stay model-owned as later sets are allocated;
peak output is O(V*p), not merely one set's O(V) scratch.

Checks occur between objects, per key/matrix, and periodically in selected
scalar/vertex loops. `IntArray`, JSON parsing/serialization, sorting, ancestry
searches, image verification and other synchronous SDK calls do not become
interruptible because their caller has a CancellationToken. Bounds apply to
the executed prefix; no fixed wall-clock cancellation guarantee is asserted.

All 34 entries have the exact inventory method ID and sourceHash. Evidence
also binds each raw source file hash and this inventory hash. Declaration
changes invalidate their entries; changed called helpers, runtime parsing or
dependency versions require review of the relevant external terms. This
documentation-only task performs no new compile/test/renderer execution.


## Current source binding

The v4 inventory binds the imported SharpGLTF wrapper from explicitly selected source inputs. Those inputs carry raw source hashes and remain excluded from authored-body and audit coverage. Every declaration and raw source file in this review is unchanged; the binding receipt records qualified identity corrections and retains the previous ledgers. Complexity conclusions still describe the inspected source and imported costs.

Current inventory SHA256: `F153EBD71487A775DFD5A26DFCCFC1CCEDD02AE182675F270ADAFD12D7DB9BDA`. Receipt: `TestOutput/pending-scene-fidelity/reviews-v4/combined-scene-review-receipt.json`.
