# Gamebryo rotation interpolation

`SceneInterpolation.GamebryoCounterWarpedNlerp` addresses Bethesda cut-1b **SA12**
through the existing transform-track and pose-evaluator contracts. It is valid
only for keyed quaternion rotation channels. Existing time, finite-value and
unit-key validation still apply. Scalar/morph channels, translation, scale,
constants and undriven channels cannot select it.

The source is the independently verified **RE-17** investigation in Bethesda's
`docs/formats/nif-animation-engine-behavior-20260925.md`, coordinated through
[INTER-SESSION.md](../INTER-SESSION.md). That investigation withdrew **SA2**:
reader sign-chain alignment, W clamping and normalized emitted keys fit the
existing unit-key contract. The reader retains source evidence separately.

The sampler preserves key signs. It computes the quaternion dot in W, X, Y, Z
order, derives `k = 0.5854922 * (1 - 0.8227969 * dot)^2`, and evaluates
`u * (k + (1 + k*u*(2*u - 3)))` for the first half of each segment. The second
half mirrors that result. Component interpolation uses this warped amount;
the existing rotation sampler normalizes the resulting orientation. Ordinary
`Linear` continues using shortest-path Slerp. Endpoint holds and single keys
follow the existing channel rules. A zero/nonfinite sampled quaternion fails
explicitly; the sampler does not invent a replacement orientation.

Counter-warp/component arithmetic uses Float32. Segment-time calculation and
final normalization retain Shared's existing double intermediates. This defines
a normalized orientation policy, not a universal bit-exact emulation of FNV's
x87 precision or its FastNormalize/sequence-normalization rounding. Standalone
engine controllers whose approximate normalization changes matrix amplitude
require separate declared handling. Those effects are not silently represented
by this unit-quaternion mode.

GLB planning now uses the existing bounded quaternion converter. The reference
warp is one cubic over the whole source segment:
`(1+k)t - 3kt² + 2kt³`, with scalar Bernstein controls
`[0, (1+k)/3, (2-k)/3, 1]`. `SceneGamebryoSegments` shares the sampler's actual
Float32 coefficient calculation and derives quaternion controls with outward
double arithmetic enclosures. Original signs, keys and nonuniform intervals stay
unchanged. Declared clip and controller clocks, including signed source times, are
retimed afterwards by the [clock lowering stage](scene-animation-clock-lowering.md).

The **0.1-degree** continuous certificate includes analytic arithmetic, output
quaternion rounding, shortest-path Slerp and Float32 key-time displacement. For
Gamebryo it also includes a separate raw source-rounding vector radius **2^-16**
and normalized-direction allowance **2^-19 radians**. With Float32 unit roundoff
`u=2^-24`, time rounding contributes less than `2u`; the reference derivative is
at most 3 for the admitted `0 <= k <= 2`. Counter-warp and reflection arithmetic
give a conservative total warp error of `40u`. Source component subtraction,
product and addition stay below `128u` per component, or `256u` in four-dimensional
norm, including gradual underflow. The final double-length/Float32 normalization
is covered separately by the angular allowance.

The converter proves a global reference norm lower bound `m` and adds
`2E/(m-E) + 2^-19` radians for `E=2^-16`, using outward arithmetic. Source rounding
is not differentiated or treated as a continuous velocity. The global bound is
needed because rounded output times can cross neighboring source segments.
Single keys become STEP holds at their original times with a normalization-only
bound. Unsafe conditioning, insufficient Float32 time resolution, unresolved
clocks, cancellation and expansion/work limits never result in silently reduced
fidelity. Unsupported plans retain `animation.gamebryo-rotation-unrepresentable`
at the exact clip/track; admitted plans report
`animation.gamebryo-rotation-converted` with an Approximated fidelity bound.
Original policy descriptors remain in GLB metadata; exact keys remain in the
source document and exact dump. Direct graph construction still refuses an
unlowered Gamebryo mode.

The generalized converter preserves its existing B-spline reference-curve
certificate. The Gamebryo Float32 allowance does not establish an equivalent
B-spline runtime-arithmetic bound; that remains a separate quality follow-up.
Blender's existing cut-1a policy still explicitly drops complete animation clips;
this change supplies no Blender animation implementation. Reader adoption,
consumer/native evidence and Bethesda cut-1b acceptance remain outstanding.

At **c5cbab5**, Core Release and **27** focused rotation cases pass; Media Release
and **46** focused writer/curve/channel cases pass. Exact receipts and the initial
build/test corrections are recorded in [WORKING-STATE.md](../WORKING-STATE.md).
Those historical checks establish the portable sampler and refusal behavior.
At **a89c050**, Core Release and **52/52** affected cases pass; Media Release and
**92/92** cases pass. Coverage includes independent continuous planar extrema,
actual GLB playback against public pose evaluation, source sign/metadata retention,
unequal intervals, single-key holds, unsafe/collapsed-time refusal, cancellation
and the existing B-spline/curve/channel/direct-builder paths. No changed-file
compiler/analyzer diagnostics were reported. See `GamebryoLowering*` receipts in
WORKING-STATE. These checks establish portable conversion; reader adoption,
application behavior and rendered engine parity remain separate acceptance gates.
