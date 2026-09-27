# Typed billboard presentation in Blender

This continues the existing Shared scene/export milestone. Native presentation is
documented separately in `native-typed-billboard-presentation.md`; source adapters,
engine arithmetic and reflected-face raster behavior remain separate obligations.

## Construction

New packages containing an implemented typed rule use version 6. Their
`evaluationVersion` remains 2, 3 or 4 for static, projected-bind or animated
evaluation. Version 5 remains declaration-only. Loading existing version 2–5
packages retains their existing constraint construction.

The importer keeps source actions on each node's controller. Stock constraints on
its presentation child implement node/document locks, node-up, camera-plane,
camera-swung, fixed-up and minimum-arc rules. Independent helpers follow the
pre-facing anchor, avoiding feedback through the faced result. Descendants and
primitives inherit the resulting placement. A separate local mirror applies a
declared axis-aligned reflection before pivot placement.

Declared distance and cone thresholds use binary influences driven by built-in
transform/distance variables and simple expressions. No source-specific constants,
frame handlers, driver-namespace functions or executable text blocks are installed.
Inside an unfaced ball, facing, reflection and anchor offset are disabled and the
pivot offset is canceled, retaining the complete original transform. Node locks
restore the original determinant on the completed axis when Blender's locked-track
constraint constructs a proper frame. This compensation follows sampled scale.

Front/up axes and reflection normals must be axis-aligned for this construction.
Document locks may declare an arbitrary nonzero direction. Missing or unsupported
rules retain explicit unresolved rows. Provenance is retained and reported; it
does not select a different behavior.

## Limits and verification

The writer reports implemented ideal geometry separately from uncertified
floating-point, singular-direction, shear and threshold-edge behavior. Its
conservative 180-degree limit is not a measured engine error. Camera-affected
skinning and reflected-face culling are not established by facing constraints.
Saved Blender files use `mt_billboard_target` as their camera pose; its orientation
is an orthonormal camera frame with +Z opposite view and +Y up.

Current source is under focused validation. The real Blender test saves one
combined animated fixture and reopens it in a separate process with automatic
script execution disabled. Its oracle is Core's explicitly ideal normalized
contract, not a source-engine Float32 implementation. Receipt and consumer
adoption details will be recorded after execution.
