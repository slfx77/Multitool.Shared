# Bounded GLB fidelity summaries

SA-K4 addresses repeated per-target evidence exhausting the four MiB GLB metadata
reservation. The reported Redguard example has 19 material-split primitives and
69 animated morph targets, generating 2,622 morph rows. Geometry and animation do
not change. The complete `ModelWriteResult` and CLI fidelity report keep their
original rows and existing report limits.

Small embedded `multitoolFidelity` carriers keep their existing schema. When the
conservative reservation exceeds four MiB, the writer automatically attempts a
version-two summary before allocating JSON. There is no option or feature flag.
Every original row is checked for duplicate identity and source-domain validity
before grouping. A summary that still exceeds the reservation, or the actual
serialized UTF-8 cap, is refused before root extras change.

## Embedded schema

The existing `sourceProvenance` and `rows` remain. In summarized carriers:

- `schemaVersion` is `2` and `mode` is `Summarized`.
- `sourceRowCount` counts every original report row.
- `rows` contains original uncombined rows, with the unchanged single `target`.
- `groups` contains repeated morph declarations. Each has the original
  `featureId`, `outcome`, `reasonCode`, `description` and `bounds`, and a `targets`
  object instead of `target`.
- `targets` contains `kind: MorphTarget`, the original mesh `index`,
  `primitiveIndex`, exact `count`, and `morphTargetRanges`. Each range is an
  inclusive `[first, last]` pair. Ranges are ordered, disjoint and contain only
  original targets; gaps do not imply additional targets.

Only morph rows within the same mesh and primitive combine. Feature, outcome
(including pending), reason, exact description, bound presence, bound domain,
unit, accepted maximum and known/unknown measurement state must all match.
`bounds.observedError` is the **maximum** known observation across that group,
never an average. It remains null for an all-unknown group. Per-target
measurements remain available in the complete operation report. A group never
turns unknown evidence into a measurement or changes an accepted error budget.

Consumers count represented features using `rows.Count + sum(targets.count)`,
which equals `sourceRowCount`; group count is not a feature count. Existing
material render-state carriers use the full report. Animation carriers, Blender
packages, source documents, geometry, source identities and CLI fields are
unchanged. No animation identities are inferred from feature-name strings.

## Element groups (schema 3)

A document can repeat claims over many elements rather than many morph targets: BMT's Brotherhood of Steel level
reader composes one node, mesh, primitive, material and image per drawn element, so a retail level plans about nine
rows per element (3,711 for its first level, about 24 KB of reservation per element) and every level exceeded the
reservation even after morph grouping, which finds nothing to group there.

When the morph-only summary groups nothing or still exceeds the reservation, the writer builds a second summary that
keeps the morph groups and also groups rows of the other indexed target kinds. A carrier the morph-only summary fits is
unchanged, so every schema-1 and schema-2 output stays byte-identical.

- `schemaVersion` is `3` when any element group is present (still `mode: Summarized`).
- An element group's `targets` holds `kind` (`Material`, `Image`, `Primitive`, `Node` and so on), `count`,
  `primitiveIndex` (the fixed primitive index of a primitive group, else null) and `indexRanges`: inclusive, ordered,
  disjoint `[first, last]` ranges of the original target `index` (the mesh index of a primitive group). There is no
  single `index` and no `morphTargetRanges`.
- Rows combine only when kind, primitive index (for primitives), feature, outcome, reason, exact description, bound
  presence, domain, unit, accepted maximum, known/unknown measurement state and source-normal provenance all match. The
  observed bound is the maximum known observation, as for morph groups. A group of `geometry/source-normal-provenance`
  rows carries the common `sourceNormalProvenance` its targets share.
- A row whose target has no index (the document) never groups, and neither does a degraded material row whose material
  carries render state: its render-state carrier is reserved per row and written from the full report.

- Descriptions that differ only in SHA-256 tokens (64 lowercase hex characters between non-hex characters, such as the
  payload hash a produced image's `image.produced-payload` row names) group under one `description` template holding
  `{sha256}` in each token's place, and the group carries `descriptionValues`: `placeholder` (`{sha256}`) and `values`,
  one array of tokens per target in target order (the order `indexRanges` expands to). Filling the placeholders in order
  rebuilds each original description exactly. A description that already contains the text `{sha256}` is compared
  exactly. Without this, every retail Brotherhood of Steel level above about 400 elements stayed over the reservation:
  each produced image row is unique only by its hash.

Consumers count represented features exactly as before: `rows.Count + sum(targets.count)` equals `sourceRowCount`.

## Work and acceptance

Implementation lives in `ModelGltfCarriers`, `ModelGltfFidelitySummary` and
`ModelGltfFidelityGroup`. The original report remains bounded to 65,536 rows and
32 Mi-characters. Sorting costs O(n log n); grouping/range construction is
expected O(n + t), where t is source declaration text hashed/compared. Auxiliary
storage is O(n) row references and ranges; source strings and payloads are not
copied. JSON is allocated only after a successful bounded reservation.

Focused tests cover actual serialized 19-primitive/70-target output, full result
rows, exact sparse ranges, maximum bounds, semantic grouping boundaries,
unchanged small carriers, invalid identities, partial compression that remains
oversized, and atomic cancellation/refusal.

Verified Shared **`303ce00`**, runtime `7ddbe53` plus diagnostic fix `f6e3fc2`:
locked portable Release succeeds; **80 focused cases pass with no skips**,
including seven new cases. The final build retains 108 existing warnings, with
none in changed files. The initial build's one CA1859 diagnostic was fixed by
using the owned list directly. The first test invocation rejected an unsupported
interior wildcard before running tests; the corrected explicit filter passes.
Receipts are `FidelitySummaryMediaBuild01/02` and
`FidelitySummaryMediaTests01/02` under `TestOutput/archive-waveform-20260914`.
All checks used the unchanged four GiB admission default and are terminal.

Bethesda owns its application pin and retail `.3DC` cover-row acceptance. It can
adopt `303ce00`, update its summarized-carrier reader if it inspects embedded rows,
and replace the former budget-refusal expectation with successful export and
complete external fidelity assertions. This does not claim its corpus gate,
rendered-game parity, Linux execution or full migration/release acceptance.
