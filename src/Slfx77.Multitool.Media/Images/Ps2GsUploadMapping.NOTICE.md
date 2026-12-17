# PS2 upload mapping provenance

## Current implementation — October 23, 2026

`Ps2GsPageMappingBuilder.cs` and `Ps2GsVramMappingBuilder.cs` now compose GS
addresses instead of executing the imported lookup-table/page/block kernels.
The addressing basis is Sony's *GS User's Manual*, v6.0 (April 2002), sections
8.1-8.3.4 (pp. 161-169) and 8.6 (pp. 172-175), available in this
[manual archive](https://github.com/DarrenRainey/PS2-Programming-Docs/blob/master/GS_Users_Manual.pdf).
The public rectangle packing, truncated pitches, failure behavior and unwritten
slot values remain compatible. Separate hardware-diagram literals supplement
the retained donor-compatibility tests.

The scoped source review found no remaining imported lookup table, conversion
routine or block-permutation kernel. Retained expressions describe hardware
units and the public rectangle/pitch/failure contract; allocation and traversal
now serve the newly authored address composition. The authored replacements,
facade, documentation and tests use root 0BSD under the owner's authorization.
This source disposition distinguishes implementation expression from functional
behavior, consistent with the Copyright Office's
[computer-program guidance](https://www.copyright.gov/circs/circ61.pdf).

Historical provenance below is preserved. This is not a clean-room claim,
permission from the hardware manual, or relicensing of the old imports.
Consumers still pinned to the old implementation require their own qualified
pin update. Separate NMT addressing/interpreter code remains outside this review.

## Historical implementation

Before the October 23 replacement, the builders adapted NeversoftMultitool source at
`45b9c9310ccf2ac79294b2972c0102c5343d6a31`:

- `src/NeversoftMultitool/Core/Formats/Texture/Ps2/Ps2TexSwizzle.cs`, SHA-256 `f412acd18f0e65aed60a139e1d2bd2ed6cfdbe5f88e6a7db866d2238f48e768b`.
- `src/NeversoftMultitool/Core/Formats/Texture/Ps2/Ps2TexSwizzlePageMappingBuilder.cs`, SHA-256 `efbed7704df3ea4fe8e5487ae8feb4d0a7b1aaffa6679415a1637377a899779e`.
- `src/NeversoftMultitool/Core/Formats/Texture/Ps2/Ps2TexSwizzleVramMappingBuilder.cs`, SHA-256 `0e531260b5732a6913c2ee3ea24f4b76b7e2cb4865e1748a24dba671158d141a`.

NMT identifies this family as ported from THUG
`Gfx/NGPS/NX/texturemem.cpp`. The original local source is
`Sample/thug/Code/Gfx/NGPS/NX/texturemem.cpp`, SHA-256
`cb0fb011db1232c281fb693c8207082439fb005633f9c89aa33405110d1b603f`. Its conversion/page/block routines correspond to the
managed mapping builders. NMT's standalone extraction appears in `a5020df1`;
the builder split appears in `3bb426f0`, followed by maintained analyzer changes.

The owner authorized transferring the existing THUG-derived implementation into
Shared, recorded in the canonical October 14 mailbox. No license grant was found
in the inspected original `.cpp`, `.h` or immediate source-root files. The
imported-source licensing and distribution review remains open; NMT's committed
owner MIT license and pending owner 0BSD edit do not resolve that provenance.

This extraction moves only upload-position mappings. It excludes NMT's
PCSX2-influenced Z/address kernels and VRAM interpreter. PCSX2's local
`GSLocalMemory.h` declares GPL-3.0+; the copied-versus-referenced extent in that
separate NMT area remains unresolved. Bethesda's separately derived Brotherhood
of Steel mapping stays independent.

Game eligibility and THAW executable-derived gates, caches, upload-format
selection and payload copying remain in NMT. The historical imported kernels
remain available in Git; their tables and conversion routines are no longer the
current Shared implementation.

## Separate NMT addressing assessment — October 24, 2026

A bounded review of NMT's `Ps2GsVram.cs`, `Ps2GsVram.PixelFormats.cs`,
`Ps2GsVram.WritePixel.cs` and `Ps2GsVramTables.cs` distinguishes the hardware
maps from implementation provenance. The eight maps (992 entries) can be
reconstructed from the GS manual: p. 164 for the 32-bit block/column maps,
p. 165 for the distinct 16-bit and 16S block maps, pp. 166–167 for 8-bit maps,
and pp. 168–169 for 4-bit maps. The comparison used the manual's page-numbered
text transcription; it was not a new PDF-pixel inspection.

The paired color/depth grids on pp. 164–165 establish a page-relative block
XOR of `0x18`, hence word XOR `0x600`, without changing the 16-bit half selector.
They do not independently establish NMT's existing final-address XOR for an
arbitrary unaligned base pointer. That behavior is preserved, not newly qualified.

The scoped comparison found no nontrivial PCSX2 implementation structure in
those four files beyond the maps and scalar rule: NMT's owned storage, rectangular
loops, bounds behavior and halfword masking differ from the reference offset
helpers and pointer stores. This finding does not prove original authorship or
resolve distribution terms. Keep the PCSX2 reference, license identification and
historical import notices above; other interpreter code is outside this finding.

## NMT replacement — November 23, 2026

NMT commit `0a71c71f0ec85571c5d1bcbf9347b97f0fc01f3c` replaced the separate NMT
addressing and interpreter code that the sections above describe. NMT had
regenerated `Ps2GsVramTables.cs` on November 19 from the address bits in the GS
manual and from the Shared `Ps2GsPageMappingBuilder.cs` and `Ps2Gs16Addressing.cs`.
The commit replaces `Ps2GsVram.cs`, `Ps2GsVram.PixelFormats.cs` and
`Ps2GsVram.WritePixel.cs` by `Ps2GsVram.cs`, `Ps2GsPixelAddress.cs` and
`Ps2GsPixelPacking.cs`, and the six `GsGifInterpreter` files by twenty new files.
Authors who did not open the old files wrote the new code from prose descriptions
of the old behaviour, from Sony's GS User's Manual v6.0 and from the existing
tests. NMT's 0BSD grant covers the new files, and NMT no longer excludes any PS2
graphics file from that grant. The record is the section "PS2 GS source replaced
in November 2026" of NMT's `THIRD-PARTY-NOTICES.md`.

The statements above about NMT's PCSX2-influenced Z/address kernels, its VRAM
interpreter and its `Ps2GsVram` files therefore describe NMT revisions up to
`84c4fd4d`. The NMT replacement changes neither the Shared mapping code nor its
historical provenance recorded in this notice.
