# Native scene texture resources

`SceneTextureResources` owns default-heap RGBA8 sRGB textures, shader-visible texture/sampler heaps and
persistently mapped upload resources. Its exact selected image set comes from `SceneTexturePixels` and
the same source pose workspace. Original image and sampler indices remain separate identities; equal
names or byte contents are not merged. An absent material texture uses one private white pixel and one
private default sampler. Negative source indices cannot access that fallback.

The caller retains this owner before `Initialize(maximumAllocationBytes, token)`. Initialization is
one-shot, including failure. Before creating any native object, it checks shader-visible descriptor
counts, asks the device for each texture's actual copyable footprint, and sums adapter-aligned default
and upload resource allocations including white. The cap is 1,000,000 texture descriptors and 2,048
sampler descriptors, both including the private fallback. Exceeding a cap or byte budget rejects the
graph rather than discarding source resources.

`AllocationBytes` reports the admitted sum of native committed-resource allocation sizes. Descriptor
and driver overhead, CPU-decoded pixels, managed plans/dictionaries and other scene resources are
separate budget domains. Each actual native upload footprint must fit the existing Int32 mapped-span
domain. Source rows are copied directly into the adapter's placed footprint and row pitch; there is no
additional full-image CPU staging copy. The complete native staging allocation remains retained until
final disposal, including after initial upload success. This deliberate policy has a measurable budget
cost and avoids premature upload retirement.

Rendering uses the existing shared queue and recorder:

1. Begin the caller's normal shared frame.
2. Call `RecordUploads(commands)` before binding or drawing on the initial frame. It copies each source
   and white texture once, then transitions each from CopyDest to PixelShaderResource.
3. Call `Bind(commands)` to bind the texture and sampler heaps. Resolve exact handles through
   `GetBinding(binding)` and record the material draws.
4. Only after shared `Present` returns successfully, call `CompleteUploads()`.

`RecordUploads` becomes a no-op on later completed frames. The attempted state is set before any copy
or transition call. A recording failure or failed Present requires retiring this owner; a partially
recorded/transitioned graph is never retried. `CompleteUploads` is the caller's acknowledgement of a
successful Present, not a fence-completion proof. The containing native session still proves GPU
retirement before disposing the texture graph. Partial native allocation and failed release remain
owned for cleanup/retry. No queue, submission, presentation loop, callback-bearing admission or timer is
introduced. `Direct3D12Device.VerifyRecording` checks the exact active shared recorder on its owner
thread, and the added `SceneUploadBuffer.Resource` property lends the initialized resource without
transferring its lifetime.

The current explicit native sampling profile has one source mip only. Automatic means linear;
minification and magnification independently map to all four nearest/linear combinations. LOD is
restricted to zero, no mip chain or anisotropy is synthesized, and U/V wrap modes independently retain
Repeat, ClampToEdge or MirroredRepeat. This limited Automatic profile is not a claim of parity with all
browser consumer defaults. The resources and views use R8G8B8A8_UNorm_SRgb, converting RGB samples to
linear shader values while alpha stays linear. Source pixel preparation remains straight RGBA8 and
explicitly rejects 16-bit PNG pending a higher-precision path.

Native validation must exercise real footprint row padding, the white fallback, exact distinct image
and sampler identities, all filter/wrap choices, first-frame upload and later-frame no-op behavior,
byte/descriptor rejection, cancellation during preparation and partial recording retirement. A normal
compile and source review establish API/ownership consistency; they do not replace actual texture pixel
or resource-lifetime gates in the renderer.
