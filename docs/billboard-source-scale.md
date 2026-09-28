# Billboard source-world scale

`SceneBillboard.SourceScale` optionally retains a `SceneBillboardSourceScale` supplied by the reader for one source occurrence. `RestWorldScale` is the finite signed uniform scalar from the occurrence's ancestry **before facing, at rest**. It is not a local axis magnitude, a determinant sign, a TRS decomposition or sampled animation state. Negative values and signed zero remain source facts. `Provenance` and exact optional `Evidence` qualify how the reader obtained the value.

No scalar is inferred when the declaration is absent. A negative scalar with a proper source rotation can produce the same matrix as a positive scalar with an improper source rotation; matrix recovery would erase that distinction.

Both GLB and Blender use `SceneBillboardSourceScaleFidelity.CreateRows` for the same source-indexed classifications:

| Feature | Condition | Outcome and reason |
|---|---|---|
| `billboard/source-scale` | Positive rest scalar | Metadata; `billboard.source-scale-retained` |
| `billboard/source-scale` | Negative rest scalar | Degraded; `billboard.source-scale-negative-unlowered` |
| `billboard/source-scale` | Zero rest scalar | Degraded; `billboard.source-scale-zero-unlowered` |
| `billboard/source-scale-animation` | Scale-driven or unproved matrix/basis ancestry | Degraded; `billboard.source-scale-animation-unlowered` |

Positive retention does not certify engine-facing lowering. Negative-scale behavior has only a conservative 180-degree direction bound, not a finite position-error bound or rendered measurement. Zero-scale behavior has no established finite engine position-error bound: its bounds record has a zero accepted-error budget and a **null observed error**, which does not mean zero error. Missing sampled source scale uses the same explicit unknown position bound. Existing presentation limitations remain separate, and these rows do not remove scenes or clips.

The animation row is independent of the rest row. `SceneBillboardSourceScaleAnalysis` propagates driven scale channels and matrix/basis changes that lack a basis-preservation proof through descendants. A positive rest scalar cannot substitute for a sampled signed world scalar. Ordinary translation and rotation alone do not establish a missing scale channel.

The native presentation workspace rejects a declared nonpositive scalar or missing
sampled separation on the selected occurrence's animated ancestry before replacing
a working preview. The evaluator also checks nonpositive declarations before its
near-camera unfaced return. Unrelated scenes and ordinary translation/rotation
remain admitted; declarations absent from older adapters preserve prior behavior.
These checks do not implement negative/zero engine facing or sampled scalar data.

Bethesda's RE-25 notes and runtime recheck explicitly exclude nonpositive scale
samples. Its mode-5 formula, like mode 1, divides the camera offset by the source
scalar. A synthetic negative-scale expectation that special-cases only mode 1 is
therefore not an engine oracle for mode 5. This change imports neither that
expectation nor an unverified extension of the engine formulas.

## Serialized metadata

The GLB typed billboard declaration adds `sourceScale`:

```json
{
  "sourceScale": {
    "restWorldScale": -2.5,
    "provenance": "ReverseEngineered",
    "evidence": "Exact reader evidence"
  }
}
```

Long repeated scalar evidence joins the existing ordinal evidence pool across facing, schedule and scalar fields. In that case, `sourceScale.evidenceRef` replaces inline `sourceScale.evidence` and indexes the same `multitoolBillboard.evidence` table. The carrier uses `schemaVersion: 2` only when references occur. Resolve inline `sourceScale.evidence` when present, otherwise the table entry selected by `sourceScale.evidenceRef`; neither field means no evidence was supplied. Exact text, node identities and the existing four-MiB metadata budget remain unchanged. See [the evidence schema](reflection-and-billboard-evidence.md).

The Blender package adds the same `sourceScale` object through `BlenderPackageBillboardSourceScaleManifest`, with inline evidence. This is additive metadata and does not change the package version or claim new facing behavior. The existing importer retains the complete billboard dictionary in `mt_billboard`; no importer construction change is required for retention.
