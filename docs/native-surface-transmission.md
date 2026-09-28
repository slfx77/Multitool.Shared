# Native thin-surface transmission

Shared's Direct3D12 scene renderer implements the normalized transmission factor
and texture for metallic-roughness materials. This closes an imported-GLB capability
gap; application adoption and actual rendering acceptance are recorded separately.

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
same renderer. The default independent snapshot allowance is 64 MiB, including
the adapter's alignment and the complete mip chain. Non-transmissive scenes make
no snapshot allocation. Resizing waits for prior GPU work before replacing the
resource or its descriptors. Failed recordings retire their owner instead of
replaying guessed resource states.

Eight texture roles now use contiguous per-material resource/sampler tables.
Original image and sampler identities remain distinct. Identical complete sampler
index layouts share a table; the existing native descriptor limits still apply.
The shader constants occupy 52 DWORDs and the three descriptor tables occupy three,
remaining below the 64-DWORD root-signature limit. Native thumbnail recipe v4
invalidates cached output made by the previous renderer.

Shared `b25e023` is adopted by AWE `baf7346`. The final renderer is `a41fc00`;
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
