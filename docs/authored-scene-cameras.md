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

Shared implementation `23ca78e`, final collection-type cleanup `b428bad`; AWE
runtime `c302a11` adopts the exact `b428bad` submodule commit. Focused results:

| Scope | Result |
| --- | --- |
| Core camera validation, composition and complete dumps | 25 passed |
| GLB camera plus existing importer/builder/writer regressions | 55 passed; 12 camera cases passed after test-only analyzer cleanup |
| Blender manifests, visibility and saved-file camera readback | 12 passed, including an explicit actual Blender 5.1 run |
| Python camera construction and schema checks | 3 passed |
| AWE native preparation, legacy decoration, scene union and archive previews | 49 passed |
| AWE locked Windows Release | Zero warnings/errors |
| Actual AWE model browsing | Camera-bearing GLB renders natively; rasterized click hits scene 0/node 0/occurrence 0/primitive 0/triangle 0; source navigation enabled |

Receipts are in `TestOutput/archive-waveform-20260914/AuthoredCameras*`. GUI evidence
identifies seven built payload hashes and the bounded 10,156-byte synthetic input.
PID36784 closed normally and is absent. The first screenshot captured underlying
content; activation showed black AWE content and maximization recovered rendering.
Normal-size startup presentation remains unverified; the cause is not established.
No new GUI PNG publication or private-game camera fidelity check was performed.

The first builds exposed two concrete-collection analyzer suggestions; both were
fixed before the final pin. Observed final portable warning counts were Core 46,
Media 100, Blender nine and AWE 40, including recompiled dependencies and existing
diagnostics. This increment does not close the program's diagnostic backlog.

Blender package version 10 is used for camera-bearing documents; camera-free output
retains its existing package versions. Source metadata stays exact. Native lenses
use checked RNA values; explicit fidelity rows describe scene-global aspect,
finite clipping, unsupported lens ranges and uncertified nonrigid camera transforms.
These qualifications do not claim source-camera render parity. Full AWE migration,
other native fallback paths, portraits, callable reviews and release/platform gates
remain open.

Schema references: [camera](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.schema.json),
[perspective](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.perspective.schema.json),
[orthographic](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/schema/camera.orthographic.schema.json).

## Source inspector integration

Shared `b8178f5`, adopted by AWE `1af373b`, adds authored lens rows and separate
camera/lens metadata to the existing source inspector. Camera identity remains
the original table index; duplicate labels do not merge. Values retain double
precision and source units, with localized labels for infinite far planes and
viewport-dependent aspect. Existing metadata budgets apply across these scopes.

The 43 focused Core cases pass, including signed orthographic extents, optional
perspective values, pseudo-localization and malformed references. Actual AWE
click-to-inspect followed by Open source displays the expected perspective values
and both metadata sections while preserving the native preview and unchecked
export selection. The locked Windows build has zero warnings/errors. PID61952
closes normally. Receipts `LegacyCaptureLensCore*` and `CameraInspectorAweGui01`
retain payload identity and the recurring initial capture/activation limitation;
normal-size startup remains open.
