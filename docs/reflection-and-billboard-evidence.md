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
