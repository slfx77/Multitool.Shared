# CPU normal preparation

`Media.Models.SceneNormalEvaluator` prepares authored normals directly from one coherent
`Core.Models.ScenePoseWorkspace`. It has no graphics API or application dependency. Create a normal
workspace for the exact pose workspace, sample the pose, then evaluate normals. Both workspaces retain
the same document, scene and original-order instance identities. `PoseVersion` records the exact pose
sample used by the normal publication; `Version` counts normal publications independently. Clip index,
absolute sample time and authored duration are copied without imposing a loop or clamp policy.

The owner must serialize pose sampling, normal preparation and reads of both workspaces. Borrowed normal
arrays expire on the next successful normal evaluation. A completed intervening pose sample is detected
by its version, but that check does not make concurrent reads safe. When packing a native frame, check
`normalWorkspace.PoseVersion == poseWorkspace.Version` and retain the actual source generation in the
native owner. This API does not create or infer an application source generation.

For row vectors, rigid normals use `normalize(n * inverseTranspose(A))`, with `A` the pose node-world
linear map. Skin normals use the inverse transpose of the **complete weighted map**, after accumulating
every authored slot in source order. Each palette entry uses exactly the pose evaluator's Float32
`inverseBind * jointWorld` multiplication, then the weighted linear sum uses Double arithmetic. The mesh
node-world matrix is not applied again to a skin instance. Zero weights are skipped; weights are not
pruned or normalized. Core validation still rejects repeated nonzero weights for one joint. Repeated
zero slots and more than eight distinct nonzero influences remain supported.

This explicit policy treats weights as locally constant. Position-only morphs do not create normal
deltas; the authored input normal is retained before transformation. No surface derivative, smoothing,
vertex welding, browser shader emulation or triangle-normal reconstruction is implied.

When supplied, `SceneMorphTarget.NormalDeltas` and `TangentDeltas` are added to their
authored local directions using the absolute pose weights and source target order.
Shared glTF export retains these as NORMAL and TANGENT morph accessors. Tangent
deltas require an authored base tangent; channels are never inferred from positions.

`GetWorldTangents` and `GetWorldBitangents` return original-order borrowed arrays
from the same published bank as normals, or empty memory without authored tangents.
The local bitangent is `cross(morphedNormal, morphedTangent) * authoredHandedness`.
Both basis directions use the complete forward rigid or weighted skin map without
normalization or Gram-Schmidt, retaining the guarded native shader's treatment.
Nonfinite tangent arithmetic zeros both basis vectors at that vertex while keeping
its valid geometric normal. A normal diagnostic clears all three direction arrays
for the draw. Unlit geometry with an authored basis still prepares T/B; unlit
geometry without one retains the inexpensive skip path.

The matrix is scaled by its largest absolute component before calculating cofactors. The transformed
direction uses the determinant sign, so reflection is preserved without a second sign flip. The default
minimum reciprocal infinity-condition estimate is `2^-40`; a result at or below the caller's finite
threshold is diagnostic. The accepted threshold range is `[0, 1)`. This is an explicit normal policy,
not a restriction on valid Core animations or a universal error guarantee.

`GetDiagnostic(instanceIndex)` reports the first failure in original vertex order, counts each failure
reason and identifies the first affected vertex. It pairs with `Instances[instanceIndex]` and the
workspace's published pose metadata. Only distinct indexed vertices affect the status; repeated indices
are deduplicated and unused vertices remain zero. Any referenced normal failure zeros **all** normal
values for that lit draw, preventing interpolation between a zero sentinel and apparently valid normals.
An explicitly unlit material bypasses inversion and returns zeros with `Unlit` status. An absent material
still prepares normals. Singular or ill-conditioned frames publish ordinary diagnostic results; a later
valid sample clears those results without restarting the host.

CPU success does not guarantee nonzero interpolated fragment normals. A shader must guard that separate
case and carry the complete-draw status with each submitted frame. Rasterizer winding, reflection,
double-sided backface lighting, light/exposure policy and draw fallback visualization belong to the
renderer and are not implemented by these CPU classes.

Workspace allocation checks the complete owned array-element payload before allocating the fixed
banks. With `V` vertices summed across instances, `D` selected instances, `J` joints summed across all
skins, and `S` skins, the payload is:

`24*V + V + 2*D*sizeof(SceneNormalDiagnostic) + 64*J + IntPtr.Size*(3*D + S)`.

The terms are two Float32 normal banks, byte reference masks, two diagnostic banks, Float32 palette
scratch, and outer array references. Authored bases add `48*VT` bytes for two T/B
banks, where `VT` counts vertices of instances with tangents. When any selected
instance has tangents, four outer reference arrays add `4*D*IntPtr.Size` bytes.
Managed object/array headers and borrowed document/pose memory
are excluded. The default is 512 MiB for this workspace only. Native vertices, ring buffers, indices,
textures, pose arrays and simultaneous old/new source owners require separate aggregate accounting.
Ordinary evaluations reuse all arrays; cancellation or failure before publication leaves the previous
bank and metadata unchanged. A diagnostic frame is a successful publication, not an exception.

Preparation takes linear time in selected vertices, source indices and all skin joints. Evaluation takes
`O(V + J + H + Q)` time, where `H` counts authored influence slots visited for
referenced lit or tangent-bearing vertices, and `Q` counts their morph-target visits;
each complete map uses constant-size Double scratch. It has no hashing or external callbacks. The
workspace uses `O(V + D + J + S)` auxiliary storage. Exceeding the requested budget rejects preparation;
no vertex, influence or normal is silently dropped to fit it.

The focused tests use hand-derived scale, shear, reflection, blend-order and inverse-bind expectations,
actual ten-influence pose data, singular blends, unused referenced domains, zero-scale recovery,
position-only morphs, separate instance/owner identities, exact budgets and ordinary-update allocation
measurement. The cancellation execution test uses an already-canceled token after a newer pose sample;
it does not claim deterministic cancellation midway through an evaluation. Double-bank failure behavior
is additionally covered by source review. Native shading and per-frame resource lifetime need their
own renderer gates.
