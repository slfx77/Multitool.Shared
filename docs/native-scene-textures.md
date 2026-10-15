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

Minification, magnification and mip filtering independently map to nearest/linear native choices.
Automatic uses linear spatial filtering; LOD stays at zero unless the source sampler requests mipmaps.
U/V wrap modes retain Repeat, ClampToEdge or MirroredRepeat. No anisotropy is synthesized. Prepared
color/data mip chains retain their distinct interpretation and exact source identities. RGBA8 color
views decode sRGB while data views preserve UNORM values; float32 textures retain their prepared linear
values. The [higher-precision texture path](native-png16-textures.md) describes PNG16 and DDS16 handling.

Native validation must exercise real footprint row padding, the white fallback, exact distinct image
and sampler identities, all filter/wrap choices, first-frame upload and later-frame no-op behavior,
byte/descriptor rejection, cancellation during preparation and partial recording retirement. A normal
compile and source review establish API/ownership consistency; they do not replace actual texture pixel
or resource-lifetime gates in the renderer.
