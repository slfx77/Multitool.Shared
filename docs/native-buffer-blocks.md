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
upload uses a one-slot owner. Since October 9, 2026 the posed vertex banks and the
source indices are packed into upload pages of at most 64 MiB (`SceneUploadPacking`),
so a scene holds a few pages per bank instead of one buffer per placement. This
adds per-buffer residency metadata and two allocation-size queries during
initialization beyond the existing scene preflight. It does not claim a memory
or initialization-speed improvement; pooling that metadata requires separate
measurement and must preserve failed-release ownership.

Metadata is O(S + E), where S is the peak created slot count and E the retained
residency-entry capacity. Slot lookup is O(1); growing through a new slot is
O(delta S) amortized. Existing residency bookkeeping and native allocation/map/
release costs are additional. No performance improvement is claimed from source
extraction alone.

## Implementation and adoption

Shared runtime `cb597c13` implements the native owner and its six focused tests.
`b7f27857` adopts it in the standard scene upload adapter. BMT runtime `269e3928`
and project correction `a1b3a7bc` pin `cb597c13`; records are `12b3dadc`. AWE
runtime `6696699`, records `238c8d2`, pins `b7f27857`. These are direct production
uses, with their duplicate buffer creation removed.

BMT's component and build graph are mirrored into its canonical checkout while
preserving the owner's index, staged changes, local Blender tests and analyzer
profile settings. Missing Media.Blender/Direct3D12 references, portable lock and
distribution-notice wiring were reconciled. The entire dirty canonical BMT
checkout is not the tested isolated payload. AWE's main checkout is the actual
tested source. No other application pin changed.

## September 29 validation

Receipts under `TestOutput/archive-waveform-20260914` retain committed source,
pin, log and payload identities:

| Receipt | Result |
| --- | --- |
| `NativeBufferBlocksBuild01`, `NativeBufferBlocksTests01` | `cb597c13`: Full native-test build passes; six cases pass without skips, including actual WARP upload/DEFAULT/readback, aligned physical admission, reuse, stale handles and ownership. |
| `BmtNativeBufferPortable01`, `BmtNativeBufferTests01` | `269e3928` / `cb597c13`: locked portable build and all 49 unchanged affected geometry assertions pass without skips. |
| `BmtNativeBufferGui01` | `a1b3a7bc` / `cb597c13`: locked Windows Release build passes; no GUI launch. |
| `NativeBufferSceneGallery01` | `b7f27857`: locked Windows Gallery build with Full analysis passes. |
| `NativeBufferTransmissionGpu01`, `NativeBufferMultisampleGpu01` | `b7f27857`: 167/81 checks, including shutdown, pass with 34/18 captures. Mounted devices, sources and windows retire successfully. |
| `NativeBufferSceneGallery02`, `NativeBufferOwnershipGpu02` | Gallery fixture correction `a9603f97`: locked Full build and 37 ownership/lifecycle checks pass, with four captures and normal process/window shutdown. |
| `NativeBufferAwePortable01`, `NativeBufferAweTests01`, `NativeBufferAweGui01` | Clean AWE `6696699` / `b7f27857`: locked Full portable/Windows builds and all 53 affected model cases pass without skips. |
| `NativeBufferAweCapture01` | Same AWE runtime/pin: five real native CLI captures exit zero; seven pixel comparisons pass, with zero measured channel error and identical rest/zero/repeat images. |

The first ownership probe failed because cleanup renamed a private controller
field reflected by the development fixture. `a9603f97` uses existing internal
accessors for that controller and the scene upload resource in six Gallery
helpers; production behavior and assertions are unchanged. Failed receipt
`NativeBufferOwnershipGpu01` remains historical evidence. The fixture-only commit
does not require changing AWE's runtime pin.

Emitted warnings are 485 for the Shared native-test build, 923 for each Gallery
build, 1,248/846 for BMT portable/Windows and 561/211 for AWE portable/Windows.
There are no compiler errors or analyzer exceptions. The new native buffer's
S6640 is a narrowly reviewed D3D12 Map pointer requirement; it stays visible,
alongside the existing unsafe scene-upload warning. Unrelated actionable
diagnostics remain outstanding. BMT uses the wrapper's Development profile plus
its existing application analyzers; those builds are not Full release gates.
Every run keeps four GiB free-memory admission. BMT/AWE builds use explicit eight
GiB compiler limits and isolated serial compilation.

These synthetic checks do not establish retail-world performance, injected native
release failures, interactive GUI fidelity or cross-platform/publish readiness.
AWE's capture input is a normalized GLB, not a proprietary-reader parity test;
each CLI capture uses a fresh session. Ownership captures do not add independent
external pixel comparison. Terrain ownership, remaining native viewer adoption,
portraits and the full six-milestone program remain incomplete.
