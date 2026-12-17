# Scene fidelity Core callable review

This review covers every authored callable in the changed Core model files,
including unchanged bodies in those files. Exact inventory IDs and declaration
hashes are bound in `reviews/scene-fidelity-core.json`. Bounds come from the
source; they are not benchmark results or an acceptance claim for a renderer.
The Media writer, consumers and tests have separate reviews.

## Cost conventions

Fixed-size vectors, quaternions, matrices, numeric comparisons and arithmetic
are O(1). The owned arrays and their read-only wrappers provide O(1) indexing
and Count. Names and source identities are retained references. New output
storage counts toward auxiliary memory; the preexisting immutable input graph
does not. Successful traversal, or the prefix executed before an exception or
cancellation, is the unit of work. Allocation, GC, JIT and exception-stack
handling are runtime costs rather than measured wall-clock guarantees.

Constructors accept caller-provided `IEnumerable<T>` instances. Their
enumeration, Count/CopyTo fast paths, disposal and exceptions are additional
external costs. They may block or be infinite, and these constructors have no
cancellation parameter. A stable finite source is necessary for the stated
materialization bounds. Copying a sequence retains already immutable child
objects; it does not recopy the child's image, geometry, matrix or key buffers.
`SceneCollections.Copy` materializes a sequence, scans the result for null
entries, and wraps the same array. It is an unchanged dependency of this scope.

Extras parsing is also an unchanged dependency. For J JSON characters and D
accepted nesting depth, the ordinary parser model is O(J + 1) time and
O(J + D + 1) peak storage, including the independently retained JSON text and
temporary parse representation. The concrete System.Text.Json work remains
an explicit external cost. No scene callable in this review performs direct
filesystem, network, decoder, GPU, native-window or playback I/O.

Hash-table bounds distinguish ordinary-distribution amortized behavior from
adversarial bucket collisions. Integer and integer/enum tuple keys have
fixed-size hashing/equality, but constant hashing does not establish
constant-time table operations in every distribution. Tables retain at most
the accepted identities, so their storage remains linear even under collision.

## Validation costs

Let N be node count, E child edges, C scene count, R the total root references
over all scenes, M meshes, P primitives, V vertices, I triangle index entries,
and Dm morph delta vectors. Let L count images, samplers and materials. Let
S count skins, J all joint entries, and W all vertex influence slots. Animation
work has A clips, T total tracks, K key-time entries and Q scalar/matrix values
visited. These are stored entries across definitions, not rendered instances.

`SceneValidation.Validate` first checks the hierarchy, materials and primitive
domains, then performs skin and animation validation. Its total cost is the
sum of those passes. Reusable geometry is validated once per mesh definition;
the skin pass separately validates each bound node and scene membership.
The caller allocates an M-entry morph-target-count table that stays alive
through the skin and animation passes. No validation result is cached.

Hierarchy validation costs O(N + E + C + R + 1) expected time. Each scene's
root set can instead take O(r_c^2) under collisions. The parent array and queue
are O(N); the largest individual scene root set adds O(max r_c). Every node,
including unreachable components, participates in the iterative cycle check.
The separate hierarchy index performs O(N + E + 1) work and uses O(N + E + 1)
storage for arrays and its explicit traversal stack; for the required valid
forest E < N when N is nonzero, so this is O(N + 1). It visits leaving markers
as well as entering nodes. Inclusive ancestor queries then use O(1) time and
space, independent of depth; there is no recursive call-stack growth.

Skin validation also depends on repeated scene membership. Let B be the count
of skin-bound nodes, H the number of distinct roots with bindings, U the number
of distinct (root, skin) associations, and q_c the associations visited through
scene c's roots. U <= B, but sum q_c can greatly exceed U when scenes share
roots. Expected total skin work is

`O(N + E + S + M + P + J + W + C + R + B + sum q_c + 1)`.

Conservative collision terms are additive: sum of squared joint-palette sizes,
sum over influenced primitives of `vertexCount * stride^2`, B^2 for building
root/skin tables, and `sum(r_c^2 + r_c * H + q_c * r_c)` for scene membership.
These are safe upper bounds, not a claim that the validated integer domains
always attain every worst case simultaneously. Auxiliary storage is
O(N + E + S + M + U + maxJointCount + maxStride + maxSceneRoots + 1).
Palette/influence temporaries occur sequentially; they are not retained for
every primitive. The influence duplicate set is cleared and reused for each
vertex, retains its maximum capacity within that call, and includes only
positive-weight entries. Zero-weight indices still affect the returned maximum
and must fit the selected palette at the instance check.

Animation validation takes O(A + T + K + Q + 1) expected time. Per clip let m,
t and x be morph, transform and matrix track counts. Collision alternatives
add O(m^2 + t^2 + x^2 + t*x); the last term is the full-matrix versus transform
component conflict lookup. Temporary identity sets cost O(max(m+t+x) + 1),
not the sum over all clips. Times and complete values are scanned; quaternion
values receive an additional fixed-size check per rotation key. Cubic tangents
are retained as finite vectors and are not normalized as quaternions.

`CountSceneTriangles` assumes a validated document. It computes counts once
per mesh, seeds a stack with all declared scene roots, and visits each reachable
node once using a bool array. With Nr/Er reachable nodes/edges, its time is
O(N + C + R + M + P + Nr + Er + 1), and peak auxiliary memory is
O(N + M + R + Er + 1). It reads index counts, not individual index entries.
Repeated roots are still pushed/popped but their nodes are not recounted.
The result counts mesh instances, and checked arithmetic can reject overflow.

Cancellation checks occur at the explicit source locations. In particular,
some child/root loops and initial LINQ materialization run between token checks;
this review does not promise constant cancellation latency or successful
completion for arbitrary external enumeration.

## Sampling and invalidation

`SceneMatrixCurve` validates a complete K-key track once in O(K + 1) time,
retains the immutable track reference, and adds O(1) storage. Each sample uses
an upper-bound binary search in O(log(K + 1)) time and O(1) space; a single-key
track is O(1). Element interpolation is fixed-size matrix work. Next-key,
previous-key and endpoint policies remain explicit. Samples derive from the
original keys, so neither time order nor the preceding sample changes a later
result. Extrapolation may raise an arithmetic error if it ceases to be finite.

There is no persisted validation or frame-result cache to invalidate. Model
constructors take snapshots; changes to the original enumerable after a
successful construction cannot change those arrays. A different hierarchy,
track, palette or source generation requires a new scene object and, where
used, a new hierarchy index or matrix curve. `SceneHierarchyIndex.Roots` is an
internal mutable array and its correctness depends on the current private
validation caller only reading it; future internal mutation must rebuild the
index or be forbidden. Node transform components are immutable values, and
`ToMatrix` always composes scale, rotation and translation afresh in O(1).

The authored `SceneTrs` primary constructor is included and copies three
fixed-size values in O(1) time and space. Auto-property accessors and synthesized
record members have no separately authored body under the inventory policy.
Their fixed-size field access and the enum declarations do not hide a graph
traversal. A changed declaration invalidates its captured ledger binding if that
ledger is explicitly reused to claim current review coverage. Routine source
changes follow the [current verification workflow](verification.md#current-source-change-workflow)
without a new callable-hash receipt.

## Current source binding

The v4 inventory binds the imported SharpGLTF wrapper from explicitly selected source inputs. Those inputs carry raw source hashes and remain excluded from authored-body and audit coverage. Every declaration and raw source file in this review is unchanged; the binding receipt records qualified identity corrections and retains the previous ledgers. Complexity conclusions still describe the inspected source and imported costs.

Current inventory SHA256: `F153EBD71487A775DFD5A26DFCCFC1CCEDD02AE182675F270ADAFD12D7DB9BDA`. Receipt: `TestOutput/pending-scene-fidelity/reviews-v4/combined-scene-review-receipt.json`.
