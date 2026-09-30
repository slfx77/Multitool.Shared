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

Context-sensitive inspection guidance is implemented in Shared `66f12e0e` and
adopted in AWE `7551418`, pin `6a74d310`. Its incremental locked Release build
passes (Core 195 warnings, native 104, application zero; zero errors). Actual UI
Automation checks retain the source, authored camera pose and lens when changing
language through Settings and returning to Models at time zero. This does not
claim retaining nonzero playback time across navigation, which intentionally stops
playback. The camera menu updates its captions; System default language is restored.

Opening Fixture03 through the actual folder picker creates source request 2 and
clears the preceding authored-camera selection. Camera node 11 follows clip 1:
seeking to its reflected basis at two seconds reports an error, pauses playback,
withdraws current presentation evidence and disables capture. Seeking to zero and
four seconds restores presentation and capture without reselecting the camera.
The GUI copies a version-three capture command with the acknowledged eye `(8,6,10)`,
two-second time and null far plane. Its actual native CLI replay passes at AWE
`2b5a8970`, producing the requested 553 by 439 image; receipt
`AuthoredCameraCopiedReplay02` records the exact arguments and output. The first
replay wrapper returned before its WinExe child; its generated image is retained,
and the corrected wrapper waits for the owned process and records exit zero.
Normal GUI shutdown releases all graphics leases without owner errors.
Evidence: `AuthoredCameraPolishAweGui01` and
`AuthoredCameraPolishAweUi04/interaction-acceptance.json` under the existing output root.

Pseudo-localization exposed clipped inspection guidance beside disabled commands.
Shared `4e89ef41` hides commands when there is no selection or history; AWE
`2b5a8970` adopts pin `6bd2d2fe`. Its incremental locked Full Release build passes
with the same 195/104/zero warning counts and zero errors. Actual English and
pseudo-localized screenshots show the complete prompt at the same window size;
camera pose, lens and request remain retained. Evidence:
`AuthoredCameraPolishAweBuild02` and `AuthoredCameraPolishAweGui02`.
Physical keyboard input remains unverified because Windows refused foreground
activation. Earlier harness failures retain their receipts: ComboBox items require
their popup HWND, the Assets group must be expanded before Models navigation, and
the separate PickerHost dialog is identified by its exact owner HWND. These are
automation corrections, not application fixes. No repeated unchanged math suite
was required for this control-only change.

Remaining program work, including Granny writer fidelity, game rendering,
portraits, the other applications, quality and platform release checks, is unchanged.
