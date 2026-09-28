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

AWE selects at most 256 frames with a 256 MiB decoded-pixel budget, retaining its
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

Validation is in progress. The initial Shared build passed; the first focused run
passed 71/72 and exposed an invalid empty-XMP fixture plus the pinned decoder's
metadata/staging behavior. The corrected fixture and explicit layout rejection
remain separate from existing first-frame regressions. Final receipts and consumer
commits will be recorded after their checks complete.

Native GUI interaction remains unverified; desktop interaction is stopped. Check
keyboard selection, narrow layout, long translated labels, failed selection,
zoom/channel retention, rapid replacement and source/window retirement when the
owner resumes interaction. This component does not complete application migration,
other-consumer adoption, whole-program quality review or release readiness.
