# XnGine reader support in Shared

September 28, 2026. These changes support Bethesda cut 1c; they do not migrate
or verify the Bethesda reader, move its pin, or complete a consumer gate.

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

SA1 palette provenance/inspection contracts remain Foundation-owned and queued.
SA2 palette cycling remains conditional on the reader's measurements. SA5's
per-clip morph classification remains satisfied by the existing implementation.
