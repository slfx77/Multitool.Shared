# Native typed billboard presentation

Implementation: **31e941f**, compatibility repair **91cf768**, GPU harness
**f9b94be**. Changes are in canonical Shared; AWE adopts the exact latter commit.

## Behavior and ownership

`ScenePoseEvaluator` retains typed facing and reflected-face declarations while
producing the original pre-facing pose. Legacy `SceneValidation.Validate` still
rejects those unlowered declarations. The existing `ScenePresentationWorkspace`
applies typed facing after animation and inherited parent presentation. Descendants
inherit the resulting world correction; source matrices and vertex buffers stay
unchanged. The correction is orthogonal and can include reflection. Scale remains
in the pose, so computing the correction does not invert tiny or large scale values.

The renderer, inspection and collision setup use the same effect detection. Native
preparation checks typed policies before decoding images. Rendering and raster
picking use the same corrected geometry. Source `AuthoredFront` and `DrawnWinding`
rules select the appropriate culling convention, while inspection's Front/Back
filter retains final geometric winding semantics. Camera-facing geometry remains
excluded from visual walk surfaces.

Preview framing uses conservative camera-independent bounds for nested pivots,
document-space anchor offsets and the optional near-camera unfaced state. Camera
updates are transactional; cancellation and invalid sampled geometry retain the
last complete publication. The public evaluator's established near-camera fallback
still returns the original transform before requiring facing interpretation.

## Executed checks

Receipts are in `TestOutput/archive-waveform-20260914/`:

| Receipt | Source and result |
| --- | --- |
| `TypedBillboardCoreBuild02/Tests02` | **91cf768**: Release, 45 existing warnings; **229/229** selected cases, no skips. |
| `TypedBillboardNativeBuild01/Tests01` | **f9b94be**: Release, 25 existing warnings; **109/109** selected cases, no skips. |
| `TypedBillboardGalleryBuild01` | **f9b94be**: actual Windows renderer/gallery Release, zero errors; five existing code warnings and two NU1900 vulnerability-data warnings. No changed-file diagnostics. |
| `TypedBillboardGpu01` | Matching built payload hashes: **15 GPU cases + one mounted lifecycle case**, 27 query batches and 227 final assertions. Zero process/trace failures; two source acquisitions/releases, zero remaining graphics leases, disposal and window closure confirmed. |

The first Core run caught two failures introduced by moving declaration validation
before the existing unfaced fallback and changing its diagnostic wording. The repair
retains the original tests and behavior; the initial receipt remains available.

The GPU harness preserves its original twelve cases and adds three analytic scenes:
an initially edge-on typed card hit away from its unfaced bounds, and reflected
cards with both source windings under each explicit culling rule. Literal expected
source identities, depths and front/back hits are independent of the evaluator.
It exercises the production renderer and fenced readback, plus mounted source
replacement and cleanup. It does not exercise physical mouse dragging/clicking.

All checks use the default 4 GiB admission, isolated compilation and one build node.
Existing restore assets were used; these are not clean-publish or platform results.

## Consumer adoption

AWE tested adoption **761a9a0** pins **f9b94be**. `TypedBillboardAweBuild01`
passes portable Release with 37 existing warnings; `TypedBillboardAweTests01`
passes all **227** selected model/CLI/Granny cases; `TypedBillboardAweGui01`
passes Windows GUI Release with zero warnings/errors, including its exact pinned
Direct3D12 project and copied renderer. The AWE GUI was compiled, not launched.
Its application command and reader implementations are unchanged. BMT's checkout,
Shared pin and paused worktrees remain untouched.

## Remaining work

- Camera-affected skins and explicit authored-front culling through skin deformation
  need additional implementation. The latter is rejected before texture decoding.
- Typed sampled shear and singular axes fail explicitly. Rest-pose admission does
  not prove every animated time; an unsupported later sample fails transactionally.
- Source adapters must supply established mode, axis, threshold and provenance
  semantics. Raw mode numbers never select guessed behavior in Shared.
- Full engine Float32, game-fixture, animation/lighting and interactive parity remain
  open. The existing Core evaluator implements declared ideal geometry.
- Blender's extended billboard constraints/culling remain unimplemented; retained
  schema-5 declarations and their explicit loss reports are unchanged.

This completes a native implementation increment, not the entire billboard feature
or the six-milestone/TB1–TB6 migration program.
