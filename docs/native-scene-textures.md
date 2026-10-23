# Native scene texture resources

`SceneTextureResources` owns default-heap RGBA8 or float32 textures, shader-visible texture/sampler heaps and
initial persistently mapped upload resources. Its exact selected image set comes from `SceneTexturePixels` and
the same source pose workspace. Original image and sampler indices remain separate identities; equal
names or byte contents are not merged. An absent material texture uses one private white pixel and one
private default sampler. Negative source indices cannot access that fallback.

The caller retains this owner before `Initialize(maximumAllocationBytes, token)`. Initialization is
one-shot, including failure. Before creating any native object, it checks shader-visible descriptor
counts, asks the device for each texture's actual copyable footprint and default allocation, and packs
the footprints into shared upload pages (`SceneUploadPacking`, October 15, 2026) in resource order:
each footprint starts on a 512-byte boundary (`D3D12_TEXTURE_DATA_PLACEMENT_ALIGNMENT`, which every
copy-source subresource offset needs; the buffers' 256-byte range alignment is not enough) and keeps
the adapter's 256-byte row pitches, a page closes when the next footprint would end past 64 MiB, and a
longer footprint gets a page of its own. It then sums the adapter-aligned allocation of every default
texture and of every page, including white. Before the packing each texture had its own upload
buffer, charged a whole 64 KiB granule: a single-level 64 x 64 RGBA8 texture was charged 128 KiB for
32 KiB of default and staging bytes, and is now charged 80 KiB (its committed default texture still
takes one granule). The cap is 1,000,000 texture descriptors and 2,048 sampler descriptors, both
including the private fallback. Exceeding a cap or byte budget rejects the graph rather than
discarding source resources.

`AllocationBytes` reports the admitted peak sum of native committed-resource allocation sizes. Descriptor
and driver overhead, CPU-decoded pixels, managed plans/dictionaries and other scene resources are
separate budget domains. Each actual native upload footprint must fit the existing Int32 mapped-span
domain. Source rows are copied directly into the adapter's placed footprint and row pitch; there is no
additional full-image CPU staging copy. The first recording transfers the entire staging bundle to
the device's [submission retirement owner](submission-resource-retirement.md). It releases staging after
verified GPU completion or definite abandonment, while textures and descriptors remain scene-owned.
`UploadAllocationBytes` and `ResidentAllocationBytes` distinguish retained staging from the admitted peak.
Partial allocation or release failures conservatively retain the whole affected budget count.

Rendering uses the existing shared queue and recorder:

1. Begin the caller's normal shared frame.
2. Call `RecordUploads(commands)` before binding or drawing on the initial frame. It transfers staging
   ownership before recording, copies every supplied mip of each source and white texture once, then
   transitions each from CopyDest to PixelShaderResource.
3. Call `Bind(commands)` to bind the texture and sampler heaps. Resolve exact handles through
   `GetBinding(binding)` and record the material draws.
4. Only after shared `Present` returns successfully, call `CompleteUploads()`.

`RecordUploads` becomes a no-op on later completed frames. The attempted state is set before any copy
or transition call. A recording failure or failed Present requires retiring this owner; a partially
recorded/transitioned graph is never retried. `CompleteUploads` is the caller's acknowledgement of a
successful Present, not a fence-completion proof. The containing native session still proves GPU
retirement before disposing the texture graph. Partial native allocation and failed release remain
owned for cleanup/retry. Deferred staging disposal uses the existing device owner and fence; no queue,
submission, presentation loop or timer is introduced. `Direct3D12Device.VerifyRecording` checks the exact active shared recorder on its owner
thread, and the added `SceneUploadBuffer.Resource` property lends the initialized resource without
transferring its lifetime.

With the default `NativeSceneDisplayFiltering.Declared` preparation policy, minification,
magnification and mip filtering independently map to nearest/linear native choices.
Automatic uses linear spatial filtering; a binding exposes only level zero unless its source sampler requests mipmaps.
The SRV restricts visible levels while the sampler retains its independent minification and magnification choices.
The same prepared image may therefore have both nonmip and authored-mip bindings, including an image/sampler pair
requested by an application draw route that does not occur in a source material. Color and data roles retain their
own view descriptors even when they share one resource.
U/V wrap modes retain Repeat, ClampToEdge or MirroredRepeat. No anisotropy is synthesized. Prepared
color/data mip chains retain their distinct interpretation and exact source identities. RGBA8 color
views decode sRGB while data views preserve UNORM values; float32 textures retain their prepared linear
values. The [higher-precision texture path](native-png16-textures.md) describes PNG16 and DDS16 handling.

Native validation must exercise real footprint row padding, the white fallback, exact distinct image
and sampler identities, all filter/wrap choices, first-frame upload and later-frame no-op behavior,
byte/descriptor rejection, cancellation during preparation and partial recording retirement. A normal
compile and source review establish API/ownership consistency; they do not replace actual texture pixel
or resource-lifetime gates in the renderer.

## Display mip chains (D1 candidate, October 16, 2026)

`NativeScenePreparationOptions.DisplayFiltering` remains `Declared` for existing callers.
`Recommended` explicitly requests trilinear distance filtering (`FilteredDistance(1)`); values
2 through 16 are refused in this slice. The world presenter chooses `Recommended` by default and
offers a separate distant-filtering switch. Sampler wraps and declared magnification remain intact,
including point magnification. Source images, authored mips, samplers, materials and UVs are not
modified. An existing authored prefix is retained exactly and only its missing tail is generated.

RGBA8 color is reduced in linear light. Pure blended/additive uses weight color by alpha; pure
cutouts also retain the original level-zero passing fraction, using the first drawn material in
material-index order when cutoffs differ. Hidden-color fill uses the minimum passing threshold
across every cutout use, so a texel visible to a lower-cutoff material is not recolored. Mixed
opaque/alpha, mask/blend, animated-alpha and other visible color uses use plain reduction. Data
roles always use plain reduction. These choices are reported, including multiple-cutoff use.
Mask vertex alpha other than exactly one, or material alpha outside [0,1], also selects plain
reduction. Blended/additive vertex alpha must stay within [0,1]. The native source path can display
texels or coverage that a vertex-one cutoff would misclassify; source admission is unchanged.

Conservative UV windows may replace only texels outside every drawn use. The upper endpoint is
`floor(maximumUV * size)`, clamped consistently; an exact Repeat endpoint also includes wrapped
texel zero. The older `ceil(maximumUV * size) - 1` equation could exclude an addressed edge texel:
UV 63/64 on a 64-texel image can sample texel 63. A transform, animated coordinates or an ambiguous
wrap prevents narrowing. Completing an authored tail does not rewrite its prefix or perform an
unused window fill. The original level-zero coverage target is measured before window filling.

High-precision images retain their declared pixel levels and sampler policy. Any sampler identity
used by a selected high-precision image stays declared for all bindings sharing that identity;
independent sampler identities can still filter RGBA8 images. No descriptor is added. The report
separately counts affected sampler identities, RGBA8 material-role bindings, affected images and
partially filtered images. Partial images are never counted as fully filtered; these fallback
counts overlap the budget and chain counts.

Optional chains fit the existing retained-pixel allowance and the actual native texture/upload
allocation allowance. Native admission evaluates exact packed upload-page and texture allocations;
its conservative cost-ordered prefix search does not promise the largest possible subset. The same
prefix must also fit the shader-visible descriptor cap, including color/data level-zero aliases.
Descriptor pressure reduces optional chains rather than rejecting an otherwise fitting declared graph.
A rejected optional chain keeps declared levels. The declared graph must still fit its existing budgets.
The retained-pixel allowance is not a total transient-memory cap: RGBA copies, boolean arrays,
frontier/ring list capacities, histograms and temporary alpha/tie buffers are separate. Long helper
scans check cancellation at bounded intervals, including coverage and window inference.

`NativeSceneViewSnapshot.DisplayFiltering` is an immutable completed-admission snapshot for a
filtered scene and is null on the unchanged Declared path. `CaptureWithReportAsync` returns a
`NativeSceneCaptureResult` containing the image and the exact same attempt's report, after the
existing native/source retirement succeeds. Queued captures cannot replace those facts. Existing
`CaptureAsync` retains its image-only contract; failed or canceled attempts return no result.

The candidate's portable tests and native gallery controls are authored but unexecuted at staging.
The gallery checks real checker/cutout readbacks with failing off controls, inset border rejection,
point magnification, authored tails, original coverage targets, precision preservation, budget
fallback and queued report association. Full analyzer builds, portable cases and native receipts
remain required. Oblique anisotropy, N=2/4/8/16 and timing acceptance belong to the next slice.


## Application component views with display mipmaps

Application draw routes retain their original prepared base-color level zero and declared sampler when distant
filtering is enabled. Built-in material views retain the requested display chains. The component SRV exposes one
UNORM level for RGBA8 or the original prepared float components, without an sRGB view conversion.

An unchanged primary or data level is shared by exact prepared-object identity. When both display bases differ,
one original-level resource is added for that selected base-color image. Its adapter allocation and copy footprint
participate in the same optional-chain admission, packed staging pages, upload order and GPU retirement as the
other resources. A rejected optional chain returns to the unchanged declared graph. Sampler descriptions that
match completely share a descriptor; differing descriptions reserve a separate declared component sampler inside
the existing 2,048-descriptor cap. Only selected base-color identities require these extra resources or samplers.
