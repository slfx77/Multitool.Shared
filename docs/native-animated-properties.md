# Native animated properties

Runtime revision `633e89f`, with admission repair `bdefa60`, connects sampled property poses to the existing native scene renderer. The source document, material declarations and ordered texture layers remain unchanged.

`SceneRenderer.Draw` reads `SceneMaterialDrawState` from the same published pose used for geometry and normals. Shader constants receive sampled base RGB and alpha, emissive RGB multiplied by sampled emissive strength, and sampled specular color for the metallic-roughness profile. Selected draw factors, including multiplied emission, must remain finite before GPU upload or command recording starts. Alpha mode, cutoff and other raster choices remain the admitted material's declarations.

`SceneGeometryBuffers` supplies the current pose to UV staging for all seven native maps: base color, normal, occlusion, metallic-roughness, specular, emission and specular color. `SceneTextureCoordinateSelection` resolves each map by its unique original source-role layer ordinal, including when different roles share equal bindings. Sampled layer offset, scale and rotation replace that occurrence's rest transform while retaining its coordinate-set selection. Source coordinate arrays are unchanged; wrapping and clamping remain sampler behavior. Visible rendering and offscreen rendering use the same scene pipeline.

`ScenePresentationWorkspace` now publishes inherited `NodeVisibility` without requiring a camera. Selected sky or billboard nodes set `RequiresCamera`; visibility and flipbooks alone do not. The native renderer creates this presentation for visibility tracks and passes its publication through draw ordering, selection overlays and inspection. Hidden ancestors suppress descendants. Camera rejection, cancellation and stale-pose checks preserve the existing publication rules. Core presentation uses the same numeric source-property validation as pose evaluation; that admission does not establish material rendering support.

`SceneAnimatedMaterialSource` closes the broader material-validation allowance enabled by property poses. Native material admission applies this gate to every material reached by the selected scene, including selected materials without their own property tracks. Animated layer tracks also validate their addressed material. Source-backed admission requires all of the following:

- No outstanding source preparation, an explicitly exact alpha declaration, and no other source raster-state declaration.
- Zero `SceneMaterialSummary` issues and agreement between original rest factors and the portable base, specular and emissive defaults.
- A unique native-map occurrence for every retained source layer, with an exact role/binding match, identity swizzle, unit constants and result scale, and unclamped modulation in every consumed channel.

Ambient-color animation remains unsupported. Emission animation on unlit profiles and specular-color animation on unlit or Lambert profiles remain rejected. Folded layers, ambiguous duplicate roles, tinted or arbitrary source programs, other raster declarations and material-summary approximations still require explicit lowering. Numeric curve support does not remove those refusals or establish game-specific lighting behavior. The `bdefa60` repair also rejects unsupported static source lighting models and ignored lighting inputs on unlit surfaces, even when an unrelated property track enables numeric pose sampling.

Recorded validation for `633e89f`:

| Receipt | Result |
| --- | --- |
| `NativePropertiesCoreBuild01` | Build succeeded: 44 warnings, 0 errors. |
| `NativePropertiesCoreTests01` | 92 tests passed. |
| `NativePropertiesBuild01` | Build succeeded: 2 `NU1900` warnings, 0 errors. |
| `NativePropertiesTests01` | All 403 tests passed, including the new property, texture and presentation cases. |

The tests exercise sampled shader factors, original texture-layer identities, admission boundaries and camera-independent inherited visibility. These build and portable-test receipts do not establish GPU pixel results or actual-game fidelity.

At `bdefa60`, `NativePropertiesBuild02` passes (24 existing/upstream/cache warnings,
zero errors) and `NativePropertiesTests02` passes 95 affected cases, including both
new static-lighting regressions. These incremental builds have different rebuild
scopes; their warning totals are not comparative censuses. No changed-file warnings
were emitted. The `NU1900` entries report unavailable cached NuGet vulnerability data.

AWE adoption `6219679 / 633e89f` passes portable Release (46 warnings, zero errors)
and 1,567 selected cases; 132 explicit corpus cases are excluded. The current
adoption `6e0f9e6` pins `bdefa60`. `NativePropertiesAweBuild02` passes portable
Release (24 warnings); `NativePropertiesAweTests02` passes the same 1,567 selected
cases, with 132 explicit corpus cases excluded. `NativePropertiesAweGui01` passes
Windows GUI Release with 22 dependency warnings and zero errors, compiling the
production renderer and upload paths. No changed-file warning was emitted.
No GUI or GPU pixel capture has been run. Consumer interaction, visual fidelity,
clean restore/publish and release/platform acceptance remain open.
