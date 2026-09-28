# Compressed DDS scene import

The shared GLB reader prepares embedded BC1–BC5 UNORM and typed BC7 DDS images
through the same portable block decoders used by image previews. Every declared
mip becomes owned RGBA8 PNG storage for the existing native upload path. No mip
is generated, filtered or replaced with a fallback. Partial authored chains remain
partial; incomplete chains and trailing bytes fail explicitly. PNG fallback image
identity remains separate, and MSFT_texture_dds bindings continue to select the
DDS image with the original UV set and sampler.

DDS sRGB formats retain their stored sample values. glTF material roles determine
color versus data interpretation, as for the established RGBA8 DDS path. No gamma
conversion, alpha rewriting or normal reconstruction is added. Unknown/straight
DDS alpha is admitted; premultiplied, opaque and custom source alpha require an
explicit interpretation and remain rejected. BC6 HDR, typeless formats, signed
samples, arrays, cubes and volumes remain outside this adapter. Canonical RGBA8
keeps its existing strict path and exact-layout checks.

The caller's aggregate budget is charged before decoding for all authored RGBA
pixels, PNG working storage and ownership copies, plus one 16 KiB encoded and
64 KiB decoded tile pair. Borrowed DDS bytes are not copied or retained in the
result. Cancellation is checked between bounded reads, blocks, encodes and before
publication. Native renderer/shader implementation and capability policy are
unchanged; this fills the image preparation gap, not a new GPU format uploader.

AWE Models already enters the Shared GLB importer through ModelPreviewBuilder.
Actual consumer preparation/admission and existing export checks accompany its
exact pin adoption. Execution evidence is pending; GUI output remains locked by
the running AWE instance. Native GPU and actual window interaction are separate
gates, and no new rendered-output claim is made from portable tests alone.
