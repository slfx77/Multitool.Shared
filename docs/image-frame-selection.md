# Explicit image-frame inspection

Milestone 3 extends the existing Shared image decoder and native image control.
AWE Archive/Files is the first consumer; thumbnails still use only the first frame.
No playback clock, autoplay, second image scheduler or replacement source owner is
introduced. Original-file exports remain independent of preview selection.

`ImageFramePolicy` bounds canvas dimensions, selectable prefix length and decoded
RGBA storage. `InspectFrames` reports an admitted prefix and whether discovery is
complete, limited or unsupported. `DecodeFrame` replays that prefix through the
native Q16 decoder and the authored PNG/APNG patch compositor, returning owned
composited straight-alpha pixels.
GIF, PNG/APNG, WebP animation and uniform classic TIFF pages are supported.
Nonuniform TIFF pages, BigTIFF and WebP metadata before a later selected frame
remain explicit layout limits. Compressed-pixel failures remain possible after
successful structural inspection.

The portable census reads fixed headers and seeks over payloads. A borrowed stream
view gives decoders a relative image origin and cancellation checks at reads; for
TIFF it masks the selected page's next-directory pointer in returned buffers.
Strips remain addressable, original bytes are unchanged and the source is never
closed. Position restoration runs after success, failure and cancellation.
`NativeImageFrames` reads the bounded borrowed view directly; it does not stage a
whole-source managed copy. Native codec workspace remains additional, and codec
CPU work between reads does not become independently interruptible.

GIF, WebP and TIFF pixels use the existing Magick.NET Q16 adapter. PNG/APNG uses
authored chunk validation, bounded frame views, native patch decoding and managed
compositing. Metadata and stream code is authored under the root 0BSD license;
no upstream decoder bodies are copied. The existing indexed WebP inter-frame
metadata refusal remains a policy boundary inherited from the earlier decoder;
this replacement does not expand that admission.

AWE Archive selects at most 256 frames with a 256 MiB decoded-pixel budget, retaining its
64 MiB encoded-image and 16,777,216-pixel first-frame limits. Prefix storage reserves
`(frame count + 2) * RGBA canvas bytes`: retained frames, one scratch canvas and the
returned array. Codec working memory, metadata and the UI's existing display
buffers are additional; this is not a total process-memory guarantee. First-frame
preview remains usable when additional-frame discovery fails or exceeds policy.

The native selector exposes stable zero-based identities and live-localized,
one-based labels. It requests work from the existing host, preserves viewport and
channel state for same-source changes and hides itself for fewer than two choices.
AWE sends frame/mip choices through its one serialized input and latest-only job,
rejects stale source/results, restores the displayed choice on failure and drains
work before releasing prepared input and its original lease.

## Shared SDK migration, November 11, 2026

The replacement removes the public overload
`DecodeFirstFrame(Stream, IImageDecoder, DecoderOptions, CancellationToken)`.
No owned application calls that overload. The retained format-name overload
continues to serve the owned NMT callers; it is not a substitute for an arbitrary
external decoder, allocator or `DecoderOptions` configuration. External SDK
callers must migrate explicitly: this is a source and binary compatibility break.

Malformed or unrecognized Shared image input now reports `InvalidDataException`;
capability refusals retain `NotSupportedException`. Caller cancellation and source
I/O failures retain their existing propagation and ownership behavior. Owned app
CLI behavior is preserved separately from the removed SDK surface. Historical
ImageSharp comparisons remain test-only; applications still using ImageSharp
directly retain their own dependency and advisory obligations. See the
[dependency decision](dependency-imagesharp-20261011.md) for the complete API scope.

The decode-time tolerance for an absent final PNG IEND is confined to alpha
inspection; texture decoding requires IEND. Signature-only original-PNG
passthrough remains unchanged and does not validate the container. Alpha
inspection now rejects malformed later APNG pixel data even where the previous
full-load decoder tolerated it; this is an explicit malformed-input tightening,
not a change to valid frame identities or animation compositing.

Alpha inspection also corrects the previous ImageSharp 3.1.12 decoder's
little-endian reading of sixteen-bit PNG tRNS keys. Keys and source pixels are
compared in the full big-endian sample domain before RGBA8 quantization:
an exact key is transparent, while a different low byte remains opaque.
This intentionally corrects the old result for non-byte-symmetric keys;
byte-symmetric keys retain their prior result. See the PNG specification's
[integer byte order](https://www.w3.org/TR/png-3/#7Integers-and-byte-order) and
[transparency rules](https://www.w3.org/TR/png-3/#11tRNS).

## Historical validation

Shared **69850e5** passes Release and all **76** focused frame/thumbnail cases,
including encoded GIF/APNG/WebP, both TIFF byte orders, the explicit WebP metadata
limit, cancellation, cursor restoration and four no-whole-source-copy checks. The
build reports 106 existing warnings and no diagnostic in changed files. The narrow
CA1835 suppression in the stream test intentionally exercises the array overload;
the adjacent assertion exercises the recommended memory overload.

Receipts are `ImageFramesSharedBuild02` and `ImageFramesSharedTests02` under
`TestOutput/archive-waveform-20260914/`. Initial Build01/Test01 remain recorded:
71/72 passed before the corrected nonempty XMP fixture, explicit pinned-codec
boundary and direct-read repair. Existing first-frame regression expectations
were not weakened. AWE's exact-pin adoption **9d9e8b9** (recorded at **8b6bc9f**) passes portable Release
(37 existing warnings, none in changed files) and all **117** selected consumer
cases without skips. Its `ImageFramesAweBuild01/Tests01` receipts include the new
frame cases and existing mip/input-retirement/thumbnail/ordinary-image behavior.
`ImageFramesAweGui01` stops at output copy with MSB3021/MSB3027: running AWE
PID 40592 locks six shared DLLs. This is not a completed GUI build or an accepted
payload; no new payload hashes are claimed for that historical attempt.
The owner subsequently authorized closure and the current GUI follow-up below.

The [September 28 GUI follow-up](awt-image-native-gui-20260928.md) passes the
current locked Windows build/startup, GIF/APNG frame choices, keyboard selection
and pseudo-localization retaining the chosen frame. Narrow layout, failed selection,
zoom/channel retention, rapid replacement and full source/window retirement
coverage remain. This component does not complete application migration,
other-consumer adoption, whole-program quality review or release readiness.

AWE **da84538** also adopts the existing Shared frame decoder/selector in Textures
at exact pin **0a5dd2d**. The pane's single latest-only job handles both frame and
mip selection with source-generation checks and selector restoration on failure.
Its first frame retains Textures' existing managed-array pixel limit; additional
frames use the same 256-frame / 256 MiB prefix policy. DDS/OMT interpretation,
game image discovery/material precedence and full-resolution first-frame PNG
exports remain unchanged. Partial discovery never claims a complete frame total.
Portable Release and **60/60** focused consumer cases pass; Windows Release has
zero warnings/errors and actual startup succeeds. Receipts use `TextureFramesAwe`
under the same root. Actual Textures interaction passes red/blue frame changes,
one-based details, 100% zoom/Red-channel retention, and navigation retention.
The static thumbnail stays on frame one. The GUI also exposed a pre-existing
APNG header-identification failure; AWE `7366156` keeps metadata identification
on the first frame, retaining source depth and transparency declarations. Tested
source `e49de8a` passes portable Release and **19/19** metadata cases. Its final
Windows Release has zero warnings/errors and actual startup passes
(`TextureFramesMetadataAweGui01`); the metadata-label correction was not replayed
through another picker. AWE
`docs/shared-image-frame-selection.md` records scope and remaining acceptance.

## Files failure recovery and retirement — October 4, 2026

AWE `886c49f5` at exact Shared pin `535f8b87` passes the existing Windows
Release Full-profile build with zero warnings/errors, normal 4 GiB admission
and isolated compilation. The initial receipt incorrectly read the caller's
exit variable instead of the build function's returned zero; the corrected
receipt retains that mistake and the actual output identities. No rebuild was
needed to correct the record.

Actual Files interaction verifies a structurally valid APNG whose second frame
has invalid compressed data. Frame 1 remains usable; selecting Frame 2 reports
the decoder failure, restores Frame 1 and preserves its red pixels. A valid
APNG subsequently displays its blue second frame. Consecutive image selections
end on the expected green image without a stale frame selector or error.
Refreshing the same source folder and selecting that image also succeeds.

Native Close terminates the application, and all eight fixture files remain
byte-identical and permit exclusive read/write opens afterward. The harness's
extra zero-exit assertion has no captured exit code; its failure is retained.
This proves observed closure and fixture release, not exit zero or a complete
handle census. The tiny fixtures do not establish decoding still in flight at
replacement. Different-folder replacement, Textures failure recovery and wider
lifecycle/DPI checks remain open. The first malformed-fixture attempt was
tolerated by the decoder and is explicitly excluded from failure-recovery evidence.

Receipts and reviewed native screenshots:
`TestOutput/archive-waveform-20260914/image-frame-retirement-20261004-build.json`
and `ImageFrameRetirementGui20261004/{review.json,result.json,ui-events.jsonl,ui-tests.ps1}`.
The [visual review page](awe-visual-review-20260930.html#image-recovery) references
the original images in place. No runtime source or consumer pin changed.
