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
oversized, and atomic cancellation/refusal. Build/test results are pending.
Bethesda owns its application pin and retail `.3DC` cover-row acceptance; this
document does not claim that consumer gate has passed.
