# Native sixteen-bit PNG textures

Native scene preparation preserves all source channel bits for PNG grayscale,
RGB, grayscale-alpha and RGBA at depth 16. Windows reconstructs straight RGBA16;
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
decoding. Conversion temporarily holds one integer RGBA buffer (eight bytes per
pixel for depth 16) beside the retained output. Encoded data, Windows decoder
working memory and aligned GPU/upload allocations remain separately accounted.
Cancellation never abandons an in-flight Windows operation or its stream.

## Acceptance

Implementation checkpoint: `b51227c`, followed by compilation and probe corrections.
The first focused run passes 48 Media cases and 37 PNG/authored-mip admission cases.
The first Gallery build exposed an ambiguous `Feature` enum reference; it is being
corrected before native execution. Native output and AWE adoption are not yet accepted.

The dedicated `--native-scene-png16-probe` checks actual Windows decoding for the
four legal layouts, transparent RGB, low-byte differences, color/data ownership,
generated/authored/mixed-depth mip contents and exact budgets. Fenced native
captures distinguish adjacent alpha samples across one shader cutoff and check
color/data sampling. A plain sixteen-bit PNG GLB fixture supports the AWE check.

The existing authored-mip DDS exporter explicitly refuses greater-than-eight-bit
samples. This native renderer change does not remove that separate export limit.
Default-frame/ancillary PNG limits in [PNG admission](native-png-admission.md)
remain; no animated-PNG or color-profile interpretation is added.
