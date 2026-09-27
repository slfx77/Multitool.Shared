# Animation clock lowering (GLB)

**Integration status (September 26, 2026): focused precision and playback checks pass at `b288b59`.**

Release Media compilation passes with 101 existing warnings and zero errors; all **444 Models cases pass**, no skips.
Receipts: `ClockCurveRepairBuild05` and `ClockCurveRepairTests03` under
`TestOutput/archive-waveform-20260914/`. This includes original dense serialized-playback comparisons, terminal holds,
unused-range and descending-wrap precision, exact STEP transitions, analytic value/prior-conversion bounds and budget
refusals. The default 4 GiB gate, isolated compiler and one node were retained. AWE adopts this commit in `c7d96b7`;
its consumer checks are separate. Bethesda's pin is unchanged. Matrix clocks and remaining application fidelity gates
below are still outstanding.

Canonical Shared now combines the imported intermediate-rounding repair with curve-sensitive admission and exact
STEP transitions. The implementation described below is committed at the verified source; historical measurements
remain tied to their named commits.

**Historical integration evidence:**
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

**Source precision (Bethesda repair imported from `90fad2e` at `e842d08`, extended in canonical Shared):** affine
composition alone does not retain the Float32 rounding between nested `SceneAnimationClock.Map` calls. For clip Clamp
`(1, 16777216, 16777216, 16777220)`, track Clamp `(1, -16777216, 0, 4)` and a linear `x=t` source curve over `[0,4]`,
Core produces x=0 at t=0.5 and x=2 at t=1.5, while `88303fa` produced 0.5 and 1.5 (`ModelGltfClockPrecisionTests`,
`74dbe96`). The repair lowers such spans as held steps (see Pieces). These precision, terminal and focused writer checks now pass at the checkpoint above; consumer and release
acceptance remain separate.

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
which are continuous. A zero-length interval or zero frequency holds.

Composition does not always keep that form: Core rounds each clock result to Float32, including the value between
nested clocks. An affine span therefore needs an independent **channel-value** certificate. The absolute source-time
perturbation includes arithmetic and rounding in both clocks. It is evaluated over the reached source interval,
expanded by that perturbation, rather than being compared with an unused declared clock range.

`ModelGltfClockCurveBounds` bounds scalar/vector speed from analytic Bezier derivative hulls. Quaternion speed
also accounts for normalization conditioning. An inconclusive quaternion norm enclosure cannot authorize an affine
approximation. `ModelGltfClockPrecision` applies these channel budgets:

| Channel | Aggregate allowance |
| --- | --- |
| Translation | 0.0005 output meters, after the same source-unit/output-scale factor used by writer admission |
| Rotation | 0.1 degree of normalized local rotation |
| Scale and morph | 1e-6 component error divided by `max(1, reached analytic Bezier-control magnitude)` |

Translation converts the maximum component certificate to a conservative Euclidean bound. A B-spline or Gamebryo
conversion's observed certificate is added in the same domain before admission; it is not given a second full budget.
The existing conversion analysis supplies that certificate through a private key budget, without charging the
document twice. B-spline scale keeps its source-control normalization; its clock contribution conservatively uses
the absolute component error (the source-control denominator is at least one).

Hermite/TBC tangent conversion now has an analytic prior-error certificate. The Bezier difference hull
bounds restored derivative-times-interval error against each original normalized tangent. Translation applies the
output-unit and vector factor; scale and morph use conservative normalization denominator one. Quaternion channels
also require a positive norm bound along the source-to-converted raw curve. Certified prior error consumes the same
channel allowance; a prior bound already over the limit refuses before exact-held fallback. Inconclusive quaternion
conditioning still requires zero additional clock error and can exhaust the bounded key budget.

When an affine certificate does not fit, the map subdivides. Small spans become exact held runs, and large
intermediate-origin cancellation takes the exact-run path directly. Actual pre-modulo cycle identity separates
Loop wraps before bisection; equal rounded endpoint values cannot hide an intervening cycle. Source STEP channels
use an independent exact source-key-index search, so discontinuities are not admitted using a continuous derivative
bound. Mutable source data is never changed.

A span requiring too many pieces, held keys or subdivision visits refuses as `animation.clock-budget-exceeded`.
Cancellation applies during partitioning, curve bounds, tangent checks and emission. The map-only enumeration API
without a callback remains available for inspection tests; production lowering always provides the channel policy.

## Keys

For each piece, `ModelGltfClockLowering` emits a key at its start, the authored keys strictly inside its source
range at their mapped output times, and, for LINEAR and CUBICSPLINE, a key at its end:

- Values inserted at boundaries are the channel's own curve at that instant, evaluated as a glTF sampler plays it
  (`ModelGltfLoweredCurve`: lerp, shortest-path slerp, per-second Hermite, STEP holds). So the output traces the
  admitted affine curve. Values are rounded once to Float32; the clock certificate is not a separate certificate
  for key-value storage or every downstream conversion.
- CUBICSPLINE tangents are the slope times the source derivative. Where time runs backwards, a key's incoming and
  outgoing tangents swap. A CUBICSPLINE rotation that would need a non-unit inserted key refuses.
- STEP runs begin at the first representable output instant selecting a new source key, including backward clocks
  and rounded transitions. Values at those instants match the source clock and key-selection rules.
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

The window rule below lives in Core as `SceneClockConversion.PlaybackWindow` (cut-1b writer gaps, unbuilt); GLB's
`ModelGltfClockLowering.Window` delegates to it, and the Blender writer uses the same window for a clocked clip that
declares no duration. The refusal text for an unrepresentable window is `SceneClockConversion.UnrepresentableWindowMessage`.
Matrix tracks also contribute to the Core window, which GLB never uses because it refuses matrix clips first.

- With a clip clock, the window is one clip period: the time a Clamp clock takes to reach its far endpoint (zero if it
  starts there), one interval for Loop, out and back for Reverse, and zero for a hold. Track clocks inside repeat with
  it.
- Without one, keyed tracks contribute their clock's extent or, when unclocked, their last key time. The window is
  the smallest multiple, up to 64, of the longest repeating period that covers every extent and that each repeating
  period divides to within one part in a million. Repeating tracks are unrolled across it. Otherwise the window is
  the longest extent, and the cycle row says the periods are incommensurate.
- glTF has no repeat setting. A Clamp-only clip holds after the window exactly as the source does. A repeating clip
  (any Loop or Reverse) is represented over `[0, window]` under the independent placement and value bounds;
  its repetition is Metadata.

## Fidelity rows

| Feature | Outcome | Reason code | Notes |
| --- | --- | --- | --- |
| `animation/clock`, `animation/transform-tracks/N/clock`, `animation/morph-tracks/N/clock` | Exact | `animation.clock-identity` | keys bit-identical to the channel's lowered keys and zero additional clock-value error |
| same | Converted | `animation.clock-retimed` | representation change; bounds only output key placement, `ulp` of the emitted time, maximum 2 |
| `animation/transform-tracks/N/clock/value`, `animation/morph-tracks/N/clock/value` | Exact or Approximated | `animation.clock-value-bounded` | explicit channel-value certificate, including observed prior conversion error; Approximated when the aggregate is nonzero |
| same | Metadata | `animation.clock-metadata` | a clip with no playing channel, or a NotDriven or Constant track |
| `animation/cycle` | Metadata | `animation.cycle-metadata` | repeating clip; states the window and whether periods divide it |
| `animation/clock` | Degraded | `animation.clock-duration-unsupported` | a clocked, playing clip that also declares a duration |
| clock features | Degraded | `animation.clock-budget-exceeded` | the window needs more keys than the derived-key budget, held steps for a rounded clip-clock output included |
| clock features | Degraded | `animation.clock-unrepresentable` | a non-finite window, or keys that cannot be kept apart in Float32 |
| `animation/matrix-tracks/N/clock` | Degraded | `animation.clock-unsupported` | unchanged |

Extra keys are charged to the document's derived-key budget during planning, before any output is allocated.
The two output-time ULP limit is checked independently during emission. A Converted placement row does not claim
that channel values are exact: the accompanying per-channel value rows explicitly record approximation in their own
units, without mixing meters, degrees and component ratios in a clip-wide number.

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

`ModelGltfClockPrecisionTests` covers the rounded clip-clock output:
- the foundation's two instants (`74dbe96`), which fail on `88303fa`;
- every quarter-second instant and its Float32 neighbors, against `T(C(tau))`, with Clamp and Loop track clocks;
- a control in which ordinary origins must stay affine (a rule firing there would need millions of steps and be
  refused);
- the budget refusal.

Current precision additions include analytic curve-bound tests, source STEP transition and narrow/high-slope
regressions, plus `ModelGltfClockPolicyTests` for explicit approximation rows, output-unit factors, shared prior
conversion allowances, exact versus inexact source tangents, and finely keyed rotation conditioning. These cases
executed in the 444-case checkpoint above; no test expectations from the original playback suite were relaxed.
