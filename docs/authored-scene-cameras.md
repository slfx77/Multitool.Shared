# Authored scene cameras

The normalized scene retains source cameras separately from the user's interactive
viewing camera. Camera tables preserve index order, duplicate names, unreferenced
entries, node bindings and metadata. Camera nodes retain the original hierarchy and
animation paths. No source camera is automatically selected when opening a model.

## Contracts and input

`ModelDocument.Cameras` contains `SceneCamera` definitions with exactly one
`ScenePerspectiveCamera` or `SceneOrthographicCamera` lens. `SceneNode.CameraIndex`
references that table. A source camera faces local negative Z with local positive Y
up. Lens parameters are doubles. Perspective aspect and far-plane absence remain
explicit; they mean viewport-dependent aspect and an infinite far plane.

Validation follows required glTF numeric constraints. It preserves unusual positive
fields of view and nonzero negative orthographic magnifications; interactive viewer
limits do not rewrite source data. Composition remaps camera references and native
metadata targets by source identity. Node instance scale does not change a lens.
Inspection and complete source dumps expose cameras and original bindings.

Shared imports camera declarations directly from the original JSON under existing
allocation and cancellation limits. Camera and lens extras use the established
`glTFIndex`/`glTFExtras` metadata envelope. Re-export retains that envelope; this is
semantic source-data preservation, not byte-identical JSON rewriting. AWE's original
GLB export continues to retain the original whole-file bytes.

The vendored SharpGLTF validation patch uses its serialized double fields instead
of public float projection helpers, and permits nonzero negative orthographic
magnifications. Its imported license remains MIT. The patch manifest and combined
artifact retain exact upstream and changed-source hashes.

## Outputs and presentation

GLB retains camera declarations, node bindings and scoped camera metadata. Unit
conversion scales clipping distances and orthographic magnitudes once; field of
view and aspect remain unchanged. Camera-only output is supported without changing
the existing empty-document skip policy. Unrepresentable conversions stay explicit.

Blender output retains source declarations and identifies restrictions of Blender's
camera/render model separately from original metadata. Native camera creation and
its exact supported lens domain are covered by the package/importer tests.

Otherwise supported camera-bearing GLBs can use the existing native viewer and
capture path. This increment does not claim authored-camera selection UI, lens
animation support or complete retirement of every retained browser path.

## Validation

Implementation and focused validation are in progress. Final source commits,
consumer pin, test results and GUI evidence will be recorded at the checkpoint.

Schema references: [camera](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.schema.json),
[perspective](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.perspective.schema.json),
[orthographic](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.orthographic.schema.json).
