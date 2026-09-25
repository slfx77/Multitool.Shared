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

GLB planning reports `animation.gamebryo-rotation-unrepresentable` at the exact
source clip/track. Both planned publication and direct scene graph construction
refuse the curve until bounded lowering is implemented. It must never fall
through to glTF STEP or Slerp. Blender's existing cut-1a policy still explicitly
drops complete animation clips; this change supplies no Blender animation
implementation. Export lowering, reader adoption, consumer/native evidence and
Bethesda cut-1b acceptance remain outstanding.

At **c5cbab5**, Core Release and **27** focused rotation cases pass; Media Release
and **46** focused writer/curve/channel cases pass. Exact receipts and the initial
build/test corrections are recorded in [WORKING-STATE.md](../WORKING-STATE.md).
These checks establish the portable sampler and refusal behavior, not application
adoption, bounded export conversion or rendered engine parity.
