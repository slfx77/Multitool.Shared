# Native ModelDocument rendering

This component is under implementation. It is internal to the optional
`Slfx77.Multitool.WinUI.Direct3D12` project. Applications do not yet instantiate
it, and AWT/NMT browser viewers remain until their native parity checks pass.
The shared WinUI shell, media controls and ordinary non-3D consumers do not
acquire this optional GPU dependency.

`SceneRenderer` implements the existing `INativeViewportRenderer` contract. It
uses the shared `NativeViewportSession`, window-owned device, current surface,
recorder and presentation loop. It creates no browser, second window, second
graphics queue or independent frame scheduler.

## Preparation and ownership

The caller supplies one validated `ScenePoseWorkspace`, its matching
`SceneNormalWorkspace`, and completed `SceneTexturePixels`. Their document and
instance identities must match by reference. Before a native frame, both samples
must be published and the normal workspace must name the exact pose version.
The caller serializes preparation, animation sampling and rendering; version
checks do not make borrowed workspace arrays safe for concurrent mutation.

The controller path supplies `SceneSampleWorkspace`, which publishes positions
and normals together through two private complete CPU pairs. A failed or canceled
sample leaves the active pair drawable. The renderer captures that pair and keys
GPU uploads by its complete sample revision, since different pairs can have the
same local pose version. Switching pairs validates the exact document, selected
scene and placement indices, then reuses the existing draw-order arrays and GPU
owners. Presented sample revision and pair-local pose version are reported
separately. The separate-workspace constructor remains available for callers
that already provide a coherent serialized sample.

The containing native session retains the renderer before initialization. Each
geometry, texture, pipeline and frame-target owner is retained before its first
fallible operation. The renderer borrows the session's graphics lease. Partial
initialization, a failed draw recording or a failed Present permanently disables
further native use of that renderer. The session proves GPU retirement before
disposing its children and retains any failed native releases for retry.

PNG admission checks dimensions, complete chunks/CRCs and filtered zlib image
data before invoking Windows imaging; see [native PNG admission](native-png-admission.md).
Only referenced images are decoded, by exact image index. Encoded and
decoded payload limits are separate. Current decoding returns straight RGBA8 and
explicitly rejects 16-bit PNGs. ICC metadata and orientation do not transform
texture pixels. The first frame is used without mip generation or atlas changes.
Both Windows operations are awaited through actual completion before stream
disposal; cancellation prevents further work and result publication. Native
codec memory and current-operation latency remain external costs.

## Drawing profile

Geometry retains source order, full float positions/normals/colors/UVs and 32-bit
indices. Every placement has its own two vertex banks; immutable index buffers
are shared only for the same exact mesh/primitive index. Failed pose staging
does not publish its private bank. This renderer supplies world-space pose
positions and matching prepared world-space normals, without applying a second
node transform or narrowing skin influences.

The frame uses an explicit row-vector world-to-clip matrix with Direct3D's
zero-to-one clip depth. Rigid negative world determinants reverse the front-face
convention without decomposing source transforms. A conservative Double error
filter uses an exact integer fallback when cancellation leaves the determinant
sign uncertain. Skinned triangles can change
orientation independently; no single joint is used to guess a common reflection.

Material behavior is the shared pipeline's base-color product, opaque/mask/blend
alpha, double-sided rasterization and explicit Lambert or unlit lighting. An
absent material uses white, opaque, single-sided, lit fallback behavior. Undefined
prepared normals retain the normal diagnostic and receive ambient light only.
The shader separately guards an invalid interpolated normal. Source vertex and
material colors are linear; texture RGB sampling and target encoding use sRGB.
Alpha remains linear.

Opaque and mask instances retain source order. Blended instances follow in
decreasing camera depth of their referenced world-space bounds centers, with
original instance index breaking ties. Double intermediates preserve finite
centers/distances across the float coordinate domain. This instance sorting does
not solve intersecting transparent triangles. Camera eye/direction and clip
matrix must describe the same view.
The shared `CameraFrame` overload supplies that transform, eye and forward
direction from one immutable frame also available to inspection. It retains the
camera profile's explicit finite projection limits.

A scene may declare a consumer [screen background](screen-backgrounds.md): an RGBA8
image drawn right after the clear and before every scene draw, over the whole target
through an integer nearest map, with no depth test or write. A scene without one
creates no pass and records exactly the commands described above.

The renderer requests frames on invalidation. Camera/lighting changes retain its
resource owners. The shared [scene controller](native-scene-view.md) supplies
absolute animation sampling, request identity and source/native ownership.
Native transport, camera interaction, inspection and browser-source lease
adapters remain separate integrations. The recorded viewport presentation
generation is not a substitute for browser source identity.

## Budgets and validation

`SceneRenderBudget` separately limits adapter-aligned geometry, textures with
retained upload staging, and current depth allocation. CPU pose, normal and
decoded-image payloads have their own preparation budgets. Draw ordering owns
thirteen payload bytes per instance, reused across complete CPU pairs. Pair
switching validates D placement identities in O(D) time without another array.
Managed headers, descriptor/pipeline storage,
swap-chain storage and driver allocations are outside these payload limits.

The accepted geometry component has actual GPU readback evidence for full-float
vertex lanes, original 32-bit indices, repeated placements and canceled staging.
The pipeline gate includes shader compiler/reflection checks, restricted material
pixel cases and a static gray-textured entry through this renderer. The separate
[atomic native gate](native-scene-atomic-probe.md) exercises complete-pair
admission through eleven actual frames and nineteen complete vertex readbacks.
It checks distinct global revisions despite equal pair-local versions, retained
geometry and pixels after failed/canceled CPU sampling, a later successful CPU sample, camera/aspect
changes and native surface remounting. Its normal gallery build passes with zero
warnings/errors and five assembly/PDB/runtime pairs verified. The paired fixture
uses constant-axis lighting and no source images; it does not extend texture or
material format coverage. Public scene-control ownership/playback has its
[separate native gate](native-scene-view-probe.md); application rendering parity
remains outstanding.

Game-specific terrain, water, lighting, authored mip behavior, additive and
alpha-to-coverage effects, PBR, collision, animated picking and capture remain
explicit extensions or later integrations. The current component does not claim
AWT/NMT rendering parity or removal of their preserved implementations.
