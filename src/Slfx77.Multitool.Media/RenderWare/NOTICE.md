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

The legacy WORLD header, plane traversal and sector layout adapt the narrow
owned bodies of NMT `src/NeversoftMultitool/Core/Formats/Mesh/RenderWare/RwBspFile.cs`
at `29c59b669f05246773683a3fca895cf5c2cfd078`, SHA-256
`531782f3c0ad9af06362f9a3168181bbd7368c716924cbb86211531889270143`.
That reader originated in `13a7f7d0`; `6d312915` established the 44-byte sector
header, `f1bad449` and `ed46bf53` bounded traversal, and `5f28bf10` corrected the
STRUCT-end origin. No separately attributed implementation was found in these
narrow bodies. The owner-authorized root 0BSD disposition above covers their
Shared adaptation and new tests. NMT material/collision plugins remain outside
this extraction. BMT's CLUMP geometry is a different layout and is not evidence
for these WORLD fields.

The separate 3.7.0.2 header and material-last triangle option follow the owned
Bethesda staged `RwWorldReader.cs` from
`TestOutput/oblivion-psp-world-adapter-20261013/files`, SHA-256 `dc39181e20508907f7002981904c216759a4328a94f3c8af080cc5e61f9f141c`.
This is an uncommitted peer implementation, not the committed CLUMP reader.
The peer's local census and independent verifier identify WORLD library
`0x1C020065`, the 64-byte header and material-last atomic triangles. Shared's
new layout code and tests use the same owner-authorized root 0BSD terms.
The peer retains its semantic/native admission, BinMesh comparison and adapter.

The FRAME LIST record decoder adapts the owned NMT `RwDffFile.ParseFrameList`
at `29c59b66` (file SHA-256
`a5c8f5521d0b1eeaf25b955a0af85cfe8aa06d6b2789dc4ec0a7720e6eecd3ca`),
introduced in `13a7f7d0`, and BMT `RwClumpReader.Reader.ReadFrames` at `7e156f7d`
(file SHA-256 `a64859956c7e77d0914213eaa6533855aaa6f3370c742304a5d7ca15db7e9174`),
introduced in `bd387aa39e413f0c0c936a8d3904274bcc033d47`. Both decode the same
56-byte matrix/parent/flags record. No separately attributed imported code was
identified in these narrow bodies. The owner's root 0BSD authorization covers
this extraction and new borrowed views/tests. Hierarchy, finite-value,
extension-count and physical-prefix policies stay with their adapters.

The GEOMETRY prefix and morph readers adapt the narrow owned NMT
`RwDffFile.ParseGeometry` body at `14a782a1`, file SHA-256
`a5c8f5521d0b1eeaf25b955a0af85cfe8aa06d6b2789dc4ec0a7720e6eecd3ca`,
and BMT `Core/Formats/RenderWare/RwGeometry.cs` at `7e156f7d`, file SHA-256
`5e058c5b54ecccad06a13e47837b27f9a8e479b29fe59709b93bd190fd3ce6ef`.
NMT's reader originated in `13a7f7d0`; BMT's counterpart, introduced in
`c690643c`, records NMT's layout provenance. No separately attributed SDK or
imported implementation was identified in these narrow bodies. Owner-authorized
root 0BSD terms cover the bounded readers, borrowed views and new tests.
Raw-version, physical-prefix salvage, presence-word and finite-value policies
remain adapter responsibilities; game plugins and PS2-derived code are excluded.
