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
- Direct pose sampling and normal layer mixing support independent Euler axes and
  individual morph targets. Per-target participation also handles whole-vector
  channels from other clips; untouched targets retain authored mesh/instance
  defaults. The two double-precision participation banks are allocated and budgeted
  only when individual target tracks exist. Existing legacy budgets remain unchanged.
- Euler tracks participate in matrix/component conflict detection, transform-basis
  mixing and the existing animated-billboard ancestry restriction. They reuse the
  published matrices, morph weights and deformed positions consumed by inspection.
- Property-track pose output, GLB planning/direct export and Blender planning/direct
  packages still refuse their unsupported collections, including mixed old/new
  clips. Structural inspection and composition remain available.

## Next implementation

Integrate typed material/layer/visibility results into the existing pose and layer
mixer, then replace the corresponding refusals only as consumer tests pass. Preserve unknown ambient values,
independent axis/target keys, source clocks and controller declarations. Euler XYZ
means positive-radian rotations composed as `qZ * qY * qX`.

Writers need explicit lowering and fidelity evidence, including the maintained
SharpGLTF cubic animation-pointer path for representable property curves. SA6's
engine-faithful Gamebryo Squad remains separate unfinished work. No application
pin has advanced for this slice; AWE remains on `b288b59` and Bethesda is unchanged.

## Validation

Contract checkpoint **84c6486** passed Release Core/Media/Blender builds and
**162 Core**, **451 Models**, and **46 Blender** selected cases (no failures/skips).
Receipts under `TestOutput/archive-waveform-20260914`: `CurveTracksCoreBuild01`,
`CurveTracksCoreTests01`, `CurveTracksMediaBuild01`, `CurveTracksMediaTests01`,
`CurveTracksBlenderBuild01`, `CurveTracksBlenderTests01`. Build logs reported
44 Core, 79 Media and one Blender warning; Blender retained NU1900 vulnerability
lookup failure for nuget.org. These are incremental scoped builds, not complete
warning censuses. No new-curve source/test diagnostics were emitted.

Runtime checkpoint **23d1617** passes Release Core (44 existing warnings) and
Media (79 existing warnings), zero errors. **239 selected Core cases** and
**519 selected Media cases** pass with no failures/skips, including direct/layered
Euler and morph sampling, prior pose/publication/presentation behavior, existing
clock exports and coherent pose/normal samples. Receipts: `CurvePoseCoreBuild01`,
`CurvePoseCoreTests01`, `CurvePoseMediaBuild01`, `CurvePoseMediaTests01`.
The new runtime code/test files emitted no diagnostics. Existing original tests
were retained; the new contract-stage pose-refusal cases now assert actual
Euler/morph support while retaining property and writer refusals.
Existing regression assertions are unchanged. This is not GUI, private-corpus,
clean recursive restore, publication or release-readiness evidence.
