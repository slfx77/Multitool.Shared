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

## Legacy WORLD geometry

`RenderWareWorldHeaderReader.TryReadLegacy` reads the observed 52-byte legacy
WORLD STRUCT, including raw counts/flags and the otherwise uninterpreted first
word. This is a caller-selected layout, not a revision detector or a general
promise for all RenderWare WORLD files.

`RenderWareWorldSectorReader.TryRead` validates one exact 44-byte-header
non-native atomic STRUCT and returns a borrowed view. The caller selects packed
normals, colors and UV-set count. Every declared channel, raw normal fourth
lane, stored bounds tuple, reserved word, triangle and opaque suffix is retained.
Validation and scalar access are constant-time and allocate nothing. Bytes must
remain unchanged throughout use. Normalization, coordinate conversion, semantic
reference checks, count limits and native-platform admission stay in adapters.

`RenderWareWorldTreeReader.VisitAtomicSections` takes a bounded plane payload
and synchronously supplies absolute atomic payload ranges. Each plane skips its
opaque leading STRUCT and consumes its first two physical child chunks, with
unknown IDs still consuming a slot. Traversal is depth-first and iterative;
malformed nested branches do not discard the parent's remaining sibling. Results
count visited atomics, ignored children and incomplete branches. Callback errors
and cancellation propagate. Time is linear in visited chunks plus visitor work,
with auxiliary storage proportional to nesting depth. No sector bytes are copied.

NMT retains its overdeclared outer-WORLD salvage, admitted counts, normalized
normals/zero fallback, UV0-only model, owned arrays, materials and collision
plugins. Its extension discovery still starts at the declared STRUCT end,
including opaque suffixes. Its existing model does not gain second-UV rendering
by this extraction. BMT has a separately staged modern WORLD reader; its layout differs from this
legacy path. This extraction does not itself establish expanded game/native
coverage.

### Observed 3.7.0.2 WORLD

`RenderWareWorldHeaderReader.TryRead3702` is a separate version-keyed entry
point requiring the observed WORLD library ID `0x1C020065` and exactly 64 bytes.
Unknown IDs, including the enclosing PSP pack ID, are refused. The result keeps
raw root/count/flag words, inverse origin, collision size, and bounds sup/inf;
there is no legacy surface-properties field at offsets 16-27. It does not assert
semantic validity of counts, native flags or geometry references.

Select `RenderWareWorldTriangleOrder.MaterialLast` explicitly for this atomic
layout. The default remains NMT's material-first order. Both use the same bounded
44-byte sector/header/channel reader, preserving each raw material index and
base independently. Adapters must add them in a sufficiently wide type before
checking bounds or narrowing. Bethesda's stricter exact tiling, plane fields,
material/index ranges, native/plugin refusal and BinMesh correspondence remain
application policy. The legacy salvage walker does not replace those checks.

This extension uses the peer's staged reader and existing census evidence;
Foundation has not rerun its 456-world census or completed BMT adoption.

## FRAME LIST records

`RenderWareFrameReader.TryRead` decodes the first 56 bytes of a supplied span
into a value containing the original basis/translation rows, signed parent and
unsigned flags. Additional bytes are ignored. `RenderWareFrameListReader.TryRead`
validates the complete unsigned count against a bounded STRUCT, permits empty
lists and returns a borrowed `RenderWareFrameListView`. `GetFrame` uses the same
record decoder; `TrailingBytes` retains any suffix. Both readers allocate nothing.
Keep the bytes unchanged during validation and view access; returned frame values
retain no source ownership. Finite-value, hierarchy, extension and version
admission remain adapter responsibilities.

NMT uses the bounded single-record API so its old physical-buffer prefix salvage,
count limits, cursor movement, first diagnostic and signed flags remain unchanged.
BMT may use the complete-list API with an empty-suffix check, followed by its
existing finite/hierarchy/extension checks. Its adapter adoption is separate.

## DFF GEOMETRY prefix and morph targets

`RenderWareGeometryPrefixReader.TryRead` validates the 16-byte raw header and
all caller-selected pre-morph channels. `RenderWareGeometryPrefixLayout` supplies
surface-property presence, vertex-color presence and UV-set count. The borrowed
view preserves surface floats, RGBA words, every UV set and DFF triangle fields;
`MorphData` returns the uninterpreted suffix. Flags and morph count remain raw.
Version, native-format admission, count limits and semantic indices stay in the
application. Zero counts and empty channels are valid; a complete prefix is
required. This reader does not infer layout from flags or reinterpret winding.

`RenderWareGeometryMorphReader.TryReadHeader` reads one complete 24-byte sphere
and signed presence-word prefix. `TryRead` additionally validates the selected
position and normal arrays for an explicit vertex count. Any nonzero presence
word selects that array. The borrowed view exposes unchanged positions/normals,
consumed byte length and the remaining suffix. It does not select target count,
normalize normals, reject nonfinite floats or impose geometry-level flag rules.

Both readers validate extents in constant time and auxiliary space, without
allocations or overflow-prone count products. Getters are constant-time; copying
all channels takes linear time and output storage. The caller keeps input bytes
unchanged through validation and access. Cancellation publishes no view. A
header value copy retains no source ownership; borrowed views do.

NMT retains raw library-word layout selection, its full upper-16-bit UV count,
physical-prefix salvage/default array slots and UV0 projection. Its first morph
retains the original incomplete-array exceptions; subsequent morphs retain
unchecked channel skips and the original cursor/diagnostic policy. BMT retains
its exact size, count, native, finite-value and presence-word checks. Its
standalone helper previously derived channels from geometry flags, so a direct
replacement without the enclosing strict admission would change behavior.
Shared structural acceptance alone is not application or rendering admission.
