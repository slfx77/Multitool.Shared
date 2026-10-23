# Managed raw PNG encoding

The canonical portable Media ordinary-array RGBA16 extension is qualified by
two Release/Full net10.0 builds: Media **206 warnings / 0 errors**, Tests
**291 / 0**, with **zero changed-line diagnostics**. One fresh cohort passed
**71 cases / 43 methods**, with no failures or skips. Current source/PDB
bindings verified 428 Media and 422 Tests source documents; 16 normal deployed
counterparts, including two NOTICE copies, matched. All owned processes,
readers, test leases and the matching root HOLD returned normally at
**20:05:54 UTC**, without timeout, kill or cleanup failure.
Runtime commit: `9594ac43b3c48ae19d6a85ecfae3a5822560a2d8`.

Tests used exact canonical working bytes later committed unchanged; there was
no separate clean-checkout or consumer rerun. Raw `consumerQualified=false`
remains. The inherited PngExporter S6966 warning is outside changed lines;
this is not zero-warning or repository-debt clearance.

The internal class is now `RawPngEncoder`. Its existing RGB24 and RGBA8 routes
retain their public signatures and policy. RGBA16 stream output validates its
arguments and pre-cancellation first, excludes **every MemoryManager** before
attempting array projection, and admits only an ordinary array or its exact
slice. Merely exposing an array never admits a manager. No unsafe code, Pin,
new public type, feature flag or source ownership transfer was introduced.

Eligible RGBA16 arrays are read as little-endian unsigned words and written as
PNG big-endian samples: depth 16, color type 6, Paeth stride eight, Optimal
compression at every size and default physical density (`pHYs`: 3780 x 3780
pixels/metre). The focused cases preserve exact words, straight alpha and RGB
at zero alpha, with no color transform or authored-metadata processing.

Every memory-manager source retains the exact prior ImageSharp path: the whole
Rgba64 copy and every borrowed row read finish before any output is written.
Regressions verify second-row faults/cancellation for both opaque and
array-exposing managers, preserving the original error or cancellation,
untouched output and live caller ownership. First-row preparation alone would
not preserve this boundary. The fallback remains deliberate and required.

For arrays, the production kernel retains two rows and bounded IDAT storage:
`16W + 1 + clamp(8W*H, 1024, 1048576)` byte-array payload, plus framing and
external zlib workspace. It avoids a whole-image 8-byte-per-pixel copy, but wide
short images can need more row scratch than that old copy; no universal memory
reduction or process peak bound is claimed. Memory-returning Encode APIs still
retain output stream capacity and a returned array copy. Existing caller
budgets and encoded-output admission remain unchanged.

The six new cases cover odd-offset literal and wide arrays, independent BE16
filtered bytes/Paeth edges, old16 default ancillary/pixel parity, and opaque or
array-exposing managers crossed with late fault/cancellation. The original 16
RGBA16 cases and existing raw8/overload regressions also passed. No RGBA16
size/time benchmark was added. Five RGBA8 and three RGB comparisons remain
small ordered regression observations, with no timing threshold, general
speed/size claim or retained PNG payload files.

The borrowed-output, cancellation and abort-before-cleanup policy is unchanged.
An original encoding failure is rethrown; unexpected cleanup double failure
aggregates both errors, a source-reviewed branch not separately fault-injected.
Existing file publication behavior remains unchanged.

Earlier checkpoints remain separate historical evidence: initial RGBA8 runtime
`707bdc88af1400ece8e4876674f67840bd99ebb0` qualified 61 cases / 39 methods;
RGB24/RGBA8 runtime `8ff08964ca3803db2b8aff764122e804557354af` qualified 65
distinct cases / 41 methods through 61 retained plus four fresh passes (69
executions). Their original diagnostic histories remain in the corresponding
qualification records. The current 71-case result is one new full cohort.

ImageSharp **3.1.12** remains for every manager-backed RGBA16 input, complete
images, normalization and decoding. Packages and consumer pins are unchanged.
No consumer build, Windows producer, native, GUI, corpus, advisory clearance,
full ImageSharp removal, whole-image fidelity or release acceptance is claimed.
