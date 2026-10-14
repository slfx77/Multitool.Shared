# PS2 upload mappings

`Slfx77.Multitool.Media.Images.Ps2GsUploadMapping` provides three portable mapping
builders: `BuildConv8To32Mapping`, `BuildConv4To32Mapping`, and
`BuildConv4To16Mapping`. Width and height describe the logical paletted texture.
Each call returns a new mutable array owned by the caller, indexed by the upload
position and containing its corresponding linear image position. The 8-bit map
uses byte indices; the 4-bit maps use nibble indices.

The page-based 8-to-32 and 4-to-32 builders retain zero in unfilled slots. The
4-to-16 builder retains minus one. These differences are preserved source
behavior. No pixels, palette, cache or source lease is retained. The caller owns
format interpretation, dimensions, memory admission and cancellation around the
synchronous operation. Existing unchecked dimension arithmetic and allocation
or indexing failures are retained; no new eligibility gate is imposed.

For admitted dimensions, page-builder time scales with the logical pixels and
visited fixed-size pages, with live storage for the output, identity map and
fixed-size page/block scratch. The 4-to-16 builder uses logical-pixel and padded
emulated-VRAM storage. This extraction preserves the existing allocations;
performance work and bounded-worker admission remain separate requirements.

NMT's wrappers retain its game eligibility matrices, including the THAW-derived
8-bit gate, caches, conversion precedence, explicit upload-format selection,
short-input zero filling and unsupported-format fallback. The Shared builders
contain the actual conversion kernels and tables; the wrappers do not retain
copies. Bethesda's Brotherhood of Steel mapping is independently derived and
stays separate.

The imported implementations are excluded from the repository's root 0BSD grant.
The authored facade and tests use 0BSD. Exact donor hashes and unresolved original
terms are recorded in [the scoped provenance notice](../src/Slfx77.Multitool.Media/Images/Ps2GsUploadMapping.NOTICE.md).
PCSX2-influenced Z/address kernels and NMT's VRAM/GIF state machine are outside
this extraction. Source-equivalent kernels and compatibility tests alone do not
establish new engine, GPU or corpus fidelity.
