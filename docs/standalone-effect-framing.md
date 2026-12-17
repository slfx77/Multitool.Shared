# Native standalone effect framing

`ScenePresentationWorkspace.HasPreviewGeometry` admits selected indexed geometry
outside sky subtrees. `MeasurePreviewBounds` first uses the existing ordinary-world
bounds. If the selected scene has only effects, it measures all non-sky flipbook
frames and camera-independent billboard envelopes. Unselected scenes and vertices
outside the index stream never supply a framing target. Sky-only scenes still
require a separate camera policy.

Billboard bounds use the indexed posed geometry's distance from its nearest
billboard pivot. Nested billboard pivots add their intervening distances, producing
a conservative sphere about the outermost pivot. Calculations use double precision
and outward-rounded Float32 endpoints; unrepresentable bounds fail explicitly.
This includes source scale and child offsets without sampling camera angles or
modifying source geometry. The envelope can be looser than a camera-specific box.

Flipbook visibility does not change these bounds: every authored frame contributes.
The supplied deformation pose still matters; this is not an envelope over every
skeletal or morph animation time. Ordinary models and levels retain their existing
framing priority. `HasFrameableGeometry` and `MeasureBounds` preserve their original
world-only semantics for existing callers.

AWE's model and GLB admission, preview framing and thumbnails use this policy.
Its admission profile revision invalidates previous thumbnail recipes. Shared
native capture also uses the policy when no explicit bounds callback is supplied.
AWE's ordinary CLI capture retains its explicit `CaptureSceneBounds` adapter:
that adapter preserves the old GLTFLoader morph envelope, source-format unused
vertex behavior and material regrouping. Replacing it with preview bounds would
change existing capture compositions. Copied camera captures remain exact.

This removes the ordinary-geometry requirement for supported standalone effects.
It does not admit transform-animated, sheared, reflected or skinned billboard
configurations that the presentation backend still rejects. Those fidelity gaps,
interactive consumer checks and broader corpus/platform acceptance remain open.
