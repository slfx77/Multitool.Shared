# Portable camera navigation

`Core.Presentation.CameraNavigation` supplies immutable orbit, screen-space pan
and dolly math for a target-facing camera. The caller constructs
`CameraNavigationState(eye, pivot, upHint, lens, limits)` in its document's own
coordinates. `CameraPose.LookAt` derives the basis from those exact endpoints;
an unrelated pose cannot be passed alongside a mismatched target. The explicit
`CameraNavigationLimits` contain inclusive positive finite distance and full
orthographic-height intervals. Initial values outside those intervals fail;
construction does not change the requested view to make it fit.

`Orbit` accepts a world-space quaternion and rotates the eye offset and current
up basis together. Quaternion scaling is immaterial: finite nonzero components
are normalized with scaled double intermediates. `OrbitWithUpHint` instead uses
the caller's fixed world-up reference to select roll after rotating the eye.
This is an explicit choice, with no Y-up, Z-up, named front, pole epsilon or
angular limit inferred. A parallel up reference fails. The UI may impose its own
elevation bounds before supplying the rotation. An identity rotation retains the
same state after input validation, including existing roll; changing roll alone
requires constructing an explicit replacement state.

`Pan(state, delta, width, height)` moves geometry on the original pivot plane by
the specified delta, positive right and down. Eye and pivot receive the opposite
screen-space camera translation. The actual `CameraFrame.Projection` scales
determine that translation: perspective uses the pivot's forward depth, while
orthographic pan is depth-independent. Delta, width and height use the same
units. A caller can pass physical pixels or consistently scaled layout units;
the math does not apply a second DPI factor. Both the original and resulting
viewport-specific frames must satisfy the existing finite shader-matrix profile.
Pan is along the camera plane, independent of a game's ground plane.

`Dolly(state, factor)` uses a positive finite multiplier. Values above one zoom
out. Perspective changes eye-to-pivot distance; orthographic changes full lens
height without moving the eye or pivot. The requested quantity is clamped to
the corresponding explicit bounds, including multiplication that overflows or
underflows before clamping. Near/far distances always remain exactly unchanged;
perspective field of view also remains unchanged. Originally framed geometry
may therefore leave the clipping interval after movement. Clipping policy and
subsequent explicit reframing belong to the caller.

States, lenses and limits are immutable. Zero pan, identity orbit and a factor of
one return the same state without drift; an already clamped dolly also reuses it.
Operations have constant time and fixed-size allocation, with no callbacks,
source traversal, input subscriptions or retained update loop. Failure cannot
publish a partial result. Finite input does not promise every movement can be
represented: endpoints and outputs are Float32, actual rounded distances must
still satisfy the supplied limits, and overflow, coincident rounded endpoints
or an undefined basis fail explicitly. For a movement whose nearest-rounded eye
crosses an exact distance bound, a single shared helper checks its 26 immediate
Float32 coordinate neighbors. It ranks admissible neighbors by the computed
double-precision sum of squared coordinate errors relative to the ideal eye.
When those rounded sums tie, it compares absolute component errors sorted from
largest to smallest, then ascending X, Y and Z if those also tie. This explicit
finite-precision ranking is not a claim of exact real-number minimization. The
component comparison prevents a lost tiny squared term from introducing an
unnecessary subnormal axis. It never widens the distance interval. Pan first rounds the translated
pivot, then applies this same local eye policy. If that neighborhood has no
admissible point, including some fixed or narrow distance intervals, the command
fails. Construction remains strict and never runs this neighbor selection. No
hidden tolerance, broad radial search, floating origin or replacement axis is
supplied. Create a frame for the actual viewport before rendering an orbit/dolly
result.

AWT's current model page uses OrbitControls with damping disabled and
screen-space panning. Its initial model direction, framing radius, near/far
heuristics, pointer/wheel gains and fly/walk policies remain application behavior
for later native adaptation. This portable implementation imports none of that
JavaScript or its axis/unit defaults. `CameraNavigation` itself has no
UI/backend routing, application pin change or inspection implementation; flight,
walking, jumping and collision are the separate `CameraMotion` described below.

The new tests use analytic rotations, explicit Y-up/Z-up and rolled bases,
independent point projections, both lens families and several actual aspects.
They cover radius/pivot/roll preservation, inverse commands, consistent viewport
unit scaling, clipping and inclusive bounds, no-op identity, invalid inputs and
unrepresentable-result ownership. All 30 new cases pass on Windows and Linux.
The full Core suite passes 266 cases on Windows with one existing symlink-privilege
skip, and 267 on Linux with no skips. Both platforms use the same 644 captured
source inputs and verify four assembly/PDB pairs. The Windows build has no
warnings or errors; Linux has no errors or authored warnings and retains 17
existing imported SharpGLTF warnings.

The diagonal minimum-distance regression checks the exact zero axis and creates
the resulting camera frame. Independent review exposed a rounded-error tie that
the first Windows run missed; its source and results remain preserved separately
from the corrected cross-platform acceptance. Records are under
`TestOutput/pending-native-viewer/camera-navigation-v1/acceptance-v1.json`, with
the independent review in `camera-navigation-review-v1/addendum-v2.json`.
These checks establish portable math, not native gestures or application adoption.
They predate `CameraMotion` and `FrameDeltaFilter`, which have their own tests.

## Flight, walking and frame-driven stepping

`CameraMotion.Advance(camera, motion, input, elapsedSeconds, collision)` moves the
same immutable `CameraNavigationState` in fly or walk mode; orbit returns the
input unchanged. `CameraMotionOptions` carry world up, a unit scale and the
movement policy, with defaults equal to Bethesda Multitool's World tab in classic
units (flight 4096 per second within 16 to 200,000, walk 100 within 16 to 2,048,
Shift times 4, Ctrl times 0.25, wheel ratio 1.2 per detent, eye height 112, jump
700, gravity 1,500, ceiling headroom 8, step easing 12 per second, fall threshold
48, at most 0.1 second per sample). One sample applies, in the World tab's order,
the wheel speed, the look (yaw right and pitch up, clamped 0.01 radians short of
either pole), the normalized movement along the camera (fly) or the ground plane
(walk), and walk physics: eye seating, step easing, ledge falls, jumps, ceiling
bonks and the recovery of a jump over missing ground to its launch pose. Walking
needs an `ICameraCollisionProvider` that samples ground; ceilings and horizontal
walls are optional capabilities. The World tab's groundless-fall drop (8,192) and
settle tolerance (0.05) are absolute there, while these options scale them with
the unit scale; the two agree at scale one.

A walk provider may also implement `ICameraWalkerCollisionProvider` when its
answers depend on what the walker did before (a classic engine's held eye target
or hover timer). `CameraMotion` then asks its walker members instead of the base
walk members, passing a `CameraWalkerStep`: the walker's own immutable
`CameraWalkerState`, the camera's ground-plane facing after the sample's look, and
the bounded elapsed seconds. Each answer returns the next state, and the ground
answer also says whether a held jump may launch. `CameraMotionState.Walker`
carries the state to the next sample: it is published with the camera or not at
all, starts fresh on `Create`, on every mode change and for another provider
(a walk sample with a provider without the interface clears it), and a provider
without the interface walks exactly as before. `CompositeCameraCollisionProvider`
asks only its sources' base members, so a walker provider composed as its ground
source walks without walker state.

`FrameDeltaFilter` conditions the elapsed time before it reaches the motion: the
median of the last three measured intervals, then a ceiling (0.1 second by
default). A lone stalled frame is replaced by the median instead of jumping the
camera, two long frames in a row pass as a real slowdown, and the first two frames
pass unchanged. Clamping before or after the median gives the same output, so an
already clamped interval such as `NativeViewportFrame.DeltaSeconds` may be fed to
it. It is the World tab's filter, ported from donor snapshot 521559b8.

Input routing is separate again. `NativeSceneCameraInput` (see
`native-scene-camera-input.md`) drives the motion from a 16 ms timer with the raw
interval. `ViewportCameraInput` advances it once per rendered frame through the
filter, as the World tab does, sampling the camera after the renderer's
frame-slot wait. Both decide keys, drags, look gains and wheel steps through
`ViewportCameraInputPolicy`. The filter, the policy and `ViewportCameraInput` were
built and tested on October 8, 2026 (no desktop run yet); `FrameDeltaFilterTests` pins the filter and
frame-driven fly and walk traces derived independently from the donor, and
`ViewportCameraInputPolicyTests` pins the key table and gestures.
