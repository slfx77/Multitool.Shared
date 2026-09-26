# Numeric curves and typed animation tracks

September 26, 2026. This is the first implementation slice of the accepted
SA3–SA5 proposal, retained at
`C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/design/sa3-sa5-curve-contracts-proposal-20260925.md`.
It does not complete SA3–SA5 or native animation adoption.

## Implemented

- `SceneCurve` owns one to four numeric components, keyed or constant, and reuses
  the existing Linear, STEP, CubicSpline, Hermite, TBC and B-spline samplers.
  Four components do not imply quaternion semantics. Sampling publishes a complete
  value atomically and preserves authored payloads, fallback values and tangents.
- `SceneAnimation` retains additive Euler rotation, typed property and individual
  morph-target collections. Curves have no clock or target; tracks own those
  declarations. Signed source times require a clip or controller clock when used
  by a document.
- Structural validation checks exact node/material/ordered-layer/target identities,
  numeric widths and competing drivers. Visibility requires binary STEP values.
  Euler declarations require explicit local TRS; vector and individual morph
  drivers cannot overlap on one node. No Gamebryo Base target is inferred or removed.
- Scene composition rebases node and material domains independently, retains layer
  occurrence ordinals and shares immutable curve payloads. Track rows participate
  in the existing aggregate admission limit. Structured dumps retain all new fields.
- Existing pose/native preparation, GLB planning/direct export and Blender
  planning/direct packages explicitly refuse these collections, including mixed
  old/new clips. Ordinary existing animation remains supported. Structural
  inspection and composition intentionally remain available.

## Next implementation

Integrate Euler sampling, per-target morph participation and typed material/layer/
visibility results into the existing pose and layer mixer, then replace the
corresponding refusals only as consumer tests pass. Preserve unknown ambient values,
independent axis/target keys, source clocks and controller declarations. Euler XYZ
means positive-radian rotations composed as `qZ * qY * qX`.

Writers need explicit lowering and fidelity evidence, including the maintained
SharpGLTF cubic animation-pointer path for representable property curves. SA6's
engine-faithful Gamebryo Squad remains separate unfinished work. No application
pin has advanced for this slice; AWE remains on `b288b59` and Bethesda is unchanged.

## Validation

Focused Core sampling, domain, composition/dump and unsupported-consumer cases are
added. Release builds and executed results are pending at this checkpoint.
Existing regression assertions are unchanged. This is not GUI, private-corpus,
clean recursive restore, publication or release-readiness evidence.
