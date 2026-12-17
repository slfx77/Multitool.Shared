# Animation clock lowering (GLB)

**Current Part B integration (September 27, 2026): in progress.** Prepared source
from the paused Bethesda worktree is preserved at `4654fd5`. Foundation is retaining
the original public `RetimeKeys` and `RetimeSegments` tuple shapes; new
`RetimeKeysWithEvidence` and `RetimeSegmentsWithEvidence` APIs carry the time-tier
evidence used by both writers. A tier-enabled nonconstant curve must retain exact
held steps above 2^-11 seconds even when its small value change fits the ordinary
channel allowance. Constant output and exact clocks remain eligible for exact
compact output. Fresh compiled acceptance is pending; earlier evidence below keeps
its original source and scope.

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

### Exact clocks (gate 1b, `SceneClockExactness`)

A clock's source-time perturbation used to include one full Float32 spacing of the reached source magnitude for every
Loop, and half a spacing for Reverse and most Clamp clocks. Only a Clamp clock with phase 0 and a power-of-two
frequency of at least 1 was charged nothing. That spacing depends on the source magnitude, not on the span width, and
the curve bound uses each touched segment's whole derivative hull. Subdivision therefore never shrinks the product:
any segment faster than about 1e-6 / spacing per second was expanded into one held step per Float32 instant, and 13
Blender packages and one GLB (citadelflag01) of the gate-1b sample set refused on `RoundingBudgetMessage`. Every clock
involved was exact: a unit-frequency Loop from 0 maps every Float32 input to exactly `t - k*L`.

`SceneClockExactness.IsExact(clock, first, last)` proves, on the Float32 inputs a span actually reaches, that
`SceneAnimationClock.Map` returns its real affine value `s*f*t + c0`:

- **Region.** Every input lies in one Loop cell k, one Reverse half-cycle or the closed Clamp interval. The constants
  use Map's own binary64 length `L = (double)b - a`: `c0 = p - k*L` for Loop; `p - 2*k*L` on a rising Reverse half;
  `b + a + (2*k + 1)*L - p` with `s = -1` on a falling half, which does not assume `b - a` is exact; `p` for Clamp.
  The result must also stay inside `[a, b)` (Loop) or `[a, b]`, so the stop guard, the start guard and the final clamp
  cannot move it.
- **Arithmetic.** The Float32 product `f*t` and the binary64 remainder are always exact. Every remaining binary64
  addition (`+ p`, `- a`, the correction of a negative remainder, `offset - L`) and the final Float32 conversion is
  exact when its exact operand is representable. For each Float32 input binade the proof takes each intermediate's
  lattice (a power of two dividing every value it takes, because t is a multiple of the binade's spacing) and its
  largest magnitude (at the binade's end instants, because each intermediate is affine). It then requires at most
  53 significant bits in binary64, and a multiple of the Float32 spacing at the largest magnitude for the result. The
  result's lattice comes from its closed form, which keeps cancellations such as `a + (t - a) = t`.
- **Exact arithmetic.** Every quantity is an integer multiple of 2^-350, so the proof runs on `BigInteger` values with no
  rounding. A Loop or Clamp with frequency 1, phase 0 and start 0 on nonnegative inputs takes a constant-time path:
  there `t - k*b` lies in `[0, b)` and below t, so its Float32 spacing divides both the spacing of t and the lowest
  bit of b. The phase, interval, binary64 length and frequency bit do not depend on the range, so `SceneClockMap`
  scales them once per enumeration (`SceneClockExactness.Basis`, one `SceneClockExactnessBasis` per clock) rather
  than once per proof.
- **Sufficient, never necessary.** False means only that exactness is not proven; the conservative bound then applies
  as before.

It certifies, among others, dlc05's Loop `[-46.67, 286.67)` in cell 0 from t = 2^-24 and in cell 1 up to a result
of 64. It refuses:
- the same clock on any range reaching below t = 2^-24, the binade boundary where `t + 46.67` stops being exact for
  every instant (Map rounds half the instants of `[2^-25, 2^-24)` and nearly all below);
- the same clock from a result of 64 on, where the result really rounds;
- dynamite's `Loop(1, 0, -1/30, 0)` over `[0, 2^-6)`, where most instants round, by up to about 1.9e-9 s;
- `Loop [0.1, 8.2)` in cell 1, phase 0.1 and frequency 0.7.

`SceneClockMap.TryTimeError` asks for the proof on the clip's reached inputs (the span's first and last Float32 output
instants, never the piece's declared end, which is the next cell's start) and on the track's reached inputs (the hull
of the clip's Float32 outputs at those instants, used only where the clip is monotone: Clamp, a Loop inside its
checked cell, or a proven Reverse half). An unproven Reverse clip gives the track no proof, because the span could
hold a turn that the hull of its end outputs does not cover. A proven clock's `RoundingError` is 0. When every clock
that contributes a bound is proven, the endpoint checks then compare the proven map with the binary64 piece line
exactly. Where a piece line misses the map by its own binary64 residual, such as a wrap at `k/3` s, the proven clock
is retried with its binary64 arithmetic slack alone (8 binary64 ULPs of the raw magnitude, about 1.4e-14 s at 9 s),
which is sound because both the map and the line are affine on the span. An unproven clip with a nonzero bound makes
the endpoint checks carry its propagated tolerance, so they cannot isolate the track line's own residual; a proven
track under such a clip keeps its binary64 slack from the first attempt instead of 0. The conservative Float32 bound
is tried last, so the proof never refuses a span that the conservative bound admits. That last attempt is defensive:
no span has been built that needs it. In the review search (about 550,000 randomized and targeted spans with a proven
clock, about 73,000 of them admitted at the slack), none did. On the 27,157 spans where every present clock was proven
and the slack was admitted, the largest endpoint residual was 0.19 of the slack. The reported zero excludes the piece
line's own binary64 evaluation residual of a few binary64 ULPs; the separate two-ULP key-placement row covers it.

Both writers inherit the rule through the Core kernel (`ModelGltfClockMap` forwards to `SceneClockMap`), with no writer
change. For an exact clock the clock adds exactly zero value error, so the per-channel `clock/value` row (GLB) and
`clock-retiming` row (Blender) report only the prior conversion certificate: Exact or Converted when that is zero, and
Approximated with the prior alone otherwise. The key-placement row is unchanged: a Loop window's end still maps to the
wrapped value, which is source semantics.

Clocks that are really inexact on their reached inputs, such as a Loop with a nonzero phase or a Loop whose output
magnitude exceeds its input near t = 0, keep the conservative bound; the imperceptible time tier below covers them.

### Imperceptible time tier (gate 1b clock Part B, owner ruling 2026-09-27)

**The ruling.** "The reported jitter feels more like a technical limitation that we don't need to reproduce. If it's
imperceptible due to how quickly it occurs, then we don't need to do much. If it is perceptible, then we need to
minimize it." An inexact clock makes the engine evaluate its source time as a Float32 staircase around the ideal
affine time. Reproducing each step exactly needs one held step per Float32 value (millions for an ordinary 9 s Loop
with a phase), which either exceeded the key budget and refused, or wrote held runs one output Float32 step wide that
no player can resolve. The decision taken from the ruling:

- **tau = 2^-11 s (0.49 ms, about 3% of a 60 Hz frame)**, `SceneClockPrecision.ImperceptibleTimeSeconds`, the same in
  both writers. It is chosen from the visual criterion the review asked for, not from a Float32 spacing: a displayed pose
  moves by at most 3% of the motion between two 60 Hz frames. The largest time error charged to any inexact clock of
  the 65,764-file corpus is 2^-17 s, a factor of 64 below it, and 2^-11 s is the Float32 spacing only from 4096 s of
  source time on, where no corpus clock reaches.
- **An inexact span whose certified time error is at most tau is drawn as a smooth affine retime, with no held steps,
  even where its exact held steps would fit the budget.** This overrides the design's "exact first" GLB policy: the
  tier applies in both writers whenever the error is within tau.
- **A span whose time error exceeds tau keeps exact held steps, or refuses, as before.** A perceptible staircase, such
  as the 2 s steps of `Clamp(1, 2^24, ...)`, is therefore still reproduced step by step.

**Mechanism (Core).** A writer adds the tier to its channel policy with `SceneClockPrecision.WithVisualTime(seconds)`;
without it, nothing changes. `SceneClockConversion.RetimeKeys` / `RetimeSegments` then admit an affine candidate span:

1. within the channel allowance, exactly as before (these spans are unchanged and report no time approximation);
2. otherwise through the tier, when its certified source-time error is at most tau, the policy is not exact-only and
   the bound at tau is finite, and either
   - no narrower span can tighten the bound: its time-perturbed source range holds no interior source key (so every
     narrower span has the same derivative hull; the holds before the first and after the last key move at zero speed),
     both source ends have one Float32 spacing and sign (so the clock's rounding term cannot shrink), and the channel is
     not angular (whose normalization hull can tighten); or
   - bisection has stopped being useful: the held-step floor (at most 64 output instants or clip values, or no
     representable midpoint), or a span whose composed Float32 source values number at most 64. There
     `SceneClockMap.Enumerate` consults its new `admitAtFloor` callback before emitting exact held steps or bisecting. The
     source-value condition matters for a track clock near output zero: its span crosses billions of Float32 output
     instants that all round to a few source values, and bisecting by output instants there made the port's first
     version emit about 480,000 identical tier spans and refuse on the piece budget (dlc05mzextquart01panel, block 42);
     with it the channel takes 49 pieces;
3. otherwise the existing bisection and held steps.

The order follows the design review's correction: consulting the tier before bisection would replace channels that
bisection certifies within the allowance by a coarser approximation (citadelflag01 target 1 under a phase 0.1 Loop:
9.7e-7 in 4 spans, against 2.5e-6 as one tier span). With the order above that channel is unchanged. The stopping rule
is not a soundness condition: each admitted span's bound is computed for that span. Over the corpus population below
it produces a tier span exactly where the Part A code produced held steps or refused, and leaves every channel that
Part A certified within the allowance unchanged.

The result carries a `SceneClockTimeTier`: the time bound, the largest certified time error over the tier spans (the
time error), the largest channel error those spans induce (derivative hull times that span's time error, the value
error), the same spans' error at tau (the value bound, never below the value error) and the span count.
`ValueError` keeps meaning the spans admitted within the allowance.

**Reporting.** Both writers draw the same pieces (GLB planning and emission call one method; Blender uses the Core
kernel directly) and report every loss with its bound:

- a time row, Approximated, bound tau in seconds, observed the time error: GLB `animation/<domain>/<n>/clock/time`
  (`animation.clock-time-approximated`), Blender `animation/<domain>/<n>/<component>/clock-retiming/time`
  (`animation-clock-time`);
- the value row (GLB `.../clock/value`, Blender `.../clock-retiming`) turns Approximated with the tier's value error
  joining the observed error and its value bound raising the declared bound, so the row stays within its limit;
- GLB material pointers carry the tier spans' error through the same affine source-factor projection and packing and
  report it on the `animation.material-pointer` row (observed and declared bound widened likewise), while the shared
  0.0000005 curve/clock/affine allowance and the 1e-6 aggregate still bind every span the allowance admitted;
- a Blender matrix channel adds its native tangent-conversion error to the tier's value error and bound as well.

The value bound is the derivative hull times tau. It is not capped by the channel's value range, so a very narrow,
fast feature reports a large declared bound (the 1e7-per-second spike of `NarrowFeatureUsesCurveSensitivePrecision`
declares about 4.9e3 at tau while its observed error is 0.30).

**Key demand.** Before emitting, `RetimeCore` refuses a channel whose keys could exceed the budget. It used to charge
every affine piece every authored key plus two, which grows with pieces times keys. The tier splits a densely keyed
channel into many narrow pieces (at least one per key interval it touches), and on
`dlcpittarcwelderanimobject.nif` block 49 that estimate reached 429,287 against the 65,536-key GLB property cap. The
check now charges each piece exactly what `Emit` pushes for it: its two end keys and the authored keys strictly inside
its source range (a colliding key is replaced, never added to), plus the final key; held pieces still count two. It is
still an upper bound on the emitted keys, so it still bounds emission work and storage.

**Corpus effect** (read-only Python port of this change over the census population, `clock-partb/validation/`):
- The population is the census's: 782 inexact free-running Loop clocks on lowered controllers (every clip clock and
  every Reverse clock in the 65,764-file corpus is exact under Part A), 1,048 continuous channel/writer pairs.
- Control: the port at tau = 0 with the previous key-demand estimate reproduces the census's Part A verdict on 1,048 of
  1,048 pairs. The exact key demand alone, still at tau = 0, changes no verdict.
- Blender: the tier is used on 64 pairs, exactly the 31 whose held steps fitted and the 33 refused (27 files); none
  refuses and no held step remains. The 565 pairs Part A admitted within the allowance keep the same pieces and no
  tier span.
- GLB: the tier is used on 135 pairs, exactly the 43 held and the 92 refused (49 files); none refuses and no held step
  remains. The 284 pairs within the allowance are unchanged.
- Largest certified time error 1.91e-6 s (2^-19, 256 times below tau). Largest induced value error 1.1e-5 ratio in
  Blender (`dlcpittarcwelderanimobject.nif`) and 1.53e-4 component in GLB (the texture offset of `tlpodmale01.nif`);
  largest value bound at tau 0.011 and 0.078. At most 1,706 and 2,904 pieces per channel; the exact key demand reaches
  at most 9.9% of a channel's cap.
- Not replayed: GLB Euler tracks (118, all within the allowance by the census's sound bound with a 150-fold margin) and
  quaternion channels (none in the population).

**Not changed.** STEP channels (exact source-key transitions), exact clocks (Part A), the Part A proof ladder, the
visit and piece budgets, the map-only enumeration API and every policy without a tier, except that the key-demand check
above is exact for every policy.

When an affine certificate does not fit, the map subdivides. Small spans become exact held runs, unless a writer's
imperceptible time tier admits their certified affine span, and large intermediate-origin cancellation takes the
exact-run path directly. Actual pre-modulo cycle identity separates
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
| `animation/transform-tracks/N/clock/value`, `animation/morph-tracks/N/clock/value` | Exact or Approximated | `animation.clock-value-bounded` | explicit channel-value certificate, including observed prior conversion error; Approximated when the aggregate is nonzero. With imperceptible-tier spans the observed error includes their induced value error and the declared bound is at least their value at tau |
| `animation/<domain>/N/clock/time` | Approximated | `animation.clock-time-approximated` | only when the imperceptible time tier admitted a span: the engine's Float32 clock versus the exported affine time, `seconds`, maximum 2^-11, observed the largest certified time error |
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

`SceneClockExactnessTests` (Core) checks the exactness certificate against an independent oracle that evaluates
Map's formula in scaled integer arithmetic without rounding:
- the required refusals (dynamite over `[0, 2^-6)`, dlc05 x-cell 1 over `[397.33, 400)`, `Loop [0.1, 8.2)` cell 1,
  phase 0.1, frequency 0.7, plus Clamp phase 0.25 over `[4, 8)` and dlc05 cell 0 from t = 0 and from t = 2^-25), each
  of which must also show at least one real mismatch;
- `Loop(1, 0, 0, L)` cells 0 to 3, 7 and 100 for the gate's Loop lengths, by the constant-time path and the lattice
  proof alone;
- certified general ranges (nonzero starts and phases, frequency 2, Reverse rising and falling halves, signed and
  subnormal inputs), the tight dlc05 boundaries (certified from t = 2^-24, refused one instant past a result of 64),
  and a seeded random sweep in which no certified range may mismatch;
- a mutation control in which an always-exact certificate fails the same soundness check;
- Enumerate-level cases:
  - identity Loop cycles admitted at zero error against the reached instants;
  - a frequency-3 track Loop whose rounded wrap times force the binary64-slack retry, with every admitted bound
    covering the sampled deviation;
  - a `Clamp(4, 0, 1, 12)` clip feeding `Loop(1, 0, 1, 3)`, admitted at zero error only because the track is proven on
    the clip's outputs (the raw output instants lie in the track's cell -1, where it is inexact);
  - what a proven `Loop(1, 0, 0, 8)` track is charged under an unproven phase-0.1 clip: its binary64 slack (at least
    four binary64 ULPs of 8, at most 1e-12 s) under a Clamp clip, and its full Float32 spacing under a Reverse clip,
    which gives it no proof.

  Phase and frequency controls still refuse.

`SceneClockTimeTierTests` (Core) checks the imperceptible time tier; every expected verdict was first predicted with the
read-only Python port of the change:
- `WithVisualTime` keeps every value field, validates the time and leaves the source policy without a tier;
- citadelflag01's target 4 under `Loop(1, 0.1, 0, 9)` refuses without a tier and with a zero tier (the control), and
  with 2^-11 s is drawn as affine spans whose time error is one Float32 spacing of [4, 8) s and whose value error is
  at most the hull times it; a dense comparison against the source at the engine's clock stays within the reported
  bound plus key placement and storage, and the same comparison fails by a factor over 1000 for the clock with its
  phase dropped;
- citadelflag01's target 1 under the same clock, which bisection certifies within the allowance, has the same keys
  with and without the tier and no tier span;
- a 1000-per-second ramp whose held steps fit the budget (about 13,700) becomes one affine span, and a zero tier
  reproduces the held steps bit for bit;
- an exact-only policy keeps its held steps;
- the `74dbe96` staircase keeps its exact held steps under the tier; a 4 s tier, the control, would smooth it away;
- at the Enumerate level the floor callback replaces exactly the held steps (a refusing callback, the control, gives
  the same held steps as none).

`SceneClockConversionTests.KeyBudgetChargesTheKeysEachPieceCarries` pins the exact key demand: 200 keys under an exact
Loop over 1.5 s need 302 keys, which a 302-key budget admits and a 301-key budget (the control) refuses; the previous
estimate, 405, refused both.

`ModelGltfClockPolicyTests.ImperceptibleClockTimeIsReportedWithItsInducedValue` checks the GLB time and value rows of
a clock that refused on the held-step budget before, with an exact-clock control; `ModelMaterialPropertyExportTests.
ImperceptibleClockTimeWidensThePointerBoundByWhatItAdmits` checks a material pointer through projection, packing and
serialized playback against the pose evaluator; `BlendClockAnimationTests.ImperceptibleClockTimeReplacesSubFrameHeldRuns`
checks the Blender rows and that no packaged key interval is below Blender's 1e-4-frame key search except the Loop wrap
bridge. `ModelGltfClockPrecisionBoundaryTests.NarrowFeatureUsesCurveSensitivePrecision` changed with the ruling: its
spike under a phase 0.25 clip used to be reproduced as held steps 3e-8 s apart and is now drawn on the ideal affine
time within its reported value error, keeping the authored peak.

`SceneClockConversionTests.IdentityLoopRetimesTheSameKeysAsIdentityClamp` retimes nvlucky38reactor's Forward Euler
X keys under `Clamp(1, 0, 0, 3)` and `Loop(1, 0, 0, 3)`: both admit with zero clock error (the Loop refused before).
The output equals the lowered source curve bit for bit at every 1/256 s instant and its Float32 neighbours. The
exception is the last authored segment under the Loop, which the wrap bridge reshapes by at most 1.25 x its largest
derivative x one Float32 step at 3 s. The same keys under a phase 0.1 Loop still refuse with `RoundingBudgetMessage`.

Current precision additions include analytic curve-bound tests, source STEP transition and narrow/high-slope
regressions, plus `ModelGltfClockPolicyTests` for explicit approximation rows, output-unit factors, shared prior
conversion allowances, exact versus inexact source tangents, and finely keyed rotation conditioning. These cases
executed in the 444-case checkpoint above; no test expectations from the original playback suite were relaxed.
