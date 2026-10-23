# Managed RGBA8 PNG encoder

The canonical portable Media component is qualified by two Release/Full
net10.0 builds and **61 passing cases / 39 methods**. Media reported **206
warnings / 0 errors** and Tests **291 warnings / 0 errors**, with no diagnostics
on changed lines. Current source/PDB bindings and 16 normal deployment
counterparts were verified. All eight owned processes/readers and the test
lease retired normally; the matching HOLD was removed at **19:09:16 UTC**.
Runtime commit: `707bdc88af1400ece8e4876674f67840bd99ebb0`.

Only raw `DecodedImage` PNG output moved to the managed encoder. It reuses
BMT's portable bounded-IDAT/CRC stream kernel without a Shared-to-BMT dependency,
while retaining the former raw wrapper's Paeth, Optimal compression at every
size, straight RGBA8 and generated physical density (`pHYs`: 3780 x 3780
pixels/metre). The internal entry is `Rgba8PngEncoder.EncodeAsync`.

Pixels and output remain borrowed. Two row arrays and at most one MiB of IDAT
payload are retained, plus external zlib workspace. Paeth uses the complete
previous row and PNG's left/above/upper-left tie order. Cancellation is checked
in bounded row/CRC work and output writes. On failure, an outer catch aborts
IDAT/footer output before compressor disposal, then uses a bare rethrow;
unexpected cleanup failure aggregates primary and cleanup errors. Existing
staged file publication and encoded passthrough remain unchanged.

The focused cases verify literal pixels and transparent RGB, old/default
ancillary metadata, independent CRC/chunk/inflate/Paeth readback, first-row and
tie behavior, wide rows, I/O/cancellation ownership, publication, and unchanged
complete-Image/RGB24/RGBA16 policies. Five in-memory comparisons produced:

| Synthetic pattern | Dimensions | Old PNG bytes | New PNG bytes |
| --- | --- | ---: | ---: |
| gradient2d | 257 x 129 | 1243 | 1311 |
| noise | 257 x 129 | 132894 | 132882 |
| repeated | 513 x 8 | 147 | 157 |
| transparent | 127 x 65 | 853 | 844 |
| wide-changing | 8193 x 4 | 917 | 1098 |

Three outputs grew and two shrank. Both paths preserved decoded pixels and
default metadata. The cost record retains exactly five elapsed observations;
they are single old-first samples, include JIT/cache/order effects and have no
timing pass threshold. They do not establish a speedup, universal size parity
or process-memory bound. No PNG payload files were retained. Named model
reserve terms cover the new row/IDAT array payload in isolation; external
zlib/process peaks remain unmeasured and strict `MaximumPngBytes` checks remain.

R1's 61 cases also passed, but its raw `passed=false` and
`diagnosticReviewPending=true` remain preserved: 14 new diagnostic rows kept
quality open (Media 216 warnings, Tests 295, both with zero errors). R1 returned
normally at 18:57:13 UTC. The reviewed three-path analyzer repair changed scope,
names, failure-cleanup placement and test formatting/braces; R2 then qualified
the repaired source with the same case selection. Historical raw flags were
not rewritten.

Consumer state is unchanged. No consumer pin/build, Windows producer, native,
GUI or corpus acceptance follows from this component result. Other image APIs
and ImageSharp **3.1.12** remain, including the existing advisory/dependency
work. This is not package removal, whole-image fidelity or release qualification.
