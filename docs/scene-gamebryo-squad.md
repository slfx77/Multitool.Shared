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
- `Xbox360Estimate` samples the unit-normalization center (since 2026-09-27): the
  same RE-24 Float32 operations with each FastNormalize factor replaced by the
  exactly rounded `1f / MathF.Sqrt(s)`, which is the X360 formula
  `q * vrsqrtefp128(dot(q, q))` with a perfect estimate. The VMX128 estimate table
  has not been reproduced, so the center is the middle of the set the estimate can
  reach under its architected relative error of at most `2^-12`; certified export
  charges the distance to that set (see the Xbox 360 estimate section). The PC Blow
  formula is not a substitute: its intermediate amplitudes can change wide-segment
  orientations by several degrees relative to the X360 set.

Exact internal key times evaluate the preceding segment at one. The first key
evaluates its first segment at zero. Single-key tracks and times strictly outside
the key interval hold raw key values before final pose normalization. This is the
accepted bounded Shared endpoint policy; it does not reproduce engine
extrapolation below the first key or out-of-array access after the last key.
Zero nested quaternions, Float32 arithmetic overflow and cancellation fail before
pose publication. Sampling requires O(log key count) time and O(1) scratch.

The Core pose publishes Shared's normalized quaternion orientation. This does not
claim PC runtime x87 precision 53, the final sequence-normalization last bits,
embedded-controller FastNormalize matrix amplitude, or Xbox 360 parity (for the
Xbox 360 policy the pose is the unit-normalization center, not a hardware sample).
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
`Xbox360Estimate` refused per track with `animation.gamebryo-squad-unsupported`
until 2026-09-27; it now converts under the same row with the hardware-estimate
term added (see the Xbox 360 estimate section). Metadata keeps the original
interpolation and adds `gamebryoSquadPolicy`. Declared clocks retime the emitted keys afterwards
through the clock stage, as for the counter-warped nlerp.

The certificate lives in Core since the Blender Squad slice (2026-09-26, branch
`bethesda/blender-gamebryo-squad-v1`), because `Media.Blender` may reference only
Core and Processing. It is `src/Slfx77.Multitool.Core/Models/Export/`: the public
`SceneGamebryoSquadCertificate` (`Analyze`, `Emit`, `Leaves` and the budget
constants `AllowedRadians`, `MaximumDepth`, `MaximumCertificateNodes`,
`MaximumKeys`, which Media's GLB cubic certificate now reads) with its public result
`SceneGamebryoSquadAnalysis`, the internal `SceneGamebryoSquadNode`,
`SceneGamebryoSquadCurve` and `SceneGamebryoSquadOutput`, and the public
`SceneQuaternionGeometry`, the outward quaternion geometry both certificates share
over `SceneClockInterval`. The move kept the math, traversal and constants, so GLB
admission and emitted keys are unchanged; `ModelGltfGamebryoSquadRotation` calls the
Core certificate.

Every emitted key is `Normalize(SceneGamebryoSquad.Sample(track, t))` rounded to
Float32 at an exact Float32 time, so the player's slerp parameter equals the source
parameter and no time-displacement term exists. Internal keys come from the
preceding segment at amount one, exactly as the sampler evaluates them.

The proof is interval Taylor arithmetic with a rounding bound
(`SceneGamebryoSquadNode`): every intermediate scalar of the sampler carries an
outward value enclosure, first and second parameter-derivative enclosures, and a
bound on the distance between the sampler's Float32 value and the exact-real value.
Each Float32 operation is charged `2^-24 * (|value| + carried error) + 2^-149`, since
.NET does not contract to fused multiply-adds. `SceneGamebryoSquadCurve`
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

`SceneGamebryoSquadCertificate` accepts a leaf `[t_a, t_b]` when the outward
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
allocating; emission repeats the identical traversal into exactly sized arrays;
`Leaves` repeats it once more to list every accepted leaf with its bound, the per-leaf
evidence the GLB playback tests compare against.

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
cubic certificate does), Blender's own F-curve evaluation arithmetic (see below), and
the Xbox 360 estimate's premises (see the Xbox 360 estimate section). The certificate proves the export against `SceneGamebryoSquad`;
that sampler's agreement with the engine is RE-24's evidence, not this document's.
The certificate is written and reviewed on that branch without a build or test run
in its worktree; its Media test class `ModelGlbGamebryoSquadTests` carries a
failing control beside every claim (published playback against public pose
evaluation per accepted leaf, at 64 times inside each leaf plus its ends against
that leaf's own bound, and at 4,097 times per segment plus every key's Float32
neighbors against the row's bound, with a textbook Squad that differs by more
than 0.1 degrees; the two admission classes above; a controller-clocked track; the
section 2 facts; refusals; row and metadata). The point rounding bound against a
double evaluation over fixtures and 10,000 seeded random segments, with a `2^-30`
bound that is exceeded, reaches the internal `SegmentRoundingBound`, so it moved with
the certificate to Core's `SceneGamebryoSquadCertificateTests`.

## Blender lowering

Blender plays a quaternion as four component F-curves and normalizes when it builds
the object matrix: between two LINEAR keys that is normalized linear interpolation
(nlerp) at the same parameter. Terms (1) to (4) of the certificate bound exactly that
nlerp against the sampler (curve to chord, then projection); term (5) only converts
nlerp to the glTF player's slerp. The certificate's total, which keeps term (5), is
therefore a valid and conservative bound for Blender too, and one certificate serves
both destinations.

`BlendAnimationAdmission` admits a `PcFloat32` Squad track when
`SceneGamebryoSquadCertificate.Analyze` supports its clock-free source track; the
certificate's refusal reason becomes the clip's unsupported reason, and a clip that
declares Squad refuses the whole export (like Euler, property and per-target morph
clips) rather than being dropped. `Xbox360Estimate` converts under the same certificate
since 2026-09-27, and its action metadata adds `gamebryoSquadEstimateDegrees`, the
largest hardware-estimate term over the accepted leaves. `BlendAnimationGamebryoSquadCurves` lowers the
track to the certificate's emitted LINEAR XYZW keys (a single key stays STEP), which
then flow through the existing clock retiming as a LINEAR quaternion source whose
prior error is the certificate's bound; the emitted keys count against the aggregate
key and byte budgets. Two Blender premises are explicit refusals, checked on the
source-time keys and again after clock retiming, with Core's outward interval
arithmetic: every LINEAR pair of consecutive keys has a provably positive dot product
(component interpolation takes the long way across a sign flip), and every key
interval is at least `2e-4` frame at the importer's 32 FPS, twice the `1e-4` frame
within which Blender's F-curve key search treats two keys as one. A converted track
reports `animation-gamebryo-squad` as Approximated with the same "Gamebryo Squad
rotation" bound, and the action metadata retains `gamebryoSquadPolicy` and the
original inner points (`gamebryoSquadInnerPoints`, incoming then outgoing XYZW per
key) beside the original interpolation. The Python importer needed no change: it
already takes LINEAR quaternion channels and refuses a negative-dot LINEAR interval.
The spacing premise has a measured cost: a segment that crosses a FastNormalize
threshold is covered near the crossing by box leaves `2^-15` of the segment long, so
the RE-24 receipt at its authored 0.1333-second timing, which the certificate admits,
refuses in Blender (eight leaves of about `1.3e-4` frame; estimated with an
analysis-only Python port of the traversal whose sampler reproduces the receipt's
engine bits, and pinned by `KeysCloserThanTwiceTheSearchThresholdRefuse`). The same
keys and inner points on a timeline four times longer admit. Portable checks are in
`BlendGamebryoSquadAdmissionTests`; the explicit real-Blender check
`BlendGamebryoSquadIntegrationTests` plays two saved clips (the receipt's keys and
inner points on that four-times timeline, and a 120-degree segment) in the order 0, 1,
0 against `ScenePoseEvaluator`.

## Xbox 360 estimate policy

Added 2026-09-27 on `bethesda/gap-x360-squad-v1` (design and challenge in the BMT
worktree's `TestOutput/gate1b-gap-designs-20260927/one-offs/`, part (b)); nothing was
built or tested in its worktree. The X360 FastNormalize is
`q * vrsqrtefp128(dot(q, q))` with no Newton step (RE-24 answer 7). The sampler, the
pose evaluator and both writers now take `Xbox360Estimate`: the sampler returns the
unit-normalization center, the certificate's curve encloses it with a smooth
reciprocal-square-root node (`SceneGamebryoSquadNode.ReciprocalSquareRoot`:
`f = s^-1/2`, `f' = -1/2 s^-3/2 s'`, `f'' = 3/4 s^-5/2 s'^2 - 1/2 s^-3/2 s''`, two
correctly rounded Float32 operations, no thresholds and so no box leaves), and the
certificate adds a sixth term H to every Xbox 360 leaf. A PC leaf has no such term
and its total stays the upper end of the five-term sum bit for bit
(`SceneGamebryoSquadCertificate.LeafTotal`): an outward addition of an exact zero
would still step every PC total up one ulp.

A FastNormalize multiplies by one positive scalar, so the estimate cannot turn the
unit inner results A and B, and the outer FastNormalize and the sequence
normalization only rescale. The estimate enters through the outer blend alone: the
relative magnitudes `(1 + e_a)` and `(1 + e_b)` of its inputs and its counter-warp
dot `(1 + e_a)(1 + e_b) A.B`. Both the X360 output and the center lie on the arc from
A to B, so by the mean-value theorem

`H = tan(theta/2) ln((1+E)/(1-E)) + 2 max(sin theta / |r|^2) max|dCW/dd| max|d| ((1+E)^2 - 1)`

with `E = SceneGamebryoSquadCertificate.Xbox360EstimateRelativeError = 2^-12`,
`dCW/dd = w (1-w)(1-2w) (-2 SLOPE ATTEN (1 - ATTEN d~))` enclosed over every
`d~` in `[(1-E)^2, (1+E)^2] d`, `|r|^2 = 1 - 2 t (1-t)(1-d)` over every counter-warp
`t` between the center's and the perturbed one, and `max|d|` from the upper dot bound
as well as the lower. Theta is bounded above from the lower dot bound, the better of
the interval dot product and `1 - |A-B|^2 / 2` (A and B are exactly unit), with
`|A-B|` from the smaller of the leaf's enclosure and its centered form about the
leaf's middle; the outer weight and the counter-warp are enclosed from the parameter
range by monotonicity. A leaf whose lower dot bound is not provably above
`-1 + 2^-20` has no finite term and splits. H stays inside the unchanged 0.1-degree
`AllowedRadians`; it is irreducible, so it only reduces the reducible terms' headroom.

Measured with an analysis-only Python port of the edited traversal (the port's PC
sampler reproduces the RE-24 receipt bits): on every accepted leaf of synthetic
constant-angle segments (0, 1, 30, 60 and 89.9 degrees between A and B) and of the
receipt and 120-degree fixtures, a brute-force X360-vs-center deviation over 33 times
per leaf and every sign of `e_a`, `e_b` stays below the leaf's H (within a relative
2e-6 of it at 89.9 degrees, where the term is nearly tight), and a term with `E = 0` is exceeded on every fixture but
the 0-degree one. On the same leaves the total bounds the X360 set against glTF slerp
of the emitted keys, and at 30, 60 and 89.9 degrees some leaf's played deviation
exceeds its total less H (by up to 2.7e-4 radians), so there the bound holds only
because the traversal adds H; with H dropped the played check fails on 24, 12 and
34 leaves. On `secanimfx.nif`'s three X360 clips the largest leaf term is
`1.65e-7` degrees, and the SpecialIdle clip plans and publishes through both writers
(`ModelGlbGamebryoSquadTests`, `BlendGamebryoSquadAdmissionTests`), its 0.0333-second
first interval passing Blender's key-spacing premise. On a segment whose inner points are 150 degrees apart (inner
squared length 0.067 at mid-segment) the center certificate admits with its largest
term 0.022 degrees while the PC sampler leaves the X360 set by 2.72 degrees, which is
why the PC formula is no proxy. The tests pin these in `SceneGamebryoSquadTests` and
`SceneGamebryoSquadCertificateTests`.

Premises, stated in both writers' rows (`SceneGamebryoSquadCertificate.Xbox360EstimatePremise`):
the estimate's architected accuracy, not measured on Xenon; RE-24's retail sample of
the outer dot (nonnegative at u = 1/4, 1/2 and 3/4, 0 of 137,283), under which H is at
most 0.028 degrees, while each leaf is certified from its own geometry either way;
and, not charged, X360-specific Float32 rounding (fused multiply-adds not ruled out)
and the Xbox C runtime's `acos`, `sin` and `cos` that produced the inner points, both at
the Float32 unit level (about `1e-5` degrees). Embedded (non-manager) X360 controllers, whose
FastNormalize output reaches the matrix unnormalized, are not covered, as on PC.

## Validation and remaining integration

At **7b246d3**, `PropertySquadCoreBuild02` and `PropertySquadCoreTests01` pass;
the latter includes all 14 new Squad cases among 390 selected Core cases. Media
and Blender Release checks pass, including all four new GLB and six new Blender
admission cases. Exact receipt names and warning limits are in
[the curve runtime record](scene-curve-tracks.md#validation).

This implements the declared PC Float32 Core sampler and source retention. Reader
adapters, native/application playback and corpus comparison remain separate gates.
Planned GLB export of the PC Float32 policy is certified as described above;
Blender export converts the same policy under the same certificate (implemented on
`bethesda/blender-gamebryo-squad-v1`; its build and test receipts are the main
session's). The Xbox 360 estimate policy converts in both since
`bethesda/gap-x360-squad-v1` (unbuilt in its worktree; receipts are the main session's).
