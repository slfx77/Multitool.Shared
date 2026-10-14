# PS2 upload mapping provenance

`Ps2GsPageMappingBuilder.cs` and `Ps2GsVramMappingBuilder.cs` retain imported
mapping-kernel provenance and are excluded from the repository's root 0BSD grant.
The newly authored `Ps2GsUploadMapping.cs` facade and extraction tests use 0BSD.

The builders adapt committed NeversoftMultitool source at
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
selection and payload copying remain in NMT. Imported kernels preserve their
original arithmetic, tables, allocation behavior and unfilled slots.
