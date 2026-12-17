# Posed triangle inspection

`SceneTriangleInspectionProvider` queries existing complete
`ScenePoseWorkspace.GetWorldPositions` output. It reads each original indexed
triangle without sampling, decoding, welding, narrowing indices, transforming
positions again or passing through a GLB. Morph-before-skin, complete linear
influences, matrix-only hierarchy and every channel policy remain the pose
evaluator's responsibility. This provider is portable geometry infrastructure;
it is not connected to a native view or application.

## Identity and query ownership

Construct the provider with an opaque source identity, its nonnegative generation,
a validated workspace layout and explicit count limits. Preparation does not
require a published pose. It copies the selected instance tuples and original
node indices, retains the immutable document and does not retain that workspace
or acquire a source lease. The source marker must not be an owning lease.

The validated scene layout is a tree, and instances are already sorted by
original node then primitive index. There is one target per selected mesh node
placement. Repeated names, equal transforms and reused meshes on different nodes
remain different targets. Multiple primitives on one node belong to one target.
`NodeIndices` maps occurrence indices to original document nodes;
`GetNodeIndex(target)` rejects another exact domain. The immutable node supplies
its original mesh and skin indices. A result's primitive and triangle indices
identify the original primitive and ordered triangle triple within that mesh.
No content deduplication or semantic record grouping occurs.

Each provider creates one `InspectionDomain` with exact source, document,
provider and placement-granularity identities. Reconstructing a provider creates
a different domain even with the same marker, generation and document. Keep it
for the source lifetime so camera and animation changes do not reset selection
or history. Separate `SceneTriangleInspectionRequest` objects carry the transient
borrowed pose, expected local version, `CameraRay` and explicit face policy.

`IInspectionProvider<SceneTriangleInspectionRequest>.Query` accepts a complete
workspace from the exact same document, selected scene and original instance
layout, including alternating workspaces from a real `SceneSampleWorkspace`.
It does not require workspace reference identity with the preparation workspace.
It does require that each request's expected positive local version match before
and after the synchronous read. An unpopulated or stale pose fails. Another
provider domain, document object, scene or instance tuple fails before any
position memory is read.

The caller must serialize queries with evaluation and source retirement. The
request acquires no lifetime protection, and its pose reference/version is not a
native frame acknowledgement or lock. In particular, alternating sample pairs
can have the same local pose version. The provider does not decide which pair is
currently active. Do not queue it to a worker that can outlive the source lease
or read a mutable pose bank while sampling proceeds.

Successful queries return a privately owned read-only result array. Each
`InspectionResult` contains copied finite distance/position and original scalar
indices, plus its immutable target/domain. It contains no borrowed span, pose,
GPU buffer or lease. Results remain valid historical evidence after resampling;
their retained document/domain do not make them current query results. A failed
or canceled query returns no partial batch and changes no source, pose, provider,
selection or history. It invokes no callback and owns no task or observer.

## Geometric policy

The caller supplies an actual portable `CameraRay`; its finite origin/direction
and closed positive near/far distance interval are retained without
renormalization. Intersection uses binary64 scalar Moller-Trumbore arithmetic on
the supplied Float32 world positions. The returned distance is the ray parameter
under that retained direction; the position is a finite Float32 copy of the
computed barycentric point.

The computed barycentric triangle boundary and clipping boundaries are closed.
There is no tolerance added to a triangle, distance tie or clip interval. A
computed zero determinant, including degenerate, coplanar and parallel cases,
has no unique admitted hit. Non-finite intersection arithmetic fails the whole
query. These are finite-arithmetic rules, not exact real-number predicates,
watertight edge ownership, subpixel rasterization or a native pixel guarantee.
The donor's fixed `1e-7` mesh-unit determinant epsilon is not used.

`InspectionTriangleFaces` must be selected explicitly. `Both` admits either
nondegenerate orientation. `Front` admits a negative dot product of the ordered
world triangle normal with the ray direction; `Back` admits a positive one.
Reflections therefore change geometric winding. This deliberately does not
claim the renderer's distinct rigid/reflected winding rule. Material
`DoubleSided`, application visibility, alpha mask/blend, vertex/material/texture
alpha, texture sampling and depth/occlusion are not evaluated. Transparent or
occluded triangles may be returned. No Havok collision, bounding box or marker
fallback is mixed with `InspectionHitKind.PosedTriangle` results.

One nearest admitted surface is retained per placement. Exact computed distance
ties within that placement retain the first original primitive and then first
ordered triangle. All hit placements are returned sorted by computed distance,
then original node occurrence. A nearer placement does not discard a deeper one:
the resulting ordered targets can feed the existing repeat-click controller.
The existing `InspectionSelection` decides cycling, miss behavior and history;
this provider does not mutate it or consume an `InspectionQuery` token.

## Bounds and failure behavior

`SceneTriangleInspectionLimits` requires four nonnegative bounds:
`MaximumTargets`, `MaximumInstances`, `MaximumTriangles` and `MaximumResults`.
Preparation counts the complete selected node/primitive layout before allocating
its mappings. The triangle limit counts repeated placements independently. Zero
prohibits that category; a genuinely empty selected layout can use all zeros.
These are count bounds, not an estimate of document or caller pose memory.
The result list and final array can coexist, each bounded by the result count.

A query scans all prepared instances/triangles and sorts only hit placements:
`O(instances + triangles + hits log hits)` time, with `O(hits)` temporary/result
storage. It makes no vertex copy or acceleration structure. Exceeding a result
limit fails instead of truncating an incomplete candidate list. Preparation,
layout comparison and instance traversal check cancellation; triangle traversal
checks it at least every 256 triangles. Sorting is bounded by the result limit
and has checks before and after, but is not interrupted internally. Publication
has a final cancellation check. No wall-clock latency guarantee is implied.

Required nulls and invalid request versions/face values fail argument validation.
Negative limits/generations fail argument validation. A wrong exact domain or
pose layout fails with `ArgumentException`; an unpublished/stale pose or exceeded
budget fails with `InvalidOperationException`. Invalid finite arithmetic fails
with `ArithmeticException`, checked preparation overflow with
`OverflowException`, and admitted cancellation with `OperationCanceledException`.
No partial result is returned in any case. A controller query token remains
untouched, so its owner may apply a corrected complete query if still current.

## Later native admission

A native bridge still needs to bind the actual acknowledged camera and viewport
generation to the exact current source request/document/scene and paired sample
revision. Before borrowing positions it must prove that the active pose belongs
to that acknowledged sample and hold the source lifetime for the entire
synchronous read. Before `TryApply` it must reject any changed request,
cancellation, pair/revision, camera, viewport or visibility epoch. A camera or
animation change invalidates pending queries, not the stable target/history
domain. Source/catalog/provider/granularity replacement changes the domain and
clears it. No such bridge or native visibility provider is implemented here.

## Validation and provenance

The focused Core fixtures use real `ScenePoseEvaluator` and, for alternating
pairs, real Media `SceneSampleEvaluator` output. Independent literal expected
points/distances cover clipped planes and adjacent representable outsiders,
triangle boundaries, winding/reflection, scale extremes, index 65536, original
placement/primitive ties and geometric alpha limitations. Deformation fixtures
cover matrix-only hierarchy, joints outside the draw subset, nine complete
influences, LBS contraction distinct from DQS, morph-before-skin, independent
rigid placement and return to rest. Alternate active pairs deliberately share a
local version before a reused pair makes an old request stale. Real results also
exercise existing cycling, domain replacement and atomic budget failure.

Off-axis camera assertions use a fixed `1e-5` absolute allowance for Float32
camera construction against a hand-derived 3-4-5 ray; it does not alter provider
admission. Exact dyadic axis/identity cases use exact expected scalars. There is
no private pose mutation, synthetic provider or duplicate expected intersection
implementation. Pre-canceled requests are tested; a deterministic mid-query
cancellation phase is not claimed.

The reviewed executable candidate is commit
`61664d9f7afb8b053fbc7ac5af1a331e5bbdddf2`. All 35 new provider cases passed in
the normal Release full Core suite on both platforms. Windows passed 340 of 341
cases, with the existing symbolic-link privilege skip; Linux passed all 341 with
no skips. Both normal builds had zero errors and zero authored warnings, while
retaining the same 17 known imported SharpGLTF warnings. This is a scoped build
result, not a repository-wide quality claim. Media and SharpGLTF were built as
Core-test dependencies; no separate Media test suite was run.

All 705 frozen repository inputs, including the unchanged MIT license, were
raw-identical across Windows and the Linux source-only checkpoint. The Linux
checkpoint also contained six maintained validation helpers. Four PE/PDB pairs
per platform were checked against actual source bytes, with imported, physical
generated and virtual generated documents classified separately. The tested
runtime copies and no-build published Core PE/PDB matched each platform's own
build output. Cross-platform binary equality is not claimed.

Local artifacts are retained under
`TestOutput/pending-native-viewer/scene-inspection-provider-v1/`:
`source-v1.json`, `windows-acceptance-v1.json`, `linux-acceptance-v1.json` and
`acceptance-v1.json`. This evidence directory is ignored, not repository source.
The original successful Linux execution evidence remains under the isolated
tooling checkout; `linux-retained-copy-v1.json` binds the parent-tree copies made
after completion without relabeling their execution locations. The initial
Linux source preparation rejected a transient dirty main tooling checkout before
any SDK/build/test execution; that failed attempt and partial archive remain
preserved. Evidence-only writer failures are recorded separately and did not
rerun or change the passing tests.

These results cover geometric provider behavior and portable controller reuse.
No native frame/visibility bridge, renderer, game adapter, GPU lifetime or
application adoption acceptance is claimed. This execution wording is a later
documentation-only update; the tested executable sources remain those of the
candidate commit above.

At that reviewed candidate, the intersection flow retained the mapped Bethesda
MIT terms; attribution and its exact donor hash were recorded in
`src/Slfx77.Multitool.Core/Inspection/NOTICE.md`. The adjacent MIT license was
unchanged. Core metadata carried both files to build, publish and package output
under `notices/Slfx77.Multitool.Core/Inspection`, with package expression
`0BSD AND MIT`. Both platforms verified eight exact notice-byte
comparisons across build, test-runtime, no-build publish and local package output.
No new package/native dependency was introduced and no package was published.

The later scoped [ownership review](owned-source-licensing.md) places these owned
inspection adaptations under the root 0BSD license. Current Core metadata retains
the provenance notice and declares `0BSD`; the copied MIT license is removed.
The historical comparisons above remain evidence for their identified MIT
payloads, not validation of the later package metadata.
