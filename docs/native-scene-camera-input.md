# Native scene mouse camera input

`NativeSceneCameraInput` is an optional UI-thread owner for one actual `NativeSceneView`.
The caller supplies an adopted source, its exact current camera, an explicit pivot and
`CameraNavigationLimits`, then calls `Bind`. Binding does not sample, move the camera,
create a surface, acquire a source lease or start a clock. Existing callers that do not
register input retain their existing camera and source flow.

The implementation is a source candidate. Its normal build, independent source review
and actual native camera input gate are pending. Earlier Core camera arithmetic and
native scene/playback evidence do not establish this new pointer behavior. The frozen
artifact camera plan supplies a separate explicit test profile; its numbers are not
product defaults or tolerances inferred from native output.

## Explicit policy

All seven `NativeSceneCameraInputOptions` arguments are required: world up, lower and
upper polar angles, radians per viewport height, wheel multiplier per positive
120-unit detent, drag threshold in DIPs, and whether Ctrl/Shift swaps pan and orbit.
World up is normalized with scaled double arithmetic. Initial pose and lens components
must exactly match the renderer's current appearance. The initial roll must match that
fixed up and the initial radial angle must lie in the caller's interval.

Left mouse orbits; middle and right mouse pan. Ctrl/Shift optionally swaps the action
at press time. The action remains fixed until release. One mouse pointer with exactly
one initiating button is admitted. Additional buttons, loss of that button, native
capture loss/cancellation, or a lifecycle departure cancel the gesture. Touch, pen,
inertia and cursor-centered zoom are not supplied. Fly, walk, jump and collision
(keyboard movement), named views, projection changes and framing are; see "Fly, walk
and keyboard movement" and the public commands below. In fly and walk modes the left
drag looks around the eye instead of orbiting the pivot.

Left-button movement must cross the explicit DIP threshold before a camera update.
Middle/right gestures apply movement immediately and can never emit a click. Crossing is
sticky: returning to the press point or hitting a camera limit cannot turn a drag into
a click. The first accepted move applies the measured displacement from the press;
subsequent moves apply displacement from the last committed point.

Yaw is `-gain * dx / panelHeight`; downward motion reduces the angle from world up.
Pitch is applied around the yawed camera's right basis. The requested polar angle is
clamped before Float32 quaternion rotation; final rounded endpoint admission follows
the exact interval policy below. Both pure Core operations complete before one appearance
publication. Pan converts measured DIP deltas to allocated surface pixels using the
actual panel/surface ratio and passes those dimensions to `CameraNavigation.Pan`.
No extra DPI multiplier is applied.

Vertical wheel input, outside a held drag, uses
`Pow(wheelFactorPerDetent, rawWheelDelta / 120d)` in orbit mode; in fly and walk
modes each event instead changes that mode's speed by `rawWheelDelta / 120` steps at
once. Positive detents move inward.
Perspective changes eye distance; orthographic changes full view height. Pivot,
clipping distances and perspective field of view remain subject to the existing Core
contract. Horizontal wheel input is ignored. No wheel event is synthesized and no
browser wheel-delta equivalence is claimed.

Camera arithmetic/allocation-aspect preflight completes before native appearance
publication. A failed candidate leaves the prior desired state and appearance intact.
For each non-reference-no-op Core result, input reconstructs the basis with configured
world up while preserving the exact resulting eye, pivot, lens and limits. Core's
generic pan/dolly roll behavior remains unchanged; this input-specific publication
step keeps its own fixed-up basis compatible with the exact `Bind` predicate.
An original reference no-op keeps the same desired state and appearance untouched.
If the resulting radial angle is already inside the exact inclusive polar interval,
the candidate is retained. Otherwise input inspects only the 27 immediate Float32
eye-coordinate neighbors, keeping pivot, configured world up, lens and limits.
Candidates must satisfy the unchanged navigation constructor's exact distance/height
bounds and the same exact polar predicate used by Bind. Selection ranks squared eye
displacement from the original candidate, then descending-sorted absolute component
errors; exact ties keep the first lower/original/upper X/Y/Z enumeration candidate,
matching Core's finite-neighborhood ranking convention. No bound or tolerance is
widened and no iterative nudging occurs. If no neighbor is admissible, an explicit
arithmetic failure occurs before publication and the prior complete camera remains.
This final admission covers orbit, pan and dolly, including rounding introduced by
separately translated endpoints or distance-limit selection. It promises exact
admission of a published result, not exact-real-number angular representation.
`WithCamera` preserves the stored background and lighting components exactly. Each
successful input appearance invalidates old presentation proof, but that intentional
gap does not cancel the continuing source/gesture.

## Fly, walk and keyboard movement

`Bind(state, motionOptions, collision, sourceCancellation)` supplies movement units,
speeds, physics and world up as `CameraMotionOptions`, plus an optional borrowed
`ICameraCollisionProvider`. The compatibility `Bind(state)` uses the classic-unit
defaults. `SetMode` selects orbit (every new binding starts there), fly, or walk; walk
requires a provider that samples ground (`CanWalk`). A mode change keeps both speeds
and clears walk physics; a walking camera is seated on the ground by its next movement
tick, not by `SetMode` itself. Movement is `CameraMotion.Advance` (see
`camera-navigation.md`).

Keys move the camera only while the viewport has keyboard focus and its window is in
the foreground, and never in orbit mode: W/S forward and back, D/A right and left, E/Q
up and down along world up (walking ignores that axis), Shift faster, Ctrl slower,
and Space jumps (admitted only while walking). A 16 ms dispatcher timer runs while a
movement key is held or the camera walks and passes the raw elapsed time, bounded by
the motion's `MaximumDeltaSeconds`, without further filtering. Each tick drops held
keys whose physical key is up, so a release outside the viewport cannot leave
movement running. Home and R frame the scene; Escape cancels the gesture and held
keys. In fly and walk modes the left drag looks with
`OrbitRadiansPerHeight * delta / panelHeight` radians, a zero-time motion sample.

## Shared input policy and the frame-driven layer

The rules above that are pure arithmetic (the movement keys and their axes, the drag
and stationary-click distances, the look gain, wheel steps and dolly factor, the
button mask, the in-panel test and the Ctrl/Shift swap) are evaluated through
`Slfx77.Multitool.WinUI.Rendering.ViewportCameraInputPolicy`, the same policy the
decoupled `ViewportCameraInput` uses. This owner calls its own variants
(`ReachesDragThreshold`, `IsWithinClickDistance`, `LookPerHeight`) with the same
expressions as before, so its public API and every observable result are unchanged;
`--scene-camera-gallery` is the regression route for that claim.

`ViewportCameraInput` (slice S4.2 of the world viewer) is camera input bound to any
viewport control rather than to a `NativeSceneView`. With
`ViewportCameraInputOptions.WorldTab` it reproduces Bethesda Multitool's World tab:
the renderer calls `AdvanceFrame` once per frame after its frame-slot wait, the
interval passes through `FrameDeltaFilter` (median of three, then the ceiling), mouse
look is 0.003 radians per DIP from the first movement, a press is a click unless it
moves strictly more than 4 DIPs, a right click steps back through the selection, the
wheel speed accumulates per frame, and the World tab's key table (F, R/Home, Escape,
E and Q while walking, Page Up and Page Down, host digits) is reported through
`KeyCommand`. Its key table, gestures, gains and timestep are pinned headlessly by
`ViewportCameraInputPolicyTests` and `FrameDeltaFilterTests`.

Verified October 8, 2026 from canonical `401535d8`: Full-analyzer builds of Core.Tests,
WinUI.Tests and the ControlGallery with zero errors and no warning on a changed line;
Core 5,687 passed, 2 skipped and the base's 14 Granny/scene-certificate failures;
WinUI.Tests 256 of 256, including both new classes. Not yet run: the
`--scene-camera-gallery` desktop regression and any desktop use of `ViewportCameraInput`.

## Source and camera authority

The internal bridge captures the exact request, document, original scene index,
`NativeViewport`, session and real panel. It does not identify sources by names or
presentation generation numbers. The initial native generation can legitimately be
zero. Every input admission checks the actual current request, cancellation, ready
session, visible presentation, current surface and binding generation.

`SetAppearance`, including independent framing or named-view commands, revokes the
input binding before native capture release. The caller must explicitly rebind with
the new camera and its chosen pivot. Source replacement and clear also revoke the
binding. A newer source or camera command cannot resume an older operation after a
native callback. Reentrant bind/clear/dispose commands encountered while a native add,
capture or release is still executing report pending cleanup rather than claim a
completed retirement. A caller may retry after that outer native operation returns.
An external `SetAppearance` can proceed after revocation when an earlier add,
capture, release or removal callback is currently executing. Its new camera wins;
the outer operation still owns and reports its eventual cleanup. This narrow path
does not discard an actual cleanup exception. If cleanup is only pending from an
earlier failure, `SetAppearance` attempts it and propagates failure before changing
the appearance. No public bypass flag is provided.

Resize, composition-scale changes, visibility departure and surface retirement cancel
the gesture but retain the desired camera/source binding. Press surface identity and dimensions are checked
again on move and release. A later press may use the remounted surface; a previous
press cannot migrate to it. Optional binding-token cancellation dispatches exact
generation cleanup, while every synchronous admission checks that token independently
of dispatcher delivery.

## Click packets

Only a stationary left-orbit release can produce `ClickRequested`. It must remain
inside the finite actual panel rectangle; an outside release is rejected even when
its displacement is below the drag threshold. Coordinates are normalized directly,
with no clamping or half-pixel offset.

Capture is released before packet publication. The owner then requires the same
source/native/camera command, unchanged allocation, actual `Presented` state, current
source, equal sample/presented revision, and matching presented camera and aspect.
The packet carries that immutable public snapshot and normalized point. Each observer
is checked again so an earlier observer that changes source, sample or camera prevents
later observers from receiving the old packet.

The bound raw `Tapped` route is handled to prevent normal bubbling around this
classifier. Applications must use `ClickRequested` for inspection; independently
subscribing to raw pointer/tap events, especially with `handledEventsToo`, is not an
equivalent inspection contract. This component does not perform picking. An
asynchronous inspector must retain its own exact source/BrowserLease and reject stale
results using its source, sample and presented-camera packet.

## Cleanup and observability

The input is registered in the controller before any native subscription exists.
Each removal action is retained before its fallible add. Removal waits for any
in-flight add to finish, so a reentrant dispose cannot miss a late subscription.
Every installed delegate captures its exact domain and binding generation; an old
native invocation list cannot act on a newer same-panel binding.
The real panel/pointer are likewise retained before `CapturePointer`. Release targets
only that pointer and verifies its absence from the actual capture collection before
dropping ownership. A pre-existing capture from another interaction is rejected.

Binding and gesture admission are revoked before native release/detach callbacks.
Independent handler removals still run when capture release fails. The controller
strongly retains the exact failed input owner, not just its exception, after active
registration is removed. A new input owner is refused while an older owner remains
unretired. `Dispose` can retry unresolved capture/handler cleanup.

Lifecycle callback failures are recorded in `Failure` and cannot escape through
surface retirement or presentation suspension to convert an input cleanup failure
into a renderer fault. Existing source retirement still starts and is awaited. View
shutdown retries input cleanup before and after source/native retirement; automatic
native detachment may have released an earlier failed capture. Any owner still
pending contributes a shutdown failure and remains reachable. The containing window
must retain its normal pre-close drain before disposing shared graphics.
An actual disposal error observed during shutdown remains in the shutdown aggregate
even if the later retry releases all owners successfully.

`State` is the current desired immutable navigation state, including while temporarily
hidden; it is not a claim that a frame presented. `IsBound` reports exact live source
binding. `Failure` records the last input/observer/cleanup error and is cleared by a
successful explicit bind. State notifications are queued after mutation and contain
individual subscriber failures. Click subscriber failures are also recorded without
retiring GPU resources. No extra renderer, source lease or animation clock is owned.

## Numerical validation scope

Exact source copies of the frozen final-admission methods passed 24 pure numerical
cases against the existing Core DLL: 11 exact neighbor selections, seven unchanged references and six explicit
infeasible-neighborhood rejections. Four rejected post-Dolly fixtures originated from
old outside-angle clamp endpoints. A separate six-case sequence first admitted each
clamp, called actual Core Dolly, and admitted the result; all six succeeded with exact
independently predicted eye bits. These results preserve the strict bounds and qualify
only those numerical cases. Native pointer, publication, wheel and rebind acceptance
remain pending.

Local receipts: `TestOutput/pending-native-viewer/native-camera-polar-admission-v1/receipt-v1.json`
and `TestOutput/pending-native-viewer/native-camera-polar-admission-v1/sequence-v1/receipt-v1.json`.
The probe did not execute the compiled native input owner or `CommitCamera`.
