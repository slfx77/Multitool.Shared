# Native Blender numeric animation

This is a bounded part of the existing animation/export work, not a replacement
plan or a completed Blender migration. All six milestones and TB1–TB6 remain open
at their recorded scopes. AWE remains the active consumer; Bethesda is paused.

Typed billboards now use package version 6 around the existing numeric evaluation
layout. Their saved native constraints, exact unfaced fallback and Blender 5.1.1
save/reopen evidence are recorded in
[typed billboard presentation](blender-typed-billboard-presentation.md).

The independent Blender writer now packages fully supported native numeric clips
as version 4 and creates Blender actions on the objects that own the animated
properties. Normal Granny 2 skin writes first attempt the version-20 editable
armature representation: source-time location, quaternion and scale channels on
the actual pose bones, plus inspectable static source helpers. This route requires
complete true-rest and every-clip position, normal and actual-node world bounds.
Bone world observations explicitly include changed edit-bone rest axes and are
separate from skin displacement. Ordinary unsupported candidates retain the
existing matrix-controller route; resource failures and cancellation propagate.
Both attempts share the write deadline, while each retains its own bounded work
accounting. The fallback uses Copy Transforms constraints and actions on all 16
local-matrix components. GLB admission and output are independent. Supported channels are local
translation/scale, ordinary quaternion rotation, independent XYZ Euler angles,
complete morph weights, individual morph targets, full local matrices and affine
post-transform bases. STEP, LINEAR and CUBICSPLINE use native F-curves;
Hermite and component TBC share the extracted Core tangent conversion with GLB.
Degree-zero through cubic B-splines share Core component conversion for transforms,
independent Euler axes and morph targets. Independent axes keep their own grids
and windings; raw quaternion splines, cubic and Hermite curves retain their component amplitudes and signs, except that
the keys after a negative-dot adjacent-Float32 LINEAR bridge are negated with their tangents (next section).

## Quaternion sign continuity across Loop-wrap bridges

Real Blender 5.1 refused the Blender package of `vehicles/vertibirdrrevac01.nif` (LE and BE) with "Polynomial quaternion
conditioning cannot retain the native amplitude domain." in a gate run on 2026-09-27. Cause: the Idle clip's rotor
channels (a Gamebryo counter-warp, `ComponentPolynomial`) turn a full circle per Loop cycle and so end at -q. Clock
retiming keeps both sides of the wrap as keys one Float32 step apart (0.2666666507720947 and 0.2666666805744171 s) and
`BlendAnimationCubicBridges` emits that span LINEAR, between [0,0,-8.4e-08,-1] and [-0,0,8.7e-08,1]: the same orientation
with the opposite sign, so component interpolation passes through a zero-length quaternion. Core certifies the source
curve before retiming and bridging, so no C# check saw the bridge; the importer proves the packaged keys and refused it.
An ordinary LINEAR rotation with the same wrap is refused by the importer's nonnegative-hemisphere rule for the same reason.

**The writer keeps key signs continuous** (`BlendAnimationQuaternionSigns`, applied by `BlendAnimationCurves.Lower` after
clock retiming and the cubic bridges, to every channel `BlendAnimationQuaternionSigns.Applies` selects: each keyed
quaternion rotation, raw or `ComponentPolynomial`, clocked or unclocked, except Gamebryo Squad, whose native premise
already proves a positive dot on every LINEAR interval; the sign-continuity row uses the same predicate). Where a LINEAR
span has no representable Float32 frame strictly between its keys and the two keys have a negative dot product (the
importer's arithmetic: exact Float32 products summed in order in double), the sign of the later key and every key after
it is reversed: the value and, in a cubic buffer, both tangents. Each bridge is decided on the unflipped values, so
successive bridges alternate: a clip that plays several Loop cycles of such a rotor negates every other cycle. This is
exact for every pose the action evaluates on its own:

- a negated quaternion is the same orientation, so every key keeps its orientation;
- every span after a bridge has both endpoints and the tangents it uses negated, so its normalized curve is unchanged;
- the bridge itself now takes the short way instead of passing through zero, but Blender evaluates F-curves at Float32
  frames and no Float32 frame lies inside it (Blender's key search additionally snaps any time within 1e-4 frame of a key
  to that key), so no pose of the action alone at full influence, as the importer assigns it, changes.

Key signs still matter where Blender mixes the action with other animation: NLA blending at partial influence (influence
below one, blend in or out) mixes components against the lower stack, and Combine mode raises the quaternion to the
influence power, so both depend on key signs, as they already depend on the raw source signs.

Nothing else changes sign. A cubic span, or a wider LINEAR span of a raw `ComponentPolynomial` curve, whose keys have a
negative dot product is authored raw content that Blender does evaluate (it travels the long way on purpose, and the
existing opposing-hemisphere fixtures keep their signs); flipping there would replace the authored curve, so it is not
done. STEP spans are never interpolated and need no continuity. A channel with no such bridge is returned as the same
buffer, byte for byte. The GLB writer is not changed: glTF LINEAR rotation (slerp) takes the shorter arc and is
sign-free, while glTF CUBICSPLINE rotation is interpolated component-wise and then normalized, so a cubic Loop wrap on the
GLB path is a separate question that this change does not examine. A channel whose signs changed gets one
`animation/<domain>/<track>/<component>/sign-continuity` row (`animation-quaternion-sign-continuity`, Converted) naming
the number of bridges; the source keys, signs and interpolation stay unchanged in the document and the action metadata.

**Admission now proves what the importer proves.** `BlendAnimationQuaternionDomain` repeats the importer's two rotation
checks on the exact packaged keys, operation for operation, inside `BlendAnimationAdmission.Validate`: for
`ComponentPolynomial` channels (`_animation_polynomial_rotation`), knots with squared length in [1/64, 64] and every
non-STEP span's Bezier hull (Float32-rounded handle ordinates, outward-rounded de Casteljau subdivision, depth first,
depth 32, 4,194,304 nodes per channel) inside the same domain; for ordinary channels, no cubic keys, knots in
[1/64, 64] and a nonnegative dot on every LINEAR span, with no exemption for one-step spans. A package the importer
would refuse is now refused before publication with the importer's own message. The importer's checks are unchanged;
its header and both check sites name the C# mirror, and a test binds the mirror's budget, depth and six messages to the
importer's own literals.

A one-off census of the pin-bffa1af gate packages, run outside this repository with the importer's own functions, found
exactly 4 of 180 rotation channels needing a sign change (the two rotor channels of each vertibird package) and no other
channel affected.

Tests: `BlendQuaternionSignContinuityTests`. A one-cycle Loop-wrap rotor (the measured vertibird keys, a raw cubic and an
ordinary LINEAR rotor): the unflipped buffers are refused with the importer's messages, the package negates exactly the
wrap key, passes the checks and matches `ScenePoseEvaluator` within 0.1 degree at every sample including both wrap keys.
The same rotors over four Loop cycles: four bridges, cycles two and four negated, cycle three and the final key
unchanged, and the same buffer with the sign latched at the first wrap is refused. Controls: the same rotors under a
Clamp clock are byte-identical with no row; a wider LINEAR span, a STEP span and a positive adjacent span keep their
signs; a cubic buffer negates both tangents; two bridges in a LINEAR and in a cubic buffer toggle the sign back, with the
latched buffer refused; the shared predicate selects every keyed rotation except Squad. A parity theory reproduces the
importer's verdicts on its own fixtures. Python: `test_loop_wrap_bridge_requires_the_writers_continuous_quaternion_signs`
(the q, -q bridge is refused by both rules, the continued bridge imports, a STEP bridge imports either way).

Identity uses original clip, node, track, primitive and target ordinals. Duplicate
names do not merge clips or instances. Each owner gets a slotted action with a
fake user and muted NLA storage; only the first imported clip starts active.
Every owner animated anywhere receives an action in every admitted clip.
Unauthored components receive explicit rest keys, identified separately from source
channels; fully untargeted owners receive rest-only actions. Switching clips restores
authored TRS, matrix bases and morph defaults instead of retaining a previous pose. Shared meshes receive independent shape-key data where required.

Source timing, ordered opaque events, static fallbacks, TBC parameters and
priority/accumulation declarations remain data. Complete metadata is stored once
on the scene, indexed by the actions' original clip identities, rather than
copied for every primitive. It does not dispatch game events or implement engine
priority/root-motion arbitration.

Seconds map to native frames at 32 FPS, a power-of-two Float32 time conversion.
Cubic derivatives become free Bezier handles with Blender's Float32 rounding. A cubic span too
narrow for a Float32 handle time is written LINEAR inside the cubic buffer, and a derivative whose
Float32 handle ordinate rounds onto its own key is written as zero and reported (see "Erased cubic
handle ordinates" below) instead of refusing the document.
Admission rejects nonfinite handles, invalid Unicode metadata, excess
payloads and shape-key controls/defaults outside the native [-10, 10] domain.
Budgets cover 1,048,576 emitted keys, 128 MiB of reserved numeric/native curve
storage, 4 MiB of source metadata and 32,767 seconds per clip. These are payload
limits, not a bound on Blender's complete scene/process memory.

Numeric curves, numeric/matrix clocks over an authored or derived window (next section) and the qualified affine skin
profile below are implemented. Native animation on and under camera-facing nodes composes with their presentation
("Camera-facing nodes under animation" below); one typed case still refuses the whole export there.
Squad quaternion and material-property animation and broader source behavior still
need destination-specific conversion.
Unsupported legacy clips retain whole-clip Dropped rows; unsupported typed
collections refuse the complete export. Versions 2 and 3 retain static behavior.
No GLB intermediate or SharpGLTF dependency was added to the Blender writer.

Implementation: `BlendAnimation*`, versioned animation manifests/streams,
`Python/import_model.py`, and `Core/Models/Export/SceneSourceCurveConversion.cs`.
The portable tests inspect emitted bytes and source interpolation. The optional
`BlendNativeAnimationIntegrationTests` uses `MULTITOOL_BLENDER_PATH` and launches
only background processes to save/reopen an actual blend file.

## Imperceptible clock time (gate 1b clock Part B, owner ruling 2026-09-27, unbuilt)

An inexact controller or clip clock (a Loop with a nonzero phase, or with a nonzero start near t = 0) makes the engine
evaluate source time as a Float32 staircase. The writer used to reproduce it with held runs one or two output Float32
steps wide (about 1e-6 frame at 32 FPS), far below Blender's 1e-4-frame key search, or refused on the key budget
(33 corpus clocks in 27 files). Following the owner's ruling that imperceptible engine jitter is not reproduced,
`BlendAnimationClockCurves.Retime` gives every channel's policy the Core visual time tier
(`SceneClockPrecision.ImperceptibleTimeSeconds`, 2^-11 s). A span that no narrower span can certify within the channel
allowance, and whose certified source-time error is within 2^-11 s, becomes one smooth affine retime even where its
held runs would fit the budget; a perceptible staircase (time error above 2^-11 s) keeps exact held runs or refuses.
Spans the allowance admits are unchanged. The mechanism and its corpus effect are in
`docs/scene-animation-clock-lowering.md`, "Imperceptible time tier".

Rows, only for a channel where the tier admitted a span:

- `animation/<domain>/<track>/<component>/clock-retiming` (`animation-clock-curves`) is Approximated; its observed error
  includes the tier spans' induced error (derivative hull times the certified time error) and its declared bound is at
  least their error at 2^-11 s, so it stays within its limit. A matrix channel adds its native tangent-conversion error
  to both.
- `animation/<domain>/<track>/<component>/clock-retiming/time` (`animation-clock-time`), Approximated, bounds the
  difference between the engine's Float32 clock and the exported affine time in seconds: maximum 2^-11, observed the
  largest certified time error.

The importer needs no change: it reads keys, not rows. Test: `BlendClockAnimationTests.
ImperceptibleClockTimeReplacesSubFrameHeldRuns` (a 1000-per-second ramp under `Loop(1, 0.1, 0, 1)`, whose held runs
would have fit; the only packaged interval below the key search is the one-step wrap bridge; phase 0 is the exact
control with no time row).

## Clock windows without an authored duration and Float32 skin weights (cut-1b writer gaps, unbuilt)

These two changes supersede the statements below that controller clocks require an explicit `DurationSeconds` and that
animated skin weights must sum exactly to one. They are written but not yet built or run.

**One playback window for both writers.** The GLB writer's window rule moved to Core as
`SceneClockConversion.PlaybackWindow(SceneAnimation, CancellationToken)`, returning `(Seconds, Repeats, Commensurate)`,
with `PlaybackWindowFailure` and `UnrepresentableWindowMessage` for the one refusal ("The clock output window is not a
finite Float32 time."). GLB's `ModelGltfClockLowering.Window` now delegates to it. A clocked clip with an authored
`DurationSeconds` keeps using it in Blender exactly as before (GLB still refuses that combination). A clocked clip
without one now plays in Blender over the Core window, rounded to Float32 seconds, instead of being refused:

- The window is the clocks' own declared interval, never an inferred playback period: one clip-clock period (one
  interval for Loop, out and back for Reverse, the time a Clamp clock takes to reach its far endpoint); without a clip
  clock, the smallest multiple (up to 64) of the longest repeating track period that covers every track extent and that
  every repeating period divides, otherwise the longest extent. Unclocked tracks contribute their last key or spline
  stop; matrix tracks contribute their curve duration and take part so matrix-only clips have a window (GLB refuses
  matrix clips before choosing a window, so its windows are unchanged).
- Blender refuses exactly where GLB refuses: a window beyond the Float32 range. Periods with no common multiple within
  64 repetitions are not a refusal in either writer; the window is then the longest extent, and the row says a player
  repeating the action restarts every track together, which the source does not.
- Each such clip gets an `animation/playback-window` row (`animation-clock-window`, Converted) naming the rule, the
  length and what happens after the window. The action holds its final value after the window; a repeating source
  cycle beyond it is not played, and its clocks remain in the action metadata.

Tests: `ScenePlaybackWindowTests` (Core, hand-derived windows); the Blender clock, curve-track, declaration, matrix
clock, property, native-package and quaternion-skin tests now admit clocked clips without a duration, each with a
control (an authored duration still wins without a window row; a window beyond Float32 time still drops or refuses);
explicit `BlendClockWindowIntegrationTests` plays a saved Loop clip and a saved Clamp clip without a duration against
`ScenePoseEvaluator` inside their 1.5-second windows, away from the Loop wrap, with a swapped-clip control.

**Animated skin weights within Float32 tolerance of one.** Blender's armature modifier divides each vertex's
deformation by its total bone weight s (deformed position = source position / s in armature space), while the source
applies the stored weights. The repository asserted this only in row text until now; the explicit
`BlendSkinWeightNormalizationIntegrationTests` measures it on a raw bpy armature (sums 0.5, 0.25 + 0.25, 1 - 1e-6 and 1,
against `ScenePoseEvaluator` on the normalized weights, with the stored-weight and rest-blend alternatives as controls)
and through the writer at the admitted two-lane boundary s = 1 - 2^-16 (a vertex 30 units from the origin moves about
4.6e-4, measurably). `BlendAnimationSkinAdmission` now admits a vertex when |s - 1| is at most 2^-17 (64 Float32 ulps of
1.0) per positive lane, counting at most 32 lanes (so never more than 2^-12); deliberate partial weights such as 0.5
keep the existing refusal text. Each affected primitive gets a `skin/weightNormalization` row
(`weights-armature-normalized`, Approximated) whose bound is the relative armature-space position change |1 - 1/s|
(maximum 2^-12 / (1 - 2^-12)), independent of the pose. The importer applies the same tolerance to the same sequential
float64 sum. Weights are written unchanged.

## Signed engine lanes and welded seam copies

This supersedes, for one case, the statements above that animated skin weights are written unchanged and that a
negative weight refuses. The scale-relative implementation is verified at **e50a1d9**: Core **17/17**, GLB **25/25**,
and Blender **62/62** focused cases pass, including rendered-corner framing, layer visibility and legacy API calls.
Release builds pass with no changed-file diagnostic. Receipts are `SignedAllowanceCoreBuild02/Tests02`,
`SignedAllowanceMediaBuild01/Tests01` (unchanged runtime **b4f83c8**) and `SignedAllowanceBlenderBuild02/Tests02`
under the existing `TestOutput/archive-waveform-20260914/` directory. These synthetic/package checks do not establish
new private-corpus or saved-Blender acceptance. AWE's pin and consumer checks are recorded in WORKING-STATE.

Console FNV skins store three binary16 weights and a fourth half the X360 engine never reads: its skinning shaders
derive the fourth weight as 1 - ((w0 + w1) + w2) on the stored slot-3 bone. The BMT reader now types those engine lanes
on X360 reads (PS3 keeps the stored lanes until its shaders are examined), so a document can carry a negative fourth
lane of up to 3.662e-4 on a joint the vertex does not otherwise use. `SceneSkinInfluences` documents signed weights as
valid; neither a Blender vertex group nor a glTF weight can hold one.

- **Admission (Blender, unchanged tolerance).** A vertex is admitted exactly as before, except that a negative weight on a
  joint none of its positive lanes uses is a signed lane rather than a refusal. It counts in the vertex's sum like any
  other lane, so the lane is admitted only where the source lanes, signed lane included, already sum to one within the
  unchanged 2^-17 per positive lane. A vertex such as (0.6, 0.5, -1e-4) keeps the "must sum exactly" refusal, and a
  negative weight on a joint that also has a positive lane keeps the clamping refusal.
- **Lowering at the emission site.** `BlendSkinLaneLowering` computes, once per document and deterministically, the
  lanes the package writes: an admitted signed lane is written as weight 0 on its own joint and each positive lane w as
  `(float)(w / P)` (P the binary64 positive sum). The mapper writes these lanes; `BlendAnimationSkinAdmission`, the
  welding validation, the `skin/weightSum` row and the normalization row all read the same written lanes, and the
  importer applies its unchanged tolerance to them. It applies in the static path too, so the importer's clamp no
  longer meets an admitted signed lane. It still meets the negative lanes the lowering does not admit (a negative weight
  on a joint that also has a positive lane, or a signed vertex whose lanes miss one): an animated package refuses such a
  primitive, but a static package writes its lanes as stored and the importer clamps and records them, as before.
- **Welded copies.** Where two partitions share a point, they store identical w0..w2 on identical joints but can name
  different bones for the derived lane (merged into a stored lane in one partition, not in the other). A copy whose
  per-joint weights differ from its point's first copy only by one weight of at most 3 x 2^-13 moved between two joints
  takes the first copy's written lanes. 3 x 2^-13 is the engine residual's measured quantum: every one of the 1,509 X360
  seam points whose copies place r on different bones, and every negative residual in the X360 corpus, has |r| at most
  3 x 2^-13. (A first draft used 1/255, which nothing but the engine form supported; the Blender path writes Float32, so
  it has no eight-bit weight step.) Every other difference keeps the existing welding refusal, including a larger
  transfer, a zero-weight lane on another joint and reordered lanes.
- **Measured displacement.** Core's `SceneSkinLaneDisplacement` measures |p(source lanes) - p(written lanes)| through
  `ScenePoseEvaluator` joint matrices, run on a pose proxy (same hierarchy, local transforms, skins and clips; primitives
  replaced so the legacy validation, which rejects signed weights, reader units and bases, accepts it). Blender measures
  at the rest pose and every 1/32 s frame and channel key time of each written clip, dividing by the written sum; the
  `skin/laneLowering` row (`skin-weights-signed-engine-lane`, or `skin-weights-welded-lane-choice` when only copies
  changed) is Approximated within the allowance and Degraded above it or when nothing could be measured, never
  refused.
- **Scale-relative allowance (owner ruling 2026-09-27).** The allowance of the posed displacement is 2^-11 of the
  model's rest extent, about 0.94 px (exactly 0.9375 px) when the model fills a 1,920 px frame, in both writers; it
  replaced the absolute 0.5 mm, which Degraded 12 of 55 lowered primitives in the 14-model X360 corpus sample (8 of the
  14 models, up to 1.69 mm on deathclaw_mother) although every one of them stays within 3.4e-4 of its model's extent.
  Under 2^-11 all 55 are Approximated in both writers, and they would be under 2^-11 of each primitive's own extent too
  (worst 3.5e-4, nv_centaur_evolved), so the choice of extent changes no corpus outcome
  (BMT `TestOutput/owner-rulings-20260927/signed-lane-allowance/measurement/extent_ratio_census.py`).
  The model's rest extent is Core's `SceneSkinLaneEvidence.ModelRestExtent`: the bounding-box diagonal at the rest pose
  of the rendered corners of every render-purpose primitive that frames the model, skinned nodes through their palette with the
  document's own lanes, rigid nodes through their world matrix. GLB uses rendering triangle indices; Blender uses
  authored polygon corners when present and rendering triangles otherwise. Unreferenced stored positions never enlarge
  the allowance. Each writer says what frames the model, because an
  extent over geometry the writer does not show would overstate the allowance (a hidden marker 10 m from a 1.4 m
  creature would turn a 4.07 px displacement into a reported 0.52 px). The GLB frames what it draws in its default
  scene (`ModelGltfSignedLanes.DefaultSceneDraws`: reached from the default scene through the layer plan, with a mesh
  the draw selection keeps, so not a Helper, Marker, Collision or NoDraw node and not in a default-off layer). Blender
  frames what the package shows (`BlendSkinLaneDisplacement.Frames`): the importer creates every node, whatever scene
  lists it, and hides the layer collections the selection does not show (`BlendLayerVisibility` restates
  `import_model.py`'s collection rule); NoDraw nodes and primitives whose material culls both faces, which the importer
  hides whenever node visibility is animated, are left out on the conservative side. The ratio does not depend on the
  output scale or the source units, which scale the displacement and the extent alike, so a small model is held to a
  proportionally smaller displacement than half a millimeter. The row text states the model's rest extent and what it
  covers (the GLB's default scene, or what the package shows in its one Blender scene under the layer selection), the
  displacement as a fraction of it and in pixels of a 1,920 px frame, and the primitive's own skinned rest extent. A row
  whose displacement could not be measured has no extent and states an allowance of 0 m.
- **No clip: the moved weight is the bound.** When no clip is written (a static document, a mesh converted without the
  KF files that pose it, or a package without native animation), the rest pose is the only pose measured, and there
  r (p_z - p) is near zero by construction whatever r is, while the armature can be posed in Blender. A rest-pose
  distance would claim about 0 m for any signed lane, an authored -0.1 included. So the row's bound is then the skin
  weight moved between joints (per vertex, the larger of the summed increases and decreases from the source lanes applied
  as stored to the written lanes divided by their sum) against the writer's weight bound of 1/255, the design's
  "|r| (weight)" rule. At any pose a vertex moves by at most that weight times the largest distance between the
  positions its joints' matrices give it; the text states that figure at the primitive's rest extent. The rest-pose
  distance is still stated, and a rest-pose distance above 0.5 mm (a bind that is not the rest pose) makes the row
  Degraded. The engine residual (at most 3 x 2^-13) is Approximated; an authored -0.1 lane is Degraded. This static
  rule, the absolute 0.5 mm rest-pose check included, is unchanged by the scale-relative allowance above.
- **Bind measurements read the written lanes.** The static near-rigid bind projection (`BlendBindProjectionAnalysis`)
  and the helper decomposition's rest residual (`BlendBindAnalysis`) measure the lanes the package writes, so an admitted
  signed lane no longer makes the projection unmeasurable, and the projection error is that of the lanes Blender deforms
  with; the lowering's own displacement stays in the `skin/laneLowering` row.
- **GLB, its own rules.** `ModelGltfGeometry` keeps every slot: a signed lane becomes weight 0 in its own slot and the
  positive lanes are divided by their sum. The original-sum row measures the signed sum, and a new
  `geometry/skin-weights-signed-lane` row (`geometry.skin-weights-signed-lane`) bounds the displacement, measured once at
  admission (`ModelGltfSignedLanes`, stored on the plan for application) at the rest pose and every key time and 1/64 s
  of each clip, with the written weights applied as stored, against the same scale-relative allowance (its own
  constant). glTF has no welding. A document without a clip takes the same moved-weight bound as Blender's, against the
  GLB's weight bound of 1/255.

Tests: `SceneSkinLaneDisplacementTests` (Core, an analytic rig: |r| x lever exactly, x100 with the lever, the division
as the destination's, the legacy evaluator refusing the document outright, the model extent covering a translated rigid
render primitive but not a collision one, a writer's framing narrowing the extent and the work, a scaled skinned node
placed by its palette alone and a rotated rigid node in row-vector order); `BlendSkinSignedLaneTests` (the flag's
vertex-44 halves admitted, written lowered, the row exact at 3 x 2^-13 m and x100 Degraded; the allowance relative to
the model's extent: 7.32e-4 m Approximated on a large model and Degraded on a small one, 3.66e-4 m Degraded on the
small one, and a small skinned primitive beside a large rigid one Approximated; the same outcomes at root scales 2, 0.5
and 0.0142875; the extent over what the package shows: a rigid triangle in a default-off layer or on a NoDraw node left
out, in a default-on or explicitly selected layer or a second scene counted; the stored reading, a signed lane whose sum
misses one, and a negative lane on a used joint still refuse; the positive-residual vector exact; seam copies chosen at
2^-12 and at the 3 x 2^-13 threshold, and refused 2^-16 above it and at 0.01; a static document bound by the moved
weight, Approximated for the engine residual and Degraded for an authored -0.1 lane, and Degraded for a 0.6 mm rest-pose
distance a relative check would admit; an unmeasured row stating 0 m); `BlendLayerVisibilityTests` (nested, shared and
inherited layer memberships under the Default, All and Explicit selections);
`BlendBindProjectionTests.MeasuresTheWrittenLanesOfAnAdmittedSignedLane`; `ModelGltfSignedLaneTests` (lowered lanes, the
unmeasured row stating 0 m, the supplied bound against the model's extent with the extent, scale and lever as controls,
admission measuring the clip, the same four relative-allowance cases through admission, the extent over what the default
scene draws (NoDraw and Marker nodes, a default-off layer and a second scene left out, a default-on layer counted),
static documents bound by the moved weight with the absolute rest-pose check kept).

## Erased cubic handle ordinates (gate 1b gap, unbuilt)

This supersedes the statement that every native channel refuses a collapsed handle ordinate. It is written but not yet
built or run.

Blender stores each FREE handle as a Float32 (frame, value) pair. For a cubic span of Δ seconds the ordinate of a key's
handle is the key plus derivative × Δ/3. When that displacement is at most half the Float32 spacing of the key in its
direction, Blender's own Float32 rounding stores the key itself whatever derivative is supplied, so no writer can store
anything closer to the exact handle. The writer used to refuse the whole document there ("A source cubic handle cannot
retain its nonzero displacement in native Float32 coordinates"); the slice-10 gate refused 11 samples (9 documents) on it.

- `BlendAnimationNativeOrdinates.Flatten` runs inside `BlendAnimationCurves.LowerNative`, after
  `BlendAnimationCubicBridges`, once after either the clocked or the source branch. Admission and the package mapper both
  lower through it, so admission validates exactly the buffers the package writes. The selection is the validator's own
  arithmetic on active CUBICSPLINE spans: derivative != 0 and (float)(value + derivative × seconds) == value, with
  seconds = ±((double)t[k+1] - t[k]) / 3. Those derivatives are written as +0. Source buffers are never mutated
  (copy-on-write), and a curve without an erased ordinate keeps its value buffer by reference, so packages without one
  are byte-identical to before.
- The saved Blender curve is numerically identical to the one Blender would store from the nonzero derivative (a signed
  zero may differ); only the package derivative and the former refusal change.
- Each affected curve gets one `animation/{domain}/{track}/{component}/native-ordinates` row (`animation-native-ordinates`,
  Approximated). Its bound is the removed Bezier control displacement in units of its key's Float32 spacing in the
  displacement's direction: declared maximum 0.5 + 2^-29, observed as an outward interval bound. The 2^-29 is the
  binary64 tie allowance: the validator rounds the sum to binary64 (whose spacing near the key is 2^-29 of the Float32
  spacing) before Float32, so a displacement up to 2^-30 of the spacing above one half can round to the exact Float32
  midpoint and tie to an even key (value 1.0 is erased at 0.5 + 8.9e-10). By the Bernstein convex hull the curve moves
  by at most 3/8 of the larger adjacent key spacing, plus the same tie allowance. The zeroed count appears only in the
  row text; a gate that needs it counts zero derivatives on active cubic spans in the package stream against an
  independent replica rather than parsing the text.
- A zeroed ordinate above that maximum throws. That cannot happen under IEEE round-to-nearest and guards a future
  predicate change. `BlendAnimationNativeCurve`'s collapse clauses stay as internal assertions of the writer contract.
- The importer keeps refusing a package that still carries such a derivative ("was not zeroed and reported by the
  writer"). Its predicate is now the C# one (derivative != 0 and the Float32 handle equals its key) instead of its
  former binary64 inequality, which was laxer when the displacement was under half a binary64 ULP of the key. The two
  agree bit for bit only because 32 FPS is a power of two (seconds × 32 and derivative / 32 are exact scalings); a frame
  rate that is not a power of two would desynchronize them.
- Clocked matrix curves keep their earlier rule (next section): the same predicate, charged to the 1e-6 matrix budget
  before bridging and reported inside their `clock-retiming` row, so this pass finds nothing further there and adds no
  `native-ordinates` row. Unclocked matrix curves and every other channel are flattened here without a budget; each
  removal is bounded by the row above.
- **Remaining refusal path (owner decision).** Because of that rule, an erased ordinate can still refuse the whole
  document: when its charge (half a Float32 spacing of its key, so at most about 2^-24 = 6e-8 in the matrix's units of
  max(1, key magnitude)) pushes a clocked matrix curve's shared source, clock and tangent aggregate over 1e-6, which
  needs a curve already within about 6e-8 of that budget, `BlendAnimationMatrixNativePrecision.Apply` throws
  ("Native matrix tangent conversion exceeds the aggregate source and clock component-error allowance"), where the same
  ordinate on an unclocked matrix or any other channel is zeroed and reported. The rule predates this change and is
  encoded by `BlendMatrixNativePrecisionTests` (`ExhaustedAggregateBudgetRefusesBeforeMutation`,
  `LargeCollapsedDisplacementMustSatisfyTheDeclaredDomain`). Closing it means applying the generic zero-and-report rule
  to clocked matrix curves and no longer charging the budget; it is a follow-up for the owner to rule on, not part of
  this change.
- The GLB writer is unchanged: CUBICSPLINE tangents are stored directly and have no erased-ordinate rule.

The design measured the refused gate documents without this change (not re-run here): 440 erased ordinates on 303 spans.
274 are one-ULP Gamebryo counter-warp steps whose handles sit at 0.3395 of the key spacing, 158 are B-spline derivatives
that are exactly zero in exact rational arithmetic (binary64 noise, so zeroing makes them exact), and 8 are genuine small
slopes. The worst curve change was 5.84e-9 (0.098 of a key spacing), below Blender's own Float32 evaluation error on the
same stored spans.

Tests: `BlendNativeOrdinateTests` (the one-ULP span with a doubled-derivative control; a 4,096-derivative sweep over five
keys, two spans and both handle sides whose zeroed set equals the unchanged validator's refused set; five tie-window
vectors above 0.5 + 2^-52 with a one-ULP-farther control; symmetric B-spline noise whose expected set is a test-local
restatement of the validator over production's own source lowering, with an asymmetric control; borrowed source
buffers; inactive LINEAR spans, with an all-cubic control; the row; the pillbox span retimed by a frequency-1 Clamp
clock on the clip and on the track, the branch every refused gate sample takes, with a doubled-derivative control; an
unclocked Granny 2 matrix whose one erased ordinate is zeroed and reported, with a surviving control; and the same
matrix clocked, whose ordinate is zeroed and charged once in its `clock-retiming` row with no `native-ordinates` row);
`BlendNativeAnimationPackageTests.CollapsedNativeCubicHandleTimeBridgesLinearButAnErasedValueIsZeroedAndReported`
(value 1e7, tangent 0.1, with a tangent-3.1 control); and two importer tests in `Python/test_numeric_animation.py` over
the same sweep and tie vectors, pinning the same erased count (9,876).

## Camera-facing nodes under animation (gate 1b billboards gap, phase 1, unbuilt)

This supersedes the statement that camera-dependent presentation needs destination-specific conversion. It is written but
not yet built or run. Design: BMT `TestOutput/gate1b-gap-designs-20260927/billboards/DESIGN.md`, with every correction in
its `CHALLENGE.md` and the review fixes recorded in `TestOutput/gap-impl-20260927/billboards/IMPLEMENTATION.md`.

The slice-10 gate refused 7 Blender packages with "Animation 0 declares Euler rotation, property or per-target morph tracks
that cannot be published: Camera-dependent node presentation requires separate Blender animation qualification". Two
blanket writer rules (any node curve on a billboard or presentation node; any animated transform under one, in
`RequireNativeAncestry`) and their importer mirrors (`_animation_transform_ancestry` and "Numeric animation does not admit
camera-dependent node presentation.") protected two implementation facts: a billboard's pivot residual lived in its
children's `matrix_parent_inverse`, which an animated child's rest keys replaced with identity, and the anchor overwrote
the node object's `location`, which a Translation F-curve replaced. Both rules and both mirrors are removed.

**Structure** (every package version, static packages included; no switch). A camera-facing node (a typed billboard, or a
legacy presentation billboard other than None) becomes:

- the controller `<name>`: `mt_node_index`, `mt_billboard` / `mt_presentation`, the exact source transform, every action
  and NLA track, and never a constraint or geometry. It is never the single mesh object: its primitives are separate
  objects, so no object carries `mt_primitive_index` without the node's `mt_node_index`. A camera-facing node without
  authored TRS keeps the v2/v3 decomposition in every version, v4 included (location, rotation and scale from the local
  matrix; any shear residual on the pivot empty below), because its facing constraint must see an unsheared basis:
  Blender's `COPY_ROTATION` and `TRACK_TO` rebuild the owner from location, rotation and size and would drop a shear, and
  `DAMPED_TRACK` and `LOCKED_TRACK` would read their axes from it. So adding a clip to a document never changes how a
  camera-facing node's static geometry is built;
- the presentation child `<name>.mt_facing` (`mt_facing_node_index`): identity parent inverse, location, rotation and
  scale; it carries the `mt_billboard*` constraints, `mt_billboard_constraint` and `mt_billboard_raw_mode`. A nonzero
  document-space anchor (`SceneBillboard.Anchor`, "the document-coordinate offset from the sampled node origin") is its
  first constraint, `mt_billboard_anchor`: a `COPY_LOCATION` with `use_offset`, owner and target space `CUSTOM` with
  `mt_root` as the space object, toward the empty `<name>.mt_anchor` (`mt_anchor_node_index`) placed under `mt_root` at the
  anchor. In the document frame the child lands at the node's sampled origin plus the anchor whatever the node's or its
  ancestors' animated rotation, scale or shear, or an ancestor's facing, and its orientation is untouched; the facing
  constraint follows. No basis is inverted, so no offset is solved through a sheared or animated frame;
- when the node's children must compose with a nonidentity `residual @ Translation(-pivot)`, a constant pivot empty
  `<name>.mt_pivot` (`mt_pivot_node_index`) under the presentation child carries it as its own `matrix_parent_inverse`,
  which no action ever keys. The node's children and primitives hang under the pivot empty, or else under the
  presentation child, with an identity parent inverse (or, in v4, their own local matrix).

A v4 node without authored TRS that is not camera-facing stores its complete local matrix in its parent inverse; the
`transform` row reports it as `node-matrix` Converted, and a camera-facing one keeps the decomposition rows (the shear row
names the pivot empty). An identity parent inverse is not multiplied in, so a stored local matrix keeps its exact bits,
negative zeros included. A skin joint follows the node's attach object (the presentation child or the pivot empty of a
camera-facing node), which is the world the joint followed before the split. Rest keys for `matrix_parent_inverse` take the
object's actual stored value (`_animation_parent_inverse_rest`) instead of identity or `localMatrix`; for every existing
package the values are unchanged.

A complete-matrix track on a camera-facing node without TRS is admitted only when every key keeps the rest basis, so it is
its translation lanes and nothing else: the importer keys the decomposed controller's `location` from lanes M41..M43
(`_matrix_keys_location`) and keeps its rotation, scale and parent inverse at their stored rests
(`animation-matrix-location` row). Keying `matrix_parent_inverse` there would apply the shear residual twice. The writer
writes those tracks' non-translation lanes as the exact rest bits (`BlendAnimationPresentationAdmission.Pin`, applied by
`Validate` and the package mapper to the same lowered buffer): the lowering samples inserted times through
`Matrix4x4.Lerp`, whose (1 - t) a + t b form can round an equal pair off by one ulp, and the importer re-checks those lanes
with exact equality.

Blender evaluates `parent world @ matrix_parent_inverse @ matrix_basis(animated)`, then the object's constraints, and a
child reads the constrained world. So the controller's evaluated world is the source pose whatever the camera, the
constraints on the presentation child take the animated world as their input, and descendants read the constrained world.
For a NIF source, that the engine uses the same order (interpolated local transform, world transform, `NiBillboardNode`
facing, descendants) is **[inferred]** from symbol names and the RE-17 finding that interpolators write the local
transform; it is not read from code (RE-25 Q1). For any other source, legacy presentation billboards included, the engine
order is not established.

**Admission.** `BlendAnimationPresentationAdmission` is built once per document by `BlendAnimationAdmission.Validate`,
`BlendAdmission.AddAnimationRows` and `BlenderPackageAnimationMapper.Map`, and `BlendAnimationAdmission.Unsupported` returns
its reason only when the clip has no ordinary reason, so admission, the rows and the manifest classify every clip alike
and a clip the base admission already dropped or refused keeps that outcome and reason. One typed refusal remains, and
`Validate` throws it for the whole export on an otherwise admissible clip whatever its track kinds (never a Dropped clip):
a complete-matrix track or post-transform that changes a camera-facing node's own linear basis. Keys that keep the rest
basis are admitted: Core's `SceneBillboardAnimationAdmission.PreservesBasis` (now public and shared with the preview
workspace) for a matrix track, `IsTranslation` for a post-transform. The importer repeats it on the packaged buffers
(`_animation_presentation_check`) with the C# message verbatim, and it is the importer's only camera-facing refusal.

Closed rather than refused: sky and flipbook presentation (metadata only in Blender, so animating their node loses
nothing), the pivot residual (the pivot empty), basis-preserving matrix keys, and the anchor under any animated basis (the
document-space constraint). A basis change over a locked track, or a rotation under a facing constraint, is published and
reported per clip (next list), not refused; the base published those on ancestors, and refusing them now would be a new
refusal. None of the 8 animated-billboard gate samples reaches the refusal. The skin ancestry refusal through a
camera-facing node is unchanged.

**Fidelity rows** (Blender writer only; the GLB writer is unchanged):

- every Degraded `billboard` row (`billboard-unresolved`, `billboard-approximated`) carries the bound
  ("card orientation versus a camera-facing card", degrees, maximum 180, established 180): the hypothesis-free worst case
  of a card that does not reproduce its source facing. The text says it is not visually lossless until the facing
  function is read (RE-25) and mapped;
- `presentation/animation-order` (`billboard-animation-order`, Metadata) is emitted per camera-facing node only when the
  importer may build a facing constraint for it (`BlendBillboardConstraints.EmitsConstraint`; a locked axis on a singular
  world is `Undetermined` and counts) and native animation is packaged. It states the construction's order and qualifies
  the engine order by source as above. No NIF billboard emits a constraint today, so no NIF package carries it;
- `animation/camera-facing/<node>` (`billboard-animated-basis`, Degraded, the same 180-degree bound) per admitted clip and
  constrained camera-facing node that the clip reaches with rotation (on the node or an ancestor: a quaternion or Euler
  track not held at the rest rotation, a basis-changing matrix, a non-translation post-transform) or with a non-uniform
  scale on a strict ancestor. Value-based: a track held at the rest rotation (Euler within 1e-6 radians, since the
  composed Euler angles and the authored quaternion are two Float32 encodings), uniform scale, and the node's own
  non-uniform scale (it scales the card along the node's own axes and cannot move a document lock axis off its node axis)
  report nothing. The text says what the constraint does with the animated basis: a replacing constraint (legacy
  billboards, typed `COPY_ROTATION` and `TRACK_TO`) overrides the rotation, so the track does not turn the card in
  Blender; a locked track turns its rest-mapped lock axis with the node (a node-local reading of an axis the source
  declares in document coordinates); a damped track tracks on top of it. Whether the source composes a pre-facing
  rotation or scale with its facing is not established (RE-25 Q2 for NIF; not studied elsewhere);
- `billboard/anchor` (`billboard-anchor-constraint`, Converted) for a nonzero anchor, naming the constraint.

Not fixed here: the camera facing of NIF billboards (no NIF billboard has a constraint; phase 2 and RE-25 own it, so the
5 packages this publishes are not visually lossless); the locked axis's source frame and the pre-facing composition
(phase 2, before `Front`/`Up` are populated for NIF); 0052/0162 (they move to the `SceneClockMap` rounding-budget gap);
0198 (the Xbox 360 Squad policy); skins with camera-facing ancestry.

Tests: `BlendBillboardAnimationTests` (the consoledamage and spacedome shapes admitted and packaged, with the Degraded
bound; the order row qualified by source, with a static and an unconstrained control; a matrix child under a pivoted
billboard; every basis change over an anchored billboard admitted with its anchor row; locked tracks and replacing
constraints reported per clip, with held-rotation, own-scale, uniform, translation and front-axis controls; basis-preserving
matrix keys on sheared and unsheared TRS-less camera-facing nodes keying the controller location, with basis-changing and
non-facing controls; the refusal never dropping a clip; a clip dropped for another reason keeping it; a sky node animating;
the constraint mirror against the shared `Python/billboard_constraint_vectors.json`; the importer's only camera-facing
refusal message; the exact rest lanes written by `Pin`); `BlendMatrixAnimationTests.MatrixUnderCameraAncestorIsPublishedButNotOnTheCameraFacingNode`;
and in `Python/test_numeric_animation.py` the controller / presentation child / pivot empty / anchor structure, a sheared
anchored v2 billboard, the v4 sheared camera-facing decomposition, the location-keyed matrix channel, the constraint
builders over the shared vectors, the constraint placement, the stored-value rest keys, and the importer's admission of the
corpus shapes (the spacedome child under a billboard included) and its one refusal.

## Matrix clocks and native key retention — f94ecde

Core `SceneMatrixComponentConversion.LowerWindow` converts the reached signed
source hull while preserving all sixteen affine components and the original
PreviousKey, NextKey, LinearClamped, LinearExtrapolatedEnd and QuadraticGranny2
policies. `SceneClockConversion.RetimeSegments` retains outgoing LINEAR overrides
inside cubic buffers, including adjacent-Float32 bridges, through the existing
clock kernel. Ordinary GLB calls retain their previous uniform-policy behavior.
The original clocks, matrix selector and source keys remain metadata. Explicit
playback duration is required; missing windows retain the existing omission policy.

The source polynomial certificate remains per component/per span. Matrix-clock
conversion additionally shares one **1e-6 local-component allowance normalized
by max(1, lowered source key magnitude)** among source conversion, clock error
and bounded collapsed native Y-handle conversion. A tangent erased by native
ordinate rounding may become zero only after its complete-span Bernstein control
displacement is charged. This budget charge is the matrix-clock exception; every other
channel zeroes erased ordinates under the generic rule in "Erased cubic handle ordinates"
above. Other components and curvature remain unchanged; exhausted
budgets and collapsed native X coordinates still refuse. Native runtime arithmetic,
remaining storage rounding and world-transform amplification are separate limits.

Closely spaced clock boundary keys exposed a native importer defect:
`FCurve.update()` deduplicates keys and recalculates handles. The importer already
supplies sorted keys and explicit free handles, so it now preserves those buffers
without that operation. This matches [Blender 5.1's update implementation](https://github.com/blender/blender/blob/v5.1.0/source/blender/makesrna/intern/rna_fcurve.cc#L697-L705).
The saved-file fixture asserts retained key counts, Float32 times and values,
then compares actual evaluated affine matrices and parented mesh vertices.

Executed checks at **f94ecde2206fbc866725e934ebba33f175747fad**, using existing
restore assets and the default 4 GiB admission:

- `MatrixClockBlenderBuild05` / `BlenderTests05`: Release passes with six existing
  warnings, zero errors; **541 portable cases pass**, 13 explicit cases excluded.
- `MatrixClockCoreBuild02` / `CoreTests02`: Release passes (40 recorded warnings,
  zero errors), **57 focused cases pass**. Warning totals depend on which unchanged
  dependencies rebuild; this is not a diagnostic-cleanup claim.
- `MatrixClockMediaBuild01` / `MediaTests01`: Release passes (79 existing warnings,
  zero errors), **688 GLB/glTF regressions pass**.
- `MatrixClockHeadless05`: actual Blender 5.1 save/reopen checks **30 poses** across
  clips 0→1→0, parent/child clocks, shear, singular matrices and rest restoration.
  Maximum local-matrix error **0.000000357627869**, identity-basis error **0** and
  source-unit world-vertex distance **0.000000753945756**. The unchanged limits are
  0.0005 / 0.000001 / 0.002 respectively.
- `MatrixClockNativeRegression01`: both existing unclocked affine-matrix and numeric
  clock saved-file tests pass. The latter retains its 36-pose observations.

The earlier failures remain recorded: Tests01 passed 521 and failed eleven (eight
incorrect first-key assertions and three unreachable-knot collisions). Tests02
passed 531 and failed one collapsed native ordinate. Headless01/02 refused before
Blender launch. The certified tangent conversion passed all 540 then-current
portable cases, but Headless03/04 measured matrix error 0.0707980394 and vertex
distance 0.192765668. A matching portable fixture isolated the importer mutation
(maximum serialized-component error 0.000000097602606); removing the destructive
update produced the final native result. No fixture or fidelity limit was relaxed.
Initial private cancellation-parameter ordering diagnostics were repaired.

Implementation commits: **8a72716 / ebd6e0d / 2bc4441 / 7b9f607 / 702083f /
f94ecde**. AWE adoption **05adb60** pins the exact verified source; consumer
checks are recorded in WORKING-STATE and AWE's `docs/shared-animation-adoption.md`.
This shared synthetic fixture does not establish new game-reader/private-corpus
or viewport parity. Squad, property bindings and broader migration/release gates
remain outstanding. All six milestones and TB1–TB6 remain active.

## Preceding shared clock conversion — 1f8a898 / 5235a18 / fa6576e

The existing GLB clock algorithms now live in Core `Models/Export/SceneClock*`
and `SceneLoweredCurve`, with source derivative precision in `SceneSourceTangentBounds`.
Media's old helper APIs are thin delegates; GLB retains its existing key/channel
budgets. Blender directly uses the same implementation without referencing GLB.

Numeric transform, independent Euler and morph channels now retime through
clip/controller clocks over an **explicit `DurationSeconds` playback window**.
Negative and zero frequencies, signed source keys, clamp/reverse/loop, nested
Float32 mapping, exact STEP transitions and the final composed-clock value are
preserved. Each clock's five original fields remain metadata. Loop declarations
do not cause unbounded native actions or infer a playback period.

Sampling policy, angular error and destination unit-knot requirements are separate.
Blender interpolates raw converted quaternion components; inserted cubic knots
are not normalized or given spherical semantics. The actual ordinary quaternion
conversion bound is available through `SceneQuaternionComponentConversion.Analyze`.
Numeric helpers accept signed source times; document validation still requires
an explicit source clock. Prior Hermite/TBC, spline, Gamebryo or quaternion
conversion error is charged before clock error. Numeric channels use one fixed
lowered-key-magnitude denominator; rotation uses degrees. Retiming has a separate
two-Float32-ULP key-placement bound. Native handle/storage/runtime arithmetic and
world-space amplification remain separate from these certificates.

At this preceding checkpoint, matrix clocks were unsupported pending
per-segment integration; the matrix section above supersedes that limitation. Missing playback duration retains whole-clip Dropped rows
for legacy clips and refusal for unsupported typed collections. Ordinary unclocked
matrix behavior is unchanged. Shared's bounded working arrays and Blender's
numeric/native payload checks apply before publication.

Executed checks (default 4 GiB admission, existing restore assets):

- `SharedClockBuild03` at **fa6576e**: Release passes, six existing warnings,
  zero errors. `SharedClockTests03`: **514 pass**, 12 explicit tests excluded.
- `SharedClockCoreBuild01` / `CoreTests01` at runtime **5235a18**: Release passes,
  45 existing warnings; **39 focused cases pass**, including new raw-component,
  signed-domain, nested-rounding, boundary, budget and cancellation checks.
- `SharedClockMediaBuild01` / `MediaTests01` at **5235a18**: Release passes,
  79 existing warnings; **688 GLB/glTF regressions pass**. No changed-file warning.
- `SharedClockHeadless01` at **fa6576e**: actual Blender 5.1 save/reopen passes
  **36 poses** across clips 0→1→0, including parent/rest restoration, Hermite and
  Gamebryo clocks. Maxima: **0.000062038274 degrees**, **0.00000101327896** local
  matrix and **0.0000011920929** source-unit world-vertex components. Limits remain
  0.1 degrees / 0.003 / 0.005; no application GUI or GPU capture was used.

Initial portable runs passed 512 cases and failed two new legacy-omission tests:
Tests01 incorrectly expected exceptions; Tests02 incorrectly expected an empty
animation array instead of the established omitted field. **5235a18 / fa6576e**
correct those expectations; three new argument-guard diagnostics were also fixed.
These are retained failures, not suppressed cases or changes to omission policy.
Core/Media runtime is unchanged by the final test-only correction.

AWE adopts exact pin **fa6576ef90c1df4156bfc4479d4d41a559fe402f** in **141463a**.
Consumer results are recorded in `WORKING-STATE.md` and AWE's
`docs/shared-animation-adoption.md`; shared synthetic evidence does not establish
additional reader/private-corpus or native viewport coverage. Next: matrix clocks,
Squad and property bindings, retaining all existing migration and release gates.

## Gamebryo counter-warp conversion — 230fd5f / 3fd9525

Blender now retains unclocked `GamebryoCounterWarpedNlerp` rotation through native
raw component cubics. `SceneGamebryoComponentConversion` derives controls from
Shared's existing measured `SceneGamebryoSegments`; it does not duplicate the
engine formula, sample an FPS grid or substitute shortest-path interpolation.
Original times, unit keys and source signs remain unchanged. Singletons hold;
nonunit keyed fallback values remain metadata and do not replace keyed playback.

Shared's bounded interval proof certifies coefficient/derivative storage error
separately from the source sampler's Float32 radius and final normalization.
The combined angular allowance is 0.1 degrees. Native handle/evaluation arithmetic,
playback quantization and world-space amplification remain separate qualification.
Native raw-amplitude and aggregate payload limits still apply before allocation.
Near-zero/uncertifiable curves refuse export. This does not implement nested Squad,
controller clocks or engine matrix-amplitude behavior.

At runtime **230fd5f**, Core Release passes with 40 existing warnings and
`BlenderGamebryoCoreTests01` passes **70 cases**, including 13 new conversion cases.
`BlenderGamebryoHeadless01` saves/reopens an actual Blender 5.1 scene and compares
**36 poses** across clips 0→1→0. Measured maxima: **0.0000879013769 degrees** and
**0.00000208616257** for both local-matrix and source-unit world-vertex components.
Unchanged fixture limits are 0.1 degrees / 0.003 / 0.005 respectively.

`BlenderGamebryoTests01` passed 503 cases with one test expectation failure: the
legacy unsupported fixture now uses a controller clock, producing both clip and
clock fidelity rows. Test-only **3fd9525** checks both rows without weakening
whole-clip refusal. `BlenderGamebryoBuild02` passes Release (six existing warnings)
and `BlenderGamebryoTests02` passes **504 cases** (11 explicit excluded). No changed
production file reports a new warning. The saved-file/Core evidence remains at
its unchanged runtime **230fd5f**. AWE adoption is recorded in its
`docs/shared-animation-adoption.md`; this shared fixture is not reader/corpus parity.

## Cubic and Hermite quaternion curves — 9358706 / 4aac875

Native actions now retain ordinary CubicSpline and Hermite rotation curves without
hemisphere adjustment or normalization of their polynomial coefficients. Existing
scene validation still requires unit key values, at least two CubicSpline keys and
rejects component-TBC rotation tracks. Hermite singletons remain held. This does not
substitute component interpolation for Gamebryo counter-warped rotation or Squad.

Core shares the B-spline interval/norm proof with the new polynomial admission.
Cubic coefficients remain unchanged; Hermite uses the existing tangent-unit
converter. Its continuous angular certificate includes Float32 derivative storage
and exact source-key duration, with a 0.1-degree limit and bounded proof work.
The certificate excludes source/native evaluation, Bezier handle rounding and
world-space amplification. Native raw amplitudes must remain within [1/8, 8];
output budgets are checked before allocation. Source declarations and ordinals
remain metadata. Unsupported conditioning refuses rather than flattening a curve.

At **4aac875**, `BlenderPolynomialBuild02` passes Release with six existing warnings;
`BlenderPolynomialTests02` passes **499 portable cases** (ten explicit excluded).
`BlenderPolynomialCoreBuild01` passes with 40 existing warnings, no changed-file
warnings; `BlenderPolynomialCoreTests01` passes **65 cases**, including previous
B-spline admission, source conversion and scene-validation contracts.
`BlenderPolynomialHeadless01` saves/reopens an actual Blender 5.1 file and compares
**36 poses**, switching clips 0→1→0. Measured maxima: **0.0000606600017 degrees**,
**0.0000012665987 local-matrix components**, **0.00000166893005 source-unit world
vertex components**. Limits remain 0.1 degrees / 0.003 / 0.005 respectively.
These are fixture observations, not universal native-runtime error guarantees.

The first portable run is retained: **491 passed / 13 failed** because new fixtures
used nonunit keys, a singleton cubic and component-TBC rotation, contrary to
existing structural contracts. **4aac875** corrects the implementation scope and
fixtures without weakening those contracts. The new test-helper warning was
repaired. No Python implementation changed; its preceding 37-case result remains
historical rather than a new execution. AWE adopts the exact verified commit;
its acceptance record is `docs/shared-animation-adoption.md` in that application.

## Animated point correspondence — 9e3153f / c092531

Animated skins now reuse the writer's native point-identity welding. A shared
source point must have exactly matching base positions, stored relative/absolute
morph positions and complete ordered joint/weight lanes. Zero-weight lane
identities are retained. UVs, normals and other corner attributes may differ;
distinct point IDs at coincident positions remain distinct. Sparse IDs and unused
point-domain size are retained without allocating by the largest ID. Incompatible
deformation refuses the export instead of averaging values or silently splitting
source points. Existing positive-weight normalization/duplicate-joint restrictions
remain in force; this does not qualify arbitrary source weight reinterpretation.

`BlendAnimationPointWelding` uses a cancellable four-pass radix traversal with
128 MiB maximum sorting arrays plus a 1 KiB histogram. Python independently checks
package extents and correspondence before clearing the scene. Its in-place pair
sort and sliced stream comparisons use at most 128 MiB retained control/source
arrays plus fixed batches; the existing process memory/time limits still apply.
Native geometry, morph and skin creation reuse the existing representative map.
The format catalog now describes implemented animation rather than its obsolete
static-only state. Topology reporting distinguishes actual welded geometry from
the declared source point domain, which can include unused identities.

`BlenderPointBuild02` passes Release (six existing warnings, no changed-file
warning), `BlenderPointTests02` passes **480 portable cases** (nine explicit cases
excluded), and **37 Python importer cases** pass. `BlenderPointHeadless02` passes
actual Blender 5.1 save/reopen: seven split vertices become five exact points,
UV seams and typed corner data survive, six positive influence lanes plus a zero
lane retain their group correspondence, and two morph instances remain independent.
The original source oracle matches **42 mesh pose observations** across clip order
0→1→0 within 0.003 source units, including affine binds and morph/skin composition.
This is a measured fixture bound, not universal native renderer qualification.

The first checks are retained: Tests01 passed 478 cases and exposed a position
exception expectation plus a real classification-order defect. Point mismatch
could encounter the legacy unsupported-weight route first; **c092531** moves
correspondence before it so conflicting deformation refuses. Headless01 saved and
reopened successfully but its readback used a display name instead of persisted
attribute identity. The repair resolves native names by source ordinal without
relaxing equality or pose tolerances. A new test-helper warning was also repaired.

AWE adoption **f74b871** pins **c092531**. Its portable and Windows checks are
recorded in AWE's `docs/shared-animation-adoption.md`. AWE ASE/OMT readers retain
point identities, but this shared fixture does not claim application-reader
coverage of point-indexed skins or broader private-corpus fidelity.

## B-spline component conversion — 7a366a9 / a2f28c1

Core owns `SceneBSplineComponentConversion` and `SceneBSplineTimeline`, extracted
from the existing GLB writer; Media delegates to them. Blender consumes the same
numeric implementation directly. Degree 0/1/2/3 becomes native held/linear/cubic
component curves. Float32 and signed Int16 control decoding, source domains,
independent Euler/morph channels and source descriptors are retained. The native
payload budget includes derived keys before allocation; the converter's separate
2,097,152-key maximum does not override Blender's smaller aggregate limits.

`SceneQuaternionBSplineAdmission` proves a positive norm and the normalized angular
error over whole source spans using bounded outward-rounded subdivision. Raw
amplitudes and signs survive conversion; no endpoint normalization or hemisphere
substitution changes the polynomial, except that the keys after a negative-dot
adjacent-Float32 LINEAR bridge (a Loop wrap) are negated with their tangents, as
"Quaternion sign continuity across Loop-wrap bridges" above describes. Unsafe,
insufficiently conditioned or uncertifiable curves refuse. The package's
`ComponentPolynomial` discriminator selects this interpretation without changing
ordinary quaternion paths. The importer checks actual Float32 Bezier controls over
whole spans against its qualified raw norm interval [1/8, 8], with bounded proof
work and depth, and admission now repeats that check on the same packaged keys
(`BlendAnimationQuaternionDomain`), so both refuse the same packages.

The component certificate includes stored Float32 values/derivatives and knot-time
displacement. Numeric error is bounded relative to max(1, the source control
magnitude), and normalized quaternion coefficient error is at most 0.1 degree.
Those bounds exclude native handle quantization, runtime interpolation/normalization,
source sampler rounding and downstream world-space amplification. The native
fixture below is measured qualification, not a universal bound for those costs.
Original control arrays remain in the source/exact dump; per-channel metadata
stores the degree, width, count, domain, encoding and quantization descriptor.

`BlenderSplineBuild01` passes Release with six existing warnings;
`BlenderSplineTests01` passes **471 portable cases**, with eight explicit cases
excluded. **30 Python importer cases** pass. `BlenderSplineHeadless01` passes an
actual Blender 5.1 save/reopen fixture: parented translation/scale/raw-quaternion
splines, clip order 1→2→1, duplicate labels, retained source indices/descriptors,
and 21 pose samples against Core. Its declared tolerances are 0.1 degree,
0.003 local-matrix and 0.005 world-position units.

`BlenderSplineCoreTests01` passes **eight quaternion admission cases**.
`BlenderSplineCoreBuild01` exposed one new test-helper analyzer warning; the
concrete-array repair is **a2f28c1** and Build02 passes with 45 existing warnings
(including five Core dependency warnings); no changed-file diagnostic remains.
`BlenderSplineMediaBuild01` passes with 79 existing warnings. The affected numeric,
quaternion, Euler, morph, property and clock regression selection passes **299
cases** in MediaTests02. MediaTests01 used an invalid test filter and executed no
cases; its receipt remains historical. Runtime binaries in those checks are from
**7a366a9**; **a2f28c1** changes only the Core test helper's parameter type.

AWE adoption **5b5997b** pins **a2f28c1**. Its current Granny reader does not yet
produce B-spline channels: this adopts the shared writer and preserves existing
reader behavior, not a claim of new Granny spline-reader coverage. Consumer checks
are recorded in `docs/shared-animation-adoption.md` in AWE.

## Affine skins and full matrix animation — 5cce42f / 7f0ad6d

Version 4 stores matrix-only nodes directly in native `matrix_parent_inverse`,
with identity local components. `LocalMatrix` actions drive all sixteen components;
`PostTransform` actions retain the original TRS channels and compose their affine
basis without decomposition. Source row-major components map to Blender's native
matrix RNA indices. Static package versions retain their previous behavior.

Core `SceneMatrixComponentConversion` supports PreviousKey, NextKey,
LinearClamped, LinearExtrapolatedEnd and QuadraticGranny2. An explicit clip duration
bounds the emitted playback window; negative, repeated and outside-window knots
still influence the original selector. Quadratic spans become cubic component
curves. Adjacent-Float32 bridges preserve discontinuities on the stated Float32
input domain; segment overrides prevent creating collapsed Bezier handles there.
The bounded analytic certificate covers stored values/derivatives at 1e-6 relative
to max(1, the source component/control envelope). It does not establish a bound
on native handle/evaluation arithmetic, matrix conditioning or vertex motion.
The native handle admission remains independently enforced. Source policies,
original knot times, curve duration and constant bases remain metadata. Imported
quadratic coefficient provenance and MIT terms remain in the Core source.

Animated skin helpers retain full affine inverse binds, including shear,
reflection and singular scale. Each helper is composed against the actual bone
rest stored by Blender after edit mode. Complete joint hierarchy and nonuniform,
negative or zero animated scales remain native. Morph deformation precedes the
armature modifier. Admission still requires exact normalized positive influence
lanes without repeated positive joint entries; it does not silently normalize,
prune, weld points or use static bind projection. Camera-dependent ancestry and
mixed Euler/quaternion owner modes remain explicit refusals.

`BlenderAffineBuild01` passes Release (six existing warnings, zero errors), and
`BlenderAffineTests01` passes **456 portable cases**. `BlenderAffineHeadless01`
passes the actual saved/reopened matrix case (25 samples, 50 mesh evaluations),
previous numeric case and both preceding skin modes. Its three new affine cases
exposed duplicated vertex groups on linked meshes; this failed receipt is retained.
Repair **7f0ad6d** reuses exact group palettes and isolates differing palettes before
rewriting original weights. `BlenderAffineBuild02` passes, and
`BlenderAffineHeadless02` passes all three unchanged affine fixtures, with sixteen
mesh evaluations each against the independent double-precision source oracle.
**27 Python importer cases** pass, including linked/differing palettes and complete
rest-only actions. `BlenderAffineCoreBuild01` passes (40 existing warnings, no changed-file
diagnostic), and `BlenderAffineCoreTests01` passes **12 matrix converter cases**.

AWE adoption **d8e51d3** pins **7f0ad6d**. Its new explicit registered Granny
reader/conversion test is committed as **d14be8a**; current main is **22d2a33**.
`BlenderAffineAweBuild01` passes portable Release with 47 existing warnings;
`BlenderAffineAweTests01` passes **227 model/CLI/Granny cases**;
`BlenderAffineAweHeadless01` passes the registered reader/operation and actual
save/reopen at seven times against Core. It includes static scale/shear matrix
nodes and affine binds with ordinary TRS animation, not a complete animated-matrix
Granny corpus claim. `BlenderAffineAweGui01` passes Windows GUI Release with zero
warnings/errors, compiled but not launched. All handles are terminal.
The tested affine profile is broader than the preceding rigid profile; complete
reader/corpus, native viewport and release fidelity remain open.

## Quaternion and skin extension — 005a4a8 / 9d1b9f0

Ordinary quaternion STEP and constant values become native held orientations.
LINEAR uses Core `SceneQuaternionComponentConversion`: analytic subdivision
bounds orientation error by 0.1 degree, then Blender interpolates XYZW components
(reordered to WXYZ by the importer) and normalizes them. The conversion preserves
source amplitudes because normalizing authored endpoints before Slerp changes
its timing. Source metadata remains unchanged. The public converter has a
65,536-key limit and bounded proof work, refusing insufficient time precision.
Its certificate assumes IEEE Float32 arithmetic, the documented interpolation
fraction allowance and a four-ulp MathF.Sin premise; universal runtime/platform
qualification is outstanding. The branch semantics match the
[.NET 10 implementation](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Private.CoreLib/src/System/Numerics/Quaternion.cs).

The initial animated skin profile admits rigid inverse binds or explicit
joint-local identity. Blender bones copy the original joint objects, retaining
hierarchy; the armature modifier deforms complete source influence lanes after
morphs. Joint-local identity uses identity bone rests rather than static bind
helpers. Skinned primitives stay directly under the conversion root, so source
mesh-node placement does not incorrectly multiply their deformation.

Admission requires authored unit-scale TRS on joint ancestry, no camera-dependent
joint transforms, nonnegative unclamped weights with a sequential double sum of
one and no repeated positive joint lanes. Point welding, rest-only bind projection,
affine helpers and driven joint-ancestor scales remain unqualified. Native matrix
and component storage retains ordinary Float32 rounding; this is not a bitwise
pose equivalence claim. The importer checks its complete supported profile before
clearing the scene and reads influence streams in bounded batches. One owner
cannot mix native Euler and quaternion action modes across clips, because Blender
stores rotation mode on the owner; such exports refuse rather than reinterpret
one of their clips.

The extension is committed as runtime **005a4a8**, with test-oracle correction
**9d1b9f0**. Existing restore assets and the default 4 GiB coordinator gate were used:

- `BlenderQuaternionBuild01/02`: Blender Release passes, six existing warnings and zero errors.
- `BlenderQuaternionTests01`: **443 portable cases pass**, with three explicit cases run separately.
- `BlenderQuaternionHeadless01`: the preceding numeric case and the new inverse-bind case pass. The joint-local file saves/reopens, but the legacy Core oracle rejects that source bind mode.
- `BlenderQuaternionHeadless02`: **both skin cases pass** after the oracle expresses joint-local deformation with explicit identity inverse binds. The exported source remains unchanged. Each mode checks 30 evaluated meshes across two placements and clip switching 0 → 1 → 0.
- `BlenderQuaternionCoreBuild01/CoreTests01`: Core Release passes (40 existing warnings), and **11 quaternion conversion cases pass**.
- **12 focused Python importer cases pass**, including nonunit quaternion mapping and malformed skin preflight.

No application GUI input or GPU capture occurred. Headless Blender processes were
bounded, owned, saved/reopened actual files, and exited. These fixtures qualify the
stated numeric/bind profile; arbitrary reader/corpus skins, scaling, affine binds
and complete application migration remain outstanding. The earlier failed oracle
receipt is retained with its actual source and cause.

AWE adoption and its exact consumer checks are recorded in
`application-migration-workflows.md` and the application's
`docs/shared-animation-adoption.md`. Receipts below retain the preceding scope.

## Executed checks

Runtime **7f3935d / cad5178**, verified checkpoint **80f3a8c**. All paths below
are under `TestOutput/archive-waveform-20260914`, using committed source, existing
restore assets and the default 4 GiB build admission:

- `BlenderNumericBuild04`: Blender Release build passes (six existing source-generator/NuGet audit warnings, zero errors).
- `BlenderNumericTests02`: **431 portable Blender cases pass**; the one explicit headless case is excluded here.
- `BlenderNumericHeadless02`: that explicit case passes with installed **Blender 5.1**, saving and reopening an actual blend. It checks 24 evaluated observations, eight persistent owner/clip action identities, multi-turn Euler values, source sampling, independent morph instances and switching 0 → 1 → 0.
- Seven Python importer tests pass at the same checkpoint.
- `BlenderNumericCoreBuild01/CoreTests02`: Core Release and **11** conversion cases pass.
- `BlenderNumericMediaBuild01/MediaTests01`: Media Release and **71** affected GLB source-curve/tangent/Euler/morph/material cases pass.

Earlier failed receipts remain historical: Build01 used the wrong scalar-stream
method name; Tests01 found a ZIP-time assertion error and an existing overbroad
native-kind architecture check. Headless01 completed import/readback but its pose
oracle fixture used a disallowed coordinate convention; the corrected Y-up source
fixture keeps comparison in local coordinates while Blender carries basis conversion
on the root. CoreTests01 selected the wrong test namespace and ran zero cases.

Main AWE adoption **406e2df**, current main **b1bcd1c**, pins **80f3a8c**.
`BlenderNumericAweBuild01` passes portable Release (47 warnings);
`BlenderNumericAweTests01` passes **207** focused model/CLI cases without skips;
`BlenderNumericAweGui01` passes Windows GUI Release (zero warnings/errors).
All handles are terminal. No application GUI launch/input or GPU capture occurred.
Synthetic checks do not establish private-corpus, rendered material, posed-skin,
GUI, platform or release readiness.


## Extended billboard foundation — September 27, 2026

Canonical Core now retains node/document lock frames, NodeUp/CameraSwung roll,
local reflection, distance/cone fallbacks and separate facing/schedule evidence.
The original constructor remains available. `SceneBillboardEvaluator.Evaluate`
executes the ideal normalized rules over a sampled document transform and existing
`CameraPose`, preserving axis scale, pivot/anchor behavior and declared reflection.
It diagnoses unresolved frames, singular/sheared bases and ambiguous minimum arcs;
it is not a Float32 engine oracle. Readers supply thresholds and any established
edge bound; Shared contains no inferred NIF raw-mode mapping or camera-error constant.

`ModelDocument.ReflectedFaces` declares source culling independently of facing.
Composition retains identical declarations and rejects conflicting/unknown mixtures
rather than silently flattening their meaning. Exact dumps, GLB carriers and Blender
packages retain the new state. Extended declarations use package version 5 with
required `evaluationVersion` 2/3/4 preserving static, projected-bind or native numeric
evaluation. Older packages cannot carry behavior-bearing extended declarations;
older importers reject version 5. This is a protocol revision, not a feature flag.
The current importer's legacy constraints do not
implement the extended rules: these rows remain explicitly Degraded, no legacy
constraint is substituted, and reflection-culling conversion remains unimplemented.
The 180-degree orientation bound and full possible visibility mismatch describe
these current limitations. Native evaluation, animation scheduling, writer lowering,
reflected-face mesh handling and consumer adoption remain required; phase 2 is open.

Implementation uses the settled normative rules from the retained BMT RE-25 research.
The phase-2 revision-4 proposal has later corrections in revision-5 scripts: camera
frame constraints must avoid COPY_ROTATION's Euler singularity, and the revised rim
bound remains conditional on source/platform evidence. Those numerical emulations
are historical evidence, not rendered acceptance. No unverified tight edge bound is
assigned by the generic contract. The actual Blender reflection-culling probe and
typed coverage of unconverted drawables remain outstanding.


## Facing foundation and clock continuation checks — September 27, 2026

Runtime **1ce2229** includes the extended billboard foundation (**5ff50b5**),
route-dependent PREMUL (**314f125**) and clock Part B (**07d3622**). Initial Blender
checks found a real failure: the phase-0.1 continuous ramp retained four tiny key
intervals around its authored corners plus the genuine Loop wrap. Diagnostic
**36cd1ef** preserved the assertion and recorded times/values. **7cb72eb** coalesces
only exactly matching certified affine continuations before emission, in linear time
and constant auxiliary storage, preserving source knots, held steps, jumps and all
original error certificates. This repairs the failure without relaxing the tier or
key-search requirement. Core adds four end-to-end linear/cubic regression cases.

Focused receipts under `TestOutput/archive-waveform-20260914/`:

- `FacingFoundationCoreBuild02/Tests02`, **7cb72eb**: Release; **140/140** cases.
- `FacingFoundationMediaBuild02/Tests03`, **1ce2229**: Release; **301/301** cases.
- `FacingFoundationBlenderBuild03/Tests02`, **7cb72eb**: Release; **194/194** cases.
  `Build04/Tests03`, **1ce2229**, rechecks the final concrete-collection cleanup:
  Release with two existing warnings and **28/28** affected PREMUL cases.
- `FacingFoundationPythonTests01`, **5ff50b5** importer unchanged through **1ce2229**:
  **90/90** Python methods. These execute real importer functions with mocked
  Blender surfaces, including image ownership and version-5 admission; no actual
  rendered or save/reopen acceptance is inferred.

Initial failed receipts remain: Media Tests01 rejected a middle-wildcard filter
before executing any test; Blender Tests01 and ClockDiagnostic01 record the real
narrow-interval regression. Builds use existing restore assets, default 4 GiB
admission, isolated compilation and one node. Changed-file compiler diagnostics
were repaired. The billboard backend gaps described above remain outstanding.

AWE tested adoption **257bd4b**, main **74f00b7**, pins exact Shared **1ce2229**.
`FacingFoundationAweBuild01/Tests01/Gui01` pass portable Release (37 existing
warnings), **227/227** selected model/CLI/Granny cases, and Windows GUI Release
(zero warnings/errors). The GUI was compiled, not launched. No application-side
package-version assumption needed repair. All handles are terminal. Native renderer,
Blender rendered, clean-publish and platform acceptance remain separate.

## Linear-slot nodes (exact-rest Stage 1)

A linear-slot node (`SceneNode.LocalLinearTrs`) keeps its stored slot exactly in the document. When a component,
Euler or basis channel targets it (`SceneLinearRestFidelity.Targets`), the package writes the node's `trs` as
`SceneLinearRestFidelity.WrittenComponents`: the stored translation and scale bits with the slot's proper polar
rotation. `localMatrix` stays the exact stored composite and no `directMatrix` is declared, so the importer builds the
object on its ordinary TRS path, keys the clip's channels there and fills undriven components from the written values;
neither the package version nor `import_model.py` changes. Admission reports the shared `transform/linear-rest` and
`transform/linear-rest-positions` rows, the same rows the model GLB writer reports, in place of the node's `transform`
row; an untargeted linear-slot node keeps its matrix row. A clip that replaces the slot is exact for the node, and
every other pose uses the polar rotation within the reported bounds. A reflected slot's written scale carries the
reflection, so a clip that replaces such a slot without driving scale, or drives its scale without replacing the slot,
would be point-mirrored; admission treats that clip as unsupported with its own reason (dropped, or the export
refused where the clip's track kinds forbid dropping) until the package can key the stored scale or negate scale
keys. No measured retail target is reflected. The exact slot remains in `source/model-document.json`. An exact layout
(identity basis with the stored composite as the parent inverse) is a Stage 2 follow-up that needs a package version
and an owner-run Blender check.


## Same-clock skin error refinement

The optional position-admission refinement conditions both executions on the same
closed output-time cells. It tries complete covers of 2, 4 and 8 cells, sharing
inclusive boundaries between neighbors. Each cell repeats the existing source
clock partitioning and destination key lookup; neither endpoint sampling nor
monotonic motion is assumed. Only a completed cover can improve the preceding
bound. Its outward Euclidean certificate is the maximum of the cell certificates;
the separately retained XYZ hull remains a conservative diagnostic box and may
have a larger norm because different cells can supply its axis extrema. Continuous destination times
and stored source clock instants have no gap between cells. Keys, static factors,
source clocks and the position tolerance are unchanged.

`SceneSourcePoseSelection` borrows the exact admitted pose and evaluator, retaining
selected original node identities in parent-before-child order. Its ancestry is
the union of all four original source slots and the actual emitted destination
groups, including destination joints absent from those slots. Source evaluation
keeps duplicate joints, inactive lanes and the original ordered four-slot stores
and reduction; destination grouping keeps its existing weights and order. The
selection is explicitly incomplete: `ISceneSourcePoseImages` supplies only real
selected worlds/frames, and unselected lookups fail instead of manufacturing a
full pose or identity matrices. Driven ordinary/TRS/Euler/basis or non-Granny-2
matrix selections and rigid bindings are refused; static ordinary ancestors remain
supported through the existing world-composition dispatch.

Let H be the selected ancestor count, C the clip's track/basis declarations and K
the destination keys visited by existing range queries. Dictionary/set operations
below have their ordinary expected cost; source clock partitioning, curve bounds
and numerical point witnesses retain their existing bounded costs.

| Callable group | Work, storage and lifetime |
| --- | --- |
| `SceneSourcePoseSelection.TryCreate`, image getters and shared `ComposeNode`/`ComposeSkin` dispatch | Selection visits at most eight requested chains, stopping an unsupported chain at 256 newly reached nodes, then scans C declarations: expected O(H + C), with O(H) selected tables and at most four source palettes. Getters are expected O(1). Immutable original evidence is borrowed; selected dictionaries/arrays are query-owned. |
| `SceneSourcePoseSelection.Enclose` / `EnclosePosition`, `BlendNativeHierarchyPhase.SelectPositionAncestry` / `EncloseSelected`, `BlendArmatureSceneBinding.EncloseSelected` | Each cell recomposes H real source and destination ancestors and at most four palette channels: O(H + K) plus the existing source-clock/curve and point-witness work. Only selected node tables and bounded channel witnesses are allocated; no complete pose is rebuilt. Additional cell storage is checked against the existing 256 MiB phase/cache/coordinator allowance before allocation. |
| `BlendArmatureDestinationPalette.RefineClockCells`, `BlendNativeSkinClockCells.Refine` / `Boundary` / `Hull`, position `EncloseCell` / `DisplacementNorm` | At most 14 cell evaluations across three complete covers, with earlier exit after admission. One selected cell is processed at a time; unions, best XYZ lanes and group scratch are constant-sized. No cell cache, new key set or persistent refinement owner is introduced. |

Selection, cell work and point contractions charge the existing persistent owner;
the local partition ceiling does not reset or refund its remaining allowance.
Exact phase/window/revision checks bracket refinement. Cancellation, resource
refusal and work-observer exceptions escape without publishing partial output;
optional numerical refusal may retain only a previously completed cover. Final
cancellation/revision checks precede publishing the bound's XYZ diagnostics.

Independent source review and Full builds pass. The focused Core and Blender
cohorts each pass 70 cases with 0 skips; six Core and eleven Blender cases are new.
The corrected fixture preserves a common selected ancestor, and two existing
clock cases retain their clock assertions while allowing the stronger bound.
Changed-line diagnostics are clear; primary/deployed source and PDB checks match.

The original Reporter revision 84 / vertex 155 window now bounds error at
0.3480203409204009 mm, below the unchanged 0.500 mm limit (previously
0.6308409902171819 mm). Its 42 curves and 3836 source/destination keys are unchanged.
The full query used 5196 of the 6334 work items remaining after the historical
rejected query, leaving 1138; setup used 6217 before the conservative precharge.
The historical query-entry cost is unavailable, but this repeated query still
passes within the stricter remaining allowance. The 4.001 s replay replaced only
Core and Media.Blender, retaining 13 other assemblies. One result and compressed
log remain in the existing quality-20261116 directory. This verifies one retained
window. A subsequent ordinary full conversion of the original Reporter model and
idle reached the existing persistent preparation work ceiling after 42.88 s and
returned Unsupported, with zero bytes written and no memory stop. It used the
normal writer defaults; no limit or tolerance was raised. Thus whole-clip export,
saved-output validation and consumer adoption remain open.


### Bounded reuse of same-clock pose evidence (source candidate, 2026-11-17)

The preceding single-window result and failed whole-clip conversion remain the
latest execution evidence. This subsequent efficiency change has not yet been
built or replayed. It retains the 1,048,576 persistent work ceiling, 256 MiB
live-buffer ceiling, source clocks, native keys, error tolerance and normal path.

One phase owns one exact reuse entry with at most fourteen completed cells across
the existing 2/4/8 covers. Its identity includes the exact window and binding,
all four ordered source slots (including duplicates and inactive slots), and the
ordered destination joints and their count. Cell endpoints retain exact Float32
bits. Group weights and vertex positions are not graph inputs: they remain
independent per-query inputs and are never cached. Every hit repeats original
source point execution, weighted destination execution, point contractions and
complete signed-error hulling. No normal calculation is reused or skipped.

The entry retains completed source ancestry/pose images and destination channel
factors only. Cached wrappers carry a throwing work sentinel. New immutable
wrappers bind the current query's callback before use, so an old cancellation
token or observer cannot survive through reuse; observer failures still escape
the optional numerical fallback. Phase/window/revision checks precede use and
publication, and reentrant clock or full-window queries are rejected. Preparing
a new full window evicts old evidence before its allocations. Different support
or binding also evicts the single entry; a native revision invalidates every
previous window. Eviction releases live memory only, never spent work.
Both required native-key refinement admission points also retire obsolete
optional cells first. This releases their references and byte reservation before
the existing 128 MiB native-sampling admission; it cannot retire an active query
or reset the persistent ledger. Required key refinement must not be denied merely
because the preceding accepted window retained optional evidence.

Before retaining an entry, the existing phase memory calculation reserves the
whole bounded set plus the next construction scratch. Its conservative bound
uses the existing selected-query bound per cell and separately counts selection
metadata and wrappers. When this optional reservation cannot fit, the existing
one-cell-at-a-time computation runs without retaining cells. Failed publication
releases an unused reservation; incomplete cells are never stored.

Let H be selected ancestors, C clip declarations, K actual key/clock-partition
visits, and P the existing point/ancestor contraction cost. An entry miss still
costs O(H+C) for selection and up to fourteen O(H+K) graph preparations. Exact
support hits avoid those executed operations and their charges, with O(1)
bounded lookup/wrapper storage per query. Every vertex still incurs its original
O(P) point work per visited cell and every normal check. Retention is O(14H)
plus bounded channel factors, admitted under the unchanged live-memory ceiling.
Work from misses, evicted entries, failed attempts and per-vertex calculations
remains charged; no work is moved outside the ledger.

Focused cases compare reused results with separately prepared owners for changed
positions and weights; distinguish reordered source/destination slots and group
counts; exercise inactive source slots, new windows/bindings, revision changes,
current cancellation and observer failure after a cache hit, reentrant access,
and genuine optional-reservation refusal with the original streaming proof.
The refusal fixture uses four 251-node branches below one shared identity root
(1,005 selected nodes, longest chain 252). Required scratch fits while fourteen
retained cells plus scratch and phase storage exceed 256 MiB; setup stays below
native sampling's separate 128 MiB cap. Two scheduler
cases prove that retained optional cells would deny the actual native-key call,
then check that both deferred and end-of-attempt refinement release them and
retain all work charges while inserting the requested original keys.
These are source-complete tests pending the next coordinated build, not evidence
that the full Reporter export now succeeds.

### Complete-cell Euclidean aggregation (source candidate, 2026-11-17)

`BlendNativeSkinPositionBounds.EncloseCell` now returns the outward Euclidean
bound already computed by the unchanged source/destination arithmetic. For each
complete 2/4/8-cell cover, `BlendNativeSkinClockCells.Refine` takes the maximum of
those bounds instead of taking a norm after hulling error components from
different times. Every time belongs to at least one closed cell, so this maximum
is a complete displacement certificate. Signed XYZ/source/destination hulls stay
available as independently conservative diagnostics; they are not reconstructed
from or used to inflate that scalar certificate.

Only a completed cover can replace an earlier certificate. Numerical fallback,
current-query cancellation, observer failure, native-revision checks and atomic
publication retain their existing behavior. Each maximum update is charged to
the same persistent owner. There is no new retained storage or owner, no repeated
norm calculation, and no change to cells, source arithmetic, tolerance, keys,
normal computations, or work/memory limits. A real prepared piecewise-linear
fixture moves X and Y on separate half-windows and discriminates a passing
cellwise norm from the failing cross-time XYZ-box norm; existing failure and
work-retention cases remain. This source candidate has not been built or run,
and does not establish that the complete original Reporter export succeeds.

### Completed-cover admission lookup

The subsequent original Reporter export still refused the persistent work
allowance. Its counters-only diagnostic reached revision 84, attempt 3, with
761,606 geometry-callback work items out of 1,035,112 phase work items;
1,048,560 total work items left 16 available. No isolated query was replayed.

After the cheap whole-window comparison fails, admission now looks for an
already complete 2/4/8 cover with the exact existing window, binding and ordered
support. This lookup cannot select ancestry, construct cells or evict an entry.
It repeats both actual point/weight executions and the caller's output transforms
on every cell, then admits only the maximum complete-cell displacement bound.
Incomplete, mismatched or nonadmitting evidence falls through to the ordinary
pipeline. Numerical refusal cannot publish a partial cover; cancellation,
resource and observer failures retain their original failure semantics.

Lookup and cell arithmetic use the same persistent ledger and current query
wrappers. No budget, key, tolerance, cache capacity, normal proof or output
identity changes. Production-entry tests cover saved full-window work, changed
points/weights/outputs, exact identity misses without eviction, incomplete
covers, refusal, cancellation, revision/reentrancy and the actual remaining-work
limit. The original Reporter export with this lookup exhausted the cumulative
work allowance after 38.313 seconds. It wrote zero bytes.

### Bounded preparation for a native Blender action

The writer prepares the action on one worker. It keeps its place in the clip,
including the current joint, vertex and time interval, when it yields for the
next batch. A normal batch admits 16,384 work items. A single indivisible
operation can request up to 1,048,576. The configured writer timeout covers
preparation as well as the Blender subprocess. The writer publishes the file
only after the export finishes.

Where the writer has already bounded every entry of the source and Blender
skinning matrices across the same time interval, it can reuse those bounds to
reduce uncertainty in the vertex comparison. The positional tolerance remains
0.500 mm. Whole-clip export and readback on the original Reporter are pending.
