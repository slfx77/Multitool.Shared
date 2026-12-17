# Written TRS point evidence

Ordinary written animated transforms retain their actual stored quaternion,
translation and scale intervals with the existing local matrix envelope. Point
comparison can contract the complete quaternion polynomial before independently
boxing matrix entries. This addresses the measured upper-arm center-image term
in Reporter; it does not assume matching native and written sample times.

For each output axis the calculation uses the exact quadratic identity
`F(q0+d) = F(q0) + gradient(F)(q0)*d + Q(d)`, with outward interval arithmetic.
It retains the existing quaternion-matrix and scale-store error allowances,
projected by the original point and parent coefficients. The existing unsigned
proof and world-composition rounding are unchanged. All three refined intervals
must be finite and intersect their original images before any are published.
Cancellation also leaves the original result untouched.

The Media producer unions post-sanitation operands across all existing key
branches. A failed branch disables this optional evidence. The hierarchy uses
it only for a single destination factor and homogeneous-one points. Missing
operands, unsupported arithmetic and multiple factors retain the previous proof.
Static no-track rest owners are not enriched by this component. No animation
clip, tolerance, work limit, source normalization or exporter policy is changed.

The proof owns ten intervals and nine errors in four arrays; queries use fixed
stack scratch. The prepared hierarchy reservation rises from 1,024 to 1,536
bytes per written node, retaining the existing 128 MiB total allowance. On the
targeted 64-bit CLR the incremental retained objects are approximately 384 bytes
per enriched local, including its envelope field. This is an analytical layout
estimate, not a measured memory benchmark. Key-dependent processing and scratch
remain the existing bounded window traversal.

## Qualification

Full locked isolated Core and Media builds passed (764 and 260 existing warnings,
zero final errors and no changed-file warnings). All 69 Core and 48 Media cases
passed, including 12 new cases, with no skips. The initial runner path/version
errors and two Media test assertion compile errors have passing successors;
runtime source did not change during these corrections.

[Exact source, commands and results](validation/written-trs-point-evidence-20261013.json)
identify the qualified payload under `TestOutput/written-trs-point-20261013`.
Consumer adoption and Reporter's reduced real-model probe are separate pending
steps. A passing synthetic containment check does not accept that conversion.

The Media test exercises actual encoded GLB LINEAR/STEP playback across an
interior key boundary, including translation and nonuniform negative scale.
Its closed reflection delegate resolves only the internal `TrsPointEvidence`
property and `TryContractProjected` method; that intentional test-only dynamic
edge does not extend the public API.

## Media callable costs

These are source-specific analytical reviews, with source hashes in the receipt.
Let K be admitted keys and B the existing partitioned windows for one local.

| Callable | Time and auxiliary space; external costs |
| --- | --- |
| `ModelGltfTrsPointOperands.Include`, `Merge`, `Attach` | Fixed ten-lane union per branch and constant owned storage. Attach delegates numeric admission to Core and copies supported actual operands. |
| `ModelGltfHierarchyTrsLocals.EncloseDestination` | Preserves existing O(K log K) boundary construction plus B existing branch enclosures; adds O(B) fixed work and one constant-size owner. Existing sampler/interpolation costs are unchanged. |
| `ModelGltfHierarchyTrsLocals.Accumulate` | Existing track/window numerical work plus fixed operand union; no new source read, retained track or callback. |
| `ModelGltfWrittenHierarchyBounds.RequireWorkingStorage` | Existing O(tracks) key-count scan, O(1) auxiliary space; increases reservation before proportional allocation. |
| `WrittenPointBoundsContainEncodedInteriorAndBoundaryPlayback` | Fixed 65 samples and fixed-size channels; exporter/readback costs delegated to real production implementations. No corpus or native-render proof. |
| `IncompleteOperandUnionRetainsOriginalMatrix` | Fixed arrays and three branch updates, O(1) time and space. |
| `CreateDocument`, `ProjectEnvelope`, `GetContract` | Fixed-size fixtures and arithmetic; bounded reflection over the named internal owner/method, with no persistent cache. |


## Core callable review

# Written TRS point evidence: scoped callable review

Analytical review, 2026-10-13. This covers the authored changes in the six frozen Core/runtime-test files below. It is not a benchmark, build/test result, Reporter acceptance claim, or review of the Media producer. No source was changed to prepare this note.

## Exact reviewed sources

Paths are relative to canonical `Multitool.Shared`. SHA-256 hashes are of working-file bytes, including their current line endings.

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `src/Slfx77.Multitool.Core/Models/Export/SceneAffineMatrixEnvelope.cs` | 3715 | `f2e4a6e760dddca6f2b51eb44aece61d510584ed9cf5dbfca1d18be8bdd0a2a9` |
| `src/Slfx77.Multitool.Core/Models/Export/SceneTrsLocalImages.cs` | 8686 | `223dc32c08c456ea9124caf2ac3d4df0c714e076cceaffb94382187e6d482a81` |
| `src/Slfx77.Multitool.Core/Models/Export/SceneTrsPointEvidence.cs` | 12213 | `c57dea73dfdfe56a70872332d279262faef405ea7f89840b9246ebc01ac3feb0` |
| `src/Slfx77.Multitool.Core/Models/Export/SceneHierarchyArithmeticCertificate.cs` | 31045 | `a437956dff5e25ee6a4cbddd66b1dad8ca7cc86bd31ee32ac10c31a3e78bbcd4` |
| `src/Slfx77.Multitool.Core/Models/Export/SceneHierarchyPointComparison.cs` | 83505 | `765a132e922892a729156a8fa68990d4ba309b01913a4373e1a7122097ec104d` |
| `tests/Slfx77.Multitool.Core.Tests/Models/Export/SceneTrsPointEvidenceTests.cs` | 17940 | `267000aa5cf122a6ff44597b923cec056cf727fea7ca991df42f35fc9e3d7597` |

## Cost model and retained storage

The fixed dimensions are point/translation/scale 3, quaternion 4, linear projection/errors 9, and full matrix 16. `Bound` contains two binary64 endpoints. Arithmetic, finite checks, and ordinary array/list indexing are treated as constant work. Public `IReadOnlyList` inputs are accessed a bounded number of times; an arbitrary caller-supplied implementation's getter cost and side effects are external to that bound. Exception construction/unwinding and cancellation callbacks outside these methods are not measured here.

One successful attachment owns Q4/T3/S3 interval arrays and an error9 double array: 232 bytes of numeric payload, **plus** four array headers, the evidence/envelope objects, references, alignment, and runtime overhead. It shares the original immutable matrix component collection; it does not copy those 16 intervals. Existing comparison wrappers share the immutable evidence. Total new retained storage is O(A) for A attached local envelopes; no query cache, track owner, or sampled-key history is retained.

`TryContractProjected` uses 17 stack-allocated Bounds (272 bytes of numeric scratch): center4, delta4, scaledPoint3, column3, completed3. Scalar locals, caller scratch, and call frames are additional. The successful query allocates no heap objects. Factories allocate fixed temporary arrays in existing TRS/matrix kernels; therefore creation has constant peak space and constant allocation volume per attachment, not zero allocation.

## Changed runtime callables

All rows give time / auxiliary space for the callable, with external work stated separately.

| Callable | Bound and external costs |
| --- | --- |
| `SceneAffineMatrixEnvelope(original, evidence)` | O(1) / O(1); allocates one envelope and shares immutable references. |
| `SceneAffineMatrixEnvelope.TrsPointEvidence` getter | O(1) / O(1); no allocation or lazy work. |
| `SceneTrsLocalImages.WithPointEvidence` | O(1) / O(1); null checks, one fixed evidence construction, and one envelope on success. Copies actual operands through `TryCreate`; optional rejection returns the identical original. |
| `SceneTrsLocalImages.Stored` | O(1) / O(1); visibility change only. Existing finite/range checks and endpoint adjustment to included Float32 values remain unchanged. |
| `SceneTrsPointEvidence` constructor | O(1) / O(1); takes ownership of freshly allocated private arrays, with no second copy. |
| `SceneTrsPointEvidence.TryCreate` | O(1) / O(1); checks 4/3/3 shapes, copies ten stored operands, accumulates four squared-norm terms, invokes existing `TryEnclose`, then constructs nine errors. External `TryEnclose` executes fixed TRS/matrix schedules and creates fixed-size temporaries. Unsupported/nonfinite/unrepresentable arithmetic returns null. |
| `SceneTrsPointEvidence.ConstructionErrors` | O(1) / O(1); existing `RotationErrors` and `Matrix` plus nine `ScaleError` calls. Their complete fixed arithmetic/store schedules remain costs of this call; no native execution or sampling is added. Allocates error9 and uses existing fixed matrix/error temporaries. |
| `SceneTrsPointEvidence.TryContractProjected` | O(1) / O(1); checks 3/9/3 shapes and finite lanes, computes four centers/deltas and three scaled point lanes, then three `EncloseAxis` queries. Uses the stack scratch above; cancellation before arithmetic, each axis, and final publication. All three intersections publish together. |
| `SceneTrsPointEvidence.EncloseAxis` | O(1) / O(1); two quadratic evaluations, four derivative products, nine projected construction-error terms, and local translation. Uses scalar interval temporaries only. |
| `SceneTrsPointEvidence.AllFinite` | O(k) / O(1) for its span; all actual callers have k at most 9, hence constant here. |
| `SceneTrsPointEvidence.Quadratic` | O(1) / O(1); fixed three-lane dots, three squares, and a scalar triple product. |
| `SceneTrsPointEvidence.Gradient` | O(1) / O(1); one fixed W derivative or one of three fixed XYZ derivatives. |
| `SceneTrsPointEvidence.Cross` | O(1) / O(1); three fixed triple-product terms. |
| `SceneTrsPointEvidence.Dot` | O(1) / O(1); three products and two additions. |
| `SceneTrsPointEvidence.Finite` | O(1) / O(1); endpoint finite/order checks. |
| `SceneHierarchyArithmeticCertificate.DestinationPointComparison` | Existing O(F) time and constant peak scratch for F destination factors; total temporary allocation can grow O(F). F is capped at 16. Fixed 4x4 folding, reference admission and 16-lane losses remain unchanged. New evidence extraction is O(1), only when F=1. |
| `SceneHierarchyPointComparison` primary private constructor | O(1) / O(1); existing 16-loss copy plus one new immutable evidence reference. |
| `SceneHierarchyPointComparison` completed-copy private constructor | O(1) / O(1); existing fixed comparison copy and a shared evidence reference. |
| `SceneHierarchyPointComparison.TryCreateDestination` roundoff overload | O(1) / O(1); unchanged owner/depth/16-lane qualification and existing fixed `QualifiesLocalRoundoff` work, plus reference forwarding. |
| `SceneHierarchyPointComparison.RefineNativeProjectedDifference` | O(1) local work/space plus existing native projected proof. Adds at most one written query; existing finite/overlap checks and atomic outer publication remain. Native execution count is unchanged. |
| `SceneHierarchyPointComparison.TryCenteredNativeProjection` | O(1) local work/space plus existing native projected proof. Adds at most one written query before the independent native image is subtracted. It operates on private outer scratch; no partial completed bound is published. |

There are no newly authored production local functions or lambdas. Other overloads and helpers in these files are unchanged and are not a new inventory target.

The two projection paths together add at most two constant written queries per visited native edge. The pre-existing exact point/parent guard can skip the centered path. Thus added query time is O(E) for E visited edges, with constant additional peak scratch; E is bounded by the existing depth cap 256. Existing hierarchy traversal, prepaid work admission, node cap 65,536, factor cap 16, and cancellation rules are unchanged. Existing native projected proof dispatch, sign alternatives, normalization evidence, and fixed native arithmetic graphs are external costs already paid by these methods; this change adds no native graph calls. Producer window traversal/sampling and any new Media storage reservation must be accounted for separately.

## Mathematical and fallback assumptions

The producer must establish that all ten captured operands are actual stored **post-sanitation** operands for the same completed local and full parameter window as the original matrix envelope. The factory verifies optional shapes/numeric support, not that semantic relationship. It neither normalizes a quaternion nor assumes unit length or a shared source/written clock.

The projected exact-real quaternion polynomial is quadratic for each fixed realized point, scale and parent projection. Centering retains the full quadratic remainder. Independent boxes cover those realized coefficients without asserting their independence in the real asset or discarding possible correlation. Existing `RotationErrors` uses the proved quaternion norm and zero preceding operand perturbation; existing `ScaleError` retains the final scale store. Those construction losses are projected once using absolute point/column coefficients. Local translation remains; parent translation cancels only in the pre-existing exact-homogeneous-one defect path. No extra Float32 point store is invented, and world rounding remains in the existing outer recurrence.

Only a sole destination factor may carry this evidence into the comparison. No-evidence and multi-factor paths retain the existing proof. Nonfinite or disjoint optional images leave every original lane unchanged; cancellation cannot publish a partial intersection. Written/native images remain independent, so this does not establish common-time correlation or promise Reporter acceptance.

**Integration limit:** the Media static source-no-track `_rest` path remains unenriched. The current producer integration covers its dynamic destination enclosure path, not `_rest`; paired enclosure behavior is unchanged. This note does not count that absent integration as complete.

## Authored tests and helpers

These are analytical bounds for nine declared cases, not run results. External xUnit assertion/reporting overhead is separate. Fixtures are synthetic and fixed-size; no file, corpus, network, or GUI access occurs.

| Callable | Time, space, and executed dependency |
| --- | --- |
| `ProjectedWrittenImageRetainsQuaternionCancellation` (2 cases) | O(K) time for K=65 adjacent W encodings; constant peak live fixture space and O(K) cumulative small-array allocations. Each sample executes fixed `Matrix4x4` scale/quaternion/translation arithmetic and three-axis containment. Strict width improvement is compared to the unchanged coefficient baseline. |
| `EvidenceRetainsOriginalOperandsAfterCallerMutation` | O(1) time/space; fixed factories/projections and post-mutation equality. Tests owned copies and unchanged original components. |
| `UnsupportedAttachmentKeepsOriginalEnvelope` | O(1) time/space; four bounded unsupported candidates and identical-owner assertions, with fixed factory allocations on paths that progress past shape checks. |
| `FailedAndCanceledQueriesRetainAllOriginalLanes` | O(1) time/space; later-lane disjoint, nonfinite and canceled queries. Owns/disposes one cancellation source. Its single authored `Assert.Throws` lambda invokes one query; constant closure/call cost, no hidden iteration. |
| `SingleWrittenFactorImprovesCompleteNativeComparison` (4 cases) | Fixed four hierarchy queries (single/multi-factor plain/enriched), then 3 x 3 x 3 = 27 independently chosen point/native/written samples per case. O(K) sample work, constant peak fixture space, O(K) cumulative sample allocations. Pc24/Pc53 and exact/interval point choices preserve strict improvement, containment, real translation mismatch, and unchanged multi-factor fallback. |
| `AssertExecutedComparison` | O(1) time/space plus fixed native `ComposeWorld` execution and ordinary fixed `Matrix4x4` arithmetic. Independent chosen native/written values and three axes; midpoint mismatch asserted by exact stored-value identification. |
| `Local` | O(1) time/space; existing fixed `TryEnclose` and original envelope's 16-component copy. |
| `QuaternionBox` | O(1) time/space; computes two encoded endpoints and returns four intervals, without enumerating `steps`. |
| `LinearProjection` | O(1) time/space; copies nine coefficients. |
| `Project` | O(1) time/space; two fixed 4x4 interval transforms, bounded arrays and a three-lane slice. Baseline construction only. |
| `Frame` | O(1) time/space; constructs a fixed native frame/SRT and its existing validation. |
| `NativePose` | O(1) for this one-node fixture; fixed native local/world graph executions, 16 world intervals, Q4, one scene/node and one pose. Widens only the admitted world cuts to expose local comparison behavior. |
| `HierarchyBound` | External hierarchy work is O(N*F) preparation and O(D) point traversal under existing fixed matrix/graph costs. Here N=1, F is 1 or 2, D=1. Fixed result3 and one-node certificate storage; no hidden larger fixture. |
| `Samples` | O(1) time/space; allocates three stored values even when endpoints coincide. |
| `Apply` | O(1) time/space; three-coordinate conversion and fixed `Map`. |
| `Map` | O(1) time/space; three affine binary64 dots and a three-value array. The small dyadic fixture supports the stated exact-real comparison without an extra Float32 point store. |

No authored local functions exist in the test file; the cancellation assertion lambda is accounted for above. Static fixture initialization creates one matrix, one vector, and one single-entry parent array, all constant size. The focused class filter is `FullyQualifiedName~SceneTrsPointEvidenceTests`; execution and any qualification outcome belong to the root's coordinated build/test receipt.
