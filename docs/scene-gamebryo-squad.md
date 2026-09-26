# Gamebryo SQUAD source sampling

`SceneInterpolation.GamebryoSquad` is a keyed quaternion rotation policy. Each key
contains three XYZW quaternions: incoming inner point `b_i`, original key `q_i`,
outgoing inner point `a_i`. The reader derives the inner points, chain signs and
any source W clamp. Shared retains the raw finite nonzero quaternion amplitudes;
these slots are not cubic derivative tangents and are not normalized on import.

The track must explicitly declare `SceneGamebryoSquadPolicy`:

- `PcFloat32` uses the verified RE-24 Float32 counter-warp and PC Blow
  FastNormalize formula at **all three** nested interpolations. Segment fractions
  and the outer `(2*u)*(1-u)` weight use Float32 operation order. No intermediate
  shortest-path sign flip or exact normalization is substituted.
- `Xbox360Estimate` is retained for inspection and composition but explicitly
  refuses pose preparation and sampling. The VMX128 reciprocal-square-root
  estimate table has not been reproduced. Its intermediate amplitudes can change
  wide-segment orientations by several degrees relative to the PC formula.

Exact internal key times evaluate the preceding segment at one. The first key
evaluates its first segment at zero. Single-key tracks and times strictly outside
the key interval hold raw key values before final pose normalization. This is the
accepted bounded Shared endpoint policy; it does not reproduce engine
extrapolation below the first key or out-of-array access after the last key.
Zero nested quaternions, Float32 arithmetic overflow and cancellation fail before
pose publication. Sampling requires O(log key count) time and O(1) scratch.

The Core pose publishes Shared's normalized quaternion orientation. This does not
claim PC runtime x87 precision 53, the final sequence-normalization last bits,
embedded-controller FastNormalize matrix amplitude, or Xbox 360 parity.
The PC formulas follow RE-24 in the preserved BMT
`docs/formats/nif-animation-engine-behavior-20260925.md`. Regression literals come
from `re24_oracle.json`: `sneak2hhattackspin.kf`, block 85, source SHA-256
`57af689067e526dd7a3af20f9769e7b3bcb4deb0a9de266ed177f14ec928241c`.
The test copies only the first two numeric key/control observations and three
machine-code-emulated output observations; no external corpus is required.

GLB plans refuse with `animation.gamebryo-squad-unsupported`; direct scene GLB
and Blender package paths also refuse, including mixed clips. A certificate for
the actual nested FastNormalize curve remains outstanding. The existing cubic
counter-warp certificate is not a valid proof for this nested curve.

## Validation and remaining integration

At **7b246d3**, `PropertySquadCoreBuild02` and `PropertySquadCoreTests01` pass;
the latter includes all 14 new Squad cases among 390 selected Core cases. Media
and Blender Release checks pass, including all four new GLB and six new Blender
admission cases. Exact receipt names and warning limits are in
[the curve runtime record](scene-curve-tracks.md#validation).

This implements the declared PC Float32 Core sampler and source retention. Reader
adapters, native/application playback and corpus comparison remain separate gates.
GLB/Blender export still refuses this curve until its actual normalization stages
have a valid error certificate; Xbox 360 sampling remains explicitly unsupported.
