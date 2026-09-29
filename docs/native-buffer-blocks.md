# Native buffer-block ownership

`NativeBufferBlocks` extracts BMT's committed geometry block allocation, mapping
and physical-byte accounting into the optional Direct3D12 family. It lives beside
the existing pipeline and descriptor owners in the portable-targeted Shaders
project; actual native operations require Windows and D3D12. No WinUI or
application type is required.

The caller supplies a borrowed device, UPLOAD or DEFAULT heap, physical byte
ceiling and stable slot limit. UPLOAD blocks remain mapped in GENERIC_READ;
DEFAULT blocks start in COMMON. Device-reported allocation sizes, including
alignment, are admitted before native creation through the existing
`ResourceResidencyCache`. Empty owners attach before Create/Map so partial
initialization and failed cleanup remain reachable and charged.

Slots retain their original usable extent and may be backed again after release.
Borrowed block identity changes on replacement; old handles reject later access.
Native access and mutation require the creating thread. Diagnostic counters are
volatile and independently readable from other threads. Disposal stops new access
and retries retained releases; the borrowed device is never disposed here.

`ReleaseBlockAfterRetirement` requires caller-proven completion of all range,
copy and draw users. The owner does not infer a fence, evict live geometry, select
a world policy or record barriers. BMT keeps its byte allocator, staging, pending
copy counts, draw retirement, pressure policy and structured budget exception.
Its geometry arena delegates physical backing and removes the duplicate native
block implementation. Terrain adoption remains subsequent work.

The standard Shared scene renderer also delegates its `SceneUploadBuffer` to
this owner. Both posed vertex banks, source-index buffers and texture upload
staging retain their existing scene-wide admission and retirement checks. Each
upload uses a one-slot owner; native buffer count and size are unchanged. This
adds per-buffer residency metadata and two allocation-size queries during
initialization beyond the existing scene preflight. It does not claim a memory
or initialization-speed improvement; pooling that metadata requires separate
measurement and must preserve failed-release ownership.

Metadata is O(S + E), where S is the peak created slot count and E the retained
residency-entry capacity. Slot lookup is O(1); growing through a new slot is
O(delta S) amortized. Existing residency bookkeeping and native allocation/map/
release costs are additional. No performance improvement is claimed from source
extraction alone.

Implementation and consumer validation are in progress. Focused native checks
exercise mapped upload, DEFAULT copying/readback, exact physical admission,
stable reuse, stale handles, thread ownership and invalid requests. BMT's existing
backing-budget and copy-retirement tests remain unchanged. Synthetic WARP checks
do not establish retail-world performance, GPU failure injection, GUI fidelity,
full migration or release readiness.
