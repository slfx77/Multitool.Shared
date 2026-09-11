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
JavaScript or its axis/unit defaults. It has no UI/backend routing, application
pin change, fly/walk/jump, collision or inspection implementation.

The new tests use analytic rotations, explicit Y-up/Z-up and rolled bases,
independent point projections, both lens families and several actual aspects.
They cover radius/pivot/roll preservation, inverse commands, consistent viewport
unit scaling, clipping and inclusive bounds, no-op identity, invalid inputs and
unrepresentable-result ownership. The numerical tie regression checks exact
selected coordinates, preserved zero Z and successful frame construction.

All 30 navigation cases passed on Windows and Linux against the same 644 source
inputs. The full Core suite passed 266 tests on Windows with one existing
symbolic-link privilege skip, and all 267 on Linux. The corrected Windows normal
build passed with zero warnings/errors; the cold Linux normal build had zero
errors and only 17 unchanged imported SharpGLTF warnings. Public locked restores
and four PE/PDB proofs per platform retain source, imported and generated-code
boundaries. Media and SharpGLTF were built dependencies; their separate test
suites were not rerun. Receipts are under
`TestOutput/pending-native-viewer/camera-navigation-v1`. This establishes portable
math behavior, not native interaction or application adoption.
