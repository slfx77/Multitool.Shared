# Native scene framing

Worlds may declare `WorldSceneDocument.PreferredAspectRatio` alongside their opening
vertical field of view. The native world presenter uses it only when its
`UsePreferredAspectRatio` option is true; `SetUsePreferredAspectRatio` changes that
choice without replacing geometry, changing the camera pose or resetting playback.
The application owns its control and which games opt in. Null retains the existing
full-surface behavior. This contain policy is independent of the authored-camera
lens's existing crop-to-fill aspect.

`SceneViewportFraming` fits a centered integer content rectangle. It rounds the
limited axis down, never below one pixel, and puts an odd extra bar pixel on the
right or bottom. Projection uses the resulting physical aspect. The full surface
and capture dimensions stay unchanged; bars are opaque black, and scene clear,
geometry, selection outlines and screen backgrounds stay inside the rectangle.
Input over bars is inert. Picking retains the original full-target pixel and
derivative-quad parity while rays use content-relative pixel centers. Resize and
appearance changes expire old input/capture evidence through existing ownership.
Application draw routes receive that exact rectangle as `NativeSceneDrawContext.Framing`
and its current `ViewportTranslation` (zero for color, the negative original
derivative-quad origin for inspection). They retain the bound clipping and derive
screen coordinates from these values, not from the inspection target's 2x2 size.

Active framing survives appearance copies and capture-state JSON (version 4 when
nonnull), and contributes its exact ratio and fit-policy identity to thumbnail
keys. Null keeps legacy capture JSON and thumbnail identity. A saved state still
does not serialize a live screen-background source or its frame counter. Core,
capture, cache, input-mapping and opt-in native background tests cover this contract;
source completion is not evidence of native or application acceptance.

`ScenePoseBounds.Measure` consumes a complete `ScenePoseWorkspace`. It reuses the current rigid, morph and skin positions and measures only the indexed geometry of that selected scene. Duplicate node labels and shared primitive instances retain their actual placements. Unreferenced vertices cannot expand the frame. Empty geometry returns null; an unsampled workspace fails explicitly. The immutable result does not borrow source buffers. Measurement takes O(instances + indices) time and O(1) auxiliary space, with cancellation between instances and every 4,096 indices. Callers serialize it with pose sampling.

`Bounds3` preserves finite endpoints. Its sphere is measured around the rounded Float32 center, so rounding a midpoint does not silently reduce the radius. Intermediate endpoint differences and the radius use double precision. This permits inspecting very large bounds without promising that the rendering profile can frame them.

`CameraFraming` provides perspective and orthographic fits using `CameraFrame`. Callers supply the actual viewport aspect, eye direction, up hint, and minimum radius in document units. Perspective fitting accounts for the narrower horizontal or vertical field of view; orthographic fitting accounts for the narrower viewport dimension. Both reserve explicit padding and calculate clipping from the actual representable eye. All eight corners must lie inside the resulting Float32 matrix's clip volume; unrepresentable framing fails without replacing an existing camera.

This is shared portable framing, not an application migration or a camera gesture controller. It does not infer a game's front axis, unit conversion, movement speed, walk height, visibility extensions or collision policy. AWT's model and level orientations remain adapter choices. Its previous viewer's exact distance and clipping heuristics are not copied: this fitter contains the requested bounds even in portrait viewports. Application adoption still requires actual native camera, texture, animation and interaction checks.

The maintained tests cover selected duplicate placements, unreferenced vertices, retained bounds after resampling, morph and skin deformation, empty/unpublished/canceled workspaces, endpoint rounding, explicit units, portrait/wide views, top-view roll, and unrepresentable geometry. Execution evidence is recorded separately; source presence alone is not validation.

`ScenePresentationWorkspace.MeasureRestPreviewBounds(maximumPoseBytes, cancellationToken)`
provides reusable rest preparation for the selected scene. It creates an independent
pose workspace, samples rest geometry and applies the existing preview framing
policy: ordinary indexed geometry first, otherwise conservative non-sky effect
bounds. It does not replace a published animated pose or change the presentation
version. The explicit pose-payload budget is separate from presentation storage,
evaluator scratch and the retained source. It is a rest frame, not a full-animation
envelope or renderer capability certificate.

Portable callers can retain this independent rest-framing path. Native preview
adapters can instead construct `NativeScenePresentation` without bounds. The
existing renderer request then prepares its coherent rest sample, checks selected
materials, and measures preview bounds on the preparation worker. Framing and
rendering borrow that same sample; adapters do not allocate another rest pose.
Explicit specialized bounds remain supported, and explicit-camera capture keeps
its existing preparation policy.

The controller retains a pending candidate alongside the current viewport.
CPU capability rejection, empty bounds, or a failed framing callback retires only
the candidate. The previous source, camera and controls remain usable. A successful
candidate is committed through the same request owner; only then is the old
viewport retired. Full predecessor preparation is drained before starting another
factory, including when several requests are canceled before reaching acquisition.
Clear and shutdown also drain that work. This bounds active preparation, not the
size of all source data or the metadata of queued requests.

`NativeSceneCapabilityException` identifies unsupported CPU scene behavior.
Acquisition, malformed input, allocation budgets, image decoding, GPU activation,
and cleanup failures retain their distinct categories. Failed cleanup remains
reachable through existing request ownership. No fallback treats it as successful
retirement. Immutable measured bounds are retrieved on the UI thread in constant
time; sampling, material checks and bounds traversal remain worker costs.

AWE's GUI adapter adopts this route for imported/shared scenes and existing game
model adaptations. Its CLI admission/capture behavior remains separate. The
native preparation and scene-selection probes exercise the real controller and
presenter; execution receipts, application adoption and visual fidelity remain
separate acceptance evidence. This change alone makes no measured latency claim.
