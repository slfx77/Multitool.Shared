# Explicit image-frame inspection

Milestone 3 extends the existing Shared image decoder and native image control.
AWE Archive/Files is the first consumer; thumbnails still use only the first frame.
No playback clock, autoplay, second image scheduler or replacement source owner is
introduced. Original-file exports remain independent of preview selection.

`ImageFramePolicy` bounds canvas dimensions, selectable prefix length and decoded
RGBA storage. `InspectFrames` reports an admitted prefix and whether discovery is
complete, limited or unsupported. `DecodeFrame` replays that prefix through the
existing ImageSharp decoder, returning owned composited straight-alpha pixels.
GIF, PNG/APNG, WebP animation and uniform classic TIFF pages are supported.
Nonuniform TIFF pages, BigTIFF and WebP metadata before a later selected frame
remain explicit layout limits. Compressed-pixel failures remain possible after
successful structural inspection.

The portable census reads fixed headers and seeks over payloads. A borrowed stream
view gives decoders a relative image origin and cancellation checks at reads; for
TIFF it masks the selected page's next-directory pointer in returned buffers.
Strips remain addressable, original bytes are unchanged and the source is never
closed. Position restoration runs after success, failure and cancellation. Pinned
ImageSharp 3.1.12's async path copies non-memory streams; synchronous decoder calls
through the cancellable view avoid that whole-source staging. Codec CPU work
between reads does not become independently interruptible.

Pixel decoding/compositing remains ImageSharp's implementation. New metadata and
stream code is authored under the root 0BSD license; no upstream decoder bodies
are copied. The pinned WebP metadata reader's skip/read behavior prevents safe
indexed admission across inter-frame metadata. The limitation is reported instead
of rewriting containers or silently discarding content.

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

## Validation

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
