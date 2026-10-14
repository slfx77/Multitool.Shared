# RenderWare structural readers

The chunk and BinMesh readers adapt owned NeversoftMultitool code at
`5769cdbbd80e56cfa67c42d14bc6286084c853a6`:

- `Core/Formats/Mesh/RenderWare/RwChunkReader.cs`, SHA-256
  `7587924c8bcb037ceb933c2b711ac6109e8abcd4dee23d41c60172427ecbba24`.
  Introduced in `13a7f7d0`, moved in `fa82a32e`; bounded reads and mismatch cursor
  behavior were refined in `f1bad449` and `ed46bf53`.
- `Core/Formats/Mesh/RenderWare/RwBinMeshParser.cs`, SHA-256
  `70a869af600fb323634ecf85cef7b3d8b0108e12bc78e50c89112a5aa6975375`,
  introduced in `2e460acc`.

Library-version unpacking corresponds to BethesdaMultitool's
`Core/Formats/RenderWare/RwBinMesh.cs` at
`7e156f7dd7d9829d949f780ec2c5b4d4d72b4c19`, file SHA-256
`092b2d713a7bf02355db2911a283baf0d0b194139a31011fe29afb9448173ff6`, introduced in `c690643c`.
BMT's historical `THIRD_PARTY_LICENSES` at `4389dc36` recorded NMT's chunk and
BinMesh layout provenance and the deliberate BMT version-unpacking difference;
`7e6e7cfc` removed that owner-donor notice during first-party license reconciliation.

The inspected narrow methods contain owned header/count traversal and numeric
version arithmetic, with no separately attributed SDK or imported implementation.
The owner's authorization applies the repository root 0BSD license to these
adaptations, new borrowed views, validation and tests. NMT's pending root-license
edit is not relied on or changed. This disposition does not cover PS2 GS tables,
THUG/PCSX2-derived implementations, game plugins, textures, or either whole
application. See [the ownership ledger](../../../docs/owned-source-licensing.md).
