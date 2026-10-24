# PS2 16-bit GS address-kernel provenance

## Current implementation — October 23, 2026

`Ps2Gs16Addressing.cs` now calculates the word and halfword bits directly from
Sony's *GS User's Manual*, v6.0 (April 2002), section 8.3.2 (pp. 165-166).
The two imported column lookup tables have been removed. The caller's block
order, unchecked address arithmetic and index-failure ordering remain part of
the existing public contract. The focused tests include the manual's complete
column diagram and page/block/base/pitch literals. The manual archive is linked
in [the upload-mapping notice](Ps2GsUploadMapping.NOTICE.md).

The scoped source review found only documented page/block/word units and the
caller-selected block-order contract retained in the address arithmetic; no
imported column table or conversion kernel remains. The authored replacement
and its documentation use root 0BSD under the owner's authorization. The review
basis and functional-behavior distinction are recorded in the upload notice.
Historical provenance remains below; this is not a clean-room claim or a grant
of permissions by Sony or THUG's authors, and does not relicense the old imports.

## Historical implementation

Before the October 23 replacement, this file retained NMT's imported THUG-derived
PSMCT16 address calculation and two column tables. No original THUG permission
grant has been identified. Owner authorization to transfer the port did not
relicense imported terms.

The managed donor is NeversoftMultitool checkpoint `273acb45f5bbf11e0e396266b5427a69e089ed7e`:

- `Core/Formats/Texture/Ps2/Ps2GsVram.PixelFormats.cs`, SHA256 `b9d46778c062a6776c1c922ccafb0d4d4b11684880a8638f174d1f9ce9843178`.
- `Core/Formats/Texture/Ps2/Ps2GsVramTables.cs`, SHA256 `32f2f11270a01dcc422575ef3c6b7533a762560e3aea9301f9d2e6391aa281bd`.

The local original is `NeversoftMultitool/Sample/thug/Code/Gfx/NGPS/NX/texturemem.cpp`, SHA256 `cb0fb011db1232c281fb693c8207082439fb005633f9c89aa33405110d1b603f`. Its `readTexPSMCT16` routine and `columnWord16`/`columnHalf16` definitions at lines 392-437 correspond to the extracted managed calculation and tables. This extends the existing provenance recorded by `Ps2GsUploadMapping.NOTICE.md`; it does not move or duplicate the upload-mapping builders.

Shared accepts the application's existing block-order table; NMT retains `Block16` and `Block16S` selection, VRAM allocation/bounds, read/write masks, color/alpha rules, GIF ordering and all I/O. CT32, indexed PSMT4/8, PCSX2-influenced depth XOR code, full VRAM interpretation and Bethesda's independent Brotherhood of Steel layout remain outside this extraction. No claim of independent clean-room derivation is made.

The notice uses the existing Media `**/NOTICE.*.md` pack/copy rule. No package, dependency, application license copy or additional license grant is introduced.
