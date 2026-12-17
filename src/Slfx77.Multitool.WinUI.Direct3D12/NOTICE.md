# Native Direct3D12 implementation notices

The device, direct queue, non-pumping fence wait and composition swap-chain
implementation is extracted from the Shared native viewport gallery at
`afdcbcb67527396d5e07e387aa96b280c7d74f1a`:
`NativeViewportProbeDevice.cs`, `NativeViewportProbeGraphics.cs` and
`NativeViewportProbeSurface.cs`. That implementation adapts
BethesdaMultitool's `GpuDevice12.cs`, `D3D12FenceWaiter.cs`,
`GpuCommandRecorder12.cs` and `GpuSwapChainSurface12.cs`, from the native
viewport candidate based on `8d868e72`. The Bethesda and AWE adaptations and
authored Shared implementation are owned application code, copyright
(c) 2026 slfx77. The owner's authorized 0BSD terms apply to this reviewed source
scope. The root license is distributed as `LICENSE.0BSD.txt`; the superseded
first-party MIT copy is no longer included. Donor provenance remains recorded
here. The source-hashed review is in
`docs/validation/native-renderer-owned-license-audit-20261017.json` in the Shared
repository. Genuine dependency licenses below retain their original terms.

The development gallery retains generated marker drawing and its explicit
owned-device removal command. This library contains their shared native
resource ownership, submission and presentation implementation. No Bethesda
game scenes, textures or readers are included.

The normal-map basis calculation in `Scenes/Shaders/Scene.hlsl` is adapted from
BethesdaMultitool `reference.frag.hlsl` at
`9f08c55d2631803a5e39f691e0ad71dc93c250cc`. It retains the guarded tangent/bitangent
normalization, bump scale and back-face basis treatment. Game-specific DDS
conventions, specular masks and lighting routes remain application adapters.
The owned-source attribution and 0BSD disposition above cover this extraction.

Flat-normal presentation follows the missing-NORMAL rule in the
[glTF 2.0 geometry specification](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#meshes).
`ScenePrimitive.NormalMode` retains this source distinction. The shader derives
face normals from the current posed world positions, including skin and morph
deformation, without changing the shared vertex/index domain. Authored tangents
remain source data but do not drive flat shading. Normal maps use the existing
derivative basis. Authored-normal transformation and its singular-map admission
policy remain separate. This is an independent mathematical implementation.

The explicit metallic-roughness profile in `Scenes/Shaders/Scene.hlsl` implements
the equations in [glTF 2.0 Appendix B](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#appendix-b-brdf-implementation)
and the dielectric strength described by
[`KHR_materials_specular`](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_materials_specular).
This is an independent equation implementation; the existing Lambert path remains
separate. Metallic-roughness G/B and specular alpha are linear samples; base color
and emission use sRGB views. The roughness-squared term is floored at 0.0001 for
finite raster highlights. Ambient is the caller's diffuse light, without specular
environment lighting. Colored specular, transmission, clearcoat and other unsupported extensions
require explicit admission failure. Independent authored UV selections are retained
for each supported material map.

The sky pass in `ScenePipelineResources` and the separate projection in
`SceneSkyProjection` adapt Bethesda's `SkyGeometryRenderer12` and
`WorldView3DControl.Frame` at `9f08c55d2631803a5e39f691e0ad71dc93c250cc`.
Sky draws precede world geometry without depth testing or writes, retain depth
clipping, and use perspective rays when the world view is orthographic. Authored
AWE sky shapes remain unchanged; Bethesda's sphere normalization, weather and
celestial layers remain explicit source policies.

The final orange selection outline in `SceneSelectionOverlay` and its line
pipeline adapt Bethesda's `SelectionHighlightRenderer12` at the same
`9f08c55d2631803a5e39f691e0ad71dc93c250cc` checkpoint. It retains the twelve-edge,
depth-independent display policy while using Shared's current posed geometry,
camera correction and existing source-scoped inspection selection.

The wireframe variants in `ScenePipelineResources` follow the cached fixed-function
fill state and single-sample line antialiasing in Bethesda's `NavMeshRenderer12`
at that same checkpoint. Disabling face culling retains back-facing edges,
matching AWE's triangle-edge viewer mode; material alpha and world/sky depth
policies remain those of the shared scene renderer.

The additive pipeline uses the explicit color/depth-state composition of BMT's
`ReferencePipelineFactory12.CreateBlendPipelineState` at that checkpoint.
Its source-alpha/one RGB factors, one/one additive alpha accumulation and effect
pass ordering preserve AWE's `ModelAlphaMode.Add` and the bundled viewer's
`applyAdditive` behavior at `b60c04c55a493e3b65a7d33efb389d4d9beef0de`.
BMT's NIF-specific maximum-alpha accumulation and other authored blend factors
remain separate adapter requirements; this profile does not substitute for them.

`NativeSceneCapture` follows the offscreen flow of BMT's `GpuOffscreenSceneTarget12`
and `NifHeadlessRenderer` at BMT `c94ac2f1`: render into an owned target, submit
without presentation, prove fence completion, copy to a readback heap and return
tightly packed rows with an explicit background alpha. It is reimplemented on
Shared's existing renderer, device and hardened readback owners. BMT's HDR,
multisampling and tonemapping remain renderer capabilities it does not claim.

| Dependency | Version | Upstream source commit | License copy |
| --- | --- | --- | --- |
| Vortice.Direct3D12 | 3.8.2 | `6f9ca59c0c37f5178f15e7fa4e2cd197e4733d08` in Vortice.Windows | LICENSE.Vortice.txt |
| Vortice.DXGI, Vortice.DirectX, Vortice.WinUI, Vortice.D3DCompiler | 3.8.3 | `9e609cb9439c9872aa1b339f177e40ec96f77239` in Vortice.Windows | LICENSE.Vortice.txt |
| SharpGen.Runtime, SharpGen.Runtime.COM | 2.4.2-beta | `6990bcafe124a4c22515ad19cee5a081da8db67b` in SharpGenTools | LICENSE.SharpGen.txt |
| Vortice.Mathematics | 2.1.0 | `fa05ec6dcba48f3f7331791da6dc7f3d866b2ad6` in Vortice.Mathematics | LICENSE.Vortice.Mathematics.txt |

These dependencies declare MIT licensing. The SharpGen package retains its
copyright: (c) 2010–2017 Alexandre Mutel, 2017–2023 Jeremy Koritzinsky,
2023–2024 Amer Koleci. License texts are copied unchanged from the accepted
gallery. They and this notice accompany library build, publish and package
output under `notices/Slfx77.Multitool.WinUI.Direct3D12`.

`SceneTextureResources` and `SceneTextureResource` extend the existing retained
upload owner using the per-mip footprint, row-copy and subresource upload pattern
in Bethesda's `GpuSolidTextureFactory12` at `c94ac2f1`. Shared keeps its
own bounded allocation preflight, single recorder and retirement lifecycle.
Explicit mip samplers use complete generated RGBA8 chains; color RGB is filtered
in linear light and stored as sRGB, while data maps use linear UNORM. Separate
lower chains are retained when the same source is used in both interpretations.
The portable area filter is independently implemented in Media; it includes odd
source edges. Imported DDS/compressed or authored source mip payloads still need
their application adapters.

The project also uses the existing Windows App SDK and shared WinUI graph.
Those projects retain their own licenses and notices. This notice does not
change their terms or claim that transitive Media dependencies are absent.

`NativeSceneGeometryCollisionProvider` adapts AWE's visual-geometry ground ray
and bounded inside-surface recovery policy from `Assets/mesh-viewer.html` at
AWE commit `8c5c9a2dd45faf17176f762845cba089cb3e0fd7`. It queries the existing
complete native pose through Shared's attributed triangle intersection helper.
The adapter reports ground/ceiling support only, without claiming authored game
collision or horizontal wall resolution.

`NativeScenePreview.MoveCommandsOntoPicture` and `NativeSceneOverlayStage.SetCorner`
place the wireframe toggle over the viewport's top right corner as BMT's viewer
does: the `WireframeToggle` element (`Margin="8" HorizontalAlignment="Right"
VerticalAlignment="Top"`, over the `NativeViewport`) of
`src/BethesdaMultitool/App/Controls/BethesdaSceneViewer/BethesdaSceneViewerControl.xaml`
at BMT commit `0c4be2d72d50a0c49d68a56a9bee7ffd36dc234a`. Shared places its
existing toggle and the Overlays button there, below its own Statistics strip
(Core's `Presentation/SceneOverlayCornerLayout.cs`), and only for a host that
asks; BMT's markup, its Checked/Unchecked handlers and its renderer-state
visibility are not copied. BMT is Zero-Clause BSD and the donor's path history
names the owner, slfx77.
