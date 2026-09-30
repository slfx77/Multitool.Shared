# Native authored cameras

This component extends the existing AWE/native viewer migration. It does not close
the remaining Granny export, game rendering, portrait or platform acceptance work.

## Implementation

The native View menu lists camera placements from the current scene, using original
node indices to distinguish repeated camera definitions and names. Source request,
document, scene and input binding remain the command authority. Replacing the source
invalidates the selection and its pending inspection gestures.

An authored camera uses the existing scene animation sample and playback clock.
Its world transform is read after the complete pose is published, before drawing.
The free camera's pose, pivot, lens and movement mode remain retained; choosing
Free camera restores them. Navigation gestures are disabled while following an
authored camera, but stationary click inspection uses the actual presented camera.
Language changes update retained labels without selecting a different camera.

Camera-local positive X is right, positive Y is up, and negative Z is forward.
Independent nonzero axis lengths are removed. The resulting basis must satisfy the
existing Float32 orthonormal/right-handed admission; a sheared, reflected or
degenerate camera is rejected explicitly. An invalid animated placement pauses
playback and reports a recoverable camera error. It never presents a newly sampled
scene through the preceding pose's camera.

Authored lenses retain their exact double values. Perspective far may be absent
(infinite), and aspect may be absent (use the viewport). Orthographic half extents
retain independent signs, and near may be zero. Projection coefficients must fit
the existing finite Float32 shader profile. Fixed authored aspect and orthographic
extents use centered uniform cropping to fill a resized viewport, never stretching.
This is the crop behavior permitted by the [glTF camera specification](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/Specification.adoc#cameras).

Signed orthographic projection reverses raster winding when necessary without
changing world-space inspection face policy. Sky projection preserves its existing
perspective policy, with the same crop and projected-axis signs. Infinite rays and
zero-near orthographic rays retain geometric inspection bounds.

Capture JSON versions 1 and 2 remain unchanged for free cameras. Version 3 stores
exact authored lens fields, null infinite far, and nullable animation layers.
Replaying the saved pose/lens reconstructs the same projection at the saved dimensions.
Thumbnail identities include exact authored lens fields; existing free-camera cache
identities remain unchanged. Diagnostic JSON writes infinite compatibility distances
as `"Infinity"`; the reproducible version-three schema uses null instead.

## Current acceptance

Core implementation: `af17a926`, shared captions: `3c2bb6a6`, diagnostic JSON:
`3e635a53`. Native owner, menu, rendering and cache integration: `8997fc5d`.
Projection admission and analyzer corrections: `04324be6`.

Focused source review is complete. Locked Full-analysis Core/Core.Tests builds
pass with 194/313 existing warnings and zero errors; the portable renderer-policy
build passes with 42 warnings and zero errors. All 156 focused Core cases and 93
renderer-policy cases pass without skips. Receipts are under
`TestOutput/archive-waveform-20260914/AuthoredCameraCoreBuild03`, `CoreTests03`,
`NativeBuild01` and `NativeTests01`, each with the `AuthoredCamera` prefix.

AWE checkpoint `d07cd98` adopts exact Shared pin `91d6b0c6`: source-identical camera
paths from canonical `04324be6` atop the previous consumer pin. Unaccepted Granny
writer changes remain outside this component adoption. The actual AWE locked
Release Windows build passes with 762 warnings and zero errors. The build is an
incremental verified consumer build, not clean-checkout or publish acceptance.

Actual GUI checks pass for authored perspective at zero and two seconds, mirrored
orthographic projection, refusal of a reflected camera basis, and restoration of
the exact free-camera pose and lens. A stationary click selects node 2 with an
acknowledged rasterized triangle hit and a visible highlight. During natural
playback, 95 acknowledged frames follow the camera's parent animation; the maximum
position difference from the fixture's linear rule is 0.0000004 document units.
The application closes normally, with zero retained graphics leases, no owner
cleanup failures and no dropped trace events.

Three actual AWE CLI captures also succeed through `--renderer native --view-state`
using version-three perspective and orthographic states. These states use the
acknowledged GUI camera and clock plus explicit unlit capture lighting; this does
not claim GUI clipboard-command automation or exact pixel comparison.

[Visual review](awe-visual-review-20260930.html#authored-cameras) shows the actual
application screenshots and identifies the synthetic fixture. The geometry is a
deliberately small opaque unlit landmark scene, not game-content fidelity evidence.
Receipts: `AuthoredCameraAweGuiBuild01`, `AuthoredCameraAweGui02`,
`AuthoredCameraAweUi03`, `AuthoredCameraAweUiContinuation01` and
`AuthoredCameraAweCapture01` under the same ignored output root.

Earlier admission timeouts and the first invalid runner-filter invocation remain
recorded; they do not count as executed tests. Fixture 01's sheared matrix was
rejected by the glTF reader before viewing. Fixture 02 instead uses a legal TRS
reflection for the camera refusal case. The GUI harness initially attempted to
select an already selected clip, then compared a projection across the error row's
viewport resize. The continuation checks the retained pose and lens; the earlier
failed assertions remain in their receipts.

## Review exceptions and remaining acceptance

The changed native controls introduce no observed lifecycle, accessibility or
theming defect. `NativeSceneCameraInput.SameCamera` deliberately compares exact
`SourceNear` identity; the new S1244 diagnostic is a narrow identity-check exception,
not a geometric tolerance comparison. Existing unrelated diagnostics remain open.

The inspection panel still displays its generic free-camera movement hint while
an authored camera disables movement. Update this retained, localized hint before
closing camera UI polish. Physical keyboard, live language, source replacement,
animated-invalid-basis recovery and capture-command copy/replay interaction remain
explicit GUI acceptance gaps. Core tests already cover source selection, sampled
parents, invalid bases and version-three state serialization, but do not replace
these application interactions.

Remaining program work, including Granny writer fidelity, game rendering,
portraits, the other applications, quality and platform release checks, is unchanged.
