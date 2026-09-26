# Euler rotation export

Shared runtime **c2910b7**, repaired and verified at **52aa148**, lowers independently
keyed XYZ scalar axes into ordinary GLB quaternion rotation channels. Composition
is `qZ * qY * qX`; the derived local rotation replaces only rotation, preserving
translation, scale, hierarchy and exact target-node identity. Original axes,
fallbacks, controller clocks, source policy and order remain indexed metadata.
Source arrays and declarations are not rewritten.

Constant, STEP, LINEAR, CUBICSPLINE, normalized Hermite, named TBC and numeric
B-spline axes reuse shared scalar conversion and union-knot packing. Packing now
allows signed times only when the caller explicitly declares preclock source
conversion; ordinary output packing retains its nonnegative-time requirement.
All three axes share their original controller clock, composed after the clip
clock through the existing timeline implementation.

Continuous output uses adaptive polynomial subdivision, with quaternion curvature
bounds, interval-enclosed trigonometric range reduction/Taylor remainders and the
existing quaternion chord/spherical-interpolation certificate. Complete angle
windings determine subdivision; endpoint orientations alone are insufficient.
There is no fixed-frame-rate or finite-sample acceptance rule. STEP axes retain
exact discontinuities. Varying STEP mixed with continuous axes refuses because one
standard quaternion sampler cannot preserve both policies. Constant axes do not
force a stepped policy on otherwise continuous axes.

Conversion reserves **0.05 degrees**, including scalar conversion/packing, source
arithmetic, emitted quaternion precision and key-time displacement. Clock lowering
carries that prior bound into the existing **0.1-degree combined allowance**.
Numeric preparation caps each scalar axis at 65,536 keys; quaternion conversion and
clock expansion cap one track at 1,048,576 keys. The document retains its aggregate
key budget and 128 MiB numeric-payload accounting. Recursion is bounded at 32
levels and 4,194,304 proof nodes. Cancellation is checked during preparation,
certification and output. Precision or allocation failures refuse publication.

The source-runtime rounding envelope explicitly assumes `MathF` sine/cosine
absolute error no greater than `2^-20`, with conservative composition and
normalization propagation. This is an engineering premise, not an unconditional
.NET or game-engine guarantee. The fidelity row records it. Mathematical-reference
certification is analytic; the current Windows .NET 10.0.12 playback tests exercise
the actual runtime but do not qualify every argument or every supported platform.
Broader platform qualification remains an acceptance gap.

## Verified shared checkpoint

At **52aa148**:

- `EulerExportBuild02`: Release Media passes, 102 warnings, zero errors; no new
  warning in the changed authored files.
- `EulerExportTests02`: **635 Models/SharpGLTF cases pass**, zero failures/skips.
  Actual GLB quaternion accessors are compared with independent spherical/Euler
  formulas and the existing pose path after explicit source-coordinate conversion.
  Coverage includes two/five turns, independent axes, rest TRS, signed/nested clocks,
  mixed channels, original metadata identities, constant duration and cancellation.

Build01's test-helper analyzer warning and Tests01's six failures remain historical
receipts. Two failures exposed the preclock signed-time packing bug; four used an
oracle that had not prepared declared source coordinates. Both issues were fixed
before the passing checks. Receipts are under `TestOutput/archive-waveform-20260914`.
The default 4 GiB coordinator and existing restore assets were used.

This completes the admitted Euler GLB conversion slice, not the entire animation
program. Gamebryo Squad, Blender integration, remaining coupled material/visibility
conversion, native source programs and reader/GUI/GPU/corpus fidelity remain open.
No GUI launch/input, GPU capture, clean publication or release qualification occurred.

## AWE consumer adoption

AWE adoption **0dec9df**, main **d72a9e2**, pins Shared **52aa148**.
`EulerExportAweBuild01` passes portable Release (47 warnings, zero errors),
`EulerExportAweTests01` passes **1,567 selected cases** (132 explicit corpus cases
excluded), and `EulerExportAweGui01` passes Windows GUI Release (zero warnings and
errors). All handles are terminal. These check the actual pinned consumer; they
do not establish that every reader emits the newly supported tracks. Other
application pins and the paused Bethesda checkout remain unchanged.
