# RenderWare structural readers

`Slfx77.Multitool.Media.RenderWare` provides one portable implementation for
chunk declarations, bounded sibling traversal and the 32-bit-index BinMesh body.
These are structural readers, not a claim that every RenderWare revision or
platform-native geometry format is supported.

- `RenderWareChunkReader.TryReadHeader` reads only the twelve-byte header within
  an explicit parent range. It preserves the raw type, unsigned declared size
  and library identifier even when the payload does not fit.
- `TryReadChunk` requires the complete declared payload and advances the cursor
  only on success. Failed outputs are default. Payload spans borrow the original
  source. It does not recursively interpret STRUCT payloads or correct sizes.
- `RenderWareLibraryVersion.Decode` unpacks legacy and packed library words;
  applications still choose supported layouts. NMT's existing layout decisions
  are unchanged by this extraction.
- `RenderWareBinMeshReader.TryRead` validates the whole three-word header and
  every batch (index count, material index, 32-bit indices) before returning an
  allocation-free borrowed view. Empty batches are valid. Raw flags, unsigned
  values and a disagreeing redundant total are retained. Callers must keep the
  underlying storage unchanged during validation and use. Cancellation publishes
  no view; the token is not retained by later synchronous enumeration.

NMT delegates its DFF/BSP/TXD header reads and non-native DFF BinMesh parsing to
these implementations. Its wrappers preserve header-only EOF salvage, mismatch
outputs/cursors, compatibility diagnostics, supported topology flags, triplet
rules, signed-index admission and separately owned result arrays. They do not
admit previously unsupported HAnim, strip winding, game effects or native data.

Bethesda adoption is owned by its separate session. It must retain its explicit
Oblivion PSP size correction, raw-value admission and independent source-copy
contract. The shared helpers do not silently apply those policies to NMT.
World/clump/geometry parsing, game plugins and PS2 GS mappings remain separate
extractions; this component does not complete their migration.

Header/version operations use constant time and auxiliary space. BinMesh storage
validation and enumeration take O(b) for b batches; reading all indices takes
O(i) for i indices. Views use O(1) auxiliary space and do not read each index
during structural validation. NMT's admitted owned output still takes O(b+i)
time and storage, with validation before allocation. No new dependency is added.
