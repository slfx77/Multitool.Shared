# Native scene frustum culling

September 28, 2026. Runtime: `0f3fd157a566c1974dce8cdd491fb9ebe608b3bd`.
AWE adoption: `0841265`; its main checkout `271c9db` records the actual interaction.
Milestones 4/6 remain incomplete.

## Implementation

`SceneDrawOrder` caches bounds over indexed, already-posed world positions. Pose
version changes and swaps between sample workspaces invalidate the cache, even
when their local versions match. Camera-only updates reuse it. Morph, skin and
matrix deformation are already included in ordinary pose positions.

`SceneClipVolume` follows the six inward-half-space approach used by Bethesda's
`Rendering/Camera/Frustum.cs`: row-vector matrix, Direct3D depth from zero to w,
and the positive AABB corner per plane. Shared uses the exact shader matrix,
double coefficients and an allowance based on the original Float32 column
magnitudes before cancellation. Boundary contact, invalid bounds, possible
overflow and uncertain comparisons retain the draw. No game margin is imported.

Sky, billboards and camera-facing skins remain conservatively submitted. This
increment changes ordinary draw submission, not scene ownership, allocation of
geometry buffers, inspection candidates or exports. Retained draw indices are
the original source indices. Transparency and additive pass ordering remain.

Ordering plus bounds uses 38 numeric bytes per draw, admitted against a 64 MiB
default allowance before allocation. There are no per-update owned arrays.
For D draws and I referenced indices, changed poses cost O(I); ordinary camera
updates cost O(D + D log D), including sorting. Blended camera-dependent draws
still scan their presented indices. Cancellation is checked per draw and per
4096 scanned references. These bounds do not include GPU/driver costs or establish
completion of the program's source-hashed callable inventory.

## Executed evidence

All receipts are under `TestOutput/archive-waveform-20260914/` in canonical Shared:

- `FrustumNativeBuild02/Tests02`: final test source `e45907c`, Release succeeds
  with 23 existing warnings; 45/45 focused cases pass, no skips. Covers six clip
  faces, boundary contact, actual perspective/orthographic cameras, numerical
  uncertainty, pose-bank invalidation, budget, cancellation and presentation retention.
- `FrustumGalleryBuild02` / `FrustumGpu02`: source `e0f2b95`, 21 native cases and
  493 assertions pass, including existing raster/material/presentation cases and
  mounted source replacement/retirement. The 26-placement scene submits two draws.
  All pixels equal an independently authored two-placement reference; both SHA-256
  values are `f9e5952a77c692dbaaa7c443e3d9e2615ef04fd82231f62ee9e626f36872004d`.
  The clipping-edge triangle remains visible, and picking returns occurrence 24.
  Normal closure releases both source leases and the device.
- `FrustumGpu01` is retained as a failed fixture-budget run: the full fixture
  needed more than 1 MiB for aligned placement buffers. The fixture budget became
  4 MiB; application geometry budgets did not change.
- `FrustumGalleryBuild03`: final test source `e45907c` compiles with five existing
  gallery warnings and none in changed files after cancellation/parameter cleanup.
  Those test-only edits do not change runtime source from `0f3fd15`; the GPU result
  above identifies the exact executed probe version rather than claiming a rerun.
- `FrustumAweGui01`: AWE `0841265` / exact Shared `0f3fd15` passes locked Windows
  Release with 23 existing warnings and no errors. Its actual Models entry point
  renders the compressed DDS GLB, highlights a click, and reports the original
  rasterized triangle identity. Seven assembly hashes and interaction notes are
  recorded; PID 44148 remains open for owner review.

Private AWE level performance, frame-time benchmarks, camera-dependent culling,
broader lifecycle/platform coverage and final release acceptance remain open.
Draw-count reduction is measured; a frame-rate improvement is not claimed.
