# Reflection qualification and billboard evidence

Shared keeps source declarations, visibility conversion and shading qualification separate. Retaining source evidence does not establish renderer parity.

## Transform orientation and Blender normal rows

`SceneTransformOrientation` in Core provides the common orientation proof used by the GLB writer and Blender admission. It requires a structurally validated document and returns `+1` or `-1` for a fixed nonsingular node-transform sign, or `0` when the sign is singular or unproved. It includes the rest transform, ancestors, every independent clip and an optional actual output-conversion parent. Source coordinate metadata alone is not an applied transform.

The proof uses ordinary constant, STEP and LINEAR scale values and the complete Bezier control hull for CUBICSPLINE scale segments. Positive keys alone do not qualify a cubic that can cross zero between keys. Rotation admission covers normalized constants, STEP and shortest-path LINEAR quaternion interpolation. Component-cubic quaternion curves need a separate nonzero-domain certificate; endpoint norms are insufficient.

Matrix curves, per-clip post-transform bases, Euler curves, unhandled source scale/quaternion curves and billboard-facing paths remain unproved, including their descendants. This is a transform-domain proof, not a floating-point renderer-arithmetic certificate, arbitrary animation-layer mixing certificate or proof about deformed triangles.

For lit, single-sided primitives, Blender changes the reflection-specific normal row from `Degraded` to `Metadata` only when the final transform remains positive and the instance has neither skin nor morph deformation. It uses the conversion root computed by Blender admission. The row states that reflection-specific normal loss is inapplicable; ordinary normal storage, normal maps and lighting retain their separate qualification.

Negative or unproved transforms retain the existing reflected-normal limitation and conservative 180-degree direction bound. Positive joint determinants do not qualify skin deformation. Declared left-handed source coordinates also remain unqualified: the Blender root currently applies an up-axis rotation and positive scale, while the required source-basis reflection has its own unresolved conversion row. `AuthoredFront` and `DrawnWinding` keep their distinct visibility handling; this normal-row change does not replace either policy.

## GLB billboard evidence schema

GLB root extras retain the source-indexed `multitoolBillboard` carrier. Its `nodes` entries keep `sourceNodeIndex`, typed `source` state and optional normalized `presentation`. Repeated display names or shared text do not merge node identities.

The writer interns repeated evidence strings only when references reduce serialized storage. Comparisons use ordinal exact equality. Whitespace, line endings, case, Unicode content and empty strings remain unchanged; no trimming or normalization occurs. Table order follows first encounter in source-node order, with facing evidence visited before schedule evidence.

When at least one reference is written, the carrier includes:

```json
{
  "scope": "SourceDeclarations",
  "schemaVersion": 2,
  "evidence": ["Exact shared source evidence"],
  "nodes": [
    {
      "sourceNodeIndex": 0,
      "source": {
        "facingEvidenceRef": 0,
        "scheduleEvidence": "Distinct inline evidence"
      }
    }
  ]
}
```

The example omits unrelated source and presentation fields. Each reference is a zero-based integer index into **that carrier's** `multitoolBillboard.evidence` array, not the node array or a global table. Facing and schedule fields may reference the same entry.

Resolve each field independently:

1. Read the exact `source.facingEvidence` string when present; otherwise resolve `source.facingEvidenceRef` through `multitoolBillboard.evidence`.
2. Apply the same fallback to `source.scheduleEvidence` and `source.scheduleEvidenceRef`.
3. If neither representation exists, no evidence was declared for that field.

The writer emits either inline text or its reference, never both. Reference-aware readers should validate schema version, integer index bounds and string table entries instead of inventing missing evidence. Inline strings remain valid in version two. If no references are needed, the writer preserves the legacy inline shape and omits both `schemaVersion` and the evidence table. It does not emit an explicit version one.

The existing four-MiB carrier budget still applies, with conservative escaping reservations and a final serialized UTF-8 size check. Deduplication reduces repeated text; it does not remove the budget or truncate unique evidence. Billboard animation and rendering losses remain independently reported.

This GLB extras change does **not** change the Blender package schema or its version.

## Implementation and focused evidence

Canonical Shared runtime `a1103ec` contains the implementation (`3c30a2f`),
constructor/parameter correction (`ea3cc9b`) and reflection-free JSON array
construction (`a1103ec`). Locked Release builds pass for Media, Core and Blender.
Their 104, 20 and one existing warnings respectively remain; no changed-file
diagnostics remain. Initial failures are retained in the receipts.

- **46/46 Media cases:** the published GLB writer, exact Unicode/whitespace,
  cross-field ordinal deduplication, deterministic references, unchanged inline
  fields, cancellation, atomic oversized-input refusal, typed carriers, reflected
  placement conversion and affine lowering.
- **12/12 Core cases:** ancestors and conversion roots, independent clips,
  interpolation hulls, interior scale crossings, unsupported curve layouts,
  camera-facing ancestry and cancellation.
- **91/91 Blender cases:** normal qualification, unchanged reflected-face
  behavior, typed/extended billboards and existing admission regressions.

The actual published-writer fixture has 200 placements sharing a 4,123-code-unit
evidence string. Its billboard carrier is **70,120 UTF-8 bytes**, compared with
**896,730 bytes** when reconstructed with the original inline representation
(92.2% less). Original conservative per-occurrence reservation exceeds four MiB;
the reference representation fits the unchanged budget. This is a synthetic
storage measurement, not a private BMT corpus or rendered-fidelity result.

Receipts: `TestOutput/archive-waveform-20260914/BillboardEvidenceShared*`,
`ReflectionQualificationCore*` and `ReflectionQualificationBlender*`.

AWE runtime `71040de` adopts this exact Shared pin through its submodule. Locked
portable Release and **82/82 selected export/CLI cases** pass with no skips and
37 existing upstream/test warnings. AWE has no parser of the changed billboard
carrier. BMT source/pin and all other applications remain unchanged; their
adoption, corpus results and rendered reflection parity are separate gates.
Negative/zero rest-world-scale reporting under billboards remains queued.

Locked AWE Windows Release also passes with zero warnings/errors. The rebuilt
app starts, opens the five-record archive and displays native `own.grn` with zero
export checks. Old PID11596 closed normally; PID43552 remains open in Assets.
`ReflectionEvidenceAweGui01` includes seven payload hashes and the interaction
record. This startup check does not qualify reflected rendering. All build/test
handles are terminal; source changes are committed in canonical Shared, with
only the exact pin changed inside AWE's Shared submodule.
