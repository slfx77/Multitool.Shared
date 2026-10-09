# NMT public compressed PAK browsing — October 9, 2026

NMT `d64520134e1f2e2b4290582ff40686c320a591fa` delivers this two-file follow-up
at unchanged recorded/working Shared `a99845df58ab584a684d77e8f060c25d82e81644`.
The [machine receipt](nmt-pak-compressed-browsing-20261009.json) maps previous
`f426c3a0` source/payload hashes to both committed sources and four actual payloads.
This is scoped processing acceptance, without a Shared runtime or R6 claim.

## Implementation and actual gates

`PakArchive.TryLoadCompressedForBrowsing` now uses retained-stream Deflate reads
for the public path route. Raw tables retain the false/disk-backed verdict;
companion discovery, exception text, tolerated encoded tails and partial output
assignment remain. Local original handles close before caller-owned decoded arrays
are returned. Successful Deflate and raw probing avoid a complete encoded copy;
decoded arrays, array-backed archive fallback and whole-buffer LZSS remain.

Full portable **931 warnings/0 errors** (309.544 s) and Windows **344/0**
(264.417 s) pass with no scoped findings. The focused run passes **139** cases,
0 failed, with **29 explicit cases not selected in that run**. Separate runs pass
**four retained-original pairs** and **one real P8 public-filesystem case**, with
0 failed/skipped: **144 distinct passes**. The focused omission count is not a
remaining-unrun count or evidence that those fixtures are missing.

Six new synthetic cases cover independent returned bytes, released file handles,
raw companion avoidance, LZSS fallback, failed companion behavior and unused tails.
The existing P8 public method indexes directory filenames to locate `dbgq`; payload
reads are limited to that PAK/PAB pair. This is not a corpus payload sweep.
The retained-original THAW pair is available: `dbgq.pak.xen` (675 bytes) and
`dbgq.pab.xen` (147,229 bytes). The gap is the absence of an existing original-THAW
public-browsing test; retained-original coverage does not qualify that public route.

## GUI and remaining boundaries

Presentation is unchanged and **no new GUI was run**. The [earlier Format receipt](nmt-pak-deflate-streaming-20261009.md)
and its [reviewed controller capture](../../../NeversoftMultitool/TestOutput/pak-deflate-streaming-20261009/models-format-fixed.png)
belong to `f426c3a0`; they are not counted as current-payload GUI acceptance.
No new rendering, all-column, glyph-range or theme/DPI/keyboard claim is made.

Five terminal logs total **1,001,558 bytes → 36,356 bytes** of verified gzip.
Root rechecked hashes and decoded roundtrips, then individually retired plain logs;
original hashes/verdicts remain. The [storage record](../../../NeversoftMultitool/TestOutput/pak-compressed-browsing-20261009/storage-hygiene.json)
counts 123,038 bytes (~0.12 MiB) before that metadata record, with no exports or
private corpus/payload copies. All owned jobs are terminal; NMT/Shared named
compiler pipes are absent. No new GUI ran and no further log deletion is needed.

Decoded storage, LZSS/legacy arrays, broader original corpus and public THAW
coverage, GUI/rendering fidelity and platform/release checks remain open.
Validation used the inherited dirty consumer checkout; clean recursive builds,
full migration and M1–M6/TB1–TB6 completion are not established.
