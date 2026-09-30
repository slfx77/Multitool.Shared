# Granny numeric curves and remaining RT integration

Shared implementation `7d587f53`, analyzer cleanup `794270b2`;
AWE degree retention `09ca3ef`, unchanged
Shared consumer pin `3fb93288`. These changes continue the existing AWE animation
and portrait work within milestones 3-5 and TB1-TB6. They do not complete that
application's migration.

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
- AWE retains original position and orientation degree words independently of
  control counts, including unsupported degrees and raw quaternion signs and
  magnitudes. This changes inspection data, not playback policy.
- AWE's existing selected external-animation and registered idle/portrait paths
  are documented accurately. They already join authored names and parent
  relationships; a new retargeting framework is unnecessary.

The new numeric helper is not connected to `SceneTransformTrack` or either
writer. No consumer is advanced to it as an engine-faithful RT implementation.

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
   quaternion, and the native rotation matrix uses that amplitude directly.
   At degree-two time .25, the norm is .99717434; exact unit projection changes
   a matrix component by .00524659. A raw sign/magnitude discriminator produces
   a norm near 351 and a much larger matrix difference.
5. Two iterations of `q *= (3 - dot(q,q)) / 2` fit measured samples. Exact native
   operation order and intermediate precision are not yet qualified. Measured
   errors are finite observations, not universal approximation bounds. Raw
   sign/magnitude behavior is separately measured only for degree two.

Follow-up static inspection identifies one approximate-normalization step in SRT
composition and another in local-to-world construction, with different summation
and float-storage order. The curve's indirect target and effective x87 precision
are unresolved. Therefore the measured two-step fit must not become an
unconditional curve rule. `rt-normalization-static.md` records exact addresses,
call paths and these limits for the identified private runtime.

The proposed unit-normalized transform hookup was withdrawn before compilation
or consumer adoption. Its small draft patch remains in ignored local evidence.
Silently normalizing those quaternions would change actual native transforms.

## Remaining implementation and acceptance

- Define explicit revision-qualified knot and quaternion arithmetic policies,
  preserving nonunit matrix amplitude through pose construction and mixing.
- Retain source curves and identity through composition, clocks, dump/readback,
  both exporters and application adapters. GLB and Blender remain independent
  outputs, with retained clips and bounded, reported losses.
- Integrate AWE position/rotation preparation after those paths exist. Keep
  absolute external controls and existing self-animation policy distinct.
- Verify native matrices and rendered actor/portrait output against the qualified
  source; repeated knots, other runtime revisions and unmeasured paths remain gaps.

## Focused managed checks

Receipts are under Shared `TestOutput/archive-waveform-20260914`.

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
they do not turn the standalone numeric helpers into completed RT adoption.
