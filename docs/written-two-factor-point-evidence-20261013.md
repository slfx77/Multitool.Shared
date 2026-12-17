# Written two-factor point evidence

The reduced Reporter diagnostic found that each of its six visited joints has
two animated written factors. Both factors retain their actual stored TRS
operands, but the previous point comparison admitted only one factor. The
[attribution receipt](validation/reporter-written-point-attribution-20261013.json)
binds that finding to AWE `ec686b7` and Shared `c5e1f037`.

The implementation adds an optional, bounded projection for exactly two enriched
factors. The existing single-factor path, folded matrices, completed execution
errors, source clocks and tolerances remain unchanged. Missing evidence and
other factor counts retain the original bound.

For row-vector points, both candidates enclose the same exact-real quantity
`p * F0 * F1 * C`, where each factor is affine and `C` is the parent linear
projection:

- The forward candidate contracts `p * F0`, then contracts that complete point
  through `F1` and the final projection.
- The backward candidate forms `D = F1.linear * C`, contracts `p * F0 * D`,
  then adds the separate `F1.translation * C` term.

Each candidate preserves both translations, each factor's existing stored
matrix/scale uncertainty and independent operand ranges. Neither introduces an
intermediate Float32 point store. Executed factor and world multiplication
rounding remains charged by the existing hierarchy recurrence. Every complete
candidate must be finite and intersect the original result before publication;
cancellation leaves that result unchanged.

The helper shares two immutable factor owners. It adds a fixed-size object and
one comparison reference, without copying operands or matrices. Queries use
fixed stack scratch, take constant work per visited hierarchy edge and allocate
no managed query storage. Existing depth, factor and prepared-memory limits
remain in force.

Full locked isolated Core and Media builds passed (764 and 260 existing
warnings, zero errors). All 75 Core and 48 Media cases passed, including six
new cases, with no skips or scoped diagnostics. Frozen source hashes are
unchanged. [Exact qualification](validation/written-two-factor-point-evidence-20261013.json)
records the source and commands. AWE `aa5b7f53` adopted exact `ba194480`;
portable and Windows builds and eight conversion tests passed. The original
Reporter window still declines at `0.0005242160844955159` against `0.0005`; the
`4.983e-14` reduction is negligible. [Consumer qualification](validation/awe-two-factor-point-adoption-20261013.json)
and [Reporter measurement](validation/reporter-two-factor-point-20261013.json)
record that separate outcome. No complete conversion was rerun. Tests cover independent factor, point and projection
choices; both translations and negative/nonuniform scale; ordered parent-chain
execution at PC24 and PC53 precision; and unsupported, disjoint, nonfinite and
canceled fallback. These checks alone do not establish an improved Reporter
bound or complete animated conversion.

## Source-hashed callable review

## Frozen sources

SHA-256 hashes cover working-file bytes, including line endings. The runner checks these hashes before and after each build/test phase.

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `src/Slfx77.Multitool.Core/Models/Export/SceneTrsFactorPointEvidence.cs` | 9239 | `7647d684426480b29aeadcbf8cf413fbfffc58b604ad319ca51081684c9aeee6` |
| `src/Slfx77.Multitool.Core/Models/Export/SceneHierarchyArithmeticCertificate.cs` | 31132 | `696a030ac77cf7c9bed73bbef947df5fe747ab82ac2879569aae1c7901041026` |
| `src/Slfx77.Multitool.Core/Models/Export/SceneHierarchyPointComparison.cs` | 84062 | `26affa651c60ade793e41c602184e27ddd194217d602998793ddef71a502d4c8` |
| `tests/Slfx77.Multitool.Core.Tests/Models/Export/SceneTrsFactorPointEvidenceTests.cs` | 10467 | `cb5a1432d95588e5ded62c356dbfb2ed42137144b553f9b2151e4950dcee890d` |
| `tests/Slfx77.Multitool.Core.Tests/Models/Export/SceneTrsPointEvidenceTests.cs` | 24927 | `46c9a33827915d6c4066dc3c1a0b698a4b9a59707446312a3fcd18e8a0fa7923` |

## Fixed dimensions, ownership, and external costs

Two factors, 3 point/translation lanes, 4 homogeneous lanes, 9 linear coefficients, and 16 full-matrix coefficients are fixed. Interval and ordinary indexed-access operations are constant-time assumptions. Arbitrary IReadOnlyList getter behavior, allocation/GC, exception unwinding, and external cancellation callbacks are outside those primitive assumptions. No clock sampling, track copying, or extra native transform execution is introduced.

The new evidence shares two admitted immutable envelopes. On the target x64 CLR, its approximate object storage is 16 header bytes plus two 8-byte references = 32 bytes; the new comparison reference adds 8 bytes. Completed wrappers share that object. No operand/matrix arrays are cloned. The conservative 40-byte addition fits within the existing extra 512 bytes in the 1536-byte written-node reservation (prior evidence estimate approximately 384 bytes, now approximately 424); these are layout estimates, not measured allocations. Unsupported counts/evidence allocate no helper.

Successful queries allocate no managed heap objects. The helper has 17 Bounds of top-level stack scratch, and candidate A has 17 more; the nested existing single-factor query has 17. Their combined numeric scratch is at most 51 Bounds / 816 bytes, excluding scalar locals, calling frames, and the caller's existing scratch. Candidate B has 12 Bounds and is sequential with A. A makes at most two existing single-factor contractions; B makes one. The two existing native comparison sites can each call this helper, adding at most six single-factor queries per visited native edge. Each remains O(1); the pre-existing capped ancestry traversal and native graph evaluation costs do not change.

Both candidates enclose the same exact-real row-vector quantity ((p*L0+t0)*L1+t1)*C. A contracts the intermediate point without introducing a Float32 point store. B forms D=L1*C and u=t1*C, contracts a separate p*F0*D baseline, then adds u. Actual stored factor construction errors stay in the immutable envelopes/evidence; original factor-product/world rounding stays in the hierarchy recurrence. Independent factor/clock choices are conservatively covered. All output lanes publish together after finite nonempty intersections and cancellation; unsupported/nonfinite/disjoint paths retain the original result. One-factor arithmetic and every missing-evidence or more-than-two-factor fallback remain unchanged.

## Runtime callables

Time / auxiliary storage include the callable's fixed callees unless an external cost is identified.

| Callable | Cost and behavior |
| --- | --- |
| `SceneTrsFactorPointEvidence(first, second)` | O(1) / O(1), shares two immutable references. |
| `SceneTrsFactorPointEvidence.TryCreate` | O(1) / O(1), checks count and two evidence getters; allocates one constant helper only for exactly two enriched factors. |
| `SceneTrsFactorPointEvidence.TryContractProjected` | O(1) / O(1), validates 3/9/3 lanes, one fixed transform, both candidates, and three atomic intersections. Scratch and external single-query counts above. |
| `TryForward` | O(1) / O(1), identity9, intermediate4, secondPoint4; two existing contractions, one transform and one projection. |
| `TryBackward` | O(1) / O(1), 4*3*3 suffix/translation products, one projection and one existing contraction; adds suffix translation afterwards. |
| `Project` | O(1) / O(1), three 3-term dots; no allocation or executed point store. |
| `AllFinite` | O(k) / O(1) for its span; actual k <= 9, hence O(1) in all production calls. |
| `Finite` | O(1) / O(1), two endpoint checks and ordering. |
| `SceneHierarchyArithmeticCertificate.DestinationPointComparison` | Existing O(f) time and temporary allocation volume for f admitted factors and fixed 4x4 arithmetic; peak numeric scratch remains fixed. New work O(1): pair admission after original folding/contribution checks. Existing bounded factor admission/native arithmetic remains external and unchanged. |
| `SceneHierarchyPointComparison(sourceLocal, ...)` | O(1) / O(1), existing 16-loss copy plus two immutable evidence references from a value tuple; no tuple object. |
| `SceneHierarchyPointComparison(source, comparison, ...)` | O(1) / O(1), existing 16-lane snapshot/copies and one additional shared reference. |
| `TryCreateDestination(..., contributions, roundoff, writtenPointEvidence)` | O(1) / O(1), unchanged fixed contribution/parent checks; forwards the value tuple. Only certificate's explicit evidence call needed adaptation; existing default overload/callers remain valid. |
| `RefineNativeProjectedDifference` | Existing fixed coefficient/native point proof plus optional O(1) pair query. Existing native point-image dispatch and arithmetic, and native rounding losses, are unchanged. |
| `TryCenteredNativeProjection` | Existing fixed centered/native projection plus optional O(1) pair query. The caller's point/parent remainder and world-rounding work are unchanged. |

## New/changed test callables

Every authored test/helper has fixed small fixture size; no corpus, I/O, large graph, or unbounded parameter generation is introduced. Xunit assertion/reporting and existing native interval/execution kernels are external costs. Existing assertions remain.

| Callable | Bound and discriminating behavior |
| --- | --- |
| `ContractsEitherFactorBeforeIndependentMatrixBoxing` | O(1) / O(1), two theory cases, two stored quaternion endpoints each. Requires Y width below 75% of the original coefficient baseline with varying first or second factor and both translations. |
| `ContainsIndependentFactorPointAndProjectionChoices` | O(1) / O(1), 16 independent first-W/second-W/point/shear corner samples; negative/nonuniform scale, nonzero translations, and replacing the original list entry after admission. |
| `MissingEvidenceAndFailedQueriesRetainFallback` | O(1) / O(1), rejects count0/1/3 and missing evidence; late disjoint lane, nonfinite projection, and exact-token cancellation retain all original lanes. |
| `Local` | O(1) / O(1), existing fixed TRS enclosure/attachment and its fixed allocations. |
| `Baseline` | O(1) / O(1), original folded 4x4 exact product plus two point transforms; fixed interval arrays. |
| `Stored` | O(1) / O(1), actual ordinary scale/quaternion/translation matrix construction and products. |
| `QuaternionBox` | O(1) / O(1), four interval allocation and stored bit-adjacent W endpoints. |
| `Exact(Vector3)` / `Exact(Quaternion)` | O(1) / O(1), allocates three/four exact intervals respectively. |
| `Columns` | O(1) / O(1), allocates nine exact parent-linear coefficients. |
| `Endpoints` | O(1) / O(1), allocates two stored sample values. |
| `Apply` | O(1) / O(1), three binary64 affine dots, allocates three values; deliberately no intermediate Float32 point store. |
| `AssertContains` | O(1) / O(1), three assertions. |
| `TwoWrittenFactorsImproveActualParentChain` | O(1) / O(1), PC24/PC53 theories; real two-node source/destination chain, two bounds and nine independently executed source/written samples each. Strict Y improvement, nonincrease on all axes, complete containment, and exact known nonzero center mismatch. |
| `ParentPose` | O(1) / O(1), two-node immutable fixture, fixed native BuildLocal/ComposeWorld kernels; deliberate finite leaf world widening exposes local proof. |
| `ParentHierarchyBound` | O(1) / O(1) for the fixed two-node fixture; existing certificate, enclosure and native contraction. General external graph/traversal costs are unchanged. |

There are no authored local functions. The existing single-factor and missing-second-evidence tests remain part of the cohort. Qualification completed: all 75 Core and 48 Media cases pass through maintained Full/locked/isolated builds; consumer adoption and Reporter acceptance remain separate.
