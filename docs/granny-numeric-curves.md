# Granny numeric curves and transform integration

Shared numeric implementation `7d587f53` / `794270b2`, pose/Blender integration
`8188cd68`, GLB `da7a67aa`, common interval evidence `c0f06c0c`, and compatibility
bridge `e3136128` / analyzer correction `eb567b6d` are committed. AWE integration
`3561498`, export repair `f553f8a`, and test import `c0c54e8` pass the 75 affected
cases. AWE `06fcda8` adopts exact Shared pin `eb567b6d` and passes locked
Windows compilation with Full analysis. These changes continue the existing AWE
animation and portrait work within milestones 3-5 and TB1-TB6. Application
migration remains incomplete.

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

## Remaining implementation and acceptance

- Integrate the qualified knot and quaternion arithmetic into existing typed
  matrix tracks, pose construction and mixing without losing nonunit amplitude.
- Complete quaternion/SRT source retention through the scene and both writers without
  substituting unit quaternion projection for the engine's complete composition.
  GLB and Blender remain independent outputs with retained clips and reported loss.
- Qualify other revisions, repeated nonzero-degree position knots and the existing
  self-contained compatibility policy. Keep them separate from verified external
  type-one position handling; no arbitrary terminal interval or fixed-rate bake.
- Verify native matrices and rendered actor/portrait output against the qualified
  source; repeated knots, other runtime revisions and unmeasured paths remain gaps.

## Focused managed checks

Receipts are under Shared `TestOutput/archive-waveform-20260914`.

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
