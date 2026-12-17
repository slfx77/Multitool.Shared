# Native image-channel inspection

The existing `ImagePreviewControl` accepts `DecodedImage` as well as native
bitmaps. AWE Textures and Archive/Files use the normalized input. The control
retains its own straight-RGBA copy, keeping producer buffers and original exports
unchanged. Bitmap-only consumers keep their existing presentation and do not
advertise channel inspection: premultiplied pixels cannot recover hidden RGB.

| Display | Interpretation |
| --- | --- |
| RGBA | Original color and alpha over the existing checkerboard |
| RGB | Opaque original RGB, including color under zero alpha |
| Red, Green, Blue | The selected component as opaque grayscale |
| Alpha | Alpha coverage as opaque grayscale |

`ImageChannelConverter` owns the portable pixel conversion. It allocates one
output buffer, checks cancellation at bounded intervals and never mutates input.
The WinUI selector is localized, keyboard accessible and retains an invariant
channel identity. The current mode lasts with the control, including source
replacement and navigation; it is not an additional persistent settings value.
Channel switches preserve zoom and pan. Language changes update captions only.

Conversion runs away from the UI thread with one active pass and one replaceable
pending request. Clear/replacement rejects stale results. `ChannelUpdate` exposes
completion so consumers can drain canceled work on shutdown. The control retains
one RGBA source copy and its current bitmap, with one conversion output; it does
not cache six full-sized variants. Existing nearest-neighbor scaling retains its
separate 64 MiB limit. Caller image-admission limits still apply.

Shared implementation `35fd68f` passes Release with 102 existing warnings and no
changed-file diagnostic. All 31 channel/pixel cases pass (`ImageChannelsSharedBuild01`
and `ImageChannelsSharedTests01`). Actual AWE runtime `2c1c41c`, tested `7575c69`,
adopts that exact pin. Portable Release passes with 14 existing warnings and no
changed-file diagnostic; all 217 selected AWE cases pass; Windows GUI Release
passes with zero warnings/errors, compiled not launched (`ImageChannelsAweBuild02`,
`ImageChannelsAweTests01`, `ImageChannelsAweGui01`). AWE's first build failed on a
missing test-fixture import and reported one new async-cancellation diagnostic;
both were corrected before the final checks. Receipts remain in the existing
canonical `TestOutput/archive-waveform-20260914/` directory.

Pixel correctness, nonaccumulating conversion, source nonmutation and cancellation
have portable evidence. Actual native selector, keyboard, resizing, localization,
replacement/clear and viewport retention still require GUI interaction evidence.
These runs reuse restore assets at default 4 GiB admission; no clean restore,
publish, other-platform or complete AWE migration claim follows.
