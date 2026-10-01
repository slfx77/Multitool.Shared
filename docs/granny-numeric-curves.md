# Granny numeric curves and transform integration

## Typed Granny 2 pose integration - October 1, 2026

**Current: Granny 2 source frames integrated and checked in Shared.**
Runtime `612a5ede`, test correction `49444333`, and Media cleanup `914ad884`
retain original translation/quaternion/full scale-shear channels through the
actual pose evaluator. Rest, omitted tracks, present partial/empty tracks,
parent dispatch, source remapping, cancellation and bounded double-buffer
publication remain distinct. Native layers currently admit one full-weight
transform contribution per node; unsupported blending is explicitly refused.

Full Core/tests pass all 420 focused cases (41 new), with 197/313 warnings and
zero errors. The new Core S1244 warning is an intentional exact-one admission
check, documented below; the other 196 Core warnings remain. Media passes 33
cases after removing three new nested-conditional findings (201/254 warnings).
Blender passes 53 cases (109/112 warnings). GLB and Blender independently refuse
unimplemented raw-source conversion before writing; this is boundary protection,
not completion of their Granny 2 export paths.

Granny2TypedPipelineNative03 matches all 756 original local poses (42 bound
bones, nine noncycling sample times, two explicit precisions), including all
12,852 flag/component lanes. The actual evaluator also matches 1,512 local/root
matrices and all 24,192 lanes. These are disconnected-root checks, not original
parented skeleton or skinning parity. Inputs and payload hashes are unchanged.
The earlier 150-channel capture retains eight unbound source tracks separately.

Next qualify the complete parented hierarchy and skinning, then adopt the raw
pipeline in AWE and implement independent GLB/Blender conversion. AWE remains
clean `12d58cc` / exact pin `8ecc8b7c`. No GUI/render, consumer migration, full
clip/export, benchmark or release completion is claimed. All owned checks are
terminal. [Receipts](validation/granny2-pose-integration-20261001.json)
and [scoped source review](complexity/granny2-pose-integration.json).


## Original Granny 2 numeric and transform implementation - October 1, 2026

**Current: original Granny 2 numeric sampling and transform arithmetic verified.**
Runtime `d43d369d`, corrected by `fadf9975`, implements raw numeric controls,
common noncycling knot selection and distinct native composite/world paths.
The corrected Full Core/test builds have 196/313 existing warnings, zero errors
and no new findings. Tests03 reuses the completed Core and passes all 224 cases,
including 124 new cases, with no failures or skips. The earlier test-admission
timeout remains recorded; no completed Core compilation was repeated.

Granny2TransformNativeComparison01 matches all 1,596 original matrix pairs:
3,192 matrices / 51,072 lane bits, zero mismatches. This covers 1,524 identity-root
pairs and 72 nonidentity-parent pairs with unchanged input/payload hashes.
The earlier full quaternion pipeline also matches all 702 controlled rotations
without diagnostic sign correction. Numeric unit fixtures retain all 96 original
synthetic samples. These results cover the explicit PC24/PC53 arithmetic and
observed SSE dispatch; CPU fallback/FTZ, full hierarchy and skinning remain open.

LcpNativeReporterSourceCurves01 now retains all 150 original T/Q/S channels across
50 source tracks, with 972 numeric samples and 828 explicit absent-component
skips. Original numeric outputs plus absent-component identities reproduce all
1,512 corresponding controlled-pose T/S fields exactly; eight unbound source
tracks remain separate. Source bytes, output guards and floating-point restoration
pass. This is source/controller input evidence, not managed full-controller parity.

All component source is committed in canonical Shared; all owned checks are
terminal. Next implement the typed GR2 source/controller and its world-composition
dispatch, then adapt AWE without resampling or applying the GR1 policy. Preserve
independent GLB/Blender output and explicit unsupported-fidelity reporting.
AWE `12d58cc` / pin `8ecc8b7c` and peer source remain unchanged.
[63-callable review](docs/complexity/granny2-numeric-transform.json).

## Earlier result - September 30, 2026

Stored-palette dot refinement `06c044c7`, with test-only correction `5d140d7b`,
passes 85 focused cases. Trace14 lowers the remaining bound to
**0.0005157255245918199**, still above unchanged **0.0005**, without admitting
another window. Complete clips, saved readback and writer adoption remain open.
[Current implementation and evidence](#skin-failure-context-bind-comparison-and-stored-dot-arithmetic--september-30)
follow the retained historical checkpoints below. AWE runtime `e0de00df` / pin
`177aea09` includes the independent native layout repair, not this writer change.

## Earlier skin-position checkpoint - Trace12

Canonical Media `a59fb6f5` attaches an owned failure snapshot to the original
position-admission exception: source node, mesh, primitive, vertex, skin, ordered
joints/weights and per-axis errors. It preserves exception identity/message,
early termination, cancellation and the separate direction callback. The
`SkinPositionFailureMedia02` receipt records 18/18 focused passes with the
unchanged Core `782a6ac2` payload. The first build's property-name error is
retained in Media01; it did not run tests or change the reference results.

Trace11 identifies the first refused skin point as node 84, mesh 0, primitive 0,
vertex 137, palette joint 34 → source node 76, unchanged `[1,0,0,0]` weights and
zero weight-conversion error. The diagnostic addition leaves the numeric
Trace10 result unchanged: 64 attempts, 11 accepted windows and 43 pending.

Core `00711ba3` then preserves `point * inverseBind` cancellation in direct
joint-world comparison for the existing exact unchanged single-unit case. It
still charges independently executed source/destination palette and point
rounding, final stores, both skin groupings, all zero slots and flushing. It only
tightens the combined comparison; the separately reported source, destination
and weight errors remain unchanged. Nonunit/changed/multiple influences retain
the previous proof. Original finite admission and cancellation still precede
this optional refinement. Independent numerical source review passed.

`BindComparisonCore01` passes all 56 focused cases, without skips, with 196 Core
and 313 Core.Tests warnings and zero errors. No new findings occur in the new
comparison code; the two previously documented exact-unit S1244 classifications
remain. The Media `a59fb6f5` binary remains unchanged.

`WriterReporterAdaptiveTrace12` is a bounded first-partition trace using those
exact payloads and retained reader `0239331`. At the same 64-attempt cap, the old
refused adjacent interval `[4.967054E-10,4.9670545E-10]` now completes all geometry
at **0.00046567532174693734**, below unchanged **0.0005**; its prior first refusal
was **0.0005112979228902802**. That interval no longer needs singleton children.
Traversal therefore differs: 10 accepted windows / 45 pending is not directly a
success-rate comparison to Trace11's different subdivisions.

The next skin refusal is vertex 155, palette joint 40 → source node 82. The last
attempt's interval `[4.9670634E-10,4.9670684E-10]` rejects at
**0.0005641905247985539**, still with unchanged unit weights and zero weight error.
No complete clip, Cindy, six-case writer gate, saved Blender readback or AWE
export adoption passes are claimed. Do not repeat unchanged capped traces/full
writers; the next refinement must address this measured refusal. These pending
writer changes remain outside AWE's usable scoped GUI pin `efdd5ec3`.

## Earlier integration checkpoints

Shared numeric implementation `7d587f53` / `794270b2`, pose/Blender integration
`8188cd68`, GLB `da7a67aa`, common interval evidence `c0f06c0c`, and compatibility
bridge `e3136128` / analyzer correction `eb567b6d` are committed. AWE integration
`3561498`, export repair `f553f8a`, and test import `c0c54e8` pass the 75 affected
cases. AWE `06fcda8` adopts exact Shared pin `eb567b6d` and passes locked
Windows compilation with Full analysis. These changes continue the existing AWE
animation and portrait work within milestones 3-5 and TB1-TB6. Application
migration remains incomplete.

The retained native SRT scene source is committed as `c2df000e`, its native GLB
carrier as `b4c74d64`, and cross-clip rest retention as `dec840b1` / `4949fb9e`.
Focused checks pass; AWE remains at `043e5fc` with pin `eb567b6d`. Its new raw-source
adapter is pending in the main checkout, without production adoption or a build.

## Implemented

- `SceneGrannyCurve` owns bounded, unchanged one-to-four-component controls,
  signed and repeated knots, a degree and an explicit quadratic terminal interval.
  Sampling uses logarithmic lookup and fixed scratch, publishes atomically, and
  rejects cancellation or nonfinite output. It preserves the existing
  `SceneMatrixCurve` policies, including strict-next degree-zero selection.
- `SceneGrannyQuadraticCoefficients` contains the existing matrix coefficient
  calculation once. Numeric and matrix sampling use it without changing the
  original expression order or the matrix sampler's legacy duration fallback.
  The existing MIT attribution remains in `Models/NOTICE.md`.
- `SceneGrannyComponentConversion` reuses the existing analytic matrix lowerer
  through independent numeric lanes. It preserves source controls, admits at
  most 65,536 source/derived keys and a conservative 128 MiB working allowance,
  and returns compact keys, segment policies and a component-storage bound.
  The bound does not include source/runtime arithmetic, quaternion angular error,
  clock mapping or destination evaluation. No fixed-rate sampling estimate is used.
- AWE retains the curve factory type, position/orientation degree words and raw
  controls. External type-one position curves of degrees zero through two use
  Shared's numeric payload in native and export preparation. Inspection arrays,
  exact bone identity and authored clip duration remain intact. Unsupported
  types/degrees, nonfinite data and repeated position knots produce explicit
  limitations. Self-contained translation and rotation policies remain unchanged.
- AWE's existing selected external-animation and registered idle/portrait paths
  are documented accurately. They already join authored names and parent
  relationships; a new retargeting framework is unnecessary.

`SceneTransformTrack` now retains the immutable numeric curve for keyed translation
and scale. Pose evaluation, composition and inspection preserve its payload;
quaternion admission is deliberately separate. Inclusive degree-zero selection
retains the first equal-or-later control, including duplicate and maximum finite
knots. Conversion reports its successor-boundary displacement in source seconds,
separately from component storage error. A singleton quadratic may retain degree
two with zero terminal duration because there is no interpolation interval.

The Blender writer lowers the actual signed source interval reached by clocks,
retains mixed segment policies and original source metadata, and charges prior
storage error to subsequent clock/handle conversion. It refuses an unsupported
typed curve rather than dropping its clip. GLB preserves the raw descriptor and
emits standard lowered channels; import plays those channels without applying
the source clock again. Both writers share source-interval analysis. Smooth linear
adjacency is exact; genuine jumps and uncertified quadratic interiors between
adjacent Float32 times receive separate time-domain evidence. These changes do not
claim engine-faithful Granny rotation or complete actor rendering.

The actual AWE browser and disk paths use `SceneGltfBuilder.BuildWithGrannyAnimation`
for retained numeric curves. This entry point reuses the same conversion and
budgets while preserving original scene indices, ordinary channels, and native
matrix/presentation sidecars. `GltfDocument.AnimationFidelity` and the bounded
`multitoolAnimationFidelity` carrier expose the scoped conversion evidence.
Unsupported mixed clip clocks and strict matrix interchange remain explicit
refusals. AWE's internal preparation payload does not alter its frozen public
prepared-input fingerprint; original assertions and baseline artifacts are intact.

## Native evidence that constrains the next implementation

Private, ignored evidence is in AWE
`TestOutput/Granny1Abi20260929/rt-evidence.md`, `rt-evidence-summary.json` and
`rt-matrix-comparison.json`. The runtime identifies itself as Granny 1.2b,
win32, 10-4-2000; DLL SHA256 is
`d1b4b5912c7e32d354157a0d510a6af0728e7e3e7665bd637e5387d884c9f4dc`.
No private runtime, model or derived game payload is distributed here.

1. The existing absolute external controls match 34 Jimmy and 31 Cindy named
   bones at time zero within the observed position error of 3.8147e-6. This
   confirms the tested identity/binding path, not whole-actor visual parity.
2. This runtime's degree-zero RT path chooses the first knot **at or after** the
   sample. It differs from the existing matrix helper's strict-next policy.
   Distinct degree-one/two boundaries do not qualify repeated-knot selection.
3. Separate-file runtime calls exposed the previous evaluation until a zero-delta
   `AdvanceTime` flush. Final comparisons use current-time flushed captures;
   earlier captures remain historical. This is an oracle calling convention,
   not a proposed application clock.
4. Ordinary unit-authored quaternion controls produce a nonunit sampled
   quaternion, and the native local rotation-only matrix uses that amplitude.
   At degree-two time .25, the norm is .99717434; exact unit projection changes
   a matrix component by .00524659. A raw sign/magnitude discriminator produces
   a norm near 351 and a much larger matrix difference.
5. Two iterations of `q *= (3 - dot(q,q)) / 2` fit those local samples, but are
   not an unconditional curve rule. The full SRT path changes scale/shear during
   composition, even when authored scale is identity. Rotation-only matrix
   differences therefore do not establish full-world geometric loss.

Follow-up static inspection resolves payload type one to virtual target `1001f8c0`
and raw component sampler `1001fd10`. Curve sampling, SRT composition (`10021b90`)
and world construction (`100220b0`) each have a fast normalization stage with
different summation and float-storage order. Captured control87 is `0x9001f`,
53-bit precision and round-to-nearest. The inclusive selector precedes degree
dispatch; repeated nonzero-degree knots remain outside application qualification.

Full-world captures reject replacing these stages with one normalized quaternion
matrix: the ordinary degree-two sample at .25 differs by .08023129 for a single
fast step, and .00904499 for exact normalization. Raw sign/magnitude controls
produce world entries around 3.193e25. These are finite fixture observations,
not universal error bounds. Translation follows absolute source positions within
the observed 3.82e-5. `rt-curve-normalization-resolved.md`,
`rt-world-corrected.json` and `rt-world-direct-comparison.json` retain the exact
source/runtime identities, raw readback and limits. The initial harness failure
on a nonfinite derived scale decomposition is preserved; the corrected capture
records the actual full matrix independently.

The proposed unit-normalized transform hookup was withdrawn before compilation
or consumer adoption. Its small draft patch remains in ignored local evidence.
Silently normalizing those quaternions would change actual native transforms.

## Qualified Granny 1 arithmetic

`SceneGrannySrt` retains finite position, raw quaternion amplitude and complete
signed scale/shear. `SceneGrannySrtMath` implements the measured rest mapping,
SRT composition, local geometry and parent geometry stages with their individual
Float32 storage boundaries and summation orders. Matrices use Shared's row-vector
convention at the public boundary. Composition does not decompose the geometry
or replace the nonorthogonal quaternion matrix's transpose with an inverse.

The original 0506 loader copies the rest frame without quaternion normalization.
The default animation mapping uses that target rest frame for both operands;
it is not exactly identity for a nonunit source frame. AWE's internal immutable
`GrnRawBindFrame` retains the original unsigned parent word and all 16 float lanes
before existing normalization. Legacy nodes, inverse binds, public fingerprints
and self-contained animation behavior remain unchanged. Conversion to the shared
row-vector convention belongs to the future adapter, not this raw carrier.

`SceneGranny1CurveSampler` is an explicit revision-qualified evaluator over the
existing immutable numeric controls. It does not change `SceneGrannyCurve.Sample`.
It selects the first equal-or-later knot using the incoming double time, then
stores time as Float32 for evaluation. Constructor padding, the degree-one
weighted sum, and degree-two `dt`, `u` and combined-weight stores follow the
measured source. Zero divisors, nonfinite arithmetic and cancellation fail before
publishing any destination components; no constant shortcut or guessed
zero-weight fallback replaces the native expression. This policy does not use
the legacy curve's duration or knot-selection option.

The reusable `SceneScalarTaylorNode` separates an exact-real value/derivative
enclosure from explicitly charged arithmetic and Float32 storage error. Existing
Gamebryo Squad certificates delegate to it with their original operation schedule.
It is preparation for a complete SRT export certificate, not that certificate.

The evidence directory retains `rt-srt-arithmetic.py`, `rt-srt-mapping.py`,
`rt-srt-padded-curve.py`, `rt-srt-derivation.md` and the source-hashed
`rt-srt-final-receipt.json`. Existing captures cover 24 local-to-world pairs and
12 complete target source-to-world samples, including signed nonunit controls.
The independent calculation matches those 12 targets numerically exactly.
The C# tests compare the production implementation directly with the hashed
captures when `MULTITOOL_GRANNY1_ORACLE_EVIDENCE` identifies that external directory.
This scope does not establish universal x87 exponent/subnormal equivalence,
other runtime revisions, a continuous export bound, animation blending or rendered
actor parity. No private input or runtime is copied into tracked tests.

## Typed native scene source

`SceneGranny1SrtCurve` retains the original bind frame and independent position,
raw quaternion and complete scale/shear domains. The qualified default-animation
caller stores time as Float32 before key selection. A partial track starts from
identity components; an entirely absent track is omitted. Three synchronized
scale rows preserve all nine signed lanes without matrix decomposition.

Static evidence in `rt-srt-scale-empty-policy.md` qualifies the nine-lane sampler
at `10020020` and the default caller at `10026a10`. The raw sampler skips absent
channels; its caller initializes partial tracks to identity and skips composition
when all channels are absent. The caller stores incoming double time at
`10026a1d` before widening it for the source sampler. The standalone numeric
sampler's incoming-double selection remains unchanged. These findings reuse the
identified runtime and retained captures; no new runtime process was launched.

The existing `SceneMatrixTrack` carries this source directly. Pose evaluation,
retargeting, clocks, inspection dumps and cancellation use the same scene pipeline.
Typed nodes select the qualified parent-product arithmetic; ordinary nodes keep
their existing behavior. Reset and failed evaluation preserve the published pose.
Two per-node policy bytes across the workspace banks are included in numeric
buffer admission only when a document contains typed sources. Layered local
matrices retain Shared's declared elementwise mixing; native Granny layer blending
is not claimed.

The native GLB matrix protocol adds version two with explicit keyed-matrix and
Granny SRT variants. It stores bind frames, raw controls, knots and clock scalars
in binary accessors, preserving Float32 bits and source identity. Ordinary-only
documents retain version one. The bounded importer restores owned source curves
and rejects unsupported policies or malformed shapes. A native round trip does
not constitute standard GLB or Blender conversion: both still require a certified
lowering of the complete SRT expression.

AWE's pending `GrnSrtCurvePreparation` adapter retains original 0506/1204 values,
transposes each native scale matrix once and delegates evaluation to Shared.
The adapter is not yet wired into production preparation. Its split RT/scale
hierarchy and legacy browser path must be reconciled before consumer admission.

## Remaining implementation and acceptance

- Adopt the typed source in AWE's actual prepared hierarchy and native viewers,
  retaining skin-palette identity and legacy browser compatibility until parity.
- Complete quaternion/SRT conversion through both interchange writers without
  substituting unit quaternion projection for the engine's complete composition.
  GLB and Blender remain independent outputs with retained clips and reported loss.
- Qualify other revisions, repeated nonzero-degree position knots and the existing
  self-contained compatibility policy. Keep them separate from verified external
  type-one position handling; no arbitrary terminal interval or fixed-rate bake.
- Verify native matrices and rendered actor/portrait output against the qualified
  source; repeated knots, other runtime revisions and unmeasured paths remain gaps.

## Focused managed checks

Receipts are under Shared `TestOutput/archive-waveform-20260914`.

- `GrannySceneBuild02` compiles Core and Media at `06c95579` with Full analysis;
  Core has 194 existing warnings and zero errors. Test-only source `093beed7`
  retains those runtime hashes and passes `GrannySceneCoreTests03`: all 171
  affected cases, zero skips, including the retained native source/world evidence.
  The first run's new test conflated exact clock input with native arithmetic
  output; the corrected test retains exact matrix comparisons. The enum-based
  conversion test now exercises the new typed policy's explicit refusal while
  preserving every original keyed-policy assertion. Newly cancelable sampler
  calls use test cancellation without changing original expected values.
- `GrannySceneMediaBuild05` compiles runtime/test source `4949fb9e` against the
  retained Core payload: 197 existing Media warnings, 254 existing test warnings,
  zero errors and no findings in the new component paths. `GrannySceneMediaTests04`
  passes all 91 cases without skips. Both native export intents survive two
  actual binary round trips with exact bind/control/clock bits and evaluated
  poses. The v1 regression also checks geometry and raw matrix identity.
- Failed `GrannyScene*` receipts remain. New fixtures required explicit authored
  components and actual geometry; reflection-disabled test execution required
  direct metadata comparisons. The resulting round-trip check exposed and fixed
  a production importer bug: a matrix channel in one clip erased base components
  used by a standard channel in another. Raw matrix nodes remain undecomposed.
  Final Core/test and Media/test receipts identify their separate source commits
  and payloads; these are incremental checks, not new GUI or publish evidence.
- `GrannySrtCoreBuild01` / `GrannySrtCoreTests01` compile Shared `16e49edb`
  and pass all 62 affected SRT, source-curve, scalar-enclosure and existing Squad
  cases without skips. This includes all 24 captured local-to-world pairs and
  all 12 complete source-to-world targets; the latter retain exact geometry bits.
  Analyzer correction `85668522` passes `GrannySrtCoreBuild02` with 194 existing
  Core and 312 existing test warnings, zero errors and no changed-file findings.
  `GrannySrtCoreTests02` passes all 33 SRT/sampler/scalar cases after that correction.
  Existing Squad arithmetic and assertions are unchanged by overload reordering.
  Explicit fixture paths are recorded separately in each test's `environment.json`.
- `GrannyRawBindAweBuild01` compiles AWE runtime `6deebce` at unchanged Shared
  pin `eb567b6d`; `GrannyRawBindAweBuild02` compiles cancellation-corrected tests
  `9b3b2b3` while retaining hashed runtime/dependency payloads. Application and
  final test warning counts are zero and 14 existing warnings, respectively.
  `GrannyRawBindAweTests01` passes all 79 affected cases without skips. Raw-bind
  retention is integrated; the newer shared SRT arithmetic is not yet adopted
  by AWE's scene or either writer. These checks add no GUI or publish claim.
- `GrannyTransformCoreBlenderBuild04` at `c0f06c0c` and
  `GrannyTransformMediaBuild02` at `7c7e6176` pass Full-analysis incremental
  compilation with zero errors. Remaining warning counts are Core 195,
  Processing 4, Blender 109, Media 199, and their test projects 312/107/254.
  New component findings are corrected. Narrow S1244 exceptions retain exact
  Float32 adjacency, signed-zero equality and zero mathematical slope; epsilon
  comparisons would change source ownership or erase a real component delta.
- `GrannyTransformCoreTests03` passes 148 cases; `GrannyTransformGlbTests02`
  passes all 46 Granny/B-spline cases; `GrannyTransformBlenderTests02` passes
  38 cases. `GrannyTransformBlenderNative02` writes and reopens an actual Blender
  5.1 file and checks 32 sampled location/scale poses plus raw source metadata.
  Every run has zero skips. Build/source/payload identities are in each receipt.
- `GrannyTransformBridgeBuild02` at `eb567b6d` compiles Media and its tests with
  Full analysis: 199/254 existing warnings, zero errors and no new bridge findings.
  `GrannyTransformBridgeTests02` passes all 52 Granny, B-spline and native-sidecar
  bridge cases without skips. Original source metadata, output clip indices,
  bounds, native matrix sidecars, cancellation and refusals are covered.
- `GrannyTransformAwePortable01` builds committed AWE `3561498` against pin
  `7c7e6176` with locked restore and Full analysis: 562 warnings, zero errors.
  The bridge build reuses hashed unchanged dependencies from that full build.
  `GrannyTransformAweBridgeBuild01` compiles the new Media and application at
  `f553f8a` / pin `e3136128` (200/0 warnings), then finds a missing namespace in
  the new test. `GrannyTransformAweBridgeBuild02` at `c0c54e8` compiles only the
  corrected tests (14 existing warnings), retaining the recorded runtime hashes.
- `GrannyTransformAweTests02` passes all 75 cases without skips, including the
  existing native-oracle, matrix, binding and portrait cases and the two new
  browser/disk position-curve checks. Explicit private fixtures are recorded in
  `environment.json`. The earlier 67/73 receipt retains the six compatibility
  failures; all six pass after the source repair without changed assertions or
  regenerated frozen baselines. The test helper's generic `restoreRequested`
  field does not mean test execution performed a restore.
- `GrannyTransformAweWindows01` builds AWE `06fcda8` / exact pin `eb567b6d`
  with locked restore and Full analysis: 758 warnings, zero errors, clean source
  status before and after. The changed component paths have no reported findings.
  `payload.json` records the actual application, Core, Media, WinUI and native
  rendering binaries. This is a Windows compile, not GUI interaction or publish.
- Earlier receipts remain: the initial missing namespace, corrected local
  analyzer findings, an invalid test-filter argument, and two GLB test failures.
  The GLB failures came from the imported SharpGLTF test sampler omitting cubic
  tangent duration scaling. The corrected checks reuse the existing independent
  serialized-key evaluator and still compare actual imported poses; tolerances
  are unchanged. Production code does not call that vendor sampler.
- `GrannyNumericBuild01` compiles Core and its test executable with Full analysis
  at `7d587f53`. `GrannyNumericTests01` passes 122 affected cases without skips,
  including existing matrix-policy and analytic-conversion regressions. The
  build exposed ten local analyzer findings, corrected in `794270b2`.
  `GrannyNumericBuild02` passes with 195 existing Core and 312 existing test
  warnings, zero errors and no changed-file findings. `GrannyNumericTests02`
  passes all 122 cases without skips at that corrected source. Both checks
  retain exact source and built-payload hashes.
- `GrannyRtDegreesPortable01` compiles AWE and tests at `09ca3ef`: zero application
  warnings, fourteen existing test warnings, zero errors or changed-file findings.
  `GrannyRtDegreesTests02` passes all 59 cases without skips, including the three
  new parser cases and existing external-binding, portrait and scale/shear cases.
  `Tests01` retains five failures caused by the omitted private oracle path;
  `Tests02/environment.json` supplies it with source and payload unchanged.
- Builds use the normal 4 GiB admission check, isolated serial compilers and Full
  analysis. Unchanged dependency payloads are reused from recorded full locked
  builds, with before/after hashes retained. These are incremental component
  checks, not fresh clean recursive restore or platform-publish evidence.

No current GUI, publish or full application acceptance is claimed by this
component record. Native observations qualify their stated runtime/input scope;
position adoption does not complete rotation/SRT fidelity or the AWE migration.

## Complete local SRT and native rig integration

`cf1df3bc` adds analytic enclosures for all sixteen local affine components,
their first and second derivatives, and separate runtime-rounding errors. The
certificate executes the qualified operation graph over the existing scalar
interval implementation; it does not fit sampled poses. Inclusive selector
crossings, undefined divisors, nonfinite bounds and the 65,536-boundary budget
remain explicit refusals. Adjacent Float32 selector bridges still require a
separate discontinuity/time-displacement treatment by the output converter.

`898043e4` declares `SceneNode.WorldComposition` independently of animation.
Static, unmatched and reset bones can retain qualified Granny parent arithmetic
without adding dynamic workspace buffers. Composition and node-copy paths retain
the policy; newly introduced placement nodes remain ordinary. Default policies
do not add a field to existing machine dumps. Native `multitoolNodeMatrices`
version two retains policy-only TRS and raw-matrix entries; ordinary output keeps
version one. Standard GLB explicitly reports the missing hierarchy-rounding bound.

`GrannyNativeRigSharedBuild01` compiles Core, Media and their test projects with
Full analysis, zero errors and respectively 194/197/312/254 existing warnings.
`GrannyNativeRigCoreTests01` passes 183 cases; `GrannyNativeRigMediaTests01`
passes 106, both without skips. These include the retained native observations,
independent analytic derivatives, static/animated policy separation, actual binary
round trips and strict unsupported-policy handling. Receipts retain exact payload
hashes. No new native runtime probes or regenerated baselines were used.

AWE `ef6a2bc` retains source curves through its existing exact authored
name/parent mapping. Complete raw local transforms and typed channels occupy the
existing skin joint indices; the old RT parents become identity only in this
native projection. Source-space raw rest worlds supply derived affine inverse
binds. All skin influences and source trees survive. The legacy/browser and
self-animation preparations remain independent. The appearance recipe advances
to v2, invalidating old cached portraits.

An explicitly selected clip with absent channels keeps its timing without
invented motion. Unsupported native binds retain a diagnostic compatibility
preview; direct native construction refuses them. The original factory-zero
external fixture checks that compatibility path; it is not treated as a qualified
type-one source. Existing frozen native captures and legacy parser assertions
remain independent checks.

`a2a85c30` adds explicit Blender planning and execution treatment for declared
native world composition. Planning records `node-world-composition-unsupported`
with no invented bound; execution and direct package creation refuse before
staging any output. `a234b63c` corrects two diagnostic-formatting findings.
`GrannyNativeRigBlenderBuild02` passes with 109 runtime and 112 test warnings,
zero errors and no new component findings. `GrannyNativeRigBlenderTests02`
passes 41 affected cases with no skips. This guard does not complete conversion.

AWE `b2cc32c` pins `a234b63c` and repairs its metadata adapter's independent
matrix/component clip handling. A full-matrix clip no longer erases authored
components needed by a different clip on the same node. Matrix-only targets
retain their existing raw-matrix representation; no components are fabricated.

- `GrannyNativeRigAwePortable01` passes locked Full compilation at `ef6a2bc`
  / `a2a85c30`: 570 warnings, zero errors, clean application status.
- `GrannyNativeRigAwePortable02` incrementally compiles Blender, AWE and tests
  at `b2cc32c` / `a234b63c`: respectively 109/0/16 warnings, zero errors and
  no changed-component findings. The receipt checks unchanged dependency
  hashes against the full build; only the declared Blender correction is rebuilt.
- `GrannyNativeRigAweTests02` passes all 162 selected cases without skips.
  Actual parsed private inputs are compared against the twelve retained native
  observations. Synthetic cases cover raw binds, source forests, all-absent
  clips, unsupported fallback, full skin influences, source ownership, native
  GLB readback, mixed-clip switching and the existing independent legacy paths.
- `GrannyNativeRigAweTests01` retains its 126/127 result. The original
  factory-zero fixture's expected-result helper requested native admission;
  the corrected test explicitly checks refusal and compares both independently
  prepared legacy results through the same disclosed compatibility adapter.
  Original inputs, pose/geometry assertions and frozen native samples are intact.

- `GrannyNativeRigAweWindows01` passes locked Windows Release at `b2cc32c`
  / `a234b63c`: 755 warnings and zero errors, clean source before/after and no
  changed-component findings. `payload.json` records the actual Windows binaries.

These changes do not establish
native inverse-bind or weighted-vertex arithmetic, arbitrary source-world versus
Y-up presentation rounding, other Granny revisions, full actor appearance or GUI
parity. Certified standard GLB and Blender conversion remain separate required
work; native source retention and explicit export refusal do not complete them.

The subsequent Shared readback repair `93868f46` also retains default authored
components required by a basis-only clip when another clip drives the same node
with full matrices. `beb63858` corrects the new test's use of the existing integer
shear-fixture helper. `GrannyNativeBasisMediaBuild01` compiled the runtime with
197 existing warnings before exposing that test-only error; `Build02` compiles
the corrected tests with 254 existing warnings and zero errors. The corresponding
`GrannyNativeBasisMediaTests01` passes all 108 selected cases with no skips,
including two actual round trips with default/nondefault components and a separate
raw-matrix control node. Source/payload identities remain in each receipt.
This later repair is not yet in AWE's verified `a234b63c` pin.

## Bounded local SRT component conversion

Shared `f9ce397c` adds `SceneGranny1SrtComponentConversion`. It derives endpoint
values from analytic point enclosures and adaptively bounds linear spans using
the second derivative. Qualified runtime arithmetic, endpoint storage and smooth
interpolation errors remain separate, with their admitted total at most 1e-6
after normalization. Raw source controls and quaternion amplitudes are retained.
The result's magnitude includes admitted reference envelopes as well as stored
keys; writers choosing another normalization must re-charge the absolute bounds.

Adjacent Float32 selector crossings retain explicit STEP policies with separate
finite time-displacement and complete value-error bounds. Their value loss is
not presented as satisfying the ordinary smooth-span allowance. The converter
retains the 65,536-key limit and 128 MiB working allowance, cancellation and
whole-window refusal when it cannot prove its bounds.

`GrannySrtComponentBuild01` passes Full Core/test compilation with 194/312
existing warnings, zero errors and no new component findings.
`GrannySrtComponentTests01` passes all 30 focused cases without skips, including
eight new checks for signed extrapolation, an independent quadratic derivative,
nonunit quaternion geometry, asymmetric shear, selector jumps, immutable results,
budgets and invalid/canceled inputs. No new native runtime process was invoked.

At that checkpoint, this utility was not wired into either writer or adopted by AWE. Destination
clock/interpolation arithmetic, hierarchy composition, layering, factorization
and vertex displacement require their own bounds; the result does not certify
them. Standard GLB and Blender integration remain independent next steps.

## Independent writer integration — September 30

Shared `451483ee` connects raw SRT sources to Blender matrix channels and retains
their original scalar bits. `fb6bf2bf` adds analytically bounded animated two-TRS
GLB factors, including rank-completed candidates checked against their actual
source matrices. `71a33e28` and `f45f6fa1` propagate independent local conversion
and parent-arithmetic bounds, keeping native document-world evaluation before
ideal output-basis conversion. `7a7ce471` preserves exact zero source error in
that ideal conversion without changing shared scalar or Squad arithmetic.

`fe099ead` connects GLB factor planning, original rest defaults, helper channels,
skin identities and nonexecuting raw metadata to the actual writer. Five new
tests exercise those stages, clock ownership and alternative clips. Standard GLB
publication for these native hierarchies remains refused until destination TRS
runtime, complete hierarchy and geometry evidence are integrated. A serialization
stage test is not complete writer admission or an AWE adoption claim.

The Blender candidate `c9dcf590` adds native LINEAR/STEP evaluation and key-search
bounds, complete rest-and-every-clip hierarchy admission, verified output-root
envelopes, static matrix-preserving layout, retained world-policy metadata and
explicit Blender 5.1.1/build-b70da489d7f4 execution qualification for typed SRT.
Clock, smooth approximation, selector, native evaluation and snap losses remain
separate. Unsupported transform combinations still refuse the whole conversion.
Saved world-matrix tests cover static scenes and same-name clips with missing
tracks; these do not certify skinning, vertices, action blending or pixels.

Validation receipts are beneath `TestOutput/archive-waveform-20260914/`:

- `GrannyHierarchyAffineBuild01`: compiled the initial common hierarchy and
  affine implementation; `GrannyHierarchyTests01` passed 34 with one explicitly
  disabled native-evidence check, and `GrannyAnimatedAffineTests01` passed 18.
- `GrannyOutputHierarchyBuild01`: compiled the output extension. Its first test
  attempt rejected a wildcard filter before running tests. The corrected filter
  ran 41 cases, exposing the exact-zero propagation failure repaired above.
- `GrannyWriterIntegrationBuild01`: all six projects compiled with zero errors;
  Core/Media/Media.Tests/Blender/Blender.Tests/Core.Tests warning counts were
  194/197/254/116/113/312. New Blender findings have source corrections; other
  project counts match their previous baselines. The receipt plus
  `granny-writer-build01-source.json` identifies the tested working source.
- `GrannyWriterHierarchyTests01`: 41 passed, no skips, including retained native
  evidence. `GrannyWriterAffineTests01`: 23 passed, no skips.
- `GrannyWriterBlender01`: 68 passed, three failed, one explicit native test
  excluded. Two failures exposed tiny key spans that native fuzzy lookup resolves
  before easing; the candidate now proves that branch and retains snap/load
  charges. The third was an ambiguous test row query, now exact. Original failing
  numeric fixtures and assertions are preserved. Corrections require a new run.
- The 49 existing Python numeric-animation checks and seven new runtime/static
  admission checks pass. Their AST loader now includes the added production
  helper; no importer behavior is mocked to bypass the new admission.
- `GrannyWriterBlenderNative01`: stopped before launch at the unchanged 4 GiB
  admission gate, with 1.41 GiB free. No saved-file result is claimed.
- `GrannyWriterBlenderBuild02`: the correction rebuild also stopped before
  compilation at that admission gate. The corrected candidate is checkpointed,
  but the three previous failing cases have not been rerun. No check is active.

AWE subsequently adopted the portrait-only backport: runtime `a5771b9`, records
`4fcb0ec`, and Shared pin `e558ea72`. The writer candidates are not adopted.
Skin/geometry, remaining actor/portrait, GUI, platform and release acceptance
remain open. The separate
[WinUI export review](winui-export-review-20260930.md) records narrow application
presentation fixes and their own build/interaction limits.

### Correction execution and static package repair

`GrannyWriterBlenderBuild03` compiles the corrected runtime and tests with
109/112 warnings and zero errors. `GrannyWriterBlender02` passes 72 managed
cases; one explicitly native case is excluded from that managed run. This
closes the three earlier managed failures without changing their numeric inputs
or acceptance limits.

Shared `f103e0cb` fixes a further static-package crash: the importer admitted an
empty animation domain but divided its rest-action budget by the clip count.
An empty domain now reserves no owners or actions. The actual preparation path
still validates matrices, skins and hierarchy before scene construction. Five
static-preparation and 49 existing numeric Python cases pass. Build04 embeds
this correction and compiles with the same 109/112 warnings and zero errors.

`GrannyWriterBlenderNative02` successfully writes, reopens and checks numeric
animation actions and evaluated output roots in Blender. Both hierarchy cases
remain incomplete: the static case reached saved-file readback but its test
oracle used source unit and polygon declarations rejected by the legacy pose
evaluator; the animated case refused at source-point certification before
staging. `368624ba` corrects the comparison coordinate space; the subsequent
HierarchyNative01 receipt exposed the polygon part of that same oracle issue.
The matrix-only oracle repair preserves the exported source geometry and applies
its output units/basis after native source hierarchy composition.

The unchanged animated fixture's generic error propagation exceeds the fixed
1e-6 component allowance. Observed smaller errors identify an overly conservative
bound but do not prove a continuous allowance. Correlated fast-normalization
propagation and the GLB destination-TRS certificate remain active implementation
work; neither these observations nor the passed numeric/root checks establish
complete hierarchy, geometry or consumer acceptance.

### Source and destination runtime corrections

Core `b52d3713` retains the original qualified operations, controls, reference
values and derivatives while tightening the independent error bounds. A fixed
1,024-operation trace accounts for repeated intermediate values through the
existing SRT expression; unsupported trace refinement retains the prior scalar
proof. Its scratch has an explicit 128 KiB charge inside the unchanged working
budget. Caller-time error covers only rounding cells reached inside the original
closed interval, including non-Float32 interior times; exact Float32 points store
without an invented cast error. The original 1e-6 allowance is unchanged.

`GrannyWriterCorrelatedCoreBuild04` passes Full Core and test compilation with
194/312 existing warnings and zero errors. `GrannyWriterCorrelatedCoreTests02`
passes all 65 cases, no skips, in 18.478 seconds. This includes the original
hierarchy parent over its entire interval, the independent GLB source fixture,
raw-control retention, reference/derivative invariance, quantization and bounded
fallback. Earlier failing receipts are retained: Core destination tests 50/51,
then correlated tests 54/55; two intermediate builds exposed scratch-span
lifetime declarations and a missed overload caller. This suite timing is not a
before/after throughput benchmark: the original parent formerly refused early.

GLB `471f211d` adds a local destination certificate for the pinned SharpGLTF
sampler and .NET 10 arithmetic, including time fractions, quaternion interpolation,
conditional normalization, vector interpolation and local matrix construction.
`8bd5e827` admits exact key selection and gradual-underflow time intervals without
assuming binary64 playback times between adjacent Float32 keys. `8ee6845e`
retains these exact factor-bound results in actual writer planning and separate
runtime, ordinary-local and selector fidelity rows. The earlier source/clock/
ideal-factor bounds remain separate. Arbitrary glTF consumers, rounded factor
products, complete hierarchy, output-space geometry and skinning remain outside
this certificate; existing whole-writer publication guards stay in place.

`GrannyWriterDestinationTargetsBuild01` passes Full Media/Media.Tests and
Blender/Blender.Tests compilation with the prior 197/254 and 109/112 warning
counts, zero errors and no new component diagnostics. Against those exact built
payloads:

- `GrannyWriterDestinationMediaTests02`: all 36 pass, no skips, 4.769 seconds.
  Actual encoded GLB sampling covers changing rotations, conditional normalization,
  exact/subnormal timestamps, selector bridges, clocks and retained writer bounds.
- `GrannyWriterBlender03`: 72 pass in 93.517 seconds; one native-only case is
  excluded from this managed run. No managed failure remains in this scope.
- `GrannyWriterBlenderNative03`: all four native checks pass in 119.427 seconds.
  The managed-only root case is excluded here and passes in the managed suite.
  Blender saves and reopens numeric actions, output roots, static hierarchy and
  the original animated hierarchy through same-name clip switching. This closes
  the two earlier hierarchy failures without changing their source geometry,
  original animated controls, comparison assertions or numerical allowance.

The managed Blender run increased from the earlier 20.470 seconds to 93.517
seconds. These are suite observations, not an isolated throughput benchmark.
Repeated conversion in admission, fidelity analysis and packaging is a concrete
next optimization target. Inspection also found a redundant typed-SRT ordinate
conversion and reverse-trace work on exactly unreachable adjoints. Reuse must
remain inside a bounded plan/request owner, preserve exact source and clock/window
identity, retain separate clip metadata, and never cache cancellation or failure.
No cache or performance fix is claimed by this checkpoint.

The original Media 28/31 and native hierarchy failure receipts remain retained;
their original encoded and saved-file fixtures now pass. All owned checks are
terminal, with no Blender process left running. AWE remains on the reviewed
portrait pin and has not adopted these writer changes. GLB hierarchy and geometry,
skin/vertex arithmetic, preparation performance and consumer acceptance remain
outstanding; the overall six-milestone program is incomplete.


### Bounded preparation reuse and measured improvement

`5d844480` retains completed immutable SRT conversions within the writer plan and
its package requests. Admission, fidelity, resolve and mapping share the same
owner. Its key uses exact track and clock references, width and playback-duration
bits; names and per-clip metadata remain separate. Retention is limited to 64
entries and 16 MiB, with FIFO eviction and conservative charges for both source
and destination arrays, interval certificates, enclosures and bookkeeping. Raw
source buffers remain borrowed from the immutable document. Oversized results
remain usable without retention. Failures and canceled work neither publish nor
evict successful entries; cancellation applies to cache hits too.

The same increment skips exact-zero reverse adjoints before outward arithmetic
can invent tiny contributions from unrelated branches. Nonzero sensitivities,
including tiny ones, retain their error contribution. Source controls, reference
values, derivatives and numerical acceptance limits remain unchanged.

`b99829cd` and `c504b159` correct the two new analyzer findings (parameter order and
lookup style). Final Full compilation passes with baseline Core/tests warnings
194/312 and Blender/tests 109/112, zero errors. Intermediate build receipts remain
retained. All receipts are under `TestOutput/archive-waveform-20260914/`:

| Receipt | Result | Duration |
| --- | --- | --- |
| `GrannyPreparationCoreTests01` | 67 passed, no skips | 10.848 s |
| `GrannyPreparationCacheTests01` | 8 passed, no skips | 2.720 s |
| `GrannyPreparationBlenderTests01` | Existing 72 passed; native-only case excluded | 13.634 s |
| `GrannyPreparationBlenderNative01` | 4 actual Blender save/reopen checks passed; managed-only case excluded | 45.542 s |

The unchanged managed suite previously took 93.517 s at b52d3713; the four native
checks took 119.427 s. The new cache tests run separately. This is evidence for the
identified fixture-suite bottleneck, not an isolated universal throughput claim.
The cache tests cover source/window/clock identity, immutable buffer reuse,
cancellation, failed input, both retention limits, oversized results and actual
plan-to-request-to-manifest ownership. Existing tests still check raw source bits,
independent clip metadata, original hierarchies, output basis and saved-file values.
Core's 5d844480 payload is unchanged by the later Blender-only corrections.

All checks are terminal. AWE remains on the portrait-only e558ea72 pin; these
writer changes are not yet adopted there. GLB hierarchy/geometry and skin bounds,
large multi-track/clock-specific performance and consumer/release acceptance
remain outstanding. The full six-milestone program is still active.


### Selected rigid GLB hierarchy admission

`da7ebc07` connects original rest matrices, actual two-TRS factor buffers and
coordinate-root storage to the existing Core hierarchy arithmetic. Each original
clip starts independently from rest; typed Granny targets activate native parent
arithmetic only in their active clips unless the node explicitly declares it.
Selected descendants keep their original parents. Original node identity survives
helper insertion and output wrapping; excluded nodes retain nonexecuting source
policy metadata without receiving an output-position claim.

`SceneHierarchyPositionCertificate` propagates a common exact-real reference to
rigid point or box bounds. The source point rounds in document space before ideal
output conversion. The destination includes its rounded hierarchy and point
evaluation. The declared point premise is binary32 round-to-nearest with arbitrary
association, fused subsets and optional FTZ/DAZ; it is not an unqualified assertion
about every engine vertex kernel. Per-node boxes avoid per-vertex/per-phase matrix
allocations. Limits are 65,536 source nodes, 1,048,576 node-phase visits and
33,554,432 vertex visits. The existing position allowance remains `.0005 * Scale`.

The first actual publication fixture failed with a 2872.100601932479 position
bound. Reflection against the exact built fixture established a factor bridge
charge of 1024.0000000000043 for an almost-zero selector window, despite source
error of about 4.1723e-7. `269b0077` uses the existing endpoint/analytic curvature
proof before the broad bridge fallback; source discontinuity and time losses
remain separate. It also proves the actual .NET 10 weighted branch for exactly
equal or sign-equivalent quaternion endpoints, including a rounded-dot branch
test and weighted-operation error. General rotations, conditional normalization,
ordinary component budgets and original raw controls are unchanged. Seven new
cases cover equivalent signs, threshold fallback, ambiguous arcs and real jumps.

The pinned SharpGLTF `rest-matrix.1` patch avoids decomposing a stored matrix when
the selected clip has no TRS channels for that node. Actual transform channels
retain their existing path. `PATCH.json.additionalPatches` records the exact
owner-extracted-file baseline, upstream origin and hashes; historical combined
patches and imported MIT obligations remain intact. Production and Media.Tests
load identical SharpGLTF/Core/Media hashes. The tested Media runtime is 269b0077;
Core and SharpGLTF remain source-identical da7ebc07 payloads.

Test-only checkpoints `e39a9b7b` and `04af577a` correct the source comparison setup:
the pose evaluator receives original nodes, meshes and clips in document space,
while the actual writer still receives all original units, axes and layers.
Output conversion is independently applied to the source points. No exported
fixture, geometry, raw control, expected output or numerical limit was weakened.
The earlier unit/layer interpretation failures are retained alongside the original
bound failure.

All receipts are under `TestOutput/archive-waveform-20260914/`:

| Receipt | Result |
| --- | --- |
| `RigidHierarchyBuild01` | SharpGLTF/Core/tests/Media/tests compile; eight new findings subsequently resolved or narrowly justified |
| `RigidHierarchyCoreTests01` | 75 passed, no skips; 7.870 s |
| `RigidHierarchyDiagnosis01.json` | Exact pre-fix loaded-payload identity and bridge/ordinary error values |
| `RigidHierarchyBuild02` | Corrected Core tests and Media runtime compile; two remaining new test findings subsequently addressed |
| `RigidHierarchyPositionTests02` | Rebuilt position subset: 8 passed, no skips; 1.394 s |
| `RigidHierarchyTestsBuild04` | Final Media tests compile; 254 existing warnings, zero errors |
| `RigidHierarchyMediaTests04` | All 59 affected cases passed, no skips; 2.011 s |

Final affected warning totals are Core 194, Core tests 312, Media 199, Media tests
254 and imported SharpGLTF 41. These remaining findings are not clean-quality
acceptance. No new component diagnostics remain. Two scoped test-only exceptions
retain exact authored key identity (S1244) and refusal to recursively delete
outside the uniquely owned temporary directory (S3877). Compilations use Full
analysis, existing locked assets, isolated serial compilers, the 4 GiB admission
check and the maintained coordinator; they are not clean-recursive-publish checks.

The original encoded fixture now passes complete rest/all-clip readback, two
same-name clips, timing-only hold metadata, native versus implicit source policy,
coordinate roots, selected/excluded identities, raw controls and actual point
displacement. Unsupported skinning, morphs, lit normal/tangent transport, mixed
component transforms, presentation extensions and excessive position error remain
explicit refusals. Cancellation before analysis and at actual publication remains
covered. No arbitrary-viewer, rendered-pixel or full-character claim is inferred.

AWE remains clean at 4fcb0ec / pin e558ea72 and has not adopted these writer changes.
The prior Blender saved-file checks were not repeated for this GLB-only change.
All owned checks are terminal. Deformation/direction/remaining transform evidence,
AWE adoption, actor/portrait parity and consumer/platform/release acceptance remain
open. All six milestones and TB1-TB6 remain active; no new backup, checkout or
public publication occurred.


## Selected GLB skin and authored-direction admission

Implementation/tests `d5bb5809`, runtime correction `0a1131a6`, extend the previous
rigid proof with selected skin positions and authored lit normal/tangent/bitangent
transport. No source control, fixture, component allowance, `.0005 * Scale`
position allowance or 0.1-degree direction allowance changed.

Core owns palette preparation and the complete ordered influence certificate.
It preserves original source weights, repeated/zero/signed slots, actual stored
destination weights, exact inverse binds and source/destination output order.
Source points use the maintained ordered binary64 accumulation followed by one
Float32 store; destination bounds cover all-slot binary32 weighted-point and
weighted-matrix schedules, arbitrary association, fused subsets and FTZ/DAZ.
Media uses the writer's existing signed-lane policy and the exact shared per-lane
conversion. It requires every palette joint in the retained proof forest and
never applies a skin instance's mesh-world transform twice.

The separate direction certificate uses the complete blended map before inverse
transpose. It preserves determinant signs, conditioning, raw forward tangent and
signed bitangent inputs, actual rounded written directions and source Float32
storage before ideal output conversion. Its named destination profile uses
binary32 scaled cofactors, correctly rounded normalization and gradual underflow.
It does not qualify approximate reciprocal/rsqrt, FTZ/DAZ direction arithmetic,
cross products reconstructed after transformation, normal-map sampling or pixels.
Broad intervals without a determinant/direction floor explicitly need narrower
certified windows; they are not silently treated as static.

Both certificates keep a common exact-real reference and separate source/target
errors. Skin comparison references now use the hierarchy's exact construction
order: equivalent three- and four-term outward-interval calculations had different
endpoints and could falsely fail strict output-context validation. The correction
preserves arithmetic order and ownership instead of weakening equality.

Work bounds remain explicit: 65,536 nodes/joints per palette, 1,048,576 node- or
joint-phase visits, 33,554,432 scanned vertices, 67,108,864 influence/direction-phase
visits and 65,536 slots per vertex. Palettes are prepared once per skin/phase;
scratch slot arrays are reused across vertices. These limits are not a benchmark.

| Receipt | Result |
| --- | --- |
| `DeformationBuild01` | Full affected graph compiled; six new analyzer findings examined |
| `DeformationCoreTests01` | 38 passed; no skips |
| `DeformationMediaTests01` | 148 passed; no skips |
| `DeformationBuild02` | Final graph compiled, zero errors; warnings 195, 312, 201, 254 for Core, Core tests, Media, Media tests |
| `DeformationCoreTests02` | 38 passed; no skips |
| `DeformationMediaTests02` | 148 passed; no skips |
| `DeformationPayload02.json` | Built and test-loaded Core, Media and patched SharpGLTF hashes match |

Receipts are retained under `TestOutput/archive-waveform-20260914/`. Checks use the
maintained coordinator, 4 GiB admission, isolated serial 8 GiB-capped compiler,
Full analyzers and existing locked assets. They are not clean recursive publish
or GUI/platform acceptance. No new actionable component finding remains. S1244
is narrowly excepted for exact stored-weight equality in
`SceneSkinPositionCertificate.EncloseBox`, exact unit-normal storage identity in
`ModelGltfDirectionStorage.Normal`, and the exact unit-weight-sum branch in
`ModelGltfSignedLanes.WrittenWeight`; replacing these with tolerances would suppress
real conversion changes or alter the original writer's storage policy. The existing
certificate exceptions retain explicit numeric API parameters and exact interval
identity. Test cleanup refuses paths outside each uniquely owned temporary root.

Saved-file tests cover six complete influences and padding, nonunit source sums,
nonidentity binds, non-topological joints, differently placed shared skins, all
original clips/rest, source metadata, actual normal/tangent storage changes,
reflected/sheared maps and independent source arithmetic. Counterexamples verify
that four-slot truncation and a second mesh placement violate the unchanged bound.
Singular, flat, missing-direction, morph, stale/canceled and malformed inputs keep
explicit refusals. Existing geometry/signed-lane/direction tests also pass.

AWE remains clean at `4fcb0ec`, exact Shared pin `e558ea72`; no application adopts
this writer increment yet. Morphs, mixed component tracks, surface-derived
directions, certified subdivision for broad animated maps, specialized presentation
and actual actor export/render parity remain open. Previous Blender, portrait and
GUI results stay scoped to their original payloads. All checks are terminal and
all six milestones/TB1-TB6 remain active. No new backup, checkout or publication.

## Retained animation windows and authored Blender rest transforms

Shared `f894689f` adds synchronized GLB hierarchy windows over the union of the
already-emitted factor keys. Every original clip and rest phase remains required.
Failed whole-clip attempts contribute no maxima to the published result, but do
consume the same bounded work allowance as admitted windows. Local windows retain
their original source/factor owner, selector bridges and source/clock errors;
they neither resample keys nor change controls. The fast path remains one proof
per phase. Reported counts distinguish phases, admitted windows and all attempts.

Shared `bd961b8b` fixes an actual AWE Blender adoption blocker: its authored `yup`
ancestor now uses the retained exact rest matrix in a complete certified native
hierarchy, with identity basis and source TRS preserved as metadata. Ordinary
component-animated packages retain their separate path. Native hierarchies with
unproved component/Euler/basis animation still refuse before staging. Saved-file
readback covers static and animated parents, the AWE-shaped ancestor and clip
switching; no source component or numerical allowance changes.

The first window run exposed two conservative source-bound failures, repaired in
`42b6291b`: degree-one interpolation carries the shared coefficient perturbation
once as `|B-A| * coefficientError`, while charging every actual native arithmetic
operation; an entire runtime interval that provably rounds to one Float32 value
uses that exact stored-image error. Reference values and derivatives are retained.
No sampled residual is used as a proof. Prefix, suffix, extrapolation, signed and
subnormal values, quantizer boundaries and the original dense-key/held-rotation
fixtures remain covered. Independent review found no defect in either refinement.

| Receipt | Source and result |
| --- | --- |
| `WriterWindowsBuild01` | `bd961b8b`; four affected projects build, zero errors; new findings corrected in `8124de4d` |
| `WriterWindowsPython01.json` | `bd961b8b`; 57 importer/layout/numeric Python checks pass |
| `WriterWindowsMedia01` | Test-filter invocation rejected; no executed tests |
| `WriterWindowsMedia02` | `bd961b8b`; 57 pass, 3 fail; unchanged fixtures expose source-bound failures |
| `WriterWindowsBlender01` | `bd961b8b`; 28 pass, 5 stale/assertion-selection failures corrected in `8124de4d`, 1 explicit test excluded |
| `WriterWindowsBlenderNative01` | `bd961b8b`; 3 actual Blender 5.1 save/reopen cases pass |
| `WriterWindowsBuild02` | `42b6291b`; all six affected projects build, zero errors; existing warnings remain |
| `WriterWindowsCore01` | `42b6291b`; 34 pass, no skips, including original source-bound regressions |
| `WriterWindowsMedia03` | `42b6291b`; 59 pass, 1 conservative destination rotation-bound failure, no skips |
| `WriterWindowsBlender02` | `42b6291b`; 33 pass, 1 explicit native test excluded |
| `WriterWindowsBlenderNative02` | `42b6291b`; 3 actual Blender 5.1 save/reopen cases pass, no skips |
| `WriterWindowsMediaBuild03` | `b3305e0f`; Media and Media.Tests compile, 201/254 existing warnings, zero errors and no new scoped findings |
| `WriterWindowsMedia04` | `b3305e0f`; all 63 affected cases pass, no skips, 30.998 s |
| `WriterWindowsPayload03.json` | Production and test-loaded Core/Media/patched SharpGLTF hashes match |

The remaining GLB rejection was the destination's general sine-branch allowance
being charged to provably near-collinear weighted interpolation. `b3305e0f`
bounds the strict stored-dot/sign decision, shared fraction error and actual
weighted operations directly. The original amplitude, normalized arc curvature,
norm floor and both sanitation branches remain included. Uncertain decisions
keep the conservative general proof. Encoded positive/antipodal changing keys and
threshold uncertainty are covered; the original rotating lit fixture now passes.
Independent review found no defect in this refinement. The `.0005 * Scale`
position limit and all original controls remain unchanged. `e0a37592` removes the
new CA1861 test diagnostic by reusing its immutable expected array; the earlier
native Blender results are not reclassified as testing a changed runtime.

AWE `ea70167` adds six explicit production writer cases for Jimmy, Cindy and
Reporter model/idle pairs, separately for GLB and Blender. They exercise the
registered source, reader, writer and saved-file readback, after source retirement.
After the Shared checks, AWE `0239331` adopts exact pin `b3305e0f` in its canonical
checkout. `WriterCorpusAweBuild01` passes locked portable Release compilation
with Full analysis, 566 warnings and zero errors; neither new corpus test file
has a diagnostic. Its wrapper recorded the older commit before pin checkout
returned. `launch-source.json` records that actual dotnet compilation began after
the submodule checkout and parent commit, and `loaded-payload.json` confirms AWE
and tests identify `0239331`, with Core/Media/Blender identifying `b3305e0f` and
the intended patched SharpGLTF. The original wrapper fields are retained; this
is not clean-checkout publish or Windows GUI acceptance.

`WriterCorpusAweTests01` executes all six cases with the present private fixtures:
zero pass, six fail, no skips, 84.959 seconds. These failures remain open:

- Jimmy and Cindy, both formats: source endpoint certificates at zero exceed
  the unchanged `1e-6` component budget. The first reported totals are
  `1.1423146005562665e-6` and `1.916416153175915e-6`; GLB reports additional bone
  endpoints and an interval reaching Float32 time resolution. The synthetic
  source-bound repairs do not establish these production characters' acceptance.
- Reporter GLB: its remaining matrix/affine-basis animation path is explicitly
  rejected. Implement its applicable existing normalized animation path without
  dropping channels, then rerun the same production case.
- Reporter Blender: the first run stops before native launch at the 4 GiB free
  memory gate. With memory recovered, the isolated unchanged case
  `WriterCorpusReporterBlender02` successfully writes the file, but its separate
  saved-file readback launch is refused at 3,666,575,360 available bytes. This
  proves conversion ran, not saved pose fidelity; the case still fails.

All build/test processes are terminal. AWE's source/pin integration is committed,
but character writer acceptance is incomplete. The currently open Windows GUI
remains the earlier reviewed portrait payload. Current portrait presets,
authored-gaze limitations, morph/mixed-channel work, other platform checks and
the six-milestone program remain open as previously recorded. No corpus copies,
new checkout, backup, native DLL probe or public publication was introduced.

The bounded follow-up locates the next source-proof seam at the degree-two
numeric sampler's `SceneGranny1SrtCertificateArithmetic.Store`: its generic
Float32 allowance becomes an independent `Trace.Source` error before downstream
rounded-image contraction. Extend the complete-runtime-box contraction there,
preserving the exact-real reference and derivatives, then reassess remaining
shared quadratic coefficients. This is a repair lead, not a claim that it closes
every production failure; endpoint observations alone are not continuous proof.

Reporter investigation locates both ordinary matrix and post-TRS basis guards in
`ModelGltfAdmission` and strict `SceneGltfBuilder`. Reuse existing matrix component
conversion, affine factorization/helpers and complete hierarchy certification;
preserve original skin identities and clip-dependent basis behavior. Exact
Reporter channel/basis counts were not measured because the bounded read-only
dump timed out at memory admission. Do not reinterpret the generic refusal as
proving that only the basis path is missing, or substitute native-only sidecars
for standard GLB animation.

### Numeric stores, quadratic coefficients and Reporter census — September 30

Shared `3e4d6350` contracts a numeric Float32 store only when both endpoints of
the complete incoming runtime interval round to the same finite value. The
original reference and derivatives remain unchanged. `ffe184e5` then bounds the
quadratic sampler's shared coefficient errors against control differences,
charging its original arithmetic order and final store separately. Neither
change alters controls, source execution, the `1e-6` allowance or the independent
destination/geometry limits.

`WriterNumericStoreBuild01` and `WriterQuadraticBuild01` compile Core and
Core.Tests with Full analysis, isolated serial compilation and the normal
4 GiB admission gate. Both have 195/312 existing warnings, zero errors and no
new changed-file diagnostics. `WriterNumericStoreCore01` passes 43 cases;
`WriterQuadraticCore01` passes all 47 affected cases without skips. These are
component checks, not consumer or platform acceptance.

Two bounded diagnostics reuse the original AWE reader/test payload and load
canonical Core explicitly before it. They record each actual loaded assembly
and source-pair hash; this deliberately mixed payload is not an AWE adoption.
The store-only run passes Jimmy's first track, refuses its second and cancels
its third at the 100-second overall deadline; Cindy was not reached. The
quadratic run examines only the first three of Jimmy's 34 and Cindy's 31 tracks,
with ten seconds per track and no tolerance changes:

| Source | Passed | Refused | Canceled |
| --- | ---: | ---: | ---: |
| Jimmy, first three tracks | 1 | 1 | 1 |
| Cindy, first three tracks | 1 | 2 | 0 |

Each first track emits five keys with normalized bound `2.78155e-7`. Jimmy's
second still reaches Float32 time resolution; its third exhausts the diagnostic
time allowance. Cindy's next failures are endpoint totals `1.043681002e-6` and
`1.003690651e-6`. The source-proof work is improved but incomplete. Full writer
tests were not rerun against an unchanged failing consumer. Receipts are
`WriterNumericStoreCorpusDiagnostic01` and `WriterQuadraticCorpusDiagnostic01`;
the original executed scripts and earlier failures remain preserved.

`ReporterAnimationCensus01` successfully reads the exact production pair through
the compiled AWE reader. Its four-second clip has 81 ordinary unclocked LINEAR
TRS tracks (42 translation, 39 rotation), each with 241 keys, and one unclocked
ordinary singleton NEXT_KEY matrix track. The latter targets node 50
`Box07_scaleShear`, parent 8 `Box07`, skin 0 slot 8. Its reflected/sheared rest
and clip matrices differ by up to `5.96046447753906e-8`; both must survive.
TransformBases is empty. The earlier generic matrix/basis refusal therefore
did not identify an actual Reporter basis channel.

`WriterCorpusReporterBlender03` again writes successfully, but its separate
saved-file readback cannot start at 3,649,753,088 free bytes under the unchanged
4 GiB admission rule. It remains one failed case, with no saved-pose result.
No further identical retry was made. AWE remains clean at `a36b6de`, with the
previously compiled `0239331` runtime and exact Shared pin `b3305e0f`; only its
documentation differs. Ordinary GLB singleton/parent-animation integration is
the separate active implementation, not yet counted as production acceptance.

### Ordinary matrix and TRS GLB integration — September 30

Shared `922befc0` connects ordinary unclocked singleton matrix tracks to the
existing affine factor, destination and hierarchy pipeline. It preserves the
original rest matrix separately from the clip matrix, original skin indices,
reflections and shear. A source-only `multitoolMatrixSources` carrier retains
the original matrix bits, time, interpolation and helper identities; it does
not substitute a native sidecar for standard GLB animation. Moving ordinary
matrices and transform bases remain explicit unsupported cases.

Ordinary unclocked LINEAR/STEP TRS channels can accompany these matrix tracks.
Their original keys remain unchanged. The local certificate compares the actual
Core and pinned SharpGLTF samplers against one common quaternion expression,
including their different time arithmetic and normalization. Complete hierarchy
checks reuse original key boundaries when a whole-clip enclosure is too broad;
they do not add keys or change the fixed loss allowances.

The first build found a test variable typed as the abstract plan; `ca2093ec`
fixes that compile error and documents exact-domain comparisons. The next build
passes with zero errors, 205 Media warnings and 254 Media.Tests warnings. Its
75-case run passes 73 cases, including all seven new direct sampler cases.
The two failures are retained: ordinary-parent integration exposed cancellation
in midpoint/radius interval reconstruction near zero, and an existing refusal
assertion requires the lowercase word `component`.

`393d9a02` preserves supplied, already-enclosed interval endpoints directly,
fixes that message without changing the refusal, and removes the four new
Media analyzer findings. The interval factory documents that callers must
supply rigorous bounds; it introduces no epsilon or relaxed domain guard.
The unchanged saved-file singleton test remains the regression check.

`WriterReporterGlbDiagnostic01` and `02` stopped before writer planning because
the reflection host first wrapped a path as a PowerShell object, then failed
to resolve ImageSharp. These are harness failures, not production writer results.
Their executed scripts and exact mixed payload hashes remain available. The
corrected diagnostic explicitly binds dependencies before reading the same
production pair; it still does not count as consumer adoption.

`WriterOrdinaryMatrixBuild03` compiles Core, Media and Media.Tests at `393d9a02`
with Full analysis and the existing isolated/serial build policy. It passes
with 195/201/254 existing warnings and zero errors. The four new runtime
diagnostics from build 02 are gone. No GUI, publish or new consumer build is
implied by this component result.

`WriterOrdinaryMatrixTests02` cannot start: it exhausts the normal 120-second
admission wait while system free memory is approximately 1.16 GiB. No tests
execute, so the corrected 75-case run and real Reporter export remain pending.
The earlier 73/75 result is not reclassified as a pass. The prepared diagnostic
is not launched again under the same memory condition. AWE source and its exact
`b3305e0f` pin remain unchanged; all owned build/test processes are terminal.

On the next continuation, free memory is 8.83 GiB and the unchanged built
payload is admitted. `WriterOrdinaryMatrixTests03` passes all 75 focused cases,
zero skips, in 28.137 seconds. The two earlier implementation failures are
resolved; the earlier admission timeout is retained as historical evidence.

`WriterReporterGlbDiagnostic03` reaches the production reader and actual
registered GLB writer in 8.08 seconds. The singleton matrix path now succeeds
(factor normalized bound `9.620004445820569e-13`), but the complete hierarchy
still refuses node 0: rigid output-position bound `0.003346383054613479` exceeds
the unchanged `0.0005` allowance. The singleton's local destination bound is
`9.741449335465258e-5`; this is distinct from the ordinary TRS helper bounds.
No GLB is published or read back. The exact mixed Core/Media `393d9a02` and old
AWE reader hashes are recorded, and source/pin remain unchanged. Tightening
held-factor and ordinary TRS arithmetic is the next implementation work; no
sample residual replaces a complete bound.

### Float32 cells and component-specific hierarchy evidence — September 30

`ad64c2bc` bounds Float32 storage by the spacing of the actual complete input
box, including exponent boundaries and gradual underflow. The earlier generic
bound remains the fallback; nonfinite Float32 images are not admitted.
`WriterStoreSpacingCore01` passes 76 affected cases. Its bounded Jimmy/Cindy
diagnostic passes two prefix tracks, refuses two later intervals and cancels
two tracks at ten seconds; this is not whole-clip acceptance.

`c1157e7e` shares quaternion-matrix arithmetic between held factors and ordinary
TRS tracks, preserves coefficient-error correlation, and avoids charging
normalization that is proved not to execute. Core/Media runtime builds have
195/201 existing warnings; the initial Media.Tests build has 256 warnings,
including two new test findings. Its focused run passes 85/86 cases: an exact
held cardinal quaternion incorrectly acquires a nonzero interval-subtraction
error. `3962ffd3` fixes that zero-preservation defect with the original exact
assertion unchanged and removes both new test findings.

`WriterReporterGlbDiagnostic04` compares Core `ad64c2bc`, Media `c1157e7e` and
the unchanged compiled AWE reader `0239331`. Reporter gets past the former
node-0 refusal, then refuses node 3 with position bound `0.0005352494101697759`
against the unchanged `0.0005` allowance. The singleton local destination
bound falls from `9.741449335465258e-5` to `3.7378025153527544e-7`; this is a
tighter analytic bound, not a measured change to output pixels. Node 0 is
`Bip01`, under `Bip01_2` and `yup`, with ordinary 241-key translation/rotation
channels. No GLB is published or read back.

`bb14453c` tightens smooth intervals whose endpoints are adjacent Float32
times. Every continuous caller time rounds to one of those endpoints, so
the runtime error is bounded by the larger point error plus the analytic
first-derivative bound times half the interval width. The original smooth
reference, curvature allowance, storage error, selector-bridge policy and
`1e-6` limit remain intact. Terminal refusals include the computed error
breakdown without allocating diagnostic strings during successful refinement.
The Full Core/Core.Tests build passes with 195/312 existing warnings and zero
errors; `WriterAdjacentTimeCore01` passes all 83 affected cases, zero skips.
`WriterAdjacentTimeCorpus01` passes the first Jimmy and Cindy tracks and
cancels the next two of each at ten seconds. No old interval refusal recurs
within that cap, but none of the four longer tracks completes. The exact
executed diagnostic and payload hashes are retained.

`b8a59367` preserves independently proved local component errors through the
existing hierarchy calculation. Previously the largest error was charged to
every nonconstant matrix component, including unrelated axes. The original
scalar constructor remains binary-compatible; the new overload freezes and
validates sixteen row-major bounds, with zero affine-border errors. Ordinary
TRS supplies its existing per-component maxima. No tolerance, source key,
animation or sampler changes. `WriterComponentLanesBuild01` compiles Core,
Core.Tests, Media and Media.Tests with 195/313/201/254 warnings and zero errors.
The only new diagnostic is S4143 on the deliberate caller-array mutation in
`SceneHierarchyComponentErrorTests.UnaffectedRootComponentsDoNotReceiveAnotherLanesAllowance`.
The test must change the same lane after
construction to prove copying; this is a narrowly documented test-only
exception, not an unintended overwrite. `WriterComponentLanesCore01` passes
42 hierarchy/skin/direction cases; `WriterComponentLanesMedia01` passes all 88
affected writer cases, including the unchanged held-cardinal assertion. Both
have zero skips.

`WriterReporterGlbDiagnostic05` still refuses node 3 at the identical bound,
with verified Core/Media `b8a59367` and the old reader. Its ancestry contains
ordinary TRS and scale/shear helpers, but not singleton matrix node 50. The
ordinary-animation lane change therefore does not resolve this first refusal.
Rest-local difference and factor-product bounds still collapse to a scalar;
their per-component adoption is the next implementation step. No production
GLB, saved readback, AWE pin change or consumer acceptance is claimed.

`2ff89586` completes per-component adoption in rest-pose differences and
helper products, with the exact retained-matrix branch unchanged. Terminal
hierarchy messages now name the rest pose, clip or retained source-time window;
successful checks do not allocate those diagnostic strings. The Media and
Media.Tests build passes with 201/254 existing warnings and zero errors.
`WriterRestLanesMedia01` passes all 92 affected cases, zero skips, including
four new encoded/readback rest cases. Core remains the tested `b8a59367` binary.

`WriterReporterGlbDiagnostic06` reaches the registered writer with these exact
payloads. The remaining refusal is explicitly **rest pose, node 3**:
`0.0005032875578383328 > 0.0005`. The improved bound is still inadmissible;
no tolerance was raised, GLB published or saved-file pass claimed. This result
does not establish the later animation phases. All owned checks are terminal.
Next work is the remaining rest/hierarchy rounding conservatism and complete
Jimmy/Cindy source-curve completion, followed by actual consumer adoption.
AWE stays clean at `a36b6de`, compiled `0239331`, Shared pin `b3305e0f`.

### Sparse products and correlated component admission — September 30

`7a97c61f` removes normal-rounding charges for proved zero products and
signed-unit copies in finite Float32 hierarchy multiplication. All possible
addition flushes are charged before remaining normal roundings, preserving
arbitrary association, fused operations and FTZ/DAZ coverage. The conversion
also attaches completed-work counters and the last rejected interval to the
original cancellation exception; successful refinement adds no diagnostic
strings or source evaluations.

`WriterSparseHierarchyBuild01` builds Core/Core.Tests/Media/Media.Tests with
195/315/201/254 warnings and zero errors. The two additional test indentation
warnings are corrected in the subsequent checkpoint. `WriterSparseHierarchyCore01`
passes 60 of 61 cases: an exactly zero output retains artificial binary64
outward noise (`1.1363509854348671e-322`), violating its unchanged zero assertion.
`WriterSparseHierarchyMedia01` passes all 92 cases without skips.
`WriterReporterGlbDiagnostic07` advances past rest node 3, but refuses rest
node 6 at `0.000831019718278098 > 0.0005`. No GLB/readback pass is inferred.

`WriterSparseHierarchyCorpus01` checks the same three prefix tracks per actor
with ten seconds per track: two pass, four cancel, none refuse. Jimmy's second
track has 4,079 accepted segments at 3.0322514 seconds; its third has 6,593
accepted segments but reaches only 0.0026259744 seconds. Cindy's corresponding
tracks have 6,957/7,104 accepted segments and reach 2.9239585/0.6263069 seconds.
These counters distinguish expensive progress from a stalled operation.

The bounded three-certificate census for Jimmy node 36 isolates a rejected
interval `[3.0322514, 3.0322518]`. Summing independent normalized maxima gives
`1.0160289190313918e-6`; summing within each component before taking the maximum
gives `9.92469860854589e-7`, below the unchanged `1e-6` limit. Runtime/curvature
maxima come from lane 13; the storage maximum comes from lane 14. The corrected
receipt and executed script are retained beside the diagnostic. An initial
PowerShell overload error selected integer `Math.Max` and is explicitly
superseded, not used as evidence. No full-track rerun or native probe was used
for that census.

`5a547733` retains these correlated absolute/normalized totals while preserving
the separate report columns and complete selector-bridge bounds. It also
recognizes zero/signed-one Float32 operands from their entire runtime enclosure
and strictly excluded representable neighbors, retaining nonzero ideal
references and inherited errors. This preserves structural simplifications
through copied hierarchy edges. The original exact-zero assertion is unchanged;
five new cases cover copied identities, inherited uncertainty and subnormals.
Predecessor-free source/store trace leaves execute the identical outward
arithmetic without clearing/scanning unrelated reverse-derivative scratch.
No source curves, output limits or renderer behavior change.

`WriterCorrelatedBoundsBuild01` rebuilds only Core and Core.Tests with Full
analysis, isolated compilation, normal 4 GiB admission, 195/313 warnings and
zero errors. No changed-file findings remain. `WriterCorrelatedBoundsCore01`
passes all 75 hierarchy, conversion and trace cases without skips. The earlier
exact-zero failure is fixed with its assertion unchanged.

`WriterCorrelatedBoundsCorpus01` still passes two prefix tracks and cancels
four at the same ten-second cap. Jimmy's completed prefixes are
3.0396113/0.0022578915 seconds; Cindy's are 3.1878817/1.1584866 seconds.
These are progress observations, not a controlled throughput benchmark.
Remaining rejected intervals are dominated by runtime/storage bounds near
`1e-6`, with negligible curvature. Jimmy's third track alone has runtime bound
`1.0133501344727315e-6`; correlation between report columns cannot remove that
separate limitation. Full clips and consumer adoption remain open.

`WriterReporterGlbDiagnostic08` uses verified Core `5a547733`, unchanged Media
`7a97c61f` and reader `0239331`. It encounters a nonfinite Euclidean error bound
before publication. A tiny positive normalization divisor overflows the
reciprocal used by interval division, even when the actual quotient is finite.
`e537215a` replaces reciprocal multiplication with four direct endpoint
quotients, each enclosed outward. Mixed signs, subnormal results and true
overflow remain explicit; zero-containing/nonfinite divisors still refuse.
The change includes dedicated division and tiny-displacement regressions.
The earlier failed receipt is retained; no saved-file success is inferred.

`WriterFiniteRatioBuild01` passes Full Core/Core.Tests compilation with
195/313 warnings, zero errors and no changed-file findings. The existing
intentional caller-array S4143 exception remains separate. `WriterFiniteRatioCore01`
passes all 151 affected interval, clock, source-curve, hierarchy and deformation
cases without skips, including the unchanged earlier assertions.
`WriterReporterGlbDiagnostic09` verifies Core `e537215a` against Media `7a97c61f`
using their separate terminal build receipts. Tiny-displacement normalization
no longer refuses; the actual remaining refusal is **rest pose, node 6** at
`0.0008215901348216573 > 0.0005`. No GLB is published or read back, and later
animation/skin acceptance remains unproved. AWE's compiled reader, clean source
and exact pin stay unchanged. All owned checks are terminal.

Next implementation candidate: `SceneGranny1SrtCertificateMath.ReadCurve`
currently turns each quaternion lane into an independent trace source, losing
shared linear or quadratic coefficient-error identities before normalization.
The existing scalar quadratic refinement already separates shared coefficient
and lane-local expression/store error. Carrying those shared identities into
the current trace could tighten normalization without changing source arithmetic.
This information loss is confirmed in code; attribution to Jimmy's limiting
lane is unmeasured. Retain scalar fallback, the complete pre-store box and native
reduction order, and avoid charging the same coefficient error twice.

### Correlated source lanes and reduction rounding — September 30

`5b3d4b9f` bounds four-term hierarchy dot arithmetic with fixed subset tables.
Every binary grouping remains admitted, including separate products, fused
operations and input/output flushing. The calculation retains inherited input
error and the earlier possible-overflow rejection; it intersects two valid
rounding bounds rather than changing source or destination arithmetic. Proven
zero terms and signed-unit copies avoid unnecessary normal-rounding charges.
The tables require sixteen stack cells and work independent of scene size.

`5539e3ad` uses the actual quaternion polynomial lane magnitude for its final
matrix rounding allowance. Earlier product/reduction errors and quaternion
normalization policy remain intact. Quarter-turn lanes near zero no longer
receive an unrelated unit-magnitude final-store allowance.

`3fd106e2` retains shared linear/quadratic coefficient perturbations across
numeric source lanes in the existing SRT trace. Independent reduction/store
noise is computed over complete actual coefficient boxes in the original
operation order. No source controls, scalar references or time derivatives
change. The exact affine source boundary preserves its independently certified
scalar envelope: at each time, the actual-noise straight-line path stays inside
that convex envelope. Downstream nonlinear bounds still cover their ordinary
propagated domains. Finite/capacity failures and degree-zero curves retain the
existing scalar fallback. This source-boundary argument does not authorize
arbitrary narrowing of intermediate arithmetic.

`WriterCurveCorrelationBuild01` passes Full isolated serial compilation of
Core/Core.Tests/Media/Media.Tests at `3fd106e2`, with 195/313/201/254 warnings,
zero errors and no changed-file diagnostics. Focused runs pass 165 Core and
94 Media cases without skips. `WriterReporterGlbDiagnostic10` reduces the
rest-node-6 refusal to `0.0006447551160204919 > 0.0005`; it still publishes no
GLB. `WriterReporterRestCensus01` reproduces that bound through the same
rest-local/hierarchy/point implementation, without export. Node 6's source
point-axis errors are approximately `[0.00002078, 0.00017552, 0.00004169]`;
destination errors are `[0.00007153, 0.00041648, 0.00019647]`. Ancestor TRS
reconstruction and hierarchy arithmetic remain significant. Complete ancestry
and exact payloads are recorded; this is diagnosis, not consumer acceptance.

`WriterCurveCorrelationCorpus01` again completes the two constant prefix tracks
and cancels four animated tracks at ten seconds each. Jimmy's accepted prefixes
reach 3.040677/0.0028554283 seconds; Cindy's reach 2.7151043/1.158655 seconds.
There is no newly completed nonconstant track or controlled speedup claim.
One bounded 270-ms node-37 census identifies M32 as limiting: scalar runtime
`2.2914626471258697e-6`, traced runtime `1.022779345443433e-6`, normalized
`1.021771107821401e-6`. Storage/curvature are negligible. Both point-certificate
bounds are about `8.79176305708e-7`; the observed endpoint deviation is about
`2.3841677e-7`. Endpoint observations do not establish a whole-interval bound.
The original Taylor reference hull still loses coefficient correlation; the
already derived affine ideal hull is the next implementation target.

`eb4c7988` extracts the existing binary32-spacing calculation into the public
Core `Float32RoundingBound` helper. The internal Granny call site delegates to
it, and Media TRS rounding now reuses it instead of `magnitude*u + epsilon`.
Media retains its stricter preexisting intermediate-overflow rejection. The
generic helper's gradual-underflow contract, input-uncertainty requirement and
invalid-input infinity result remain explicit. No runtime arithmetic or
accuracy limit changes.

`57988994` retains the exact affine ideal-reference hull inside each numeric
source trace term. The finite intersection encloses the same ideal function
as the original Taylor value, while preserving the complete original runtime
error allowance and all returned Taylor fields. Invalid/disjoint optional
hulls keep the scalar fallback. A unique-image Float32 store now carries that
propagated ideal reference in its proof leaf instead of restoring the wider
Taylor hull. Six focused cases cover the interval/point distinction, nonzero
unique-image residuals, original field retention and invalid-hull fallback.

`WriterReferenceHullBuild01` passes the same four Full/isolated builds with
195/313/201/254 warnings, zero errors and no changed-file findings. Media's
96 focused cases pass. Core passes 177/178: the new constant-linear interval
test exposes a remaining raw `Node.StoreFloat32()` call in linear refinement,
which retains `5.9604644983557508e-8` despite a unique store image. Quadratic
refinement already uses the qualified store helper. `ca631b3f` uses that same
complete-input helper for linear refinement, preserving the failing assertion
and retaining the original scalar fallback on a nonfinite optional proof.

`WriterReferenceHullCorpus01` now completes four of the same six prefix tracks.
Jimmy node 37 completes its full 0..6.683334-second span in 1.453 seconds with
1,008 keys and maximum normalized error `9.95790638289314e-7`; Cindy node 33
completes in 1.024 seconds with 776 keys and `9.997285356144608e-7`. Jimmy node
36 and Cindy node 34 still reach ten seconds, having accepted prefixes through
3.0407515/1.1587052 seconds. These are bounded track results, not whole-clip,
writer, consumer or release acceptance. `WriterReporterGlbDiagnostic11` still
refuses rest node 6 at `0.0006194018578835771 > 0.0005`. No output/readback pass
is claimed; the original threshold remains unchanged.

`WriterLinearStoreBuild01` rebuilds Core/Core.Tests at `ca631b3f` with Full
analysis, isolated compilation, normal 4 GiB admission, 195/313 warnings and
zero errors. No changed-file findings remain. `WriterLinearStoreCore01` passes
all 178 affected cases, zero skips, including the unchanged previously failing
constant-linear assertion. Media's 96 passing cases and Reporter diagnostic11
remain tied to their actual `57988994` payload; they are not relabeled as
consumer or release checks at the newer Core checkpoint.

`WriterLinearStoreCorpus01` retains four passes/two cancellations, with no
refusals. Jimmy node 37/Cindy node 33 remain complete at 1,008/776 keys;
the two constant tracks now have maximum normalized bound about `7.99e-15`.
The remaining accepted prefixes reach Jimmy 3.0396256 and Cindy 1.1578358
seconds at the same ten-second cap. Last rejected totals are
`1.0009384602068554e-6` and `1.0005177258801069e-6`, respectively, with both
runtime and storage contributing. Timing differences between these runs are
not controlled benchmark claims. This still covers only tracks 0–2 of the
34/31-track original PC Final idle clips. All owned checks are terminal;
complete clips, both writer integrations/readbacks and AWE adoption remain
open. AWE stays clean `a36b6de`, compiled reader `0239331`, pin `b3305e0f`.

### Held quaternion images and quadratic mix correlation — September 30

`135f10d2` adds two bounded refinements without changing playback arithmetic,
source controls, Taylor values/derivatives or any export tolerance.

- The quadratic coefficient `(u+v)-v*u` retains repeated-input correlation
  through the exact difference `(1-v)*du+(1-u)*dv-du*dv`. Complete ideal input
  domains bound the coefficients, including signed/extrapolated inputs. The
  original binary64 add/product/subtract rounding is evaluated separately over
  complete actual input boxes before the qualified final Float32 store. An
  optional proof failure retains the original scalar bound.
- Exact held Float32 quaternion components admit direct interval images of
  the declared matrix operations. Every intermediate includes both rounded
  and unrounded results to enclose fusion; each final lane must store. The
  proof includes product-first and doubled-component schedules, all three
  diagonal reduction groupings and distinct subnormal doubling schedules.
  It preserves raw quaternion amplitude and intersects the existing bound
  only after its finite-domain checks, with exactly zero upstream error.
  Near-identity diagonals that always store as one no longer receive a
  fictitious unit-scale Float32 rounding allowance.

Eight Core cases cover coefficient correlation, signed/extrapolated controls,
actual source sampling and fallback. Four additional Media cases cover held
raw quaternions, native/scalar/fused construction, subnormal schedule differences,
near-identity behavior and rejection of unqualified optional inputs. These
cases supplement the existing nonzero-input-error and hierarchy checks.

`WriterMixImageBuild01` compiles all four projects at `135f10d2`; Core/Media
checks pass 186/100 cases. Analysis finds a reversed-parameter-name warning in
the independent native-order test, two intentional exact-value checks and one
loop simplification. `b555a914` clarifies those test names, uses the equivalent
predicate and documents why exact stored-value admission is required.
`WriterMixImageBuild02` rebuilds Media/Media.Tests/Core.Tests with Full analysis,
201/254/313 warnings and zero errors; no changed-file findings remain. Core's
unchanged compiled payload remains `135f10d2` (195 warnings, zero errors).
Final Core/Media tests again pass 186/100 without skips. The complete runs retain
normal 4 GiB admission, isolated serial compilation and exact payload receipts.

`WriterMixImageCorpus01` retains four passes/two cancellations. Jimmy node 36
advances through 4.3814516 seconds; its last rejected interval is
`[4.3810434, 4.3818593]`, with runtime/storage/chord normalized bounds about
`9.17659e-7 / 4.76392e-8 / 2.26640e-7`, total `1.1573134933931517e-6`.
Cindy node 34 advances through 2.3530912 seconds; its last rejected interval is
`[2.3530912, 2.3530917]`, with `9.76281e-7 / 3.61599e-8 / 2.90055e-13`, total
`1.0124406597525687e-6`. Both retain the ten-second limit. The earlier two
nonconstant passes remain 1,008/776 keys; no additional full track completes.
These progress measurements are not controlled throughput benchmarks.

`WriterReporterGlbDiagnostic12` uses Core `135f10d2`, Media `b555a914` and the
unchanged compiled AWE reader `0239331`. The prior rest-node-6 gate now passes;
the next refusal is rest node 8 at `0.0005449685847450162 > 0.0005`. There is
still no published GLB or saved-file readback pass. Both writer integrations,
complete animation clips, AWE adoption and release acceptance remain open.
No source/position/direction allowance, application source or consumer pin
changes. Exact scripts and prior failed receipts are preserved. All owned
checks are terminal.

### Held rest transforms, caller time and exact hierarchy copies — September 30

`806cd6f1` carries complete stored quaternion and scale/rotation images into
held destination rest transforms. The affine border remains exact, including
M44 = 1. The original finite-domain and factor-error checks run before any
intersection; optional proof failure retains the original complete envelope.
This avoids losing image asymmetry by recentering each lane on its ideal
reference. Scale, translation, sanitation and export tolerances are unchanged.

`WriterHeldRestImageBuild01` passes Full isolated Media/Media.Tests builds with
201/254 warnings, zero errors and no changed-file findings. The 104 affected
Media cases pass without skips. Those payloads use Core `135f10d2` and Media
`806cd6f1`. Reporter diagnostic 13 passes the previous node-8 rest gate, then
refuses node 26 at `0.0005426623666193487 > 0.0005`; no GLB is published.
`WriterReporterRestCensus02` isolates accumulated hierarchy error rather than
the held local matrix as the next limiter. Source point-axis bounds are
approximately `[.000177727, .000164518, .0000179526]`; destination bounds are
`[.000213336, .000208816, .0000286744]`. The bounded managed census retains
its exact script/payloads and does not establish writer acceptance.

`6940dd07` implements two further bounded refinements:

- The qualified Granny caller-time entry separates the single Float32 time
  store from later sampler arithmetic. On the same complete selector branch,
  it combines the native error at stored time with `sup|f'| * time.Error`.
  Every later operation/store remains charged. Generic caller-supplied time
  uncertainty is unchanged, as are Taylor fields and coefficient descriptors.
- A hierarchy product may prove it copies one normal Float32 operand through
  a signed unit. All other products and residual-only sums must remain strictly
  within a conservative rounding cell across their complete input domains.
  The proof covers arbitrary binary associations, optional FMA and subnormal
  flushing. The copied operand's real uncertainty, ideal-unit mismatch and
  ideal residual remain charged; original overflow checks run first.

Thirteen caller-time and twelve hierarchy-copy cases cover signed/extrapolated
domains, selector boundaries, inherited uncertainty, all tested reduction
orders, fusion, denormals, reference drift and rejection boundaries.
`WriterCallerCopyBuild01` passes Full isolated Core/Core.Tests builds with
195/313 warnings, zero errors and no changed-file findings. Its first focused
run passes 209/211 with no skips. The two failures require the previous positive
error floor even though the complete interval admits only exactly signed one.
Test correction `c4531fe2` checks the tighter actual enclosure and unchanged
Taylor fields instead. Adjacent-Float32 checks remain unchanged; separate
inherited-error and reference-bias cases still require their real discrepancy.
This changes no runtime code or acceptance tolerance.

`WriterCallerCopyTestBuild02` rebuilds the two test projects at `c4531fe2`
without rebuilding unchanged runtime dependencies: Core `6940dd07`, Media
`806cd6f1`. Full analysis reports 313/254 warnings, zero errors and no
changed-file findings. Final runs pass all 211 Core and 104 Media cases,
without skips; the Media test payload now contains the exact newer Core.

`WriterCallerCopyCorpus01` completes five of the same six prefix tracks.
Jimmy node 36 now completes its full 0..6.683334-second span with 5,307 keys,
maximum normalized bound `9.998475533073086e-7`, in 9.098 seconds. Jimmy 37
and Cindy 33 remain complete at 1,008/776 keys. Cindy 34 alone cancels at
10.034 seconds after accepting through 2.3829198 seconds; its last rejected
interval `[2.3829193, 2.3829198]` totals `1.0111827810623874e-6`, including
runtime `9.850554820817298e-7`, storage `3.190299971474583e-8` and curvature
`3.2729527112599394e-13`. Five successful prefix tracks do not establish
complete 34/31-track clips, writer integration or consumer acceptance.

Reporter diagnostic 14 passes the earlier rigid rest-transform gates, then
refuses the skinned node 84 at `0.0018330793040486483 > 0.0005`. The refusal
retains the actual production writer and unchanged allowance; no GLB or saved
readback passes. AWE remains clean `a36b6de`, compiled reader `0239331`, exact
Shared pin `b3305e0f`. All of these diagnostic processes are terminal.

### Stored hierarchy images and common matrix time — September 30

`9a59cdc6` extends the existing proofs without changing source sampling,
hierarchy execution, controls, writer policy or any tolerance.

`SceneHierarchyFloatImages` bounds actual stored dot results using sixteen
subset entries. Only stored leaf operands are restricted to the Float32
lattice. Every multiplication/addition retains both raw and rounded images,
with every binary grouping and optional denormal input/output flushing. Raw
fused intermediates are never incorrectly restricted to stored values. The
final result must store; its complete difference from the original ideal
reference may tighten the old bound only after all original finite checks.
This also reaches inverse-bind palette preparation through the existing
`FloatProduct` call, without changing binds, weights or treating rest as bind.

The SRT proof also propagates the common caller-time store through the complete
matrix. A second sequential graph retains every native operation/store while
removing only the initial time uncertainty; its complete matrix error is then
combined with the original matrix derivative times that time-store allowance.
Normalization, prepared rest mapping and scale/shear participate in the same
graph. Existing scratch is reused after the first trace is consumed. Scalar
entry semantics, Taylor fields and optional-failure fallback remain intact.

Twelve stored-image cases exercise product permutations, all binary sum trees,
fused operations, four denormal policies, asymmetric references, inherited
errors, mandatory final rounding and finite-domain rejection. Seven matrix-time
cases cover coupled source channels, signed times, selectors, cancellation,
constant frames and nonfinite native arithmetic. Their build and actual-asset
results are recorded separately below; implementation alone is not acceptance.

`WriterMatrixImageBuild01` builds Core, Core.Tests and Media.Tests at `9a59cdc6`
with Full analysis, isolated serial compilation, 195/313/254 warnings and zero
errors. No changed-file findings remain; Media runtime remains the unchanged
`806cd6f1` payload. Final focused runs pass 230 Core and 104 Media cases, with
no skips. Normal 4 GiB admission and original finite/error limits are retained.

Reporter diagnostic 15 reduces the node-84 skinned rest-position bound from
`0.0018330793040486483` to `0.0011268575668727497`, still above `0.0005`.
The production writer correctly refuses publication. The new stored-image
proof improves this case but does not complete skin, clip or writer acceptance;
no saved GLB/readback pass is claimed.

`WriterMatrixImageCorpus01` finds a processing-cost regression: the extra
matrix graph leaves four passes/two cancellations. Jimmy 36 reaches only
4.9961834 seconds at its ten-second cap, whereas `6940dd07` completed it in
9.098 seconds. Cindy 34 still cancels at 2.3812652 seconds; its last rejected
interval totals `1.017630968805991e-6`. Jimmy 37/Cindy 33 retain 1,008/776 keys,
but take 1.937/1.259 seconds in this run. These are bounded diagnostic timings,
not a controlled benchmark, and show no completed-track benefit from the
additional pass. Exact scripts, source and payload receipts are preserved.

`ee2950b7` removes that extra whole-matrix pass and its specific test class,
restoring the exact earlier matrix-certificate implementation. It retains the
qualified per-curve caller-time proof, exact hierarchy-copy proof and new
stored-image hierarchy refinement. No feature flag, limit relaxation or reader
change is introduced. The historical 230-case result and Reporter diagnostic15
remain tied to `9a59cdc6`; they are not relabeled as the final payload.
The current numerical prefix implementation matches the earlier five-pass run;
that correspondence is not a fresh timing or complete-clip claim.

Final `WriterStoredImageBuild02` rebuilds Core/Core.Tests/Media.Tests at
`ee2950b7` under the same Full isolated policy: 195/313/254 warnings, zero
errors and no changed-file findings. Media runtime remains `806cd6f1`.
`WriterStoredImageCore01` and `WriterStoredImageMedia01` pass all 223/104
affected cases without skips. No further real-corpus run is substituted for
the exact earlier receipts. All owned checks are terminal. Remaining work is
the Cindy source bound, complete skin/hierarchy evidence, full clips, saved
outputs/readbacks and actual AWE writer adoption; the program remains active.

## Retained runtime images for skinning (September 30)

`1a7b79c7` reuses the existing four-term image proof in destination skin dots.
Stored inverse-bind palette entries retain their Float32 lattice; blended
matrix entries remain continuous. Both raw and stored dot results remain in
the image, preserving the declared fused-arithmetic profile. Original finite
checks run before any bound refinement. Seven focused cases cover these
storage distinctions, complete signed/repeated influence vectors and refusal.

`d69634b8` retains actual matrix intervals through hierarchy and skin-palette
preparation, instead of reconstructing every actual operand solely from a
symmetric reference-plus-error range. Internal source images stay in document
space; destination images include executed output roots and helper factors.
The common reference matrices and Taylor fields remain unchanged. Standard
products reuse one stored-image calculation; native source products retain
their PC53 reduction order and intermediate translation store. Optional
contradictory or invalid images fall back to the established domain. A broad
but finite root-conversion allowance does not gain a new Float32-range
restriction. Thirteen focused cases cover actual ancestry, output coordinates,
bind products, one-sided stored intervals, native stores and original overflow
refusal. Source controls, weights, grouping profiles and fidelity limits are
unchanged.

`WriterRuntimeImageBuild01` builds Core/Core.Tests/Media.Tests at `d69634b8`
with Full isolated analysis and normal 4 GiB admission. There are zero errors;
the initial warning counts are 195/314/254. The one new Core-test style finding
is corrected in `80e9bb30`, and `WriterRuntimeImageTestBuild02` rebuilds only
Core.Tests with the original 313 warnings. Core remains the exact `d69634b8`
payload; the unchanged Media runtime remains `806cd6f1`.

The first 243 Core cases pass. The first Media run passes 103/104: its remaining
assertion requires a positive translation-rounding floor even though the encoded
child's zero translation copies the normal stored parent translation exactly.
`78d803d3` replaces that artificial lower-bound assertion with checks of both
encoded helper translations, the actual world translation and the tight upper
bound. All existing reconstruction and runtime-difference checks remain.
`WriterRuntimeImageMediaBuild02` rebuilds only Media.Tests with 254 warnings and
zero errors. Final `WriterRuntimeImageCore02`/`Media02` pass **243/243 and 104/104**,
with zero skips and no new diagnostics. Their actual library/test versions and
hashes are retained in the receipts; the test-only commits do not relabel the
runtime payloads.

Actual Reporter diagnostic17 at Core `d69634b8` now passes the complete rest
phase, including the former node84 skin gate. It reaches animation 0 and then
refuses node2's rigid output-position bound: `0.0015953766951813954 > 0.0005`
over source interval `[0, 0.016666668]`. No GLB is published and no saved-file
readback passes. Animated local/hierarchy window evidence is the next issue;
later skin/direction phases, complete clips and consumer adoption remain open.
AWE stays clean at `a36b6de`, compiled reader `0239331`, pin `b3305e0f`.
All checks are terminal. No new source-curve prefix timing is claimed, no reader
or tolerance is changed, and no other checkout, backup or publication is made.

### Withdrawn shared-time trace

`1257c1a9` connected raw numeric curves to one caller-time trace. Its Full
isolated Core/Core.Tests/Media.Tests builds passed with 195/313/254 warnings,
zero errors and no changed-file findings. The 242 Core and 104 Media cases
passed without skips (`WriterSharedTimeSkinBuild01`, `Core01`, `Media01`).

Actual `WriterSharedTimeSkinCorpus01` worsened the same six-track prefix to
two passes and four cancellations. Previously passing Jimmy37 reached only
0.0025558632 seconds within its ten-second cap; its runtime bound alone was
`1.014521832802679e-6`. Cindy33 reached 1.617804 seconds with a rejected total
`1.0005374705849325e-6`; Cindy34 reached 1.8674502 seconds. Even constant-track
bounds widened from about `7.99e-15` to `1.5894572832518608e-7`. These expose
lost bound quality as well as execution cost. `147eb4cd` reverts the entire
shared-time component, including its twelve tests. The source-curve files
again match `ee2950b7`; no new prefix timing claim follows from that fact.

Reporter diagnostic16 uses Core `1257c1a9`, Media `806cd6f1` and the retained
AWE reader `0239331`. This asset uses ordinary TRS, so the timing experiment
does not affect its path. The skin-dot change reduces its node84 rest bound
to `0.0010905031365853034`, still above `0.0005`. No GLB is published and no
readback passes. This receipt is separate from the subsequent runtime-image
implementation. Exact failed outcomes, source/payload identities and executed
scripts remain in `TestOutput/archive-waveform-20260914`.

## Proof-only animation windows and stored vector samples (September 30)

The managed `WriterReporterAnimationWindowCensus02` reproduces node2's first
animation bound, then measures the same unchanged channels over smaller domains:
full interval `0.0015953766951813954`, half `0.0005530991308560943`, quarter
`0.00023974417844332944`, singleton zero `0.000017423577271287286`. The first
harness attempt failed reflection argument conversion and is preserved separately.

`bb7c6da1` adds bounded, depth-first subdivision of proof intervals after the
original retained-key partition. Closed children share one exact Float32 endpoint;
adjacent timestamps cannot divide further. Every attempted window is charged
before allocation, failed scratch is discarded, and cancellation or exhausted
work limits remain terminal. Original keys, clocks, factor losses, topology and
fidelity limits are unchanged. This also admits two-key clips whose whole-span
direction hull is singular without inserting additional output keys.

`cc09790f` adds three tests, including actual saved-file key/value identity and
independent position/direction sampling. Full isolated Media and Media.Tests
builds pass with the unchanged 201/254 warnings and zero errors; all 107 focused
cases pass without skips (`WriterAdaptiveWindowRuntimeBuild01`, `TestBuild01`,
`Media01`). Core remains the previously verified `d69634b8` payload.

Actual `WriterReporterGlbDiagnostic18` advances to the animated skin gate, then
refuses node84 at `0.004700453892658354 > 0.0005` on `[0, float.Epsilon]`.
The bounded `WriterReporterSkinWindowCensus01` reproduces exactly that bound at
both singleton endpoints. Recorded translation allowances dominate their local
rotation/scale allowances; the eight retained rows are not a global ranking.
No output/readback or consumer-adoption pass is claimed. AWE remains clean
`a36b6de`, compiled reader `0239331`, pin `b3305e0f`.

`5ca1022b` then adds optional stored-image refinement for ordinary vector
interpolation. Binary64 weighted source evaluation and Float32 weighted/difference
destination evaluation retain their actual mandatory stores and possible fused
intermediates. Original finite checks and the common moving reference remain;
successful image distances can only reduce the previous error bounds. No original
key or sample calculation changes. Two tests check exact and neighboring stored
times against actual source and encoded samplers, with unchanged keys and the
original opposite-maximum overflow refusal.

`WriterVectorImageBuild01` passes with 201 Media warnings and 255 test warnings,
zero errors. The new test-only comparison finding is corrected by explicit case
intent in `9a27200d`; `WriterVectorImageTestBuild02` returns to 254 test warnings.
Final `WriterVectorImageMedia02` passes all **109/109**, zero skips, in 13.485s.
Media stays the exact `5ca1022b` runtime and Core stays `d69634b8`; hashes and
test-only correspondence are recorded in the receipts.

Actual `WriterReporterGlbDiagnostic19` improves the initial animated skin bound
only slightly, to `0.004665884750168774 > 0.0005` at node84/[0,float.Epsilon].
The complete skin gate remains unfinished; narrowed local translations alone do
not close it. No GLB/readback or consumer adoption is claimed. Next work is the
joint/hierarchy/skin arithmetic at that exact boundary, followed by full clips,
Cindy's source bounds, both writers and actual application adoption. All checks
are terminal; no new native probe, checkout, backup or publication was made.

## Stored local matrices and inverse-bind correlation (September 30)

Media `22999800` retains source and destination TRS matrix images independently,
including their different held-quaternion normalization. Moving operands retain
their existing sampler bounds; the matrix kernel admits the existing polynomial,
store and fused schedules. Original finite admission runs before intersection,
and unavailable optional images preserve the prior proof. Keys, sampling,
reference functions and all fidelity limits remain unchanged.

`WriterLocalMatrixImageBuild01` passes Full isolated Media compilation with
201 existing warnings and zero errors. The new tests compare actual Core and
SharpGLTF matrices, adjacent operand boxes, normalization differences and finite
refusals. Their initial integration fixture used an invalid nonunit rotation key;
`efbf828a` places it inside Core's unchanged validation domain and removes two
new analyzer findings. Final `WriterLocalMatrixImageTestBuild02` has 254 existing
warnings and zero errors; `WriterLocalMatrixImageMedia02` passes **115/115**,
no skips. Initial failed receipts remain available.

Reporter20 reduces the initial animated skin bound from `0.004665884750168774`
to `0.0022158480991412324`, still above `0.0005`. Managed census03 identifies
the same single-influence vertex335/palette41/node83. Most local images are
already zero to one Float32 ULP wide. The remaining palette linear and translation
terms lose cancellation of their common joint-world perturbation; source and
destination local differences remain real and must not be erased.

Core `cea734d5` preserves that relationship through the exact-real bind-space
point in the error analysis. It separately charges actual palette multiplication,
source ordered binary64 point/weight arithmetic and final Float32 storage,
both destination weighted-point and weighted-matrix groupings, changed weights,
and the existing ideal source output conversion. Original finite validation and
direction-map evidence are unchanged. The optional pass uses fixed stack storage,
retains every influence and publishes only complete finite refinements.

`WriterSkinCorrelationBuild01` passes with 202/313/254 warnings and zero errors;
all **247 Core / 115 Media** cases pass without skips. Reporter21 improves to
`0.0005222708064430335 > 0.0005` at node84/[0,float.Epsilon], still refused.

Core `6c87bcd7` also recognizes exact zero and signed-unit products only where
both operands are stored Float32 values. Unrounded dot/blend intermediates keep
their earlier treatment. Overflow admission, inherited conversion error and
denormal flushing remain charged. Unchanged zero-weight slots skip duplicate
optional evaluation only after original validation; reductions retain the full
slot count. Seven new analyzer findings are corrected, including narrowly
documented exact-comparison premises. `WriterSkinCorrelationBuild02` passes
with the original 195/313/254 warnings and zero errors. Final
`WriterSkinCorrelationCore03` / `Media02` pass **248/248 and 115/115**, without
skips. Core02 timed out waiting for build admission and executed no tests; its
receipt is preserved separately from the completed rerun.

Reporter22 reaches its 120-second cancellation during writer planning; it does
not publish a GLB or pass saved-file readback. The bounded managed census04 then
checks all 1,395 vertices at singleton time zero against the exact same payload:
the maximum is **0.0004991093683254557**, below the unchanged **0.0005** limit.
The new worst vertex is 336, again with one unit influence at palette41/node83.
The vertex scan takes 2.612 seconds, and the complete census takes 9.27 seconds.
This verifies that pose only, not the complete animation or the neighboring
Float32 interval. Legacy uncorrelated contributions in the census are explicitly
labeled; they are not a decomposition of the new refined bound.

Next: inspect proof throughput and later windows, beginning with repeated
position-independent skin calculations, while retaining every actual vertex,
influence, direction and clock domain. Complete clips, Cindy source bounds,
Blender readback, the six-case writer suite and application adoption remain open.
AWE is unchanged at `a36b6de`, compiled reader `0239331`, Shared pin `b3305e0f`.
All checks are terminal; no tolerance, source/key, fixture, pin or publication
change was used to pass the initial pose.

## Prepared skin influences (September 30)

The managed `WriterReporterSkinInfluenceCensus01` scan identifies 53 exact ordered
influence signatures across 1,395 Reporter vertices, retaining all 5,580 slots.
Those signatures permit 1,342 preparation reuses. There are 1,021 distinct
signature/position pairs; this increment does not cache complete point results.
On Core `6c87bcd7` / Media `22999800`, certificate calls consume 3,095 ms of the
3,157 ms singleton scan. The maximum remains `0.0004991093683254557`.

Core `a3ab580d` extracts immutable `SceneSkinPositionInfluences` owners and prepares
the original weighted matrix, linear direction map and optional arithmetic-only
matrix once. Input slices are copied without pruning, normalization or reordering.
The existing one-shot APIs delegate to the same preparation and point evaluation.
Every position keeps its finite admission, bind correlation, weight error, both
destination groupings and output-transform order.

Shared `f4408cbe` adds the production GLB cache for each exact palette phase.
Keys include every ordered joint and source/written Float32 bit, including signed
zero; hash matches require complete comparison. Retention is capped at 1,024
entries and an 8 MiB conservative allowance. Full-cache misses still prepare and
evaluate normally. No result or palette evidence crosses animation intervals.
Classification, positive-weight underflow checks, directions and work budgets are
unchanged. The exact stored-weight comparison is centralized and documented;
no numerical tolerance has changed.

`WriterPreparedSkinBuild02` passes Full, isolated, locked/no-restore compilation
of Core, Core.Tests, Media and Media.Tests at `f4408cbe`: respectively
194/313/201/254 warnings, zero errors, with no new changed-file findings.
`WriterPreparedSkinCoreTests01` passes all 252 cases; `WriterPreparedSkinMediaTests01`
passes all 119 cases, without skips.

`WriterReporterPreparedInfluencePair02` warms both complete singleton scans before
three alternating-order paired trials. Every trial compares all 1,395 vertices,
including every reference, error, weight and linear-map field. All 552,420 scalar
comparisons are bitwise equal. Uncached/prepared totals are 374.73/211.13,
315.60/245.07 and 333.26/191.18 milliseconds: 22–44% less time in this local
measurement. Current-thread allocations fall from 9,307,504 to 1,066,880 bytes
(about 89%). Prepared totals include all 53 unique preparations; decoding,
signature construction and comparison are excluded. These are public-API
measurements, not whole-export or cross-machine benchmarks. Pair01 is retained
but its single-vertex warmup and fixed execution order are not the speed evidence.

`WriterReporterProofWindowProbes01` exercises production geometry and final
admission for three explicit domains. The first partition `[0, 0.016666668]`
fails the rigid-position limit at node 2; its full geometry scan takes 3,322 ms.
The smaller prefix `[0, 1.5894573E-08]` fails at node 4 after a 474 ms scan.
The adjacent Float32 interval `[0, float.Epsilon]` passes all checks, including
the unchanged skin maximum `0.0004991093683254557`, in a 313 ms geometry scan.
This extends the earlier singleton evidence only to that adjacent interval.
The full clip is still unproved; these probes do not establish its largest
admissible window. AWE remains at its prior source and pin.

Shared `8bf8086e` / `120f06bc` now rejects already-failed scratch attempts during
geometry traversal, before visiting the rest of a mesh. Passing attempts still
visit all geometry, retain the original work charge and pass final admission.
The legacy full-scan diagnostic path delegates to the same traversal without
the early admission callback. Failed partial buffers are discarded; their values
are never merged into a completed clip. A refusal may now report the first
excessive vertex bound rather than a full rejected-window maximum.

`WriterEarlyAdmissionMediaBuild02` passes Full Media/Media.Tests compilation
(201/254 existing warnings, zero errors). Build01 retains the resolved parameter
ordering and test-allocation warnings. `WriterEarlyAdmissionMediaTests01` passes
all 121 cases, including complete-evidence equality, rejected-attempt clearing
and cancellation. Core stays at verified `f4408cbe` with 252 passing cases.

`WriterReporterProofWindowProbes02` exercises the actual checked traversal:
the two rejected domains stop after three and five node callbacks, before the
skin scan, with the same refusal bounds and phase diagnostics. The adjacent-zero
domain completes all 1,482 callbacks (87 node bounds and 1,395 skin positions),
then passes final admission with unchanged rigid and skin maxima. Partial
rejected buffers are explicitly marked incomplete. These fresh-process probe
timings have different warmup order and are not a paired speed benchmark.

`WriterReporterGlbDiagnostic23` still reaches its 120-second cancellation during
the subdivided animation skin scan. No GLB is published or read back. The
measured preparation improvement does not complete the full-animation gate.
Next: determine the accepted/failing subdivision progression and tighten the
remaining correlated interval evidence without changing source keys or limits.
Complete clips, Cindy bounds, Blender readback, consumer adoption and release
gates remain open.

## Stored ordinary quaternion images (September 30)

`WriterReporterAdaptiveTrace01` follows the production split and checked-admission
paths for the first retained interval. Its 64 attempts accept no window. At depth
42 through 63, node 6's rigid bound stays at `0.0009404770817282117`, despite the
final domain shrinking to `[0, 1.8070037E-21]`. This identifies an interpolation
error floor, rather than an insufficient timeout or repeated full mesh scans.
The adjacent-zero success above contains only singleton endpoint evaluations;
it does not prove a genuinely interpolated interior.

Canonical Shared `81508a86` adds `ModelGltfHierarchyRotationImages` and integrates
it after the existing local admission. It preserves separate binary64/source
and binary32/destination fraction schedules, original quaternion signs,
mandatory stores, fused/unfused weighted products, source normalization, and
the destination's conditional normalization. Unresolved sanitation includes
both outcomes. Terminal endpoint holds remain separate. These optional images
refine the same local matrix proof without changing source keys, output keys,
precision premises, work limits, or numerical allowances.

`WriterReporterRotationBranches01` records 33 weighted and six sine rotation
channels in the first interval, in both original and written domains. The six
sine channels belong to the legs; node 6 and its ordinary animated ancestors
use the weighted branch. `summary.json` derives the correct counts from retained
raw rows; the original grouped count field is not used as evidence.

`WriterRotationImagesMediaBuild01` passes; its one new test-helper CA1859 warning
is subsequently corrected. All 129 affected cases pass. With that weighted
implementation, `WriterReporterAdaptiveTrace02` clears node 6 and reaches node
16 (right foot), whose sine-branch bound bottoms out at `0.0008009594508711314`.
It still accepts no interval in 64 attempts. The trace times are not a paired
performance benchmark, and these results do not establish a complete clip.

Shared `fc9ba462` extends the same implementation to actual stored sine arguments
and weights. It reuses the existing mathematical sine enclosure and retains
the four-ULP runtime allowance, including singleton arguments. Source and
destination normalization remain distinct; no observed host sine value is
substituted for that allowance.

`WriterRotationImagesMediaBuild02` passes Full, locked/no-restore Media and
Media.Tests compilation with 201/254 existing warnings, zero errors, and no
new changed-file findings. Core remains the unchanged verified `f4408cbe` payload.
`WriterRotationImagesMediaTests02` passes all 131 cases without skips. The ten
new cases cover complete contiguous Float32 sample windows, equal/changing and
antipodal keys, both interpolation branches, actual Core pose evaluation,
saved GLB key/readback behavior, conditional sanitation, malformed domains,
terminal endpoint exclusion, and preservation of original profile refusal.
Above-unit sanitation fixtures test the destination helper separately; they
do not claim those amplitudes satisfy the source document's unit-key admission.

`WriterReporterAdaptiveTrace03` completes its 64-attempt cap with 19 accepted
windows and 27 pending. The first accepted genuinely interpolated interval is
`[0, 2.483527E-10]`: all 1,482 callbacks complete, with rigid maximum
`0.0003256208421231932` and skin maximum `0.0004991093683254557`. This removes
the previous rigid interpolation floors. It is not a complete first partition
or clip, and the small accepted domains do not establish practical export time.

The next failure is the skin check at node 84: `[0, 4.967054E-10]` stops after
249 callbacks at `0.0005039997504237446`, above the unchanged `0.0005` allowance.
The same excessive value persists in smaller right-hand windows ending at
`4.967054E-10`, including `[4.9670446E-10, 4.967054E-10]`. This is the first
failed partial-scan bound, not a completed mesh maximum. Next: distinguish the
held endpoint from its surrounding stored-value interval and tighten the
remaining skin correlation without discarding normalization differences or
relaxing tolerances. No unchanged full writer run was repeated.

All new checks are terminal. AWE stays clean at `a36b6de`, reader `0239331`,
Shared pin `b3305e0f`; its consumer build has not adopted these writer changes.
No GLB publication, complete-clip readback, Blender validation, or release
acceptance is claimed. Existing Cindy bounds and the six-case consumer writer
gate remain open. All six milestones and TB1-TB6 retain their full scope.

## Stored palette images and sparse skin reduction (September 30)

`WriterReporterSkinEndpointCensus01` completes all 1,395 vertices for six
windows around Float32 time bits 805865609 (`4.967054E-10`). The previous
partial-scan failure was not the mesh maximum: vertex 336 reaches
`0.0005073051440570291` at that endpoint. The next stored time reaches
`0.0005377045536206992`. These vertices have one unit influence and three
exact-zero slots, using palette joint 41 / node 83.

Shared `ede649f3` retains the actual source and destination palette images
already produced by the admitted matrix multiplication. Optional skin
refinement uses those images for arithmetic-only costs; inherited world,
bind, weight and comparison-reference errors remain separately charged.
It also counts exact nonzero written weights for normal reduction roundoff,
while retaining the original full-slot overflow admission and underflow
allowance. One active term still charges its possible final fused store.
No input slots, source keys, arithmetic schedules or tolerances are removed.

`WriterSkinPaletteCoreBuild01` passes Full, isolated, locked/no-restore Core,
Core.Tests and Media.Tests builds with 194/313/254 warnings, zero errors,
and no findings in the changed files. Media runtime remains `fc9ba462`.
`WriterSkinPaletteCoreTests01` passes 267 cases; `WriterSkinPaletteMediaTests01`
passes 131, with no skips. Fifteen new cases exercise retained asymmetric
images, unchanged inherited errors/reference/direction evidence, mixed
weights, both skin groupings, permutations, fused arithmetic, final stores,
flushing and overflow refusal.

`WriterReporterSkinEndpointCensus02` passes all six full-mesh checks. The
endpoint maximum falls to `0.00043987961944494326`, its next stored time to
`0.00047071858680541184`, and the previous/earlier accepted window to
`0.0004316432770642409`. The allowance remains `0.0005`.

`WriterReporterAdaptiveTrace04` accepts the larger genuine interval
`[0, 4.967054E-10]`, completing all 1,482 callbacks. It then reaches a terminal
unsplittable refusal after 50 attempts: the adjacent stored-time pair
`[4.967054E-10, 4.9670545E-10]` has no interior stored time, but its combined
skin bound is `0.0005403339464228169` (first failed partial scan). Its two
individual endpoint checks pass in the census. Next: retain the discrete
endpoint alternatives through hierarchy and skin evidence, rather than lose
their correlation in a combined interval. There are 47 pending windows;
this is not a complete partition, clip or throughput result.

The final adjacent times have Float32 bits 805865609/805865610.
`ModelGltfHierarchyTrsLocals.Enclose` evaluates held boundaries separately,
then `Merge` hulls their local lanes before the world hierarchy and geometry
checks. That admits cross-endpoint combinations although only two synchronized
times are possible. Preserve those alternatives through the complete proof;
passing each local independently is insufficient.

All checks are terminal and payload hashes remain unchanged. AWE remains
clean `a36b6de`, reader `0239331`, exact Shared pin `b3305e0f`. No full writer
was repeated, GLB published, consumer pin advanced or new backup created.
Complete clips, Cindy, Blender readback and all broader acceptance remain open.

## Discrete endpoint correlation (September 30)

Shared `aec2b8ab` adds `ModelGltfHierarchyWindows.TryRefine` to the existing
adaptive proof traversal. Ordinary interior splits retain their closed child
intervals. An adjacent Float32 pair instead produces two singleton domains;
each complete hierarchy and geometry proof preserves the same synchronized
time across every node. Singleton refusal is terminal. Every child still
receives the original work charge, scratch reset, cancellation and admission
checks. No keys, clocks, matrix-track allowances or numerical limits change.

`52b92120` adds five regression cases and a narrowly justified exact-adjacency
analyzer exception. `WriterDiscreteEndpointsMediaBuild02` passes Full Media
and Media.Tests compilation with 201/254 existing warnings, zero errors and
no changed-file findings. Core remains the verified `ede649f3` payload.
`WriterDiscreteEndpointsMediaTests01` passes all 136 cases without skips.
The real GLB regression retains both original keys at zero and `float.Epsilon`,
compares saved rest/endpoint geometry and lit directions with reported bounds,
and verifies three completed windows from five charged attempts. A genuinely
singular final endpoint still refuses the entire output. The boundary cases
cover finite extremes, subnormal values, signed zeros and complete stored-time
coverage without enumerating the time domain.

`WriterReporterAdaptiveTrace05` passes the previously terminal pair as two
complete singleton proofs, each completing 1,482 callbacks. It stops at its
64-attempt cap with nine accepted windows and 47 pending, not on a terminal
failure. The later pair at Float32 bits 805865622/805865623 has a combined
skin bound of `0.000501849866934888`; its singleton children are still pending,
so this does not establish a failing individual pose. Exact payloads remain
unchanged and all checks are terminal.

The small accepted windows still do not establish practical full-clip export.
Next: improve continuous-interval correlation so complete animation can be
certified within the existing work budget; repeating the capped trace or full
writer unchanged would not resolve that problem. AWE remains at `a36b6de`,
reader `0239331`, pin `b3305e0f`; complete clips, Cindy, Blender, adoption and
release acceptance remain open.

## Common fractions and componentwise quaternion bounds (September 30)

Shared `57281411` compares weighted quaternion interpolation against one
pointwise reference built from the common stored interpolation fraction and
stored complement. It retains independent source/destination products,
normalization, matrix construction and runtime images. The first-key division
argument is extended in `255f1901` to positive key spans with last <= twice first:
Sterbenz's lemma makes the numerator and denominator subtractions exact, so
both samplers feed the same Float32 operands into the division proof. Negative
origins and wider nonzero-origin spans retain the existing fallback.

`WriterWeightedLaterKeysMediaBuild01` passes Full isolated Media/Media.Tests
compilation with 201/254 existing warnings and zero errors. All 149 focused
cases pass in `WriterWeightedLaterKeysMediaTests01`, including unchanged GLB
keys and actual playback on later spans, antipodal signs, normalization branches,
subnormal times and the factor-of-two boundary. Core remains `ede649f3`.

The measured first-key improvement at `57281411` is useful but insufficient:
`WriterReporterLocalWorldContributions05` reduces the first-refusal bounds from
0.001535550221604018 to 0.0014439676494350728 on [0, 0.016666668], and from
0.000804597237544155 to 0.000771245872000234 on [0, 0.000001]. This is about
6% and 4%, respectively. Source world error is unchanged; destination local
conversion remains the larger contribution. `WriterReporterAdaptiveTrace06`
follows the same 64 interval/status pairs as Trace05: nine accepted, 47 pending,
attempt cap only. Neither diagnostic establishes a full clip or a failing
individual pose. The later-key extension leaves those first-key results
unchanged, so that same trace was not repeated for it.

Shared `5eda5c96` carries raw quaternion component errors separately through
source normalization, target conditional sanitation and matrix construction.
For Q with norm N and normalized reference q, raw component radius e_i and
Euclidean radius E, normalized displacement is bounded by the smaller of E/L
and (e_i + abs(q_i)*E)/L, where L=N_low-E. A target that skips normalization
uses e_i + abs(q_i)*abs(N-1). Original 32u64 and 64u32 arithmetic allowances
remain, with component-sized source storage bounds. Matrix polynomial
sensitivity includes every quadratic and bilinear cross term; arithmetic is
bounded independently over the actual perturbed quaternion image. Optional
bounds are intersected only after the complete original proof succeeds.

This also repairs a real doubled-subnormal arithmetic gap. For quaternion
(0.5, epsilon, 0.5, epsilon), product-first M12 can round both half-epsilon
products to zero before doubling; the ideal lane is two epsilon. A single
half-spacing charge at the doubled magnitude missed part of that difference.
Each affected product/reduction now takes max(round(m), 2*round(m/2)), retaining
both admitted operation orders, gradual underflow and existing finite checks.
Both signs and independent native/scalar/fused/product-first schedules are
covered by regression cases.

The first component build passes with one new CA1859 finding; `0423c0a6`
corrects the private magnitude parameter to its actual array type. Final
`WriterQuaternionComponentsMediaBuild02` passes Full isolated Media/Media.Tests
compilation with 201/254 existing warnings, zero errors and no changed-file
findings. `WriterQuaternionComponentsMediaTests01` passes all 157 cases without
skips in 14.714 seconds. Eight new cases cover independent component deviations,
conditional sanitation, malformed evidence, anisotropic matrix sensitivity and
the doubled-subnormal regression. Core remains the unchanged `ede649f3` payload;
its prior 267-case result was not rerun.

`WriterReporterLocalWorldContributions06` reduces the corresponding broad-window
bounds again, to 0.0013244332751700053 and 0.0006992812935516644: roughly another
8% and 9% relative to the common-weight comparison. Both still exceed the
unchanged 0.0005 allowance. These are first-refusal partial-scan bounds, not
complete geometry maxima or measured visual errors.

`WriterReporterAdaptiveTrace07` still follows the same 64 interval/status pairs
as Trace06: nine accepted, 47 pending, attempt cap only. The final adjacent pair
retains the same partial skin bound, 0.000501849866934888; its singleton children
remain pending, so no failing individual pose is established. Neither the first
partition nor the complete clip is certified. Further local weighted-branch
refinements have not advanced this frontier; the next work is to preserve more
correlation through hierarchy and skin comparison. Do not repeat the unchanged
full writer as a substitute for that implementation work.

All checks are terminal, and receipts confirm unchanged canonical payloads and
AWE source/pin. AWE remains clean `a36b6de`, reader `0239331`, Shared pin
`b3305e0f`. Complete clips, Cindy bounds, Blender readback, the six-case consumer
writer gate, adoption and release acceptance remain open. All six milestones
and TB1-TB6 retain their scope; no new backup, clone or publication was created.

## Retained runtime hierarchy and skin comparison (September 30)

Shared `488e2ac5`, with style/test correction `461f84e2`, retains actual runtime
operand ranges through hierarchy and rigid-point arithmetic. The original
reference-relative errors and finite admission still run first. Dot-product
rounding is bounded over the intersected actual operand ranges; it no longer
uses an unnecessarily broad reference box when narrower runtime evidence exists.

Rigid points retain their rounded source/destination images. An independent
comparison applies ideal output conversion after the stored source point and
can tighten the combined displacement without changing either reference-error
array. Skin comparison accumulates written-weight destination palettes minus
source-weight source palettes after ideal linear conversion, then applies the
shared input point. This preserves common-point correlation across boxes while
charging source and destination execution independently. Source final Float32
stores, both destination grouping orders, signed/changed weights, full retained
slot counts, direction evidence and overflow admission remain intact.

`WriterRuntimeComparisonCoreBuild01` passes with 195/313/254 Core/Core.Tests/
Media.Tests warnings and zero errors. One new S3358 in the comparison helper is
corrected to an explicit branch. The first Core run is 275/276: a new test
incorrectly expected literal zero interval endpoints from outward arithmetic.
The corrected test compares the original exact-product reference, contains the
ideal origin and excludes either actual translated position; no production
bound or tolerance is relaxed. Historical failed evidence is retained.

Final `WriterRuntimeComparisonCoreBuild02` at `461f84e2` passes Full isolated,
locked/no-restore compilation with 194/313/254 existing warnings, zero errors
and no changed-file diagnostics. `WriterRuntimeComparisonCoreTests02` passes
all 276 cases without skips in 6.832 seconds; nine new cases cover runtime
operand ranges, asymmetric comparison, output order, independent execution
schedules, mixed skin weights and original rejection behavior.
`WriterRuntimeComparisonMediaTests02` passes all 157 cases without skips in
15.398 seconds. Media runtime remains the verified `0423c0a6` payload.

The actual Reporter result is narrower than the synthetic improvement:
`WriterReporterLocalWorldContributions07` gives first-refusal bounds
0.0013244332743925931 on [0, 0.016666668] and 0.0006978273295009886 on
[0, 0.000001]. Broad-window improvement is negligible and both exceed 0.0005.
`WriterReporterAdaptiveTrace08` follows the same 64 interval/status pairs as
Trace07: nine accepted, 47 pending, attempt cap only. The first accepted rigid
bound improves from 0.0003302798006283726 to 0.00030164661718657705; its skin
bound remains 0.00043987961944494326. The final adjacent pair's rigid bound
improves to 0.00015577402240796195, but its skin bound remains
0.000501849866934888. Singleton children remain pending; this is not a proven
failing individual pose, complete animation certificate or saved readback.

Next implementation: preserve direct source-to-destination world-difference
bounds through parent-child composition, then carry them into palette and skin
comparison. Current reference-relative errors are propagated independently;
subtracting actual images later loses common-time correlation over moving
intervals. An optional direct comparison must retain the existing arithmetic
profiles, independent execution losses and finite admission. Do not repeat the
unchanged capped trace or full writer in place of that implementation.

All checks are terminal. Receipts identify Core `461f84e2`, Media `0423c0a6`,
reader `0239331`, unchanged canonical payloads and clean AWE `a36b6de` with pin
`b3305e0f`. Complete clips, Cindy, Blender readback, consumer adoption and release
acceptance remain open. All six milestones/TB1-TB6 retain their scope; no new
backup, checkout, native probe or publication was created.

## Direct hierarchy, palette and point comparison (September 30)

Shared `d575438c` carries sixteen direct actual source-to-destination component
bounds through hierarchy nodes. It retains the exact same-time identity
(Dlocal-Slocal)*Dparent + Slocal*(Dparent-Sparent*O), then charges independent
source node arithmetic after ideal output conversion and the complete executed
destination factor-chain arithmetic. Roots preserve their actual output edge;
source roots without parents incur no fabricated source product. Difference
matrices use zero-border error arrays, never affine identity matrices. Original
reference arrays, maximum-error meaning and finite admission remain unchanged.

The same exact stored inverse bind propagates direct world differences into
skin palettes, with both palette executions charged independently. Rigid points
consume direct world evidence. Weighted skin coefficients intersect their
independent image differences with both valid signed-weight decompositions.
Signed/nonunit/changed weights and duplicate/zero slots remain intact. Shared
`9e5e6ae2` consolidates signed and absolute weight changes in the existing helper;
its existing exact-stored-weight analyzer exception now covers the signed
operation. It does not replace exact equality with a numerical tolerance.

`WriterDirectHierarchyCoreBuild01` passes with one new exact-weight S1244
finding. Final `WriterDirectHierarchyCoreBuild02` at `9e5e6ae2` passes Full,
isolated, locked/no-restore Core/Core.Tests/Media.Tests compilation with
194/313/254 existing warnings, zero errors and no changed-file diagnostics.
`WriterDirectHierarchyCoreTests02` passes all 285 cases without skips in
7.991 seconds. `WriterDirectHierarchyMediaTests02` passes all 157 cases without
skips in 17.526 seconds; Media runtime remains `0423c0a6`.

Nine added cases cover correlated moving hierarchies, native/standard source
arithmetic, additional destination factors, rotated/scaled/translated output,
public palette preparation, complete skin influence lists and original overflow
and cancellation. A separate downstream-consumption case uses seventeen exact
moving poses: the optional direct bound must beat the valid legacy fallback by
more than four times through node, rigid point, palette and final skin stages.
Actual independent transform/skin samples and original reporting arrays are
checked, so successful interface plumbing alone does not satisfy the test.

Reporter `WriterReporterLocalWorldContributions08` gives first-refusal bounds
0.0013241361646110653 and 0.000695406702791512. Both remain above 0.0005.
`WriterReporterAdaptiveTrace09` has the same 64 interval/status pairs as Trace08,
nine accepted and 47 pending, stopping at the attempt cap. Its first accepted
rigid/skin bounds remain 0.00030164661718657705 / 0.00043987961944494326;
the final adjacent pair remains 0.00015577402240796195 /
0.000501849866934888. The component improves general comparison evidence but
has not moved this fixture's export frontier. No terminal failing singleton,
complete clip, saved readback or consumer adoption is established. Repeating the
unchanged full writer is not a useful next action.

All checks are terminal and actual payload hashes are unchanged. AWE remains
clean `a36b6de`, reader `0239331`, exact Shared pin `b3305e0f`. The Granny export
gate stays open alongside complete clips, Cindy, Blender readback, consumer
adoption and release acceptance. The next independent visible AWE increment is
native authored-camera selection, already listed in the migration workflow;
this does not retire or replace the export work. No new checkout, backup, native
probe or publication was created.


## Exact unit-influence skin refinement — September 30

Core `782a6ac2` recognizes one unchanged +1 weight with all other retained
weights exactly zero. Both destination grouping orders reduce to the same stored
palette dot. The optional refinement removes redundant normal rounding charges,
while preserving the original full-slot finite admission, dot schedule coverage,
input/output denormal flushing, inherited errors, weight conversion and source
reference. It does not specialize arbitrary nonunit or all-zero weights.

`SingleUnitSkinCore01` passes locked Full isolated Core/Core.Tests compilation
(196/313 warnings, zero errors) and all 52 focused cases without skips in 3.321s.
The two new S1244 findings on `SceneSkinPositionRefinement.Refine` are a narrow
exact-stored-unit classification exception: approximate equality would incorrectly
admit nonunit weights. Independent review found no numeric correctness issue.
Tests cover stored/fused execution, signed zeros, amplified subnormal flushing,
changed/nonunit/negative/multiple weights, canceled work and overflowing inactive
point dots; original full-slot admission remains mandatory.

The unchanged bounded `WriterReporterAdaptiveTrace10` accepts 11 windows with
43 pending at its 64-attempt cap, versus Trace09's nine accepted and 47 pending.
Attempt 63 covers the earlier refused adjacent interval and completes geometry
with skin bound **0.0004686416700428216**, below the unchanged **0.0005** limit;
the prior partial-scan refusal was **0.000501849866934888**. This moves that
specific frontier, not complete-clip acceptance. No broad performance comparison
is claimed across these runs. The trace still covers only the first partition,
using canonical Core, unchanged Media `0423c0a6` and the retained AWE reader
`0239331`; no current consumer writer adoption or saved readback is established.

Next work needs the first offending skin vertex and its influence pattern from
early checked admission, then a targeted refinement. Do not repeat the unchanged
64-attempt trace or full writer. Complete clips, Cindy, Blender readback and the
six-case writer/adoption gate remain open. AWE's separate camera adoption now uses
`2b5a8970` / pin `6bd2d2fe`; this numeric change is not included in that payload.

## Skin failure context, bind comparison and stored-dot arithmetic — September 30

Media `a59fb6f5` attaches owned vertex, mesh, primitive, skin, joint, weight and
per-axis error snapshots when early skin-position admission refuses an export.
The original exception and message remain intact; direction checks, cancellation,
traversal order and work charging are unchanged. `SkinPositionFailureMedia02`
passes all 18 directly affected tests. The first receipt's compile failure is
preserved; the corrected helper uses the existing `SourceArithmeticErrors` API.

Core `00711ba3` carries the exact-real bind-space point into direct joint-world
comparison for one unchanged +1 influence with only unchanged zero companions.
It separately charges source and destination palette rounding, source point
storage after ideal output conversion, and both destination grouping schedules.
The original reference-relative and weight error arrays remain unchanged.
`BindComparisonCore01` passes all 56 focused cases. Trace12 accepts the previously
refused adjacent interval `[4.967054E-10, 4.9670545E-10]` with complete geometry
bound **0.00046567532174693734**, versus Trace11's partial refusal at
**0.0005112979228902802**. Ten accepted windows and 45 pending at the 64-attempt
cap do not establish complete-clip acceptance; a coarser accepted interval can
replace two accepted singleton children, so accepted counts alone are not a
progress metric. The next refusal identifies vertex 155, joint 40 / source node
82, with the same unit-weight pattern.

Core `06c044c7` reuses the existing four-product hierarchy rounding proof for
stored-palette skin dots. Its subset table encloses every supported association
and fused subset over actual operand ranges. Exact-product inherited error is
propagated separately, and only the error field is tightened after the original
full finite admission. Continuous blended-matrix operands retain the old path;
references, derivatives, denormal handling, full influence slots and the 0.0005
position limit are unchanged. Work and stack storage remain constant per dot.

The first focused run compiled but passed 84/85 tests: the new improvement
fixture's two-ULP motion already had a tight whole-image bound, invalidating its
assumed 20% reduction. Test-only correction `5d140d7b` uses a sixteen-ULP moving
domain and its midpoint to distinguish image width from arithmetic-only error.
The correctness checks and threshold are unchanged. `StoredDotCore02` passes
locked Full isolated Core/Core.Tests compilation and all 85 focused tests without
skips; changed files have no diagnostics. Independent runtime samples cover all
24 term permutations, ordinary/FMA/mixed execution, DAZ/FTZ, inherited error and
unchanged reference derivatives. Continuous operands and overflowing cancellation
retain their original behavior. Both the failed and passing receipts are kept.

`WriterReporterAdaptiveTrace13` stopped at checkout-lock admission while the
separate AWE GUI session held its lease. It loaded no payload and performed no
numerical attempt. After that lease ended, `WriterReporterAdaptiveTrace14`
completed using Core `5d140d7b` from `StoredDotCore02`, unchanged Media `a59fb6f5`
from `SkinPositionFailureMedia02`, and the retained AWE reader `0239331`.

Trace14 has the same 64 interval/status pairs as Trace12: ten accepted windows,
45 pending, and the attempt cap as its only stop reason. It improves bounds
without moving the accepted-window frontier:

| Recorded interval | Trace12 skin bound | Trace14 skin bound | Result |
| --- | ---: | ---: | --- |
| `[4.967054E-10, 9.934108E-10]` | 0.0005882446767953771 | 0.0005397095582130281 | Same first refusal: vertex 155, joint 40 |
| `[4.967054E-10, 4.9670545E-10]` | 0.00046567532174693734 | 0.00039694116803463324 | Complete geometry remains accepted |
| `[4.9670634E-10, 4.9670684E-10]` | 0.0005641905247985539 | 0.0005157255245918199 | Same final recorded refusal |

The last refusal still exceeds 0.0005. Its combined coordinate bounds are
`[0.0003306337190513698, 0.0003148666295651155, 0.00023981902786908226]`,
with zero weight-conversion allowance. Source error arrays are unchanged;
destination arithmetic supplies this improvement. Further work must identify and
reduce remaining independently justified world/palette/point terms, rather than
repeat the unchanged trace or relax the limit. Their separate contributions have
not yet been measured at vertex 155, position
`[-107.5554, -2.4374638, 125.226814]`; dominant-term attribution remains needed.
No terminal failing singleton,
complete clip, Cindy result, saved readback or six-case consumer adoption is
established by these bounded checks.

All numerical processes are terminal. Trace14 confirms unchanged canonical
payloads and clean AWE `e0de00df` / pin `177aea09`; its managed reader remains the
older explicitly recorded binary, so this is not current consumer integration
or release acceptance. No additional clone, backup, native probe, full writer
run or publication was performed. All six milestones and TB1-TB6 remain in scope.

## Native hierarchy store bounds and recorded-point attribution — September 30

`WriterReporterSkinAttribution02` resolves the pending attribution above without
another adaptive traversal. It evaluates the one recorded vertex 155 / joint 40
at `[4.9670634E-10, 4.9670684E-10]` through the loaded production certificate,
using Core `5d140d7b`, Media `a59fb6f5` and reader `0239331`. The complete bound
is exactly **0.0005157255245918199**, reproducing Trace14's refusal. The first
attribution receipt records a diagnostic Decimal-to-Double argument error; its
corrected second receipt is terminal and preserves all original input hashes.

The retained component evidence attributes approximately the following amounts
to the three output axes. These are separate ordinary-double diagnostic sums
from the certified arrays, not new independently certified bounds:

| Contribution | X | Y | Z |
| --- | ---: | ---: | ---: |
| Bind-space point times world comparison | 0.0002252362 | 0.0001988685 | 0.0002047313 |
| Source palette rounding | 0.0000401271 | 0.0000381851 | 0.0000138345 |
| Destination palette rounding | 0.0000401271 | 0.0000381851 | 0.0000138345 |
| Source point arithmetic and storage | 0.0000022478 | 0.0000109879 | 0.0000008621 |
| Destination point arithmetic | 0.0000228956 | 0.0000286400 | 0.0000065565 |

The world-translation components alone contribute approximately
`[0.0001792908, 0.0001678467, 0.0001578331]`. This evidence selected native
hierarchy Float32 stores for the next implementation, rather than duplicating
the palette's existing arithmetic refinement or changing the error limit.

Core `b477c7fb` retains the complete original native multiplication and both
translation-store admission passes, then optionally tightens each store with
the existing Float32 half-spacing bound over its full widened input interval.
It retains incoming error, native product/add order, gradual underflow, original
reference and derivative fields. Original overflow refusal completes before any
minimum is taken; destination grouping and FTZ rules are untouched. The work and
storage remain constant per matrix. `90b82f92` only groups the overloads to fix
the introduced S4136 finding; it changes no arithmetic.

`NativeStoreCore01` passed 118 focused cases with that one new ordering warning.
Final `NativeStoreCore02`, source `90b82f92`, passes locked Full isolated
Core/Core.Tests compilation and **118/118** cases without skips or changed-file
diagnostics. Four new cases compare independent `SceneGrannySrtMath.ComposeWorld`
execution with moving/canceling inputs, inherited uncertainty and derivatives,
gradual subnormal stores, and both conservative finite-copy and true-overflow
refusals. The final Core DLL SHA-256 starts `2192B008DDB2958A`; its complete hash
and source identity are in the receipt. Independent numeric review passed.

The new Core has **not yet been measured on the recorded Reporter point**.
AWE's updated reader `e7d78c0` now requires the new Shared bounded-read API;
loading it with Media `a59fb6f5` would mix incompatible assemblies. The verified
Media source difference from `a59fb6f5` through `90b82f92` is solely
`IO/SourceFileRead.cs`, with no writer source change. `NativeStoreMedia01` prepared
an explicit Media refresh while retaining the tested Core. Free RAM remained
below the normal 4 GiB threshold, so only its verified waiting helper was stopped
before compilation; exit -1 and `admission-cancellation.json` record this outcome.
Core and Media hashes are unchanged, and no new attribution receipt was created.

Next: finish the controlled Media refresh and the corrected consumer test build,
then evaluate the same single point with actual reader/test assembly identities.
The prepared diagnostic checks exact Float32 point, weight and inverse-bind bits,
palette-to-source-node identity, and retained ideal reference equality before
comparing results. Report that result before another broader trace. All numerical
processes are terminal. Complete clips, saved readback, consumer writer adoption
and release acceptance remain open; the new unit tests do not close those gates.

September 30 follow-up: memory recovered and `StreamedTextPortable02` now builds
canonical Media `2c36dde5` against the preserved Core90 payload. Compared with
`a59fb6f5`, only `SourceFileRead`, `SourceReadFingerprint` and the new
`SourceTextReadStream` differ; writer sources are unchanged. Media SHA-256 is
`C8D9E245A6FC6FF2CFDF61FD28579DC65352D548E6BEDB60B310BCC2BF19DE72`.
The previous Media02 script's one-file/prior-payload guards are obsolete and
must not be rerun unchanged. The corrected AWE input/instance tests now pass.
The single Reporter-point attribution remains unrun; verify its loaded identities
and normalized input equivalence using these new receipts before measuring it.

## Reporter arithmetic-path correction and source normalization — September 30

`WriterReporterSkinAttribution03` completes the pending single-point comparison
with Core `90b82f92`, Media `2c36dde5` and the actual AWE reader `9f12960`.
The recorded Float32 point, influences, joint identity, inverse bind and ideal
reference are unchanged. The result remains **0.0005157255245918199**, above
the unchanged **0.0005** limit. Loaded payload hashes and the application pin
remain unchanged; the diagnostic temporary output is removed normally.

`WriterReporterSkinAttribution04` then records the actual source contracts for
all 26 nodes from joint 82 through its ancestors. Every one uses **Standard**
composition. This is a Granny 2 fixture; the qualified Granny 1 native-store
path is not executed. The previous attribution correctly isolated the large
world contribution but selected an inapplicable native-store refinement for
Reporter. Its existing synthetic/native results remain valid in their own
scope; they are not progress on this particular refusal. No new broad adaptive
trace or full-clip conversion has been run.

The current refinement instead retains a quaternion component's dependency on
its contribution to the source norm. It bounds `x / sqrt(x*x + otherSquares)`
using signed extrema, accounts separately for Core's ordered binary64 norm and
division, then performs the existing Float32 store. Original finite admission
and stored images run first; the optional image may only narrow their
intersection. Destination sanitation, source playback and the error limit stay
unchanged. Focused tests and the same recorded point must pass before claiming
an improvement or moving any consumer pin.

Runtime `d6e03fee` implements that refinement. `SourceNormalizationMedia01`
passes all **61** affected cases, including nine new normalization cases and
existing encoded rotation/hierarchy checks. One exact-representability analyzer
finding receives a narrowly justified suppression in `9e4fe803`; a test assertion
is expressed with `Assert.Contains` in `1526b47b`. Neither changes the arithmetic.
Final `SourceNormalizationMedia02` passes Full isolated Media and test compilation,
with **201 / 254 existing warnings**, zero errors and no changed-file findings;
all **61** cases pass with zero skips. Core, Processing and SharpGLTF payload hashes
are retained. This is a focused incremental build, not clean-checkout acceptance.

`WriterReporterSkinAttribution05`, using the runtime `d6e03fee` payload, reduces
the same point's bound to **0.0004570986187915857**, about **11.37%** narrower and
within the unchanged **0.0005** allowance. Original position, influences, joint
identity and inverse bind remain exact. The source reference envelope narrows
because the same normalization is enclosed more tightly; it is not byte-identical
to the old interval and does not represent a change to source animation.

The following complete registered-writer attempt,
`WriterReporterFullNormalization01`, reaches its **120-second cancellation** in
adaptive-window skin-palette preparation. It does not publish a GLB or reach saved
readback. The temporary directory is removed, loaded payload hashes remain intact,
and the process is terminal. This establishes a useful point-level improvement
and an unfinished full-clip completion gate. Do not repeat capped traces or claim
complete Reporter/Blender/consumer adoption from the point result. Next, retain
attempted/accepted window counts and current-window context when the existing
production planner cancels, then address the measured cost or remaining refusal.

The [compact evidence record](validation/source-normalization-reporter-20260930.json)
links the exact receipts and payload identities. The
[callable review](complexity/source-normalization-images.json) covers the changed
normalization method and every new helper/test callable. AWE remains `12d58cc`
with scoped Shared pin `8ecc8b7c`; no application or peer pin moved.

## Cancellation progress and palette arithmetic reuse — September 30

Shared `0abdbf17` retains constant-space proof context on the original cancellation
exception: charged/admitted/refined counts, current and last intervals, bounded
refusal identity, and local versus geometry wall time. Original cancellation,
work ceilings, animation keys, traversal and numerical limits remain unchanged.
`0e730a30` corrects a test-only CA1861 assertion finding.

`85bfa27a` reuses raw dot-arithmetic bounds already computed during the same
joint's palette preparation. A complete pair avoids 24 duplicate dot-proof calls
per joint. Incomplete/nonfinite scratch takes the original recomputation path;
final refined errors are not substituted for raw arithmetic, and nothing is
cached across phases. Seven new cases cover exact field equality, fallback,
phase/output changes, partial failure, overflow and cancellation; they are unrun.

`HierarchyProgressMedia01` compiles Media/tests with 201/255 warnings and zero
errors, then stops at the normal 4 GiB test-admission check. The one new test
warning is corrected but unrebuilt. `HierarchyProgressMedia02` stops at initial
build admission without compilation. Both are terminal with unchanged source and
dependencies. Current Media identifies `0abdbf17`; Core remains `90b82f92`.
These failed overall receipts cannot authorize a full writer diagnostic. No new
export attempt, performance measurement, saved readback or AWE pin change occurred.

Next, finish corrected Media validation and run one instrumented baseline before
building Core's palette reuse. Then check exact results and actual full-clip cost.
See [pending validation](validation/hierarchy-progress-20260930.json) and
[callable review](complexity/hierarchy-progress.json). All wider gates stay open.


### Completed focused checks and measured subdivision — September 30

`HierarchyProgressMedia03` passes Full isolated Media/tests and all **64** cases,
with 201/254 existing warnings, zero errors and the test-style finding removed.
`PaletteArithmeticCore01` passes Full Core/tests and all **105** cases, including
the seven reuse cases, with zero errors. Its one new test-only CA1859 is corrected
in `0d5afdc2`; that signature correction is not rebuilt yet. Both executed payloads
identify `e062cfbd`, with source/dependency hashes in the receipts.

The paired 120-second registered-writer runs preserve the same source, options,
reader, Media and tolerance. `WriterReporterProgressBaseline01` uses Core90 and
completes 425 attempts / 202 accepted windows; `WriterReporterPaletteReuse01`
uses the new Core and completes 543 / 259. This is one observed pair under varying
system load, not a general throughput guarantee. Both cancel without output or
readback. The accepted frontier only moves from roughly 2.73e-8 to 3.33e-8 seconds
of a four-second clip: interval subdivision, not duplicate palette work alone,
prevents practical completion.

`ReporterFrontierPointBaseline01` independently reproduces the exact last baseline
refusal, vertex172 at node84/mesh0/primitive0 over [2.731879e-8, 2.7318798e-8], with
bound **0.0005010760911822691**. The actual four slots contain one unchanged unit
influence, palette joint38/source node80, and three zero slots. Exact source-point
bits, ordered source/written weights, reader and corpus hashes are verified.
The intended [0, 0.0001] probe is invalid as wider-window evidence: its retained
receipt has a null second endpoint because `[single].0001` is a PowerShell member
expression. ValueTuple converts that null to zero, so 0.00027738833920312836 is a
singleton time-zero observation. The actual recorded refusal and first partition
have valid endpoints; no nonmonotonic wider-window conclusion is established.
The harness now uses `[single]0.0001` and rejects missing/nonfinite/reversed endpoints.
This correction preserves the original receipt and is not whole-clip evidence.

The next implementation retains the bind-space point while propagating the
source-to-destination hierarchy difference. Each node's local conversion and both
executions' rounding remain charged independently. Original finite admission and
all references stay unchanged; optional contraction can only tighten a complete
bound. Its immutable parent evidence has O(N) storage and bounded, cancellable
iterative point queries. It has not been compiled or tested yet. AWE and peer pins
remain unchanged; full-clip completion and consumer integration stay outstanding.


`6aedf1dd` checkpoints that point-contracted hierarchy implementation. It retains
one immutable local recurrence per node, shares parent records and computes all
three point-error axes in one cancellable traversal capped at 256 ancestors. Nine
focused cases exercise independent schedules, output-root losses, influence gating,
depth/nonfinite/missing-context fallback, ownership, overflow and cancellation.
No public option or acceptance limit changes. Original matrix-only callers remain.

This source is **not built or tested**. Free RAM fell to about 1.7 GiB before the
build, below the existing 4 GiB admission requirement, so no predictable blocked
build was started. The existing Media/Core payloads still identify e062cfbd. The
[scoped callable review](complexity/hierarchy-point-comparison.json) and
[pending validation record](validation/hierarchy-point-comparison-20260930.json)
retain the new commit and exact baseline. At normal admission, use the prepared
check-hierarchy-point-comparison.ps1, then the bounded frontier diagnostic with
its successful Core receipt. No new performance or full-export claim is made.


### Point-contracted hierarchy validation and remaining frontier

Core `fac74400` now passes all 114 selected cases after Full isolated compilation:
196 Core / 313 test warnings, zero errors and no new findings. The first run's
root fixture incorrectly required an eightfold improvement where the existing
singleton comparison already retained cancellation. Its correction preserves
independent root-loss and actual-position containment, and requires exact unchanged
bounds for that case. The original failed receipt remains recorded.

`ReporterFrontierPointContraction02` improves the original vertex 172 complete
bound from 0.0005010760911822691 to **0.0004832607012148596**, below the unchanged
0.0005 allowance. Source/reference arithmetic evidence is unchanged. The corrected
actual [0, 0.0001] domain remains above tolerance at 0.001585858171721072.
The preceding scratch diagnostic failed while reading internal properties without
reflection; that harness failure is retained separately from production evidence.

The full registered writer still cancels at 120 seconds: 507 attempts, 242 accepted
windows, ending near 4.62e-8 seconds of the four-second clip. Its next refusal is
vertex 334, palette joint 41/source node 83, with complete bound
**0.0005023418686202604**. A bounded probe reproduces it exactly; the matrix-only
control is 0.0005311052454337178. No complete output or saved readback exists.

All ten active rotation ancestors for vertex 334 use weighted interpolation and
already admit the existing weighted component proof. Shared `bb3fe31c` adds the general Linear
component refinement for sine and other previously unqualified spans, but is
not established as the solution to this frontier. It must be built and tested,
then compared at the exact current point before another full-writer run is useful.
Its 14 focused cases are written but unrun. The [scoped callable review](complexity/hierarchy-linear-components.json)
records all five changed production and eighteen new test callables. Memory has
fallen near 2 GiB; normal 4 GiB build admission remains in force.
All completed handles are terminal. Core payload is `fac74400`, Media remains
`e062cfbd`, and AWE remains clean `12d58cc` at unchanged pin `8ecc8b7c`.

Exact hashes and failed/successful receipts are in
[point-comparison validation](validation/hierarchy-point-comparison-20260930.json).
Full-clip performance, readback and consumer adoption remain open; unrelated
browser/media adoption does not depend on this numerical writer increment.


`HierarchyLinearComponentsMedia01` completes Full isolated Media and test builds
at `e0d6e0bb`: 201/254 existing warnings, zero errors and no new findings in the
three changed files. Source and dependency hashes remain unchanged. The test-stage
4 GiB admission times out before any tests start; available memory is then about
1.9 GiB. The original terminal receipt has exit 1 for that admission failure, not
a test failure. No diagnostic is run against the untested new payload.

Canonical Media is now `e0d6e0bb` (SHA256
DD3E2C0528F726A419CA798DC71A32E2364E9BA8063C90864BCB498CCD1ACC6E),
so older Media03 hashes no longer identify the current binary. The prepared
check-hierarchy-linear-components-tests.ps1 verifies the completed build receipt,
source and payload hashes, then runs only the 78 selected cases under normal
admission. It preserves the failed-admission receipt and avoids rebuilding
unchanged code. The current-frontier diagnostic then needs that successful test
receipt and expected Media commit e0d6e0bb99b268cbfb2c62c89472796c6f06d274.


### Completed ancestor bounds and rigid integration gap — October 1

The test-only `HierarchyLinearComponentsTests01` resumption passes all 78 cases
against the retained Media `e0d6e0bb` payload. The earlier test-admission failure
remains a separate historical receipt. Exact point-term reconstruction shows
that the general component change does not change the Reporter vertex 334 bound:
its X/Y axes still choose matrix bounds, while Z chooses full point contraction.

Core `f5adf020` retains each admitted node's completed matrix bound and can cut
an already-contracted point recurrence at any ancestor. Independent per-axis
minima are published only after the original complete finite traversal succeeds;
all local, ancestor, root/output, palette and point rounding remains charged.
`HierarchyPointCutsCore01` passes Full isolated Core/test builds and all 123 cases
(196/313 existing warnings, zero errors and no changed-file findings).

The actual `ReporterCurrentFrontierCuts01` bound is 0.00049349419659449 at the
previous vertex 334 refusal, matching the preliminary experiment and falling
below the unchanged 0.0005 allowance. Its reference-relative errors are unchanged.
This is a bounded point result, not full-clip completion.

`WriterReporterHierarchyCuts01` still cancels at 120 seconds, after 489 attempts,
233 accepted windows and 255 refinements. It reaches only 4.768372e-8 seconds of
the four-second clip. Geometry uses 114.934 seconds of measured stage time.
The next refusal is rigid node 26, bound 0.0005737333935567767 on
[4.768372e-8, 4.967054e-8]. The rigid certificate still contracts only the matrix
bound; reusing the existing point recurrence there is the next integration step.
No output, saved readback, useful full-clip speedup or consumer adoption is claimed.
Current Core is f5adf020, Media remains e0d6e0bb; AWE and its pin are unchanged.
The exact receipts are retained in the point-comparison validation record.


### Rigid point reuse checked — October 1

Shared `ae1999dd` connects the existing rigid point/box certificate to the same
bounded point recurrence. It first completes the original finite comparison,
then adds both independent point-rounding losses to the optional inherited bound
before taking a minimum. Source output conversion still follows its point store.
The original reference, source and destination error arrays remain unchanged.

`HierarchyRigidCore01` passes Full isolated Core/test builds and all 43 affected
cases, including nine new cases. Existing warnings remain 196/313; zero errors
and no changed-file findings. The actual node 26 refusal improves from
0.0005737333935567767 to 0.00044813928516147317 under unchanged 0.0005 tolerance.
The original matrix-only control reproduces exactly. The 100us and first-partition
bounds improve but still exceed tolerance. See ReporterRigidFrontierBaseline01
and ReporterRigidFrontierContraction01 for exact inputs and payloads.

`WriterReporterRigidContraction01` still cancels at 120 seconds after 455 attempts
and 216 accepted windows, reaching about 4.47e-8 of four seconds. Its latest
refusal is node 84 / skin vertex 155 at 0.0005970779091232393. This bounded point
improvement has not established useful whole-clip progress or a speedup. There
is no complete output or saved readback. AWE remains at its accepted scoped pin;
Core's current checked payload identifies ae1999dd, Media remains e0d6e0bb.
The next numerical work must address the broader tiny-window behavior rather
than treating another isolated point improvement as a solution to the full clip.

### Correlated weighted interpolation — October 1

Shared `f8f1009e` retains the common interpolation fraction in quaternion
references and quaternion/vector runtime images. It intersects the original
admitted image with `A + r*(B-A)`, retaining the stored complement correction,
independent source/destination fractions, product/add/store rounding and each
normalization policy. Original finite admission still runs first; sine
interpolation, authored keys, output arithmetic and tolerances are unchanged.

`HierarchyWeightedCorrelationMedia01` passes Full isolated Media/test builds and
all 94 selected cases. Two new test-only analyzer findings are corrected in
`ac3137e8`. `HierarchyWeightedCorrelationTests02` builds only the test project
and passes all 14 affected cases with 254 existing warnings, zero errors and no
changed-file findings; the checked runtime dependencies remain byte-identical.
The scoped callable review is `docs/complexity/hierarchy-weighted-correlation.json`.

The nine-domain `ReporterWindowCostsCorrelation01` comparison uses the same
retained production reader and complete geometry as `ReporterWindowCosts02`.
First-partition skin bounds improve from 296.6054906462006 to
0.0074460620690851844; rigid bounds improve from 39.29386359894345 to
0.003920330033655678. The 100us skin bound improves from
0.0016971945619161848 to 0.0012024150123189543. These are tighter conservative
bounds, not changes to animation or measured output error.

The recorded refusal window still has a whole-geometry skin maximum of
0.0006158927663675999. Singleton results also remain unchanged. This has not
established useful full-clip speedup, complete export or saved readback; no
unchanged full writer rerun was performed. The remaining small-window behavior
needs a structural diagnosis before another refinement. AWE stays at its accepted
pin and no other consumer moves. Exact receipts, payload hashes, historical
harness failure and all nine before/after domains are retained in
`docs/validation/hierarchy-weighted-correlation-20261001.json`.

### Integrated normalization sensitivity — October 1

Shared `03d5c79e` intersects each admitted quaternion component perturbation with
the integral of its normalization derivative row. Along `x(s)=Q+s*e`, the
existing positive norm floor remains valid; the existing Euclidean displacement
encloses every unit direction. The diagonal coefficient `1-u_i^2` retains the
numerator/norm cancellation, with independent off-diagonal errors still charged.
This is optional evidence after original admission. Source binary64 normalization,
Float32 stores, target sanitation and its rounding allowances remain unchanged.

`HierarchyNormalizationSensitivityMedia01` passes Full isolated Media/test builds
and all 111 selected cases, including twelve new signed-radial and moving-direction
cases. Test-only `a1c6cbdd` adds explicit braces to remove the new S3973 finding.
`HierarchyNormalizationSensitivityTests02` rebuilds only tests and passes all
twelve affected cases with 254 existing warnings, zero errors and no changed-file
findings; runtime dependencies are byte-identical. The scoped callable review is
`docs/complexity/hierarchy-normalization-sensitivity.json`.

`ReporterWindowCostsNormalization01` repeats the same nine bounded complete-geometry
domains. At 1us, skin bound improves from 0.0010471302917815341 to
0.000972281527879027; at 100us, from 0.0012024150123189543 to
0.0011901299198731807; over the first key window, from 0.0074460620690851844 to
0.0073981258606727485. The recorded tiny-window maximum remains
0.0006158927663675999, and singleton bounds are unchanged. No complete clip,
saved readback or useful full-clip speedup is established; no full writer rerun
was performed. The next diagnosis must identify the actual bound that dominates
that tiny interval, since this normalization refinement does not resolve it.
Exact receipts, inputs, payloads and all nine comparisons are in
`docs/validation/hierarchy-normalization-sensitivity-20261001.json`.

### Recorded joint-chain attribution — October 1

`ReporterLocalMergeRefusal01` completes under normal 4 GiB admission and a
30-second cancellation bound, with the existing checked Core/Media and retained
AWE reader. It reproduces every production branch and accumulated local envelope
exactly: eleven ordinary ancestors, 33 branches and 396 affine-lane comparisons
for the historical node 84 / vertex 155 refusal. Every comparison selects the
runtime-image candidate. Nine interior quaternion images include multiple stored
values; only Spine1 and Neck are frozen. Clavicle node 32 has the largest local
rotation lane (5), 1.0728836059570315e-6. These are interval bounds, not measured
same-time output errors or a ranking of final point contributions.

This explains why the optional normalization refinement leaves these locals
unchanged. The next implementation needs to preserve execution dependence in
runtime images or prove source/destination correlation; overlapping ranges alone
cannot establish equal execution. No new numerical runtime change or unchanged
full export is justified by this result. The historical first refusal is not the
complete-geometry maximum, and this probe did not recompute its current point
certificate. Payloads and AWE source/pin remain unchanged. The compact receipt is
in the existing normalization validation JSON; complete local records remain in
the ignored diagnostic directory.

### Bounded normalization-to-matrix implementation — October 1

`ReporterLocalMatrixCorrelation02` completes under normal 4 GiB admission with
unchanged payloads and exact reproduction of all original local branches. Its
source-only feasibility candidate enumerates complete raw stored domains of
4–54 tuples on nine moving joints, narrowing 24 local matrix comparison lanes.
Clavicle lane 5 falls from 1.0728836059570315e-6 to 7.152557373046876e-7.
This does not measure the final point/geometry maximum or complete writer speed.

Runtime `aa5c3c2f` implements the bounded proof in the canonical Media pipeline.
It normalizes each complete raw tuple and unions matrices after conversion,
retaining both signed zeros, all existing arithmetic schedules and cancellation.
Domains above 256 tuples and unsupported calculations retain the original proof.
The destination, source keys, reference errors, previous branches and tolerance
remain unchanged. Fifteen new tests cover independent actual source matrices,
measured narrowing, signed scale, cap boundaries, malformed domains, cancellation
and unchanged inputs. The scoped source-hashed review covers 31 callables.

`HierarchyNormalizedMatrixMedia01` times out before compilation. Attempt02
compiles Media at `d7bb03dc` with 203 warnings and zero errors, then times out
at normal 4 GiB admission before test compilation. Two new S1244 findings require
exact Float32 round-trip checks; `6646f2bc` adds a scoped documented exception
without changing arithmetic. Its rebuild and all 15 new tests remain pending.
Current Media now identifies `d7bb03dc`; Core remains `ae1999dd` and the old test
payload remains unchanged. Attempt03 stops at initial normal memory admission
before compilation. The stage-aware runner is ready for attempt04; completed
stages may be resumed only with matching source and binary inputs. After tests
pass, compare the same nine geometry windows before another full-clip run. Exact receipts are in
`docs/validation/hierarchy-normalized-matrix-images-20261001.json`.


`HierarchyNormalizedMatrixMedia04` subsequently passes Full isolated Media and
test builds at `b844acc0`, with 201/254 existing warnings, zero errors and no new
findings. All 126 cases pass, including 15 new cases. The nine-domain production
comparison in `ReporterWindowCostsNormalizedMatrix01` tightens four domains.
The recorded skin maximum falls from 0.0006158927663675999 to 0.0005475282260861129,
still above unchanged 0.0005. Rigid maximum falls to 0.000340403938632389. Singleton
and first-partition bounds are unchanged. Runtime/dependency/consumer identities
are retained in the receipt. No full writer run, complete output/readback or
speedup follows from this result. The next step is current worst-vertex/term
attribution, not another unchanged full export.


`ReporterCurrentMaximumTermsNormalizedMatrix01` locates vertex 215, sole unit
influence on source joint 80, as a vertex attaining that current maximum. Exact
reconstruction separates the hierarchy query, independent palette costs and
point arithmetic. Hierarchy dominates; even illustratively removing all point
arithmetic leaves about 0.0005076677991, above the limit. That removal is not an
admissible certificate. Trace the hierarchy query's winning cuts and largest
ancestor contributions next; neither an old first-failure vertex nor point-only
refinement is an adequate target for the remaining case.


The completed hierarchy trace (attempt03, after two preserved diagnostic adapter
failures) reproduces all 26 nodes and exact published axes. Winning cuts are
X depth 8/node 76, Y depth 0/node 80 and Z depth 14/node 46. The Y matrix tail is
dominated by translation lane 13 (0.0002288818360796086); selected X-prefix costs
come mainly from hand/finger arithmetic, while Z-prefix costs come mainly from
upper-arm/clavicle conversion. A discarded full traversal is not a decomposition
of the winning matrix tail. Before further generic bound refinement, revalidate
the exact LCP executable/DLL pose and skinning path, following the owner's
question. Existing binary-based evidence for idle selection, Granny 1 curves and
Granny 2 decompression is narrower than this complete path.

## Original LCP runtime investigation — October 1

The exact September 16, 2005 PC executable and its adjacent Granny 2.4.0.10 DLL
have now been traced. The ordinary nonrigid path samples controlled animation,
builds world/composite matrices with the actor root matrix, calls
`GrannyDeformVertices` into a locked vertex buffer, and draws the resulting
32-byte position/normal/UV vertices with an identity D3D8 world transform.
Rigid, morph and alternate-binding branches remain distinct. This is static
call/argument evidence, not an observed complete game-frame trace.

The DLL's degree-one and degree-two quaternion kernels use component B-splines
followed by the approximate normalization multiplier `(3 - dot(q,q)) / 2`.
They do not use ordinary SLERP with exact-length normalization. Fifteen guarded
native degree-one samples match a reconstruction of the traced kernel bit for
bit. This finite synthetic check does not qualify arbitrary inputs or every
floating-point control state. Native x87 stores also distinguish the first
three components from the fourth during normalization; retain that detail when
implementing a qualified sampler.

The original NewsReporter `reporter_idle1.GR2` was loaded through this exact DLL.
It has 50 transform tracks: 15 quadratic orientation curves with 130 knots each,
25 constant orientations and 10 empty orientations. All 360 guarded samples
through `GrannyEvaluateCurveAtT` complete. These are noncycling local-curve
observations, not control accumulation, bone composition or skinning parity.

Current AWE `Gr2ModelBuilder.SampleRotations` resamples the original curves at
the prepared time-step schedule, normalizes keys and aligns signs. Shared then
uses SLERP and another exact normalization between these prepared keys. The
earlier export certificates therefore bound conversion of the **prepared
Shared scene**, not its fidelity to the original game runtime. Granny 1.2b's
separately qualified sampler does not establish Granny 2 equivalence.

`LcpReporterManagedComparison01` is prepared to compare these original native
samples with the retained AWE sampler and Shared interpolation. Its normal
4 GiB admission timed out before loading assemblies or comparing values. The
actual fixture difference is not yet quantified. `LcpNativeRotation01` also
retains a helper setup failure: inherited PowerShell module paths hid
`Get-FileHash`. Attempt02 corrected only the child process module path and
completed; no global configuration changed.

Next, measure the local sampler mismatch, then qualify the original curve
endpoint/cycling and complete pose/deformation path. Retain original knots and
controls through the existing curve contracts with an explicit Granny 2
quaternion policy; do not substitute the Granny 1 arithmetic or weaken export
tolerances. Quaternion export needs corresponding GLB and Blender handling.
No production source, application pin, or current arithmetic premise changed
in this investigation. All owned checks are terminal. Exact input hashes,
receipt hashes and limits are in
[the runtime investigation record](validation/lcp-native-runtime-20261001.json).

### Retained Granny 2 quaternion implementation — October 1

The subsequent comparison completes against both PC53 and PC24 native samples.
AWE's prepared 241-key schedule reaches a maximum quaternion-component difference
of 0.0016395524144172668 on the Reporter right calf at 3.99 seconds. Evaluating the
original curve directly reduces the observed maximum to 1.1920928955078125e-7.
These are local-curve differences, not a measured world-space mesh error.
The earlier comparison02 argument-packing failure remains in its diagnostic
directory; comparison03 and the separate PC24 run complete.

The executable first selects PC53, but its later D3D8 CreateDevice flags are
0x20, without FPU_PRESERVE. This supports PC24 as the configured game state,
following the [documented Direct3D floating-point behavior](https://learn.microsoft.com/en-us/windows/win32/dxtecharts/top-issues-for-windows-titles).
It is static configuration evidence, not a live game-thread control-word capture.
Native PC24 probes explicitly select and restore their thread's precision.

Runtime `0dbc4fec` adds `SceneGranny2QuaternionSampler` over the existing immutable
curve payload. It retains inclusive knot ownership, original controls, open-end
padding, boundary-only sign alignment and the observed normalization stores.
An explicit PC24/PC53 policy separates significand rounding from Float32 stores;
it does not change the process floating-point mode. The shared stored-quadratic
coefficient helper also replaces the identical GR1 sequence without changing
GR1's knot or normalization rules. Full Core compilation has 196 existing
warnings and no errors or new runtime findings.

The first test invocation rejected an internal wildcard before execution.
The corrected invocation passes 251 cases and skips one existing explicit native
fixture case. The actual built sampler then matches all 764 retained native
samples bit for bit: 360 original Reporter samples in each precision mode and
44 synthetic samples covering boundaries, signs, nonuniform knots and extended
intermediate exponents. This finite evidence does not qualify all curves,
revisions or the complete x87 exponent domain. Test-only `fb82ab43` removes one
new constant-array analyzer finding. Its Full test compilation has 313 existing
warnings and zero errors; Tests04 reuses that payload and passes all 40 affected
cases without recompilation. Tests02 retains a wrapper return-value capture
error after successful compilation, and Tests03 retains a memory-admission
timeout before any tests ran.

The sampler is not yet attached to AWE's prepared scene. Controlled animation
adds an EndLocalPoseAccumulation normalization after curve sampling; generic TRS
and GR1 world composition are not interchangeable with that path. Next compare
the original controlled local-pose quaternion and flags, then preserve the
qualified GR2 controller through scene, preview and independent GLB/Blender
conversion. Loop windows, control accumulation, matrix arithmetic, deformer
parity and consumer adoption remain open. Existing approximation certificates
still describe the prepared scene, and no tolerance was relaxed.

The subsequent original controlled-pose probe completes eighteen poses over all
42 Reporter bones: nine exact times in each precision, fresh instances and one
noncycling full-weight control. All 756 transforms have one current-epoch
contribution at weight one, and clamped-clock bits match the requested times.
Of 702 rotations with nonempty matching source curves, eighteen reverse sign
and fifty have additional component changes after diagnostic sign alignment;
the largest aligned difference is 5.960464477539063e-8. The large raw difference
from a quaternion sign flip is not an orientation or vertex error.

Observed transform flags are 3 for 684 transforms, 1 for 54 and 7 for 18, so
assuming every bone uses the same world-matrix path is invalid. These captures
now supply a reference for the actual scene-controller work. Explicit near-unit
polynomial and reciprocal-square-root accumulation fixtures are next; complete
managed controller, matrix, deformation and consumer parity remain open.

Runtime `3602aa21` now implements that separate accumulation finalization in
`SceneGranny2PoseMath`. It preserves the z/y/x/w norm order, inclusive stored-norm
thresholds, near-unit polynomial, and reciprocal sqrt of the retained norm.
Twenty original-DLL before/after fixtures cover both branches, threshold
neighbors and signed zeros. Full isolated Core/tests compile with 196/313
existing warnings and zero errors or changed-file findings. All 82 focused cases
pass, including 26 new pose cases; no skips. Applying the built finalizer to all
702 comparable original curve outputs reproduces their controlled-pose bits
after diagnostic sign alignment. This last comparison uses the observed sign;
it does not implement or qualify rest-relative sign selection itself.

The next integration seam is a distinct typed Granny 2 matrix controller in the
existing `SceneMatrixTrack`/`SceneMatrixCurve` structure. Generic rotation tracks
and layer mixing normalize again; the `GrannySrt` field selects Granny 1 world
composition. Neither is an appropriate shortcut. Preserve the new controller
through AWE's `ModelBoneTrack`, `GrannyPreparationCopy`, `ModelRigPreparation`
and `AweExportTransformTracks`, and handle GLB/Blender explicitly. The native
matrix, clock/loop and complete deformation stages remain required before
consumer parity. Source-hashed review: [pose normalization](complexity/granny2-pose-normalization.json).

### Granny 2 binding and contribution signs — October 1

Runtime `51da6c0c`, with analyzer-only branch correction `824a18ae`, preserves
binding sign selection and the first unit-weight contribution. Binding uses
ordered z/y/w/x dots on original endpoint/rest controls; RestRelative contribution
alignment instead uses w/z/y/x. Neither stage normalizes or changes source keys.
Original-rest classification selects 41 Keep and R Finger0 Negate in both
precisions, predicting all 702 signs; built-pipeline execution remains pending.

Initial Full builds pass all 100 focused cases (18 new), with 197/313 warnings,
zero errors and one new S3358 formatting finding. Corrected Core compiles with
196 existing warnings and zero errors/new findings. Test compilation then times
out at normal 4 GiB admission while the separate BMT build runs. Reuse completed
Core via `resume-granny2-rotation-contribution.ps1`, then execute the prepared
702-rotation comparison without diagnostic sign alignment.

`LcpNativeLocalMatrix01` captures 1,524 separate composite/world matrix pairs
and all 42 original rest frames, with guards, input hashes and FPU state retained.
Flags3 actual world output uses SSE; full-scale and translation-only world paths
use x87. The two matrix helpers differ in 499 pairs, including signed zeros.
The retained nonidentity-parent recipe is static-only. Numeric source curves,
flag/CPU-specific matrix/world composition, looping, typed controller and AWE/
writer adoption remain open. The numeric native helper is prepared, not executed.

See the [receipt](validation/lcp-native-runtime-20261001.json) and
[22-callable review](complexity/granny2-rotation-contribution.json).
