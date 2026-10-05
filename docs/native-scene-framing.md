# Native scene framing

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

AWE's portable admission returns these measured bounds to its native presenter.
Opening or switching an imported/shared scene therefore removes one duplicate
rest-pose allocation and evaluation. Renderer-specific material checks and the
renderer-owned coherent sample still run; this is not a single-pass preparation
pipeline or a measured latency claim. Camera policy and source lifetime stay with
their existing owners.
