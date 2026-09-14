# Posed-triangle inspection complexity and static dependencies

This review covers the six Core provider files and three fixture files at
`666b1990f802c8baaa655c3e3aec606b019bdc29`. Their raw bytes match the tested
provider source `61664d9f7afb8b053fbc7ac5af1a331e5bbdddf2`. The companion
`reviews/scene-triangle-inspection.json` records the original analyzer identity,
declaration hash, input sizes, time, storage, assumptions and external costs for
each scoped declaration. It is a source review, not a benchmark or native
inspection acceptance.

## Coverage and validation

The maintained inventory is complete for its declared source policy: 804
declarations across five Core/Media/test/imported-reference project contexts.
This review covers 39 original analyzer records: 10 production bodies, one
abstract interface Query declaration, and 28 test/helper bodies. The other 765
records are semantic context, not newly reviewed complexity coverage. Imported
SharpGLTF bodies are not authored review coverage.

The scope has three explicit constructors, private helpers, 13 automatic
get-only properties, one abstract interface getter and one enum without
callables. There are no explicit accessor bodies or local functions. DevTools
includes the abstract Query method as a semicolon MethodDeclaration, but omits
all 14 bodyless getter declarations. Those getters have separate raw-line
fingerprints below; they are not invented analyzer method identities. Test/helper
lambdas are charged to their enclosing body. Two implicit test constructors and
one constant-size static marker initializer are accounted separately.

All 39 entries passed the accepted analyzer's scoped `review-check` with exit 0.
That validates original identity/hash/status/text coverage; it does not prove
the stated asymptotic reasoning. The getter supplement is manual review outside
that check. Public locked restores supplied metadata, followed by source-only
inventory and static graph generation under `Global\DotnetSharedCompilerBuild`.
No target build, test rerun, new analyzer build, GUI or application change was
part of this task. All 707 source inputs remained raw-identical and the isolated
checkout remained clean through final verification.

The accepted analyzer DLL is
`fa04bd3585a5fbbcafbe779f1cfaa99ff42bb6525a3f1f2763f4a98cb96d1b81`.
Its PE/PDB, 32 physical compiler documents and 34 runtime payload files were
checked against the retained acceptance. Five restored assets files remain
bound to the source-only run. There are zero audit issues and 10 retained
diagnostics: source completeness does not remove framework metadata or runtime
dispatch limitations.

## Concrete costs and bounds

Let I be selected original node/primitive instances, N the distinct selected
mesh-node placements (N <= I), T the total selected ordered triangles including
repeated placements, and H the number of hit placements. M is MaximumResults.
The retained immutable document size and caller-owned pose payload are separate
from newly allocated query storage.

| Operation | Time | Newly allocated or temporary storage |
| --- | --- | --- |
| Limits/request construction and ray validation | O(1) fixed-width checks | O(1) holder state; references retain graphs without copying or leasing them |
| Provider preparation | O(I + N + 1) | O(I + N + 1) retained instance/node mappings |
| Exact pose/layout admission | O(I + 1), with O(1) early mismatch rejection | O(1) |
| One scalar ordered-triangle test | O(1) | O(1) |
| Complete query | O(I + T + H log(H+1) + 1) | O(H + 1), excluding the existing provider, document and borrowed pose |
| Target-to-node lookup and result comparison | O(1) | O(1) |

Preparation counts targets and triangles using metadata before allocating either
mapping array. It does not scan the vertex or triangle payload while counting
T. The later copy pass retains exact ScenePoseInstance tuples and one original
node index per placement group. Limits are counts, not exact process-memory or
wall-clock budgets; document and pose storage already exists.

Query first compares the complete original instance layout. It then visits each
selected instance once and reads only its indexed world-position triples, with
one running nearest candidate per placement. It does not resample, transform
positions again, weld vertices, truncate influences, or copy a V-sized vertex
buffer. Large unreferenced vertex buffers still cost their real source/pose
preparation and deformation work in the fixtures; Query itself only reads the
ordered indexed triples.

The result List starts with zero capacity. A no-hit query therefore has no
target-sized result allocation. Capacity grows only when adding a hit, doubles
geometrically, and is capped at M; on success H <= min(N,M) and capacity is at
most max(4,2H). Total growth/copy work is O(H+1). The list, final owned H-element
array and scalar result objects may coexist. A hit beyond M throws instead of
returning a truncated batch. MaximumResults zero admits only an empty result.

The fixed comparer orders distance and then original occurrence. The framework
comparison-sort bound is O(H log H), as documented for
[List<T>.Sort(Comparison<T>)](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.list-1.sort?view=net-10.0).
This external library contract does not certify a particular executed branch or
performance. The internal sort is not cancellation-interruptible. Tokens are
checked per instance, every 256 triangles, before/after sorting and before
returning. Cancellation can arrive after sorting or final array materialization;
no failure returns that partial/private batch. These checks do not provide a
fixed latency guarantee.

Scalar intersection uses fixed-width binary64 arithmetic and the explicit
closed ray interval. A computed zero determinant is a miss. There is no exact
predicate, watertight edge, scale-dependent refinement or epsilon loop hidden
in its constant operation count. Arithmetic/allocation failure, exception
construction, scheduling and GC pauses remain runtime costs.

The fixture ledger separately charges real source validation, evaluator
preparation, workspace banks, complete morph/skin/normal evaluation, array
copies, assertions and known finite enumeration. The 65,538-vertex case pays
O(V) preparation and deformation even though its query tests one triangle.
General IEnumerable traversal has external callback/termination costs; the
actual fixture arrays/LINQ do not justify a universal arbitrary-enumerable
bound. Existing validation/hash-set dependencies are not silently relabeled as
a new worst-case linear proof.

## Static graph and lifetime limits

JSON/text/DOT/SVG graphs preserve the original inventory identities and edges.
The full endpoint and projection title/count checks passed. They verify
structural representation, not layout readability or runtime reachability.
The scoped outgoing graph has 358 resolved symbol edges and two declared-target
interface-dispatch edges. No incoming out-of-scope call edge was emitted; that
is a property of this policy/checkpoint, not proof that no future caller exists.

Six separate manual annotations charge omitted collection Count/indexer reads,
List capacity allocation/copy, the known Sort-to-comparer callback, borrowed
Span/index operations, abstract interface dispatch and fixture enumeration.
Generated ScenePoseInstance equality has four fixed fields. Actual sealed
provider call sites are source-reviewed; arbitrary implementations of Query or
Domain do not acquire a constant-time guarantee from interface symbol
resolution. Operators, properties, delegates and generated bodies are not a
complete dynamic call graph.

The complete context retains nine unresolved call edges and one unresolved type
edge, including reflection and metadata-dependent calls. No omitted edge is
converted into an observed execution. Framework/runtime metadata limitations,
all exclusions and imported-reference attribution remain in the full inventory.

The provider retains an immutable document and copied layout; it owns no source
lease, renderer or workspace. A request borrows a complete pose. Serialized
sampling/retirement is required throughout the synchronous read; a strong
reference or local Version comparison is not protection from mutable-bank reuse.
Alternate completed workspaces can share the stable domain. Choosing the actual
active pair, global revision and acknowledged camera is a later native owner's
responsibility, outside this portable quality review.

Results retain owned finite scalar evidence and exact target/original indices.
They do not retain borrowed position spans or native resources. Face policy is
geometric world winding; material/texture/vertex alpha, application visibility,
renderer DoubleSided/reflection handling and pixel occlusion are not evaluated.
Collision, bounds and marker policies are not included. No native or application
picking fidelity follows from these cost bounds.

## Provenance and retained evidence

At the reviewed B07 checkpoint, `SceneTriangleIntersection.cs` retained the MIT
adaptation from Bethesda's
`RayTriangleIntersector.cs` at donor commit
`1e319988f11a1fc47d15d304a0e27ddafae219ab`, raw source SHA256
`8c177841b14a1aaa7e6b45e8c8dc109e5f071dbcbafd47519fb3da25a2b0bfa6`.
The adjacent Core Inspection notice/license and `0BSD AND MIT` package metadata
remained unchanged at that checkpoint. This review imports no additional algorithm
and does not repeat the separate accepted build/publish/pack notice-byte checks.

The later scoped [ownership review](owned-source-licensing.md) applies 0BSD to the
owned inspection adaptations and removes the copied application MIT license.
The C# implementation and the historical review evidence above remain unchanged;
those earlier notice-byte checks do not validate the later package metadata.

Local artifacts are retained under
`TestOutput/pending-triangle-inspection-quality-v1/` in the parent workspace.
`acceptance-v1.json` binds the source-only run, review-check, manual supplement,
graph evidence and two-file proposal. `review-freeze-v1.json` remains preserved;
v2 corrects a fixture query count, cancellation-phase wording and four manual
line references before the first review-check. No source/test expectation or
analyzer edge changed. The provider's separate Windows/Linux test acceptance
remains under `TestOutput/pending-native-viewer/scene-inspection-provider-v1/`.

This document and the companion ledger are the tracked review additions.
Changes to scoped declarations require new fingerprints. Changes to called
model/selection helpers, collection/runtime contracts, evaluator algorithms,
provider assumptions or analyzer metadata/policy require reconsidering affected
costs even when a caller's hash is unchanged. No repository-wide quality claim
or target performance guarantee is made.

## Source fingerprints and omitted declaration accounting

The source-only inventory SHA256 is `6633766a27073951770290f7d522937b738591f5af6f7f9c4a87d2ac78f560b9`.
The passed ledger SHA256 is `cfdb147ed16b198813f7a5a74e2d80b408f3b727fe210b41f369ccbf38677433`.
Raw file hashes preserve newline bytes. Ledger declaration hashes include
authored trivia and remain the original analyzer fingerprints.

| Source path | Raw SHA256 | Analyzer declarations | Bodies |
| --- | --- | ---: | ---: |
| `src/Slfx77.Multitool.Core/Inspection/IInspectionProvider.cs` | `7dda6934b7b4f88a5cb665f5fcf214a6585c7d5a59757e9982883556b2269a1e` | 1 | 0 |
| `src/Slfx77.Multitool.Core/Inspection/InspectionTriangleFaces.cs` | `42f20d57fdc333288dc43bdad5232badb94187340921d05c125cac34510f0721` | 0 | 0 |
| `src/Slfx77.Multitool.Core/Inspection/SceneTriangleInspectionLimits.cs` | `41778328eed07b8345203ff06965355e69cbbe74ceb6fc7c423690b293f0778d` | 1 | 1 |
| `src/Slfx77.Multitool.Core/Inspection/SceneTriangleInspectionProvider.cs` | `d3e2a93237635ff51bd3fcc50910d78348481a5036adba9bc7bbbf4ff56ea550` | 6 | 6 |
| `src/Slfx77.Multitool.Core/Inspection/SceneTriangleInspectionRequest.cs` | `839d1f1579569b897b59beabb65b694cd8eb78fd34da907e20504b39d6b5d373` | 1 | 1 |
| `src/Slfx77.Multitool.Core/Inspection/SceneTriangleIntersection.cs` | `29c8551480c571f9d69384ddc99ead2ad394df6ce8ab681b3d7ee30c5cf093a5` | 2 | 2 |
| `tests/Slfx77.Multitool.Core.Tests/SceneTriangleInspectionPoseTests.cs` | `33f734d9c5f82143d8245271a9c16362c77e40329d99127bb551993089a37a38` | 5 | 5 |
| `tests/Slfx77.Multitool.Core.Tests/SceneTriangleInspectionTestScenes.cs` | `93a1149c7590a0c0388e6a1bf3200e916e5e0ea89b5863524b5ca5e76bdc8c04` | 8 | 8 |
| `tests/Slfx77.Multitool.Core.Tests/SceneTriangleInspectionTests.cs` | `ed88aa226e422984b381e7b6fd8b3518ee839b8d5eb7a941ea39934cf1d8c243` | 15 | 15 |

The 13 automatic getters perform one fixed-size backing-field read: O(1)
logical time and extra storage, without copying or leasing the returned graph.
Their containing constructors own validation and retention. The abstract
`IInspectionProvider.Domain` getter has no body/backing storage; implementation
and dispatch costs remain external. Returning a reference is not a concurrent
snapshot. These manual hashes cover the complete raw property-declaration line.

| Declaration | Source line | Raw declaration SHA256 | Kind |
| --- | ---: | --- | --- |
| `SceneTriangleInspectionLimits.MaximumTargets.get` | 28 | `251961185bdec26232c3657a86333e3c7ad11eeb516f175a42cc8dde1f6a76ba` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionLimits.MaximumInstances.get` | 30 | `927732630e7a7757c2edd82086f575a053e174c78e01d7f4d6db498bb448edff` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionLimits.MaximumTriangles.get` | 32 | `efe6166027dc21beb77df8be9bcda6c5ee0cc9482fe8e96fa5ed629b2011fcd6` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionLimits.MaximumResults.get` | 34 | `95a2a5ca8c2dc49ecd454ce97381d58e42839c97c1a0f9fb46ce1d7978ceb10a` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionProvider.Domain.get` | 70 | `7b702b8ec6de8d4fae786a51ea4a5041ff55ef08bd1849aa388aed205ee8c6e4` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionProvider.Document.get` | 72 | `b96fb3aed873de2ad98b380da40e41043f6b597118fec3cb9d8d9b4b2fb5d7cf` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionProvider.SceneIndex.get` | 74 | `447b756a09f04cfc9bf1472cd589ae1a06e001cd5537c4d2c9d301d47248db6d` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionProvider.NodeIndices.get` | 76 | `e33abde48cbc9771f32ac11d93d5c0f7d909415732f977a1322df7ee13887eda` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionRequest.Domain.get` | 37 | `7b702b8ec6de8d4fae786a51ea4a5041ff55ef08bd1849aa388aed205ee8c6e4` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionRequest.Pose.get` | 39 | `ac34ed1af8bce2985a58f94f55c4e99ed7be234ebf05039e2b390bcc04935888` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionRequest.ExpectedPoseVersion.get` | 41 | `7906c099cd18143bc8df48517433e002ee4310c78a2363caecb25a8629bb6cff` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionRequest.Ray.get` | 43 | `c8be780cd053fe8b48166e4d94d1d21346b2fd5a23d0abf4c89a13ba86293fa7` | Automatic backing-field read; O(1) |
| `SceneTriangleInspectionRequest.Faces.get` | 45 | `82a0a970797fb3e946b9290e42b67189a294faf568f00c3d2c556f20d1ad7b3f` | Automatic backing-field read; O(1) |
| `IInspectionProvider.Domain.get` | 10 | `4f96395f778de8e95c15d1b42a627f43e4464791884bafa4970b5ad6626ab77b` | Abstract interface getter; external cost |

The private static `NodePlacementGranularity` initializer at provider line 15 has raw declaration SHA256 `b881b4b03825ebd1559845e96d05a4e041105840c296041d0ef0fe227329299e`.
It allocates one fixed-size opaque object per type initialization: O(1) work
and storage plus runtime initialization synchronization. No synthetic authored
constructor ID is assigned. The two implicit test constructors are compiler
generated; fixture lambdas remain charged to their enclosing authored methods.

Static graph projections retain these structural sizes; full graph totals
also include edge kinds and nodes outside those filtered projections.

| Projection | Nodes | Edges |
| --- | ---: | ---: |
| projects | 8 | 10 |
| packages | 23 | 59 |
| types | 395 | 2988 |
| calls | 1358 | 4599 |

Full graph: 1787 nodes and 8643 edges; 123 retained exclusions.
