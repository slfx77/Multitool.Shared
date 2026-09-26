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

## GLB certificate (SA6)

Bethesda, acting for the paused foundation, added the GLB certificate on
2026-09-26 (branch `bethesda/gamebryo-squad-certificate-v1` from `68335d3`, design
in the BMT worktree's `docs/design/sa6-squad-glb-certificate-20260926.md`). The
existing cubic counter-warp certificate is not a proof for this nested curve; the
certificate below proves the export against `SceneGamebryoSquad` itself, which is
public for that reason. Planned GLB writers now lower a `PcFloat32` track through
`ModelGltfGamebryoSquadRotation` to LINEAR quaternion keys (one STEP hold for a
single key) and report `animation.gamebryo-squad-converted` as Approximated with a
"Gamebryo Squad rotation" bound in degrees whose observed value is below 0.1.
`Xbox360Estimate` refuses per track with the existing
`animation.gamebryo-squad-unsupported` code because no hardware estimate sampler
exists; a mixed clip then refuses whole. Metadata keeps the original interpolation
and adds `gamebryoSquadPolicy`. Declared clocks retime the emitted keys afterwards
through the clock stage, as for the counter-warped nlerp.

Every emitted key is `Normalize(SceneGamebryoSquad.Sample(track, t))` rounded to
Float32 at an exact Float32 time, so the player's slerp parameter equals the source
parameter and no time-displacement term exists. Internal keys come from the
preceding segment at amount one, exactly as the sampler evaluates them.

The proof is interval Taylor arithmetic with a rounding bound
(`ModelGltfGamebryoSquadNode`): every intermediate scalar of the sampler carries an
outward value enclosure, first and second parameter-derivative enclosures, and a
bound on the distance between the sampler's Float32 value and the exact-real value.
Each Float32 operation is charged `2^-24 * (|value| + carried error) + 2^-149`, since
.NET does not contract to fused multiply-adds. `ModelGltfGamebryoSquadCurve`
composes the sampler's exact operation order over those nodes, with the sampler's
Float32 literals at their exact double values, and decides each Float32 branch (the
half-segment reflection and the two FastNormalize thresholds) on the
Float32-inclusive enclosure of its tested quantity; a straddled branch encloses both
outcomes. Only a straddled FastNormalize threshold is flagged as a discontinuity,
because a threshold crossing changes an inner amplitude and turns the outer result
by a small jump; the two reflection branches are one cubic in exact arithmetic
(`f(x) + f(1-x) = 1`), so the hull of their enclosures is a valid enclosure of one
smooth function and only its rounding bound takes the larger branch. The segment
fraction itself carries the sampler's three time roundings, the quotient's own
rounding charged on the Float32 quotient's magnitude (`rho(U, quotientError)`), and
the segment duration is enclosed by interval subtraction of the two Float32 times.

`ModelGltfGamebryoSquadCertificate` accepts a leaf `[t_a, t_b]` when the outward
sum of five SO(3) terms is at most one tenth of a degree, over the projection floor
`p` of the widened value box and both keys on `K_a + K_b`: curve to chord (`2/p`
times `h^2/8` times the second-derivative enclosure on a settled leaf, or the
diameter of the widened value box across a threshold jump); sampler rounding
(`2 * (D_a + 2 E) / p`, where `E` is the leaf's own Euclidean rounding bound and
`D_a` is the start key's deviation from the exact curve: the chord between the raw
Float32 keys is within `max(D_a, E)` of the chord between the exact endpoints and
the interior sampler deviation adds `E`. The stop key is this segment's own Float32
path at a parameter inside the leaf, so on a settled leaf its branches are the
settled ones, since its Float32 quantities lie inside the deciding enclosures, and it
is within `E` of the exact curve; on a box leaf it lies in the widened box. Within a
segment the start key came from the same path, so `D_a = 0` and every accepted leaf
hands zero to the next leaf of its segment. At an internal key `t_i` the start key
is the previous segment's Float32 value at amount exactly one (`x / x` is exact) on
a path whose branches may differ from this leaf's; it lies within the rounding bound
of the previous segment's point evaluation at `u = 1` of an exact branch value inside
that point enclosure (a branch it could have taken makes the point evaluation
straddle, because the decision uses the Float32-inclusive enclosure), and the exact
curve of this segment at `u = 0` is the same exact value in the same enclosure, so
`D_a` is that point enclosure's widened diameter: the branch jump plus rounding,
about `1.5e-4` at the outer threshold, `1.2e-5` at an inner one, about `2E` when
settled. It is computed once per internal key and charged to the first leaf of the
segment and to its left descendants that still start at `t_i`; `D_a = 0` for segment
zero and for the first key. The term is charged on both paths); unequal raw endpoint
magnitudes against the normalized keys (`tan(phi/2) * |n_b - n_a| / min(n_a, n_b)`);
Float32 rounding of the emitted keys; and nlerp against slerp (`2 tan(phi/2)^3`).
The rounding bound is local to each leaf: charged over a whole segment the interval
rules cannot see the cancellation inside the Newton-like FastNormalize refinements
and the bound exceeds the budget by orders of magnitude, while on a narrow leaf it
is small. Inconclusive leaves split at the Float32 midpoint; the certificate refuses
at the Float32 time resolution, beyond depth 32, beyond 4,194,304 proof nodes and
beyond the shared key budget, and refuses a projection floor that is not provably
above `10^-12` of the segment's largest source norm. Admission counts keys without
allocating; emission repeats the identical traversal into exactly sized arrays; a
test accessor repeats it once more to list every accepted leaf with its bound.

What the certificate admits is measured by class, not assumed: random two-key
tracks whose six quaternions have norms in `[0.9, 1.1]` and arbitrary directions are
either refused at the Float32 time resolution (a one-ulp leaf still straddles a
threshold with a box wider than the budget) or accepted with every leaf holding
against the sampler, and both outcomes occur; unit-norm keys turning at most 120
degrees per segment with inner points within 30 degrees of their keys are all
accepted with no per-leaf violation. Both classes are exercised by the Media tests
under those names; how the random class splits between the two outcomes depends
on the seed and is not pinned, since it is not a fidelity claim.

Not claimed: the player's own Float32 slerp arithmetic (taken as exact-real, as the
cubic certificate does), Blender (its package path still refuses Squad), and the
Xbox 360 estimate. The certificate proves the export against `SceneGamebryoSquad`;
that sampler's agreement with the engine is RE-24's evidence, not this document's.
The certificate is written and reviewed on that branch without a build or test run
in its worktree; its Media test class `ModelGlbGamebryoSquadTests` carries a
failing control beside every claim (published playback against public pose
evaluation per accepted leaf, at 64 times inside each leaf plus its ends against
that leaf's own bound, and at 4,097 times per segment plus every key's Float32
neighbors against the row's bound, with a textbook Squad that differs by more
than 0.1 degrees; the point rounding bound against a double evaluation over
fixtures and 10,000 seeded random segments, with a `2^-30` bound that is exceeded;
the two admission classes above; a controller-clocked track; the section 2 facts;
refusals; row and metadata).

## Validation and remaining integration

At **7b246d3**, `PropertySquadCoreBuild02` and `PropertySquadCoreTests01` pass;
the latter includes all 14 new Squad cases among 390 selected Core cases. Media
and Blender Release checks pass, including all four new GLB and six new Blender
admission cases. Exact receipt names and warning limits are in
[the curve runtime record](scene-curve-tracks.md#validation).

This implements the declared PC Float32 Core sampler and source retention. Reader
adapters, native/application playback and corpus comparison remain separate gates.
Planned GLB export of the PC Float32 policy is certified as described above;
Blender export still refuses this curve, and Xbox 360 sampling remains explicitly
unsupported.
