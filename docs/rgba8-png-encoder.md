# Managed eight-bit PNG encoding

The canonical portable Media RGB24/RGBA8 component is qualified by a retained
Release/Full net10.0 Media build (**206 warnings / 0 errors**) and a fresh Tests
build (**291 / 0**, no changed-line diagnostics). Acceptance combines **61
retained R1 passes + 4 fresh R2 passes = 65 distinct cases / 41 methods**;
both runs together performed **69 case executions**, all passing. This is an
explicit composition, not a fresh full-cohort or separate clean-checkout rerun.
Current source/PDB bindings and 16 normal deployment counterparts were verified
(seven retained Media counterparts and nine fresh Tests counterparts). R2's
owners, readers, test lease and matching HOLD returned normally at **19:39:21
UTC**, without timeout, kill or cleanup failure.
Runtime commit: `8ff08964ca3803db2b8aff764122e804557354af`.

`Raw8PngEncoder` serves the unchanged `DecodedImage` RGBA8 route and the
`WritePngRgb` RGB24 route. The initial RGBA8 checkpoint
`707bdc88af1400ece8e4876674f67840bd99ebb0` separately qualified 61 cases / 39
methods. Its original fourteen-finding R1 history and repaired R2 acceptance
remain historical evidence; the current RGB extension is a later checkpoint.
The class rename adds no public type or API.

Both fixed layouts retain Paeth, Optimal compression at every size, and the
former generated physical density (`pHYs`: 3780 x 3780 pixels/metre). RGB24 uses
three bytes per pixel and PNG color type 2; RGBA8 uses four and type 6,
including RGB under zero alpha. No alpha expansion, color transform or authored
metadata processing is introduced. BMT's portable bounded-IDAT/CRC kernel is
reused without a Shared-to-BMT assembly dependency.

The caller owns stable pixels and the open output. Two rows and at most one MiB
of IDAT payload are retained, plus external zlib workspace: RGB row scratch is
`6W + 1` bytes, RGBA8 is `8W + 1`. The IDAT capacity is
`clamp(B*W*H, 1024, 1048576)` for B = 3 or 4. The file route retains its original
RGB prefix/trailing-byte behavior, validation order, one worker, synchronous
noncancelable signature and staged overwrite publication. Failure aborts
IDAT/footer output before compressor cleanup; a bare rethrow preserves the
primary error, and unexpected cleanup failure aggregates both errors.

Focused RGB checks cover literal stride-three Paeth bytes/ties, sliced source
ownership, a changing row crossing the 16-KiB boundary, multiple IDAT chunks,
independent CRC/inflate/readback and exact old-wrapper ancillary/default state.
The three fresh in-memory RGB comparisons reproduced R1's sizes:

| Synthetic pattern | Dimensions | Old PNG bytes | New PNG bytes |
| --- | --- | ---: | ---: |
| gradient | 257 x 129 | 1366 | 1171 |
| noise | 701 x 509 | 1071542 | 1071362 |
| wide | 5463 x 4 | 571 | 619 |

Two outputs shrank and one grew. Both encoders preserved exact pixels and
default metadata. The cost record keeps three single old-first elapsed
observations; JIT/cache/order effects remain and there is no timing threshold
or speedup claim. No PNG payload files were retained. Universal compressed-size
parity and total process-memory peaks remain unqualified; existing output
admission is unchanged.

The RGB R1 raw `passed=false` and `diagnosticReviewPending=true` are preserved:
all 65 cases passed, but Tests reported one new CA1861 finding (Media 206,
Tests 292 warnings, zero errors). It returned normally at 19:32:44 UTC. The
repair only replaced a singleton expected-array assertion with `Assert.Single`
and exact type equality. R2 rebuilt Tests and reran those four affected cases;
production bytes and the other 61 retained case results were unchanged. The
existing PngExporter S6966 warning remains outside changed lines.

RGBA16, complete ImageSharp images, normalization and decoding retain their
existing policies. ImageSharp **3.1.12**, packages and consumer pins are unchanged.
Raw `consumerQualified=false` remains. No consumer build/pin, Windows producer,
native, GUI, corpus, advisory clearance or release qualification follows from
this component checkpoint.
