# Native sixteen-bit PNG textures

Native scene preparation preserves all source channel bits for PNG grayscale,
RGB, grayscale-alpha and RGBA at depth 16. Windows reconstructs straight RGBA16
for RGB, grayscale-alpha and RGBA. Grayscale without alpha uses the already pinned
portable image codec to recover original Gray16 words, followed by exact expansion.
Shared normalizes its little-endian samples into linear RGBA float32. Color roles
decode the sRGB transfer function before filtering; data and alpha stay linear.
Original encoded images are unchanged. Ordinary eight-bit chains keep their
existing RGBA8 decoding, filtering and GPU views.

A selected chain containing any sixteen-bit level promotes every requested level
to float32, including mixed-depth authored chains. A single source used for both
color and data has separate interpretations, even without mip filtering. Authored
levels are retained; absent levels use area-weighted generation with odd edges
included. Filtering never associates alpha or renormalizes data vectors.

The renderer uploads `R32G32B32A32_Float` and checks adapter texture, sampling and
mip support before allocating resources. These views need no GPU sRGB conversion.
The existing source identity, sampler, descriptor, upload fence and retirement
owners remain in use. No application shader or playback clock is introduced.

## Precision and memory

This avoids eight-bit quantization. Float32 is still an approximation: one store
of a computed normalized double channel adds at most 2^-25 absolute rounding
error. Division, transfer-function evaluation, repeated mip filtering and GPU
sampling have separate floating-point costs; engine-wide losslessness is not
claimed. The portable checks distinguish all 65,536 input channel values for
both interpretations. Native checks compare independent sample and pixel oracles.

Each float level occupies 16 bytes per pixel. Both requested interpretations and
all retained lower levels count toward the existing pixel budget before Windows
decoding. Conversion temporarily holds an integer RGBA buffer (eight bytes per
pixel for depth 16) beside the retained output; grayscale expansion also borrows
the two-byte-per-pixel Gray16 result until expansion completes. The portable grayscale
decoder uses one worker and a private allocator without pooling; its decoded frame
and copied Gray16 result each occupy two bytes per pixel. Encoded data, codec
working memory and aligned GPU/upload allocations remain separately accounted.
Cancellation never abandons an in-flight Windows operation or its stream.

## Acceptance

Implementation checkpoint: `b51227c`, followed by compilation and probe corrections.
The first focused run passes 48 Media cases and 37 PNG/authored-mip admission cases.
The first two Gallery builds exposed enum qualification and public-wrapper API
errors in the format query. The next two builds pass; native output and AWE
adoption are not yet accepted.

`Png16Native02` at `36175e5` establishes a Windows conversion limitation on this
installation: grayscale source words 32768 and 32769 both emerge as 32769 when
requesting RGBA16. RGB16, grayscale-alpha16 and RGBA16 preserve the expected
samples, including nonzero RGB at zero alpha. The grayscale path now requests
native Gray16 in `Png16Native03`, but WinRT rejects that output format with
`E_INVALIDARG`. Its RGB16 transparent-key check passes. The grayscale path instead
uses ImageSharp's direct `L16`/`La32` channel handling, duplicates exact words and
applies the original PNG `tRNS` marker before float conversion. This correction
still awaits its native rerun. Earlier failures and decoded-value evidence remain.

The dedicated `--native-scene-png16-probe` checks actual Windows decoding for the
four legal layouts, transparent RGB, low-byte differences, color/data ownership,
generated/authored/mixed-depth mip contents and exact budgets. Fenced native
captures distinguish adjacent alpha samples across one shader cutoff and check
color/data sampling. A plain sixteen-bit PNG GLB fixture supports the AWE check.

The existing authored-mip DDS exporter explicitly refuses greater-than-eight-bit
samples. This native renderer change does not remove that separate export limit.
Default-frame/ancillary PNG limits in [PNG admission](native-png-admission.md)
remain; no animated-PNG or color-profile interpretation is added.
