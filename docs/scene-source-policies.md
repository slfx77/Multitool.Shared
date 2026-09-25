# Animation policies and rest-pose provenance

This is the portable declaration slice of Bethesda cut-1b asks **SA7/SA8**.
It does not complete either prerequisite or authorize the reader switch-over.
GLB/Blender preservation, fidelity reporting, reader adoption and applicable
engine checks remain outstanding. Existing application pins stay unchanged.

## Contracts

- `SceneAnimation.SourcePolicy` retains optional original clip weight and an
  accumulation-root declaration. This weight is separate from
  `SceneAnimationLayer.Weight`; the existing mixer still uses explicit runtime
  layer choices. Finite signed weights are retained without a game-specific range.
- `SceneTransformTrack.SourcePolicy`, `SceneMorphTrack.SourcePolicy` and
  `SceneMatrixTrack.SourcePolicy` retain optional integral priority and evidence.
  They do not introduce engine priority arbitration. Future channel types should
  reuse `SceneAnimationTrackSourcePolicy`.
- `SceneAnimationAccumulationRoot.NodeIndex` is an exact document-local identity.
  `SourceName` retains the original text, including unresolved or empty names.
  Names never select nodes. Validation checks bound indices; composition rebases
  them for each placement and leaves unresolved declarations unresolved.
- `SceneNode.RestPoseProvenance` records evidence for the existing local rest
  transform. `IsInvented` explicitly identifies a supplied replacement for missing
  source rest data. An assumed interpretation can instead have `IsInvented=false`.
  Unknown or absent evidence never means authored. An invented pose cannot also
  declare `SceneValueProvenance.Authored`.
- Rest-pose evidence may retain a `SceneSourceLocation`, including the original
  asset occurrence. Composition preserves it without replacing source identity
  with the composed node identity. Matrices/TRS, skin bind matrices and animation
  keys remain unchanged; no skeleton is constructed or resolved by these fields.

Each declaration is immutable and optional. Existing constructors remain source
compatible. The bounded diagnostic dump retains all fields through its existing
exact string and source-reference converters, including malformed UTF-16 evidence.

## Writer integration requirements

Bethesda owns the coordinated GLB clock-lowering and Blender animation seams.
Before either writer consumes new reader declarations:

1. Preserve source policies and rest evidence across every source/lowered-document
   copy. Preserve exact node bindings through output remapping; never substitute a
   display name or leave a source index masquerading as an output index.
2. Retain the original source weight, per-track priority and accumulation-root
   declaration in typed source state and the writer's documented preservation
   representation. Do not silently apply clip weight twice, discard unresolved
   roots, or claim priority/root-motion behavior without implementing it.
3. Report what the output implements, retains as metadata, degrades or cannot
   represent. Invented/assumed rest poses must not receive authored/exact-rest
   claims merely because their matrices are structurally valid. Null provenance
   remains unreported, not newly inferred source evidence.
4. Check actual output and application behavior, including duplicate labels,
   repeated placements, unresolved roots and skeleton-less inputs. Diagnostic
   JSON preservation alone is not export or native-rendering acceptance.

The current portable declarations impose no new sampling or rendering policy.
Applications must not treat structural validation as writer/renderer admission.
