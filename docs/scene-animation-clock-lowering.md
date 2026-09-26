# Animation clock lowering (GLB)

**Integration status (September 25, 2026): provisional, consumer adoption held.**
Bethesda's `51ef128` is merged in canonical Shared at `88303fa`. Integration review
found an incorrect permanent hold when an inner Loop wraps at the end of an outer
Clamp, and a quadratic hold-trimming path. `5280d37` repairs those paths and adds
four terminal-pose and eight key-list cases. At `77e583a`, Release compilation passes
(101 warnings, zero errors, none in the changed clock files). The scoped Models run
passes 392 of 394 cases: all twelve repair cases pass; only the two precision cases
below fail, at their expected source/export differences. Receipts:
`ClockIntegrationMediaBuild02` and `ClockIntegrationMediaTests01` under
`TestOutput/archive-waveform-20260914/`. Default 4 GiB admission and isolated
compilation were retained. The earlier admission timeout remains historical evidence.

**Unresolved source precision:** affine composition does not retain the Float32
rounding between nested `SceneAnimationClock.Map` calls. For clip Clamp
`(1, 16777216, 16777216, 16777220)`, track Clamp `(1, -16777216, 0, 4)` and a linear
`x=t` source curve over `[0,4]`, Core produces x=0 at t=0.5 and x=2 at t=1.5;
the delivered lowering produces 0.5 and 1.5. Identical emitted keys can incorrectly
receive Exact rows. `ModelGltfClockPrecisionTests` at `74dbe96` records the required
behavior; its two cases are expected to expose this unresolved defect, not passing
evidence. The output-key-time bound alone does not cover it. Bethesda retains the
SA1 precision repair; all affected files are released. This feature is not accepted
until the precision behavior, terminal repair and focused writer checks pass.

The GLB model writer lowers `SceneAnimationClock` on clips and on transform and morph tracks into standard glTF
keys. This addresses Bethesda cut-1b **SA1** under the ownership recorded in [INTER-SESSION.md](../INTER-SESSION.md).
The engine semantics that readers map onto `SceneAnimationClock` are the verified **RE-22** rules in Bethesda's
`docs/formats/nif-animation-engine-behavior-20260925.md`; this stage only concerns how a writer represents a clock
that glTF lacks. Core contracts are unchanged.

## What is lowered

A track is sampled at `T(C(tau))`: the clip clock `C` first, then the track clock `T`, an absent clock being the
identity. That is the composition `ScenePoseEvaluator` uses, so the source sampler is the oracle. `tau` is output
time and is never negative.

The stage runs after each channel's own lowering (Hermite and TBC derivative conversion, bounded B-spline and
Gamebryo rotation conversion, Constant STEP keys). It therefore only retimes LINEAR, STEP and CUBICSPLINE keys.
Channel stages receive a clock-free view of the track, in its own signed source time; the clock stage makes the
result nonnegative. Document validation already confines signed key times to clocked tracks. A clock-free B-spline
with a negative start is still refused as `animation.bspline-unrepresentable`.

Matrix-track clocks keep refusing (`animation.clock-unsupported`), and the direct `SceneGltfBuilder` path still
refuses every declared clock, because it has no admission report.

## Pieces

Before its final Float32 rounding, `SceneAnimationClock.Map` is piecewise affine in its input: slope `+f` inside a Clamp interval and zero outside it;
slope `+f` between Loop wraps, where the position jumps back; slope `+f` and `-f` alternating at Reverse turnarounds,
which are continuous. A zero-length interval or zero frequency holds. Unrounded composition keeps that form;
the intermediate rounding of the actual source composition still requires the precision repair noted above.
`ModelGltfClockMap` enumerates the pieces over the output window in closed form, so a long window is not stepped
through, and a boundary reached by a piece carries the clock's exact start or stop. Its tests compare every piece
with `SceneAnimationClock.Map` directly, for all cycles, signed and zero frequencies, phases and zero-length
intervals, and for composed clocks.

## Keys

For each piece, `ModelGltfClockLowering` emits a key at its start, the authored keys strictly inside its source
range at their mapped output times, and, for LINEAR and CUBICSPLINE, a key at its end:

- Values inserted at boundaries are the channel's own curve at that instant, evaluated as a glTF sampler plays it
  (`ModelGltfLoweredCurve`: lerp, shortest-path slerp, per-second Hermite, STEP holds). So the output traces the
  same curve. Values are rounded once to Float32.
- CUBICSPLINE tangents are the slope times the source derivative. Where time runs backwards, a key's incoming and
  outgoing tangents swap. A CUBICSPLINE rotation that would need a non-unit inserted key refuses.
- STEP values are one-sided in the direction time runs: played backwards, the value after an authored key's instant
  is the key before it. Only those single instants differ from the source.
- Adjacent pieces that meet with equal values share one key (incoming tangent from the earlier piece, outgoing from
  the later). Different values at one Float32 time, such as a Loop wrap, keep both keys: the earlier moves one Float32
  step back, because glTF key times must increase strictly. If that step is taken too, the channel refuses rather
  than drop a value, which would reshape a whole segment, not just shift a time.
- The final value is evaluated through the actual nested clocks at the emitted
  output endpoint, independently of the last piece's one-sided limit. An inner
  Loop can wrap exactly when an outer Clamp starts holding. The preceding limit
  remains separated by the same Float32 key rule when needed.
- A clip that does not repeat drops leading and trailing keys that only repeat a hold, which a glTF sampler holds
  anyway. A repeating clip keeps keys at 0 and at the window end, so its output duration is the window.

## Window and cycle

- With a clip clock, the window is one clip period: the time a Clamp clock takes to reach its far endpoint (zero if it
  starts there), one interval for Loop, out and back for Reverse, and zero for a hold. Track clocks inside repeat with
  it.
- Without one, keyed tracks contribute their clock's extent or, when unclocked, their last key time. The window is
  the smallest multiple, up to 64, of the longest repeating period that covers every extent and that each repeating
  period divides to within one part in a million. Repeating tracks are unrolled across it. Otherwise the window is
  the longest extent, and the cycle row says the periods are incommensurate.
- glTF has no repeat setting. A Clamp-only clip holds after the window exactly as the source does. A repeating clip
  (any Loop or Reverse) is exact over `[0, window]`, and its repetition is Metadata.

## Fidelity rows

| Feature | Outcome | Reason code | Notes |
| --- | --- | --- | --- |
| `animation/clock`, `animation/transform-tracks/N/clock`, `animation/morph-tracks/N/clock` | Exact | `animation.clock-identity` | keys bit-identical to the channel's lowered keys |
| same | Converted | `animation.clock-retimed` | bound: output key time, `ulp` of the emitted time, maximum 2 |
| same | Metadata | `animation.clock-metadata` | a clip with no playing channel, or a NotDriven or Constant track |
| `animation/cycle` | Metadata | `animation.cycle-metadata` | repeating clip; states the window and whether periods divide it |
| `animation/clock` | Degraded | `animation.clock-duration-unsupported` | a clocked, playing clip that also declares a duration |
| clock features | Degraded | `animation.clock-budget-exceeded` | the window needs more keys than the derived-key budget |
| clock features | Degraded | `animation.clock-unrepresentable` | a non-finite window, or keys that cannot be kept apart in Float32 |
| `animation/matrix-tracks/N/clock` | Degraded | `animation.clock-unsupported` | unchanged |

Extra keys are charged to the document's derived-key budget during planning, before any output is allocated.

## Metadata

`multitoolAnimationMetadata` clip rows gain `clock` (frequency, phaseSeconds, startSeconds, stopSeconds, cycle,
unmodified) and `outputWindowSeconds` for a playing clip with a clock. Transform and morph track rows gain `clock`.
Event times stay in source clip time; the clip clock maps them.

## Verification

`ModelGltfClockLoweringTests` writes GLB files and reads them back with SharpGLTF's own curve samplers, comparing
them with `ScenePoseEvaluator` at dense output times for LINEAR translation, slerp rotation, STEP scale, CUBICSPLINE
and Hermite translation, Gamebryo rotation and morph weights, under Clamp, Loop and Reverse clip clocks (including
negative, fast and zero frequencies, phases, cut and zero-length intervals and signed key times), per-track clocks
(commensurate and incommensurate) and composed clocks. Samples beside a source discontinuity are skipped, because an
emitted key may round to either side there; the ulp bound covers that. Three wrong lowerings (phase dropped,
Reverse played as Loop, track clock ignored) must fail the same comparison. Duration, budget, collapse and signed
B-spline cases check the refusals.
