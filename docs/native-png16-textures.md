# Native sixteen-bit PNG textures

Native scene preparation preserves all source channel bits for PNG grayscale,
RGB, grayscale-alpha and RGBA at depth 16. Windows reconstructs straight RGBA16
for RGB, grayscale-alpha and RGBA. Grayscale without alpha uses
`PngGray16Decoder` to recover original Gray16 words, followed by exact expansion.
It uses the existing native Q16 path only when that path fits the retained
allowance; otherwise authored IDAT scanline/Adam7 decoding preserves the words
without an ImageSharp dependency.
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
the two-byte-per-pixel Gray16 result until expansion completes. The authored
grayscale fallback holds that result, two scanline buffers and bounded inflater
workspace; it does not retain a second complete decoded frame. Native Q16 is
admitted only when its conservative buffers fit the prior decoded-payload
allowance rounded to MiB, with the existing 4 MiB minimum. Encoded data, native
codec workspace and aligned GPU/upload allocations remain separately accounted.
Cancellation never abandons an in-flight Windows operation or its stream.

## Gray16 replacement, November 11, 2026

Shared `f8aba1f9` qualifies the replacement with 39 focused cases and no skips.
The locked Fast Media build reports 61 warnings and no errors. Literal filters,
Adam7 passes, default-image framing, transparent-key words and cancellation are
covered. This changes the grayscale decoder, not the float expansion, shader or
GPU filtering contract; the historical native receipts below are not a fresh
GPU run of the replacement.

## Historical acceptance

Verified Shared runtime: `efb7de1`; AWE runtime: `21a5200`, pinning that exact
commit. Focused Media checks pass 57 cases, including all 65,536 grayscale words
and transparent-key preservation. The unchanged admission/gray-expansion source
passes 47 cases at `fb53eb3`. AWE's 18 focused cases exercise actual model/thumbnail
preparation, retained source replacement, capture admission, malformed input and
original-byte export. No cases were skipped.

`Png16Native04` passes 38 actual preparation cases, eight fenced GPU captures and
60 assertions on the NVIDIA GeForce RTX 4080. Color/data views, low alpha bits,
generated/authored/mixed-depth mips and the RGBA8 control match their independent
expectations. All graphics leases retire and PID45376 exits zero. The earlier
compilation and native failures remain in their receipts.

AWE's locked Windows Release passes with zero warnings/errors. Portable AWE and
Media builds retain 40 and 108 existing warnings respectively; the final Gallery
build reports five existing warnings. No changed-file diagnostics remain.
`Png16AweNativeCapture02` renders the same GLB using `--renderer native` and an
explicit camera on +Z. Capture01's default camera sees the culled back of this
single-sided +Z-facing triangle; its empty image is retained, not counted as a
successful rendered check.

`Png16AweGui01` displays the native texture at normal size (1486 by 933), with no
maximize or resize. Back view faces the source triangle; clicking it gives the
exact generation/scene/node/occurrence/primitive/triangle identity and leaves
export unchecked. Initial black screenshots and a monitor-capture error recover
after fresh window/state acquisition. This establishes normal-size rendering,
not the cause of the earlier capture failure. PID18280 closes normally and is
absent. Receipts are under `TestOutput/archive-waveform-20260914/Png16*`.

`Png16Native02` at `36175e5` establishes a Windows conversion limitation on this
installation: grayscale source words 32768 and 32769 both emerge as 32769 when
requesting RGBA16. RGB16, grayscale-alpha16 and RGBA16 preserve the expected
samples, including nonzero RGB at zero alpha. The attempted native Gray16 request
in `Png16Native03` fails because WinRT rejects that output format with
`E_INVALIDARG`. Its RGB16 transparent-key check passes. At that checkpoint the
grayscale path used ImageSharp's direct `L16`/`La32` channel handling, duplicated
exact words and applied the original PNG `tRNS` marker before float conversion.
The corrected native run above passed. The current decoder replacement preserves
the original words and caller-applied transparent key; earlier failures and
decoded-value evidence remain historical.

The dedicated `--native-scene-png16-probe` checks actual native preparation for the
four legal layouts, transparent RGB, low-byte differences, color/data ownership,
generated/authored/mixed-depth mip contents and exact budgets. Fenced native
captures distinguish adjacent alpha samples across one shader cutoff and check
color/data sampling. A plain sixteen-bit PNG GLB fixture supports the AWE check.

## Authored sixteen-bit DDS levels

Shared `603b72a` extends the existing authored-mip exporter and scene importer to
straight-alpha `R16G16B16A16_UNORM` DDS (DXGI 11). Any sixteen-bit PNG level
promotes the whole chain; eight-bit samples expand exactly by 257. Partial chains
remain partial, every authored level keeps its pixels, and the original base PNG
remains the GLB fallback. Ordinary RGBA8 DDS output remains byte-identical.

The existing PNG exporter accepts borrowed little-endian `Rgba16Image` samples
and writes sixteen-bit RGBA PNGs, preserving low bits and nonzero RGB at zero
alpha. Original grayscale/RGB `tRNS` markers are compared in their sixteen-bit
sample domain. The initial codec-only conversion misapplied these markers;
`Rgba16DdsMediaTests01` preserves that failure and the tests remain unchanged.

All PNG level headers, dimensions and chain lengths are admitted before pixel
decoding. Working-byte accounting covers the wide payload and codec/PNG buffers;
bounded row/chunk work observes cancellation. DDS metadata inspection admits the
wide layout, while RGBA8 APIs continue to reject precision narrowing. Float,
signed, typeless, cube, array and alternate-alpha layouts remain explicit limits.

The separate ModelWriter PNG-only profile retains its lower-mip policy. The
following increment adds precise direct-DDS16 level-zero preparation. General
standalone DDS16 image-viewer adoption remains separate.

Locked Shared Release passes with 108 existing warnings and zero errors; all
234 affected Media cases pass, with no skips. These cover exact channel words,
transparent RGB, every grayscale value, mixed-depth and partial chains, two GLB
export/import passes, metadata-only reads, cancellation and malformed input.
Receipts: `Rgba16DdsMediaBuild02` and `Rgba16DdsMediaTests02`. Earlier renderer/GPU
evidence above remains tied to its recorded source; no new GPU pass is claimed.

AWE `f15784a` pins `603b72a`. Its locked portable Release builds with 40 existing
warnings; all 22 focused Models/thumbnail preparation, original-byte export and
PNG/compressed-DDS compatibility cases pass, no skips. The new independent DDS
fixture includes a distinct fallback, an unused material before the actual bound
material, low channel bits, transparent RGB and a partial authored chain. Invalid
float/typeless layouts and a truncated tail remain explicit failures. Receipts:
`Rgba16DdsAweBuild01` and `Rgba16DdsAweTests01`.
`Rgba16DdsAweGuiBuild01` passes the exact consumer's locked Windows Release with
zero warnings/errors. No GUI was launched or native capture repeated for this
portable codec increment.

Default-frame/ancillary PNG limits in [PNG admission](native-png-admission.md)
remain; no animated-PNG or color-profile interpretation is added.

## Direct DDS16 model conversion

Shared `78597ef` adds `DdsImageDecoder.DecodeRgba16` for borrowed spans/streams
and `DecodeRgba16Level` for a selected authored mip. Output owns exact little-endian
RGBA16 words, including stored alpha and transparent RGB. Reads/copies are capped
at 16 KiB; stream cursors are restored on success, cancellation and failure.
Padding and unselected payloads are skipped, including offsets beyond 4 GiB.
Top-only decoding does not require lower payloads; selected-level decoding admits
the complete declared chain. Unsupported alpha, float/signed/typeless and surface
layouts remain explicit failures. No complete encoded input copy is made.

The registered GLB writer's `dds16-to-png` recipe now preserves selected original,
reader-standard or derived DDS16 level zero as PNG16. Its working-byte budget
accounts for eight-byte pixels and encoding intermediates. These images remain
ineligible for RGBA8 material-channel rewriting and do not enter the narrow pixel
cache. Pixel fidelity reports the exact sample conversion; existing derivation
and omitted-lower-mip rows still report their actual losses. The PNG-only writer
does not silently adopt the Viewer profile's DDS alternatives.

Locked Shared Release passes with 108 existing warnings and zero errors. All 112
affected decoder, image, workspace, writer and blend-preparation cases pass, no
skips, including public GLB publication and independent PNG16 readback. Receipts:
`Dds16WriterBuild01` and `Dds16WriterTests01`.

AWE's GUI/CLI conversion already registers this writer through `ModelWorkflow`.
Its ASE conversion reader retains exact DDS companion payloads in source-form
images; these are separate from the compatibility Viewer/original export path.
AWE `f918746` pins `09c87a2` and passes thirteen focused conversion/job/CLI cases.
The new real ASE/DDS16 fixture reaches the registered GUI job and CLI, independently
reads every emitted PNG16 sample through the bound material, checks unchanged
source bytes and borrowed owners, and verifies the established JSON fields and
failure exit for unsupported float DDS. Item outcome `Unsupported` and feature
fidelity `Degraded` are distinct existing contracts; the first run corrected a
new test that confused them. Production reporting is unchanged.
Receipts: `Dds16WriterAweBuild01/02` and `Dds16WriterAweTests01/02`.
The final portable build retains fourteen existing test warnings and zero errors;
the first build also rebuilt SharpGLTF, reporting forty existing warnings.
`Dds16WriterAweGuiBuild01` passes locked Windows Release with zero warnings/errors.
No new GUI/GPU evidence is claimed.
