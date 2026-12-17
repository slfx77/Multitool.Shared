# XnGine reader support in Shared

September 28, 2026. These changes support Bethesda cut 1c; they do not migrate
or verify the Bethesda reader, move its pin, or complete a consumer gate.

## Palette source data (SA1)

Core owns `ScenePalette`, ordered `ModelDocument.Palettes` and optional
`SceneImageSource.PaletteIndex`. These are original color palettes, independent
of skin joint palettes. Identity is the document ordinal; repeated labels and
colors remain distinct. `SceneElementKind.Palette` is appended so existing enum
values remain unchanged.

Each palette retains encoding, container/location, optionally owned original
bytes with SHA-256, ordered reader-expanded RGBA entries, expansion rule and
provenance/evidence, declared transparent indices and their rule, and original
auxiliary tables. Absent original bytes differ from retained empty bytes.
Shared does not interpret the rules, modify alpha, infer encoding from length,
or implement palette cycling. Readers must supply those interpretations.

Limits are 65,536 entries, 64 auxiliary tables, 64 MiB combined original/table
bytes and 1,048,576 UTF-16 metadata code units per palette. Document limits are
4,096 palette occurrences, 256 MiB retained data (including expanded entries
and transparency indices), and 16,777,216 UTF-16 metadata code units. Lazy input
enumeration stops and disposes at its first excess item. Text is preserved
exactly; source location extents must agree with retained content when known.

Composition preserves palette domains by source document, remaps image/native
palette references, and shares immutable payloads. Image derivation operands
also remap into the composed image domain. Document-aware texture inspection
resolves the exact palette ordinal to its label; standalone image inspection
retains the ordinal without guessing. Model dumps retain exact palette values
and bytes with bounded physical writes and cancellation.

Narrow serializer diagnostic exception: `SYSLIB1225` identifies the two borrowed
span properties and the table's span constructor. The dump is write-only and
registers dedicated converters for both types; it neither generates constructor
binding nor relies on generated span-property serialization. Exact-byte dump
and cancellation tests exercise those converters. The three diagnostics remain
visible rather than disabling this warning across the project or changing the
zero-copy access API merely to satisfy an unused serializer path.

The GLB writer reports typed palette omission as `Dropped`, reason
`source.palette-provenance-omitted`, feature `source/palette`, at the original
palette index. Image appearance has separate rows. A source-only gate allowance
needs reader evidence that expanded pixels preserve the intended appearance;
there is no inferred cycling support or visual error bound. Independent native
metadata does not reconstruct the typed palette declaration.

The Blender writer reports the same feature as `Metadata`, reason
`palette-source-carrier-v1`, at the original palette index. Every package
carries the immutable source snapshot (`source/model-document.json`) with the
palette's original bytes, entries, rules and auxiliary tables, and the importer
keeps every package member in the saved file's version 1 source carrier
(`docs/blender-source-carriers.md`). Until 2026-10-08 the Blender writer still
emitted the GLB omission row although that snapshot retained the declaration.
There is still no Blender palette datablock.

Blender packages containing palette-targeted native rows use revision **8** with
required `evaluationVersion` 2, 3 or 4. Existing static, projected-bind, animation,
typed-facing and reflected-face evaluation remains independent of that metadata.
The importer attaches the complete original native rows to scene metadata;
there is no palette datablock reconstruction. Documents without palette native
targets retain their previous package revisions, even when they declare palettes;
their typed palettes are retained by the source snapshot and reported as
carrier Metadata. Older importers reject revision 8.

Implementation is committed in canonical Shared, runtime `870778f`, with test
cleanup at `d6b0d3d` and the final verified checkpoint `04ba005`. Locked Release
builds pass. Focused evidence under `TestOutput/archive-waveform-20260914`:

| Check | Source | Receipt | Result |
| --- | --- | --- | --- |
| Core palette, composition, image and dump cases | `870778f` | `PaletteCoreBuild01`, `PaletteCoreTests01` | 52 passed |
| Final affected palette/dump cases | `04ba005` | `PaletteCoreBuild02`, `PaletteCoreTests02` | 21 passed |
| GLB planning, actual writing, carriers and document preparation | `d6b0d3d` | `PaletteSharedBuild01`, `PaletteSharedTests01` | 19 passed |
| Blender packages, previous evaluation layouts and native animation | `04ba005` | `PaletteBlenderBuild02`, `PaletteBlenderTests02` | 36 passed |
| Production Python helper compatibility | `870778f` | `PaletteImporter01` | 4 passed |

All selected cases ran without skips. The Python checks use narrow Blender owner
doubles; they are not a native Blender import/readback claim. Final measured
warning counts are Core 38, Media 108 and Blender 9, including the three explicit
serializer exceptions above; other emitted diagnostics predate this work.
The first Blender run preserves one failed new animation fixture, corrected to
declare its authored base TRS; production validation was not weakened. All
handles are terminal and the default 4 GiB admission gate was retained.

`04ba005` is available for deliberate consumer adoption. No application pin moved:
AWE remains at `a4f6a9d` with Shared `069452b`, and Bethesda owns its reader/pin.
Adapter integration, native Blender readback, private palette-corpus validation,
current callable reviews and full release/platform acceptance remain open.

## Integer attribute pairs (SA4)

Shared `585dd1f` maps `Int16 x2` and `UInt16 x2` source attributes to Blender
`INT32_2D`. Admission reports `Converted` with `AttributeWidened`; the importer
widens the numeric values without changing either component. Signedness,
normalization declarations and the original payload remain in package metadata.
This is source-attribute storage, not an automatic material/shader binding.
Existing unsupported tuple layouts stay unsupported. No package version changes.

`IntegerPairBlender01` runs the actual importer helpers in Blender 5.1.1: three
tests pass, including real RNA write/read of both components at signed/unsigned
16-bit boundaries, padded input and corner remapping. At `cbdbf3d`, locked Blender
Release and 25 focused integer-pair/geometry-admission cases pass without skips;
one existing unrelated test warning remains, no changed-file diagnostics.
Receipts: `IntegerPairCSharpBuild01` and `IntegerPairCSharpTests01`.
AWE remains on its verified texture pin until
deliberate adoption; BMT can adopt after its own gates.

## Explicit source point domains (SA6)

The original `PointCount` gives a primitive's source-domain size, not an identity
shared with other primitives. Equal sizes and equal positions do not prove that
source points are the same. Default counting must remain per primitive.

Shared `c674b2a` adds `ScenePointIndices.SourceDomainId` to make sharing explicit:
the ID is nonblank, ordinal and scoped to one mesh. Matching IDs must have equal
point counts and identical positions for repeated source indices. Other vertex
attributes may differ at seams. Unused points remain in the domain count.
Different meshes, different IDs and null IDs remain independent. Inspection
counts each declared shared domain once; faces and instance counting do not
change. The source dump carries the new optional field, and composition retains
it without merging meshes or source identities.

The XnGine reader should pass the same source-derived ID to the point mappings
of material-split primitives that actually share one source point domain. This
is an adapter action after the contract passes its checks; the old BMT pin cannot
use the new optional argument. Do not infer an ID from `PointCount` or positions.

Eleven new focused cases cover shared/sparse domains, independent equal-size
domains, mesh scope, contradictory declarations and composition/dump retention.
Locked Core Release and 60 point-domain/source-geometry/inspection/dump cases
pass at `83a0630`. Test-only analyzer cleanup `cbdbf3d` passes a final locked build
and all 11 affected cases. Final Core build retains 43 existing warnings, no
errors or changed-file diagnostics. Receipts: `PointDomainCoreBuild02/03` and
`PointDomainCoreTests01/02`. All handles are terminal.

Historical `PointDomainCoreBuild01` timed out at the default 4 GiB admission gate
before compilation, with 0.67 GiB free. It was retried after free memory returned
to 12.6 GiB. No override was used. The failed receipt is retained; it is not a
compiler result or a passing test. Shared `cbdbf3d` is ready for deliberate
consumer adoption and adapter gates, not a claim those consumer checks passed.

## GLB source-only omissions and gate G2 (SA3)

Keep current `Dropped` outcomes for data that GLB actually omits. Reclassifying
absent raw values as `Metadata` would misreport conversion fidelity. The relevant
reason codes are:

- `geometry.source-polygon-topology-omitted`
- `geometry.source-point-domain-omitted`
- `geometry.source-attribute-storage-omitted`
- `source.opaque-payloads-omitted`

A reader gate may distinguish these source-only storage losses from lost visual
behavior only with explicit evidence that its normalized triangles, attributes,
materials and animation fully represent the affected rendering semantics. For
XnGine this includes the original UV/plane interpretation and triangulation;
matching output syntax alone is insufficient. List each allowed reason and
affected row scope in the consumer gate. Do not exempt all `Dropped` rows, all
source attributes, geometry purpose, or an opaque payload whose visual meaning
has not been resolved. Keep every loss visible in the exported report.

This is a gate-scope decision, not implementation of a raw source carrier or a
claim that gate 1c passes. GLB and Blender remain independent outputs.

## Queued requirements

SA2 palette cycling remains conditional on the reader's measurements. SA5's
per-clip morph classification remains satisfied by the existing implementation.
