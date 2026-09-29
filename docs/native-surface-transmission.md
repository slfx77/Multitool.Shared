# Native thin-surface transmission

Shared's Direct3D12 scene renderer implements the normalized transmission factor
and texture for metallic-roughness materials. This closes an imported-GLB capability
gap; application adoption and actual rendering acceptance are recorded separately.

Animated source texture transforms are now integrated through GLB, Blender and
native presentation. See [animation and AWE evidence](animated-transmission-materials.md).

The implementation follows the [KHR_materials_transmission model](https://github.com/KhronosGroup/glTF/blob/main/extensions/2.0/Khronos/KHR_materials_transmission/README.md):
transmission replaces dielectric diffuse energy, retains specular reflection, uses
the texture's linear red channel and base-color tint, and remains independent of
alpha coverage. Fully metallic surfaces transmit no light. Each map retains its
own UV set, transform and sampler. A zero factor does not discard or bypass
validation of an authored texture binding.

The renderer draws the sky and opaque/masked non-transmissive geometry, snapshots
that color, then draws transmission followed by ordinary blending and additive
effects. The snapshot is immutable during those draws. Transmission therefore
includes opaque scene geometry but does not recursively transmit other transparent
layers. Intersecting transparent triangles retain the existing placement-level
ordering limitation. Sky transmission remains explicitly unsupported.

Roughness uses a screen-space mip approximation, modulated by IOR; IOR one keeps
the sampled scene sharp. Dual-source blending separates authored coverage from
the composited snapshot alpha, preserving transparent capture backgrounds. The
[mapped D3D12 factors](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/ne-d3d12-d3d12_blend)
retain existing blend/additive behavior for non-transmissive surfaces. The mip chain averages decoded linear color and stores
sRGB bytes, matching the existing native output. This is a bounded raster preview,
not volume refraction, path tracing, HDR environment lighting, or an exact
microfacet convolution. No thickness, attenuation distance or displacement is
invented. These preview limits do not modify stored materials or export rules.

`SceneOpaqueSnapshot` follows Bethesda's opaque-scene snapshot resource ordering:
unbind targets, copy the color surface, restore its render-target state, and sample
only shader-readable subresources. Live rendering and offscreen capture share the
same renderer. Four-sample transmission also copies the original color samples;
sharp transmission reads the corresponding `SV_SampleIndex` through an sRGB
multisample view. Only transmissive draws use sample-frequency shading. Between
LOD zero and one, sampling interpolates from that exact sample into the resolved
mip chain; rougher levels retain the existing approximation. Both copies remain
fixed across overlapping sheets. See Microsoft's [sample-frequency semantics](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-to-get-sample-position).

The default independent snapshot allowance is 256 MiB, including both adapter-aligned
resources and the complete mip chain. This preserves the previous approximate
maximum dimensions when adding four retained color samples per pixel. Both costs
are admitted before replacement allocation; explicit caller limits still apply.
Non-transmissive scenes make
no snapshot allocation. Resizing waits for prior GPU work before replacing the
resource or its descriptors. Failed recordings retire their owner instead of
replaying guessed resource states.

Eight texture roles now use contiguous per-material resource/sampler tables.
Original image and sampler identities remain distinct. Identical complete sampler
index layouts share a table; the existing native descriptor limits still apply.
The shader constants occupy 52 DWORDs and the four descriptor tables occupy four,
remaining below the 64-DWORD root-signature limit. Native thumbnail recipe v7
invalidates cached output made by the previous renderer.

The sample-preserving repair is verified at `d5cc13b` (implementation `8d0110c`).
All 73 focused native limit/cache/pass cases pass without skips at `8d0110c`;
the final commit only qualifies the D3D12 view enum for the Windows build.
Native Release retains 26 existing warnings and Windows gallery Release retains
31 (including rebuilt dependencies), with no changed-file diagnostics.
The actual four-sample transmission probe passes **128 checks and 26 captures**.
The unchanged full-glass comparison now has zero differing pixels, including the
previously failing edge. The new overlapping clear/tinted sheets retain the
original opaque backing. On this adapter the resolved mip chain costs 262,144
bytes and the original samples cost 4,194,304: a resolved-only allowance refuses
before submission (fence 36 unchanged), while the exact 4,456,448-byte sum passes
with identical pixels. The ordinary multisample/inspection probe also passes
**76 checks and 17 captures**. Both processes exit zero and are absent; all GPU
leases retire and transmission source acquisition/release counts both equal eight.

Receipts `SharpTransmissionNativeBuild01`, `SharpTransmissionNativeTests01`,
`SharpTransmissionGalleryBuild02`, `SharpTransmissionGpu01` and
`SharpTransmissionMultisampleGpu01` retain exact source and actual payload hashes
under `TestOutput/archive-waveform-20260914`. GalleryBuild01 retains the enum
ambiguity failure fixed in `d5cc13b`. All checks used the unchanged four GiB
admission default. No application pin or consumer acceptance was changed.

Historical single-sample evidence: Shared `b25e023` is adopted by AWE `baf7346`. The renderer is `a41fc00`;
`b25e023` only corrects the GPU oracle's half-alpha clear quantization tolerance.
All 196 focused portable cases pass. The final native probe passes 114 assertions
over 17 live scenes and 24 captures, including transparent-background alpha,
budget refusal, cancellation and complete source/GPU retirement. The existing
texture-transform regression also passes (62 frames, 31 captures).

AWE's locked Windows Release build passes with 26 existing warnings and zero
errors. The actual application accepts the synthetic transmissive GLB through
the native path, presents it, highlights a rasterized triangle pick, and releases
all graphics leases and window owners on normal closure. The attempted named-view
click was rejected by the desktop tool's popup coordinates; it was dismissed and
no camera change is claimed. The default view sees the backing from behind, so
this application interaction establishes integration, inspection and retirement,
not an independent transmission pixel comparison. Pixel evidence comes from the
separate GPU probe. No application fallback or cleanup failure was recorded.

Receipts are under `TestOutput/archive-waveform-20260914/`: `ThinSurfaceNative*`,
`ThinSurfaceGalleryBuild*`, `ThinSurfaceGpu03`, `ThinSurfaceMapRegression01` and
`ThinSurfaceAweGui01`. Initial compile/shader/oracle failures remain recorded with
their repairs. Private-game material parity, richer game-model admission, browser
retirement, broad GUI/lifecycle checks and platform/release gates remain open.
