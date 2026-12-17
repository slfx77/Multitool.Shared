# Direct neutral scene pose evaluation

`ScenePoseEvaluator` consumes an owned `ModelDocument` directly. It validates the complete document,
prepares an iterative hierarchy traversal and reuses `SceneMatrixCurve` for full-matrix channels.
It does not serialize GLB or use a SharpGLTF runtime sampler. This component evaluates transforms,
morph weights and complete deformed **positions**. It does not choose lighting, normal transforms,
materials, texture sampling, camera behavior or application animation policy.

```csharp
var evaluator = new ScenePoseEvaluator(document, cancellationToken);
var pose = evaluator.CreateWorkspace(document.DefaultSceneIndex, cancellationToken);
evaluator.EvaluateRest(pose, cancellationToken);

evaluator.EvaluateClip(pose, clipIndex, absoluteSeconds, cancellationToken);
for (var index = 0; index < pose.Instances.Count; index++)
{
    ScenePoseInstance identity = pose.Instances[index];
    ReadOnlyMemory<Vector3> worldPositions = pose.GetWorldPositions(index);
    // Consume/copy this complete pose before successfully evaluating the workspace again.
}
```

## Ownership and publication

The evaluator retains the immutable source document without modifying its vertices, matrices, clips,
weights, names or indices. A workspace is associated with that exact evaluator and one source scene.
Even an evaluator created from the same document cannot use another evaluator's workspace.

The caller owns the workspace. It allocates two numeric buffer banks and starts with `HasPose=false`,
`Version=0` and empty matrix views. Position/morph access requires a successful first sample. Each
evaluation restores rest data into a private bank, evaluates the complete request and publishes only
after the final cancellation check. Cancellation, invalid arguments, undefined sampled rotations,
non-finite arithmetic and other failures leave the prior published bank and version unchanged.
Successful samples increment `Version`; rest sets `ClipIndex=null` and time zero.

Output memory is **read-only and borrowed until the next successful evaluation of that workspace**.
Copy it if it must survive subsequent samples or asynchronous consumers. Retaining a borrowed view
does not prevent later buffer reuse. Evaluate and consume a workspace sequentially; concurrent reads
with evaluation are unsupported and concurrent/reentrant evaluation is rejected. Separate workspaces
do not share their working/output buffers. This is managed memory ownership, not GPU retirement proof.

`CreateWorkspace(sceneIndex)` limits numeric payload in both banks to 512 MiB. The overload
`CreateWorkspace(sceneIndex, maxBufferBytes, cancellationToken)` accepts an explicit nonnegative
budget. Checked preflight counts every local/world matrix, TRS scratch component, node morph weight,
skin-palette matrix and selected-instance position in both banks. An over-budget workspace is rejected
before allocating its pose banks. `BufferByteCount` reports this numeric payload exactly; it excludes
the source document, prepared curve/hierarchy objects, managed headers and the identity/reference
arrays. It is not a total process-memory guarantee. Allocation can still fail for ordinary memory
pressure. Source validation and construction do not silently truncate large valid data to fit.

## Identity, scenes and hierarchy

`Instances` is the selected scene's reachable node/mesh/primitive bindings, ordered by original node
index then primitive index. Each entry retains `NodeIndex`, `MeshIndex`, `PrimitiveIndex` and optional
`SkinIndex`. Duplicate names do not merge instances. Two nodes that share a source mesh retain separate
position outputs, since their transforms, morph channels or bound skins may differ. Source integer
indices, coincident vertices and vertex order remain unchanged; positions are not welded or narrowed
to a 16-bit vertex domain.

`LocalMatrices` and `WorldMatrices` always use the **entire original document node domain**, including
nodes outside the selected draw scene. This also preserves exact joint and ancestor access. The
existing validator requires topological scene roots and consistent scene membership for skin joints.
An invalid or non-finite pose in another source component is not hidden by selecting fewer draws: the
evaluator evaluates the complete transform graph and skin palettes before publishing selected positions.

For row vectors, world composition is `local * parentWorld`. Matrix-only nodes retain their exact
rest matrix, including shear, zero or negative scales, without decomposition. Component tracks start
from explicit authored `SceneTrs` or from linear-slot components (`SceneNode.LocalLinearTrs`), which
keep a source's stored translation, 3x3 rotation slot and scale exactly; components absent from the
clip remain at rest. A linear-slot node rests at its stored composite: each upper element is the
Float32 product of its row's scale and the stored slot element, and the stored translation row is
copied, signed zeros included. A clip that drives the node's rotation, through keyed or constant
quaternion values or any Euler track, replaces the whole slot with the normalized sample's rotation
and composes exactly like an authored TRS node, so a non-unit source quaternion whose unnormalized
rotation formula equals the slot still departs from it. Translation-only and scale-only clips keep
the stored slot, even when it is not orthonormal, and a transform basis multiplies after either
form. The choice is made per clip, so track order does not matter, and the slot is never
decomposed, normalized or orthonormalized. Switching clips or returning to rest starts from the
original source again and cannot accumulate prior deformation. That is Shared policy; a Gamebryo
engine restores nothing between sequences. Its transform controller also writes the absolute value of
a sampled scale, which is not modeled: a negative scale sample keeps its sign here.

`EvaluateLayers` mixes a linear-slot node per property. Translation and scale blend with their stored
values when their total weight is below one. A total rotation weight of at least one replaces the
slot with the mixed rotation; a smaller positive total blends the slot's nine elements toward that
rotation's matrix in double precision, rounded once; no rotation weight keeps the slot. A fading
rotation therefore returns continuously to the exact rest. A node that a transform basis marks in any
positive layer keeps the complete-affine route, and each such layer keeps the stored slot unless it
samples the rotation itself. Gamebryo's own sequence blend (normalized weights and a normalized
quaternion sum) is not modeled.

## Absolute channel sampling

`EvaluateClip` takes an exact clip index and a finite nonnegative absolute time. It does not select
clips by name, mix clips, loop, clamp to authored duration or advance time from a frame interval.
`SampleTimeSeconds` records the request and `AuthoredDurationSeconds` preserves the nullable source
duration exactly. Applications remain responsible for looping, simultaneous clip composition, pause
behavior and their own absolute animation clock.

Standard STEP channels retain the key at or before the sample. Standard linear channels interpolate
between keys and hold their first/last values outside the channel interval. Linear quaternion channels
use shortest-path spherical interpolation. Cubic channels use complete incoming/value/outgoing key
triples and multiply derivatives by the actual duration of each segment. Cubic quaternion tangent signs
and magnitudes remain untouched; the sampled quaternion is normalized afterward. A zero or non-finite
sampled rotation is an arithmetic error, not an implicit identity rotation.

Matrix channels use the existing exact policies: PreviousKey, strictly later NextKey, LinearClamped
and LinearExtrapolatedEnd, plus QuadraticGranny2. The extrapolated linear and quadratic policies may
sample past both their final key and the authored clip duration. QuadraticGranny2 retains the source
controls and separate CurveDurationSeconds terminal interval; zero uses the final knot. It uses a
strict next-knot search without cycling control indices, including repeated/negative source knots.
The shared sampler preserves all affine components and does not accumulate earlier poses.
Extrapolation that is not finitely representable fails without publishing. No component channels are
silently substituted for a matrix channel.

Morph channels sample every source target component, including more than eight targets. Weights are
not clamped or normalized. Nodes with morph targets but no channel start with zero weights; the current
contract has no authored initial morph-weight array. Morph names, including existing Eee/Ee labels,
are preserved and do not select any special behavior in this evaluator.

## Position deformation

For each source vertex, add the ordered weighted relative position deltas to its original position.
For a rigid instance, transform that result by the instance's world matrix. For a skinned instance,
form each palette matrix as `inverseBind * jointWorld` and sum **all** source influence slots against
the morphed position. Accumulation uses double intermediates and publishes finite single-precision
positions. Zero-weight slots retain their source identity; they contribute no position. Accepted small
source weight-sum tolerance does not authorize runtime renormalization.

Skinning always uses the complete linear weighted sum. There is no DQS compatibility switch, four/eight
influence cap, bind reconstruction or mesh-node inverse requirement. The skinned mesh node's world
matrix is not applied a second time to deformed positions. Its transform is still part of the exact
hierarchy for children and any joints descended from it. Morphing and skinning may affect the same
primitive, in that order.

Normals and tangents are deliberately absent from pose output. The immutable source and complete
world matrices remain available to a renderer that implements an explicit shading policy. This
component neither invents a direction for degenerate transforms nor rejects a valid singular position
transform because a proposed normal inverse would fail.

## Work and acceptance boundary

Preparation validates all source domains and retains O(nodes + clips + matrix tracks) traversal/
curve references; validation also traverses the source geometry, influences and channel keys.
Workspace numeric storage is reported by `BufferByteCount`. A sample performs the
complete node/joint traversal, logarithmic key lookup and component interpolation, then per selected
instance O(vertices * targets + vertices * influences). Instances with different deformation state
cannot share their mutable position output. Cancellation is checked during source preparation,
allocation, channel, node, joint, vertex, target and influence traversal, and before publication.

The direct tests use independently computed hierarchy, LBS-versus-DQS, 4/8/10-weight, morph-before-skin,
nonuniform cubic interval, quaternion, twelve-target, matrix-policy, duplicate-identity, large-index and
rest-reset expectations. Publication tests force a late deformation failure after earlier private
instance output was already written, and verify the prior borrowed output and version remain intact.
Pre-canceled requests test cancellation admission; they are not labeled a deterministic mid-loop
cancellation execution proof. The source contains the corresponding inner-loop checks.

This component alone does not establish native rendering or AWT/NMT adoption. Native materials,
normal policy, uploaded-buffer ownership, application multi-clip behavior, matrix extensions,
billboards/sky/flipbooks, camera controls and capture still require their own direct source adapters
and actual renderer gates. Existing GLB export and application routes are unchanged.

The isolated `4ac81fc` component passed normal Windows Core tests (212 passed,
one existing platform symlink skip) and Media tests (77 passed). Actual Linux
execution passed Core 213 and Media 77 with no skips, including all 30 new pose
cases. Exact source, public locked dependencies and PE/PDB identities are bound
in `TestOutput/pending-scene-pose/acceptance-v1.json` and
`linux-acceptance-v1.json`. Imported SharpGLTF, package-provided test runners and
generated documents are classified separately. This execution evidence does not
complete the source-hashed callable review or native rendering gates.
