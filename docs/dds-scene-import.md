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
Actual consumer preparation/admission and original-byte export checks accompany its
exact pin adoption. Prepared AWE GLB exports retain the original compressed bytes,
even after the source file changes. Native GPU and actual window interaction are
separate gates; portable tests alone do not establish rendered output.

Shared source `0a5dd2d` passes Release and **72/72** focused import/DDS/mip cases
without skips. The build reports 104 existing warnings, none in changed files.
Receipts: `DdsSceneSharedBuild01` and `DdsSceneSharedTests01` under
`TestOutput/archive-waveform-20260914/`. This extends the established
[MSFT_texture_dds binding](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Vendor/MSFT_texture_dds),
retaining its explicit image index rather than treating duplicate names or the
ordinary PNG source as the selected DDS identity.

AWE source `c291db0` pins exact Shared `0a5dd2d`; its locked portable Release and
**54/54** selected Models/thumbnail/export cases pass, no skips. The build retains
36 existing warnings with no changed-file diagnostic. `DdsSceneAweBuild01` and
`DdsSceneAweTests01` use the same receipt directory. Source changes are committed;
all portable handles are terminal. The [September 28 GUI follow-up](awt-image-native-gui-20260928.md)
records a fresh locked Windows build, normal startup and an actual native synthetic
BC7 quad render and triangle pick at AWE `45bd444` / the same Shared pin. Private
compressed-DDS model parity, Linux/macOS and current callable review hashes remain
outstanding. No duplicate payload or publication.
