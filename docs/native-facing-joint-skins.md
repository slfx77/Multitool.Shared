# Native skinning with camera-facing joints

The shared native renderer now evaluates supported facing on selected joints before
forming each skin palette. The mesh must remain outside camera-presented ancestry.
This implements a previously rejected presentation case; it does not establish
source-engine parity or enable all billboard/skin combinations.

Positions use the existing morph-before-skin arithmetic and every admitted authored
influence. Palettes are inverse-bind multiplied by presented joint world matrices.
The mesh transform is not applied again. `ScenePresentationWorkspace` owns bounded
position double buffers and publishes them atomically with matrices and visibility.
Its 64 MiB default budget includes the new position and palette payload. Failed or
canceled updates leave the preceding publication intact; source pose buffers stay
unchanged. `GetWorldPositions` supplies affected skins and otherwise borrows the
ordinary pose. Rigid presentation still uses its separate world correction.

`SceneNormalEvaluator.EvaluatePresentation` uses the same presented joint palettes,
complete inverse-transpose normal maps, authored morph directions and forward
transformed tangents. It records the exact pose/presentation versions. Ordinary
normal evaluation remains independent. The renderer owns separate normal buffers
for its two alternating pose identities; `NativeSceneLimits.PresentedNormalBytes`
bounds their combined numeric payload (default 512 MiB, unused without facing
skins). No frame-proportional allocation or independent animation clock is added.

Camera-only updates restage positions and directions together. Native raster
inspection, portable triangle queries with presentation, selection outlines,
transparent depth ordering and plan-map bounds use the presented positions. Stable
framing excludes these meshes from ordinary bounds and computes a conservative
weighted envelope around their joint-facing pivots. Visual walk collision excludes
them, matching the existing policy for camera-facing rigid objects.

Admission remains explicit for:

- Mesh nodes under sky or billboard presentation: post-skin mesh-facing ordering
  is not implemented.
- Sky-presented joints: mixed sky/world palettes have no finite camera-independent
  framing envelope.
- Camera-dependent joint ancestry outside the selected presentation scene.
- Existing pose limitations, including signed/repeated/non-unit skin weights.
- AuthoredFront skin culling: per-triangle deformation orientation remains open.
- Unsupported facing constructions or sampled sheared/singular facing bases.

`SceneValidation.ValidatePose` is now public so application preparation can use
the same admission as the pose evaluator. It does not promise native material,
culling or export support. AWE's preparation gate adopts this API; AWE currently
emits legacy presentation from its game readers, so typed fixture acceptance alone
is not a claim that a game producer or engine fixture has been migrated.

## Evidence

Implementation is checkpointed before builds. Focused Core, Media and portable
native checks plus the existing real GPU inspection harness are pending. The new
GPU case blends a faced and ordinary joint, checks an off-center covered pixel,
rolls only the camera to require a miss, restores the camera to require the same
hit, then switches the complete pose pair. Existing source-retirement checks stay
in the harness. Consumer adoption and actual GUI acceptance are recorded separately
in WORKING-STATE.md.
